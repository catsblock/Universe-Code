using UniverseWidgets.Core.Models;

namespace UniverseWidgets.Core.Interfaces;

public interface IAppPaths
{
    string AppDataRoot { get; }
    string SettingsDirectory { get; }
    string LayoutsDirectory { get; }
    string SkinsDirectory { get; }
    string PluginsDirectory { get; }
    string BackupsDirectory { get; }
    string LogsDirectory { get; }
    string UserLocalesDirectory { get; }
    string LocalCacheRoot { get; }
    string WeatherCacheDirectory { get; }
    string WebParserCacheDirectory { get; }
    string TempDirectory { get; }
    bool IsPortableMode { get; }
    void EnsureCreated();
}

public interface IConfigurationStore
{
    Task<T> LoadAsync<T>(string fileName, T fallback, CancellationToken ct = default) where T : class;
    Task SaveAsync<T>(string fileName, T value, CancellationToken ct = default) where T : class;
    Task<string> BackupFileAsync(string fileName, string reason, CancellationToken ct = default);
    Task ExportAllAsync(string destinationZipPath, CancellationToken ct = default);
    Task<int> ImportAllAsync(string sourceZipPath, CancellationToken ct = default);
}

public interface IConfigMigrator<T>
{
    int TargetSchemaVersion { get; }
    T Migrate(int fromSchemaVersion, System.Text.Json.JsonElement rawJson);
}

public interface IAppLogger
{
    event EventHandler<DiagnosticLogEntry>? EntryWritten;
    IReadOnlyList<DiagnosticLogEntry> GetRecentEntries();
    void Log(LogLevel level, string category, string message, Exception? exception = null);
    void Debug(string category, string message) => Log(LogLevel.Debug, category, message);
    void Info(string category, string message) => Log(LogLevel.Info, category, message);
    void Warn(string category, string message) => Log(LogLevel.Warning, category, message);
    void Error(string category, string message, Exception? exception = null) => Log(LogLevel.Error, category, message, exception);
    void ExportToFile(string path);
}

public interface IHardwareTelemetryProvider : IDisposable
{
    HardwareSnapshot Capture(bool includeDiskActivity, bool includeGpuTelemetry, bool includeCpuTemperature, bool includeWifiTelemetry);
}

public interface IHardwareMonitoringService : IDisposable
{
    event EventHandler<HardwareSnapshot>? SnapshotUpdated;
    HardwareSnapshot? LatestSnapshot { get; }
    bool IsPaused { get; }
    void Start();
    void Pause();
    void Resume();
    void SetConsumerVisibility(string consumerId, bool isVisible);
    void UpdateSettings(MonitoringSettings settings);
    HardwareSnapshot PollNow();
}

public interface IWeatherProvider
{
    Task<IReadOnlyList<WeatherLocationResult>> SearchLocationsAsync(string query, CancellationToken ct = default);
    Task<WeatherSnapshot> GetWeatherAsync(double latitude, double longitude, string locationName, WeatherUnits units, int cacheMinutes, bool allowNetwork, CancellationToken ct = default);
}

public interface IStartupService
{
    bool IsEnabled();
    void SetEnabled(bool enabled);
}

public interface IMonitorService
{
    IReadOnlyList<DisplayMonitorInfo> GetMonitors();
    (double X, double Y) ClampToVirtualDesktop(double x, double y, double width, double height);
}

public interface IAudioService
{
    double? GetMasterVolume();
    bool? IsMuted();
    double? GetPeakLevel();
    bool SetMasterVolume(double scalarVolume);
    bool ToggleMute();
    void SendMediaKey(MediaCommand command);
}

public enum MediaCommand
{
    PlayPause,
    NextTrack,
    PreviousTrack,
    Stop
}

public interface ICalendarEventSource
{
    Task<IReadOnlyList<CalendarEventItem>> GetEventsAsync(DateOnly rangeStart, DateOnly rangeEnd, CancellationToken ct = default);
    Task SaveEventAsync(CalendarEventItem item, CancellationToken ct = default);
    Task DeleteEventAsync(string eventId, CancellationToken ct = default);
}

public interface ISecurityPolicyService
{
    bool IsApproved(SecurityPermissionKind kind, string target, string? sha256Digest = null);
    void SetApproval(SecurityPermissionKind kind, string target, string sha256Digest, bool approved, string note = "");
    IReadOnlyList<SecurityApprovalEntry> GetEntries();
    void Revoke(string entryId);
    Task LoadAsync(CancellationToken ct = default);
    Task SaveAsync(CancellationToken ct = default);
}

public interface ILocalizationService
{
    event EventHandler? LanguageChanged;
    string CurrentCulture { get; }
    bool IsRightToLeft { get; }
    IReadOnlyList<LanguagePackDocument> AvailablePacks { get; }
    string GetString(string key);
    string GetFormatted(string key, params object[] args);
    string GetPlural(string key, int count);
    void LoadPacksFromDirectories(IEnumerable<string> directories);
    bool SetCulture(string culture);
}
