using UniverseWidgets.Core.Contracts;
using UniverseWidgets.Core.Models;

namespace UniverseWidgets.Application.Validation;

public static class SettingsValidator
{
    public static ValidationResult Validate(AppSettings settings)
    {
        var errors = new List<string>();
        if (settings.SchemaVersion < 1)
        {
            errors.Add("AppSettings.schemaVersion must be >= 1.");
        }

        if (string.IsNullOrWhiteSpace(settings.ActiveLayoutName))
        {
            errors.Add("AppSettings.activeLayoutName cannot be empty.");
        }

        if (settings.UpdateChannel is not ("stable" or "beta"))
        {
            errors.Add("AppSettings.updateChannel must be 'stable' or 'beta'.");
        }

        return errors.Count == 0 ? ValidationResult.Success : ValidationResult.Failure(errors);
    }

    public static ValidationResult Validate(AppearanceSettings settings)
    {
        var errors = new List<string>();
        if (settings.SchemaVersion < 1)
        {
            errors.Add("AppearanceSettings.schemaVersion must be >= 1.");
        }

        if (!IsValidHexColor(settings.AccentHex))
        {
            errors.Add("AppearanceSettings.accentHex must match #RRGGBB.");
        }

        return errors.Count == 0 ? ValidationResult.Success : ValidationResult.Failure(errors);
    }

    public static ValidationResult Validate(WidgetsSettings settings)
    {
        var errors = new List<string>();
        if (settings.SchemaVersion < 1)
        {
            errors.Add("WidgetsSettings.schemaVersion must be >= 1.");
        }

        if (settings.DefaultOpacity is < 0.1 or > 1.0)
        {
            errors.Add("WidgetsSettings.defaultOpacity must be between 0.1 and 1.0.");
        }

        if (settings.WeatherRefreshMinutes is < 5 or > 360)
        {
            errors.Add("WidgetsSettings.weatherRefreshMinutes must be between 5 and 360.");
        }

        if (settings.WeatherLatitude is < -90 or > 90)
        {
            errors.Add("WidgetsSettings.weatherLatitude must be between -90 and 90.");
        }

        if (settings.WeatherLongitude is < -180 or > 180)
        {
            errors.Add("WidgetsSettings.weatherLongitude must be between -180 and 180.");
        }

        if (settings.SnapThresholdPixels is < 0 or > 64)
        {
            errors.Add("WidgetsSettings.snapThresholdPixels must be between 0 and 64.");
        }

        return errors.Count == 0 ? ValidationResult.Success : ValidationResult.Failure(errors);
    }

    public static ValidationResult Validate(MonitoringSettings settings)
    {
        var errors = new List<string>();
        if (settings.SchemaVersion < 1)
        {
            errors.Add("MonitoringSettings.schemaVersion must be >= 1.");
        }

        if (settings.ActiveIntervalMs is < 500 or > 30_000)
        {
            errors.Add("MonitoringSettings.activeIntervalMs must be between 500 and 30000.");
        }

        if (settings.IdleIntervalMs is < 1000 or > 60_000)
        {
            errors.Add("MonitoringSettings.idleIntervalMs must be between 1000 and 60000.");
        }

        if (settings.HistorySampleCount is < 10 or > 300)
        {
            errors.Add("MonitoringSettings.historySampleCount must be between 10 and 300.");
        }

        return errors.Count == 0 ? ValidationResult.Success : ValidationResult.Failure(errors);
    }

    public static ValidationResult Validate(CompatibilitySettings settings)
    {
        var errors = new List<string>();
        if (settings.SchemaVersion < 1)
        {
            errors.Add("CompatibilitySettings.schemaVersion must be >= 1.");
        }

        if (settings.DefaultSkinZoom is < 0.25 or > 4.0)
        {
            errors.Add("CompatibilitySettings.defaultSkinZoom must be between 0.25 and 4.0.");
        }

        if (settings.MaxArchiveExtractedBytes < 1_048_576)
        {
            errors.Add("CompatibilitySettings.maxArchiveExtractedBytes must be at least 1 MiB.");
        }

        if (settings.MaxArchiveEntries < 100)
        {
            errors.Add("CompatibilitySettings.maxArchiveEntries must be at least 100.");
        }

        return errors.Count == 0 ? ValidationResult.Success : ValidationResult.Failure(errors);
    }

    public static bool IsValidHexColor(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length != 7 || value[0] != '#')
        {
            return false;
        }

        for (int i = 1; i < 7; i++)
        {
            char c = value[i];
            bool hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
            if (!hex)
            {
                return false;
            }
        }

        return true;
    }
}
