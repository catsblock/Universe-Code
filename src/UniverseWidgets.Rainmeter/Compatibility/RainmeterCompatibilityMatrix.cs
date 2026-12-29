using UniverseWidgets.Core.Models;

namespace UniverseWidgets.Rainmeter.Compatibility;

public static class RainmeterCompatibilityMatrix
{
    public static readonly IReadOnlyList<CompatibilityEntry> Entries =
    [
        new("Configuration", "INI and @Include / @Include2..N", CompatibilityLevel.FullySupported, "Recursive UTF-16/UTF-8/ANSI parser with cycle guard.", "IniParserTests"),
        new("Configuration", "@Resources and #@# variable", CompatibilityLevel.FullySupported, "Automatic ancestor @Resources discovery.", "IniParserTests"),
        new("Configuration", "MeterStyle, @Inherit, and Groups", CompatibilityLevel.FullySupported, "Pipe-delimited MeterStyle and @Inherit option merging.", "IniParserTests"),
        new("Configuration", "Variables, DynamicVariables, Section Variables", CompatibilityLevel.FullySupported, "Iterative expansion with built-in Rainmeter constants.", "IniParserTests"),
        new("Expressions", "Math formulas and ternary conditions", CompatibilityLevel.FullySupported, "Arithmetic, bitwise, logical, comparison, and math functions.", "MathParserTests"),
        new("Expressions", "IfCondition / IfMatch actions", CompatibilityLevel.FullySupported, "Evaluates numeric and regex conditional triggers.", "MeasureTests"),
        new("Measures", "Time, Calc, String, Loop, Quote", CompatibilityLevel.FullySupported, "Built-in measures updated on skin tick.", "MeasureTests"),
        new("Measures", "CPU, AdvancedCPU, Memory, FreeDiskSpace, Net, Uptime, Power", CompatibilityLevel.FullySupported, "Driven by shared HardwareMonitoringCoordinator.", "MeasureTests"),
        new("Measures", "SysInfo, Registry, FolderInfo, FileView, Process, WiFiStatus, CoreTemp", CompatibilityLevel.PartiallySupported, "Core OS reads supported; firmware sensors depend on hardware.", "MeasureTests"),
        new("Measures", "WebParser (HTTP/HTTPS, Regex, Rainmeter 5.0 JsonPath)", CompatibilityLevel.FullySupported, "Regex captures and JsonPath extraction with domain policy gate.", "WebParserTests"),
        new("Measures", "RunCommand", CompatibilityLevel.FullySupported, "Requires explicit user security approval before execution.", "SecurityTests"),
        new("Measures", "Script (Lua)", CompatibilityLevel.PartiallySupported, "Uses MoonSharp with UTF-8 helpers; LuaJIT FFI requires upstream host.", "LuaTests"),
        new("Measures", "Plugin (Native DLL)", CompatibilityLevel.PartiallySupported, "PE arch check + explicit unsandboxed user approval.", "PluginTests"),
        new("Measures", "ActionTimer, Audio, AudioLevel, DragDrop, InputText, MediaKey, Mouse, NowPlaying, PerfMon, Ping, RecycleManager, ResMon, UsageMonitor, WindowMessage", CompatibilityLevel.PartiallySupported, "Recognized safely; full native parity available via upstream Rainmeter 5.0.3 host.", "MeasureTests"),
        new("Meters", "String, Bar, Image, Shape, Button, Histogram, Line, Roundline", CompatibilityLevel.FullySupported, "Rendered as native WPF vector and control elements.", "MeterTests"),
        new("Meters", "SVG Meter (Rainmeter 5.0)", CompatibilityLevel.PartiallySupported, "Vector path/rect/circle/line SVG parser scaling cleanly with zoom.", "MeterTests"),
        new("Meters", "TextEdit Meter (Rainmeter 5.0)", CompatibilityLevel.FullySupported, "Editable desktop TextBox supporting OnChangeAction and OnEnterAction.", "MeterTests"),
        new("Meters", "Bitmap and Rotator", CompatibilityLevel.PartiallySupported, "Basic image rendering supported; multi-frame sprite slicing pending.", "MeterTests"),
        new("Commands", "Bangs (!SetVariable, !SetOption, !WriteKeyValue, !ShowMeter, !HideMeter, !Refresh, !Log)", CompatibilityLevel.FullySupported, "Chained bracket bang parser and executor.", "BangTests"),
        new("Rainmeter 5.0", "Per-skin Zoom, High-DPI, Dark/Light/Auto Theme, Auto-refresh, Hidden-skin optimization", CompatibilityLevel.FullySupported, "Implemented natively in Universe Widgets host.", "WidgetEngineTests"),
        new("Packaging", "RMSKIN binary footer validation and generation", CompatibilityLevel.FullySupported, "Strict 16-byte footer validation rejecting renamed ZIP files.", "SkinPackagingTests"),
        new("Upstream Bridge", "Isolated Rainmeter.exe WM_COPYDATA IPC host", CompatibilityLevel.FullySupported, "Communicates out-of-process with DummyRainWClass without linking GPLv2 code.", "CompatibilityMatrixTests")
    ];
}
