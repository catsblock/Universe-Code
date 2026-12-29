using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using UniverseWidgets.Core.Interfaces;
using UniverseWidgets.Core.Models;

namespace UniverseWidgets.SkinManager.Library;

public sealed class LayoutManagerService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly IAppPaths _paths;

    public LayoutManagerService(IAppPaths paths)
    {
        _paths = paths;
        _paths.EnsureCreated();
    }

    public IReadOnlyList<LayoutDocument> ListLayouts()
    {
        var results = new List<LayoutDocument>();
        foreach (var file in Directory.EnumerateFiles(_paths.LayoutsDirectory, "*.json"))
        {
            try
            {
                var doc = JsonSerializer.Deserialize<LayoutDocument>(File.ReadAllText(file), JsonOptions);
                if (doc is not null)
                {
                    results.Add(doc);
                }
            }
            catch
            {
            }
        }

        return results.OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public LayoutDocument? LoadLayout(string name)
    {
        string path = GetLayoutPath(name);
        if (!File.Exists(path)) return null;
        return JsonSerializer.Deserialize<LayoutDocument>(File.ReadAllText(path), JsonOptions);
    }

    public void SaveLayout(LayoutDocument layout, bool backupIfExists = true)
    {
        string path = GetLayoutPath(layout.Name);
        if (File.Exists(path) && backupIfExists)
        {
            BackupLayout(layout.Name);
        }

        var updated = layout with { UpdatedUtc = DateTimeOffset.UtcNow };
        string tempPath = path + ".tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(updated, JsonOptions));
        File.Move(tempPath, path, overwrite: true);
    }

    public string BackupLayout(string name)
    {
        string path = GetLayoutPath(name);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Layout '{name}' does not exist.", path);
        }

        string dir = Path.Combine(_paths.BackupsDirectory, "layouts");
        Directory.CreateDirectory(dir);
        string dest = Path.Combine(dir, $"{Sanitize(name)}.{DateTimeOffset.UtcNow:yyyyMMddHHmmssfff}.json");
        File.Copy(path, dest, overwrite: true);
        return dest;
    }

    public LayoutDocument DuplicateLayout(string sourceName, string targetName)
    {
        var source = LoadLayout(sourceName) ?? throw new FileNotFoundException($"Layout '{sourceName}' not found.");
        var copy = source with
        {
            Name = targetName,
            CreatedUtc = DateTimeOffset.UtcNow,
            UpdatedUtc = DateTimeOffset.UtcNow
        };
        SaveLayout(copy, backupIfExists: true);
        return copy;
    }

    public void RenameLayout(string oldName, string newName)
    {
        var existing = LoadLayout(oldName) ?? throw new FileNotFoundException($"Layout '{oldName}' not found.");
        string oldPath = GetLayoutPath(oldName);
        BackupLayout(oldName);
        SaveLayout(existing with { Name = newName }, backupIfExists: true);
        if (!oldName.Equals(newName, StringComparison.OrdinalIgnoreCase) && File.Exists(oldPath))
        {
            File.Delete(oldPath);
        }
    }

    public void DeleteLayout(string name)
    {
        string path = GetLayoutPath(name);
        if (File.Exists(path))
        {
            BackupLayout(name);
            File.Delete(path);
        }
    }

    private string GetLayoutPath(string name) =>
        Path.Combine(_paths.LayoutsDirectory, $"{Sanitize(name)}.json");

    private static string Sanitize(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        string cleaned = new string(name.Trim().Select(c => invalid.Contains(c) ? '-' : c).ToArray());
        return string.IsNullOrWhiteSpace(cleaned) ? "Default" : cleaned;
    }
}
