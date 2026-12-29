using UniverseWidgets.Core.Models;
using UniverseWidgets.WidgetEngine.Runtime;
using Xunit;

namespace UniverseWidgets.Tests.WidgetEngine;

public sealed class WidgetEngineTests
{
    [Fact]
    public void Catalog_ContainsAllSeventeenBuiltInWidgets()
    {
        Assert.Equal(17, WidgetCatalog.All.Count);
        foreach (WidgetKind kind in Enum.GetValues<WidgetKind>())
        {
            Assert.Contains(WidgetCatalog.All, e => e.Kind == kind);
        }
    }

    [Fact]
    public async Task WidgetFaultBarrier_IsolatesErrorAndSupportsRetry()
    {
        var vm = new ClockWidgetViewModel(WidgetCatalog.CreateDefaultConfig(WidgetKind.Clock), new WidgetsSettings());
        await vm.ExecuteSafeAsync(() => throw new InvalidOperationException("Simulated failure"));
        Assert.Equal(WidgetVisualState.Error, vm.VisualState);
        Assert.Equal("Simulated failure", vm.StatusMessage);

        await vm.RetryAsync();
        Assert.Equal(WidgetVisualState.Ready, vm.VisualState);
    }

    [Fact]
    public void GpuWidget_HonorsUnavailableTelemetryWithoutFabricatingValues()
    {
        var vm = new GpuWidgetViewModel(WidgetCatalog.CreateDefaultConfig(WidgetKind.Gpu));
        var snap = new HardwareSnapshot(
            DateTimeOffset.UtcNow,
            new CpuSnapshot(10, 2400, null, 4, "Test CPU"),
            new MemorySnapshot(50, 1000, 500, 500),
            Array.Empty<DiskDriveSnapshot>(),
            [new GpuSnapshot("Basic Display", null, null, null, null, false, "Unavailable")],
            Array.Empty<NetworkAdapterSnapshot>(),
            new BatterySnapshot(false, false, true, null, null),
            new UptimeSnapshot(TimeSpan.FromMinutes(15)));

        vm.OnHardwareSnapshot(snap);
        Assert.Equal(WidgetVisualState.Unavailable, vm.VisualState);
        Assert.Equal("N/A", vm.PrimaryText);
    }
}
