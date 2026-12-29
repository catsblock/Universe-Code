namespace UniverseWidgets.Core.Models;

public enum CpuArchitecture
{
    Unknown = 0,
    X86 = 1,
    X64 = 2,
    Arm64 = 3,
    Arm64Ec = 4
}

public enum ThemeMode
{
    Dark = 0,
    Light = 1,
    System = 2
}

public enum WidgetKind
{
    Clock,
    Date,
    Calendar,
    Cpu,
    Memory,
    Disk,
    Gpu,
    Network,
    Uptime,
    Weather,
    Battery,
    AudioVolume,
    MediaControls,
    SystemInfo,
    CustomText,
    PerformanceGraph,
    AppLauncher
}

public enum WidgetVisualState
{
    Loading,
    Ready,
    Unavailable,
    Error
}

public enum WeatherUnits
{
    Metric,
    Imperial
}

public enum RainmeterRuntimeMode
{
    Managed,
    UpstreamProcess,
    Hybrid
}

public enum CompatibilityLevel
{
    FullySupported,
    PartiallySupported,
    Unsupported,
    NotApplicable
}

public enum LogLevel
{
    Debug = 0,
    Info = 1,
    Warning = 2,
    Error = 3
}

public enum SecurityPermissionKind
{
    LuaScript,
    NativePluginDll,
    RunCommand,
    WebParserDomain
}

public enum WidgetAlignment
{
    Left,
    Center,
    Right
}
