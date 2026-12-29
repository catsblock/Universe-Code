using System.Runtime.InteropServices;
using UniverseWidgets.Core.Interfaces;
using UniverseWidgets.Windows.NativeInterop;

namespace UniverseWidgets.Windows.Hardware;

public sealed class WindowsAudioService : IAudioService
{
    private const byte VkMediaNextTrack = 0xB0;
    private const byte VkMediaPrevTrack = 0xB1;
    private const byte VkMediaStop = 0xB2;
    private const byte VkMediaPlayPause = 0xB3;
    private const byte VkVolumeMute = 0xAD;
    private const byte VkVolumeDown = 0xAE;
    private const byte VkVolumeUp = 0xAF;
    private const uint KeyEventFKeyUp = 0x0002;

    private static readonly Guid ClsidMMDeviceEnumerator = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    private static readonly Guid IidAudioEndpointVolume = new("5CDF2C82-841E-4546-9722-0CF74078229A");

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioDeviceEnumerator
    {
        int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IAudioEndpointDevice endpoint);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointDevice
    {
        int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object interfacePtr);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IEndpointVolume
    {
        int RegisterControlChangeNotify(IntPtr notify);
        int UnregisterControlChangeNotify(IntPtr notify);
        int GetChannelCount(out uint channelCount);
        int SetMasterVolumeLevel(float levelDb, ref Guid context);
        int SetMasterVolumeLevelScalar(float level, ref Guid context);
        int GetMasterVolumeLevel(out float levelDb);
        int GetMasterVolumeLevelScalar(out float level);
        int SetChannelVolumeLevel(uint channel, float levelDb, ref Guid context);
        int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid context);
        int GetChannelVolumeLevel(uint channel, out float levelDb);
        int GetChannelVolumeLevelScalar(uint channel, out float level);
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool isMuted, ref Guid context);
        int GetMute([MarshalAs(UnmanagedType.Bool)] out bool isMuted);
    }

    public double? GetMasterVolume()
    {
        return WithEndpointVolume(vol =>
        {
            vol.GetMasterVolumeLevelScalar(out float scalar);
            return (double?)Math.Clamp(scalar, 0f, 1f);
        });
    }

    public bool? IsMuted()
    {
        return WithEndpointVolume(vol =>
        {
            vol.GetMute(out bool muted);
            return (bool?)muted;
        });
    }

    public double? GetPeakLevel() => null;

    public bool SetMasterVolume(double scalarVolume)
    {
        float clamped = (float)Math.Clamp(scalarVolume, 0.0, 1.0);
        return WithEndpointVolume(vol =>
        {
            Guid ctx = Guid.Empty;
            vol.SetMasterVolumeLevelScalar(clamped, ref ctx);
            return true;
        });
    }

    public bool ToggleMute()
    {
        return WithEndpointVolume(vol =>
        {
            vol.GetMute(out bool muted);
            Guid ctx = Guid.Empty;
            vol.SetMute(!muted, ref ctx);
            return true;
        });
    }

    public static void TapVolumeUp() => TapKey(VkVolumeUp);
    public static void TapVolumeDown() => TapKey(VkVolumeDown);
    public static void TapMuteKey() => TapKey(VkVolumeMute);

    public void SendMediaKey(MediaCommand command)
    {
        byte vk = command switch
        {
            MediaCommand.PlayPause => VkMediaPlayPause,
            MediaCommand.NextTrack => VkMediaNextTrack,
            MediaCommand.PreviousTrack => VkMediaPrevTrack,
            MediaCommand.Stop => VkMediaStop,
            _ => VkMediaPlayPause
        };
        TapKey(vk);
    }

    private static void TapKey(byte vk)
    {
        Win32Native.keybd_event(vk, 0, 0, UIntPtr.Zero);
        Win32Native.keybd_event(vk, 0, KeyEventFKeyUp, UIntPtr.Zero);
    }

    private static T? WithEndpointVolume<T>(Func<IEndpointVolume, T> action)
    {
        object? enumeratorObj = null;
        IAudioEndpointDevice? device = null;
        object? volumeObj = null;

        try
        {
            var type = Type.GetTypeFromCLSID(ClsidMMDeviceEnumerator);
            if (type is null)
            {
                return default;
            }

            enumeratorObj = Activator.CreateInstance(type);
            if (enumeratorObj is not IAudioDeviceEnumerator enumerator)
            {
                return default;
            }

            if (enumerator.GetDefaultAudioEndpoint(0, 1, out device) != 0 || device is null)
            {
                return default;
            }

            Guid iid = IidAudioEndpointVolume;
            if (device.Activate(ref iid, 23, IntPtr.Zero, out volumeObj) != 0 || volumeObj is not IEndpointVolume volume)
            {
                return default;
            }

            return action(volume);
        }
        catch
        {
            return default;
        }
        finally
        {
            if (volumeObj is not null) Marshal.ReleaseComObject(volumeObj);
            if (device is not null) Marshal.ReleaseComObject(device);
            if (enumeratorObj is not null) Marshal.ReleaseComObject(enumeratorObj);
        }
    }
}
