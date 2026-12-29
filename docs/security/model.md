# Security Model

See root [SECURITY.md](../../SECURITY.md) for vulnerability reporting and summary controls.

## Enforcement Points

1. `SafeArchivePathGuard.ResolveContainedPath`: rejects `..`, rooted paths, drive specifiers, and NTFS alternate data streams.
2. `RmskinPackageValidator.InspectRmskin`: validates the 16-byte `RMSKIN\0` footer and rejects renamed `.zip` files.
3. `SecurityPolicyService`: persists SHA-256 approvals for Lua scripts, `RunCommand` measures, and native DLL plugins.
4. `RainmeterNativePluginHost`: verifies matching PE machine type before calling `NativeLibrary.Load`. Native DLLs run unsandboxed in-process once approved.
