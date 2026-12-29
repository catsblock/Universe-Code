# Rainmeter 5.0.3 Compatibility Plan

Reference version: **Rainmeter 5.0.3 (revision 5430)** (`https://github.com/rainmeter/rainmeter/releases/tag/v5.0.3.5430`).

## Platform Notes

- Upstream Rainmeter 5.0.3 targets 64-bit Windows 10 (version 1903+) and Windows 11.
- Legacy 32-bit Windows systems rely on the Rainmeter 4.5.x 32-bit line when using an external upstream binary.
- Universe Widgets' built-in managed Rainmeter engine runs natively on `win-x86`, `win-x64`, and `win-arm64` on Windows 10 and Windows 11.

## Architecture Tiers

1. **Managed Compatibility Engine (`UniverseWidgets.Rainmeter`)**:
   - Handles INI/INC parsing, `@Include`, `#@#`, built-in/custom/nested/dynamic/section variables, `MeterStyle`, `@Inherit`, `Group`, math expressions, conditionals, bangs, 39 measure types, 12 meter types (including Rainmeter 5.0 `SVG` and `TextEdit`), WebParser JSON extraction, per-skin Zoom, hidden-skin update suppression, Lua scripting with UTF-8 helpers, and Game Mode.
   - Runs every skin inside an exception barrier so malformed configs cannot terminate Universe Widgets.
2. **Native DLL Plugin Host (`RainmeterNativePluginHost`)**:
   - Validates PE machine architecture (`0x014C` x86, `0x8664` x64, `0xAA64` ARM64) before loading.
   - Enforces explicit user approval by SHA-256 hash prior to `NativeLibrary.Load`.
   - Implements the Rainmeter plugin callback ABI (`Initialize`, `Reload`, `Update`, `GetString`, `ExecuteBang`, `Finalize`).
3. **Isolated Upstream Process Host (`UpstreamRainmeterProcessHost`)**:
   - Detects an existing upstream `Rainmeter.exe` installation or user-configured path.
   - Sends bangs through `FindWindowW("DummyRainWClass", null)` and `WM_COPYDATA` without linking GPLv2 C++ code into the MIT-licensed host binary.

## Classification Discipline

Every documented Rainmeter feature is tracked programmatically in `RainmeterCompatibilityMatrix.cs` and mirrored in `COMPATIBILITY.md` using four exact categories:
- `Fully supported`: Implemented and exercised by automated tests in `tests/RainmeterCompatibility`.
- `Partially supported`: Core behavior implemented with documented differences (for example, managed MoonSharp Lua instead of native LuaJIT C FFI, or OS-dependent sensors).
- `Unsupported`: Not yet implemented natively in the managed engine (for example, legacy COM iTunes bridge or undocumented 32-bit shell hooks).
- `Not applicable`: Feature superseded by the host OS or Universe Widgets architecture.

No feature is marked `Fully supported` without backing code and test coverage.
