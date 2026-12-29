using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using UniverseWidgets.Windows.Startup;
using UniverseWidgets.Windows.SystemTray;

namespace UniverseWidgets.Uninstaller;

public sealed record DeferredCleanupPlan(
    string? SelfExePath,
    string? MovedSelfExePath,
    string InstallDirectory,
    string? ParentVendorDirectory,
    string DotnetUninstallBundleDirectory);

public sealed record UninstallResult(
    bool Success,
    int ExitCode,
    string Message,
    string? LogPath,
    DeferredCleanupPlan? DeferredCleanup);

public static class UninstallerEngine
{
    public const int ExitSuccess = 0;
    public const int ExitError = 1;
    public const int ExitInvalidDirectory = 2;
    public const int ExitProcessStopFailed = 3;
    public const int ExitRemovalIncomplete = 4;

    private const string UninstallRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\CatsBlock.UniverseWidgets";
    private const string Wow64UninstallRegistryPath = @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\CatsBlock.UniverseWidgets";

    private static readonly string[] KnownProductMarkers =
    [
        "payload.manifest.json",
        "UniverseWidgets.exe",
        "UniverseWidgets.dll",
        "UniverseWidgets-Uninstall.exe",
        "UniverseWidgets.marker"
    ];

    public static string ResolveInstallDirectory(string? explicitDir)
    {
        if (!string.IsNullOrWhiteSpace(explicitDir))
        {
            return Path.GetFullPath(explicitDir.Trim().Trim('"'));
        }

        string? procPath = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(procPath) &&
            Path.GetFileNameWithoutExtension(procPath).StartsWith("UniverseWidgets-Uninstall", StringComparison.OrdinalIgnoreCase))
        {
            string? exeDir = Path.GetDirectoryName(procPath);
            if (!string.IsNullOrWhiteSpace(exeDir))
            {
                return Path.GetFullPath(exeDir);
            }
        }

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(UninstallRegistryPath, writable: false);
            if (key?.GetValue("InstallLocation") is string regLoc && !string.IsNullOrWhiteSpace(regLoc))
            {
                return Path.GetFullPath(regLoc.Trim().Trim('"'));
            }
        }
        catch
        {
            // Fall back to default install directory if registry cannot be read.
        }

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs",
            "CatsBlock",
            "UniverseWidgets");
    }

    public static bool IsSafeInstallDirectory(string? candidate)
    {
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return false;
        }

        string fullDir;
        try
        {
            fullDir = NormalizeDir(candidate);
        }
        catch
        {
            return false;
        }

        string? root = Path.GetPathRoot(fullDir);
        if (root is not null && string.Equals(NormalizeDir(root), fullDir, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string localPrograms = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs");
        string[] forbiddenExact =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.Programs),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            Environment.GetFolderPath(Environment.SpecialFolder.System),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            Path.GetTempPath(),
            localPrograms,
            Path.Combine(localPrograms, "CatsBlock")
        ];

        foreach (string forbidden in forbiddenExact)
        {
            if (string.IsNullOrWhiteSpace(forbidden)) continue;
            if (string.Equals(NormalizeDir(forbidden), fullDir, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        var dirInfo = new DirectoryInfo(fullDir);
        if (dirInfo.Name.Equals("UniverseWidgets", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!dirInfo.Exists)
        {
            return false;
        }

        foreach (string marker in KnownProductMarkers)
        {
            if (File.Exists(Path.Combine(fullDir, marker)))
            {
                return true;
            }
        }

        return false;
    }

    public static UninstallResult Uninstall(
        string installDir,
        bool removeUserData,
        bool cleanRegistry = true,
        bool cleanShortcuts = true,
        bool stopProcesses = true)
    {
        var logLines = new List<string>();
        void Log(string message) => logLines.Add($"[{DateTimeOffset.UtcNow:O}] {message}");

        var failures = new List<string>();
        string tempErrorLog = Path.Combine(Path.GetTempPath(), "UniverseWidgets-Uninstall-Error.log");

        try
        {
            Log($"Starting uninstallation. Target='{installDir}', removeUserData={removeUserData}, cleanRegistry={cleanRegistry}, cleanShortcuts={cleanShortcuts}, stopProcesses={stopProcesses}");

            if (string.IsNullOrWhiteSpace(installDir))
            {
                const string msg = "Installation directory is empty.";
                Log(msg);
                WriteLog(tempErrorLog, logLines);
                return new UninstallResult(false, ExitInvalidDirectory, msg, tempErrorLog, null);
            }

            string fullDir = NormalizeDir(installDir);
            if (!IsSafeInstallDirectory(fullDir))
            {
                string msg = $"Refusing to uninstall from unsafe or unrecognized directory: {fullDir}";
                Log(msg);
                WriteLog(tempErrorLog, logLines);
                return new UninstallResult(false, ExitInvalidDirectory, msg, tempErrorLog, null);
            }

            if (!Directory.Exists(fullDir))
            {
                string msg = $"Installation directory does not exist: {fullDir}";
                Log(msg);
                WriteLog(tempErrorLog, logLines);
                return new UninstallResult(false, ExitInvalidDirectory, msg, tempErrorLog, null);
            }

            string canonicalRoot = fullDir + Path.DirectorySeparatorChar;
            string currentCwd = NormalizeDir(Environment.CurrentDirectory);
            if (string.Equals(currentCwd, fullDir, StringComparison.OrdinalIgnoreCase) ||
                currentCwd.StartsWith(canonicalRoot, StringComparison.OrdinalIgnoreCase))
            {
                Environment.CurrentDirectory = Path.GetTempPath();
                Log($"Changed working directory out of install folder to {Environment.CurrentDirectory}");
            }

            string selfExe = Environment.ProcessPath ?? string.Empty;
            bool isSelfUninstaller = !string.IsNullOrEmpty(selfExe) &&
                Path.GetFileNameWithoutExtension(selfExe).StartsWith("UniverseWidgets-Uninstall", StringComparison.OrdinalIgnoreCase);
            bool isSelfInsideInstallDir = isSelfUninstaller &&
                Path.GetFullPath(selfExe).StartsWith(canonicalRoot, StringComparison.OrdinalIgnoreCase);

            if (stopProcesses)
            {
                var stopRes = ApplicationProcessManager.StopRunningInstances(fullDir, Log);
                if (!stopRes.AllStopped)
                {
                    string msg = $"Failed to stop running Universe Widgets process(es): {string.Join("; ", stopRes.Errors)}";
                    Log(msg);
                    WriteLog(tempErrorLog, logLines);
                    return new UninstallResult(false, ExitProcessStopFailed, msg, tempErrorLog, null);
                }
                Log($"Process shutdown completed (stopped={stopRes.StoppedCount}).");
            }

            // Delete files first while keeping the running uninstaller binary if hosted inside installDir.
            string normalizedSelfExe = string.IsNullOrEmpty(selfExe) ? string.Empty : Path.GetFullPath(selfExe);
            foreach (string file in Directory.EnumerateFiles(fullDir, "*", SearchOption.AllDirectories).ToList())
            {
                string fullFile = Path.GetFullPath(file);
                if (isSelfInsideInstallDir && string.Equals(fullFile, normalizedSelfExe, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!TryDeleteFileWithRetry(fullFile, attempts: 6, out string? error))
                {
                    failures.Add($"File '{fullFile}': {error}");
                    Log($"ERROR deleting file '{fullFile}': {error}");
                }
            }

            // Delete subdirectories bottom-up.
            var subDirs = Directory.EnumerateDirectories(fullDir, "*", SearchOption.AllDirectories)
                .OrderByDescending(d => d.Length)
                .ToList();
            foreach (string subDir in subDirs)
            {
                if (!TryDeleteDirectoryWithRetry(subDir, recursive: false, attempts: 4, out string? error))
                {
                    failures.Add($"Directory '{subDir}': {error}");
                    Log($"ERROR deleting directory '{subDir}': {error}");
                }
            }

            CleanupInstallerTempBundles(Log);

            // Fail before removing Uninstall registration so Windows can retry/track incomplete removals.
            if (failures.Count > 0)
            {
                string summary = $"Uninstallation incomplete: {failures.Count} item(s) could not be removed. See {tempErrorLog}.";
                Log(summary);
                WriteLog(tempErrorLog, logLines);
                return new UninstallResult(false, ExitRemovalIncomplete, summary, tempErrorLog, null);
            }

            if (cleanShortcuts)
            {
                string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Universe Widgets.lnk");
                string startMenuVendorDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "CatsBlock");
                string startLnk = Path.Combine(startMenuVendorDir, "Universe Widgets.lnk");

                TryDeleteOptionalFile(desktopLnk, failures, Log);
                TryDeleteOptionalFile(startLnk, failures, Log);
                TryDeleteDirectoryIfEmpty(startMenuVendorDir, Log);
            }

            if (cleanRegistry)
            {
                try
                {
                    new WindowsRegistryStartupService().SetEnabled(false);
                    Log("Removed startup Run registry entry.");
                }
                catch (Exception ex)
                {
                    failures.Add($"Startup registry key: {ex.Message}");
                    Log($"ERROR removing startup registry key: {ex.Message}");
                }

                try
                {
                    Registry.CurrentUser.DeleteSubKeyTree(UninstallRegistryPath, throwOnMissingSubKey: false);
                    Registry.CurrentUser.DeleteSubKeyTree(Wow64UninstallRegistryPath, throwOnMissingSubKey: false);
                    Log("Removed HKCU Uninstall registry entry.");
                }
                catch (Exception ex)
                {
                    failures.Add($"Uninstall registry key: {ex.Message}");
                    Log($"ERROR removing Uninstall registry key: {ex.Message}");
                }
            }

            if (failures.Count > 0)
            {
                string summary = $"Uninstallation incomplete: {failures.Count} shortcut/registry item(s) failed. See {tempErrorLog}.";
                Log(summary);
                WriteLog(tempErrorLog, logLines);
                return new UninstallResult(false, ExitRemovalIncomplete, summary, tempErrorLog, null);
            }

            string roamingData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CatsBlock", "UniverseWidgets");
            string localCache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CatsBlock", "UniverseWidgets");
            string? finalLogPath = null;

            if (removeUserData)
            {
                if (Directory.Exists(roamingData))
                {
                    if (!TryDeleteDirectoryWithRetry(roamingData, recursive: true, attempts: 4, out string? err))
                    {
                        failures.Add($"AppData '{roamingData}': {err}");
                        Log($"ERROR removing AppData '{roamingData}': {err}");
                    }
                    else
                    {
                        TryDeleteDirectoryIfEmpty(Path.GetDirectoryName(roamingData), Log);
                    }
                }

                if (Directory.Exists(localCache))
                {
                    if (!TryDeleteDirectoryWithRetry(localCache, recursive: true, attempts: 4, out string? err))
                    {
                        failures.Add($"LocalCache '{localCache}': {err}");
                        Log($"ERROR removing LocalCache '{localCache}': {err}");
                    }
                    else
                    {
                        TryDeleteDirectoryIfEmpty(Path.GetDirectoryName(localCache), Log);
                    }
                }
            }
            else
            {
                string transientTemp = Path.Combine(localCache, "temp");
                if (Directory.Exists(transientTemp))
                {
                    TryDeleteDirectoryWithRetry(transientTemp, recursive: true, attempts: 2, out _);
                }

                if (Directory.Exists(roamingData))
                {
                    finalLogPath = Path.Combine(roamingData, "logs", "uninstall.log");
                    Log($"Preserved user data at '{roamingData}'.");
                }
            }

            if (failures.Count > 0)
            {
                string summary = $"Uninstallation incomplete while removing user data: {failures.Count} error(s). See {tempErrorLog}.";
                Log(summary);
                WriteLog(tempErrorLog, logLines);
                return new UninstallResult(false, ExitRemovalIncomplete, summary, tempErrorLog, null);
            }

            string? parentDir = Path.GetDirectoryName(fullDir);
            string? parentVendorDir = parentDir is not null &&
                new DirectoryInfo(parentDir).Name.Equals("CatsBlock", StringComparison.OrdinalIgnoreCase)
                ? parentDir
                : null;

            DeferredCleanupPlan? deferred = null;
            if (!isSelfInsideInstallDir)
            {
                if (!TryDeleteDirectoryWithRetry(fullDir, recursive: false, attempts: 4, out string? dirErr))
                {
                    string summary = $"Application files were removed, but directory '{fullDir}' could not be deleted: {dirErr}";
                    Log(summary);
                    WriteLog(tempErrorLog, logLines);
                    return new UninstallResult(false, ExitRemovalIncomplete, summary, tempErrorLog, null);
                }
                TryDeleteDirectoryIfEmpty(parentVendorDir, Log);
                Log($"Removed install directory '{fullDir}'.");
            }
            else
            {
                string uninstallBundleDir = Path.Combine(Path.GetTempPath(), ".net", "UniverseWidgets-Uninstall");
                Log($"Deferring self-deletion of '{normalizedSelfExe}' and '{fullDir}' until process exit.");
                deferred = new DeferredCleanupPlan(
                    normalizedSelfExe,
                    MovedSelfExePath: null,
                    fullDir,
                    parentVendorDir,
                    uninstallBundleDir);
            }

            string doneMessage = removeUserData
                ? "Universe Widgets By CatsBlock and its user data have been removed."
                : "Universe Widgets By CatsBlock has been removed. User settings in AppData were preserved.";
            Log(doneMessage);

            if (finalLogPath is not null)
            {
                WriteLog(finalLogPath, logLines);
            }

            return new UninstallResult(true, ExitSuccess, doneMessage, finalLogPath, deferred);
        }
        catch (Exception ex)
        {
            string msg = $"Uninstall error: {ex.Message}";
            Log(ex.ToString());
            WriteLog(tempErrorLog, logLines);
            return new UninstallResult(false, ExitError, msg, tempErrorLog, null);
        }
    }

    public static void SchedulePostExitCleanup(DeferredCleanupPlan? plan)
    {
        if (plan is null)
        {
            return;
        }

        string tempRoot = Path.GetTempPath();
        string scriptPath = Path.Combine(tempRoot, $"uw-cleanup-{Guid.NewGuid():N}.cmd");
        string expectedBundlePrefix = NormalizeDir(Path.Combine(tempRoot, ".net")) + Path.DirectorySeparatorChar + "UniverseWidgets-";

        var sb = new StringBuilder();
        sb.AppendLine();
        sb.AppendLine("@echo off");
        sb.AppendLine("chcp 65001 >nul");
        sb.AppendLine("setlocal");
        sb.AppendLine("ping -n 2 127.0.0.1 >nul");
        sb.AppendLine("set /a tries=0");
        sb.AppendLine(":loop");
        sb.AppendLine("set /a tries+=1");

        bool hasPendingFile = false;
        if (!string.IsNullOrWhiteSpace(plan.SelfExePath))
        {
            hasPendingFile = true;
            sb.AppendLine($"if exist \"{plan.SelfExePath}\" del /f /q \"{plan.SelfExePath}\" >nul 2>&1");
        }
        if (!string.IsNullOrWhiteSpace(plan.MovedSelfExePath))
        {
            hasPendingFile = true;
            sb.AppendLine($"if exist \"{plan.MovedSelfExePath}\" del /f /q \"{plan.MovedSelfExePath}\" >nul 2>&1");
        }

        if (hasPendingFile)
        {
            string checkTarget = !string.IsNullOrWhiteSpace(plan.SelfExePath)
                ? plan.SelfExePath
                : plan.MovedSelfExePath!;
            sb.AppendLine($"if exist \"{checkTarget}\" (");
            sb.AppendLine("  if %tries% LSS 15 (");
            sb.AppendLine("    ping -n 2 127.0.0.1 >nul");
            sb.AppendLine("    goto loop");
            sb.AppendLine("  )");
            sb.AppendLine(")");
        }

        if (!string.IsNullOrWhiteSpace(plan.InstallDirectory))
        {
            sb.AppendLine($"if exist \"{plan.InstallDirectory}\" rmdir \"{plan.InstallDirectory}\" >nul 2>&1");
        }
        if (!string.IsNullOrWhiteSpace(plan.ParentVendorDirectory))
        {
            sb.AppendLine($"if exist \"{plan.ParentVendorDirectory}\" rmdir \"{plan.ParentVendorDirectory}\" >nul 2>&1");
        }

        if (!string.IsNullOrWhiteSpace(plan.DotnetUninstallBundleDirectory))
        {
            string normBundle = NormalizeDir(plan.DotnetUninstallBundleDirectory);
            if (normBundle.StartsWith(expectedBundlePrefix, StringComparison.OrdinalIgnoreCase))
            {
                sb.AppendLine($"if exist \"{normBundle}\" rmdir /s /q \"{normBundle}\" >nul 2>&1");
            }
        }

        sb.AppendLine("(goto) 2>nul & del /f /q \"%~f0\" >nul 2>&1");

        File.WriteAllText(scriptPath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        string cmdExe = Environment.GetEnvironmentVariable("ComSpec") ?? Path.Combine(Environment.SystemDirectory, "cmd.exe");
        var psi = new ProcessStartInfo(cmdExe, $"/d /c \"{scriptPath}\"")
        {
            WorkingDirectory = tempRoot,
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };
        Process.Start(psi);
    }

    private static string NormalizeDir(string path) =>
        Path.GetFullPath(path.Trim().Trim('"')).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    private static bool TryDeleteFileWithRetry(string path, int attempts, out string? error)
    {
        error = null;
        for (int attempt = 1; attempt <= attempts; attempt++)
        {
            try
            {
                if (!File.Exists(path))
                {
                    return true;
                }

                var attrs = File.GetAttributes(path);
                if ((attrs & FileAttributes.ReadOnly) != 0)
                {
                    File.SetAttributes(path, attrs & ~FileAttributes.ReadOnly);
                }

                File.Delete(path);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                error = ex.Message;
                if (attempt < attempts)
                {
                    Thread.Sleep(150 * attempt);
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        return !File.Exists(path);
    }

    private static bool TryDeleteDirectoryWithRetry(string path, bool recursive, int attempts, out string? error)
    {
        error = null;
        for (int attempt = 1; attempt <= attempts; attempt++)
        {
            try
            {
                if (!Directory.Exists(path))
                {
                    return true;
                }

                if (recursive)
                {
                    foreach (string f in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                    {
                        try
                        {
                            var attrs = File.GetAttributes(f);
                            if ((attrs & FileAttributes.ReadOnly) != 0)
                            {
                                File.SetAttributes(f, attrs & ~FileAttributes.ReadOnly);
                            }
                        }
                        catch
                        {
                            // Proceed to delete attempt to capture any real error.
                        }
                    }
                }

                Directory.Delete(path, recursive);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                error = ex.Message;
                if (attempt < attempts)
                {
                    Thread.Sleep(150 * attempt);
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        return !Directory.Exists(path);
    }

    private static void TryDeleteOptionalFile(string path, List<string> failures, Action<string> log)
    {
        if (!File.Exists(path))
        {
            return;
        }

        if (TryDeleteFileWithRetry(path, attempts: 3, out string? error))
        {
            log($"Removed shortcut '{path}'.");
        }
        else
        {
            failures.Add($"Shortcut '{path}': {error}");
            log($"ERROR removing shortcut '{path}': {error}");
        }
    }

    private static void TryDeleteDirectoryIfEmpty(string? dirPath, Action<string> log)
    {
        if (string.IsNullOrWhiteSpace(dirPath) || !Directory.Exists(dirPath))
        {
            return;
        }

        try
        {
            if (!Directory.EnumerateFileSystemEntries(dirPath).Any())
            {
                Directory.Delete(dirPath, recursive: false);
                log($"Removed empty directory '{dirPath}'.");
            }
        }
        catch (Exception ex)
        {
            log($"Could not remove empty directory '{dirPath}': {ex.Message}");
        }
    }

    private static void CleanupInstallerTempBundles(Action<string> log)
    {
        try
        {
            string dotnetTemp = Path.Combine(Path.GetTempPath(), ".net");
            if (!Directory.Exists(dotnetTemp))
            {
                return;
            }

            foreach (string dir in Directory.EnumerateDirectories(dotnetTemp, "UniverseWidgets-Setup*"))
            {
                TryDeleteDirectoryWithRetry(dir, recursive: true, attempts: 2, out _);
                log($"Cleaned temporary installer bundle '{dir}'.");
            }
        }
        catch (Exception ex)
        {
            log($"Temporary bundle cleanup warning: {ex.Message}");
        }
    }

    private static void WriteLog(string logPath, IReadOnlyList<string> lines)
    {
        try
        {
            string? dir = Path.GetDirectoryName(logPath);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                Directory.CreateDirectory(dir);
            }
            File.WriteAllLines(logPath, lines, Encoding.UTF8);
        }
        catch
        {
            // Do not crash while writing diagnostic logs.
        }
    }
}

public sealed class UninstallApplication : System.Windows.Application
{
    [STAThread]
    public static int Main(string[] args)
    {
        bool silent = args.Any(a => a.Equals("--silent", StringComparison.OrdinalIgnoreCase));
        try
        {
            Environment.CurrentDirectory = Path.GetTempPath();
            string installDir = UninstallerEngine.ResolveInstallDirectory(GetArg(args, "--dir"));

            if (silent)
            {
                bool removeData = args.Any(a => a.Equals("--remove-data", StringComparison.OrdinalIgnoreCase));
                bool noReg = args.Any(a => a.Equals("--no-registry", StringComparison.OrdinalIgnoreCase));
                bool noShortcuts = args.Any(a => a.Equals("--no-shortcuts", StringComparison.OrdinalIgnoreCase));
                var res = UninstallerEngine.Uninstall(installDir, removeData, !noReg, !noShortcuts);
                TryWriteConsole(res.Message, isError: false);
                if (!res.Success && !string.IsNullOrWhiteSpace(res.LogPath))
                {
                    TryWriteConsole($"Log: {res.LogPath}", isError: true);
                }
                if (res.Success)
                {
                    TryScheduleCleanup(res.DeferredCleanup);
                }
                return res.ExitCode;
            }

            var app = new UninstallApplication();
            var window = new UninstallWindow(installDir);
            app.Run(window);

            if (window.LastResult is { Success: true } ok)
            {
                TryScheduleCleanup(ok.DeferredCleanup);
                return ok.ExitCode;
            }

            return window.LastResult?.ExitCode ?? UninstallerEngine.ExitError;
        }
        catch (Exception ex)
        {
            string logPath = Path.Combine(Path.GetTempPath(), "UniverseWidgets-Uninstall-Error.log");
            try
            {
                File.AppendAllText(logPath, $"[{DateTimeOffset.UtcNow:O}] Fatal uninstaller error:\n{ex}\n\n");
            }
            catch
            {
                // Logging must not hide the original failure.
            }

            if (!silent)
            {
                MessageBox.Show(
                    $"Universe Widgets uninstaller encountered an error.\n\n{ex.Message}\n\nDetails were saved to:\n{logPath}",
                    "Universe Widgets By CatsBlock Uninstall",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            return UninstallerEngine.ExitError;
        }
    }

    private static void TryWriteConsole(string message, bool isError)
    {
        try
        {
            if (isError) Console.Error.WriteLine(message);
            else Console.WriteLine(message);
        }
        catch
        {
            // WinExe builds may have no attached console handle.
        }
    }

    private static void TryScheduleCleanup(DeferredCleanupPlan? plan)
    {
        try
        {
            UninstallerEngine.SchedulePostExitCleanup(plan);
        }
        catch (Exception ex)
        {
            string logPath = Path.Combine(Path.GetTempPath(), "UniverseWidgets-Uninstall-Error.log");
            try
            {
                File.AppendAllText(logPath, $"[{DateTimeOffset.UtcNow:O}] Post-exit cleanup scheduling failed:\n{ex}\n\n");
            }
            catch
            {
                // Ignore logging failures during shutdown.
            }
        }
    }

    private static string? GetArg(string[] args, string name)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i].Equals(name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        }
        return null;
    }
}

public sealed class UninstallWindow : Window
{
    private readonly string _installDir;
    private readonly CheckBox _removeDataCheck;
    private readonly TextBlock _statusText;
    private readonly Button _actionBtn;
    private bool _completed;

    public UninstallResult? LastResult { get; private set; }

    public UninstallWindow(string installDir)
    {
        _installDir = installDir;
        Title = "Universe Widgets By CatsBlock Uninstall";
        Width = 520;
        Height = 290;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(11, 12, 14));
        Foreground = new SolidColorBrush(Color.FromRgb(237, 239, 242));

        var stack = new StackPanel { Margin = new Thickness(24) };
        stack.Children.Add(new TextBlock
        {
            Text = "Universe Widgets By CatsBlock Uninstall",
            FontSize = 18,
            FontWeight = FontWeights.SemiBold,
            Foreground = Foreground
        });
        stack.Children.Add(new TextBlock
        {
            Text = $"Removes installed files, running processes, startup entry, shortcuts, and Windows registration from:\n{_installDir}",
            FontSize = 12.5,
            Foreground = new SolidColorBrush(Color.FromRgb(164, 172, 184)),
            Margin = new Thickness(0, 6, 0, 14),
            TextWrapping = TextWrapping.Wrap
        });

        _removeDataCheck = new CheckBox
        {
            Content = "Also delete saved settings, layouts, and installed skins in AppData",
            IsChecked = false,
            Foreground = Foreground,
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 0, 12)
        };
        stack.Children.Add(_removeDataCheck);

        _statusText = new TextBlock
        {
            Text = "",
            Foreground = new SolidColorBrush(Color.FromRgb(164, 172, 184)),
            Margin = new Thickness(0, 0, 0, 14),
            TextWrapping = TextWrapping.Wrap
        };
        stack.Children.Add(_statusText);

        _actionBtn = new Button
        {
            Content = "Uninstall",
            Padding = new Thickness(16, 7, 16, 7),
            HorizontalAlignment = HorizontalAlignment.Right,
            Cursor = Cursors.Hand,
            Background = new SolidColorBrush(Color.FromRgb(240, 106, 106)),
            Foreground = new SolidColorBrush(Color.FromRgb(8, 10, 13)),
            BorderThickness = new Thickness(0)
        };
        _actionBtn.Click += async (_, _) =>
        {
            if (_completed)
            {
                Close();
                return;
            }

            _actionBtn.IsEnabled = false;
            _removeDataCheck.IsEnabled = false;
            _statusText.Text = "Closing running instances and removing files...";
            bool removeData = _removeDataCheck.IsChecked == true;

            var res = await Task.Run(() => UninstallerEngine.Uninstall(_installDir, removeData));
            LastResult = res;
            _statusText.Text = res.Message;

            if (res.Success)
            {
                _completed = true;
                _actionBtn.Content = "Close";
                _actionBtn.Background = new SolidColorBrush(Color.FromRgb(91, 155, 248));
                _actionBtn.IsEnabled = true;
            }
            else
            {
                _statusText.Foreground = new SolidColorBrush(Color.FromRgb(240, 106, 106));
                _removeDataCheck.IsEnabled = true;
                _actionBtn.IsEnabled = true;
            }
        };
        stack.Children.Add(_actionBtn);
        Content = stack;
    }
}
