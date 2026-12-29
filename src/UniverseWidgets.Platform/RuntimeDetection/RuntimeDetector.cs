using System.Runtime.InteropServices;
using UniverseWidgets.Core.Models;
using UniverseWidgets.Platform.Architecture;

namespace UniverseWidgets.Platform.RuntimeDetection;

public sealed record RuntimeEnvironmentInfo(
    string OsDescription,
    Version OsVersion,
    bool IsWindows11OrNewer,
    bool IsWindows10OrNewer,
    bool Is64BitOs,
    bool Is64BitProcess,
    CpuArchitecture ProcessArchitecture,
    CpuArchitecture OsArchitecture,
    string DotNetVersion,
    bool SupportsUpstreamRainmeter5);

public static class RuntimeDetector
{
    public static RuntimeEnvironmentInfo Detect()
    {
        var osVersion = Environment.OSVersion.Version;
        bool isWindows = OperatingSystem.IsWindows();
        bool isWin10 = isWindows && osVersion.Major >= 10;
        bool isWin11 = isWindows && osVersion.Major >= 10 && osVersion.Build >= 22000;
        bool is64Os = Environment.Is64BitOperatingSystem;
        bool supportsRm5 = isWin10 && is64Os && osVersion.Build >= 18362;

        var osArch = RuntimeInformation.OSArchitecture switch
        {
            System.Runtime.InteropServices.Architecture.X86 => CpuArchitecture.X86,
            System.Runtime.InteropServices.Architecture.X64 => CpuArchitecture.X64,
            System.Runtime.InteropServices.Architecture.Arm64 => CpuArchitecture.Arm64,
            _ => CpuArchitecture.Unknown
        };

        return new RuntimeEnvironmentInfo(
            RuntimeInformation.OSDescription,
            osVersion,
            isWin11,
            isWin10,
            is64Os,
            Environment.Is64BitProcess,
            PeArchitectureInspector.CurrentProcessArchitecture,
            osArch,
            RuntimeInformation.FrameworkDescription,
            supportsRm5);
    }
}
