using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Shell;
using UniverseWidgets.App.Resources;
using UniverseWidgets.App.ViewModels;
using UniverseWidgets.App.Views;
using UniverseWidgets.Application.Services;
using UniverseWidgets.Application.UseCases;
using UniverseWidgets.Core.Models;
using UniverseWidgets.Infrastructure.Logging;
using UniverseWidgets.Infrastructure.Monitoring;
using UniverseWidgets.Infrastructure.Persistence;
using UniverseWidgets.Infrastructure.Weather;
using UniverseWidgets.Installer;
using UniverseWidgets.Rainmeter.RuntimeHost;
using UniverseWidgets.SkinManager.Import;
using UniverseWidgets.SkinManager.Library;
using UniverseWidgets.SkinManager.Packager;
using UniverseWidgets.Uninstaller;
using UniverseWidgets.WidgetEngine.Lifecycle;
using UniverseWidgets.Windows.Displays;
using UniverseWidgets.Windows.Hardware;
using UniverseWidgets.Windows.Shell;
using UniverseWidgets.Windows.Startup;
using UniverseWidgets.Windows.SystemTray;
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

    [Fact]
    public void NativeTrayIcon_ShowUpdateAndDispose_DoNotThrowEntryPointNotFound()
    {
        Exception? captured = null;
        var thread = new Thread(() =>
        {
            try
            {
                using var tray = new NativeTrayIcon();
                tray.Show("Universe Widgets Test");
                tray.UpdateTooltip("Universe Widgets Updated");
            }
            catch (Exception ex)
            {
                captured = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(10)));
        Assert.Null(captured);
    }

    [Fact]
    public void MainWindowXaml_ContainsWindowChromeAndCaptionButtons()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Directory.Build.props")))
        {
            dir = dir.Parent;
        }
        Assert.NotNull(dir);

        string xaml = File.ReadAllText(Path.Combine(dir!.FullName, "src", "UniverseWidgets.App", "Views", "MainWindow.xaml"));
        Assert.Contains("WindowChrome", xaml);
        Assert.Contains("UseAeroCaptionButtons=\"False\"", xaml);
        Assert.Contains("x:Name=\"MinimizeButton\"", xaml);
        Assert.Contains("x:Name=\"MaximizeRestoreButton\"", xaml);
        Assert.Contains("x:Name=\"CloseButton\"", xaml);
        Assert.Contains("SelectedIndex=\"{Binding CurrentSectionIndex, Mode=OneWay}\"", xaml);

        string vmCode = File.ReadAllText(Path.Combine(dir.FullName, "src", "UniverseWidgets.App", "ViewModels", "MainViewModel.cs"));
        Assert.Contains("public int CurrentSectionIndex => (int)CurrentSection;", vmCode);
        Assert.Contains("OnPropertyChanged(nameof(CurrentSectionIndex))", vmCode);

        string appCode = File.ReadAllText(Path.Combine(dir.FullName, "src", "UniverseWidgets.App", "App.xaml.cs"));
        Assert.Contains("DispatcherUnhandledException", appCode);
        Assert.Contains("AppDomain.CurrentDomain.UnhandledException", appCode);
        Assert.Contains("TaskScheduler.UnobservedTaskException", appCode);
        Assert.Contains("pack://application:,,,/UniverseWidgets;component/Themes/", appCode);
    }

    [Fact]
    public void MainWindow_CaptionButtons_ExecuteMinimizeMaximizeRestoreAndCloseToTray()
    {
        Exception? captured = null;
        var thread = new Thread(() =>
        {
            string temp = Path.Combine(Path.GetTempPath(), $"uw-wndtest-{Guid.NewGuid():N}");
            HardwareMonitoringCoordinator? monitoring = null;
            WidgetRuntimeManager? widgetRuntime = null;
            RainmeterSkinDesktopHost? skinHost = null;
            MainWindow? window = null;
            bool explicitExit = false;

            try
            {
                if (System.Windows.Application.Current is null)
                {
                    var app = new UniverseWidgets.App.App();
                    app.InitializeComponent();
                }

                var repoDir = new DirectoryInfo(AppContext.BaseDirectory);
                while (repoDir is not null && !File.Exists(Path.Combine(repoDir.FullName, "Directory.Build.props")))
                {
                    repoDir = repoDir.Parent;
                }
                Assert.NotNull(repoDir);

                var paths = new AppPaths(temp, Path.Combine(temp, "cache"));
                paths.EnsureCreated();
                var logger = new RollingFileLogger(paths);
                var configStore = new AtomicConfigurationStore(paths, logger);
                var prefs = new AppPreferencesUseCase(configStore);
                var security = new SecurityPolicyService(configStore);

                var localization = new LocalizationService();
                localization.LoadPacksFromDirectories([Path.Combine(repoDir!.FullName, "locales")]);
                localization.SetCulture("en-US");
                LocalizationProxy.Instance.Bind(localization);

                var appSettings = new AppSettings { CloseMainWindowToTray = true };
                var appearance = new AppearanceSettings();
                var widgetsSettings = new WidgetsSettings();
                var monitoringSettings = new MonitoringSettings();
                var locSettings = new LocalizationSettings();
                var compatSettings = new CompatibilitySettings();

                monitoring = new HardwareMonitoringCoordinator(new WindowsHardwareTelemetryProvider(), logger, monitoringSettings);
                var weather = new OpenMeteoWeatherProvider(paths, logger);
                var audio = new WindowsAudioService();
                var icons = new WindowsShellIconProvider();
                var monitors = new WindowsMonitorService();
                var startup = new WindowsRegistryStartupService();
                var calendarEvents = new JsonCalendarEventSource(configStore);
                var layouts = new LayoutManagerService(paths);
                var installer = new SkinPackageInstaller(paths, logger);
                var packager = new RmskinPackager();

                widgetRuntime = new WidgetRuntimeManager(
                    monitoring, weather, audio, icons, logger, widgetsSettings,
                    () => false, calendarEvents);
                skinHost = new RainmeterSkinDesktopHost(
                    paths, monitoring, logger,
                    () => true, () => false, _ => false, (_, _) => false);

                var vm = new MainViewModel(
                    paths, logger, configStore, prefs, security, localization,
                    monitoring, widgetRuntime, skinHost, monitors, startup, icons,
                    layouts, installer, packager,
                    appSettings, appearance, widgetsSettings, monitoringSettings, locSettings, compatSettings,
                    safeStart: true);

                window = new MainWindow(vm, () => explicitExit)
                {
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = -10000,
                    Top = -10000,
                    ShowActivated = false,
                    ShowInTaskbar = false
                };
                window.Show();
                window.UpdateLayout();

                var minBtn = Assert.IsType<Button>(window.FindName("MinimizeButton"));
                var maxBtn = Assert.IsType<Button>(window.FindName("MaximizeRestoreButton"));
                var closeBtn = Assert.IsType<Button>(window.FindName("CloseButton"));
                var rootBorder = Assert.IsType<Border>(window.FindName("WindowRootBorder"));

                foreach (var btn in new[] { minBtn, maxBtn, closeBtn })
                {
                    Assert.Equal(46, btn.Width);
                    Assert.Equal(38, btn.Height);
                    Assert.True(WindowChrome.GetIsHitTestVisibleInChrome(btn));
                }

                maxBtn.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                window.UpdateLayout();
                Assert.Equal(WindowState.Maximized, window.WindowState);
                Assert.Equal(new Thickness(7), rootBorder.Padding);
                Assert.Equal(new Thickness(0), rootBorder.BorderThickness);
                Assert.Equal("Restore", AutomationProperties.GetName(maxBtn));

                maxBtn.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                window.UpdateLayout();
                Assert.Equal(WindowState.Normal, window.WindowState);
                Assert.Equal(new Thickness(0), rootBorder.Padding);
                Assert.Equal(new Thickness(1), rootBorder.BorderThickness);
                Assert.Equal("Maximize", AutomationProperties.GetName(maxBtn));

                minBtn.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Assert.Equal(WindowState.Minimized, window.WindowState);
                window.WindowState = WindowState.Normal;

                closeBtn.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Assert.False(window.IsVisible);
            }
            catch (Exception ex)
            {
                captured = ex;
            }
            finally
            {
                explicitExit = true;
                window?.Close();
                skinHost?.Dispose();
                widgetRuntime?.Dispose();
                monitoring?.Dispose();
                if (Directory.Exists(temp)) Directory.Delete(temp, true);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(15)));
        Assert.Null(captured);
    }
}
