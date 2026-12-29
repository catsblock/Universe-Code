using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UniverseWidgets.App.Navigation;
using UniverseWidgets.Application.UseCases;
using UniverseWidgets.Core.Abstractions;
using UniverseWidgets.Core.Contracts;
using UniverseWidgets.Core.Interfaces;
using UniverseWidgets.Core.Models;
using UniverseWidgets.Platform.RuntimeDetection;
using UniverseWidgets.Rainmeter.Compatibility;
using UniverseWidgets.Rainmeter.Configuration;
using UniverseWidgets.Rainmeter.RuntimeHost;
using UniverseWidgets.SkinManager.Explorer;
using UniverseWidgets.SkinManager.Import;
using UniverseWidgets.SkinManager.Library;
using UniverseWidgets.SkinManager.Packager;
using UniverseWidgets.WidgetEngine.Lifecycle;
using UniverseWidgets.WidgetEngine.Runtime;
using UniverseWidgets.Windows.Shell;

namespace UniverseWidgets.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    public IAppPaths Paths { get; }
    public IAppLogger Logger { get; }
    public IConfigurationStore ConfigStore { get; }
    public AppPreferencesUseCase Prefs { get; }
    public ISecurityPolicyService Security { get; }
    public ILocalizationService Localization { get; }
    public IHardwareMonitoringService Monitoring { get; }
    public WidgetRuntimeManager WidgetRuntime { get; }
    public RainmeterSkinDesktopHost SkinHost { get; }
    public IMonitorService Monitors { get; }
    public IStartupService Startup { get; }
    public WindowsShellIconProvider ShellIcons { get; }
    public LayoutManagerService LayoutManager { get; }
    public SkinPackageInstaller SkinInstaller { get; }
    public RmskinPackager SkinPackager { get; }

    public event EventHandler<ThemeMode>? ThemeChangeRequested;

    [ObservableProperty] private AppSection _currentSection = AppSection.Overview;
    [ObservableProperty] private SettingsCategory _selectedSettingsCategory = SettingsCategory.General;
    [ObservableProperty] private int _selectedSkinTab;
    [ObservableProperty] private int _selectedDiagnosticsTab;

    [ObservableProperty] private AppSettings _appSettings;
    [ObservableProperty] private AppearanceSettings _appearanceSettings;
    [ObservableProperty] private WidgetsSettings _widgetsSettings;
    [ObservableProperty] private MonitoringSettings _monitoringSettings;
    [ObservableProperty] private LocalizationSettings _localizationSettings;
    [ObservableProperty] private CompatibilitySettings _compatibilitySettings;

    [ObservableProperty] private bool _isSafeStart;
    [ObservableProperty] private bool _isMonitoringPaused;
    [ObservableProperty] private string _processMemoryText = "0 MB";
    [ObservableProperty] private string _processPrivateMemoryText = "0 MB";
    [ObservableProperty] private string _statusBannerText = string.Empty;

    [ObservableProperty] private HardwareSnapshot? _latestHardware;
    [ObservableProperty] private string _cpuSummary = "Sampling...";
    [ObservableProperty] private string _memorySummary = "Sampling...";
    [ObservableProperty] private string _diskSummary = "Sampling...";
    [ObservableProperty] private string _gpuSummary = "Sampling...";
    [ObservableProperty] private string _networkSummary = "Sampling...";
    [ObservableProperty] private string _batterySummary = "Sampling...";
    [ObservableProperty] private string _uptimeSummary = "Sampling...";

    [ObservableProperty] private WidgetInstanceConfig? _selectedWidgetConfig;
    [ObservableProperty] private double _editX;
    [ObservableProperty] private double _editY;
    [ObservableProperty] private double _editWidth;
    [ObservableProperty] private double _editHeight;
    [ObservableProperty] private double _editOpacity = 0.94;
    [ObservableProperty] private double _editFontSize = 13;
    [ObservableProperty] private double _editCornerRadius = 6;
    [ObservableProperty] private double _editPadding = 12;
    [ObservableProperty] private bool _editLocked;
    [ObservableProperty] private bool _editAlwaysOnTop;
    [ObservableProperty] private bool _editClickThrough;
    [ObservableProperty] private string _editBgHex = "#121417";
    [ObservableProperty] private string _editFgHex = "#EDEFF2";
    [ObservableProperty] private string _editAccentHex = "#5B9BF8";

    [ObservableProperty] private string _skinSearchFilter = string.Empty;
    [ObservableProperty] private SkinExplorerNode? _selectedSkinNode;
    [ObservableProperty] private string _skinPreviewText = string.Empty;
    [ObservableProperty] private string _skinDependenciesText = string.Empty;
    [ObservableProperty] private string _newSkinName = "MySkin";

    [ObservableProperty] private string _importPackagePath = string.Empty;
    [ObservableProperty] private PackageInspectionReport? _importReport;
    [ObservableProperty] private string _importStatusMessage = string.Empty;

    [ObservableProperty] private string _packName = string.Empty;
    [ObservableProperty] private string _packAuthor = "CatsBlock User";
    [ObservableProperty] private string _packVersion = "1.0.0";
    [ObservableProperty] private string _packLicense = "MIT";
    [ObservableProperty] private string _packSourceFolder = string.Empty;
    [ObservableProperty] private string _packOutputPath = string.Empty;
    [ObservableProperty] private string _packHeaderBmp = string.Empty;
    [ObservableProperty] private string _packMinRainmeter = "5.0.0";
    [ObservableProperty] private bool _packMergeSkins;
    [ObservableProperty] private string _packStatusMessage = string.Empty;

    [ObservableProperty] private string _newLayoutName = string.Empty;
    [ObservableProperty] private string _newLayoutDescription = string.Empty;
    [ObservableProperty] private bool _newLayoutRestoreWallpaper;
    [ObservableProperty] private LayoutDocument? _selectedLayout;
    [ObservableProperty] private string _renameLayoutTarget = string.Empty;

    [ObservableProperty] private string _expressionInput = "(12 + 8) * 3";
    [ObservableProperty] private string _expressionResult = string.Empty;

    public int CurrentSectionIndex => (int)CurrentSection;
    public int SelectedSettingsCategoryIndex => (int)SelectedSettingsCategory;

    public IReadOnlyList<WidgetCatalogEntry> WidgetCatalogItems => WidgetCatalog.All;
    public IReadOnlyList<CompatibilityEntry> CompatibilityEntries => RainmeterCompatibilityMatrix.Entries;
    public IReadOnlyList<SettingsCategory> SettingsCategories { get; } = Enum.GetValues<SettingsCategory>();
    public IReadOnlyList<ThemeMode> ThemeModes { get; } = Enum.GetValues<ThemeMode>();
    public IReadOnlyList<WeatherUnits> WeatherUnitOptions { get; } = Enum.GetValues<WeatherUnits>();
    public IReadOnlyList<RainmeterRuntimeMode> RuntimeModes { get; } = Enum.GetValues<RainmeterRuntimeMode>();
    public IReadOnlyList<string> UpdateChannels { get; } = ["stable", "beta"];
    public RuntimeEnvironmentInfo EnvironmentInfo { get; } = RuntimeDetector.Detect();

    public ObservableCollection<WidgetInstanceConfig> ActiveWidgets { get; } = new();
    public ObservableCollection<LoadedRainmeterSkin> LoadedSkins { get; } = new();
    public ObservableCollection<SkinExplorerNode> SkinTreeNodes { get; } = new();
    public ObservableCollection<LayoutDocument> Layouts { get; } = new();
    public ObservableCollection<DiagnosticLogEntry> LogEntries { get; } = new();
    public ObservableCollection<SecurityApprovalEntry> SecurityEntries { get; } = new();
    public ObservableCollection<LanguagePackDocument> AvailableLanguages { get; } = new();

    public MainViewModel(
        IAppPaths paths,
        IAppLogger logger,
        IConfigurationStore configStore,
        AppPreferencesUseCase prefs,
        ISecurityPolicyService security,
        ILocalizationService localization,
        IHardwareMonitoringService monitoring,
        WidgetRuntimeManager widgetRuntime,
        RainmeterSkinDesktopHost skinHost,
        IMonitorService monitors,
        IStartupService startup,
        WindowsShellIconProvider shellIcons,
        LayoutManagerService layoutManager,
        SkinPackageInstaller skinInstaller,
        RmskinPackager skinPackager,
        AppSettings appSettings,
        AppearanceSettings appearanceSettings,
        WidgetsSettings widgetsSettings,
        MonitoringSettings monitoringSettings,
        LocalizationSettings localizationSettings,
        CompatibilitySettings compatibilitySettings,
        bool safeStart)
    {
        Paths = paths;
        Logger = logger;
        ConfigStore = configStore;
        Prefs = prefs;
        Security = security;
        Localization = localization;
        Monitoring = monitoring;
        WidgetRuntime = widgetRuntime;
        SkinHost = skinHost;
        Monitors = monitors;
        Startup = startup;
        ShellIcons = shellIcons;
        LayoutManager = layoutManager;
        SkinInstaller = skinInstaller;
        SkinPackager = skinPackager;

        _appSettings = appSettings;
        _appearanceSettings = appearanceSettings;
        _widgetsSettings = widgetsSettings;
        _monitoringSettings = monitoringSettings;
        _localizationSettings = localizationSettings;
        _compatibilitySettings = compatibilitySettings;
        _isSafeStart = safeStart;
        _isMonitoringPaused = monitoring.IsPaused;

        foreach (var pack in localization.AvailablePacks)
        {
            AvailableLanguages.Add(pack);
        }

        Monitoring.SnapshotUpdated += (_, snap) =>
            System.Windows.Application.Current?.Dispatcher.Invoke(() => ApplyHardwareSnapshot(snap));
        WidgetRuntime.ActiveWidgetsChanged += (_, _) =>
            System.Windows.Application.Current?.Dispatcher.Invoke(SyncActiveWidgetsCollection);
        SkinHost.LoadedSkinsChanged += (_, _) =>
            System.Windows.Application.Current?.Dispatcher.Invoke(SyncLoadedSkinsCollection);
        Logger.EntryWritten += (_, entry) =>
            System.Windows.Application.Current?.Dispatcher.Invoke(() =>
            {
                LogEntries.Insert(0, entry);
                while (LogEntries.Count > 250) LogEntries.RemoveAt(LogEntries.Count - 1);
            });

        foreach (var existing in Logger.GetRecentEntries().Reverse())
        {
            LogEntries.Add(existing);
        }

        RefreshSkinTree();
        RefreshLayouts();
        RefreshSecurityEntries();
        UpdateProcessMemoryReadout();
    }

    public async Task RestoreActiveWidgetsAsync()
    {
        foreach (var cfg in WidgetsSettings.ActiveWidgets)
        {
            await WidgetRuntime.AddWidgetAsync(cfg, showWindow: true);
        }
        SyncActiveWidgetsCollection();
    }

    partial void OnCurrentSectionChanged(AppSection value) =>
        OnPropertyChanged(nameof(CurrentSectionIndex));

    partial void OnSelectedSettingsCategoryChanged(SettingsCategory value) =>
        OnPropertyChanged(nameof(SelectedSettingsCategoryIndex));

    partial void OnSelectedWidgetConfigChanged(WidgetInstanceConfig? value)
    {
        if (value is null) return;
        EditX = value.X;
        EditY = value.Y;
        EditWidth = value.Width;
        EditHeight = value.Height;
        EditOpacity = value.Opacity;
        EditFontSize = value.FontSize;
        EditCornerRadius = value.CornerRadius;
        EditPadding = value.Padding;
        EditLocked = value.IsLocked;
        EditAlwaysOnTop = value.IsAlwaysOnTop;
        EditClickThrough = value.IsClickThrough;
        EditBgHex = value.BackgroundHex;
        EditFgHex = value.ForegroundHex;
        EditAccentHex = value.AccentHex;
    }

    partial void OnSkinSearchFilterChanged(string value) => RefreshSkinTree();

    partial void OnSelectedSkinNodeChanged(SkinExplorerNode? value)
    {
        if (value is null || value.IsDirectory || !File.Exists(value.FullPath))
        {
            SkinPreviewText = string.Empty;
            SkinDependenciesText = string.Empty;
            return;
        }

        try
        {
            if (value.Extension is ".ini" or ".inc" or ".lua" or ".txt" or ".json" or ".svg")
            {
                string raw = RainmeterIniParser.ReadTextDetectEncoding(value.FullPath);
                SkinPreviewText = raw.Length > 8000 ? raw[..8000] + "\n... (truncated)" : raw;
            }
            else
            {
                SkinPreviewText = $"Binary file: {value.Name} ({ByteFormatter.FormatBytes((ulong)value.SizeBytes)})";
            }

            if (value.Extension is ".ini" or ".inc")
            {
                var deps = SkinExplorerService.InspectSkinDependencies(value.FullPath);
                SkinDependenciesText = deps.Count == 0 ? "No external directives detected." : string.Join(Environment.NewLine, deps);
            }
            else
            {
                SkinDependenciesText = string.Empty;
            }
        }
        catch (Exception ex)
        {
            SkinPreviewText = ex.Message;
        }
    }

    [RelayCommand]
    public void Navigate(AppSection section) => CurrentSection = section;

    [RelayCommand]
    public void SelectSettingsCategory(SettingsCategory category) => SelectedSettingsCategory = category;

    [RelayCommand]
    public async Task AddWidgetAsync(WidgetKind kind)
    {
        int offset = ActiveWidgets.Count * 24;
        var cfg = WidgetCatalog.CreateDefaultConfig(kind, 80 + offset, 80 + offset) with
        {
            Opacity = WidgetsSettings.DefaultOpacity,
            IsLocked = WidgetsSettings.DefaultLockPosition,
            IsAlwaysOnTop = WidgetsSettings.DefaultAlwaysOnTop,
            IsClickThrough = WidgetsSettings.DefaultClickThrough
        };
        await WidgetRuntime.AddWidgetAsync(cfg, showWindow: true);
        await PersistActiveWidgetsAsync();
        SelectedWidgetConfig = cfg;
        StatusBannerText = $"Added widget: {kind}";
    }

    [RelayCommand]
    public async Task RemoveSelectedWidgetAsync()
    {
        if (SelectedWidgetConfig is null) return;
        WidgetRuntime.RemoveWidget(SelectedWidgetConfig.Id);
        await PersistActiveWidgetsAsync();
        SelectedWidgetConfig = ActiveWidgets.FirstOrDefault();
    }

    [RelayCommand]
    public async Task ToggleSelectedWidgetVisibilityAsync()
    {
        if (SelectedWidgetConfig is null) return;
        var updated = SelectedWidgetConfig with { IsVisible = !SelectedWidgetConfig.IsVisible };
        WidgetRuntime.UpdateWidgetConfig(updated);
        SelectedWidgetConfig = updated;
        await PersistActiveWidgetsAsync();
    }

    [RelayCommand]
    public async Task ApplyWidgetInspectorAsync()
    {
        if (SelectedWidgetConfig is null) return;
        var updated = SelectedWidgetConfig with
        {
            X = EditX,
            Y = EditY,
            Width = Math.Max(140, EditWidth),
            Height = Math.Max(70, EditHeight),
            Opacity = Math.Clamp(EditOpacity, 0.1, 1.0),
            FontSize = Math.Clamp(EditFontSize, 9, 48),
            CornerRadius = Math.Clamp(EditCornerRadius, 0, 24),
            Padding = Math.Clamp(EditPadding, 0, 32),
            IsLocked = EditLocked,
            IsAlwaysOnTop = EditAlwaysOnTop,
            IsClickThrough = EditClickThrough,
            BackgroundHex = EditBgHex,
            ForegroundHex = EditFgHex,
            AccentHex = EditAccentHex
        };
        WidgetRuntime.UpdateWidgetConfig(updated);
        SelectedWidgetConfig = updated;
        await PersistActiveWidgetsAsync();
        StatusBannerText = "Widget configuration applied.";
    }

    [RelayCommand]
    public async Task RefreshAllAsync()
    {
        Monitoring.PollNow();
        await WidgetRuntime.RefreshAllAsync();
        SkinHost.RefreshAll();
        RefreshSkinTree();
        UpdateProcessMemoryReadout();
        StatusBannerText = "Refreshed widgets, skins, and telemetry.";
    }

    [RelayCommand]
    public void PauseMonitoring()
    {
        Monitoring.Pause();
        IsMonitoringPaused = true;
    }

    [RelayCommand]
    public void ResumeMonitoring()
    {
        Monitoring.Resume();
        IsMonitoringPaused = false;
    }

    [RelayCommand]
    public void PollNow()
    {
        var snap = Monitoring.PollNow();
        ApplyHardwareSnapshot(snap);
    }

    [RelayCommand]
    public void RefreshSkinTree()
    {
        SkinTreeNodes.Clear();
        foreach (var node in SkinExplorerService.BuildTree(Paths.SkinsDirectory, ShellIcons, SkinSearchFilter))
        {
            SkinTreeNodes.Add(node);
        }
    }

    [RelayCommand]
    public void LoadSelectedSkin()
    {
        if (SelectedSkinNode is null || SelectedSkinNode.IsDirectory || !SelectedSkinNode.Extension.Equals(".ini", StringComparison.OrdinalIgnoreCase))
        {
            StatusBannerText = "Select a .ini skin file to load.";
            return;
        }

        var loaded = SkinHost.LoadSkin(SelectedSkinNode.FullPath, new SkinPlacementState
        {
            Zoom = CompatibilitySettings.DefaultSkinZoom
        });
        StatusBannerText = $"Loaded skin: {loaded.ConfigRelativePath}";
    }

    [RelayCommand]
    public void UnloadSelectedSkin()
    {
        if (SelectedSkinNode is null) return;
        if (SkinHost.UnloadSkin(SelectedSkinNode.FullPath))
        {
            StatusBannerText = $"Unloaded skin: {SelectedSkinNode.Name}";
        }
    }

    [RelayCommand]
    public void CreateNewSkin()
    {
        string iniPath = RainmeterSkinTemplateGenerator.CreateStarterSkin(Paths.SkinsDirectory, NewSkinName);
        RefreshSkinTree();
        StatusBannerText = $"Created skin: {Path.GetFileName(iniPath)}";
    }

    [RelayCommand]
    public void OpenSelectedSkinInExplorer()
    {
        WindowsWallpaperService.RevealInExplorer(SelectedSkinNode?.FullPath ?? Paths.SkinsDirectory);
    }

    [RelayCommand]
    public void OpenSelectedSkinSourceFile()
    {
        if (SelectedSkinNode is not null && !SelectedSkinNode.IsDirectory)
        {
            WindowsWallpaperService.OpenWithDefaultApp(SelectedSkinNode.FullPath);
        }
    }

    [RelayCommand]
    public void OpenLogsFolder() => WindowsWallpaperService.RevealInExplorer(Paths.LogsDirectory);

    [RelayCommand]
    public void OpenSettingsFolder() => WindowsWallpaperService.RevealInExplorer(Paths.SettingsDirectory);

    [RelayCommand]
    public void InspectImportPackage()
    {
        if (string.IsNullOrWhiteSpace(ImportPackagePath))
        {
            ImportStatusMessage = "Select a package file or skin folder first.";
            return;
        }

        ImportReport = SkinInstaller.InspectAny(ImportPackagePath);
        ImportStatusMessage = ImportReport.IsValidPackage
            ? $"Valid {ImportReport.PackageFormat}: {ImportReport.Name} v{ImportReport.Version} ({ImportReport.EntryCount} entries)"
            : $"Rejected: {ImportReport.ValidationError}";
    }

    [RelayCommand]
    public void InstallImportPackage()
    {
        if (string.IsNullOrWhiteSpace(ImportPackagePath))
        {
            ImportStatusMessage = "Select a package file or skin folder first.";
            return;
        }

        var result = SkinInstaller.Install(
            ImportPackagePath,
            CompatibilitySettings.BackupSkinsBeforeOverwrite,
            mergeSkins: false,
            CompatibilitySettings.MaxArchiveExtractedBytes,
            CompatibilitySettings.MaxArchiveEntries);

        ImportStatusMessage = result.Message;
        if (result.Success)
        {
            RefreshSkinTree();
        }
    }

    [RelayCommand]
    public void CreateRmskinPackage()
    {
        if (string.IsNullOrWhiteSpace(PackSourceFolder) || string.IsNullOrWhiteSpace(PackOutputPath) || string.IsNullOrWhiteSpace(PackName))
        {
            PackStatusMessage = "Package name, source folder, and output path are required.";
            return;
        }

        var rootName = new DirectoryInfo(PackSourceFolder).Name;
        var req = new SkinPackagerRequest(
            PackName, PackAuthor, PackVersion, PackLicense, rootName, PackSourceFolder,
            PackOutputPath, string.IsNullOrWhiteSpace(PackHeaderBmp) ? null : PackHeaderBmp,
            PackMinRainmeter, PackMergeSkins, false, null,
            Array.Empty<string>(), Array.Empty<string>(),
            new Dictionary<string, (string?, string?)>());

        var result = SkinPackager.CreatePackage(req);
        PackStatusMessage = result.Message;
    }

    [RelayCommand]
    public void RefreshLayouts()
    {
        Layouts.Clear();
        foreach (var l in LayoutManager.ListLayouts())
        {
            Layouts.Add(l);
        }
    }

    [RelayCommand]
    public async Task SaveCurrentLayoutAsync()
    {
        string name = string.IsNullOrWhiteSpace(NewLayoutName) ? AppSettings.ActiveLayoutName : NewLayoutName.Trim();
        var doc = new LayoutDocument
        {
            Name = name,
            Description = NewLayoutDescription,
            WallpaperPath = WindowsWallpaperService.GetCurrentWallpaperPath(),
            RestoreWallpaper = NewLayoutRestoreWallpaper,
            Widgets = WidgetRuntime.GetActiveConfigs().ToList(),
            Skins = SkinHost.ExportPlacementStates().ToList()
        };
        LayoutManager.SaveLayout(doc, backupIfExists: true);
        AppSettings = AppSettings with { ActiveLayoutName = name };
        await Prefs.SaveAppAsync(AppSettings);
        RefreshLayouts();
        StatusBannerText = $"Saved layout '{name}'.";
    }

    [RelayCommand]
    public async Task RestoreSelectedLayoutAsync()
    {
        if (SelectedLayout is null) return;
        await RestoreLayoutByNameAsync(SelectedLayout.Name);
    }

    public async Task RestoreLayoutByNameAsync(string name)
    {
        var doc = LayoutManager.LoadLayout(name);
        if (doc is null) return;

        WidgetRuntime.ClearAll();
        foreach (var w in doc.Widgets)
        {
            await WidgetRuntime.AddWidgetAsync(w, showWindow: true);
        }
        await PersistActiveWidgetsAsync();

        SkinHost.UnloadAll();
        foreach (var skinState in doc.Skins)
        {
            string candidate = Path.Combine(Paths.SkinsDirectory, skinState.ConfigRelativePath.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(candidate))
            {
                SkinHost.LoadSkin(candidate, skinState);
            }
        }

        if (doc.RestoreWallpaper && !string.IsNullOrWhiteSpace(doc.WallpaperPath))
        {
            WindowsWallpaperService.SetWallpaperPath(doc.WallpaperPath);
        }

        AppSettings = AppSettings with { ActiveLayoutName = doc.Name };
        await Prefs.SaveAppAsync(AppSettings);
        StatusBannerText = $"Restored layout '{doc.Name}'.";
    }

    [RelayCommand]
    public void DuplicateSelectedLayout()
    {
        if (SelectedLayout is null) return;
        LayoutManager.DuplicateLayout(SelectedLayout.Name, $"{SelectedLayout.Name} Copy");
        RefreshLayouts();
    }

    [RelayCommand]
    public void RenameSelectedLayout()
    {
        if (SelectedLayout is null || string.IsNullOrWhiteSpace(RenameLayoutTarget)) return;
        LayoutManager.RenameLayout(SelectedLayout.Name, RenameLayoutTarget.Trim());
        RenameLayoutTarget = string.Empty;
        RefreshLayouts();
    }

    [RelayCommand]
    public void DeleteSelectedLayout()
    {
        if (SelectedLayout is null) return;
        LayoutManager.DeleteLayout(SelectedLayout.Name);
        SelectedLayout = null;
        RefreshLayouts();
    }

    [RelayCommand]
    public void BackupSelectedLayout()
    {
        if (SelectedLayout is null) return;
        string path = LayoutManager.BackupLayout(SelectedLayout.Name);
        StatusBannerText = $"Backed up layout to {Path.GetFileName(path)}";
    }

    [RelayCommand]
    public async Task SaveAllSettingsAsync()
    {
        await Prefs.SaveAppAsync(AppSettings);
        await Prefs.SaveAppearanceAsync(AppearanceSettings);
        await Prefs.SaveWidgetsAsync(WidgetsSettings);
        await Prefs.SaveMonitoringAsync(MonitoringSettings);
        await Prefs.SaveLocalizationAsync(LocalizationSettings);
        await Prefs.SaveCompatibilityAsync(CompatibilitySettings);

        Startup.SetEnabled(AppSettings.StartWithWindows);
        Monitoring.UpdateSettings(MonitoringSettings);
        WidgetRuntime.UpdateSettings(WidgetsSettings, AppearanceSettings.ReducedMotion);
        Localization.SetCulture(LocalizationSettings.Culture);
        ThemeChangeRequested?.Invoke(this, AppearanceSettings.ThemeMode);
        StatusBannerText = Localization.GetString("Settings.SavedNotice");
    }

    [RelayCommand]
    public async Task ResetSettingsCategoryAsync()
    {
        switch (SelectedSettingsCategory)
        {
            case SettingsCategory.Appearance: AppearanceSettings = new AppearanceSettings(); break;
            case SettingsCategory.Performance: MonitoringSettings = new MonitoringSettings(); break;
            case SettingsCategory.Localization: LocalizationSettings = new LocalizationSettings(); break;
            case SettingsCategory.RainmeterCompatibility:
            case SettingsCategory.Plugins:
            case SettingsCategory.SkinEngine: CompatibilitySettings = new CompatibilitySettings(); break;
            default: AppSettings = new AppSettings(); break;
        }
        await SaveAllSettingsAsync();
    }

    [RelayCommand]
    public void EvaluateExpression()
    {
        ExpressionResult = RainmeterMathParser.TryEvaluate(ExpressionInput, out double val)
            ? val.ToString(System.Globalization.CultureInfo.InvariantCulture)
            : "Invalid expression";
    }

    [RelayCommand]
    public async Task RevokePermissionAsync(SecurityApprovalEntry? entry)
    {
        if (entry is null) return;
        Security.Revoke(entry.Id);
        await Security.SaveAsync();
        RefreshSecurityEntries();
    }

    public void RefreshSecurityEntries()
    {
        SecurityEntries.Clear();
        foreach (var e in Security.GetEntries())
        {
            SecurityEntries.Add(e);
        }
    }

    private void SyncActiveWidgetsCollection()
    {
        ActiveWidgets.Clear();
        foreach (var cfg in WidgetRuntime.GetActiveConfigs())
        {
            ActiveWidgets.Add(cfg);
        }
    }

    private void SyncLoadedSkinsCollection()
    {
        LoadedSkins.Clear();
        foreach (var s in SkinHost.GetLoadedSkins())
        {
            LoadedSkins.Add(s);
        }
    }

    private async Task PersistActiveWidgetsAsync()
    {
        WidgetsSettings = WidgetsSettings with { ActiveWidgets = WidgetRuntime.GetActiveConfigs().ToList() };
        await Prefs.SaveWidgetsAsync(WidgetsSettings);
    }

    private void ApplyHardwareSnapshot(HardwareSnapshot snap)
    {
        LatestHardware = snap;
        string cpuTemp = snap.Cpu.TemperatureCelsius.HasValue ? $"{snap.Cpu.TemperatureCelsius:F0} C" : Localization.GetString("Status.Unavailable");
        string cpuFreq = snap.Cpu.FrequencyMhz.HasValue ? $"{snap.Cpu.FrequencyMhz / 1000.0:F2} GHz" : Localization.GetString("Status.Unavailable");
        CpuSummary = $"{snap.Cpu.UsagePercent:F1}% | {cpuFreq} | {cpuTemp}";
        MemorySummary = $"{snap.Memory.UsagePercent:F1}% ({ByteFormatter.FormatBytes(snap.Memory.UsedBytes)} / {ByteFormatter.FormatBytes(snap.Memory.TotalBytes)})";
        var primaryDisk = snap.Disks.FirstOrDefault();
        DiskSummary = primaryDisk is not null
            ? $"{primaryDisk.Name} {primaryDisk.UsagePercent:F1}% ({ByteFormatter.FormatBytes(primaryDisk.FreeBytes)} free)"
            : Localization.GetString("Status.Unavailable");
        var gpu = snap.Gpus.FirstOrDefault();
        GpuSummary = gpu is not null
            ? $"{gpu.AdapterName} | {(gpu.UsagePercent.HasValue ? $"{gpu.UsagePercent:F1}%" : Localization.GetString("Status.Unavailable"))} | {(gpu.DedicatedVideoMemoryBytes.HasValue ? ByteFormatter.FormatBytes(gpu.DedicatedVideoMemoryBytes.Value) : "N/A")}"
            : Localization.GetString("Status.Unavailable");
        var net = snap.NetworkAdapters.FirstOrDefault(a => a.IsConnected);
        NetworkSummary = net is not null
            ? $"{net.Name} | D {ByteFormatter.FormatRate(net.DownloadBytesPerSecond)} / U {ByteFormatter.FormatRate(net.UploadBytesPerSecond)}"
            : Localization.GetString("Monitoring.Disconnected");
        BatterySummary = snap.Battery.HasBattery
            ? $"{snap.Battery.ChargePercent}% ({(snap.Battery.IsCharging ? Localization.GetString("Monitoring.Charging") : Localization.GetString("Monitoring.OnBattery"))})"
            : Localization.GetString("Monitoring.NoBattery");
        UptimeSummary = snap.Uptime.FormatCompact();
        UpdateProcessMemoryReadout();
    }

    private void UpdateProcessMemoryReadout()
    {
        using var proc = Process.GetCurrentProcess();
        ProcessMemoryText = ByteFormatter.FormatBytes((ulong)proc.WorkingSet64);
        ProcessPrivateMemoryText = ByteFormatter.FormatBytes((ulong)proc.PrivateMemorySize64);
    }
}
