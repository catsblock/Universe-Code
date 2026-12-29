using System.Globalization;
using System.Text.Json;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UniverseWidgets.Core.Abstractions;
using UniverseWidgets.Core.Interfaces;
using UniverseWidgets.Core.Models;
using UniverseWidgets.Windows.Shell;

namespace UniverseWidgets.WidgetEngine.Runtime;

public sealed class ClockWidgetViewModel : WidgetViewModelBase
{
    private readonly WidgetsSettings _settings;

    public ClockWidgetViewModel(WidgetInstanceConfig config, WidgetsSettings settings) : base(config)
    {
        _settings = settings;
    }

    public override Task RefreshAsync(CancellationToken ct = default)
    {
        var now = DateTime.Now;
        bool use24h = Config.Options.TryGetValue("Use24Hour", out var v24) ? bool.Parse(v24) : _settings.ClockUse24Hour;
        bool showSec = Config.Options.TryGetValue("ShowSeconds", out var vs) ? bool.Parse(vs) : _settings.ClockShowSeconds;
        string fmt = use24h ? (showSec ? "HH:mm:ss" : "HH:mm") : (showSec ? "hh:mm:ss tt" : "hh:mm tt");

        PrimaryText = now.ToString(fmt, CultureInfo.CurrentCulture);
        SecondaryText = TimeZoneInfo.Local.StandardName;

        if (Config.Options.TryGetValue("WorldZones", out var zonesCsv) && !string.IsNullOrWhiteSpace(zonesCsv))
        {
            var lines = new List<string>();
            foreach (var rawId in zonesCsv.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                try
                {
                    var tz = TimeZoneInfo.FindSystemTimeZoneById(rawId);
                    var worldNow = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, tz);
                    lines.Add($"{tz.Id}: {worldNow.ToString(use24h ? "HH:mm" : "hh:mm tt", CultureInfo.CurrentCulture)}");
                }
                catch
                {
                }
            }

            DetailText = string.Join("  |  ", lines);
        }
        else
        {
            DetailText = now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        SetReady();
        return Task.CompletedTask;
    }
}

public sealed class DateWidgetViewModel : WidgetViewModelBase
{
    public DateWidgetViewModel(WidgetInstanceConfig config) : base(config) { }

    public override Task RefreshAsync(CancellationToken ct = default)
    {
        var now = DateTime.Now;
        PrimaryText = now.ToString("dddd", CultureInfo.CurrentCulture);
        SecondaryText = now.ToString("MMMM d, yyyy", CultureInfo.CurrentCulture);
        DetailText = $"Week {ISOWeek.GetWeekOfYear(now)}";
        SetReady();
        return Task.CompletedTask;
    }
}

public enum CalendarViewMode { Monthly, Weekly, Daily }

public sealed partial class CalendarWidgetViewModel : WidgetViewModelBase
{
    private readonly ICalendarEventSource? _events;
    private readonly WidgetsSettings _settings;

    [ObservableProperty] private DateOnly _anchorDate = DateOnly.FromDateTime(DateTime.Today);
    [ObservableProperty] private CalendarViewMode _viewMode = CalendarViewMode.Monthly;
    [ObservableProperty] private string _headerTitle = string.Empty;
    [ObservableProperty] private string _weekdayHeader = string.Empty;
    [ObservableProperty] private string _eventsSummary = string.Empty;

    public CalendarWidgetViewModel(WidgetInstanceConfig config, WidgetsSettings settings, ICalendarEventSource? events = null) : base(config)
    {
        _settings = settings;
        _events = events;
    }

    public DayOfWeek FirstDayOfWeek =>
        Enum.TryParse<DayOfWeek>(_settings.CalendarFirstDayOfWeek, true, out var d) ? d : DayOfWeek.Monday;

    [RelayCommand]
    public async Task PreviousPeriodAsync()
    {
        AnchorDate = ViewMode switch
        {
            CalendarViewMode.Monthly => AnchorDate.AddMonths(-1),
            CalendarViewMode.Weekly => AnchorDate.AddDays(-7),
            _ => AnchorDate.AddDays(-1)
        };
        await RefreshAsync();
    }

    [RelayCommand]
    public async Task NextPeriodAsync()
    {
        AnchorDate = ViewMode switch
        {
            CalendarViewMode.Monthly => AnchorDate.AddMonths(1),
            CalendarViewMode.Weekly => AnchorDate.AddDays(7),
            _ => AnchorDate.AddDays(1)
        };
        await RefreshAsync();
    }

    [RelayCommand]
    public async Task GoTodayAsync()
    {
        AnchorDate = DateOnly.FromDateTime(DateTime.Today);
        await RefreshAsync();
    }

    [RelayCommand]
    public async Task CycleViewModeAsync()
    {
        ViewMode = ViewMode switch
        {
            CalendarViewMode.Monthly => CalendarViewMode.Weekly,
            CalendarViewMode.Weekly => CalendarViewMode.Daily,
            _ => CalendarViewMode.Monthly
        };
        await RefreshAsync();
    }

    public override async Task RefreshAsync(CancellationToken ct = default)
    {
        var ci = CultureInfo.CurrentCulture;
        var dt = AnchorDate.ToDateTime(TimeOnly.MinValue);
        HeaderTitle = ViewMode switch
        {
            CalendarViewMode.Monthly => dt.ToString("MMMM yyyy", ci),
            CalendarViewMode.Weekly => $"Week {ISOWeek.GetWeekOfYear(dt)} - {dt:MMM yyyy}",
            _ => dt.ToString("dddd, MMMM d, yyyy", ci)
        };

        var names = ci.DateTimeFormat.AbbreviatedDayNames;
        int startIdx = (int)FirstDayOfWeek;
        WeekdayHeader = string.Join("  ", Enumerable.Range(0, 7).Select(i => names[(startIdx + i) % 7]));

        if (ViewMode == CalendarViewMode.Monthly)
        {
            var first = new DateOnly(AnchorDate.Year, AnchorDate.Month, 1);
            int days = DateTime.DaysInMonth(AnchorDate.Year, AnchorDate.Month);
            int lead = ((int)first.DayOfWeek - startIdx + 7) % 7;
            var lines = new List<string>();
            var cells = Enumerable.Repeat("  ", lead).ToList();
            for (int d = 1; d <= days; d++)
            {
                cells.Add(d == DateTime.Today.Day && AnchorDate.Month == DateTime.Today.Month && AnchorDate.Year == DateTime.Today.Year
                    ? $"[{d:D2}]"
                    : $" {d:D2} ");
            }
            for (int i = 0; i < cells.Count; i += 7)
            {
                lines.Add(string.Join(" ", cells.Skip(i).Take(7)));
            }
            PrimaryText = string.Join(Environment.NewLine, lines);
        }
        else if (ViewMode == CalendarViewMode.Weekly)
        {
            int offset = ((int)AnchorDate.DayOfWeek - startIdx + 7) % 7;
            var start = AnchorDate.AddDays(-offset);
            PrimaryText = string.Join("   ", Enumerable.Range(0, 7).Select(i =>
            {
                var d = start.AddDays(i);
                return d == DateOnly.FromDateTime(DateTime.Today) ? $"[{d:dd}]" : $"{d:dd}";
            }));
        }
        else
        {
            PrimaryText = AnchorDate.ToString("dd MMMM yyyy", ci);
        }

        SecondaryText = HeaderTitle;

        if (_events is not null)
        {
            var rangeStart = AnchorDate.AddDays(-14);
            var rangeEnd = AnchorDate.AddDays(14);
            var items = await _events.GetEventsAsync(rangeStart, rangeEnd, ct).ConfigureAwait(false);
            EventsSummary = items.Count == 0
                ? "No local events"
                : string.Join(" | ", items.Take(3).Select(e => $"{e.Start:MM/dd} {e.Title}"));
            DetailText = EventsSummary;
        }
        else
        {
            DetailText = $"Today: {DateTime.Today:d}";
        }

        SetReady();
    }
}

public sealed class CpuWidgetViewModel : WidgetViewModelBase
{
    private readonly RingBuffer<double> _history = new(48);

    public CpuWidgetViewModel(WidgetInstanceConfig config) : base(config) { }

    public override Task RefreshAsync(CancellationToken ct = default)
    {
        if (VisualState == WidgetVisualState.Loading)
        {
            StatusMessage = "Waiting for CPU sample";
        }
        return Task.CompletedTask;
    }

    public override void OnHardwareSnapshot(HardwareSnapshot snapshot)
    {
        _history.Push(snapshot.Cpu.UsagePercent);
        ProgressValue = snapshot.Cpu.UsagePercent;
        PrimaryText = $"{snapshot.Cpu.UsagePercent:F1}%";
        var parts = new List<string>();
        if (snapshot.Cpu.FrequencyMhz.HasValue)
        {
            parts.Add($"{snapshot.Cpu.FrequencyMhz.Value / 1000.0:F2} GHz");
        }
        if (snapshot.Cpu.TemperatureCelsius.HasValue)
        {
            parts.Add($"{snapshot.Cpu.TemperatureCelsius.Value:F0} C");
        }
        else
        {
            parts.Add("Temp unavailable");
        }
        SecondaryText = string.Join("  |  ", parts);
        DetailText = snapshot.Cpu.ProcessorName;
        SparklineGeometry = BuildSparkline(_history.ToArray(), Math.Max(140, Config.Width - 28), 38, 100);
        SetReady();
    }
}

public sealed class MemoryWidgetViewModel : WidgetViewModelBase
{
    private readonly RingBuffer<double> _history = new(48);

    public MemoryWidgetViewModel(WidgetInstanceConfig config) : base(config) { }

    public override Task RefreshAsync(CancellationToken ct = default) => Task.CompletedTask;

    public override void OnHardwareSnapshot(HardwareSnapshot snapshot)
    {
        _history.Push(snapshot.Memory.UsagePercent);
        ProgressValue = snapshot.Memory.UsagePercent;
        PrimaryText = $"{snapshot.Memory.UsagePercent:F1}%";
        SecondaryText = $"{ByteFormatter.FormatBytes(snapshot.Memory.UsedBytes)} / {ByteFormatter.FormatBytes(snapshot.Memory.TotalBytes)}";
        DetailText = $"Available: {ByteFormatter.FormatBytes(snapshot.Memory.AvailableBytes)}";
        SparklineGeometry = BuildSparkline(_history.ToArray(), Math.Max(140, Config.Width - 28), 38, 100);
        SetReady();
    }
}

public sealed class DiskWidgetViewModel : WidgetViewModelBase
{
    private readonly WidgetsSettings _settings;

    public DiskWidgetViewModel(WidgetInstanceConfig config, WidgetsSettings settings) : base(config)
    {
        _settings = settings;
    }

    public override Task RefreshAsync(CancellationToken ct = default) => Task.CompletedTask;

    public override void OnHardwareSnapshot(HardwareSnapshot snapshot)
    {
        string targetDrive = Config.Options.TryGetValue("Drive", out var d) ? d : _settings.DiskSelectedDrive;
        var disk = snapshot.Disks.FirstOrDefault(x => x.Name.Equals(targetDrive, StringComparison.OrdinalIgnoreCase))
                   ?? snapshot.Disks.FirstOrDefault();
        if (disk is null)
        {
            SetUnavailable("No ready disk drives found");
            return;
        }

        ProgressValue = disk.UsagePercent;
        PrimaryText = $"{disk.Name}  {disk.UsagePercent:F1}%";
        SecondaryText = $"{ByteFormatter.FormatBytes(disk.UsedBytes)} / {ByteFormatter.FormatBytes(disk.TotalBytes)}";
        DetailText = disk.ActiveTimePercent.HasValue
            ? $"Free: {ByteFormatter.FormatBytes(disk.FreeBytes)}  |  Activity: {disk.ActiveTimePercent.Value:F0}%"
            : $"Free: {ByteFormatter.FormatBytes(disk.FreeBytes)}";
        SetReady();
    }
}

public sealed class GpuWidgetViewModel : WidgetViewModelBase
{
    public GpuWidgetViewModel(WidgetInstanceConfig config) : base(config) { }

    public override Task RefreshAsync(CancellationToken ct = default) => Task.CompletedTask;

    public override void OnHardwareSnapshot(HardwareSnapshot snapshot)
    {
        var gpu = snapshot.Gpus.FirstOrDefault();
        if (gpu is null)
        {
            SetUnavailable("No display adapter reported");
            PrimaryText = "Unavailable";
            SecondaryText = "No GPU adapter detected";
            return;
        }

        PrimaryText = gpu.UsagePercent.HasValue ? $"{gpu.UsagePercent.Value:F1}%" : "N/A";
        ProgressValue = gpu.UsagePercent;
        var parts = new List<string>();
        if (gpu.DedicatedVideoMemoryBytes.HasValue)
        {
            parts.Add($"VRAM {ByteFormatter.FormatBytes(gpu.DedicatedVideoMemoryBytes.Value)}");
        }
        if (gpu.TemperatureCelsius.HasValue)
        {
            parts.Add($"{gpu.TemperatureCelsius.Value:F0} C");
        }
        else
        {
            parts.Add("Temp unavailable");
        }
        SecondaryText = string.Join("  |  ", parts);
        DetailText = gpu.AdapterName;

        if (!gpu.TelemetryAvailable)
        {
            SetUnavailable(gpu.AvailabilityNote);
        }
        else
        {
            SetReady();
        }
    }
}

public sealed class NetworkWidgetViewModel : WidgetViewModelBase
{
    private readonly WidgetsSettings _settings;
    private readonly RingBuffer<double> _downHistory = new(48);
    private readonly RingBuffer<double> _upHistory = new(48);

    public NetworkWidgetViewModel(WidgetInstanceConfig config, WidgetsSettings settings) : base(config)
    {
        _settings = settings;
    }

    public override Task RefreshAsync(CancellationToken ct = default) => Task.CompletedTask;

    public override void OnHardwareSnapshot(HardwareSnapshot snapshot)
    {
        string preferredId = Config.Options.TryGetValue("AdapterId", out var id) ? id : _settings.NetworkSelectedAdapterId;
        var adapter = (!string.IsNullOrWhiteSpace(preferredId)
                ? snapshot.NetworkAdapters.FirstOrDefault(a => a.Id.Equals(preferredId, StringComparison.OrdinalIgnoreCase))
                : null)
            ?? snapshot.NetworkAdapters.FirstOrDefault(a => a.IsConnected)
            ?? snapshot.NetworkAdapters.FirstOrDefault();

        if (adapter is null)
        {
            SetUnavailable("No network adapters available");
            return;
        }

        _downHistory.Push(adapter.DownloadBytesPerSecond);
        _upHistory.Push(adapter.UploadBytesPerSecond);
        double peak = Math.Max(1024, Math.Max(_downHistory.ToArray().DefaultIfEmpty(0).Max(), _upHistory.ToArray().DefaultIfEmpty(0).Max()));

        PrimaryText = $"D {ByteFormatter.FormatRate(adapter.DownloadBytesPerSecond)}  |  U {ByteFormatter.FormatRate(adapter.UploadBytesPerSecond)}";
        SecondaryText = adapter.IsConnected
            ? (adapter.WifiSsid is not null ? $"Wi-Fi: {adapter.WifiSsid} ({adapter.WifiSignalPercent}%)" : $"Connected: {adapter.Name}")
            : $"Disconnected: {adapter.Name}";
        DetailText = adapter.Description;
        SparklineGeometry = BuildSparkline(_downHistory.ToArray(), Math.Max(140, Config.Width - 28), 32, peak);
        SecondarySparklineGeometry = BuildSparkline(_upHistory.ToArray(), Math.Max(140, Config.Width - 28), 32, peak);
        SetReady();
    }
}

public sealed class UptimeWidgetViewModel : WidgetViewModelBase
{
    public UptimeWidgetViewModel(WidgetInstanceConfig config) : base(config) { }

    public override Task RefreshAsync(CancellationToken ct = default) => Task.CompletedTask;

    public override void OnHardwareSnapshot(HardwareSnapshot snapshot)
    {
        PrimaryText = snapshot.Uptime.FormatCompact();
        SecondaryText = "System uptime";
        var u = snapshot.Uptime.Uptime;
        DetailText = u.TotalDays >= 1
            ? $"{(int)u.TotalDays} days, {u.Hours} hours, {u.Minutes} min"
            : u.TotalHours >= 1
                ? $"{(int)u.TotalHours} hours, {u.Minutes} min"
                : $"{Math.Max(0, (int)u.TotalMinutes)} minutes";
        SetReady();
    }
}

public sealed class WeatherWidgetViewModel : WidgetViewModelBase
{
    private readonly IWeatherProvider _provider;
    private readonly WidgetsSettings _widgetsSettings;
    private readonly Func<bool> _allowNetwork;

    public WeatherWidgetViewModel(WidgetInstanceConfig config, IWeatherProvider provider, WidgetsSettings widgetsSettings, Func<bool> allowNetwork) : base(config)
    {
        _provider = provider;
        _widgetsSettings = widgetsSettings;
        _allowNetwork = allowNetwork;
    }

    public override async Task RefreshAsync(CancellationToken ct = default)
    {
        VisualState = WidgetVisualState.Loading;
        StatusMessage = "Fetching weather";

        var snapshot = await _provider.GetWeatherAsync(
            _widgetsSettings.WeatherLatitude,
            _widgetsSettings.WeatherLongitude,
            _widgetsSettings.WeatherCity,
            _widgetsSettings.WeatherUnits,
            _widgetsSettings.WeatherRefreshMinutes,
            _allowNetwork(),
            ct).ConfigureAwait(false);

        string unit = snapshot.Units == WeatherUnits.Imperial ? "F" : "C";
        string speedUnit = snapshot.Units == WeatherUnits.Imperial ? "mph" : "km/h";
        string precipUnit = snapshot.Units == WeatherUnits.Imperial ? "in" : "mm";

        PrimaryText = $"{snapshot.Temperature:F1} {unit}  {snapshot.Description}";
        SecondaryText = $"{snapshot.LocationName}  |  Feels {snapshot.FeelsLikeTemperature:F1} {unit}  |  Hum {snapshot.HumidityPercent}%";

        var details = new List<string>
        {
            $"Wind {snapshot.WindSpeed:F0} {speedUnit} ({snapshot.WindDirectionDegrees} deg)",
            $"Precip {snapshot.Precipitation:F1} {precipUnit}"
        };
        if (snapshot.UvIndex.HasValue)
        {
            details.Add($"UV {snapshot.UvIndex.Value:F1}");
        }
        if (snapshot.Sunrise.HasValue && snapshot.Sunset.HasValue)
        {
            details.Add($"Sun {snapshot.Sunrise:HH:mm}-{snapshot.Sunset:HH:mm}");
        }
        details.Add(snapshot.IsFromCache ? $"Cached {snapshot.FetchedUtc.ToLocalTime():HH:mm}" : $"Live {snapshot.FetchedUtc.ToLocalTime():HH:mm}");
        DetailText = string.Join("  |  ", details);
        SetReady(snapshot.ProviderName);
    }
}

public sealed class BatteryWidgetViewModel : WidgetViewModelBase
{
    public BatteryWidgetViewModel(WidgetInstanceConfig config) : base(config) { }

    public override Task RefreshAsync(CancellationToken ct = default) => Task.CompletedTask;

    public override void OnHardwareSnapshot(HardwareSnapshot snapshot)
    {
        var b = snapshot.Battery;
        if (!b.HasBattery)
        {
            PrimaryText = b.IsOnAcPower ? "AC Power" : "No battery";
            SecondaryText = "No system battery detected";
            ProgressValue = null;
            SetUnavailable("Desktop AC power");
            return;
        }

        PrimaryText = b.ChargePercent.HasValue ? $"{b.ChargePercent.Value}%" : "Unknown";
        ProgressValue = b.ChargePercent;
        SecondaryText = b.IsCharging ? "Charging" : (b.IsOnAcPower ? "AC power" : "Discharging");
        DetailText = b.EstimatedSecondsRemaining.HasValue
            ? $"Remaining: {TimeSpan.FromSeconds(b.EstimatedSecondsRemaining.Value):h\\h\\ mm\\m}"
            : string.Empty;
        SetReady();
    }
}

public sealed partial class AudioVolumeWidgetViewModel : WidgetViewModelBase
{
    private readonly IAudioService _audio;
    [ObservableProperty] private double _volumePercent;
    [ObservableProperty] private bool _isMuted;

    public AudioVolumeWidgetViewModel(WidgetInstanceConfig config, IAudioService audio) : base(config)
    {
        _audio = audio;
    }

    public override Task RefreshAsync(CancellationToken ct = default)
    {
        var vol = _audio.GetMasterVolume();
        if (!vol.HasValue)
        {
            SetUnavailable("Audio endpoint unavailable");
            PrimaryText = "Unavailable";
            return Task.CompletedTask;
        }

        VolumePercent = Math.Round(vol.Value * 100.0);
        IsMuted = _audio.IsMuted() ?? false;
        PrimaryText = IsMuted ? $"Muted ({VolumePercent:F0}%)" : $"{VolumePercent:F0}%";
        SecondaryText = "Default output device";
        ProgressValue = VolumePercent;
        SetReady();
        return Task.CompletedTask;
    }

    public void ApplyVolume(double percent)
    {
        double clamped = Math.Clamp(percent, 0, 100);
        if (_audio.SetMasterVolume(clamped / 100.0))
        {
            VolumePercent = clamped;
            ProgressValue = clamped;
            PrimaryText = IsMuted ? $"Muted ({clamped:F0}%)" : $"{clamped:F0}%";
        }
    }

    [RelayCommand]
    public void ToggleMute()
    {
        if (_audio.ToggleMute())
        {
            IsMuted = _audio.IsMuted() ?? !IsMuted;
            PrimaryText = IsMuted ? $"Muted ({VolumePercent:F0}%)" : $"{VolumePercent:F0}%";
        }
    }
}

public sealed partial class MediaControlsWidgetViewModel : WidgetViewModelBase
{
    private readonly IAudioService _audio;

    public MediaControlsWidgetViewModel(WidgetInstanceConfig config, IAudioService audio) : base(config)
    {
        _audio = audio;
    }

    public override Task RefreshAsync(CancellationToken ct = default)
    {
        PrimaryText = "Media Controls";
        SecondaryText = "System transport keys";
        SetReady();
        return Task.CompletedTask;
    }

    [RelayCommand] public void Previous() => _audio.SendMediaKey(MediaCommand.PreviousTrack);
    [RelayCommand] public void PlayPause() => _audio.SendMediaKey(MediaCommand.PlayPause);
    [RelayCommand] public void Next() => _audio.SendMediaKey(MediaCommand.NextTrack);
}

public sealed class SystemInfoWidgetViewModel : WidgetViewModelBase
{
    public SystemInfoWidgetViewModel(WidgetInstanceConfig config) : base(config) { }

    public override Task RefreshAsync(CancellationToken ct = default)
    {
        PrimaryText = Environment.MachineName;
        SecondaryText = $"{Environment.OSVersion.VersionString}  |  {System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}";
        DetailText = $"{Environment.ProcessorCount} logical processors  |  .NET {Environment.Version}";
        SetReady();
        return Task.CompletedTask;
    }
}

public sealed partial class CustomTextWidgetViewModel : WidgetViewModelBase
{
    [ObservableProperty] private string _noteText = string.Empty;

    public CustomTextWidgetViewModel(WidgetInstanceConfig config) : base(config)
    {
        NoteText = config.Options.TryGetValue("Text", out var t) ? t : "Double-click to edit custom text in the Widgets inspector.";
    }

    public override Task RefreshAsync(CancellationToken ct = default)
    {
        PrimaryText = Config.Options.TryGetValue("Text", out var t) ? t : NoteText;
        SecondaryText = Config.Title;
        SetReady();
        return Task.CompletedTask;
    }
}

public sealed class PerformanceGraphWidgetViewModel : WidgetViewModelBase
{
    private readonly RingBuffer<double> _cpuHistory = new(60);
    private readonly RingBuffer<double> _ramHistory = new(60);

    public PerformanceGraphWidgetViewModel(WidgetInstanceConfig config) : base(config) { }

    public override Task RefreshAsync(CancellationToken ct = default) => Task.CompletedTask;

    public override void OnHardwareSnapshot(HardwareSnapshot snapshot)
    {
        _cpuHistory.Push(snapshot.Cpu.UsagePercent);
        _ramHistory.Push(snapshot.Memory.UsagePercent);
        PrimaryText = $"CPU {snapshot.Cpu.UsagePercent:F1}%  |  RAM {snapshot.Memory.UsagePercent:F1}%";
        SecondaryText = $"Uptime {snapshot.Uptime.FormatCompact()}";
        double w = Math.Max(180, Config.Width - 28);
        SparklineGeometry = BuildSparkline(_cpuHistory.ToArray(), w, 58, 100);
        SecondarySparklineGeometry = BuildSparkline(_ramHistory.ToArray(), w, 58, 100);
        SetReady();
    }
}

public sealed record LauncherItemView(string Label, string TargetPath, string Arguments, ImageSource? Icon);

public sealed class AppLauncherWidgetViewModel : WidgetViewModelBase
{
    private readonly WindowsShellIconProvider _icons;
    public List<LauncherItemView> Items { get; private set; } = new();

    public AppLauncherWidgetViewModel(WidgetInstanceConfig config, WindowsShellIconProvider icons) : base(config)
    {
        _icons = icons;
    }

    public override Task RefreshAsync(CancellationToken ct = default)
    {
        var entries = new List<LauncherEntry>();
        if (Config.Options.TryGetValue("ItemsJson", out var json) && !string.IsNullOrWhiteSpace(json))
        {
            try
            {
                entries = JsonSerializer.Deserialize<List<LauncherEntry>>(json) ?? new();
            }
            catch
            {
            }
        }

        if (entries.Count == 0)
        {
            entries.Add(new LauncherEntry("explorer", "Explorer", "explorer.exe", ""));
            entries.Add(new LauncherEntry("notepad", "Notepad", "notepad.exe", ""));
            entries.Add(new LauncherEntry("cmd", "Terminal", "cmd.exe", ""));
        }

        Items = entries.Select(e => new LauncherItemView(
            e.Label,
            e.TargetPath,
            e.Arguments,
            _icons.GetFileOrPathIcon(e.TargetPath, large: false))).ToList();

        PrimaryText = Config.Title;
        SecondaryText = $"{Items.Count} shortcuts";
        OnPropertyChanged(nameof(Items));
        SetReady();
        return Task.CompletedTask;
    }

    public static void Launch(LauncherItemView item)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(item.TargetPath, item.Arguments)
            {
                UseShellExecute = true
            });
        }
        catch
        {
        }
    }
}
