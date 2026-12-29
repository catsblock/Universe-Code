using UniverseWidgets.Core.Models;

namespace UniverseWidgets.Platform.Compatibility;

public static class PlatformCompatibilityAdvisor
{
    public static string DescribeRainmeterSupport(CpuArchitecture processArchitecture, bool isWindows10Plus, int buildNumber)
    {
        if (!isWindows10Plus)
        {
            return "Requires Windows 10 or Windows 11.";
        }

        if (processArchitecture == CpuArchitecture.X86)
        {
            return "Built-in managed Rainmeter engine active (x86). External upstream bridge targets legacy Rainmeter 4.5.x 32-bit.";
        }

        if (processArchitecture == CpuArchitecture.Arm64)
        {
            return "Built-in managed Rainmeter engine active (ARM64). Native x64/x86 plugin DLLs require matching architecture or upstream host.";
        }

        return buildNumber >= 18362
            ? "Built-in managed Rainmeter engine and upstream Rainmeter 5.0.3 x64 bridge supported."
            : "Built-in managed Rainmeter engine active. Upstream Rainmeter 5.0.3 requires Windows 10 build 18362 or newer.";
    }
}
