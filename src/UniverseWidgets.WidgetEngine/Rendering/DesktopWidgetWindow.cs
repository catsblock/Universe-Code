using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using UniverseWidgets.Core.Models;
using UniverseWidgets.Windows.Displays;

namespace UniverseWidgets.WidgetEngine.Rendering;

public sealed class DesktopWidgetWindow : Window
{
    private readonly Border _frame;
    private readonly TextBlock _titleBlock;
    private readonly TextBlock _primaryBlock;
    private readonly TextBlock _secondaryBlock;
    private readonly TextBlock _detailBlock;
    private readonly ProgressBar _progressBar;
    private readonly Path _sparklinePath;
    private readonly Path _secondarySparklinePath;
    private readonly StackPanel _stateOverlay;
    private readonly TextBlock _stateMessage;
    private readonly Path _stateIcon;
    private readonly RotateTransform _spinnerTransform;
    private readonly Button _retryButton;
    private readonly StackPanel _extraPanel;
    private readonly Action<WidgetInstanceConfig> _onGeometryChanged;
    private readonly bool _reducedMotion;

    private WidgetInstanceConfig _config;
    private readonly Runtime.WidgetViewModelBase _viewModel;
    private bool _isClosingForShutdown;

    public string WidgetId => _config.Id;
    public Runtime.WidgetViewModelBase ViewModel => _viewModel;

    public DesktopWidgetWindow(
        WidgetInstanceConfig config,
        Runtime.WidgetViewModelBase viewModel,
        Action<WidgetInstanceConfig> onGeometryChanged,
        bool reducedMotion = false)
    {
        _config = config;
        _viewModel = viewModel;
        _onGeometryChanged = onGeometryChanged;
        _reducedMotion = reducedMotion || !SystemParameters.ClientAreaAnimation;

        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.CanResize;
        Left = config.X;
        Top = config.Y;
        Width = Math.Max(140, config.Width);
        Height = Math.Max(70, config.Height);
        MinWidth = 140;
        MinHeight = 70;
        Title = config.Title;

        _titleBlock = new TextBlock
        {
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Opacity = 0.78,
            Margin = new Thickness(0, 0, 0, 4)
        };

        _primaryBlock = new TextBlock
        {
            FontSize = 20,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap
        };
        Typography.SetNumeralAlignment(_primaryBlock, FontNumeralAlignment.Tabular);

        _secondaryBlock = new TextBlock
        {
            FontSize = 12,
            Opacity = 0.86,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 3, 0, 0)
        };
        Typography.SetNumeralAlignment(_secondaryBlock, FontNumeralAlignment.Tabular);

        _detailBlock = new TextBlock
        {
            FontSize = 11,
            Opacity = 0.70,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 0)
        };

        _progressBar = new ProgressBar
        {
            Height = 4,
            Minimum = 0,
            Maximum = 100,
            Margin = new Thickness(0, 8, 0, 0),
            Visibility = Visibility.Collapsed,
            BorderThickness = new Thickness(0)
        };

        _sparklinePath = new Path
        {
            StrokeThickness = 1.5,
            Margin = new Thickness(0, 6, 0, 0),
            Height = 42,
            Visibility = Visibility.Collapsed
        };

        _secondarySparklinePath = new Path
        {
            StrokeThickness = 1.2,
            StrokeDashArray = new DoubleCollection { 3, 2 },
            Margin = new Thickness(0, -42, 0, 0),
            Height = 42,
            Visibility = Visibility.Collapsed
        };

        _extraPanel = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };

        _spinnerTransform = new RotateTransform();
        _stateIcon = new Path
        {
            Width = 18,
            Height = 18,
            Stretch = Stretch.Uniform,
            StrokeThickness = 1.8,
            HorizontalAlignment = HorizontalAlignment.Center,
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = _spinnerTransform,
            Data = Geometry.Parse("M12,2 A10,10 0 1,1 2,12")
        };

        _stateMessage = new TextBlock
        {
            FontSize = 11,
            Margin = new Thickness(0, 6, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        };

        _retryButton = new Button
        {
            Content = "Retry",
            Margin = new Thickness(0, 6, 0, 0),
            Padding = new Thickness(10, 3, 10, 3),
            Cursor = Cursors.Hand,
            HorizontalAlignment = HorizontalAlignment.Center,
            Visibility = Visibility.Collapsed
        };
        _retryButton.Click += async (_, _) => await _viewModel.RetryCommand.ExecuteAsync(null);

        _stateOverlay = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            Visibility = Visibility.Collapsed
        };
        _stateOverlay.Children.Add(_stateIcon);
        _stateOverlay.Children.Add(_stateMessage);
        _stateOverlay.Children.Add(_retryButton);

        var contentStack = new StackPanel();
        contentStack.Children.Add(_titleBlock);
        contentStack.Children.Add(_primaryBlock);
        contentStack.Children.Add(_secondaryBlock);
        contentStack.Children.Add(_progressBar);
        contentStack.Children.Add(_sparklinePath);
        contentStack.Children.Add(_secondarySparklinePath);
        contentStack.Children.Add(_detailBlock);
        contentStack.Children.Add(_extraPanel);

        var rootGrid = new Grid();
        rootGrid.Children.Add(contentStack);
        rootGrid.Children.Add(_stateOverlay);

        _frame = new Border
        {
            Child = rootGrid
        };

        Content = _frame;
        ApplyConfigVisuals(config);
        BuildInteractiveControls();

        MouseLeftButtonDown += OnWidgetMouseDown;
        LocationChanged += OnWindowBoundsChanged;
        SizeChanged += OnWindowBoundsChanged;
        SourceInitialized += (_, _) => WindowsMonitorService.ApplyWidgetWindowFlags(this, _config.IsClickThrough, _config.IsAlwaysOnTop);

        _viewModel.PropertyChanged += (_, _) => Dispatcher.Invoke(SyncFromViewModel);
        SyncFromViewModel();
    }

    public void ApplyConfigVisuals(WidgetInstanceConfig config)
    {
        _config = config;
        Left = config.X;
        Top = config.Y;
        Width = Math.Max(140, config.Width);
        Height = Math.Max(70, config.Height);
        Opacity = Math.Clamp(config.Opacity, 0.1, 1.0);
        ResizeMode = config.IsLocked ? ResizeMode.NoResize : ResizeMode.CanResize;

        var bg = ParseColor(config.BackgroundHex, Color.FromRgb(18, 20, 23));
        var fg = ParseColor(config.ForegroundHex, Color.FromRgb(237, 239, 242));
        var accent = ParseColor(config.AccentHex, Color.FromRgb(91, 155, 248));
        var border = ParseColor(config.BorderHex, Color.FromRgb(42, 47, 55));

        _frame.Background = new SolidColorBrush(bg);
        _frame.BorderBrush = new SolidColorBrush(border);
        _frame.BorderThickness = new Thickness(config.BorderThickness);
        _frame.CornerRadius = new CornerRadius(config.CornerRadius);
        _frame.Padding = new Thickness(config.Padding);

        _titleBlock.Text = string.IsNullOrWhiteSpace(config.Title) ? config.Kind.ToString() : config.Title;
        _titleBlock.Foreground = new SolidColorBrush(fg);
        _primaryBlock.Foreground = new SolidColorBrush(fg);
        _secondaryBlock.Foreground = new SolidColorBrush(fg);
        _detailBlock.Foreground = new SolidColorBrush(fg);
        _progressBar.Foreground = new SolidColorBrush(accent);
        _progressBar.Background = new SolidColorBrush(border);
        _sparklinePath.Stroke = new SolidColorBrush(accent);
        _secondarySparklinePath.Stroke = new SolidColorBrush(Color.FromRgb(76, 195, 138));
        _stateIcon.Stroke = new SolidColorBrush(accent);
        _stateMessage.Foreground = new SolidColorBrush(fg);

        try
        {
            var ff = new FontFamily(config.FontFamily);
            _primaryBlock.FontFamily = ff;
            _secondaryBlock.FontFamily = ff;
        }
        catch
        {
        }

        _primaryBlock.FontSize = Math.Clamp(config.FontSize + 6, 12, 56);
        _secondaryBlock.FontSize = Math.Clamp(config.FontSize - 1, 9, 24);

        var hAlign = config.Alignment switch
        {
            WidgetAlignment.Center => TextAlignment.Center,
            WidgetAlignment.Right => TextAlignment.Right,
            _ => TextAlignment.Left
        };
        _primaryBlock.TextAlignment = hAlign;
        _secondaryBlock.TextAlignment = hAlign;
        _detailBlock.TextAlignment = hAlign;

        WindowsMonitorService.ApplyWidgetWindowFlags(this, config.IsClickThrough, config.IsAlwaysOnTop);
    }

    public void ForceClose()
    {
        _isClosingForShutdown = true;
        Close();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (!_isClosingForShutdown)
        {
            e.Cancel = true;
            Hide();
        }
        base.OnClosing(e);
    }

    private void SyncFromViewModel()
    {
        _primaryBlock.Text = _viewModel.PrimaryText;
        _secondaryBlock.Text = _viewModel.SecondaryText;
        _detailBlock.Text = _viewModel.DetailText;

        if (_viewModel.ProgressValue.HasValue)
        {
            _progressBar.Visibility = Visibility.Visible;
            _progressBar.Value = _viewModel.ProgressValue.Value;
        }
        else
        {
            _progressBar.Visibility = Visibility.Collapsed;
        }

        if (_viewModel.SparklineGeometry is not null)
        {
            _sparklinePath.Visibility = Visibility.Visible;
            _sparklinePath.Data = _viewModel.SparklineGeometry;
        }
        else
        {
            _sparklinePath.Visibility = Visibility.Collapsed;
        }

        if (_viewModel.SecondarySparklineGeometry is not null)
        {
            _secondarySparklinePath.Visibility = Visibility.Visible;
            _secondarySparklinePath.Data = _viewModel.SecondarySparklineGeometry;
        }
        else
        {
            _secondarySparklinePath.Visibility = Visibility.Collapsed;
        }

        switch (_viewModel.VisualState)
        {
            case WidgetVisualState.Loading:
                _stateOverlay.Visibility = Visibility.Visible;
                _stateMessage.Text = _viewModel.StatusMessage;
                _retryButton.Visibility = Visibility.Collapsed;
                _stateIcon.Data = Geometry.Parse("M12,2 A10,10 0 1,1 2,12");
                if (!_reducedMotion)
                {
                    var spin = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.2))
                    {
                        RepeatBehavior = RepeatBehavior.Forever
                    };
                    _spinnerTransform.BeginAnimation(RotateTransform.AngleProperty, spin);
                }
                break;

            case WidgetVisualState.Error:
                _spinnerTransform.BeginAnimation(RotateTransform.AngleProperty, null);
                _spinnerTransform.Angle = 0;
                _stateOverlay.Visibility = Visibility.Visible;
                _stateIcon.Data = Geometry.Parse("M12,3 L21,20 L3,20 Z M12,10 L12,14 M12,17 L12,17.5");
                _stateMessage.Text = _viewModel.StatusMessage;
                _retryButton.Visibility = Visibility.Visible;
                break;

            case WidgetVisualState.Unavailable:
                _spinnerTransform.BeginAnimation(RotateTransform.AngleProperty, null);
                _spinnerTransform.Angle = 0;
                _stateOverlay.Visibility = Visibility.Collapsed;
                _detailBlock.Text = _viewModel.StatusMessage;
                break;

            default:
                _spinnerTransform.BeginAnimation(RotateTransform.AngleProperty, null);
                _spinnerTransform.Angle = 0;
                _stateOverlay.Visibility = Visibility.Collapsed;
                break;
        }
    }

    private void BuildInteractiveControls()
    {
        _extraPanel.Children.Clear();
        if (_viewModel is Runtime.CalendarWidgetViewModel cal)
        {
            var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            bar.Children.Add(MakeCompactButton("<", async () => await cal.PreviousPeriodAsync()));
            bar.Children.Add(MakeCompactButton("Today", async () => await cal.GoTodayAsync()));
            bar.Children.Add(MakeCompactButton(">", async () => await cal.NextPeriodAsync()));
            bar.Children.Add(MakeCompactButton("Mode", async () => await cal.CycleViewModeAsync()));
            _extraPanel.Children.Add(bar);
        }
        else if (_viewModel is Runtime.AudioVolumeWidgetViewModel audio)
        {
            var slider = new Slider { Minimum = 0, Maximum = 100, Value = audio.VolumePercent, Margin = new Thickness(0, 4, 0, 4) };
            slider.ValueChanged += (_, e) => audio.ApplyVolume(e.NewValue);
            _extraPanel.Children.Add(slider);
            _extraPanel.Children.Add(MakeCompactButton("Mute", () => audio.ToggleMute()));
        }
        else if (_viewModel is Runtime.MediaControlsWidgetViewModel media)
        {
            var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            bar.Children.Add(MakeCompactButton("Prev", () => media.Previous()));
            bar.Children.Add(MakeCompactButton("Play / Pause", () => media.PlayPause()));
            bar.Children.Add(MakeCompactButton("Next", () => media.Next()));
            _extraPanel.Children.Add(bar);
        }
        else if (_viewModel is Runtime.AppLauncherWidgetViewModel launcher)
        {
            var wrap = new WrapPanel();
            foreach (var item in launcher.Items)
            {
                var btn = MakeCompactButton(item.Label, () => Runtime.AppLauncherWidgetViewModel.Launch(item));
                wrap.Children.Add(btn);
            }
            _extraPanel.Children.Add(wrap);
        }
    }

    private static Button MakeCompactButton(string text, Action action)
    {
        var btn = new Button
        {
            Content = text,
            Margin = new Thickness(2),
            Padding = new Thickness(8, 3, 8, 3),
            Cursor = Cursors.Hand,
            Background = new SolidColorBrush(Color.FromRgb(26, 29, 34)),
            Foreground = new SolidColorBrush(Color.FromRgb(237, 239, 242)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(94, 103, 117)),
            BorderThickness = new Thickness(1)
        };
        btn.Click += (_, _) => action();
        return btn;
    }

    private void OnWidgetMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!_config.IsLocked && !_config.IsClickThrough && e.OriginalSource is not Button && e.OriginalSource is not Slider)
        {
            try { DragMove(); } catch { }
        }
    }

    private void OnWindowBoundsChanged(object? sender, EventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        _config = _config with { X = Left, Y = Top, Width = ActualWidth, Height = ActualHeight };
        _onGeometryChanged(_config);
    }

    private static Color ParseColor(string hex, Color fallback)
    {
        try
        {
            return (Color)ColorConverter.ConvertFromString(hex);
        }
        catch
        {
            return fallback;
        }
    }
}
