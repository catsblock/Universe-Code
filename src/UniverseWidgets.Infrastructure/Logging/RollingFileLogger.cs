using System.Text;
using UniverseWidgets.Core.Abstractions;
using UniverseWidgets.Core.Interfaces;
using UniverseWidgets.Core.Models;

namespace UniverseWidgets.Infrastructure.Logging;

public sealed class RollingFileLogger : IAppLogger
{
    private const long MaxLogFileBytes = 2 * 1024 * 1024;
    private readonly IAppPaths _paths;
    private readonly RingBuffer<DiagnosticLogEntry> _recent = new(500);
    private readonly object _lock = new();

    public event EventHandler<DiagnosticLogEntry>? EntryWritten;

    public RollingFileLogger(IAppPaths paths)
    {
        _paths = paths;
        _paths.EnsureCreated();
    }

    public IReadOnlyList<DiagnosticLogEntry> GetRecentEntries()
    {
        lock (_lock)
        {
            return _recent.ToArray();
        }
    }

    public void Log(LogLevel level, string category, string message, Exception? exception = null)
    {
        var entry = new DiagnosticLogEntry(
            DateTimeOffset.UtcNow,
            level,
            category,
            message,
            exception?.ToString());

        lock (_lock)
        {
            _recent.Push(entry);
            AppendToDisk(entry);
        }

        EntryWritten?.Invoke(this, entry);
    }

    public void ExportToFile(string path)
    {
        DiagnosticLogEntry[] snapshot;
        lock (_lock)
        {
            snapshot = _recent.ToArray();
        }

        var sb = new StringBuilder(snapshot.Length * 128);
        foreach (var entry in snapshot)
        {
            sb.Append(entry.TimestampUtc.ToString("O"));
            sb.Append(" [").Append(entry.Level).Append("] ");
            sb.Append('[').Append(entry.Category).Append("] ");
            sb.AppendLine(entry.Message);
            if (!string.IsNullOrEmpty(entry.ExceptionDetail))
            {
                sb.AppendLine(entry.ExceptionDetail);
            }
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
    }

    private void AppendToDisk(DiagnosticLogEntry entry)
    {
        try
        {
            var logPath = Path.Combine(_paths.LogsDirectory, "universe-widgets.log");
            if (File.Exists(logPath) && new FileInfo(logPath).Length >= MaxLogFileBytes)
            {
                var archivePath = Path.Combine(_paths.LogsDirectory, "universe-widgets.previous.log");
                File.Move(logPath, archivePath, overwrite: true);
            }

            var line = $"{entry.TimestampUtc:O} [{entry.Level}] [{entry.Category}] {entry.Message}";
            if (!string.IsNullOrEmpty(entry.ExceptionDetail))
            {
                line += Environment.NewLine + entry.ExceptionDetail;
            }

            File.AppendAllText(logPath, line + Environment.NewLine, Encoding.UTF8);
        }
        catch
        {
            // Logging must never terminate the host process on disk-full or lock errors.
        }
    }
}
