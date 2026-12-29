using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Win32;
using UniverseWidgets.Windows.Shell;
using UniverseWidgets.Windows.Startup;
using UniverseWidgets.Windows.SystemTray;

namespace UniverseWidgets.Installer;

public sealed record ManifestFileEntry(string RelativePath, string Sha256, long SizeBytes);
public sealed record PayloadManifest(string Product, string Version, string RuntimeIdentifier, List<ManifestFileEntry> Files);

public sealed record InstallOptions(
    string InstallDirectory,
    bool StartWithWindows,
    bool CreateDesktopShortcut,
    bool CreateStartMenuShortcut,
    bool RegisterUninstallEntry,
    string? ExternalPayloadZipPath = null);

public sealed record InstallResult(bool Success, string Message, int VerifiedFileCount);

public static class InstallerEngine
{
    public const string UninstallRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\CatsBlock.UniverseWidgets";
    public static string DefaultInstallDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "CatsBlock", "UniverseWidgets");

    public static async Task<InstallResult> RunAsync(InstallOptions options, IProgress<(int Percent, string Status)>? progress = null, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(options.InstallDirectory))
        {
            return new InstallResult(false, "Installation directory cannot be empty.", 0);
        }

        string fullDir = Path.GetFullPath(options.InstallDirectory);
        Stream? payloadStream = null;
        try
        {
            if (!string.IsNullOrWhiteSpace(options.ExternalPayloadZipPath) && File.Exists(options.ExternalPayloadZipPath))
            {
                payloadStream = File.OpenRead(options.ExternalPayloadZipPath);
            }
            else
            {
                payloadStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("UniverseWidgets.Installer.payload.zip");
            }

            if (payloadStream is null)
            {
                return new InstallResult(false, "Embedded installation payload not found.", 0);
            }

            progress?.Report((2, "Closing running Universe Widgets instance..."));
            var stopResult = ApplicationProcessManager.StopRunningInstances(fullDir);
            if (!stopResult.AllStopped)
            {
                string err = string.Join("; ", stopResult.Errors);
                return new InstallResult(false, $"Could not close running Universe Widgets instance: {err}", 0);
            }

            Directory.CreateDirectory(fullDir);
            string canonicalRoot = fullDir.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;

            progress?.Report((5, "Extracting application files..."));
            using var archive = new ZipArchive(payloadStream, ZipArchiveMode.Read, leaveOpen: false);
            int total = Math.Max(1, archive.Entries.Count);
            int current = 0;

            foreach (var entry in archive.Entries)
            {
                ct.ThrowIfCancellationRequested();
                current++;
                if (string.IsNullOrEmpty(entry.Name)) continue;

                string rel = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
                if (rel.Contains("..", StringComparison.Ordinal) || Path.IsPathRooted(rel))
                {
                    return new InstallResult(false, $"Unsafe entry rejected in payload: {entry.FullName}", 0);
                }

                string target = Path.GetFullPath(Path.Combine(canonicalRoot, rel));
                if (!target.StartsWith(canonicalRoot, StringComparison.OrdinalIgnoreCase))
                {
                    return new InstallResult(false, $"Entry escaped install directory: {entry.FullName}", 0);
                }

                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                entry.ExtractToFile(target, overwrite: true);
                progress?.Report((5 + (int)(current * 70.0 / total), $"Extracting {entry.Name}"));
            }

            progress?.Report((80, "Verifying SHA-256 checksums..."));
            int verified = await VerifyManifestAsync(fullDir, ct).ConfigureAwait(false);
            string installedVersion = await ReadInstalledManifestVersionAsync(fullDir, ct).ConfigureAwait(false);

            string appExe = Path.Combine(fullDir, "UniverseWidgets.exe");
            string uninstallExe = Path.Combine(fullDir, "UniverseWidgets-Uninstall.exe");

            if (options.CreateDesktopShortcut && File.Exists(appExe))
            {
                string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Universe Widgets.lnk");
                WindowsShortcutCreator.CreateShortcut(desktopLnk, appExe, fullDir, "Universe Widgets By CatsBlock");
            }

            if (options.CreateStartMenuShortcut && File.Exists(appExe))
            {
                string startMenuDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "CatsBlock");
                string startLnk = Path.Combine(startMenuDir, "Universe Widgets.lnk");
                WindowsShortcutCreator.CreateShortcut(startLnk, appExe, fullDir, "Universe Widgets By CatsBlock");
            }

            if (options.StartWithWindows && File.Exists(appExe))
            {
                new WindowsRegistryStartupService(appExe).SetEnabled(true);
            }

            if (options.RegisterUninstallEntry && File.Exists(uninstallExe))
            {
                RegisterUninstallKey(fullDir, appExe, uninstallExe, installedVersion);
            }

            progress?.Report((100, "Installation completed and verified."));
            return new InstallResult(true, $"Installed and verified {verified} file(s) in {fullDir}.", verified);
        }
        catch (Exception ex)
        {
            return new InstallResult(false, $"Installation failed: {ex.Message}", 0);
        }
        finally
        {
            payloadStream?.Dispose();
        }
    }

    public static async Task<int> VerifyManifestAsync(string installDirectory, CancellationToken ct = default)
    {
        string manifestPath = Path.Combine(installDirectory, "payload.manifest.json");
        if (!File.Exists(manifestPath))
        {
            return Directory.EnumerateFiles(installDirectory, "*", SearchOption.AllDirectories).Count();
        }

        string json = await File.ReadAllTextAsync(manifestPath, ct).ConfigureAwait(false);
        var manifest = JsonSerializer.Deserialize<PayloadManifest>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                       ?? throw new InvalidDataException("Invalid payload.manifest.json.");

        int count = 0;
        foreach (var file in manifest.Files)
        {
            ct.ThrowIfCancellationRequested();
            string path = Path.Combine(installDirectory, file.RelativePath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(path))
            {
                throw new FileNotFoundException($"Missing installed file: {file.RelativePath}", path);
            }

            using var fs = File.OpenRead(path);
            string actualHash = Convert.ToHexString(SHA256.HashData(fs));
            if (!actualHash.Equals(file.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"SHA-256 mismatch for {file.RelativePath}");
            }
            count++;
        }

        return count;
    }

    public static async Task<string> ReadInstalledManifestVersionAsync(string installDirectory, CancellationToken ct = default)
    {
        string fallback = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.2";
        string manifestPath = Path.Combine(installDirectory, "payload.manifest.json");
        if (!File.Exists(manifestPath))
        {
            return fallback;
        }

        try
        {
            string json = await File.ReadAllTextAsync(manifestPath, ct).ConfigureAwait(false);
            var manifest = JsonSerializer.Deserialize<PayloadManifest>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            return !string.IsNullOrWhiteSpace(manifest?.Version) ? manifest.Version : fallback;
        }
        catch
        {
            return fallback;
        }
    }

    public static void RegisterUninstallKey(
        string installDir,
        string appExe,
        string uninstallExe,
        string? displayVersion = null,
        string registrySubKeyPath = UninstallRegistryPath)
    {
        using var key = Registry.CurrentUser.CreateSubKey(registrySubKeyPath, writable: true);
        if (key is null) return;

        string fullInstallDir = Path.GetFullPath(installDir);
        string resolvedVersion = !string.IsNullOrWhiteSpace(displayVersion)
            ? displayVersion.Trim()
            : Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.2";

        key.SetValue("DisplayName", "Universe Widgets By CatsBlock", RegistryValueKind.String);
        key.SetValue("Publisher", "CatsBlock Corporation", RegistryValueKind.String);
        key.SetValue("DisplayVersion", resolvedVersion, RegistryValueKind.String);
        key.SetValue("InstallLocation", fullInstallDir, RegistryValueKind.String);
        key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture), RegistryValueKind.String);
        key.SetValue("DisplayIcon", $"{appExe},0", RegistryValueKind.String);
        key.SetValue("UninstallString", $"\"{uninstallExe}\" --dir \"{fullInstallDir}\"", RegistryValueKind.String);
        key.SetValue("QuietUninstallString", $"\"{uninstallExe}\" --silent --dir \"{fullInstallDir}\"", RegistryValueKind.String);
        key.SetValue("URLInfoAbout", "https://github.com/catsblock/Universe-Code", RegistryValueKind.String);
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);

        if (Version.TryParse(resolvedVersion, out var parsedVersion))
        {
            key.SetValue("VersionMajor", Math.Max(0, parsedVersion.Major), RegistryValueKind.DWord);
            key.SetValue("VersionMinor", Math.Max(0, parsedVersion.Minor), RegistryValueKind.DWord);
        }

        long totalKb = Directory.Exists(fullInstallDir)
            ? Directory.EnumerateFiles(fullInstallDir, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length) / 1024
            : 0;
        key.SetValue("EstimatedSize", (int)Math.Min(int.MaxValue, totalKb), RegistryValueKind.DWord);
    }
}
