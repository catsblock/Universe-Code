using System.Globalization;
using System.Text.Json;
using UniverseWidgets.Core.Interfaces;
using UniverseWidgets.Core.Models;

namespace UniverseWidgets.Application.Services;

public sealed class LocalizationService : ILocalizationService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private readonly Dictionary<string, LanguagePackDocument> _packs = new(StringComparer.OrdinalIgnoreCase);
    private string _currentCulture = "en-US";

    public event EventHandler? LanguageChanged;

    public string CurrentCulture => _currentCulture;

    public bool IsRightToLeft =>
        _packs.TryGetValue(_currentCulture, out var pack) && pack.IsRightToLeft;

    public IReadOnlyList<LanguagePackDocument> AvailablePacks =>
        _packs.Values.OrderBy(p => p.DisplayName, StringComparer.OrdinalIgnoreCase).ToList();

    public void RegisterPack(LanguagePackDocument pack)
    {
        if (string.IsNullOrWhiteSpace(pack.Culture))
        {
            return;
        }

        _packs[pack.Culture] = pack;
    }

    public void LoadPacksFromDirectories(IEnumerable<string> directories)
    {
        foreach (var dir in directories)
        {
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
            {
                continue;
            }

            foreach (var file in Directory.EnumerateFiles(dir, "*.json", SearchOption.AllDirectories))
            {
                try
                {
                    var json = File.ReadAllText(file);
                    var pack = JsonSerializer.Deserialize<LanguagePackDocument>(json, JsonOptions);
                    if (pack is not null && !string.IsNullOrWhiteSpace(pack.Culture) && pack.Strings.Count > 0)
                    {
                        _packs[pack.Culture] = pack;
                    }
                }
                catch
                {
                    // Skip malformed third-party pack files without breaking application startup.
                }
            }
        }
    }

    public bool SetCulture(string culture)
    {
        if (string.IsNullOrWhiteSpace(culture))
        {
            return false;
        }

        string? resolved = ResolveCulture(culture);
        if (resolved is null)
        {
            return false;
        }

        _currentCulture = resolved;
        try
        {
            var ci = CultureInfo.GetCultureInfo(resolved);
            CultureInfo.CurrentUICulture = ci;
        }
        catch (CultureNotFoundException)
        {
        }

        LanguageChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public string GetString(string key)
    {
        if (_packs.TryGetValue(_currentCulture, out var current) &&
            current.Strings.TryGetValue(key, out var localized))
        {
            return localized;
        }

        if (_packs.TryGetValue("en-US", out var fallback) &&
            fallback.Strings.TryGetValue(key, out var english))
        {
            return english;
        }

        return key;
    }

    public string GetFormatted(string key, params object[] args)
    {
        var template = GetString(key);
        try
        {
            return string.Format(CultureInfo.CurrentCulture, template, args);
        }
        catch (FormatException)
        {
            return template;
        }
    }

    public string GetPlural(string key, int count)
    {
        string category = count == 0 ? "zero" : count == 1 ? "one" : "other";
        if (_packs.TryGetValue(_currentCulture, out var current) &&
            current.Plurals.TryGetValue(key, out var forms))
        {
            if (forms.TryGetValue(category, out var exact))
            {
                return string.Format(CultureInfo.CurrentCulture, exact, count);
            }

            if (forms.TryGetValue("other", out var other))
            {
                return string.Format(CultureInfo.CurrentCulture, other, count);
            }
        }

        if (_packs.TryGetValue("en-US", out var en) &&
            en.Plurals.TryGetValue(key, out var enForms))
        {
            if (enForms.TryGetValue(category, out var exact))
            {
                return string.Format(CultureInfo.CurrentCulture, exact, count);
            }

            if (enForms.TryGetValue("other", out var other))
            {
                return string.Format(CultureInfo.CurrentCulture, other, count);
            }
        }

        return $"{count} {key}";
    }

    private string? ResolveCulture(string culture)
    {
        if (_packs.ContainsKey(culture))
        {
            return culture;
        }

        var prefix = culture.Split('-')[0];
        return _packs.Keys.FirstOrDefault(k =>
            k.StartsWith(prefix + "-", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(k, prefix, StringComparison.OrdinalIgnoreCase));
    }
}
