using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using Microsoft.Win32;
using UniverseWidgets.App.ViewModels;
using UniverseWidgets.Core.Models;
using UniverseWidgets.SkinManager.Explorer;

namespace UniverseWidgets.App.Views;

public partial class MainWindow : Window
{
    private const int DwmUseImmersiveDarkMode = 20;
    private const int DwmWindowCornerPreference = 33;
    private const int DwmCornerRound = 2;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int valueSize);

    private readonly MainViewModel _vm;
    private readonly Func<bool> _isExplicitExit;

    public MainWindow(MainViewModel viewModel, Func<bool> isExplicitExit)
    {
        InitializeComponent();
        _vm = viewModel;
        _isExplicitExit = isExplicitExit;
        DataContext = viewModel;

        _vm.Localization.LanguageChanged += (_, _) =>
            FlowDirection = _vm.Localization.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        _vm.ThemeChangeRequested += (_, mode) => ApplyDwmWindowAttributes(mode);
        UpdateMaximizedFrame();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ApplyDwmWindowAttributes(_vm.AppearanceSettings.ThemeMode);
    }

    private void ApplyDwmWindowAttributes(ThemeMode mode)
    {
        try
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;

            int useDark = ResolveIsDarkTheme(mode) ? 1 : 0;
            DwmSetWindowAttribute(hwnd, DwmUseImmersiveDarkMode, ref useDark, sizeof(int));

            int cornerPref = DwmCornerRound;
            DwmSetWindowAttribute(hwnd, DwmWindowCornerPreference, ref cornerPref, sizeof(int));
        }
        catch
        {
            // Older Windows 10 builds may not expose DWM corner or dark-mode attributes.
        }
    }

    private static bool ResolveIsDarkTheme(ThemeMode mode)
    {
        if (mode == ThemeMode.Dark) return true;
        if (mode == ThemeMode.Light) return false;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            int light = key?.GetValue("AppsUseLightTheme") is int v ? v : 0;
            return light != 1;
        }
        catch
        {
            return true;
        }
    }

    private void OnWindowStateChanged(object? sender, EventArgs e) => UpdateMaximizedFrame();

    private void UpdateMaximizedFrame()
    {
        if (WindowRootBorder is null) return;
        if (WindowState == WindowState.Maximized)
        {
            WindowRootBorder.Padding = new Thickness(7);
            WindowRootBorder.BorderThickness = new Thickness(0);
        }
        else
        {
            WindowRootBorder.Padding = new Thickness(0);
            WindowRootBorder.BorderThickness = new Thickness(1);
        }
    }

    private void OnMinimizeClick(object sender, RoutedEventArgs e) =>
        WindowState = WindowState.Minimized;

    private void OnMaximizeRestoreClick(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_isExplicitExit() && _vm.AppSettings.CloseMainWindowToTray)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        base.OnClosing(e);
    }

    private void OnSkinTreeSelected(object sender, RoutedPropertyChangedEventArgs<object> e) =>
        _vm.SelectedSkinNode = e.NewValue as SkinExplorerNode;

    private void OnBrowseImportPackageClick(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Filter = "Skin Packages (*.rmskin;*.zip;*.rar;*.7z)|*.rmskin;*.zip;*.rar;*.7z|All files (*.*)|*.*"
        };
        if (dlg.ShowDialog() == true)
        {
            _vm.ImportPackagePath = dlg.FileName;
            _vm.InspectImportPackageCommand.Execute(null);
        }
    }

    private void OnBrowseImportFolderClick(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog();
        if (dlg.ShowDialog() == true)
        {
            _vm.ImportPackagePath = dlg.FolderName;
            _vm.InspectImportPackageCommand.Execute(null);
        }
    }

    private void OnBrowsePackSourceClick(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog();
        if (dlg.ShowDialog() == true) _vm.PackSourceFolder = dlg.FolderName;
    }

    private void OnBrowsePackOutputClick(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "Rainmeter Skin Package (*.rmskin)|*.rmskin", DefaultExt = ".rmskin" };
        if (dlg.ShowDialog() == true) _vm.PackOutputPath = dlg.FileName;
    }

    private async void OnExportBackupClick(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "Universe Backup (*.zip)|*.zip", FileName = "universe-widgets-backup.zip" };
        if (dlg.ShowDialog() == true)
        {
            await _vm.ConfigStore.ExportAllAsync(dlg.FileName);
            _vm.StatusBannerText = "Backup exported.";
        }
    }

    private async void OnImportBackupClick(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Universe Backup (*.zip)|*.zip" };
        if (dlg.ShowDialog() == true)
        {
            int count = await _vm.ConfigStore.ImportAllAsync(dlg.FileName);
            _vm.StatusBannerText = $"Imported {count} configuration file(s).";
        }
    }

    private void OnExportLogsClick(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "Log File (*.log)|*.log", FileName = "universe-widgets-diagnostics.log" };
        if (dlg.ShowDialog() == true)
        {
            _vm.Logger.ExportToFile(dlg.FileName);
            _vm.StatusBannerText = "Logs exported.";
        }
    }

    private static bool Checked(object sender) => (sender as CheckBox)?.IsChecked == true;

    private void OnToggleStartWithWindows(object sender, RoutedEventArgs e) =>
        _vm.AppSettings = _vm.AppSettings with { StartWithWindows = Checked(sender) };

    private void OnToggleStartMinimized(object sender, RoutedEventArgs e) =>
        _vm.AppSettings = _vm.AppSettings with { StartMinimizedToTray = Checked(sender) };

    private void OnToggleCloseToTray(object sender, RoutedEventArgs e) =>
        _vm.AppSettings = _vm.AppSettings with { CloseMainWindowToTray = Checked(sender) };

    private void OnToggleGameMode(object sender, RoutedEventArgs e) =>
        _vm.AppSettings = _vm.AppSettings with { EnableGameMode = Checked(sender) };

    private void OnToggleAutoRefresh(object sender, RoutedEventArgs e) =>
        _vm.AppSettings = _vm.AppSettings with { AutoRefreshSkinsOnFileChange = Checked(sender) };

    private void OnToggleWeatherNet(object sender, RoutedEventArgs e) =>
        _vm.AppSettings = _vm.AppSettings with { AllowWeatherNetwork = Checked(sender) };

    private void OnToggleWebParserNet(object sender, RoutedEventArgs e) =>
        _vm.AppSettings = _vm.AppSettings with { AllowWebParserNetwork = Checked(sender) };

    private void OnToggleTelemetry(object sender, RoutedEventArgs e) =>
        _vm.AppSettings = _vm.AppSettings with { TelemetryOptIn = Checked(sender) };

    private void OnToggleUpdatesCheck(object sender, RoutedEventArgs e) =>
        _vm.AppSettings = _vm.AppSettings with { EnableAutomaticUpdatesCheck = Checked(sender) };

    private void OnUpdateChannelChanged(object sender, SelectionChangedEventArgs e)
    {
        if ((sender as ComboBox)?.SelectedItem is string ch)
            _vm.AppSettings = _vm.AppSettings with { UpdateChannel = ch };
    }

    private void OnThemeSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if ((sender as ComboBox)?.SelectedItem is ThemeMode mode)
            _vm.AppearanceSettings = _vm.AppearanceSettings with { ThemeMode = mode };
    }

    private void OnAccentHexLostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox tb && Application.Validation.SettingsValidator.IsValidHexColor(tb.Text))
            _vm.AppearanceSettings = _vm.AppearanceSettings with { AccentHex = tb.Text.Trim() };
    }

    private void OnToggleReducedMotion(object sender, RoutedEventArgs e) =>
        _vm.AppearanceSettings = _vm.AppearanceSettings with { ReducedMotion = Checked(sender) };

    private void OnToggleShellIcons(object sender, RoutedEventArgs e) =>
        _vm.AppearanceSettings = _vm.AppearanceSettings with { UseNativeShellIcons = Checked(sender) };

    private void OnToggleCompactDensity(object sender, RoutedEventArgs e) =>
        _vm.AppearanceSettings = _vm.AppearanceSettings with { CompactDensity = Checked(sender) };

    private void OnToggleSnapToEdges(object sender, RoutedEventArgs e) =>
        _vm.WidgetsSettings = _vm.WidgetsSettings with { SnapToEdges = Checked(sender) };

    private void OnToggleDefaultLock(object sender, RoutedEventArgs e) =>
        _vm.WidgetsSettings = _vm.WidgetsSettings with { DefaultLockPosition = Checked(sender) };

    private void OnToggleDefaultTopMost(object sender, RoutedEventArgs e) =>
        _vm.WidgetsSettings = _vm.WidgetsSettings with { DefaultAlwaysOnTop = Checked(sender) };

    private void OnToggleDefaultClickThrough(object sender, RoutedEventArgs e) =>
        _vm.WidgetsSettings = _vm.WidgetsSettings with { DefaultClickThrough = Checked(sender) };

    private void OnDefaultOpacityChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_vm is not null)
            _vm.WidgetsSettings = _vm.WidgetsSettings with { DefaultOpacity = Math.Clamp(e.NewValue, 0.1, 1.0) };
    }

    private void OnToggleClock24h(object sender, RoutedEventArgs e) =>
        _vm.WidgetsSettings = _vm.WidgetsSettings with { ClockUse24Hour = Checked(sender) };

    private void OnToggleClockSeconds(object sender, RoutedEventArgs e) =>
        _vm.WidgetsSettings = _vm.WidgetsSettings with { ClockShowSeconds = Checked(sender) };

    private void OnCalendarFirstDayLostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox tb && !string.IsNullOrWhiteSpace(tb.Text))
            _vm.WidgetsSettings = _vm.WidgetsSettings with { CalendarFirstDayOfWeek = tb.Text.Trim() };
    }

    private void OnWeatherCityLostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox tb && !string.IsNullOrWhiteSpace(tb.Text))
            _vm.WidgetsSettings = _vm.WidgetsSettings with { WeatherCity = tb.Text.Trim() };
    }

    private void OnWeatherUnitsChanged(object sender, SelectionChangedEventArgs e)
    {
        if ((sender as ComboBox)?.SelectedItem is WeatherUnits u)
            _vm.WidgetsSettings = _vm.WidgetsSettings with { WeatherUnits = u };
    }

    private void OnWeatherRefreshLostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox tb && int.TryParse(tb.Text, out int m))
            _vm.WidgetsSettings = _vm.WidgetsSettings with { WeatherRefreshMinutes = Math.Clamp(m, 5, 360) };
    }

    private void OnToggleWeatherAuto(object sender, RoutedEventArgs e) =>
        _vm.WidgetsSettings = _vm.WidgetsSettings with { WeatherAutoLocation = Checked(sender) };

    private void OnDiskDriveLostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox tb && !string.IsNullOrWhiteSpace(tb.Text))
            _vm.WidgetsSettings = _vm.WidgetsSettings with { DiskSelectedDrive = tb.Text.Trim() };
    }

    private void OnToggleCpuTemp(object sender, RoutedEventArgs e) =>
        _vm.MonitoringSettings = _vm.MonitoringSettings with { EnableCpuTemperature = Checked(sender) };

    private void OnToggleDiskActivity(object sender, RoutedEventArgs e) =>
        _vm.MonitoringSettings = _vm.MonitoringSettings with { EnableDiskActivity = Checked(sender) };

    private void OnToggleGpuTelemetry(object sender, RoutedEventArgs e) =>
        _vm.MonitoringSettings = _vm.MonitoringSettings with { EnableGpuTelemetry = Checked(sender) };

    private void OnToggleWifiTelemetry(object sender, RoutedEventArgs e) =>
        _vm.MonitoringSettings = _vm.MonitoringSettings with { EnableWifiTelemetry = Checked(sender) };

    private void OnActiveIntervalLostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox tb && int.TryParse(tb.Text, out int ms))
            _vm.MonitoringSettings = _vm.MonitoringSettings with { ActiveIntervalMs = Math.Clamp(ms, 500, 30000) };
    }

    private void OnIdleIntervalLostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox tb && int.TryParse(tb.Text, out int ms))
            _vm.MonitoringSettings = _vm.MonitoringSettings with { IdleIntervalMs = Math.Clamp(ms, 1000, 60000) };
    }

    private void OnToggleThrottleHidden(object sender, RoutedEventArgs e) =>
        _vm.MonitoringSettings = _vm.MonitoringSettings with { ThrottleWhenHidden = Checked(sender) };

    private void OnSkinZoomChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_vm is not null)
            _vm.CompatibilitySettings = _vm.CompatibilitySettings with { DefaultSkinZoom = Math.Clamp(e.NewValue, 0.25, 4.0) };
    }

    private void OnToggleSuppressHidden(object sender, RoutedEventArgs e) =>
        _vm.CompatibilitySettings = _vm.CompatibilitySettings with { SuppressHiddenSkinUpdates = Checked(sender) };

    private void OnToggleBackupOverwrite(object sender, RoutedEventArgs e) =>
        _vm.CompatibilitySettings = _vm.CompatibilitySettings with { BackupSkinsBeforeOverwrite = Checked(sender) };

    private void OnMaxEntriesLostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox tb && int.TryParse(tb.Text, out int v))
            _vm.CompatibilitySettings = _vm.CompatibilitySettings with { MaxArchiveEntries = Math.Max(100, v) };
    }

    private void OnRuntimeModeChanged(object sender, SelectionChangedEventArgs e)
    {
        if ((sender as ComboBox)?.SelectedItem is RainmeterRuntimeMode mode)
            _vm.CompatibilitySettings = _vm.CompatibilitySettings with { RainmeterRuntimeMode = mode };
    }

    private void OnUpstreamPathLostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox tb)
            _vm.CompatibilitySettings = _vm.CompatibilitySettings with { UpstreamRainmeterExecutablePath = tb.Text.Trim() };
    }

    private void OnToggleScriptApproval(object sender, RoutedEventArgs e) =>
        _vm.CompatibilitySettings = _vm.CompatibilitySettings with { RequireScriptApproval = Checked(sender) };

    private void OnTogglePluginApproval(object sender, RoutedEventArgs e) =>
        _vm.CompatibilitySettings = _vm.CompatibilitySettings with { RequirePluginApproval = Checked(sender) };

    private void OnToggleRunCmdApproval(object sender, RoutedEventArgs e) =>
        _vm.CompatibilitySettings = _vm.CompatibilitySettings with { RequireRunCommandApproval = Checked(sender) };

    private void OnToggleAllowPlugins(object sender, RoutedEventArgs e) =>
        _vm.CompatibilitySettings = _vm.CompatibilitySettings with { AllowThirdPartyPlugins = Checked(sender) };

    private void OnToggleDebugSkins(object sender, RoutedEventArgs e) =>
        _vm.CompatibilitySettings = _vm.CompatibilitySettings with { LogDebugSkinMessages = Checked(sender) };

    private void OnLanguageSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if ((sender as ComboBox)?.SelectedValue is string culture)
            _vm.LocalizationSettings = _vm.LocalizationSettings with { Culture = culture };
    }

    private void OnToggleSystemCulture(object sender, RoutedEventArgs e) =>
        _vm.LocalizationSettings = _vm.LocalizationSettings with { UseSystemCultureForFormatting = Checked(sender) };

    private void OnToggleExtraPacks(object sender, RoutedEventArgs e) =>
        _vm.LocalizationSettings = _vm.LocalizationSettings with { EnableAdditionalLanguagePacks = Checked(sender) };
}
