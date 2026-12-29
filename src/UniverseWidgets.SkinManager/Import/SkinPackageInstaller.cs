using System.IO;
using System.IO.Compression;
using SharpCompress.Archives;
using UniverseWidgets.Core.Contracts;
using UniverseWidgets.Core.Interfaces;

namespace UniverseWidgets.SkinManager.Import;

public sealed record SkinInstallResult(bool Success, string Message, IReadOnlyList<string> InstalledSkinFolders, string? BackupDirectory);

public sealed class SkinPackageInstaller
{
    private readonly IAppPaths _paths;
    private readonly IAppLogger _logger;

    public SkinPackageInstaller(IAppPaths paths, IAppLogger logger)
    {
        _paths = paths;
        _logger = logger;
        _paths.EnsureCreated();
    }

    public PackageInspectionReport InspectAny(string path)
    {
        if (Directory.Exists(path))
        {
            return InspectFolder(path);
        }

        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".rmskin")
        {
            return RmskinPackageValidator.InspectRmskin(path);
        }

        return InspectArchive(path, ext.TrimStart('.').ToUpperInvariant());
    }

    public SkinInstallResult Install(string sourcePath, bool backupExisting = true, bool mergeSkins = false, long maxBytes = 536_870_912, int maxEntries = 10_000)
    {
        var report = InspectAny(sourcePath);
        if (!report.IsValidPackage)
        {
            return new SkinInstallResult(false, report.ValidationError ?? "Invalid package.", Array.Empty<string>(), null);
        }

        if (report.EntryCount > maxEntries)
        {
            return new SkinInstallResult(false, $"Archive exceeds maximum entry limit ({maxEntries}).", Array.Empty<string>(), null);
        }

        if (report.TotalUncompressedBytes > maxBytes)
        {
            return new SkinInstallResult(false, $"Archive exceeds maximum extracted size limit ({maxBytes} bytes).", Array.Empty<string>(), null);
        }

        string? backupDir = null;
        var installed = new List<string>();

        if (Directory.Exists(sourcePath))
        {
            string skinName = new DirectoryInfo(sourcePath).Name;
            string dest = Path.Combine(_paths.SkinsDirectory, skinName);
            if (Directory.Exists(dest) && backupExisting)
            {
                backupDir = BackupFolder(dest, skinName);
            }

            CopyDirectory(sourcePath, dest);
            installed.Add(skinName);
            return new SkinInstallResult(true, $"Installed folder skin '{skinName}'.", installed, backupDir);
        }

        string ext = Path.GetExtension(sourcePath).ToLowerInvariant();
        if (ext == ".rmskin")
        {
            using var fs = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (!RmskinFooter.TryRead(fs, out var footer, out string err) || footer is null)
            {
                return new SkinInstallResult(false, err, Array.Empty<string>(), null);
            }

            foreach (var s in report.Skins)
            {
                string existing = Path.Combine(_paths.SkinsDirectory, s);
                if (Directory.Exists(existing) && backupExisting)
                {
                    backupDir = BackupFolder(existing, s);
                }
            }

            using var slice = new BoundedReadStream(fs, footer.ZipSize);
            using var archive = new ZipArchive(slice, ZipArchiveMode.Read, leaveOpen: true);

            long extractedBytes = 0;
            foreach (var entry in archive.Entries)
            {
                if (string.IsNullOrEmpty(entry.Name)) continue;
                string norm = entry.FullName.Replace('\\', '/');

                string? targetPath = null;
                if (norm.StartsWith("Skins/", StringComparison.OrdinalIgnoreCase))
                {
                    string rel = norm["Skins/".Length..];
                    targetPath = SafeArchivePathGuard.ResolveContainedPath(_paths.SkinsDirectory, rel);
                }
                else if (norm.StartsWith("Layouts/", StringComparison.OrdinalIgnoreCase))
                {
                    string rel = norm["Layouts/".Length..];
                    targetPath = SafeArchivePathGuard.ResolveContainedPath(_paths.LayoutsDirectory, rel);
                }
                else if (norm.StartsWith("Plugins/", StringComparison.OrdinalIgnoreCase))
                {
                    string rel = norm["Plugins/".Length..];
                    targetPath = SafeArchivePathGuard.ResolveContainedPath(_paths.PluginsDirectory, rel);
                }

                if (targetPath is null) continue;

                extractedBytes += entry.Length;
                if (extractedBytes > maxBytes)
                {
                    return new SkinInstallResult(false, "Extraction aborted: uncompressed size limit exceeded.", installed, backupDir);
                }

                Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
                entry.ExtractToFile(targetPath, overwrite: mergeSkins || backupExisting);
            }

            installed.AddRange(report.Skins);
            _logger.Info("SkinInstaller", $"Installed RMSKIN '{report.Name}' v{report.Version}.");
            return new SkinInstallResult(true, $"Installed '{report.Name}' ({installed.Count} skin root(s)).", installed, backupDir);
        }

        // General ZIP / RAR / 7Z archive import.
        string archiveStem = Path.GetFileNameWithoutExtension(sourcePath);
        string archiveDest = Path.Combine(_paths.SkinsDirectory, archiveStem);
        if (Directory.Exists(archiveDest) && backupExisting)
        {
            backupDir = BackupFolder(archiveDest, archiveStem);
        }

        using (var archive = ArchiveFactory.OpenArchive(sourcePath))
        {
            long extractedBytes = 0;
            foreach (var entry in archive.Entries.Where(e => !e.IsDirectory))
            {
                string key = entry.Key ?? string.Empty;
                string target = SafeArchivePathGuard.ResolveContainedPath(archiveDest, key);
                extractedBytes += entry.Size;
                if (extractedBytes > maxBytes)
                {
                    return new SkinInstallResult(false, "Extraction aborted: uncompressed size limit exceeded.", installed, backupDir);
                }

                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                using var input = entry.OpenEntryStream();
                using var output = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None);
                input.CopyTo(output);
            }
        }

        installed.Add(archiveStem);
        return new SkinInstallResult(true, $"Imported archive '{archiveStem}'.", installed, backupDir);
    }

    private static PackageInspectionReport InspectFolder(string folder)
    {
        var lua = new List<string>();
        var plugins = new List<string>();
        var fonts = new List<string>();
        var runCommands = new List<string>();
        var webUrls = new List<string>();
        var warnings = new List<string>();
        long total = 0;
        int count = 0;

        foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            count++;
            var fi = new FileInfo(file);
            total += fi.Length;
            string rel = Path.GetRelativePath(folder, file);
            string ext = fi.Extension.ToLowerInvariant();
            if (ext == ".lua") lua.Add(rel);
            else if (ext is ".dll" or ".exe") plugins.Add(rel);
            else if (ext is ".ttf" or ".otf") fonts.Add(rel);
            else if (ext is ".ini" or ".inc")
            {
                RmskinPackageValidator.ScanSkinDirectives(File.ReadAllText(file), rel, runCommands, webUrls);
            }
        }

        if (lua.Count > 0) warnings.Add($"Contains {lua.Count} Lua script(s) requiring approval.");
        if (plugins.Count > 0) warnings.Add($"Contains {plugins.Count} native binary file(s) requiring approval (unsandboxed).");

        return new PackageInspectionReport(
            folder, "FOLDER", true, null,
            new DirectoryInfo(folder).Name, "Local Folder", "1.0.0", "4.5.0",
            null, null, false, Array.Empty<string>(),
            new[] { new DirectoryInfo(folder).Name },
            Array.Empty<string>(), lua, plugins, runCommands,
            webUrls.Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            fonts, warnings, total, count);
    }

    private static PackageInspectionReport InspectArchive(string path, string format)
    {
        try
        {
            var lua = new List<string>();
            var plugins = new List<string>();
            var fonts = new List<string>();
            var warnings = new List<string>();
            long total = 0;
            int count = 0;

            using var archive = ArchiveFactory.OpenArchive(path);
            foreach (var entry in archive.Entries.Where(e => !e.IsDirectory))
            {
                count++;
                total += entry.Size;
                string key = entry.Key ?? string.Empty;
                _ = SafeArchivePathGuard.ResolveContainedPath(Path.GetTempPath(), key);
                string ext = Path.GetExtension(key).ToLowerInvariant();
                if (ext == ".lua") lua.Add(key);
                else if (ext is ".dll" or ".exe") plugins.Add(key);
                else if (ext is ".ttf" or ".otf") fonts.Add(key);
            }

            if (lua.Count > 0) warnings.Add($"Contains {lua.Count} Lua script(s) requiring approval.");
            if (plugins.Count > 0) warnings.Add($"Contains {plugins.Count} native binary file(s) requiring approval (unsandboxed).");

            return new PackageInspectionReport(
                path, format, true, null,
                Path.GetFileNameWithoutExtension(path), "Archive Import", "1.0.0", "4.5.0",
                null, null, false, Array.Empty<string>(),
                new[] { Path.GetFileNameWithoutExtension(path) },
                Array.Empty<string>(), lua, plugins,
                Array.Empty<string>(), Array.Empty<string>(), fonts,
                warnings, total, count);
        }
        catch (Exception ex)
        {
            return new PackageInspectionReport(
                path, format, false, ex.Message, "", "", "", "", null, null, false,
                Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(),
                Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(),
                Array.Empty<string>(), Array.Empty<string>(), new[] { ex.Message }, 0, 0);
        }
    }

    private string BackupFolder(string sourceDir, string skinName)
    {
        string backupRoot = Path.Combine(_paths.BackupsDirectory, "skins", $"{skinName}-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}");
        CopyDirectory(sourceDir, backupRoot);
        return backupRoot;
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.TopDirectoryOnly))
        {
            string destFile = Path.Combine(destination, Path.GetFileName(file));
            File.Copy(file, destFile, overwrite: true);
        }
        foreach (var dir in Directory.EnumerateDirectories(source, "*", SearchOption.TopDirectoryOnly))
        {
            CopyDirectory(dir, Path.Combine(destination, Path.GetFileName(dir)));
        }
    }
}
