using System.Diagnostics;
using System.IO;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using UniverseWidgets.Core.Interfaces;
using UniverseWidgets.Core.Models;
using UniverseWidgets.Windows.NativeInterop;

namespace UniverseWidgets.Windows.Hardware;

public sealed class WindowsHardwareTelemetryProvider : IHardwareTelemetryProvider
{
    private const uint PdhFmtDouble = 0x00000200;

    private ulong _prevIdle;
    private ulong _prevKernel;
    private ulong _prevUser;
    private bool _cpuPrimed;

    private readonly Dictionary<string, (long Rx, long Tx, DateTimeOffset Time)> _netPrev = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _processorName;
    private readonly double? _registryBaseMhz;

    private IntPtr _pdhQuery;
    private IntPtr _diskTimeCounter;
    private IntPtr _diskReadCounter;
    private IntPtr _diskWriteCounter;
    private IntPtr _gpuUtilCounter;
    private bool _pdhInitialized;

    public WindowsHardwareTelemetryProvider()
    {
        (_processorName, _registryBaseMhz) = ReadProcessorStaticInfo();
    }

    public HardwareSnapshot Capture(bool includeDiskActivity, bool includeGpuTelemetry, bool includeCpuTemperature, bool includeWifiTelemetry)
    {
        var now = DateTimeOffset.UtcNow;

        if ((includeDiskActivity || includeGpuTelemetry) && !_pdhInitialized)
        {
            InitializePdhCounters();
        }

        if (_pdhQuery != IntPtr.Zero)
        {
            Win32Native.PdhCollectQueryData(_pdhQuery);
        }

        var cpu = CaptureCpu(includeCpuTemperature);
        var memory = CaptureMemory();
        var disks = CaptureDisks(includeDiskActivity);
        IReadOnlyList<GpuSnapshot> gpus = includeGpuTelemetry ? CaptureGpus() : Array.Empty<GpuSnapshot>();
        var adapters = CaptureNetwork(now, includeWifiTelemetry);
        var battery = CaptureBattery();
        var uptime = new UptimeSnapshot(TimeSpan.FromMilliseconds(Win32Native.GetTickCount64()));

        return new HardwareSnapshot(now, cpu, memory, disks, gpus, adapters, battery, uptime);
    }

    private CpuSnapshot CaptureCpu(bool includeTemperature)
    {
        double usage = 0;
        if (Win32Native.GetSystemTimes(out var idleFt, out var kernelFt, out var userFt))
        {
            ulong idle = idleFt.ToUInt64();
            ulong kernel = kernelFt.ToUInt64();
            ulong user = userFt.ToUInt64();

            if (_cpuPrimed)
            {
                ulong idleDelta = idle >= _prevIdle ? idle - _prevIdle : 0;
                ulong totalDelta = (kernel >= _prevKernel ? kernel - _prevKernel : 0) +
                                   (user >= _prevUser ? user - _prevUser : 0);
                if (totalDelta > 0)
                {
                    usage = Math.Clamp((1.0 - (double)idleDelta / totalDelta) * 100.0, 0.0, 100.0);
                }
            }

            _prevIdle = idle;
            _prevKernel = kernel;
            _prevUser = user;
            _cpuPrimed = true;
        }

        double? temp = includeTemperature ? TryReadCpuTemperatureCelsius() : null;
        return new CpuSnapshot(usage, _registryBaseMhz, temp, Environment.ProcessorCount, _processorName);
    }

    private static MemorySnapshot CaptureMemory()
    {
        var status = new Win32Native.MemoryStatusEx
        {
            Length = (uint)Marshal.SizeOf<Win32Native.MemoryStatusEx>()
        };

        if (!Win32Native.GlobalMemoryStatusEx(ref status) || status.TotalPhys == 0)
        {
            return new MemorySnapshot(0, 0, 0, 0);
        }

        ulong used = status.TotalPhys >= status.AvailPhys ? status.TotalPhys - status.AvailPhys : 0;
        double pct = Math.Clamp((double)used / status.TotalPhys * 100.0, 0.0, 100.0);
        return new MemorySnapshot(pct, status.TotalPhys, status.AvailPhys, used);
    }

    private List<DiskDriveSnapshot> CaptureDisks(bool includeActivity)
    {
        double? activePct = null;
        double? readBps = null;
        double? writeBps = null;

        if (includeActivity && _pdhQuery != IntPtr.Zero)
        {
            activePct = ReadPdhDouble(_diskTimeCounter, 0, 100);
            readBps = ReadPdhDouble(_diskReadCounter, 0, double.MaxValue);
            writeBps = ReadPdhDouble(_diskWriteCounter, 0, double.MaxValue);
        }

        var result = new List<DiskDriveSnapshot>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (!drive.IsReady || drive.TotalSize <= 0)
                {
                    continue;
                }

                ulong total = (ulong)drive.TotalSize;
                ulong free = (ulong)drive.AvailableFreeSpace;
                ulong used = total >= free ? total - free : 0;
                double pct = Math.Clamp((double)used / total * 100.0, 0.0, 100.0);

                result.Add(new DiskDriveSnapshot(
                    drive.Name,
                    string.IsNullOrWhiteSpace(drive.VolumeLabel) ? drive.Name : drive.VolumeLabel,
                    drive.DriveFormat,
                    total,
                    free,
                    used,
                    pct,
                    activePct,
                    readBps,
                    writeBps));
            }
            catch
            {
                // Skip unready removable or restricted drives cleanly.
            }
        }

        return result;
    }

    private List<GpuSnapshot> CaptureGpus()
    {
        var result = new List<GpuSnapshot>();
        double? pdhGpuUtil = _pdhQuery != IntPtr.Zero ? ReadPdhDouble(_gpuUtilCounter, 0, 100) : null;

        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name, AdapterRAM FROM Win32_VideoController");
            foreach (var obj in searcher.Get())
            {
                string name = obj["Name"]?.ToString()?.Trim() ?? "Display Adapter";
                ulong? vram = null;
                if (obj["AdapterRAM"] is uint ramU32 && ramU32 > 0)
                {
                    vram = ramU32;
                }
                else if (obj["AdapterRAM"] is ulong ramU64 && ramU64 > 0)
                {
                    vram = ramU64;
                }

                bool hasTelemetry = pdhGpuUtil.HasValue || vram.HasValue;
                string note = pdhGpuUtil.HasValue
                    ? "WDDM PDH utilization active"
                    : "Utilization or temperature counter unavailable on this adapter";

                result.Add(new GpuSnapshot(
                    name,
                    vram,
                    null,
                    pdhGpuUtil,
                    null,
                    hasTelemetry,
                    note));
            }
        }
        catch
        {
        }

        if (result.Count == 0 && pdhGpuUtil.HasValue)
        {
            result.Add(new GpuSnapshot("Graphics Adapter", null, null, pdhGpuUtil, null, true, "WDDM PDH utilization active"));
        }

        return result;
    }

    private List<NetworkAdapterSnapshot> CaptureNetwork(DateTimeOffset now, bool includeWifi)
    {
        var results = new List<NetworkAdapterSnapshot>();
        var wifiInfo = includeWifi ? WlanInfoReader.TryGetActiveConnection() : null;

        NetworkInterface[] interfaces;
        try
        {
            interfaces = NetworkInterface.GetAllNetworkInterfaces();
        }
        catch
        {
            return results;
        }

        foreach (var ni in interfaces)
        {
            if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
            {
                continue;
            }

            try
            {
                var stats = ni.GetIPStatistics();
                long rx = stats.BytesReceived;
                long tx = stats.BytesSent;
                double downBps = 0;
                double upBps = 0;

                if (_netPrev.TryGetValue(ni.Id, out var prev))
                {
                    double dt = (now - prev.Time).TotalSeconds;
                    if (dt > 0.05)
                    {
                        downBps = rx >= prev.Rx ? (rx - prev.Rx) / dt : 0;
                        upBps = tx >= prev.Tx ? (tx - prev.Tx) / dt : 0;
                    }
                }

                _netPrev[ni.Id] = (rx, tx, now);
                bool isWifi = ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211;
                bool connected = ni.OperationalStatus == OperationalStatus.Up;

                results.Add(new NetworkAdapterSnapshot(
                    ni.Id,
                    ni.Name,
                    ni.Description,
                    connected,
                    isWifi,
                    downBps,
                    upBps,
                    ni.Speed > 0 ? ni.Speed : 0,
                    isWifi && connected ? wifiInfo?.Ssid : null,
                    isWifi && connected ? wifiInfo?.SignalPercent : null));
            }
            catch
            {
            }
        }

        return results;
    }

    private static BatterySnapshot CaptureBattery()
    {
        if (!Win32Native.GetSystemPowerStatus(out var status))
        {
            return new BatterySnapshot(false, false, true, null, null);
        }

        bool noBattery = (status.BatteryFlag & 128) != 0;
        if (noBattery)
        {
            return new BatterySnapshot(false, false, status.ACLineStatus == 1, null, null);
        }

        bool charging = (status.BatteryFlag & 8) != 0;
        int? percent = status.BatteryLifePercent <= 100 ? status.BatteryLifePercent : null;
        int? remaining = status.BatteryLifeTime >= 0 ? status.BatteryLifeTime : null;

        return new BatterySnapshot(true, charging, status.ACLineStatus == 1, percent, remaining);
    }

    private void InitializePdhCounters()
    {
        _pdhInitialized = true;
        if (Win32Native.PdhOpenQueryW(null, IntPtr.Zero, out _pdhQuery) != 0 || _pdhQuery == IntPtr.Zero)
        {
            _pdhQuery = IntPtr.Zero;
            return;
        }

        // Use English counter names so queries work identically on non-English Windows locales.
        Win32Native.PdhAddEnglishCounterW(_pdhQuery, @"\PhysicalDisk(_Total)\% Disk Time", IntPtr.Zero, out _diskTimeCounter);
        Win32Native.PdhAddEnglishCounterW(_pdhQuery, @"\PhysicalDisk(_Total)\Disk Read Bytes/sec", IntPtr.Zero, out _diskReadCounter);
        Win32Native.PdhAddEnglishCounterW(_pdhQuery, @"\PhysicalDisk(_Total)\Disk Write Bytes/sec", IntPtr.Zero, out _diskWriteCounter);
        Win32Native.PdhAddEnglishCounterW(_pdhQuery, @"\GPU Engine(*engtype_3D)\Utilization Percentage", IntPtr.Zero, out _gpuUtilCounter);
        Win32Native.PdhCollectQueryData(_pdhQuery);
    }

    private static double? ReadPdhDouble(IntPtr counter, double min, double max)
    {
        if (counter == IntPtr.Zero)
        {
            return null;
        }

        if (Win32Native.PdhGetFormattedCounterValue(counter, PdhFmtDouble, out _, out var val) != 0)
        {
            return null;
        }

        if (double.IsNaN(val.DoubleValue) || double.IsInfinity(val.DoubleValue))
        {
            return null;
        }

        return Math.Clamp(val.DoubleValue, min, max);
    }

    private static (string Name, double? BaseMhz) ReadProcessorStaticInfo()
    {
        string name = "Processor";
        double? mhz = null;

        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            if (key is not null)
            {
                if (key.GetValue("ProcessorNameString") is string n && !string.IsNullOrWhiteSpace(n))
                {
                    name = n.Trim();
                }

                if (key.GetValue("~MHz") is int m && m > 0)
                {
                    mhz = m;
                }
            }
        }
        catch
        {
        }

        return (name, mhz);
    }

    public static double? TryReadCpuTemperatureCelsius()
    {
        double? coreTemp = TryReadCoreTempSharedMemory();
        if (coreTemp.HasValue)
        {
            return coreTemp;
        }

        try
        {
            using var searcher = new ManagementObjectSearcher(@"root\WMI", "SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature");
            foreach (var obj in searcher.Get())
            {
                if (obj["CurrentTemperature"] is uint raw && raw > 2732)
                {
                    double celsius = (raw / 10.0) - 273.15;
                    if (celsius is > 0 and < 125)
                    {
                        return celsius;
                    }
                }
            }
        }
        catch
        {
            // Thermal zone WMI requires elevation or firmware support on most desktops.
        }

        return null;
    }

    public static double? TryReadCoreTempSharedMemory()
    {
        const uint fileMapRead = 0x0004;
        IntPtr mapping = Win32Native.OpenFileMappingW(fileMapRead, false, "CoreTempMappingObjectEx");
        if (mapping == IntPtr.Zero)
        {
            return null;
        }

        IntPtr view = IntPtr.Zero;
        try
        {
            view = Win32Native.MapViewOfFile(mapping, fileMapRead, 0, 0, new UIntPtr(1536));
            if (view == IntPtr.Zero)
            {
                return null;
            }

            // CoreTemp shared memory stores uiCoreCnt at byte offset 1024 and fTemp[0] at 1536-aligned slot;
            // verify nonzero core count and sane Celsius range before trusting it.
            int coreCount = Marshal.ReadInt32(view, 1024);
            if (coreCount is <= 0 or > 256)
            {
                return null;
            }

            byte[] floatBytes = new byte[4];
            Marshal.Copy(IntPtr.Add(view, 1032), floatBytes, 0, 4);
            float temp = BitConverter.ToSingle(floatBytes, 0);
            if (temp is > 5 and < 120)
            {
                return temp;
            }
        }
        catch
        {
        }
        finally
        {
            if (view != IntPtr.Zero)
            {
                Win32Native.UnmapViewOfFile(view);
            }

            Win32Native.CloseHandle(mapping);
        }

        return null;
    }

    public void Dispose()
    {
        if (_pdhQuery != IntPtr.Zero)
        {
            Win32Native.PdhCloseQuery(_pdhQuery);
            _pdhQuery = IntPtr.Zero;
        }
    }
}
