using Microsoft.Win32;
using UniverseWidgets.Core.Interfaces;

namespace UniverseWidgets.Windows.Startup;

public sealed class WindowsRegistryStartupService : IStartupService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "UniverseWidgetsByCatsBlock";
    private readonly string _executablePath;

    public WindowsRegistryStartupService(string? executablePath = null)
    {
        _executablePath = executablePath ?? Environment.ProcessPath ?? string.Empty;
    }

    public bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
        var current = key?.GetValue(ValueName) as string;
        return !string.IsNullOrWhiteSpace(current);
    }

    public void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
            ?? Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);

        if (key is null)
        {
            return;
        }

        if (enabled && !string.IsNullOrWhiteSpace(_executablePath))
        {
            key.SetValue(ValueName, $"\"{_executablePath}\" --background", RegistryValueKind.String);
        }
        else
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }
}
