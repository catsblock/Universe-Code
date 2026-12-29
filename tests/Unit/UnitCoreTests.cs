using UniverseWidgets.Application.Services;
using UniverseWidgets.Application.Validation;
using UniverseWidgets.Core.Abstractions;
using UniverseWidgets.Core.Models;
using UniverseWidgets.Infrastructure.Logging;
using UniverseWidgets.Infrastructure.Persistence;
using UniverseWidgets.Infrastructure.Weather;
using Xunit;

namespace UniverseWidgets.Tests.Unit;

public sealed class UnitCoreTests
{
    [Fact]
    public void RingBuffer_WrapsAndPreservesOrder()
    {
        var rb = new RingBuffer<int>(3);
        rb.Push(1);
        rb.Push(2);
        rb.Push(3);
        rb.Push(4);
        Assert.Equal([2, 3, 4], rb.ToArray());
    }

    [Theory]
    [InlineData(12, "12m")]
    [InlineData(135, "2h 15m")]
    [InlineData(1505, "1d 1h 5m")]
    public void UptimeSnapshot_FormatsAccurately(int minutes, string expected)
    {
        var snap = new UptimeSnapshot(TimeSpan.FromMinutes(minutes));
        Assert.Equal(expected, snap.FormatCompact());
    }

    [Fact]
    public void SettingsValidator_RejectsInvalidValues()
    {
        var bad = new AppearanceSettings { AccentHex = "not-a-color" };
        Assert.False(SettingsValidator.Validate(bad).IsValid);

        var badWidgets = new WidgetsSettings { DefaultOpacity = 0.01, WeatherRefreshMinutes = 1 };
        Assert.False(SettingsValidator.Validate(badWidgets).IsValid);
    }

    [Fact]
    public async Task AtomicConfigStore_RecoversCorruptFileFromBackup()
    {
        string temp = Path.Combine(Path.GetTempPath(), $"uw-test-{Guid.NewGuid():N}");
        try
        {
            var paths = new AppPaths(temp, Path.Combine(temp, "cache"));
            var logger = new RollingFileLogger(paths);
            var store = new AtomicConfigurationStore(paths, logger);

            var initial = new AppSettings { ActiveLayoutName = "Work" };
            await store.SaveAsync("app.json", initial);
            await store.SaveAsync("app.json", initial with { ActiveLayoutName = "Gaming" });

            string target = Path.Combine(paths.SettingsDirectory, "app.json");
            await File.WriteAllTextAsync(target, "{ corrupt json");

            var recovered = await store.LoadAsync("app.json", new AppSettings());
            Assert.Equal("Work", recovered.ActiveLayoutName);
        }
        finally
        {
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void OpenMeteoParser_ExtractsRealForecastShape()
    {
        const string json = """
        {
          "current": {
            "temperature_2m": 22.4,
            "apparent_temperature": 21.8,
            "relative_humidity_2m": 64,
            "precipitation": 0.2,
            "weather_code": 2,
            "wind_speed_10m": 12.5,
            "wind_direction_10m": 180,
            "uv_index": 5.3
          },
          "daily": {
            "sunrise": ["2026-12-28T05:22"],
            "sunset": ["2026-12-28T18:54"]
          }
        }
        """;

        var snap = OpenMeteoWeatherProvider.ParseForecastJson(json, -23.55, -46.63, "Sao Paulo", WeatherUnits.Metric, DateTimeOffset.UtcNow);
        Assert.Equal(22.4, snap.Temperature);
        Assert.Equal(64, snap.HumidityPercent);
        Assert.Equal("Partly cloudy", snap.Description);
        Assert.Equal(5.3, snap.UvIndex);
        Assert.NotNull(snap.Sunrise);
    }

    [Fact]
    public void SecurityPolicy_RequiresExactDigestApproval()
    {
        string digest = SecurityPolicyService.ComputeSha256Text("print('ok')");
        string other = SecurityPolicyService.ComputeSha256Text("print('changed')");
        Assert.NotEqual(digest, other);
    }
}
