# Rainmeter 5.0.3 Compatibility Matrix

Reference: **Rainmeter 5.0.3 (revision 5430)**.

| Category | Feature | Classification | Notes |
| :--- | :--- | :--- | :--- |
| Configuration | INI and `@Include` / `@Include2..N` | Fully supported | Recursive UTF-16/UTF-8/ANSI parser with cycle protection |
| Configuration | `@Resources` and `#@#` | Fully supported | Automatic ancestor `@Resources` resolution |
| Configuration | `MeterStyle`, `@Inherit`, `Group` | Fully supported | Pipe-delimited styles and inheritance |
| Configuration | Variables, dynamic/section variables | Fully supported | Iterative substitution and built-in constants |
| Expressions | Math formulas and ternary operators | Fully supported | Arithmetic, bitwise, logical, trig, rounding, clamping |
| Expressions | `IfCondition` / `IfMatch` actions | Fully supported | Numeric and regex triggers |
| Measures | `Time`, `Calc`, `String`, `Loop`, `Quote` | Fully supported | Native managed implementations |
| Measures | `CPU`, `AdvancedCPU`, `Memory`, `FreeDiskSpace`, `Net`, `Uptime`, `Power` | Fully supported | Shared hardware coordinator |
| Measures | `SysInfo`, `Registry`, `FolderInfo`, `FileView`, `Process`, `WiFiStatus`, `CoreTemp` | Partially supported | Sensor/firmware availability depends on host hardware |
| Measures | `WebParser` (HTTP/HTTPS, Regex, JsonPath) | Fully supported | Gated by network access policy |
| Measures | `RunCommand` | Fully supported | Requires explicit user approval before launch |
| Measures | `Script` (Lua) | Partially supported | MoonSharp runtime with UTF-8 helpers; LuaJIT C FFI requires upstream host |
| Measures | `Plugin` (Native DLL) | Partially supported | PE architecture check plus explicit unsandboxed approval |
| Measures | `ActionTimer`, `Audio`, `AudioLevel`, `DragDrop`, `InputText`, `MediaKey`, `Mouse`, `NowPlaying`, `PerfMon`, `Ping`, `RecycleManager`, `ResMon`, `UsageMonitor`, `WindowMessage` | Partially supported | Safely recognized; full native behavior available via upstream host bridge |
| Meters | `String`, `Bar`, `Image`, `Shape`, `Button`, `Histogram`, `Line`, `Roundline` | Fully supported | WPF vector/control rendering |
| Meters | `SVG` (Rainmeter 5.0) | Partially supported | Vector `path`/`rect`/`circle`/`line` geometry parser |
| Meters | `TextEdit` (Rainmeter 5.0) | Partially supported | Editable desktop `TextBox` with change/enter actions |
| Meters | `Bitmap`, `Rotator` | Partially supported | Image rendering supported; sprite slicing pending |
| Commands | Bangs (`!SetVariable`, `!SetOption`, `!WriteKeyValue`, `!ShowMeter`, `!HideMeter`, `!Refresh`, `!Log`) | Fully supported | Chained bracket parser and executor |
| Rainmeter 5.0 | Per-skin Zoom, High-DPI, Dark/Light/Auto Theme, Auto-refresh, Hidden-skin optimization | Fully supported | Native desktop host behavior |
| Packaging | RMSKIN binary footer validation and packaging | Fully supported | Rejects renamed ZIP files lacking 16-byte `RMSKIN\0` footer |
| Upstream Bridge | Out-of-process `Rainmeter.exe` `WM_COPYDATA` | Fully supported | Targets `DummyRainWClass` without linking GPLv2 C++ code |
