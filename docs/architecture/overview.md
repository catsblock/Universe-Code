# Architecture Overview

Universe Widgets By CatsBlock is a native Windows desktop customization application built on .NET 8 and WPF with targeted Win32/COM interoperability. It runs as a single desktop process that hosts an independent widget engine, a Rainmeter 5.0.3-compatible skin engine, a Windows Shell-integrated Skin Explorer, and an optional out-of-process bridge to an installed upstream Rainmeter executable.

## Layer Responsibilities

1. **UniverseWidgets.Core (`net8.0`)**: Domain models, value types, interfaces, configuration contracts, enums, and diagnostics abstractions. Zero UI or Windows SDK dependencies.
2. **UniverseWidgets.Platform (`net8.0`)**: Runtime detection, Windows version inspection, PE binary header machine inspection (`x86`, `x64`, `ARM64`, `ARM64EC`), and architecture compatibility helpers.
3. **UniverseWidgets.Application (`net8.0`)**: Orchestration services, configuration validation/migration rules, layout serialization logic, security approval policies, and localization manager.
4. **UniverseWidgets.Infrastructure (`net8.0`)**: Atomic JSON persistence (`%APPDATA%\CatsBlock\UniverseWidgets`), cache management (`%LOCALAPPDATA%\CatsBlock\UniverseWidgets`), Open-Meteo HTTPS weather provider with disk caching, structured rolling file logging, and shared hardware snapshot coordination.
5. **UniverseWidgets.Windows (`net8.0-windows`)**: Win32 P/Invoke and COM adapters for Windows Shell icons (`SHGetFileInfoW`, `SHGetStockIconInfo`), notification-area icon (`Shell_NotifyIconW`), single-instance IPC, per-user startup (`HKCU\...\Run`), multi-monitor bounds, CoreAudio endpoint volume, DXGI adapter enumeration, PDH English counters, WLAN signal quality, and wallpaper APIs.
6. **UniverseWidgets.WidgetEngine (`net8.0-windows`)**: Frameless multi-monitor DPI-aware desktop widget host windows, Z-order/click-through/lock management, fault isolation barriers, vector loading/error/unavailable state overlays, and 17 built-in data-driven widgets.
7. **UniverseWidgets.Rainmeter (`net8.0-windows`)**: Rainmeter 5.0.3 INI/INC parser, variable/substitution engine, math parser, conditional actions, built-in measures, 12 meter renderers (including `Shape`, `SVG`, and `TextEdit`), bang command processor, MoonSharp Lua scripting runtime with UTF-8 helpers, native PE-checked DLL plugin host, Game Mode watcher, and out-of-process upstream `Rainmeter.exe` `WM_COPYDATA` bridge.
8. **UniverseWidgets.SkinManager (`net8.0-windows`)**: Strict binary `.rmskin` validator/installer/packager, secure ZIP/RAR/7Z/folder archive extraction with path-traversal protection, pre-install security scanner, dependency analyzer, Skin Explorer tree model, and Layout manager.
9. **UniverseWidgets.App (`net8.0-windows`, `WinExe`)**: Main desktop shell, 7 navigation workspaces, 22 Settings sections, system tray integration, background operation lifecycle, and Safe Start mode.
10. **installer/UniverseWidgets.Installer & UniverseWidgets.Uninstaller (`net8.0-windows`, `WinExe`)**: Native matte-black per-user setup and clean uninstaller supporting both interactive WPF wizard and headless `--silent` validation mode.

## Dependency Direction

```text
Core <- Platform <- Application <- Infrastructure
                        ^                 ^
                        |                 |
                     Windows <------------+
                     ^  ^  ^
                     |  |  |
   WidgetEngine -----+  |  +----- SkinManager
   Rainmeter -----------+                ^
        ^                                |
        +-------------- App -------------+
```

Every dependency points inward toward `Core`. Circular project references are forbidden and verified automatically by `tests/Architecture`.

## Runtime Data Flow

- **Shared Hardware Polling**: A single `HardwareMonitoringCoordinator` polls CPU, Memory, Disk, GPU, Network, Battery, and Uptime counters at the configured interval and broadcasts immutable snapshots to widgets, Rainmeter measures, and the Monitoring workspace. Hidden or paused consumers throttle polling automatically.
- **Fault Isolation**: Widget tick/render calls, Rainmeter measure updates, Lua scripts, and native plugin invocations run inside explicit exception boundaries so one faulty skin or widget transitions to an isolated `Error` state without crashing the host process.
- **Atomic Configuration**: Settings save to a sibling temporary file and replace the target atomically, preserving timestamped backups in `%APPDATA%\CatsBlock\UniverseWidgets\backups\` and validating schemas on load and save.
