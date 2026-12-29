using System.Globalization;
using System.Text.Json;
using UniverseWidgets.Core.Interfaces;
using UniverseWidgets.Core.Models;

namespace UniverseWidgets.Infrastructure.Weather;

public sealed class OpenMeteoWeatherProvider : IWeatherProvider
{
    private const string GeocodingBaseUrl = "https://geocoding-api.open-meteo.com/v1/search";
    private const string ForecastBaseUrl = "https://api.open-meteo.com/v1/forecast";

    private readonly HttpClient _http;
    private readonly IAppPaths _paths;
    private readonly IAppLogger _logger;

    public OpenMeteoWeatherProvider(IAppPaths paths, IAppLogger logger, HttpClient? httpClient = null)
    {
        _paths = paths;
        _logger = logger;
        _http = httpClient ?? new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(12)
        };
        _http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "UniverseWidgetsByCatsBlock/1.0");
    }

    public async Task<IReadOnlyList<WeatherLocationResult>> SearchLocationsAsync(string query, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return Array.Empty<WeatherLocationResult>();
        }

        var url = $"{GeocodingBaseUrl}?name={Uri.EscapeDataString(query.Trim())}&count=8&language=en&format=json";
        var json = await _http.GetStringAsync(url, ct).ConfigureAwait(false);
        return ParseLocationsJson(json);
    }

    public async Task<WeatherSnapshot> GetWeatherAsync(
        double latitude,
        double longitude,
        string locationName,
        WeatherUnits units,
        int cacheMinutes,
        bool allowNetwork,
        CancellationToken ct = default)
    {
        var cachePath = GetCacheFilePath(latitude, longitude, units);
        var cached = await TryReadCacheAsync(cachePath, ct).ConfigureAwait(false);

        if (cached is not null &&
            (DateTimeOffset.UtcNow - cached.FetchedUtc) < TimeSpan.FromMinutes(Math.Max(5, cacheMinutes)))
        {
            return cached with { IsFromCache = true };
        }

        if (!allowNetwork)
        {
            if (cached is not null)
            {
                return cached with { IsFromCache = true };
            }

            throw new InvalidOperationException("Weather network access is disabled and no cached forecast is available.");
        }

        try
        {
            string tempUnit = units == WeatherUnits.Imperial ? "fahrenheit" : "celsius";
            string windUnit = units == WeatherUnits.Imperial ? "mph" : "kmh";
            string precipUnit = units == WeatherUnits.Imperial ? "inch" : "mm";

            string lat = latitude.ToString("F4", CultureInfo.InvariantCulture);
            string lon = longitude.ToString("F4", CultureInfo.InvariantCulture);

            string url = $"{ForecastBaseUrl}?latitude={lat}&longitude={lon}" +
                         "&current=temperature_2m,relative_humidity_2m,apparent_temperature,precipitation,weather_code,wind_speed_10m,wind_direction_10m,uv_index" +
                         "&daily=sunrise,sunset&timezone=auto&forecast_days=1" +
                         $"&temperature_unit={tempUnit}&wind_speed_unit={windUnit}&precipitation_unit={precipUnit}";

            var json = await _http.GetStringAsync(url, ct).ConfigureAwait(false);
            var snapshot = ParseForecastJson(json, latitude, longitude, locationName, units, DateTimeOffset.UtcNow);
            await WriteCacheAsync(cachePath, snapshot, ct).ConfigureAwait(false);
            return snapshot;
        }
        catch (Exception ex) when (cached is not null)
        {
            _logger.Warn("Weather", $"Open-Meteo refresh failed, serving cached data: {ex.Message}");
            return cached with { IsFromCache = true };
        }
    }

    public static IReadOnlyList<WeatherLocationResult> ParseLocationsJson(string json)
    {
        var results = new List<WeatherLocationResult>();
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("results", out var array) || array.ValueKind != JsonValueKind.Array)
        {
            return results;
        }

        foreach (var item in array.EnumerateArray())
        {
            results.Add(new WeatherLocationResult(
                item.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "",
                item.TryGetProperty("country", out var c) ? c.GetString() ?? "" : "",
                item.TryGetProperty("admin1", out var a) ? a.GetString() ?? "" : "",
                item.TryGetProperty("latitude", out var lat) ? lat.GetDouble() : 0,
                item.TryGetProperty("longitude", out var lon) ? lon.GetDouble() : 0,
                item.TryGetProperty("timezone", out var tz) ? tz.GetString() ?? "UTC" : "UTC"));
        }

        return results;
    }

    public static WeatherSnapshot ParseForecastJson(
        string json,
        double latitude,
        double longitude,
        string locationName,
        WeatherUnits units,
        DateTimeOffset fetchedUtc)
    {
        using var doc = JsonDocument.Parse(json);
        var current = doc.RootElement.GetProperty("current");

        int wmoCode = current.TryGetProperty("weather_code", out var wc) ? wc.GetInt32() : 0;
        var (conditionKey, description) = MapWmoCode(wmoCode);

        double? uv = null;
        if (current.TryGetProperty("uv_index", out var uvProp) && uvProp.ValueKind == JsonValueKind.Number)
        {
            uv = uvProp.GetDouble();
        }

        DateTimeOffset? sunrise = null;
        DateTimeOffset? sunset = null;
        if (doc.RootElement.TryGetProperty("daily", out var daily))
        {
            if (daily.TryGetProperty("sunrise", out var srArr) && srArr.ValueKind == JsonValueKind.Array && srArr.GetArrayLength() > 0 &&
                DateTimeOffset.TryParse(srArr[0].GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var sr))
            {
                sunrise = sr;
            }

            if (daily.TryGetProperty("sunset", out var ssArr) && ssArr.ValueKind == JsonValueKind.Array && ssArr.GetArrayLength() > 0 &&
                DateTimeOffset.TryParse(ssArr[0].GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var ss))
            {
                sunset = ss;
            }
        }

        return new WeatherSnapshot(
            locationName,
            latitude,
            longitude,
            current.GetProperty("temperature_2m").GetDouble(),
            current.TryGetProperty("apparent_temperature", out var app) ? app.GetDouble() : current.GetProperty("temperature_2m").GetDouble(),
            current.TryGetProperty("relative_humidity_2m", out var hum) ? hum.GetInt32() : 0,
            current.TryGetProperty("wind_speed_10m", out var ws) ? ws.GetDouble() : 0,
            current.TryGetProperty("wind_direction_10m", out var wd) ? wd.GetInt32() : 0,
            current.TryGetProperty("precipitation", out var pr) ? pr.GetDouble() : 0,
            uv,
            wmoCode,
            conditionKey,
            description,
            sunrise,
            sunset,
            units,
            fetchedUtc,
            IsFromCache: false,
            ProviderName: "Open-Meteo");
    }

    public static (string Key, string Description) MapWmoCode(int code) => code switch
    {
        0 => ("clear", "Clear sky"),
        1 => ("mostly_clear", "Mainly clear"),
        2 => ("partly_cloudy", "Partly cloudy"),
        3 => ("overcast", "Overcast"),
        45 or 48 => ("fog", "Fog"),
        51 or 53 or 55 => ("drizzle", "Drizzle"),
        56 or 57 => ("freezing_drizzle", "Freezing drizzle"),
        61 or 63 or 65 => ("rain", "Rain"),
        66 or 67 => ("freezing_rain", "Freezing rain"),
        71 or 73 or 75 or 77 => ("snow", "Snow"),
        80 or 81 or 82 => ("showers", "Rain showers"),
        85 or 86 => ("snow_showers", "Snow showers"),
        95 => ("thunderstorm", "Thunderstorm"),
        96 or 99 => ("thunderstorm_hail", "Thunderstorm with hail"),
        _ => ("unknown", "Unknown conditions")
    };

    private string GetCacheFilePath(double lat, double lon, WeatherUnits units)
    {
        _paths.EnsureCreated();
        var key = $"{lat.ToString("F2", CultureInfo.InvariantCulture)}_{lon.ToString("F2", CultureInfo.InvariantCulture)}_{units}";
        key = key.Replace('-', 'm').Replace('.', 'p');
        return Path.Combine(_paths.WeatherCacheDirectory, $"forecast_{key}.json");
    }

    private static async Task<WeatherSnapshot?> TryReadCacheAsync(string path, CancellationToken ct)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var json = await File.ReadAllTextAsync(path, ct).ConfigureAwait(false);
            return JsonSerializer.Deserialize<WeatherSnapshot>(json);
        }
        catch
        {
            return null;
        }
    }

    private static async Task WriteCacheAsync(string path, WeatherSnapshot snapshot, CancellationToken ct)
    {
        var tempPath = path + ".tmp";
        var json = JsonSerializer.Serialize(snapshot);
        await File.WriteAllTextAsync(tempPath, json, ct).ConfigureAwait(false);
        File.Move(tempPath, path, overwrite: true);
    }
}
