using System.Diagnostics;
using System.IO;
using System.Text;
using UniverseWidgets.Windows.NativeInterop;

namespace UniverseWidgets.Windows.Shell;

public static class WindowsWallpaperService
{
    public static string? GetCurrentWallpaperPath()
    {
        var buffer = new StringBuilder(520);
        if (!Win32Native.SystemParametersInfoW(Win32Native.SPI_GETDESKWALLPAPER, (uint)buffer.Capacity, buffer, 0))
        {
            return null;
        }

        string path = buffer.ToString();
        return string.IsNullOrWhiteSpace(path) ? null : path;
    }

    public static bool SetWallpaperPath(string imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
        {
            return false;
        }

        return Win32Native.SystemParametersInfoW(
            Win32Native.SPI_SETDESKWALLPAPER,
            0,
            imagePath,
            Win32Native.SPIF_UPDATEINIFILE | Win32Native.SPIF_SENDCHANGE);
    }

    public static void RevealInExplorer(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        string fullPath = Path.GetFullPath(path);
        string arguments = File.Exists(fullPath) ? $"/select,\"{fullPath}\"" : $"\"{fullPath}\"";
        Process.Start(new ProcessStartInfo("explorer.exe", arguments) { UseShellExecute = true });
    }

    public static void OpenWithDefaultApp(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || (!File.Exists(path) && !Directory.Exists(path)))
        {
            return;
        }

        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
}
