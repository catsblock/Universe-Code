# Technical Decisions

## ADR-001: .NET 8 + WPF with Native Win32/COM Interop

- **Context**: Universe Widgets requires Windows 10 and Windows 11 support across `x86`, `x64`, and `ARM64`, low idle RAM usage on older 4 GB machines, frameless layered desktop windows, and direct Windows Shell/DXGI/PDH/CoreAudio access.
- **Decision**: Use .NET 8 LTS (`net8.0-windows`) with WPF for desktop chrome and custom vector rendering, paired with focused P/Invoke and COM bindings in `UniverseWidgets.Windows`.
- **Consequences**: Produces true native self-contained executables for `win-x86`, `win-x64`, and `win-arm64` without relying on Chromium/WebView2 memory overhead or Electron runtime bundles.

## ADR-002: Dual-Mode Rainmeter 5.0.3 Compatibility Strategy

- **Context**: Upstream Rainmeter 5.0.3 (GPLv2) is a C++ Windows desktop host targeting 64-bit Windows 10 1903+ and Windows 11, while Universe Widgets is MIT-licensed original software targeting `x86`, `x64`, and `ARM64`.
- **Decision**: Implement an independent managed Rainmeter 5.0.3 compatibility engine inside `UniverseWidgets.Rainmeter` (INI/INC parser, variables, math parser, built-in measures, 12 meters including `SVG` and `TextEdit`, bangs, MoonSharp Lua scripting, PE-checked DLL plugin host), and provide an isolated out-of-process `UpstreamRainmeterProcessHost` bridging via `WM_COPYDATA` to an installed upstream `Rainmeter.exe` when the user chooses native upstream execution.
- **Consequences**: Avoids mixing GPLv2 C++ source into the MIT-licensed codebase while preserving upstream attribution and offering broad native compatibility across all three CPU architectures.

## ADR-003: Cross-Architecture Lua Runtime (MoonSharp)

- **Context**: Native LuaJIT binaries carry distinct ABI/architecture builds and complicate pure `ARM64` compilation and instruction-budget sandboxing.
- **Decision**: Use MoonSharp (`MIT`, pure managed .NET) for built-in Lua script execution with instruction limits and SHA-256 script approval, while clearly documenting LuaJIT-specific C FFI extensions as `PartiallySupported` / `Unsupported` unless executed via the isolated upstream `Rainmeter.exe` host.

## ADR-004: Strict Binary RMSKIN Format Validation

- **Context**: Rainmeter `.rmskin` files append a 16-byte `PackageFooter` (`Int64 zipSize`, `byte flags`, 7-byte ASCII `"RMSKIN\0"`) immediately after the ZIP stream.
- **Decision**: Validate exact footer length, signature, `zipSize == totalLength - 16`, and presence of `RMSKIN.ini` (`[rmskin]`) inside the bounded ZIP slice. Renamed `.zip` files lacking the footer are rejected explicitly.

## ADR-005: Per-User Native Setup and Clean Uninstaller

- **Context**: Requiring administrator elevation for a desktop customization utility increases risk and blocks standard accounts.
- **Decision**: Build native WPF `UniverseWidgets-Setup-<rid>.exe` and `UniverseWidgets-Uninstall.exe` using `asInvoker`, defaulting to `%LOCALAPPDATA%\Programs\CatsBlock\UniverseWidgets`, registering under `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\CatsBlock.UniverseWidgets`, and validating every extracted file via SHA-256 manifest.

## ADR-006: English PDH Counter Names

- **Context**: Localized Windows installations (such as `pt-BR`) rename PDH counter paths, breaking hardcoded English counter lookups.
- **Decision**: Bind performance counters with `PdhAddEnglishCounterW` so disk and GPU queries behave identically regardless of Windows display language.

## ADR-007: External Open-Meteo Weather Integration

- **Context**: Weather widgets need legitimate, verifiable forecasts without requiring users to register proprietary API keys before first run.
- **Decision**: Integrate Open-Meteo geocoding and forecast HTTPS endpoints with disk caching in `%LOCALAPPDATA%\CatsBlock\UniverseWidgets\cache\weather\` and explicit offline cache status reporting.

## ADR-008: Strict Security Approval for Imported Content

- **Context**: Community Rainmeter skins can embed Lua scripts, `RunCommand` shell invocations, `WebParser` network fetches, and native DLL plugins.
- **Decision**: Never execute scripts, commands, or DLL plugins from newly imported packages automatically. Scan contents before installation, store SHA-256 approvals per item, expose revocation in Diagnostics, and state clearly that native DLL plugins run unsandboxed in-process once approved.
