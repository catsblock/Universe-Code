using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Xml.Linq;
using UniverseWidgets.Rainmeter.Configuration;

namespace UniverseWidgets.Rainmeter.Meters;

public abstract class RainmeterMeter
{
    public string Name { get; }
    public string MeterType { get; }
    public RainmeterIniSection Section { get; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public bool Hidden { get; set; }
    public string Group { get; }
    public UIElement? VisualElement { get; protected set; }

    protected RainmeterMeter(RainmeterIniSection section)
    {
        Name = section.Name;
        MeterType = section.GetString("Meter");
        Section = section;
        Hidden = section.GetString("Hidden", "0") == "1";
        Group = section.GetString("Group", string.Empty);
        Width = ParseDouble(section.GetString("W", "0"));
        Height = ParseDouble(section.GetString("H", "0"));
    }

    public bool BelongsToGroup(string groupName) =>
        Group.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
             .Any(g => g.Equals(groupName, StringComparison.OrdinalIgnoreCase));

    public void ResolvePosition(double prevX, double prevY, double prevW, double prevH)
    {
        string rawX = Section.GetString("X", "0").Trim();
        string rawY = Section.GetString("Y", "0").Trim();

        X = ResolveCoord(rawX, prevX, prevW);
        Y = ResolveCoord(rawY, prevY, prevH);
    }

    private static double ResolveCoord(string raw, double prevStart, double prevSize)
    {
        if (raw.EndsWith('r'))
        {
            return prevStart + ParseDouble(raw[..^1]);
        }

        if (raw.EndsWith('R'))
        {
            return prevStart + prevSize + ParseDouble(raw[..^1]);
        }

        return ParseDouble(raw);
    }

    public abstract UIElement BuildVisual(RainmeterSkinConfig config, Func<string, string?> resolveMeasure, Func<string, double?> resolveMeasureNumber, Action<string> executeBang);

    public static Color ParseRainmeterColor(string raw, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(raw)) return fallback;
        raw = raw.Trim();
        if (raw.Contains(','))
        {
            var parts = raw.Split(',', StringSplitOptions.TrimEntries);
            if (parts.Length >= 3 &&
                byte.TryParse(parts[0], out byte r) &&
                byte.TryParse(parts[1], out byte g) &&
                byte.TryParse(parts[2], out byte b))
            {
                byte a = parts.Length >= 4 && byte.TryParse(parts[3], out byte alpha) ? alpha : (byte)255;
                return Color.FromArgb(a, r, g, b);
            }
        }

        string hex = raw.StartsWith('#') ? raw : "#" + raw;
        if (hex.Length == 7)
        {
            try { return (Color)ColorConverter.ConvertFromString(hex); } catch { }
        }
        else if (hex.Length == 9)
        {
            try
            {
                byte r = Convert.ToByte(hex.Substring(1, 2), 16);
                byte g = Convert.ToByte(hex.Substring(3, 2), 16);
                byte b = Convert.ToByte(hex.Substring(5, 2), 16);
                byte a = Convert.ToByte(hex.Substring(7, 2), 16);
                return Color.FromArgb(a, r, g, b);
            }
            catch { }
        }

        return fallback;
    }

    protected static double ParseDouble(string raw, double fallback = 0) =>
        RainmeterMathParser.TryEvaluate(raw, out double v) ? v :
        (double.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out double d) ? d : fallback);
}

public static class RainmeterMeterFactory
{
    public static readonly IReadOnlyList<string> DocumentedMeters =
    [
        "Bar", "Bitmap", "Button", "Histogram", "Image", "Line",
        "Rotator", "Roundline", "Shape", "String", "SVG", "TextEdit"
    ];

    public static RainmeterMeter Create(RainmeterIniSection section)
    {
        return section.GetString("Meter").Trim().ToLowerInvariant() switch
        {
            "string" => new StringMeter(section),
            "bar" => new BarMeter(section),
            "image" => new ImageMeter(section),
            "shape" => new ShapeMeter(section),
            "svg" => new SvgMeter(section),
            "textedit" => new TextEditMeter(section),
            "roundline" => new RoundlineMeter(section),
            "histogram" or "line" => new HistogramMeter(section),
            "button" => new ButtonMeter(section),
            "bitmap" => new ImageMeter(section),
            "rotator" => new ImageMeter(section),
            _ => new StringMeter(section)
        };
    }
}

public sealed class StringMeter(RainmeterIniSection s) : RainmeterMeter(s)
{
    public override UIElement BuildVisual(RainmeterSkinConfig config, Func<string, string?> resolveMeasure, Func<string, double?> _, Action<string> executeBang)
    {
        string text = config.ReplaceVariables(Section.GetString("Text", string.Empty), resolveMeasure);
        if (string.IsNullOrEmpty(text) && Section.TryGetString("MeasureName", out var mn))
        {
            text = resolveMeasure(mn) ?? string.Empty;
        }

        var tb = new TextBlock
        {
            Text = text,
            FontSize = Math.Max(8, ParseDouble(Section.GetString("FontSize", "12"), 12)),
            Foreground = new SolidColorBrush(ParseRainmeterColor(Section.GetString("FontColor", "237,239,242,255"), Colors.White)),
            TextWrapping = Section.GetString("ClipString", "0") == "2" ? TextWrapping.Wrap : TextWrapping.NoWrap,
            Visibility = Hidden ? Visibility.Collapsed : Visibility.Visible
        };

        if (Section.TryGetString("FontFace", out var face) && !string.IsNullOrWhiteSpace(face))
        {
            try { tb.FontFamily = new FontFamily(face); } catch { }
        }

        if (Width > 0) tb.Width = Width;
        if (Height > 0) tb.Height = Height;
        VisualElement = tb;
        return tb;
    }
}

public sealed class BarMeter(RainmeterIniSection s) : RainmeterMeter(s)
{
    public override UIElement BuildVisual(RainmeterSkinConfig config, Func<string, string?> _, Func<string, double?> resolveNum, Action<string> __)
    {
        double val = 0;
        if (Section.TryGetString("MeasureName", out var mn))
        {
            val = resolveNum(mn) ?? 0;
        }

        var pb = new ProgressBar
        {
            Width = Width > 0 ? Width : 120,
            Height = Height > 0 ? Height : 8,
            Minimum = 0,
            Maximum = 100,
            Value = Math.Clamp(val, 0, 100),
            Foreground = new SolidColorBrush(ParseRainmeterColor(Section.GetString("BarColor", "91,155,248,255"), Colors.CornflowerBlue)),
            Background = new SolidColorBrush(ParseRainmeterColor(Section.GetString("SolidColor", "26,29,34,200"), Color.FromArgb(200, 26, 29, 34))),
            BorderThickness = new Thickness(0),
            Visibility = Hidden ? Visibility.Collapsed : Visibility.Visible
        };
        VisualElement = pb;
        return pb;
    }
}

public sealed class ImageMeter(RainmeterIniSection s) : RainmeterMeter(s)
{
    public override UIElement BuildVisual(RainmeterSkinConfig config, Func<string, string?> resolveMeasure, Func<string, double?> _, Action<string> __)
    {
        var img = new Image
        {
            Stretch = Stretch.Uniform,
            Visibility = Hidden ? Visibility.Collapsed : Visibility.Visible
        };
        if (Width > 0) img.Width = Width;
        if (Height > 0) img.Height = Height;

        string rawPath = config.ReplaceVariables(Section.GetString("ImageName", string.Empty), resolveMeasure);
        string full = config.MakePathAbsolute(rawPath);
        if (File.Exists(full))
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(full, UriKind.Absolute);
                bmp.EndInit();
                bmp.Freeze();
                img.Source = bmp;
            }
            catch { }
        }

        VisualElement = img;
        return img;
    }
}

public sealed class ShapeMeter(RainmeterIniSection s) : RainmeterMeter(s)
{
    public override UIElement BuildVisual(RainmeterSkinConfig config, Func<string, string?> resolveMeasure, Func<string, double?> _, Action<string> __)
    {
        var canvas = new Canvas
        {
            Width = Width > 0 ? Width : 120,
            Height = Height > 0 ? Height : 60,
            Visibility = Hidden ? Visibility.Collapsed : Visibility.Visible
        };

        string shapeSpec = config.ReplaceVariables(Section.GetString("Shape", string.Empty), resolveMeasure);
        if (!string.IsNullOrWhiteSpace(shapeSpec))
        {
            var shape = BuildPrimitive(shapeSpec);
            if (shape is not null)
            {
                canvas.Children.Add(shape);
            }
        }

        VisualElement = canvas;
        return canvas;
    }

    private static Shape? BuildPrimitive(string spec)
    {
        var parts = spec.Split('|', StringSplitOptions.TrimEntries);
        var head = parts[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (head.Length == 0) return null;

        Color fillColor = Color.FromRgb(91, 155, 248);
        Color strokeColor = Colors.Transparent;
        double strokeWidth = 0;

        foreach (var mod in parts.Skip(1))
        {
            if (mod.StartsWith("Fill Color", StringComparison.OrdinalIgnoreCase))
            {
                fillColor = ParseRainmeterColor(mod["Fill Color".Length..].Trim(), fillColor);
            }
            else if (mod.StartsWith("Stroke Color", StringComparison.OrdinalIgnoreCase))
            {
                strokeColor = ParseRainmeterColor(mod["Stroke Color".Length..].Trim(), strokeColor);
            }
            else if (mod.StartsWith("StrokeWidth", StringComparison.OrdinalIgnoreCase))
            {
                strokeWidth = ParseDouble(mod["StrokeWidth".Length..].Trim(), 0);
            }
        }

        string kind = head[0].ToLowerInvariant();
        if (kind == "rectangle" && head.Length >= 5)
        {
            var rect = new Rectangle
            {
                Width = Math.Max(0, ParseDouble(head[3])),
                Height = Math.Max(0, ParseDouble(head[4])),
                Fill = new SolidColorBrush(fillColor),
                Stroke = new SolidColorBrush(strokeColor),
                StrokeThickness = strokeWidth
            };
            if (head.Length >= 6)
            {
                double r = Math.Max(0, ParseDouble(head[5]));
                rect.RadiusX = r;
                rect.RadiusY = r;
            }
            Canvas.SetLeft(rect, ParseDouble(head[1]));
            Canvas.SetTop(rect, ParseDouble(head[2]));
            return rect;
        }

        if (kind == "ellipse" && head.Length >= 4)
        {
            double rx = Math.Max(0, ParseDouble(head[3]));
            double ry = head.Length >= 5 ? Math.Max(0, ParseDouble(head[4])) : rx;
            var el = new Ellipse
            {
                Width = rx * 2,
                Height = ry * 2,
                Fill = new SolidColorBrush(fillColor),
                Stroke = new SolidColorBrush(strokeColor),
                StrokeThickness = strokeWidth
            };
            Canvas.SetLeft(el, ParseDouble(head[1]) - rx);
            Canvas.SetTop(el, ParseDouble(head[2]) - ry);
            return el;
        }

        if (kind == "line" && head.Length >= 5)
        {
            return new Line
            {
                X1 = ParseDouble(head[1]),
                Y1 = ParseDouble(head[2]),
                X2 = ParseDouble(head[3]),
                Y2 = ParseDouble(head[4]),
                Stroke = new SolidColorBrush(strokeColor == Colors.Transparent ? fillColor : strokeColor),
                StrokeThickness = Math.Max(1, strokeWidth)
            };
        }

        return null;
    }
}

public sealed class SvgMeter(RainmeterIniSection s) : RainmeterMeter(s)
{
    public static DrawingGroup? ParseSvgContent(string svgXml)
    {
        if (string.IsNullOrWhiteSpace(svgXml)) return null;
        try
        {
            var doc = XDocument.Parse(svgXml);
            var root = doc.Root;
            if (root is null) return null;

            var group = new DrawingGroup();
            foreach (var elem in root.Descendants())
            {
                string local = elem.Name.LocalName.ToLowerInvariant();
                var fillAttr = elem.Attribute("fill")?.Value ?? "#EDEFF2";
                Brush brush = fillAttr.Equals("none", StringComparison.OrdinalIgnoreCase)
                    ? Brushes.Transparent
                    : new SolidColorBrush(ParseRainmeterColor(fillAttr, Color.FromRgb(237, 239, 242)));

                Pen? pen = null;
                var strokeAttr = elem.Attribute("stroke")?.Value;
                if (!string.IsNullOrWhiteSpace(strokeAttr) && !strokeAttr.Equals("none", StringComparison.OrdinalIgnoreCase))
                {
                    double sw = double.TryParse(elem.Attribute("stroke-width")?.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out double w) ? w : 1;
                    pen = new Pen(new SolidColorBrush(ParseRainmeterColor(strokeAttr, Colors.White)), sw);
                }

                Geometry? geo = local switch
                {
                    "path" when elem.Attribute("d") is not null => Geometry.Parse(elem.Attribute("d")!.Value),
                    "rect" => new RectangleGeometry(new Rect(
                        AttrD(elem, "x"), AttrD(elem, "y"), AttrD(elem, "width"), AttrD(elem, "height"))),
                    "circle" => new EllipseGeometry(new Point(AttrD(elem, "cx"), AttrD(elem, "cy")), AttrD(elem, "r"), AttrD(elem, "r")),
                    "line" => new LineGeometry(new Point(AttrD(elem, "x1"), AttrD(elem, "y1")), new Point(AttrD(elem, "x2"), AttrD(elem, "y2"))),
                    _ => null
                };

                if (geo is not null)
                {
                    group.Children.Add(new GeometryDrawing(brush, pen, geo));
                }
            }

            group.Freeze();
            return group;
        }
        catch
        {
            return null;
        }
    }

    private static double AttrD(XElement e, string name) =>
        double.TryParse(e.Attribute(name)?.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out double v) ? v : 0;

    public override UIElement BuildVisual(RainmeterSkinConfig config, Func<string, string?> resolveMeasure, Func<string, double?> _, Action<string> __)
    {
        string raw = config.ReplaceVariables(Section.GetString("SVG", string.Empty), resolveMeasure);
        string xml = string.Empty;
        if (raw.TrimStart().StartsWith('<'))
        {
            xml = raw;
        }
        else
        {
            string path = config.MakePathAbsolute(raw);
            if (File.Exists(path))
            {
                xml = File.ReadAllText(path);
            }
        }

        var group = ParseSvgContent(xml);
        var img = new Image
        {
            Width = Width > 0 ? Width : 48,
            Height = Height > 0 ? Height : 48,
            Stretch = Stretch.Uniform,
            Source = group is not null ? new DrawingImage(group) : null,
            Visibility = Hidden ? Visibility.Collapsed : Visibility.Visible
        };
        VisualElement = img;
        return img;
    }
}

public sealed class TextEditMeter(RainmeterIniSection s) : RainmeterMeter(s)
{
    public override UIElement BuildVisual(RainmeterSkinConfig config, Func<string, string?> resolveMeasure, Func<string, double?> _, Action<string> executeBang)
    {
        var box = new TextBox
        {
            Text = config.ReplaceVariables(Section.GetString("Text", string.Empty), resolveMeasure),
            Width = Width > 0 ? Width : 160,
            Height = Height > 0 ? Height : 28,
            Background = new SolidColorBrush(ParseRainmeterColor(Section.GetString("SolidColor", "26,29,34,255"), Color.FromRgb(26, 29, 34))),
            Foreground = new SolidColorBrush(ParseRainmeterColor(Section.GetString("FontColor", "237,239,242,255"), Color.FromRgb(237, 239, 242))),
            BorderBrush = new SolidColorBrush(Color.FromRgb(94, 103, 117)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(6, 3, 6, 3),
            Visibility = Hidden ? Visibility.Collapsed : Visibility.Visible
        };

        box.TextChanged += (_, _) =>
        {
            if (Section.TryGetString("OnChangeAction", out var onChange))
            {
                executeBang(onChange.Replace("$UserInput$", box.Text, StringComparison.OrdinalIgnoreCase));
            }
        };

        box.KeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Enter && Section.TryGetString("OnEnterAction", out var onEnter))
            {
                executeBang(onEnter.Replace("$UserInput$", box.Text, StringComparison.OrdinalIgnoreCase));
            }
        };

        VisualElement = box;
        return box;
    }
}

public sealed class RoundlineMeter(RainmeterIniSection s) : RainmeterMeter(s)
{
    public override UIElement BuildVisual(RainmeterSkinConfig config, Func<string, string?> _, Func<string, double?> resolveNum, Action<string> __)
    {
        double w = Width > 0 ? Width : 80;
        double h = Height > 0 ? Height : 80;
        double value = Section.TryGetString("MeasureName", out var mn) ? Math.Clamp((resolveNum(mn) ?? 0) / 100.0, 0, 1) : 0.5;
        double radius = Math.Min(w, h) / 2 - 6;
        double angle = value * Math.PI * 2;
        Point center = new(w / 2, h / 2);
        Point start = new(center.X, center.Y - radius);
        Point end = new(center.X + radius * Math.Sin(angle), center.Y - radius * Math.Cos(angle));

        var path = new System.Windows.Shapes.Path
        {
            Width = w,
            Height = h,
            Stroke = new SolidColorBrush(ParseRainmeterColor(Section.GetString("LineColor", "91,155,248,255"), Colors.CornflowerBlue)),
            StrokeThickness = Math.Max(2, ParseDouble(Section.GetString("LineWidth", "4"), 4)),
            Visibility = Hidden ? Visibility.Collapsed : Visibility.Visible
        };

        var geo = new PathGeometry();
        var fig = new PathFigure { StartPoint = start };
        fig.Segments.Add(new ArcSegment(end, new Size(radius, radius), 0, value > 0.5, SweepDirection.Clockwise, true));
        geo.Figures.Add(fig);
        path.Data = geo;
        VisualElement = path;
        return path;
    }
}

public sealed class HistogramMeter(RainmeterIniSection s) : RainmeterMeter(s)
{
    private readonly Queue<double> _samples = new();

    public override UIElement BuildVisual(RainmeterSkinConfig config, Func<string, string?> _, Func<string, double?> resolveNum, Action<string> __)
    {
        double w = Width > 0 ? Width : 140;
        double h = Height > 0 ? Height : 40;
        double val = Section.TryGetString("MeasureName", out var mn) ? Math.Clamp(resolveNum(mn) ?? 0, 0, 100) : 0;
        _samples.Enqueue(val);
        while (_samples.Count > 40) _samples.Dequeue();

        var arr = _samples.ToArray();
        var polyline = new Polyline
        {
            Width = w,
            Height = h,
            Stroke = new SolidColorBrush(ParseRainmeterColor(Section.GetString("PrimaryColor", "91,155,248,255"), Colors.CornflowerBlue)),
            StrokeThickness = 1.5,
            Visibility = Hidden ? Visibility.Collapsed : Visibility.Visible
        };

        double step = arr.Length > 1 ? w / (arr.Length - 1) : w;
        for (int i = 0; i < arr.Length; i++)
        {
            polyline.Points.Add(new Point(i * step, h - (arr[i] / 100.0) * (h - 2) - 1));
        }

        VisualElement = polyline;
        return polyline;
    }
}

public sealed class ButtonMeter(RainmeterIniSection s) : RainmeterMeter(s)
{
    public override UIElement BuildVisual(RainmeterSkinConfig config, Func<string, string?> _, Func<string, double?> __, Action<string> executeBang)
    {
        var btn = new Button
        {
            Content = Name,
            Width = Width > 0 ? Width : 80,
            Height = Height > 0 ? Height : 28,
            Cursor = System.Windows.Input.Cursors.Hand,
            Visibility = Hidden ? Visibility.Collapsed : Visibility.Visible
        };
        btn.Click += (_, _) =>
        {
            if (Section.TryGetString("LeftMouseUpAction", out var action))
            {
                executeBang(action);
            }
        };
        VisualElement = btn;
        return btn;
    }
}
