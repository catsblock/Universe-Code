using System.Runtime.InteropServices;
using System.Text;

namespace UniverseWidgets.Windows.Hardware;

public sealed record WifiConnectionInfo(string Ssid, int SignalPercent);

public static class WlanInfoReader
{
    private const int WlanIntfOpcodeCurrentConnection = 7;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WlanInterfaceInfo
    {
        public Guid InterfaceGuid;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string Description;
        public int State;
    }

    [DllImport("wlanapi.dll")]
    private static extern uint WlanOpenHandle(uint clientVersion, IntPtr reserved, out uint negotiatedVersion, out IntPtr clientHandle);

    [DllImport("wlanapi.dll")]
    private static extern uint WlanEnumInterfaces(IntPtr clientHandle, IntPtr reserved, out IntPtr interfaceList);

    [DllImport("wlanapi.dll")]
    private static extern uint WlanQueryInterface(IntPtr clientHandle, ref Guid interfaceGuid, int opCode, IntPtr reserved, out uint dataSize, out IntPtr data, out int valueType);

    [DllImport("wlanapi.dll")]
    private static extern void WlanFreeMemory(IntPtr memory);

    [DllImport("wlanapi.dll")]
    private static extern uint WlanCloseHandle(IntPtr clientHandle, IntPtr reserved);

    public static WifiConnectionInfo? TryGetActiveConnection()
    {
        IntPtr handle = IntPtr.Zero;
        IntPtr listPtr = IntPtr.Zero;

        try
        {
            if (WlanOpenHandle(2, IntPtr.Zero, out _, out handle) != 0 || handle == IntPtr.Zero)
            {
                return null;
            }

            if (WlanEnumInterfaces(handle, IntPtr.Zero, out listPtr) != 0 || listPtr == IntPtr.Zero)
            {
                return null;
            }

            int count = Marshal.ReadInt32(listPtr, 0);
            int entrySize = Marshal.SizeOf<WlanInterfaceInfo>();

            for (int i = 0; i < count; i++)
            {
                var info = Marshal.PtrToStructure<WlanInterfaceInfo>(IntPtr.Add(listPtr, 8 + (i * entrySize)));
                if (info.State != 1)
                {
                    continue;
                }

                if (WlanQueryInterface(handle, ref info.InterfaceGuid, WlanIntfOpcodeCurrentConnection, IntPtr.Zero, out uint size, out IntPtr data, out _) == 0 &&
                    data != IntPtr.Zero && size >= 52)
                {
                    try
                    {
                        // WLAN_CONNECTION_ATTRIBUTES.wlanAssociationAttributes.dot11Ssid sits after state/mode/profile (520 bytes)
                        const int assocOffset = 524;
                        if (size >= assocOffset + 40)
                        {
                            uint ssidLen = (uint)Marshal.ReadInt32(data, assocOffset);
                            if (ssidLen is > 0 and <= 32)
                            {
                                byte[] ssidBytes = new byte[ssidLen];
                                Marshal.Copy(IntPtr.Add(data, assocOffset + 4), ssidBytes, 0, (int)ssidLen);
                                string ssid = Encoding.UTF8.GetString(ssidBytes);
                                int signal = size >= assocOffset + 56 ? Math.Clamp(Marshal.ReadInt32(data, assocOffset + 52), 0, 100) : 0;
                                return new WifiConnectionInfo(ssid, signal);
                            }
                        }
                    }
                    finally
                    {
                        WlanFreeMemory(data);
                    }
                }
            }
        }
        catch
        {
        }
        finally
        {
            if (listPtr != IntPtr.Zero)
            {
                WlanFreeMemory(listPtr);
            }

            if (handle != IntPtr.Zero)
            {
                WlanCloseHandle(handle, IntPtr.Zero);
            }
        }

        return null;
    }
}
