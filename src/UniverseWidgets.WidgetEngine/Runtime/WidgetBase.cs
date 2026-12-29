using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UniverseWidgets.Core.Models;

namespace UniverseWidgets.WidgetEngine.Runtime;

public sealed record WidgetCatalogEntry(WidgetKind Kind, string TitleKey, string Description, double DefaultWidth, double DefaultHeight);

public static class WidgetCatalog
{
    public static readonly IReadOnlyList<WidgetCatalogEntry> All =
    [
        new(WidgetKind.Clock, "WidgetKind.Clock", "Digital clock with 12h/24h format, optional seconds, and world clocks.", 280, 118),
        new(WidgetKind.Date, "WidgetKind.Date", "Localized full weekday, month, day, and year.", 260, 88),
        new(WidgetKind.Calendar, "WidgetKind.Calendar", "Monthly, weekly, and daily calendar with navigation and local events.", 320, 268),
        new(WidgetKind.Cpu, "WidgetKind.Cpu", "Live CPU usage, clock frequency, temperature when supported, and history.", 280, 148),
        new(WidgetKind.Memory, "WidgetKind.Memory", "RAM usage percentage, used, available, total capacity, and history.", 280, 148),
        new(WidgetKind.Disk, "WidgetKind.Disk", "Drive capacity and live disk activity percentage when exposed.", 280, 134),
        new(WidgetKind.Gpu, "WidgetKind.Gpu", "Graphics adapter detection, VRAM, and utilization when exposed.", 280, 138),
        new(WidgetKind.Network, "WidgetKind.Network", "Connection status, download/upload rates, adapter selector, and Wi-Fi.", 290, 156),
        new(WidgetKind.Uptime, "WidgetKind.Uptime", "Elapsed OS runtime in minutes, hours, or days.", 240, 92),
        new(WidgetKind.Weather, "WidgetKind.Weather", "Open-Meteo weather telemetry with cache indicator and unit switch.", 300, 186),
        new(WidgetKind.Battery, "WidgetKind.Battery", "Battery charge percentage, charging state, and AC power indicator.", 240, 108),
        new(WidgetKind.AudioVolume, "WidgetKind.AudioVolume", "Default output master volume slider and mute toggle.", 260, 104),
        new(WidgetKind.MediaControls, "WidgetKind.MediaControls", "System media transport keys (previous, play/pause, next).", 240, 92),
        new(WidgetKind.SystemInfo, "WidgetKind.SystemInfo", "Operating system version, machine name, processor, and architecture.", 300, 148),
        new(WidgetKind.CustomText, "WidgetKind.CustomText", "Editable desktop note or custom text block.", 260, 110),
        new(WidgetKind.PerformanceGraph, "WidgetKind.PerformanceGraph", "Combined live CPU and RAM history sparkline.", 320, 162),
        new(WidgetKind.AppLauncher, "WidgetKind.AppLauncher", "Quick application launcher with native Windows Shell icons.", 290, 128)
    ];

    public static WidgetInstanceConfig CreateDefaultConfig(WidgetKind kind, double x = 80, double y = 80)
    {
        var entry = All.First(e => e.Kind == kind);
        return new WidgetInstanceConfig
        {
            Id = Guid.NewGuid().ToString("N"),
            Kind = kind,
            Title = kind.ToString(),
            X = x,
            Y = y,
            Width = entry.DefaultWidth,
            Height = entry.DefaultHeight,
            Opacity = 0.94
        };
    }
}

public abstract partial class WidgetViewModelBase : ObservableObject, IDisposable
{
    public WidgetInstanceConfig Config { get; private set; }

    [ObservableProperty]
    private WidgetVisualState _visualState = WidgetVisualState.Loading;

    [ObservableProperty]
    private string _statusMessage = "Loading";

    [ObservableProperty]
    private string _primaryText = string.Empty;

    [ObservableProperty]
    private string _secondaryText = string.Empty;

    [ObservableProperty]
    private string _detailText = string.Empty;

    [ObservableProperty]
    private double? _progressValue;

    [ObservableProperty]
    private Geometry? _sparklineGeometry;

    [ObservableProperty]
    private Geometry? _secondarySparklineGeometry;

    public bool IsLoading => VisualState == WidgetVisualState.Loading;
    public bool IsReady => VisualState == WidgetVisualState.Ready;
    public bool IsUnavailable => VisualState == WidgetVisualState.Unavailable;
    public bool IsError => VisualState == WidgetVisualState.Error;

    protected WidgetViewModelBase(WidgetInstanceConfig config)
    {
        Config = config;
    }

    partial void OnVisualStateChanged(WidgetVisualState value)
    {
        OnPropertyChanged(nameof(IsLoading));
        OnPropertyChanged(nameof(IsReady));
        OnPropertyChanged(nameof(IsUnavailable));
        OnPropertyChanged(nameof(IsError));
    }

    public virtual void UpdateConfig(WidgetInstanceConfig updated)
    {
        Config = updated;
        OnPropertyChanged(nameof(Config));
    }

    public virtual Task InitializeAsync(CancellationToken ct = default)
    {
        return RefreshAsync(ct);
    }

    public abstract Task RefreshAsync(CancellationToken ct = default);

    public virtual void OnHardwareSnapshot(HardwareSnapshot snapshot)
    {
    }

    [RelayCommand]
    public async Task RetryAsync()
    {
        VisualState = WidgetVisualState.Loading;
        StatusMessage = "Retrying";
        await ExecuteSafeAsync(() => RefreshAsync(CancellationToken.None));
    }

    public async Task ExecuteSafeAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
        }
    }

    public void SetReady(string status = "Ready")
    {
        VisualState = WidgetVisualState.Ready;
        StatusMessage = status;
    }

    public void SetUnavailable(string reason)
    {
        VisualState = WidgetVisualState.Unavailable;
        StatusMessage = reason;
    }

    public void SetError(string message)
    {
        VisualState = WidgetVisualState.Error;
        StatusMessage = message;
    }

    public virtual void Dispose()
    {
    }

    public static Geometry BuildSparkline(double[] values, double width, double height, double maxValue = 100.0)
    {
        var geometry = new StreamGeometry();
        if (values.Length < 2 || maxValue <= 0)
        {
            geometry.Freeze();
            return geometry;
        }

        using (var ctx = geometry.Open())
        {
            double stepX = width / Math.Max(1, values.Length - 1);
            for (int i = 0; i < values.Length; i++)
            {
                double x = i * stepX;
                double ratio = Math.Clamp(values[i] / maxValue, 0.0, 1.0);
                double y = height - (ratio * (height - 4)) - 2;
                if (i == 0)
                {
                    ctx.BeginFigure(new Point(x, y), false, false);
                }
                else
                {
                    ctx.LineTo(new Point(x, y), true, false);
                }
            }
        }

        geometry.Freeze();
        return geometry;
    }
}
