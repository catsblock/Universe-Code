using UniverseWidgets.Core.Interfaces;
using UniverseWidgets.Core.Models;

namespace UniverseWidgets.Infrastructure.Monitoring;

public sealed class HardwareMonitoringCoordinator : IHardwareMonitoringService
{
    private readonly IHardwareTelemetryProvider _provider;
    private readonly IAppLogger _logger;
    private readonly HashSet<string> _visibleConsumers = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _stateLock = new();

    private MonitoringSettings _settings;
    private CancellationTokenSource? _cts;
    private Task? _loopTask;
    private bool _isPaused;
    private bool _disposed;

    public event EventHandler<HardwareSnapshot>? SnapshotUpdated;
    public HardwareSnapshot? LatestSnapshot { get; private set; }
    public bool IsPaused
    {
        get
        {
            lock (_stateLock)
            {
                return _isPaused;
            }
        }
    }

    public HardwareMonitoringCoordinator(IHardwareTelemetryProvider provider, IAppLogger logger, MonitoringSettings? initialSettings = null)
    {
        _provider = provider;
        _logger = logger;
        _settings = initialSettings ?? new MonitoringSettings();
        _isPaused = !_settings.Enabled;
    }

    public void Start()
    {
        lock (_stateLock)
        {
            if (_disposed || _loopTask is not null)
            {
                return;
            }

            _cts = new CancellationTokenSource();
            _loopTask = Task.Run(() => RunLoopAsync(_cts.Token));
        }
    }

    public void Pause()
    {
        lock (_stateLock)
        {
            _isPaused = true;
        }

        _logger.Info("Monitoring", "Hardware monitoring paused.");
    }

    public void Resume()
    {
        lock (_stateLock)
        {
            _isPaused = false;
        }

        _logger.Info("Monitoring", "Hardware monitoring resumed.");
    }

    public void SetConsumerVisibility(string consumerId, bool isVisible)
    {
        lock (_stateLock)
        {
            if (isVisible)
            {
                _visibleConsumers.Add(consumerId);
            }
            else
            {
                _visibleConsumers.Remove(consumerId);
            }
        }
    }

    public void UpdateSettings(MonitoringSettings settings)
    {
        lock (_stateLock)
        {
            _settings = settings;
            _isPaused = !settings.Enabled;
        }
    }

    public HardwareSnapshot PollNow()
    {
        MonitoringSettings cfg;
        lock (_stateLock)
        {
            cfg = _settings;
        }

        var snapshot = _provider.Capture(
            cfg.EnableDiskActivity,
            cfg.EnableGpuTelemetry,
            cfg.EnableCpuTemperature,
            cfg.EnableWifiTelemetry);

        LatestSnapshot = snapshot;
        SnapshotUpdated?.Invoke(this, snapshot);
        return snapshot;
    }

    private async Task RunLoopAsync(CancellationToken ct)
    {
        try
        {
            PollNow();
        }
        catch (Exception ex)
        {
            _logger.Warn("Monitoring", $"Initial hardware capture failed: {ex.Message}");
        }

        while (!ct.IsCancellationRequested)
        {
            int delayMs;
            bool paused;
            lock (_stateLock)
            {
                paused = _isPaused;
                bool hasVisible = _visibleConsumers.Count > 0;
                delayMs = _settings.ThrottleWhenHidden && !hasVisible
                    ? Math.Max(1000, _settings.IdleIntervalMs)
                    : Math.Max(500, _settings.ActiveIntervalMs);
            }

            try
            {
                await Task.Delay(delayMs, ct).ConfigureAwait(false);
                if (paused)
                {
                    continue;
                }

                PollNow();
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.Warn("Monitoring", $"Hardware polling tick failed: {ex.Message}");
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _cts?.Cancel();
        try
        {
            _loopTask?.Wait(TimeSpan.FromSeconds(2));
        }
        catch
        {
        }

        _cts?.Dispose();
        _provider.Dispose();
    }
}
