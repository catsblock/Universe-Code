namespace UniverseWidgets.Core.Models;

public sealed record AppSettings
{
    public int SchemaVersion { get; init; } = 1;
    public bool StartWithWindows { get; init; } = true;
    public bool StartMinimizedToTray { get; init; } = true;
    public bool CloseMainWindowToTray { get; init; } = true;
    public bool SafeStartLastRun { get; init; }
    public string ActiveLayoutName { get; init; } = "Default";
    public bool EnableAutomaticUpdatesCheck { get; init; }
    public string UpdateChannel { get; init; } = "stable";
    public bool AllowWebParserNetwork { get; init; } = true;
    public bool AllowWeatherNetwork { get; init; } = true;
    public bool TelemetryOptIn { get; init; }
    public bool AutoRefreshSkinsOnFileChange { get; init; } = true;
    public bool EnableGameMode { get; init; } = true;
    public List<string> GameModeProcessNames { get; init; } = new();
}

public sealed record AppearanceSettings
{
    public int SchemaVersion { get; init; } = 1;
    public ThemeMode ThemeMode { get; init; } = ThemeMode.Dark;
    public string AccentHex { get; init; } = "#5B9BF8";
    public string UiFontFamily { get; init; } = "Segoe UI Variable Text, Segoe UI";
    public bool ReducedMotion { get; init; }
    public bool UseNativeShellIcons { get; init; } = true;
    public bool CompactDensity { get; init; }
}

public sealed record WidgetInstanceConfig
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public WidgetKind Kind { get; init; }
    public string Title { get; init; } = string.Empty;
    public double X { get; init; } = 80;
    public double Y { get; init; } = 80;
    public double Width { get; init; } = 280;
    public double Height { get; init; } = 140;
    public string MonitorDeviceName { get; init; } = string.Empty;
    public bool IsVisible { get; init; } = true;
    public bool IsLocked { get; init; }
    public bool IsAlwaysOnTop { get; init; }
    public bool IsClickThrough { get; init; }
    public double Opacity { get; init; } = 0.94;
    public string FontFamily { get; init; } = "Segoe UI Variable Text, Segoe UI";
    public double FontSize { get; init; } = 13;
    public string ForegroundHex { get; init; } = "#EDEFF2";
    public string AccentHex { get; init; } = "#5B9BF8";
    public string BackgroundHex { get; init; } = "#121417";
    public string BorderHex { get; init; } = "#2A2F37";
    public double BorderThickness { get; init; } = 1;
    public double CornerRadius { get; init; } = 6;
    public double Padding { get; init; } = 12;
    public double Spacing { get; init; } = 6;
    public WidgetAlignment Alignment { get; init; } = WidgetAlignment.Left;
    public Dictionary<string, string> Options { get; init; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed record WidgetsSettings
{
    public int SchemaVersion { get; init; } = 1;
    public double DefaultOpacity { get; init; } = 0.94;
    public bool DefaultLockPosition { get; init; }
    public bool DefaultAlwaysOnTop { get; init; }
    public bool DefaultClickThrough { get; init; }
    public bool SnapToEdges { get; init; } = true;
    public int SnapThresholdPixels { get; init; } = 12;
    public bool ClockUse24Hour { get; init; } = true;
    public bool ClockShowSeconds { get; init; } = true;
    public string CalendarFirstDayOfWeek { get; init; } = "Monday";
    public WeatherUnits WeatherUnits { get; init; } = WeatherUnits.Metric;
    public int WeatherRefreshMinutes { get; init; } = 20;
    public bool WeatherAutoLocation { get; init; }
    public string WeatherCity { get; init; } = "Sao Paulo";
    public double WeatherLatitude { get; init; } = -23.5505;
    public double WeatherLongitude { get; init; } = -46.6333;
    public string DiskSelectedDrive { get; init; } = "C:\\";
    public string NetworkSelectedAdapterId { get; init; } = string.Empty;
    public List<WidgetInstanceConfig> ActiveWidgets { get; init; } = new();
}

public sealed record MonitoringSettings
{
    public int SchemaVersion { get; init; } = 1;
    public bool Enabled { get; init; } = true;
    public int ActiveIntervalMs { get; init; } = 1000;
    public int IdleIntervalMs { get; init; } = 5000;
    public int HistorySampleCount { get; init; } = 60;
    public bool EnableCpuTemperature { get; init; } = true;
    public bool EnableGpuTelemetry { get; init; } = true;
    public bool EnableDiskActivity { get; init; } = true;
    public bool EnableWifiTelemetry { get; init; } = true;
    public bool ThrottleWhenHidden { get; init; } = true;
}

public sealed record LocalizationSettings
{
    public int SchemaVersion { get; init; } = 1;
    public string Culture { get; init; } = "en-US";
    public bool UseSystemCultureForFormatting { get; init; } = true;
    public bool EnableAdditionalLanguagePacks { get; init; } = true;
}

public sealed record CompatibilitySettings
{
    public int SchemaVersion { get; init; } = 1;
    public RainmeterRuntimeMode RainmeterRuntimeMode { get; init; } = RainmeterRuntimeMode.Managed;
    public string UpstreamRainmeterExecutablePath { get; init; } = string.Empty;
    public double DefaultSkinZoom { get; init; } = 1.0;
    public bool SuppressHiddenSkinUpdates { get; init; } = true;
    public bool RequireScriptApproval { get; init; } = true;
    public bool RequirePluginApproval { get; init; } = true;
    public bool RequireRunCommandApproval { get; init; } = true;
    public bool AllowThirdPartyPlugins { get; init; }
    public bool BackupSkinsBeforeOverwrite { get; init; } = true;
    public bool PreserveVariablesOnMerge { get; init; } = true;
    public bool LogDebugSkinMessages { get; init; }
    public long MaxArchiveExtractedBytes { get; init; } = 536_870_912;
    public int MaxArchiveEntries { get; init; } = 10_000;
}

public sealed record SecurityApprovalEntry
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public SecurityPermissionKind Kind { get; init; }
    public string Target { get; init; } = string.Empty;
    public string Sha256Digest { get; init; } = string.Empty;
    public bool IsApproved { get; init; }
    public DateTimeOffset UpdatedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string Note { get; init; } = string.Empty;
}

public sealed record SkinPlacementState
{
    public string ConfigRelativePath { get; init; } = string.Empty;
    public string VariantIniName { get; init; } = string.Empty;
    public double X { get; init; }
    public double Y { get; init; }
    public double Zoom { get; init; } = 1.0;
    public bool IsVisible { get; init; } = true;
    public bool IsAlwaysOnTop { get; init; }
    public bool IsClickThrough { get; init; }
    public bool IsDraggable { get; init; } = true;
    public double Opacity { get; init; } = 1.0;
    public int ZPosition { get; init; }
}

public sealed record LayoutDocument
{
    public int SchemaVersion { get; init; } = 1;
    public string Name { get; init; } = "Default";
    public string Description { get; init; } = string.Empty;
    public DateTimeOffset CreatedUtc { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? WallpaperPath { get; init; }
    public bool RestoreWallpaper { get; init; }
    public List<WidgetInstanceConfig> Widgets { get; init; } = new();
    public List<SkinPlacementState> Skins { get; init; } = new();
}
