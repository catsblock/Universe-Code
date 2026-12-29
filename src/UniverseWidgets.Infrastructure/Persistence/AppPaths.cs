using UniverseWidgets.Core.Interfaces;

namespace UniverseWidgets.Infrastructure.Persistence;

public sealed class AppPaths : IAppPaths
{
    public string AppDataRoot { get; }
    public string SettingsDirectory { get; }
    public string LayoutsDirectory { get; }
    public string SkinsDirectory { get; }
    public string PluginsDirectory { get; }
    public string BackupsDirectory { get; }
    public string LogsDirectory { get; }
    public string UserLocalesDirectory { get; }
    public string LocalCacheRoot { get; }
    public string WeatherCacheDirectory { get; }
    public string WebParserCacheDirectory { get; }
    public string TempDirectory { get; }
    public bool IsPortableMode { get; }

    public AppPaths(string? overrideAppDataRoot = null, string? overrideLocalCacheRoot = null, bool? portableMode = null)
    {
        var baseDir = AppContext.BaseDirectory;
        bool detectedPortable = portableMode ?? File.Exists(Path.Combine(baseDir, "portable.mode"));
        IsPortableMode = detectedPortable && string.IsNullOrWhiteSpace(overrideAppDataRoot);

        if (!string.IsNullOrWhiteSpace(overrideAppDataRoot))
        {
            AppDataRoot = Path.GetFullPath(overrideAppDataRoot);
        }
        else if (IsPortableMode)
        {
            AppDataRoot = Path.Combine(baseDir, "Data");
        }
        else
        {
            AppDataRoot = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "CatsBlock",
                "UniverseWidgets");
        }

        if (!string.IsNullOrWhiteSpace(overrideLocalCacheRoot))
        {
            LocalCacheRoot = Path.GetFullPath(overrideLocalCacheRoot);
        }
        else if (IsPortableMode)
        {
            LocalCacheRoot = Path.Combine(baseDir, "Data", "Cache");
        }
        else
        {
            LocalCacheRoot = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "CatsBlock",
                "UniverseWidgets");
        }

        SettingsDirectory = Path.Combine(AppDataRoot, "settings");
        LayoutsDirectory = Path.Combine(AppDataRoot, "layouts");
        SkinsDirectory = Path.Combine(AppDataRoot, "skins");
        PluginsDirectory = Path.Combine(AppDataRoot, "plugins");
        BackupsDirectory = Path.Combine(AppDataRoot, "backups");
        LogsDirectory = Path.Combine(AppDataRoot, "logs");
        UserLocalesDirectory = Path.Combine(AppDataRoot, "locales");

        WeatherCacheDirectory = Path.Combine(LocalCacheRoot, "cache", "weather");
        WebParserCacheDirectory = Path.Combine(LocalCacheRoot, "cache", "webparser");
        TempDirectory = Path.Combine(LocalCacheRoot, "temp");
    }

    public void EnsureCreated()
    {
        Directory.CreateDirectory(AppDataRoot);
        Directory.CreateDirectory(SettingsDirectory);
        Directory.CreateDirectory(LayoutsDirectory);
        Directory.CreateDirectory(SkinsDirectory);
        Directory.CreateDirectory(PluginsDirectory);
        Directory.CreateDirectory(BackupsDirectory);
        Directory.CreateDirectory(LogsDirectory);
        Directory.CreateDirectory(UserLocalesDirectory);
        Directory.CreateDirectory(WeatherCacheDirectory);
        Directory.CreateDirectory(WebParserCacheDirectory);
        Directory.CreateDirectory(TempDirectory);
    }
}
