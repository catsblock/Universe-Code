using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using UniverseWidgets.Core.Interfaces;
using UniverseWidgets.Core.Models;
using UniverseWidgets.Rainmeter.Configuration;
using UniverseWidgets.Rainmeter.Measures;
using UniverseWidgets.Rainmeter.Meters;
using UniverseWidgets.Windows.Displays;

namespace UniverseWidgets.Rainmeter.RuntimeHost;

public sealed class LoadedRainmeterSkin
{
    public string ConfigRelativePath { get; init; } = string.Empty;
    public string IniFilePath { get; init; } = string.Empty;
    public double Zoom { get; set; } = 1.0;
    public bool IsVisible { get; set; } = true;
    public double X { get; set; } = 120;
    public double Y { get; set; } = 120;
    public bool IsAlwaysOnTop { get; set; }
    public bool IsClickThrough { get; set; }
    public bool IsDraggable { get; set; } = true;
    public double Opacity { get; set; } = 1.0;
}

public sealed class RainmeterSkinHostWindow : Window
{
    private readonly Canvas _canvas;
    private readonly ScaleTransform _zoomTransform;
    private readonly DispatcherTimer _updateTimer;
    private readonly IHardwareMonitoringService _monitoring;
    private readonly IAppLogger _logger;
    private readonly RainmeterBangExecutor _bangExecutor = new();
    private readonly Func<bool> _suppressWhenHidden;
    private readonly Func<string, bool> _allowWebDomain;
    private readonly Func<string, string, bool> _approveRunCommand;
    private readonly FileSystemWatcher? _watcher;

    private RainmeterSkinConfig _config;
    private readonly Dictionary<string, RainmeterMeasure> _measures = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<RainmeterMeter> _meters = new();
    private int _tickCounter;
    private bool _explicitClose;

    public LoadedRainmeterSkin State { get; }

    public RainmeterSkinHostWindow(
        LoadedRainmeterSkin state,
        string skinsRoot,
        string settingsPath,
        IHardwareMonitoringService monitoring,
        IAppLogger logger,
        Func<bool> suppressWhenHidden,
        bool autoRefreshOnFileChange,
        Func<string, bool> allowWebDomain,
        Func<string, string, bool> approveRunCommand)
    {
        State = state;
        _monitoring = monitoring;
        _logger = logger;
        _suppressWhenHidden = suppressWhenHidden;
        _allowWebDomain = allowWebDomain;
        _approveRunCommand = approveRunCommand;

        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        Left = state.X;
        Top = state.Y;
        Opacity = Math.Clamp(state.Opacity, 0.1, 1.0);
        Title = Path.GetFileNameWithoutExtension(state.IniFilePath);

        _zoomTransform = new ScaleTransform(state.Zoom, state.Zoom);
        _canvas = new Canvas { LayoutTransform = _zoomTransform };
        Content = _canvas;

        _config = RainmeterIniParser.ParseFile(state.IniFilePath, skinsRoot, settingsPath);
        RebuildSkinElements();

        int updateMs = int.TryParse(_config.GetSection("Rainmeter")?.GetString("Update", "1000"), out int u) ? Math.Clamp(u, 100, 60000) : 1000;
        _updateTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(updateMs) };
        _updateTimer.Tick += (_, _) => TickSkin();

        SourceInitialized += (_, _) => WindowsMonitorService.ApplyWidgetWindowFlags(this, state.IsClickThrough, state.IsAlwaysOnTop);
        MouseLeftButtonDown += (_, _) =>
        {
            if (State.IsDraggable && !State.IsClickThrough)
            {
                try { DragMove(); State.X = Left; State.Y = Top; } catch { }
            }
        };

        if (autoRefreshOnFileChange)
        {
            string? dir = Path.GetDirectoryName(state.IniFilePath);
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
            {
                _watcher = new FileSystemWatcher(dir)
                {
                    Filter = "*.*",
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName,
                    EnableRaisingEvents = true
                };
                _watcher.Changed += OnWatchedFileChanged;
            }
        }

        _updateTimer.Start();
    }

    public void RefreshSkin()
    {
        try
        {
            _config = RainmeterIniParser.ParseFile(State.IniFilePath, _config.SkinsRootPath, _config.SettingsPath);
            RebuildSkinElements();
            TickSkin();
        }
        catch (Exception ex)
        {
            _logger.Warn("RainmeterHost", $"Failed refreshing skin '{State.ConfigRelativePath}': {ex.Message}");
        }
    }

    public void SetZoom(double zoom)
    {
        State.Zoom = Math.Clamp(zoom, 0.25, 4.0);
        _zoomTransform.ScaleX = State.Zoom;
        _zoomTransform.ScaleY = State.Zoom;
    }

    public void ForceClose()
    {
        _explicitClose = true;
        _updateTimer.Stop();
        _watcher?.Dispose();
        Close();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (!_explicitClose)
        {
            e.Cancel = true;
            Hide();
            State.IsVisible = false;
        }
        base.OnClosing(e);
    }

    private void RebuildSkinElements()
    {
        _measures.Clear();
        _meters.Clear();
        _canvas.Children.Clear();

        foreach (var sec in _config.GetMeasureSections())
        {
            _measures[sec.Name] = RainmeterMeasureFactory.Create(sec);
        }

        double prevX = 0, prevY = 0, prevW = 0, prevH = 0;
        double maxW = 120, maxH = 40;
        foreach (var sec in _config.GetMeterSections())
        {
            var meter = RainmeterMeterFactory.Create(sec);
            meter.ResolvePosition(prevX, prevY, prevW, prevH);
            prevX = meter.X;
            prevY = meter.Y;
            prevW = meter.Width > 0 ? meter.Width : 80;
            prevH = meter.Height > 0 ? meter.Height : 24;
            maxW = Math.Max(maxW, meter.X + prevW + 12);
            maxH = Math.Max(maxH, meter.Y + prevH + 12);
            _meters.Add(meter);
        }

        _canvas.Width = maxW;
        _canvas.Height = maxH;
    }

    private void TickSkin()
    {
        if (_suppressWhenHidden() && !IsVisible)
        {
            return;
        }

        _tickCounter++;
        var ctx = new RainmeterMeasureContext
        {
            Config = _config,
            Hardware = _monitoring.LatestSnapshot,
            SectionValueResolver = ResolveSectionValue,
            AllowNetworkDomain = _allowWebDomain,
            ApproveRunCommand = _approveRunCommand,
            ExecuteBang = ExecuteActionLine,
            TickCounter = _tickCounter
        };

        foreach (var m in _measures.Values)
        {
            try { m.Update(ctx); }
            catch (Exception ex) { _logger.Warn("RainmeterMeasure", $"Measure '{m.Name}' failed: {ex.Message}"); }
        }

        _canvas.Children.Clear();
        foreach (var meter in _meters)
        {
            try
            {
                var visual = meter.BuildVisual(_config, ResolveSectionValue, ResolveMeasureNumber, ExecuteActionLine);
                Canvas.SetLeft(visual, meter.X);
                Canvas.SetTop(visual, meter.Y);
                _canvas.Children.Add(visual);
            }
            catch (Exception ex)
            {
                _logger.Warn("RainmeterMeter", $"Meter '{meter.Name}' failed: {ex.Message}");
            }
        }
    }

    private string? ResolveSectionValue(string expr)
    {
        string clean = expr.TrimStart('&');
        var parts = clean.Split(':', 2);
        if (_measures.TryGetValue(parts[0], out var measure))
        {
            return parts.Length == 2 ? measure.GetSubValue(parts[1]) : measure.StringValue;
        }
        return null;
    }

    private double? ResolveMeasureNumber(string name) =>
        _measures.TryGetValue(name, out var m) ? m.NumberValue : null;

    private void ExecuteActionLine(string raw)
    {
        foreach (var bang in RainmeterBangExecutor.ParseBangs(raw))
        {
            _bangExecutor.Execute(
                bang,
                _config,
                onMeterVisibility: (name, visible) =>
                {
                    var m = _meters.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                    if (m is not null) m.Hidden = !visible;
                },
                onGroupVisibility: (group, visible) =>
                {
                    foreach (var m in _meters.Where(x => x.BelongsToGroup(group))) m.Hidden = !visible;
                },
                onRefresh: _ => RefreshSkin(),
                onLog: msg => _logger.Info("RainmeterSkin", msg));
        }
    }

    private void OnWatchedFileChanged(object sender, FileSystemEventArgs e)
    {
        string ext = Path.GetExtension(e.FullPath).ToLowerInvariant();
        if (ext is not (".ini" or ".inc" or ".lua"))
        {
            return;
        }

        Dispatcher.BeginInvoke(() => RefreshSkin());
    }
}

public sealed class RainmeterSkinDesktopHost : IDisposable
{
    private readonly IAppPaths _paths;
    private readonly IHardwareMonitoringService _monitoring;
    private readonly IAppLogger _logger;
    private readonly Func<bool> _suppressHidden;
    private readonly Func<bool> _autoRefresh;
    private readonly Func<string, bool> _allowWebDomain;
    private readonly Func<string, string, bool> _approveRunCommand;
    private readonly Dictionary<string, RainmeterSkinHostWindow> _loaded = new(StringComparer.OrdinalIgnoreCase);

    public event EventHandler? LoadedSkinsChanged;

    public RainmeterSkinDesktopHost(
        IAppPaths paths,
        IHardwareMonitoringService monitoring,
        IAppLogger logger,
        Func<bool> suppressHidden,
        Func<bool> autoRefresh,
        Func<string, bool> allowWebDomain,
        Func<string, string, bool> approveRunCommand)
    {
        _paths = paths;
        _monitoring = monitoring;
        _logger = logger;
        _suppressHidden = suppressHidden;
        _autoRefresh = autoRefresh;
        _allowWebDomain = allowWebDomain;
        _approveRunCommand = approveRunCommand;
    }

    public IReadOnlyList<LoadedRainmeterSkin> GetLoadedSkins() =>
        _loaded.Values.Select(w => w.State).ToList();

    public IReadOnlyList<SkinPlacementState> ExportPlacementStates() =>
        _loaded.Values.Select(w => new SkinPlacementState
        {
            ConfigRelativePath = w.State.ConfigRelativePath,
            VariantIniName = Path.GetFileName(w.State.IniFilePath),
            X = w.State.X,
            Y = w.State.Y,
            Zoom = w.State.Zoom,
            IsVisible = w.State.IsVisible,
            IsAlwaysOnTop = w.State.IsAlwaysOnTop,
            IsClickThrough = w.State.IsClickThrough,
            IsDraggable = w.State.IsDraggable,
            Opacity = w.State.Opacity
        }).ToList();

    public LoadedRainmeterSkin LoadSkin(string iniFilePath, SkinPlacementState? placement = null, bool showWindow = true)
    {
        string full = Path.GetFullPath(iniFilePath);
        if (_loaded.TryGetValue(full, out var existing))
        {
            existing.RefreshSkin();
            if (showWindow) existing.Show();
            return existing.State;
        }

        string rel = Path.GetRelativePath(_paths.SkinsDirectory, full).Replace('\\', '/');
        var state = new LoadedRainmeterSkin
        {
            ConfigRelativePath = rel,
            IniFilePath = full,
            X = placement?.X ?? 120,
            Y = placement?.Y ?? 120,
            Zoom = placement?.Zoom ?? 1.0,
            IsVisible = placement?.IsVisible ?? true,
            IsAlwaysOnTop = placement?.IsAlwaysOnTop ?? false,
            IsClickThrough = placement?.IsClickThrough ?? false,
            IsDraggable = placement?.IsDraggable ?? true,
            Opacity = placement?.Opacity ?? 1.0
        };

        var win = new RainmeterSkinHostWindow(
            state, _paths.SkinsDirectory, _paths.SettingsDirectory,
            _monitoring, _logger, _suppressHidden, _autoRefresh(),
            _allowWebDomain, _approveRunCommand);

        _loaded[full] = win;
        if (showWindow && state.IsVisible)
        {
            win.Show();
        }

        LoadedSkinsChanged?.Invoke(this, EventArgs.Empty);
        return state;
    }

    public bool UnloadSkin(string iniFilePath)
    {
        string full = Path.GetFullPath(iniFilePath);
        if (!_loaded.TryGetValue(full, out var win))
        {
            return false;
        }

        win.ForceClose();
        _loaded.Remove(full);
        LoadedSkinsChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void RefreshAll()
    {
        foreach (var win in _loaded.Values.ToList())
        {
            win.RefreshSkin();
        }
    }

    public void UnloadAll()
    {
        foreach (var win in _loaded.Values.ToList())
        {
            win.ForceClose();
        }
        _loaded.Clear();
        LoadedSkinsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose() => UnloadAll();
}
