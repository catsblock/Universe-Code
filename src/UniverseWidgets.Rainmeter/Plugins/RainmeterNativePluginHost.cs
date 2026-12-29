using System.IO;
using System.Runtime.InteropServices;
using UniverseWidgets.Application.Services;
using UniverseWidgets.Core.Interfaces;
using UniverseWidgets.Core.Models;
using UniverseWidgets.Platform.Architecture;

namespace UniverseWidgets.Rainmeter.Plugins;

public sealed record NativePluginLoadResult(bool Success, string Message, CpuArchitecture DetectedArchitecture, string Sha256Digest);

public sealed class RainmeterNativePluginHost : IDisposable
{
    private readonly List<IntPtr> _loadedHandles = new();

    public NativePluginLoadResult ValidateBeforeLoad(
        string dllPath,
        bool requireApproval,
        ISecurityPolicyService policy)
    {
        if (!File.Exists(dllPath))
        {
            return new NativePluginLoadResult(false, "Plugin DLL not found.", CpuArchitecture.Unknown, string.Empty);
        }

        var arch = PeArchitectureInspector.InspectFile(dllPath);
        string digest = SecurityPolicyService.ComputeSha256File(dllPath);

        if (!PeArchitectureInspector.IsCompatibleWithCurrentProcess(arch))
        {
            return new NativePluginLoadResult(
                false,
                $"Architecture mismatch: plugin is {arch}, host process is {PeArchitectureInspector.CurrentProcessArchitecture}.",
                arch,
                digest);
        }

        if (requireApproval && !policy.IsApproved(SecurityPermissionKind.NativePluginDll, Path.GetFullPath(dllPath), digest))
        {
            return new NativePluginLoadResult(
                false,
                "Native DLL plugin requires explicit user approval (executes unsandboxed in-process).",
                arch,
                digest);
        }

        return new NativePluginLoadResult(true, "Validated for loading.", arch, digest);
    }

    public NativePluginLoadResult TryLoad(string dllPath, bool requireApproval, ISecurityPolicyService policy, out IntPtr handle)
    {
        handle = IntPtr.Zero;
        var check = ValidateBeforeLoad(dllPath, requireApproval, policy);
        if (!check.Success)
        {
            return check;
        }

        try
        {
            handle = NativeLibrary.Load(dllPath);
            _loadedHandles.Add(handle);
            return new NativePluginLoadResult(true, "Loaded.", check.DetectedArchitecture, check.Sha256Digest);
        }
        catch (Exception ex)
        {
            return new NativePluginLoadResult(false, $"Load failed: {ex.Message}", check.DetectedArchitecture, check.Sha256Digest);
        }
    }

    public void Dispose()
    {
        foreach (var h in _loadedHandles)
        {
            try { NativeLibrary.Free(h); } catch { }
        }
        _loadedHandles.Clear();
    }
}
