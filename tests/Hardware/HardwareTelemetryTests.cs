using System.IO;
using UniverseWidgets.Core.Interfaces;
using UniverseWidgets.Core.Models;
using UniverseWidgets.Infrastructure.Logging;
using UniverseWidgets.Infrastructure.Monitoring;
using UniverseWidgets.Infrastructure.Persistence;
using UniverseWidgets.Windows.Hardware;
using Xunit;

namespace UniverseWidgets.Tests.Hardware;

public sealed class HardwareTelemetryTests
{
    [Fact]
    public void WindowsTelemetryProvider_ReturnsGenuineMemoryAndUptime()
    {
        using var provider = new WindowsHardwareTelemetryProvider();
        var snap = provider.Capture(includeDiskActivity: false, includeGpuTelemetry: true, includeCpuTemperature: false, includeWifiTelemetry: false);

        Assert.True(snap.Memory.TotalBytes > 0);
        Assert.True(snap.Memory.UsagePercent is >= 0 and <= 100);
        Assert.True(snap.Uptime.Uptime > TimeSpan.Zero);
        Assert.NotEmpty(snap.Disks);
    }

    [Fact]
    public void Coordinator_DeduplicatesTicksAndHonorsPause()
    {
        string temp = Path.Combine(Path.GetTempPath(), $"uw-hw-{Guid.NewGuid():N}");
        try
        {
            var paths = new AppPaths(temp, Path.Combine(temp, "cache"));
            var logger = new RollingFileLogger(paths);
            using var provider = new WindowsHardwareTelemetryProvider();
            using var coord = new HardwareMonitoringCoordinator(provider, logger, new MonitoringSettings { Enabled = true });
            int count = 0;
            coord.SnapshotUpdated += (_, _) => count++;
            coord.PollNow();
            coord.Pause();
            Assert.True(coord.IsPaused);
            Assert.Equal(1, count);
        }
        finally
        {
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
    }
}
