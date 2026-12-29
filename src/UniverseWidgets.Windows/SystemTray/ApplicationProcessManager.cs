using System.Diagnostics;
using System.IO;

namespace UniverseWidgets.Windows.SystemTray;

public sealed record ProcessStopResult(bool AllStopped, int StoppedCount, IReadOnlyList<string> Errors);

public static class ApplicationProcessManager
{
    public static ProcessStopResult StopRunningInstances(string? installDirectory, Action<string>? log = null)
    {
        var errors = new List<string>();
        int stopped = 0;

        string? canonicalPrefix = null;
        if (!string.IsNullOrWhiteSpace(installDirectory))
        {
            try
            {
                string full = Path.GetFullPath(installDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                canonicalPrefix = full + Path.DirectorySeparatorChar;
            }
            catch (Exception ex)
            {
                log?.Invoke($"Could not normalize install directory '{installDirectory}': {ex.Message}");
            }
        }

        List<int> matchingIds = FindMatchingProcessIds(canonicalPrefix);
        if (matchingIds.Count == 0)
        {
            return new ProcessStopResult(true, 0, errors);
        }

        log?.Invoke($"Found {matchingIds.Count} running Universe Widgets process(es); sending graceful SHUTDOWN via IPC.");
        bool sent = SingleInstanceCoordinator.TrySendToPrimary("SHUTDOWN", timeoutMs: 1500);
        if (sent)
        {
            var deadline = Environment.TickCount64 + 2500;
            while (Environment.TickCount64 < deadline)
            {
                matchingIds = FindMatchingProcessIds(canonicalPrefix);
                if (matchingIds.Count == 0)
                {
                    break;
                }
                Thread.Sleep(150);
            }
        }

        matchingIds = FindMatchingProcessIds(canonicalPrefix);
        foreach (int pid in matchingIds)
        {
            try
            {
                using var proc = Process.GetProcessById(pid);
                string name = proc.ProcessName;

                if (proc.HasExited)
                {
                    continue;
                }

                if (proc.MainWindowHandle != IntPtr.Zero)
                {
                    log?.Invoke($"Requesting CloseMainWindow for {name} (PID {pid}).");
                    try
                    {
                        proc.CloseMainWindow();
                        proc.WaitForExit(1500);
                    }
                    catch (Exception ex)
                    {
                        log?.Invoke($"CloseMainWindow failed for PID {pid}: {ex.Message}");
                    }
                }

                if (!proc.HasExited)
                {
                    log?.Invoke($"Terminating remaining process {name} (PID {pid}).");
                    proc.Kill(entireProcessTree: true);
                    if (!proc.WaitForExit(5000))
                    {
                        errors.Add($"Process {name} (PID {pid}) did not exit within timeout.");
                        continue;
                    }
                }

                stopped++;
            }
            catch (ArgumentException)
            {
                // Process already exited between enumeration and inspection.
                stopped++;
            }
            catch (InvalidOperationException)
            {
                stopped++;
            }
            catch (Exception ex)
            {
                errors.Add($"Failed to stop process PID {pid}: {ex.Message}");
                log?.Invoke($"Failed to stop process PID {pid}: {ex.Message}");
            }
        }

        // Wait briefly for Windows to release mapped image and DLL handles.
        Thread.Sleep(250);

        List<int> survivors = FindMatchingProcessIds(canonicalPrefix);
        foreach (int pid in survivors)
        {
            errors.Add($"Process PID {pid} is still running after shutdown attempt.");
        }

        return new ProcessStopResult(errors.Count == 0 && survivors.Count == 0, stopped, errors);
    }

    private static List<int> FindMatchingProcessIds(string? canonicalInstallPrefix)
    {
        int currentPid = Environment.ProcessId;
        var matched = new List<int>();

        foreach (var proc in Process.GetProcesses())
        {
            using (proc)
            {
                try
                {
                    if (proc.Id == currentPid)
                    {
                        continue;
                    }

                    bool nameMatches = proc.ProcessName.Equals("UniverseWidgets", StringComparison.OrdinalIgnoreCase);
                    bool pathMatches = false;

                    if (!nameMatches && canonicalInstallPrefix is not null)
                    {
                        try
                        {
                            string? exePath = proc.MainModule?.FileName;
                            if (!string.IsNullOrEmpty(exePath))
                            {
                                string normalized = Path.GetFullPath(exePath);
                                pathMatches = normalized.StartsWith(canonicalInstallPrefix, StringComparison.OrdinalIgnoreCase);
                            }
                        }
                        catch
                        {
                            // Access denied on unrelated/elevated processes; ignore.
                        }
                    }

                    if (nameMatches || pathMatches)
                    {
                        matched.Add(proc.Id);
                    }
                }
                catch
                {
                    // Process exited during enumeration.
                }
            }
        }

        return matched;
    }
}
