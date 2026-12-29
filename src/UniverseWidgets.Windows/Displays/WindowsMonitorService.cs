using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using UniverseWidgets.Core.Models;
using UniverseWidgets.Windows.NativeInterop;

namespace UniverseWidgets.Windows.Displays;

public sealed class WindowsMonitorService : Core.Interfaces.IMonitorService
{
    public IReadOnlyList<DisplayMonitorInfo> GetMonitors()
    {
        var results = new List<DisplayMonitorInfo>();
        Win32Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr _, ref Win32Native.RectStruct _, IntPtr _) =>
        {
            var info = new Win32Native.MonitorInfoExStruct
            {
                Size = Marshal.SizeOf<Win32Native.MonitorInfoExStruct>()
            };
            if (!Win32Native.GetMonitorInfoW(hMon, ref info))
            {
                return true;
            }

            double scaleX = 1.0;
            double scaleY = 1.0;
            if (Win32Native.GetDpiForMonitor(hMon, 0, out uint dpiX, out uint dpiY) == 0 && dpiX > 0 && dpiY > 0)
            {
                scaleX = dpiX / 96.0;
                scaleY = dpiY / 96.0;
            }

            results.Add(new DisplayMonitorInfo(
                info.DeviceName,
                (info.Flags & 1) != 0,
                info.Monitor.Left / scaleX,
                info.Monitor.Top / scaleY,
                (info.Monitor.Right - info.Monitor.Left) / scaleX,
                (info.Monitor.Bottom - info.Monitor.Top) / scaleY,
                info.WorkArea.Left / scaleX,
                info.WorkArea.Top / scaleY,
                (info.WorkArea.Right - info.WorkArea.Left) / scaleX,
                (info.WorkArea.Bottom - info.WorkArea.Top) / scaleY,
                scaleX,
                scaleY));
            return true;
        }, IntPtr.Zero);

        if (results.Count == 0)
        {
            results.Add(new DisplayMonitorInfo(
                "PRIMARY",
                true,
                0,
                0,
                SystemParameters.PrimaryScreenWidth,
                SystemParameters.PrimaryScreenHeight,
                SystemParameters.WorkArea.Left,
                SystemParameters.WorkArea.Top,
                SystemParameters.WorkArea.Width,
                SystemParameters.WorkArea.Height,
                1.0,
                1.0));
        }

        return results;
    }

    public (double X, double Y) ClampToVirtualDesktop(double x, double y, double width, double height)
    {
        double vLeft = SystemParameters.VirtualScreenLeft;
        double vTop = SystemParameters.VirtualScreenTop;
        double vRight = vLeft + SystemParameters.VirtualScreenWidth;
        double vBottom = vTop + SystemParameters.VirtualScreenHeight;

        double maxX = Math.Max(vLeft, vRight - Math.Max(40, width));
        double maxY = Math.Max(vTop, vBottom - Math.Max(40, height));

        return (Math.Clamp(x, vLeft, maxX), Math.Clamp(y, vTop, maxY));
    }

    public static void ApplyWidgetWindowFlags(Window window, bool clickThrough, bool alwaysOnTop)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        int exStyle = Win32Native.GetWindowLong(handle, Win32Native.GWL_EXSTYLE);
        exStyle |= Win32Native.WS_EX_TOOLWINDOW | Win32Native.WS_EX_LAYERED;
        if (clickThrough)
        {
            exStyle |= Win32Native.WS_EX_TRANSPARENT;
        }
        else
        {
            exStyle &= ~Win32Native.WS_EX_TRANSPARENT;
        }

        Win32Native.SetWindowLong(handle, Win32Native.GWL_EXSTYLE, exStyle);

        IntPtr zOrder = alwaysOnTop ? Win32Native.HWND_TOPMOST : Win32Native.HWND_NOTOPMOST;
        Win32Native.SetWindowPos(handle, zOrder, 0, 0, 0, 0,
            Win32Native.SWP_NOMOVE | Win32Native.SWP_NOSIZE | Win32Native.SWP_NOACTIVATE);
    }

    public static bool IsForegroundWindowFullscreen(IReadOnlyCollection<string> gameProcessNames)
    {
        IntPtr fg = Win32Native.GetForegroundWindow();
        if (fg == IntPtr.Zero)
        {
            return false;
        }

        if (gameProcessNames.Count > 0)
        {
            try
            {
                GetWindowThreadProcessId(fg, out uint pid);
                using var proc = System.Diagnostics.Process.GetProcessById((int)pid);
                if (gameProcessNames.Contains(proc.ProcessName, StringComparer.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            catch
            {
            }
        }

        if (!Win32Native.GetWindowRect(fg, out var rect))
        {
            return false;
        }

        int width = rect.Right - rect.Left;
        int height = rect.Bottom - rect.Top;
        int screenW = (int)SystemParameters.PrimaryScreenWidth;
        int screenH = (int)SystemParameters.PrimaryScreenHeight;
        return width >= screenW && height >= screenH && rect.Left <= 0 && rect.Top <= 0;
    }

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
}
