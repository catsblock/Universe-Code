namespace UniverseWidgets.Core.Models;

public sealed record CpuSnapshot(
    double UsagePercent,
    double? FrequencyMhz,
    double? TemperatureCelsius,
    int LogicalProcessors,
    string ProcessorName);

public sealed record MemorySnapshot(
    double UsagePercent,
    ulong TotalBytes,
    ulong AvailableBytes,
    ulong UsedBytes);

public sealed record DiskDriveSnapshot(
    string Name,
    string VolumeLabel,
    string DriveFormat,
    ulong TotalBytes,
    ulong FreeBytes,
    ulong UsedBytes,
    double UsagePercent,
    double? ActiveTimePercent,
    double? ReadBytesPerSecond,
    double? WriteBytesPerSecond);

public sealed record GpuSnapshot(
    string AdapterName,
    ulong? DedicatedVideoMemoryBytes,
    ulong? DedicatedVideoMemoryUsedBytes,
    double? UsagePercent,
    double? TemperatureCelsius,
    bool TelemetryAvailable,
    string AvailabilityNote);

public sealed record NetworkAdapterSnapshot(
    string Id,
    string Name,
    string Description,
    bool IsConnected,
    bool IsWireless,
    double DownloadBytesPerSecond,
    double UploadBytesPerSecond,
    long LinkSpeedBitsPerSecond,
    string? WifiSsid,
    int? WifiSignalPercent);

public sealed record BatterySnapshot(
    bool HasBattery,
    bool IsCharging,
    bool IsOnAcPower,
    int? ChargePercent,
    int? EstimatedSecondsRemaining);

public sealed record UptimeSnapshot(TimeSpan Uptime)
{
    public string FormatCompact()
    {
        if (Uptime.TotalHours < 1)
        {
            return $"{Math.Max(0, (int)Uptime.TotalMinutes)}m";
        }

        if (Uptime.TotalDays < 1)
        {
            return $"{(int)Uptime.TotalHours}h {Uptime.Minutes}m";
        }

        return $"{(int)Uptime.TotalDays}d {Uptime.Hours}h {Uptime.Minutes}m";
    }
}

public sealed record HardwareSnapshot(
    DateTimeOffset CapturedUtc,
    CpuSnapshot Cpu,
    MemorySnapshot Memory,
    IReadOnlyList<DiskDriveSnapshot> Disks,
    IReadOnlyList<GpuSnapshot> Gpus,
    IReadOnlyList<NetworkAdapterSnapshot> NetworkAdapters,
    BatterySnapshot Battery,
    UptimeSnapshot Uptime);

public sealed record WeatherLocationResult(
    string Name,
    string Country,
    string Admin1,
    double Latitude,
    double Longitude,
    string Timezone);

public sealed record WeatherSnapshot(
    string LocationName,
    double Latitude,
    double Longitude,
    double Temperature,
    double FeelsLikeTemperature,
    int HumidityPercent,
    double WindSpeed,
    int WindDirectionDegrees,
    double Precipitation,
    double? UvIndex,
    int WeatherCode,
    string ConditionKey,
    string Description,
    DateTimeOffset? Sunrise,
    DateTimeOffset? Sunset,
    WeatherUnits Units,
    DateTimeOffset FetchedUtc,
    bool IsFromCache,
    string ProviderName);

public sealed record DiagnosticLogEntry(
    DateTimeOffset TimestampUtc,
    LogLevel Level,
    string Category,
    string Message,
    string? ExceptionDetail = null);

public sealed record DisplayMonitorInfo(
    string DeviceName,
    bool IsPrimary,
    double Left,
    double Top,
    double Width,
    double Height,
    double WorkLeft,
    double WorkTop,
    double WorkWidth,
    double WorkHeight,
    double DpiScaleX,
    double DpiScaleY);

public sealed record CalendarEventItem(
    string Id,
    string Title,
    DateTimeOffset Start,
    DateTimeOffset? End,
    string Notes);

public sealed record LauncherEntry(
    string Id,
    string Label,
    string TargetPath,
    string Arguments);

public sealed record LanguagePackDocument
{
    public int SchemaVersion { get; init; } = 1;
    public string Culture { get; init; } = "en-US";
    public string DisplayName { get; init; } = "English (US)";
    public string NativeName { get; init; } = "English (US)";
    public bool IsRightToLeft { get; init; }
    public string Author { get; init; } = "CatsBlock Corporation";
    public Dictionary<string, string> Strings { get; init; } = new(StringComparer.Ordinal);
    public Dictionary<string, Dictionary<string, string>> Plurals { get; init; } = new(StringComparer.Ordinal);
}

public sealed record CompatibilityEntry(
    string Category,
    string FeatureName,
    CompatibilityLevel Level,
    string Notes,
    string TestReference);
