using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using UniverseWidgets.Core.Interfaces;

namespace UniverseWidgets.Infrastructure.Persistence;

public sealed class AtomicConfigurationStore : IConfigurationStore
{
    public static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly IAppPaths _paths;
    private readonly IAppLogger _logger;
    private readonly SemaphoreSlim _ioGate = new(1, 1);

    public AtomicConfigurationStore(IAppPaths paths, IAppLogger logger)
    {
        _paths = paths;
        _logger = logger;
        _paths.EnsureCreated();
    }

    public async Task<T> LoadAsync<T>(string fileName, T fallback, CancellationToken ct = default) where T : class
    {
        ValidateRelativeFileName(fileName);
        var path = Path.Combine(_paths.SettingsDirectory, fileName);

        await _ioGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (!File.Exists(path))
            {
                await WriteAtomicCoreAsync(path, fallback, ct).ConfigureAwait(false);
                return fallback;
            }

            try
            {
                var json = await File.ReadAllTextAsync(path, ct).ConfigureAwait(false);
                var parsed = JsonSerializer.Deserialize<T>(json, SerializerOptions);
                if (parsed is not null)
                {
                    return parsed;
                }
            }
            catch (JsonException ex)
            {
                _logger.Error("Config", $"Corrupt configuration file '{fileName}'. Quarantining and checking backups.", ex);
                QuarantineCorruptFile(path, fileName);

                var recovered = await TryRecoverFromLatestBackupAsync<T>(fileName, ct).ConfigureAwait(false);
                if (recovered is not null)
                {
                    await WriteAtomicCoreAsync(path, recovered, ct).ConfigureAwait(false);
                    _logger.Info("Config", $"Recovered '{fileName}' from latest backup.");
                    return recovered;
                }
            }

            return fallback;
        }
        finally
        {
            _ioGate.Release();
        }
    }

    public async Task SaveAsync<T>(string fileName, T value, CancellationToken ct = default) where T : class
    {
        ValidateRelativeFileName(fileName);
        var path = Path.Combine(_paths.SettingsDirectory, fileName);

        await _ioGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (File.Exists(path))
            {
                CopyBackupCore(path, fileName, "autosave");
            }

            await WriteAtomicCoreAsync(path, value, ct).ConfigureAwait(false);
        }
        finally
        {
            _ioGate.Release();
        }
    }

    public async Task<string> BackupFileAsync(string fileName, string reason, CancellationToken ct = default)
    {
        ValidateRelativeFileName(fileName);
        var path = Path.Combine(_paths.SettingsDirectory, fileName);

        await _ioGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (!File.Exists(path))
            {
                throw new FileNotFoundException($"Configuration file '{fileName}' does not exist.", path);
            }

            return CopyBackupCore(path, fileName, reason);
        }
        finally
        {
            _ioGate.Release();
        }
    }

    public async Task ExportAllAsync(string destinationZipPath, CancellationToken ct = default)
    {
        await _ioGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var fullDest = Path.GetFullPath(destinationZipPath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullDest)!);
            if (File.Exists(fullDest))
            {
                File.Delete(fullDest);
            }

            using var fs = new FileStream(fullDest, FileMode.Create, FileAccess.Write, FileShare.None);
            using var archive = new ZipArchive(fs, ZipArchiveMode.Create);

            AddDirectoryToZip(archive, _paths.SettingsDirectory, "settings");
            AddDirectoryToZip(archive, _paths.LayoutsDirectory, "layouts");
        }
        finally
        {
            _ioGate.Release();
        }
    }

    public async Task<int> ImportAllAsync(string sourceZipPath, CancellationToken ct = default)
    {
        await _ioGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (!File.Exists(sourceZipPath))
            {
                throw new FileNotFoundException("Backup archive not found.", sourceZipPath);
            }

            var backupRoot = Path.Combine(_paths.BackupsDirectory, $"pre-import-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}");
            Directory.CreateDirectory(backupRoot);

            int restored = 0;
            using var fs = new FileStream(sourceZipPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var archive = new ZipArchive(fs, ZipArchiveMode.Read);

            var canonicalSettings = Path.GetFullPath(_paths.SettingsDirectory) + Path.DirectorySeparatorChar;
            var canonicalLayouts = Path.GetFullPath(_paths.LayoutsDirectory) + Path.DirectorySeparatorChar;

            foreach (var entry in archive.Entries)
            {
                if (string.IsNullOrEmpty(entry.Name))
                {
                    continue;
                }

                var normalized = entry.FullName.Replace('\\', '/');
                if (normalized.Contains("..", StringComparison.Ordinal) || Path.IsPathRooted(normalized))
                {
                    throw new InvalidDataException($"Rejected unsafe path in configuration archive: {entry.FullName}");
                }

                string? targetPath = null;
                if (normalized.StartsWith("settings/", StringComparison.OrdinalIgnoreCase))
                {
                    var rel = normalized["settings/".Length..].Replace('/', Path.DirectorySeparatorChar);
                    var candidate = Path.GetFullPath(Path.Combine(_paths.SettingsDirectory, rel));
                    if (candidate.StartsWith(canonicalSettings, StringComparison.OrdinalIgnoreCase))
                    {
                        targetPath = candidate;
                    }
                }
                else if (normalized.StartsWith("layouts/", StringComparison.OrdinalIgnoreCase))
                {
                    var rel = normalized["layouts/".Length..].Replace('/', Path.DirectorySeparatorChar);
                    var candidate = Path.GetFullPath(Path.Combine(_paths.LayoutsDirectory, rel));
                    if (candidate.StartsWith(canonicalLayouts, StringComparison.OrdinalIgnoreCase))
                    {
                        targetPath = candidate;
                    }
                }

                if (targetPath is null || !targetPath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                using (var s = entry.Open())
                using (var ms = new MemoryStream())
                {
                    await s.CopyToAsync(ms, ct).ConfigureAwait(false);
                    var bytes = ms.ToArray();
                    using var _ = JsonDocument.Parse(bytes);

                    if (File.Exists(targetPath))
                    {
                        File.Copy(targetPath, Path.Combine(backupRoot, Path.GetFileName(targetPath)), overwrite: true);
                    }

                    Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
                    var tempPath = targetPath + ".tmp";
                    await File.WriteAllBytesAsync(tempPath, bytes, ct).ConfigureAwait(false);
                    File.Move(tempPath, targetPath, overwrite: true);
                    restored++;
                }
            }

            return restored;
        }
        finally
        {
            _ioGate.Release();
        }
    }

    private async Task WriteAtomicCoreAsync<T>(string path, T value, CancellationToken ct)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var json = JsonSerializer.Serialize(value, SerializerOptions);
        var tempPath = $"{path}.{Guid.NewGuid():N}.tmp";

        try
        {
            await using (var fs = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, useAsync: true))
            await using (var writer = new StreamWriter(fs))
            {
                await writer.WriteAsync(json.AsMemory(), ct).ConfigureAwait(false);
                await writer.FlushAsync(ct).ConfigureAwait(false);
                fs.Flush(flushToDisk: true);
            }

            File.Move(tempPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                try { File.Delete(tempPath); } catch { }
            }
        }
    }

    private string CopyBackupCore(string sourcePath, string fileName, string reason)
    {
        var settingsBackups = Path.Combine(_paths.BackupsDirectory, "settings");
        Directory.CreateDirectory(settingsBackups);
        var stem = Path.GetFileNameWithoutExtension(fileName);
        var ext = Path.GetExtension(fileName);
        var safeReason = SanitizeFileToken(reason);
        var dest = Path.Combine(settingsBackups, $"{stem}.{DateTimeOffset.UtcNow:yyyyMMddHHmmssfff}.{safeReason}{ext}");
        File.Copy(sourcePath, dest, overwrite: true);

        PruneOldBackups(settingsBackups, stem, ext, keepCount: 15);
        return dest;
    }

    private void QuarantineCorruptFile(string sourcePath, string fileName)
    {
        var quarantineDir = Path.Combine(_paths.BackupsDirectory, "quarantine");
        Directory.CreateDirectory(quarantineDir);
        var dest = Path.Combine(quarantineDir, $"{fileName}.corrupt.{DateTimeOffset.UtcNow:yyyyMMddHHmmssfff}.bak");
        try
        {
            File.Move(sourcePath, dest, overwrite: true);
        }
        catch (IOException ex)
        {
            _logger.Warn("Config", $"Unable to move corrupt file '{fileName}' to quarantine: {ex.Message}");
        }
    }

    private async Task<T?> TryRecoverFromLatestBackupAsync<T>(string fileName, CancellationToken ct) where T : class
    {
        var settingsBackups = Path.Combine(_paths.BackupsDirectory, "settings");
        if (!Directory.Exists(settingsBackups))
        {
            return null;
        }

        var stem = Path.GetFileNameWithoutExtension(fileName);
        var ext = Path.GetExtension(fileName);
        var candidates = Directory.EnumerateFiles(settingsBackups, $"{stem}.*{ext}")
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .ToList();

        foreach (var candidate in candidates)
        {
            try
            {
                var json = await File.ReadAllTextAsync(candidate, ct).ConfigureAwait(false);
                var parsed = JsonSerializer.Deserialize<T>(json, SerializerOptions);
                if (parsed is not null)
                {
                    return parsed;
                }
            }
            catch
            {
                // Skip unreadable backup and continue checking older copies.
            }
        }

        return null;
    }

    private static void PruneOldBackups(string dir, string stem, string ext, int keepCount)
    {
        var files = Directory.EnumerateFiles(dir, $"{stem}.*{ext}")
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .Skip(keepCount)
            .ToList();

        foreach (var f in files)
        {
            try { File.Delete(f); } catch { }
        }
    }

    private static void AddDirectoryToZip(ZipArchive archive, string directory, string prefix)
    {
        if (!Directory.Exists(directory))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(directory, "*.json", SearchOption.TopDirectoryOnly))
        {
            var entryName = $"{prefix}/{Path.GetFileName(file)}";
            archive.CreateEntryFromFile(file, entryName, CompressionLevel.Optimal);
        }
    }

    private static void ValidateRelativeFileName(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName) ||
            fileName.Contains(Path.DirectorySeparatorChar) ||
            fileName.Contains(Path.AltDirectorySeparatorChar) ||
            fileName.Contains("..", StringComparison.Ordinal))
        {
            throw new ArgumentException($"Invalid settings file name: '{fileName}'.", nameof(fileName));
        }
    }

    private static string SanitizeFileToken(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return new string(value.Select(c => invalid.Contains(c) || c == ' ' ? '-' : c).ToArray());
    }
}
