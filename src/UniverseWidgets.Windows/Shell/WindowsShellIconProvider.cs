using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using UniverseWidgets.Windows.NativeInterop;

namespace UniverseWidgets.Windows.Shell;

public enum ShellStockIconId : uint
{
    Document = 0,
    Application = 2,
    Folder = 3,
    FolderOpen = 4,
    DriveFixed = 8,
    Warning = 78,
    Info = 79,
    Error = 80,
    ZipFile = 174
}

public sealed class WindowsShellIconProvider
{
    private const uint ShgfiIcon = 0x000000100;
    private const uint ShgfiSmallIcon = 0x000000001;
    private const uint ShgfiLargeIcon = 0x000000000;
    private const uint ShgfiUseFileAttributes = 0x000000010;
    private const uint ShgfiOpenIcon = 0x000000002;
    private const uint FileAttributeDirectory = 0x00000010;
    private const uint FileAttributeNormal = 0x00000080;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShFileInfo
    {
        public IntPtr IconHandle;
        public int IconIndex;
        public uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string DisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string TypeName;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShStockIconInfo
    {
        public uint Size;
        public IntPtr IconHandle;
        public int SysImageIndex;
        public int IconId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string Path;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHGetFileInfoW(string path, uint attributes, ref ShFileInfo info, uint size, uint flags);

    [DllImport("shell32.dll")]
    private static extern int SHGetStockIconInfo(uint stockIconId, uint flags, ref ShStockIconInfo info);

    private readonly ConcurrentDictionary<string, ImageSource?> _cache = new(StringComparer.OrdinalIgnoreCase);

    public ImageSource? GetFolderIcon(bool expanded = false, bool large = false)
    {
        string key = $"folder:{expanded}:{large}";
        return _cache.GetOrAdd(key, _ =>
        {
            uint flags = ShgfiIcon | ShgfiUseFileAttributes | (large ? ShgfiLargeIcon : ShgfiSmallIcon);
            if (expanded)
            {
                flags |= ShgfiOpenIcon;
            }

            return FetchByFileInfo("folder", FileAttributeDirectory, flags)
                ?? FetchStockIcon(expanded ? ShellStockIconId.FolderOpen : ShellStockIconId.Folder, large);
        });
    }

    public ImageSource? GetExtensionIcon(string extension, bool large = false)
    {
        string normalized = string.IsNullOrWhiteSpace(extension)
            ? ".txt"
            : (extension.StartsWith('.') ? extension.ToLowerInvariant() : "." + extension.ToLowerInvariant());

        string key = $"ext:{normalized}:{large}";
        return _cache.GetOrAdd(key, _ =>
        {
            uint flags = ShgfiIcon | ShgfiUseFileAttributes | (large ? ShgfiLargeIcon : ShgfiSmallIcon);
            return FetchByFileInfo("file" + normalized, FileAttributeNormal, flags)
                ?? FetchStockIcon(ShellStockIconId.Document, large);
        });
    }

    public ImageSource? GetFileOrPathIcon(string path, bool large = false)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return GetStockIcon(ShellStockIconId.Document, large);
        }

        if (Directory.Exists(path))
        {
            return GetFolderIcon(expanded: false, large: large);
        }

        string ext = Path.GetExtension(path);
        if (!string.Equals(ext, ".exe", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(ext, ".lnk", StringComparison.OrdinalIgnoreCase))
        {
            return GetExtensionIcon(ext, large);
        }

        string key = $"path:{path}:{large}";
        return _cache.GetOrAdd(key, _ =>
        {
            uint flags = ShgfiIcon | (large ? ShgfiLargeIcon : ShgfiSmallIcon);
            return FetchByFileInfo(path, 0, flags) ?? GetExtensionIcon(ext, large);
        });
    }

    public ImageSource? GetStockIcon(ShellStockIconId iconId, bool large = false)
    {
        string key = $"stock:{iconId}:{large}";
        return _cache.GetOrAdd(key, _ => FetchStockIcon(iconId, large));
    }

    private static ImageSource? FetchByFileInfo(string path, uint attributes, uint flags)
    {
        var info = new ShFileInfo();
        IntPtr result = SHGetFileInfoW(path, attributes, ref info, (uint)Marshal.SizeOf<ShFileInfo>(), flags);
        if (result == IntPtr.Zero || info.IconHandle == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            return ConvertAndFreeze(info.IconHandle);
        }
        finally
        {
            Win32Native.DestroyIcon(info.IconHandle);
        }
    }

    private static ImageSource? FetchStockIcon(ShellStockIconId iconId, bool large)
    {
        var info = new ShStockIconInfo
        {
            Size = (uint)Marshal.SizeOf<ShStockIconInfo>()
        };
        uint flags = ShgfiIcon | (large ? ShgfiLargeIcon : ShgfiSmallIcon);
        int hr = SHGetStockIconInfo((uint)iconId, flags, ref info);
        if (hr != 0 || info.IconHandle == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            return ConvertAndFreeze(info.IconHandle);
        }
        finally
        {
            Win32Native.DestroyIcon(info.IconHandle);
        }
    }

    private static ImageSource? ConvertAndFreeze(IntPtr iconHandle)
    {
        try
        {
            var source = Imaging.CreateBitmapSourceFromHIcon(
                iconHandle,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return source;
        }
        catch
        {
            return null;
        }
    }
}
