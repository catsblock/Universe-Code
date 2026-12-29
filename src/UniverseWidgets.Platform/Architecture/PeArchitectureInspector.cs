using System.Runtime.InteropServices;
using UniverseWidgets.Core.Models;

namespace UniverseWidgets.Platform.Architecture;

public static class PeArchitectureInspector
{
    private const ushort DosSignature = 0x5A4D;
    private const uint PeSignature = 0x00004550;

    public const ushort MachineX86 = 0x014C;
    public const ushort MachineX64 = 0x8664;
    public const ushort MachineArm64 = 0xAA64;
    public const ushort MachineArm64Ec = 0xA641;

    public static CpuArchitecture InspectFile(string filePath)
    {
        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return InspectStream(stream);
    }

    public static CpuArchitecture InspectStream(Stream stream)
    {
        if (!TryReadMachineType(stream, out ushort machine))
        {
            return CpuArchitecture.Unknown;
        }

        return MapMachine(machine);
    }

    public static bool TryReadMachineType(Stream stream, out ushort machine)
    {
        machine = 0;
        if (!stream.CanSeek || stream.Length < 64)
        {
            return false;
        }

        stream.Position = 0;
        using var reader = new BinaryReader(stream, System.Text.Encoding.ASCII, leaveOpen: true);

        if (reader.ReadUInt16() != DosSignature)
        {
            return false;
        }

        stream.Position = 0x3C;
        uint peOffset = reader.ReadUInt32();
        if (peOffset > stream.Length - 6)
        {
            return false;
        }

        stream.Position = peOffset;
        if (reader.ReadUInt32() != PeSignature)
        {
            return false;
        }

        machine = reader.ReadUInt16();
        return true;
    }

    public static CpuArchitecture MapMachine(ushort machine) => machine switch
    {
        MachineX86 => CpuArchitecture.X86,
        MachineX64 => CpuArchitecture.X64,
        MachineArm64 => CpuArchitecture.Arm64,
        MachineArm64Ec => CpuArchitecture.Arm64Ec,
        _ => CpuArchitecture.Unknown
    };

    public static CpuArchitecture CurrentProcessArchitecture => RuntimeInformation.ProcessArchitecture switch
    {
        System.Runtime.InteropServices.Architecture.X86 => CpuArchitecture.X86,
        System.Runtime.InteropServices.Architecture.X64 => CpuArchitecture.X64,
        System.Runtime.InteropServices.Architecture.Arm64 => CpuArchitecture.Arm64,
        _ => CpuArchitecture.Unknown
    };

    public static bool IsCompatibleWithCurrentProcess(CpuArchitecture binaryArchitecture)
    {
        var current = CurrentProcessArchitecture;
        if (binaryArchitecture == CpuArchitecture.Unknown)
        {
            return false;
        }

        if (current == CpuArchitecture.Arm64 && binaryArchitecture == CpuArchitecture.Arm64Ec)
        {
            return true;
        }

        return binaryArchitecture == current;
    }

    public static string ToRuntimeIdentifier(CpuArchitecture architecture) => architecture switch
    {
        CpuArchitecture.X86 => "win-x86",
        CpuArchitecture.X64 => "win-x64",
        CpuArchitecture.Arm64 => "win-arm64",
        CpuArchitecture.Arm64Ec => "win-arm64ec",
        _ => "unknown"
    };
}
