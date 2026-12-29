using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using UniverseWidgets.Windows.NativeInterop;

namespace UniverseWidgets.Windows.SystemTray;

public sealed class NativeTrayIcon : IDisposable
{
    private const uint NimAdd = 0x00000000;
    private const uint NimModify = 0x00000001;
    private const uint NimDelete = 0x00000002;
    private const uint NifMessage = 0x00000001;
    private const uint NifIcon = 0x00000002;
    private const uint NifTip = 0x00000004;
    private const uint TrayCallbackMessage = Win32Native.WM_USER + 0x42;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public uint Size;
        public IntPtr WindowHandle;
        public uint IconId;
        public uint Flags;
        public uint CallbackMessage;
        public IntPtr IconHandle;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Tooltip;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIconW(uint message, ref NotifyIconData data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadIconW(IntPtr hInstance, IntPtr iconResource);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr ExtractIconW(IntPtr hInstance, string exeFileName, int iconIndex);

    private HwndSource? _hwndSource;
    private NotifyIconData _data;
    private bool _added;
    private bool _ownsIcon;

    public event EventHandler? LeftClick;
    public event EventHandler? DoubleClick;
    public event EventHandler? RightClick;

    public void Show(string tooltip)
    {
        if (_added)
        {
            UpdateTooltip(tooltip);
            return;
        }

        var parameters = new HwndSourceParameters("UniverseWidgetsTrayHost")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0
        };
        _hwndSource = new HwndSource(parameters);
        _hwndSource.AddHook(WndProc);

        IntPtr icon = IntPtr.Zero;
        string? exe = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(exe))
        {
            icon = ExtractIconW(IntPtr.Zero, exe, 0);
            if (icon != IntPtr.Zero)
            {
                _ownsIcon = true;
            }
        }

        if (icon == IntPtr.Zero)
        {
            icon = LoadIconW(IntPtr.Zero, new IntPtr(32512));
            _ownsIcon = false;
        }

        _data = new NotifyIconData
        {
            Size = (uint)Marshal.SizeOf<NotifyIconData>(),
            WindowHandle = _hwndSource.Handle,
            IconId = 1,
            Flags = NifMessage | NifIcon | NifTip,
            CallbackMessage = TrayCallbackMessage,
            IconHandle = icon,
            Tooltip = TruncateTip(tooltip)
        };

        _added = Shell_NotifyIconW(NimAdd, ref _data);
    }

    public void UpdateTooltip(string tooltip)
    {
        if (!_added)
        {
            return;
        }

        _data.Tooltip = TruncateTip(tooltip);
        _data.Flags = NifTip;
        Shell_NotifyIconW(NimModify, ref _data);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if ((uint)msg == TrayCallbackMessage)
        {
            uint mouseMsg = (uint)lParam.ToInt64();
            switch (mouseMsg)
            {
                case Win32Native.WM_LBUTTONUP:
                    LeftClick?.Invoke(this, EventArgs.Empty);
                    handled = true;
                    break;
                case Win32Native.WM_LBUTTONDBLCLK:
                    DoubleClick?.Invoke(this, EventArgs.Empty);
                    handled = true;
                    break;
                case Win32Native.WM_RBUTTONUP:
                    RightClick?.Invoke(this, EventArgs.Empty);
                    handled = true;
                    break;
            }
        }

        return IntPtr.Zero;
    }

    private static string TruncateTip(string value) =>
        value.Length > 127 ? value[..127] : value;

    public void Dispose()
    {
        if (_added)
        {
            Shell_NotifyIconW(NimDelete, ref _data);
            _added = false;
        }

        if (_ownsIcon && _data.IconHandle != IntPtr.Zero)
        {
            Win32Native.DestroyIcon(_data.IconHandle);
            _data.IconHandle = IntPtr.Zero;
        }

        _hwndSource?.RemoveHook(WndProc);
        _hwndSource?.Dispose();
        _hwndSource = null;
    }
}
