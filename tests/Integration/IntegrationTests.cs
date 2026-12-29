using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using UniverseWidgets.Core.Models;
using UniverseWidgets.Infrastructure.Logging;
using UniverseWidgets.Infrastructure.Persistence;
using UniverseWidgets.Installer;
using UniverseWidgets.SkinManager.Library;
using UniverseWidgets.Uninstaller;
using Xunit;

namespace UniverseWidgets.Tests.Integration;

public sealed class IntegrationTests
{
    [Fact]
    public void LayoutManager_FullLifecycleWithBackups()
    {
        string temp = Path.Combine(Path.GetTempPath(), $"uw-layout-{Guid.NewGuid():N}");
        try
        {
            var paths = new AppPaths(temp, Path.Combine(temp, "cache"));
            var mgr = new LayoutManagerService(paths);
            var doc = new LayoutDocument
            {
                Name = "Desk",
                Description = "Initial layout",
                Widgets = [new WidgetInstanceConfig { Kind = WidgetKind.Clock, X = 100, Y = 120 }]
            };

            mgr.SaveLayout(doc);
            var copy = mgr.DuplicateLayout("Desk", "DeskAlt");
            Assert.Equal("DeskAlt", copy.Name);

            mgr.RenameLayout("DeskAlt", "Studio");
            Assert.Contains(mgr.ListLayouts(), l => l.Name == "Studio");

            mgr.DeleteLayout("Studio");
            Assert.DoesNotContain(mgr.ListLayouts(), l => l.Name == "Studio");
        }
        finally
        {
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
    }

    [Fact]
    public async Task ConfigBackup_ExportAndImportRoundTrip()
    {
        string temp = Path.Combine(Path.GetTempPath(), $"uw-cfgexp-{Guid.NewGuid():N}");
        try
        {
            var pathsA = new AppPaths(Path.Combine(temp, "A"), Path.Combine(temp, "cacheA"));
            var storeA = new AtomicConfigurationStore(pathsA, new RollingFileLogger(pathsA));
            await storeA.SaveAsync("app.json", new AppSettings { ActiveLayoutName = "Exported" });
            string zip = Path.Combine(temp, "backup.zip");
            await storeA.ExportAllAsync(zip);

            var pathsB = new AppPaths(Path.Combine(temp, "B"), Path.Combine(temp, "cacheB"));
            var storeB = new AtomicConfigurationStore(pathsB, new RollingFileLogger(pathsB));
            int restored = await storeB.ImportAllAsync(zip);
            Assert.True(restored >= 1);

            var loaded = await storeB.LoadAsync("app.json", new AppSettings());
            Assert.Equal("Exported", loaded.ActiveLayoutName);
        }
        finally
        {
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
    }

    [Fact]
    public async Task InstallerAndUninstaller_SandboxEndToEnd()
    {
        string temp = Path.Combine(Path.GetTempPath(), $"uw-setup-{Guid.NewGuid():N}");
        string installDir = Path.Combine(temp, "Installed");
        Directory.CreateDirectory(temp);
        try
        {
            byte[] payloadBytes = "universe-payload-check"u8.ToArray();
            string sha = Convert.ToHexString(SHA256.HashData(payloadBytes));
            var manifest = new PayloadManifest("Universe Widgets", "1.0.0", "win-x64",
                [new ManifestFileEntry("UniverseWidgets.marker", sha, payloadBytes.Length)]);

            string zipPath = Path.Combine(temp, "payload.zip");
            using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                var marker = zip.CreateEntry("UniverseWidgets.marker");
                using (var s = marker.Open()) s.Write(payloadBytes);

                var mf = zip.CreateEntry("payload.manifest.json");
                using (var w = new StreamWriter(mf.Open())) w.Write(JsonSerializer.Serialize(manifest));
            }

            var res = await InstallerEngine.RunAsync(new InstallOptions(
                installDir, StartWithWindows: false, CreateDesktopShortcut: false,
                CreateStartMenuShortcut: false, RegisterUninstallEntry: false,
                ExternalPayloadZipPath: zipPath));

            Assert.True(res.Success, res.Message);
            Assert.Equal(1, res.VerifiedFileCount);
            Assert.True(File.Exists(Path.Combine(installDir, "UniverseWidgets.marker")));

            var uninst = UninstallerEngine.Uninstall(installDir, removeUserData: false, cleanRegistry: false, cleanShortcuts: false);
            Assert.True(uninst.Success);
            Assert.False(File.Exists(Path.Combine(installDir, "UniverseWidgets.marker")));
        }
        finally
        {
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
    }
}
