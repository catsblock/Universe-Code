using System.Windows.Threading;
using UniverseWidgets.Core.Interfaces;
using UniverseWidgets.Core.Models;
using UniverseWidgets.WidgetEngine.Rendering;
using UniverseWidgets.WidgetEngine.Runtime;
using UniverseWidgets.Windows.Shell;

namespace UniverseWidgets.WidgetEngine.Lifecycle;

public sealed class WidgetRuntimeManager : IDisposable
{
    private readonly IHardwareMonitoringService _monitoring;
    private readonly IWeatherProvider _weather;
    private readonly IAudioService _audio;
    private readonly ICalendarEventSource? _calendarEvents;
    private readonly WindowsShellIconProvider _icons;
    private readonly IAppLogger _logger;
    private readonly Dictionary<string, (WidgetViewModelBase Vm, DesktopWidgetWindow? Window)> _active = new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer _clockTimer;

    private WidgetsSettings _widgetsSettings;
    private Func<bool> _allowWeatherNetwork;
    private bool _reducedMotion;
    private int _weatherTickCounter;

    public event EventHandler? ActiveWidgetsChanged;

    public WidgetRuntimeManager(
        IHardwareMonitoringService monitoring,
        IWeatherProvider weather,
        IAudioService audio,
        WindowsShellIconProvider icons,
        IAppLogger logger,
        WidgetsSettings widgetsSettings,
        Func<bool> allowWeatherNetwork,
        ICalendarEventSource? calendarEvents = null)
    {
        _monitoring = monitoring;
        _weather = weather;
        _audio = audio;
        _icons = icons;
        _logger = logger;
        _widgetsSettings = widgetsSettings;
        _allowWeatherNetwork = allowWeatherNetwork;
        _calendarEvents = calendarEvents;

        _monitoring.SnapshotUpdated += OnHardwareSnapshot;

        _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _clockTimer.Tick += async (_, _) => await TickTimeWidgetsAsync();
    }

    public IReadOnlyList<WidgetInstanceConfig> GetActiveConfigs() =>
        _active.Values.Select(v => v.Vm.Config).ToList();

    public WidgetViewModelBase? GetViewModel(string id) =>
        _active.TryGetValue(id, out var entry) ? entry.Vm : null;

    public void UpdateSettings(WidgetsSettings settings, bool reducedMotion)
    {
        _widgetsSettings = settings;
        _reducedMotion = reducedMotion;
    }

    public void Start()
    {
        _clockTimer.Start();
    }

    public WidgetViewModelBase CreateViewModel(WidgetInstanceConfig config) => config.Kind switch
    {
        WidgetKind.Clock => new ClockWidgetViewModel(config, _widgetsSettings),
        WidgetKind.Date => new DateWidgetViewModel(config),
        WidgetKind.Calendar => new CalendarWidgetViewModel(config, _widgetsSettings, _calendarEvents),
        WidgetKind.Cpu => new CpuWidgetViewModel(config),
        WidgetKind.Memory => new MemoryWidgetViewModel(config),
        WidgetKind.Disk => new DiskWidgetViewModel(config, _widgetsSettings),
        WidgetKind.Gpu => new GpuWidgetViewModel(config),
        WidgetKind.Network => new NetworkWidgetViewModel(config, _widgetsSettings),
        WidgetKind.Uptime => new UptimeWidgetViewModel(config),
        WidgetKind.Weather => new WeatherWidgetViewModel(config, _weather, _widgetsSettings, _allowWeatherNetwork),
        WidgetKind.Battery => new BatteryWidgetViewModel(config),
        WidgetKind.AudioVolume => new AudioVolumeWidgetViewModel(config, _audio),
        WidgetKind.MediaControls => new MediaControlsWidgetViewModel(config, _audio),
        WidgetKind.SystemInfo => new SystemInfoWidgetViewModel(config),
        WidgetKind.CustomText => new CustomTextWidgetViewModel(config),
        WidgetKind.PerformanceGraph => new PerformanceGraphWidgetViewModel(config),
        WidgetKind.AppLauncher => new AppLauncherWidgetViewModel(config, _icons),
        _ => new CustomTextWidgetViewModel(config)
    };

    public async Task AddWidgetAsync(WidgetInstanceConfig config, bool showWindow = true)
    {
        if (_active.ContainsKey(config.Id))
        {
            return;
        }

        var vm = CreateViewModel(config);
        DesktopWidgetWindow? win = null;

        if (showWindow)
        {
            win = new DesktopWidgetWindow(config, vm, updated => vm.UpdateConfig(updated), _reducedMotion);
            if (config.IsVisible)
            {
                win.Show();
            }
        }

        _active[config.Id] = (vm, win);
        _monitoring.SetConsumerVisibility($"widget:{config.Id}", config.IsVisible);

        await vm.ExecuteSafeAsync(() => vm.InitializeAsync());
        if (_monitoring.LatestSnapshot is not null)
        {
            try { vm.OnHardwareSnapshot(_monitoring.LatestSnapshot); } catch { }
        }

        ActiveWidgetsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void UpdateWidgetConfig(WidgetInstanceConfig updated)
    {
        if (!_active.TryGetValue(updated.Id, out var entry))
        {
            return;
        }

        entry.Vm.UpdateConfig(updated);
        _monitoring.SetConsumerVisibility($"widget:{updated.Id}", updated.IsVisible);
        if (entry.Window is not null)
        {
            entry.Window.ApplyConfigVisuals(updated);
            if (updated.IsVisible) entry.Window.Show(); else entry.Window.Hide();
        }

        ActiveWidgetsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void RemoveWidget(string id)
    {
        if (!_active.TryGetValue(id, out var entry))
        {
            return;
        }

        entry.Window?.ForceClose();
        entry.Vm.Dispose();
        _monitoring.SetConsumerVisibility($"widget:{id}", false);
        _active.Remove(id);
        ActiveWidgetsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ClearAll()
    {
        foreach (var id in _active.Keys.ToList())
        {
            RemoveWidget(id);
        }
    }

    public async Task RefreshAllAsync()
    {
        foreach (var entry in _active.Values.ToList())
        {
            await entry.Vm.ExecuteSafeAsync(() => entry.Vm.RefreshAsync());
        }
    }

    private void OnHardwareSnapshot(object? sender, HardwareSnapshot snapshot)
    {
        foreach (var entry in _active.Values.ToList())
        {
            try
            {
                if (!entry.Vm.Config.IsVisible)
                {
                    continue;
                }

                entry.Vm.OnHardwareSnapshot(snapshot);
            }
            catch (Exception ex)
            {
                _logger.Warn("WidgetEngine", $"Widget {entry.Vm.Config.Id} hardware tick error: {ex.Message}");
                entry.Vm.SetError(ex.Message);
            }
        }
    }

    private async Task TickTimeWidgetsAsync()
    {
        _weatherTickCounter++;
        int weatherIntervalSec = Math.Max(300, _widgetsSettings.WeatherRefreshMinutes * 60);

        foreach (var entry in _active.Values.ToList())
        {
            var kind = entry.Vm.Config.Kind;
            if (!entry.Vm.Config.IsVisible)
            {
                continue;
            }

            if (kind is WidgetKind.Clock or WidgetKind.Date or WidgetKind.AudioVolume)
            {
                await entry.Vm.ExecuteSafeAsync(() => entry.Vm.RefreshAsync());
            }
            else if (kind == WidgetKind.Weather && _weatherTickCounter % weatherIntervalSec == 0)
            {
                await entry.Vm.ExecuteSafeAsync(() => entry.Vm.RefreshAsync());
            }
        }
    }

    public void Dispose()
    {
        _clockTimer.Stop();
        _monitoring.SnapshotUpdated -= OnHardwareSnapshot;
        ClearAll();
    }
}
