using System.IO;
using System.IO.Compression;
using UniverseWidgets.Core.Contracts;
using UniverseWidgets.Infrastructure.Logging;
using UniverseWidgets.Infrastructure.Persistence;
using UniverseWidgets.SkinManager.Import;
using UniverseWidgets.SkinManager.Packager;
using Xunit;

namespace UniverseWidgets.Tests.SkinPackaging;

public sealed class SkinPackagingTests
{
    [Fact]
    public void RenamedZip_IsRejectedAsInvalidRmskin()
    {
        string temp = Path.Combine(Path.GetTempPath(), $"uw-fake-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temp);
        try
        {
            string fakeRmskin = Path.Combine(temp, "renamed.rmskin");
            using (var zip = ZipFile.Open(fakeRmskin, ZipArchiveMode.Create))
            {
                var entry = zip.CreateEntry("RMSKIN.ini");
                using var w = new StreamWriter(entry.Open());
                w.WriteLine("[rmskin]\nName=Fake\nAuthor=Test\nVersion=1.0");
            }

            var report = RmskinPackageValidator.InspectRmskin(fakeRmskin);
            Assert.False(report.IsValidPackage);
            Assert.Contains("RMSKIN", report.ValidationError ?? string.Empty);
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void SafeArchivePathGuard_BlocksPathTraversal()
    {
        string root = Path.Combine(Path.GetTempPath(), "uw-dest");
        Assert.Throws<InvalidDataException>(() => SafeArchivePathGuard.ResolveContainedPath(root, "../evil.dll"));
        Assert.Throws<InvalidDataException>(() => SafeArchivePathGuard.ResolveContainedPath(root, "Skins/../../evil.ini"));
        Assert.Throws<InvalidDataException>(() => SafeArchivePathGuard.ResolveContainedPath(root, "C:\\Windows\\evil.dll"));
    }

    [Fact]
    public void RmskinPackager_RoundTripsGenuinePackageAndDetectsLua()
    {
        string temp = Path.Combine(Path.GetTempPath(), $"uw-pack-{Guid.NewGuid():N}");
        string sourceSkin = Path.Combine(temp, "SampleSkin");
        string installRoot = Path.Combine(temp, "AppData");
        Directory.CreateDirectory(Path.Combine(sourceSkin, "@Resources"));
        try
        {
            File.WriteAllText(Path.Combine(sourceSkin, "Sample.ini"), "[Rainmeter]\nUpdate=1000\n[Meter]\nMeter=String\nText=Hi");
            File.WriteAllText(Path.Combine(sourceSkin, "@Resources", "helper.lua"), "function Update() return 1 end");

            string pkgPath = Path.Combine(temp, "SampleSkin.rmskin");
            var packager = new RmskinPackager();
            var packResult = packager.CreatePackage(new SkinPackagerRequest(
                "SampleSkin", "CatsBlock", "1.0.0", "MIT", "SampleSkin", sourceSkin, pkgPath,
                null, "5.0.0", false, false, null, Array.Empty<string>(), Array.Empty<string>(),
                new Dictionary<string, (string?, string?)>()));

            Assert.True(packResult.Success, packResult.Message);
            Assert.NotNull(packResult.ValidationReport);
            Assert.True(packResult.ValidationReport!.IsValidPackage);
            Assert.Single(packResult.ValidationReport.LuaScripts);

            var paths = new AppPaths(installRoot, Path.Combine(temp, "cache"));
            var logger = new RollingFileLogger(paths);
            var installer = new SkinPackageInstaller(paths, logger);
            var installed = installer.Install(pkgPath, backupExisting: true);
            Assert.True(installed.Success, installed.Message);
            Assert.True(File.Exists(Path.Combine(paths.SkinsDirectory, "SampleSkin", "Sample.ini")));

            // Re-installing over an existing skin creates a backup folder rather than silently overwriting.
            var reinstalled = installer.Install(pkgPath, backupExisting: true);
            Assert.True(reinstalled.Success);
            Assert.NotNull(reinstalled.BackupDirectory);
            Assert.True(Directory.Exists(reinstalled.BackupDirectory!));
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }
}
