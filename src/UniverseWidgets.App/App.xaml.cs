using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using UniverseWidgets.App.Navigation;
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
using UniverseWidgets.Rainmeter.RuntimeHost;
using UniverseWidgets.SkinManager.Import;
using UniverseWidgets.SkinManager.Library;
using UniverseWidgets.SkinManager.Packager;
using UniverseWidgets.WidgetEngine.Lifecycle;
using UniverseWidgets.Windows.Displays;
using UniverseWidgets.Windows.Hardware;
using UniverseWidgets.Windows.Shell;
using UniverseWidgets.Windows.Startup;
using UniverseWidgets.Windows.SystemTray;

namespace UniverseWidgets.App;

public partial class App : System.Windows.Application
{
    private SingleInstanceCoordinator? _singleInstance;
    private NativeTrayIcon? _trayIcon;
    private HardwareMonitoringCoordinator? _monitoring;
    private WidgetRuntimeManager? _widgetRuntime;
    private RainmeterSkinDesktopHost? _skinHost;
    private MainWindow? _mainWindow;
    private MainViewModel? _mainViewModel;
    private bool _explicitExit;

    [STAThread]
    public static void Main(string[] args)
    {
        var app = new App();
        app.InitializeComponent();
        app.Run();
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        bool backgroundMode = e.Args.Any(a => a.Equals("--background", StringComparison.OrdinalIgnoreCase));
        bool safeStart = e.Args.Any(a => a.Equals("--safe-start", StringComparison.OrdinalIgnoreCase));

        _singleInstance = new SingleInstanceCoordinator();
        if (!_singleInstance.IsPrimaryInstance)
        {
            string? pkg = e.Args.FirstOrDefault(File.Exists);
            SingleInstanceCoordinator.TrySendToPrimary(pkg is not null ? $"INSTALL:{pkg}" : "ACTIVATE");
            Shutdown(0);
            return;
        }

        _singleInstance.CommandReceived += OnSecondInstanceCommand;
        _singleInstance.StartServer();

        var paths = new AppPaths();
        paths.EnsureCreated();
        UniverseWidgets.Core.Interfaces.IAppLogger logger = new RollingFileLogger(paths);
        var configStore = new AtomicConfigurationStore(paths, logger);
        var prefs = new AppPreferencesUseCase(configStore);
        var security = new SecurityPolicyService(configStore);
        await security.LoadAsync();

        var localization = new LocalizationService();
        localization.LoadPacksFromDirectories([
            Path.Combine(AppContext.BaseDirectory, "locales"),
            paths.UserLocalesDirectory
        ]);
        LocalizationProxy.Instance.Bind(localization);

        var appSettings = await prefs.LoadAppAsync();
        var appearance = await prefs.LoadAppearanceAsync();
        var widgetsSettings = await prefs.LoadWidgetsAsync();
        var monitoringSettings = await prefs.LoadMonitoringAsync();
        var locSettings = await prefs.LoadLocalizationAsync();
        var compatSettings = await prefs.LoadCompatibilityAsync();

        localization.SetCulture(locSettings.Culture);
        ApplyTheme(appearance.ThemeMode);

        var telemetryProvider = new WindowsHardwareTelemetryProvider();
        _monitoring = new HardwareMonitoringCoordinator(telemetryProvider, logger, monitoringSettings);
        var weather = new OpenMeteoWeatherProvider(paths, logger);
        var audio = new WindowsAudioService();
        var icons = new WindowsShellIconProvider();
        var monitors = new WindowsMonitorService();
        var startup = new WindowsRegistryStartupService();
        var calendarEvents = new JsonCalendarEventSource(configStore);
        var layouts = new LayoutManagerService(paths);
        var installer = new SkinPackageInstaller(paths, logger);
        var packager = new RmskinPackager();

        _widgetRuntime = new WidgetRuntimeManager(
            _monitoring, weather, audio, icons, logger, widgetsSettings,
            () => _mainViewModel?.AppSettings.AllowWeatherNetwork ?? appSettings.AllowWeatherNetwork,
            calendarEvents);

        _skinHost = new RainmeterSkinDesktopHost(
            paths, _monitoring, logger,
            () => _mainViewModel?.CompatibilitySettings.SuppressHiddenSkinUpdates ?? compatSettings.SuppressHiddenSkinUpdates,
            () => _mainViewModel?.AppSettings.AutoRefreshSkinsOnFileChange ?? appSettings.AutoRefreshSkinsOnFileChange,
            _ => _mainViewModel?.AppSettings.AllowWebParserNetwork ?? appSettings.AllowWebParserNetwork,
            (prog, _) => !(_mainViewModel?.CompatibilitySettings.RequireRunCommandApproval ?? compatSettings.RequireRunCommandApproval)
                         || security.IsApproved(SecurityPermissionKind.RunCommand, prog));

        _mainViewModel = new MainViewModel(
            paths, logger, configStore, prefs, security, localization,
            _monitoring, _widgetRuntime, _skinHost, monitors, startup, icons,
            layouts, installer, packager,
            appSettings, appearance, widgetsSettings, monitoringSettings, locSettings, compatSettings,
            safeStart);

        _mainViewModel.ThemeChangeRequested += (_, mode) => ApplyTheme(mode);

        _mainWindow = new MainWindow(_mainViewModel, () => _explicitExit);
        MainWindow = _mainWindow;

        _monitoring.Start();
        _widgetRuntime.Start();

        if (!safeStart)
        {
            await _mainViewModel.RestoreActiveWidgetsAsync();
        }
        else
        {
            logger.Warn("Startup", "Safe Start enabled: auto-loading widgets and third-party skins suspended.");
        }

        SetupTrayIcon(localization, logger);

        if (!backgroundMode)
        {
            _mainWindow.Show();
        }
        else
        {
            logger.Info("Startup", "Started in background mode; main window hidden.");
        }
    }

    public void ApplyTheme(ThemeMode mode)
    {
        ThemeMode effective = mode;
        if (mode == ThemeMode.System)
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                int light = key?.GetValue("AppsUseLightTheme") is int v ? v : 0;
                effective = light == 1 ? ThemeMode.Light : ThemeMode.Dark;
            }
            catch
            {
                effective = ThemeMode.Dark;
            }
        }

        var dictUri = new Uri(effective == ThemeMode.Light ? "Themes/LightTheme.xaml" : "Themes/DarkTheme.xaml", UriKind.Relative);
        Resources.MergedDictionaries.Clear();
        Resources.MergedDictionaries.Add(new ResourceDictionary { Source = dictUri });
    }

    private void SetupTrayIcon(LocalizationService loc, UniverseWidgets.Core.Interfaces.IAppLogger logger)
    {
        _trayIcon = new NativeTrayIcon();
        _trayIcon.Show(loc.GetString("App.Title"));
        _trayIcon.LeftClick += (_, _) => Dispatcher.Invoke(ActivateMainWindow);
        _trayIcon.DoubleClick += (_, _) => Dispatcher.Invoke(ActivateMainWindow);
        _trayIcon.RightClick += (_, _) => Dispatcher.Invoke(() => ShowTrayContextMenu(loc, logger));
    }

    private void ShowTrayContextMenu(LocalizationService loc, UniverseWidgets.Core.Interfaces.IAppLogger logger)
    {
        if (_mainViewModel is null) return;

        var menu = new ContextMenu();
        menu.Items.Add(MakeMenuItem(loc.GetString("Tray.Open"), ActivateMainWindow));
        menu.Items.Add(MakeMenuItem(loc.GetString("Tray.ManageWidgets"), () => { _mainViewModel.NavigateCommand.Execute(AppSection.Widgets); ActivateMainWindow(); }));
        menu.Items.Add(MakeMenuItem(loc.GetString("Tray.SkinLibrary"), () => { _mainViewModel.NavigateCommand.Execute(AppSection.SkinLibrary); ActivateMainWindow(); }));
        menu.Items.Add(MakeMenuItem(loc.GetString("Tray.ImportSkin"), () => { _mainViewModel.NavigateCommand.Execute(AppSection.SkinLibrary); _mainViewModel.SelectedSkinTab = 1; ActivateMainWindow(); }));
        menu.Items.Add(new Separator());
        menu.Items.Add(MakeMenuItem(loc.GetString("Tray.RefreshAll"), async () => await _mainViewModel.RefreshAllCommand.ExecuteAsync(null)));
        menu.Items.Add(MakeMenuItem(loc.GetString("Tray.PauseMonitoring"), () => _mainViewModel.PauseMonitoringCommand.Execute(null)));
        menu.Items.Add(MakeMenuItem(loc.GetString("Tray.ResumeMonitoring"), () => _mainViewModel.ResumeMonitoringCommand.Execute(null)));

        var layoutsMenu = new MenuItem { Header = loc.GetString("Tray.Layouts") };
        foreach (var layout in _mainViewModel.Layouts)
        {
            string name = layout.Name;
            layoutsMenu.Items.Add(MakeMenuItem(name, async () => await _mainViewModel.RestoreLayoutByNameAsync(name)));
        }
        if (layoutsMenu.Items.Count == 0)
        {
            layoutsMenu.Items.Add(new MenuItem { Header = loc.GetString("Status.Unavailable"), IsEnabled = false });
        }
        menu.Items.Add(layoutsMenu);

        menu.Items.Add(new Separator());
        menu.Items.Add(MakeMenuItem(loc.GetString("Tray.Settings"), () => { _mainViewModel.NavigateCommand.Execute(AppSection.Settings); ActivateMainWindow(); }));
        menu.Items.Add(MakeMenuItem(loc.GetString("Tray.SafeStart"), () =>
        {
            logger.Warn("SafeStart", "Safe Start triggered from tray menu.");
            _widgetRuntime?.ClearAll();
            _mainViewModel.IsSafeStart = true;
            ActivateMainWindow();
        }));
        menu.Items.Add(new Separator());
        menu.Items.Add(MakeMenuItem(loc.GetString("Tray.Exit"), ExitApplication));
        menu.IsOpen = true;
    }

    private static MenuItem MakeMenuItem(string header, Action action)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, _) => action();
        return item;
    }

    private void ActivateMainWindow()
    {
        if (_mainWindow is null) return;
        _mainWindow.Show();
        if (_mainWindow.WindowState == WindowState.Minimized)
        {
            _mainWindow.WindowState = WindowState.Normal;
        }
        _mainWindow.Activate();
    }

    private void OnSecondInstanceCommand(object? sender, string cmd)
    {
        Dispatcher.Invoke(() =>
        {
            if (cmd.StartsWith("INSTALL:", StringComparison.OrdinalIgnoreCase) && _mainViewModel is not null)
            {
                _mainViewModel.ImportPackagePath = cmd["INSTALL:".Length..];
                _mainViewModel.InspectImportPackageCommand.Execute(null);
                _mainViewModel.NavigateCommand.Execute(AppSection.SkinLibrary);
                _mainViewModel.SelectedSkinTab = 1;
            }
            ActivateMainWindow();
        });
    }

    public void ExitApplication()
    {
        _explicitExit = true;
        _trayIcon?.Dispose();
        _skinHost?.Dispose();
        _widgetRuntime?.Dispose();
        _monitoring?.Dispose();
        _singleInstance?.Dispose();
        Shutdown(0);
    }
}
