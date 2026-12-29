# Dependencies Inventory

All NuGet dependencies are managed centrally in `Directory.Packages.props`. Every package supports Windows `net8.0` across `win-x86`, `win-x64`, and `win-arm64`.

| Package | Version | License | Purpose | Native Binary Requirements |
| :--- | :--- | :--- | :--- | :--- |
| `CommunityToolkit.Mvvm` | `8.3.2` | MIT | Source-generated observable properties and relay commands without reflection overhead | Pure managed |
| `SharpCompress` | `0.50.12` | MIT | Safe inspection and extraction of `.zip`, `.rar`, and `.7z` skin archives | Pure managed |
| `MoonSharp` | `2.0.0` | BSD-3-Clause | Embedded Lua scripting engine for Rainmeter `Script` measures with instruction quotas | Pure managed |
| `System.Diagnostics.PerformanceCounter` | `8.0.1` | MIT | Windows performance counter fallback access | Windows OS built-in |
| `System.Management` | `8.0.0` | MIT | Optional WMI thermal/hardware fallback queries when supported by system firmware | Windows OS built-in |
| `Microsoft.NET.Test.Sdk` | `17.11.1` | MIT | Test host runner (test projects only) | Test only |
| `xunit` | `2.9.2` | Apache-2.0 | Unit and integration test framework (test projects only) | Test only |
| `xunit.runner.visualstudio` | `2.8.2` | Apache-2.0 | xUnit adapter for `dotnet test` (test projects only) | Test only |
| `coverlet.collector` | `6.0.2` | MIT | Code coverage collector (test projects only) | Test only |

## External Runtime Services

- **Open-Meteo Geocoding and Forecast API**: HTTPS JSON endpoints (`geocoding-api.open-meteo.com`, `api.open-meteo.com`). No embedded API key. Respects user privacy/offline mode and caches responses locally.

## OS Native Libraries Referenced via P/Invoke / COM

- `shell32.dll` (`SHGetFileInfoW`, `SHGetStockIconInfo`, `Shell_NotifyIconW`)
- `user32.dll` (`DestroyIcon`, `SetWindowPos`, `GetWindowLongW`, `SetWindowLongW`, `FindWindowW`, `SendMessageW`, `SendInput`, `SystemParametersInfoW`)
- `kernel32.dll` (`GetSystemTimes`, `GlobalMemoryStatusEx`, `GetTickCount64`, `GetSystemPowerStatus`, `OpenFileMappingW`)
- `pdh.dll` (`PdhOpenQueryW`, `PdhAddEnglishCounterW`, `PdhCollectQueryData`, `PdhGetFormattedCounterValue`, `PdhCloseQuery`)
- `dxgi.dll` (`CreateDXGIFactory1` for genuine GPU adapter enumeration and dedicated VRAM)
- `wlanapi.dll` (`WlanOpenHandle`, `WlanEnumInterfaces`, `WlanQueryInterface`, `WlanFreeMemory`, `WlanCloseHandle`)
- `powrprof.dll` (`CallNtPowerInformation` for CPU frequency when exposed)
- `ole32.dll` (CoreAudio `MMDeviceEnumerator` and Shell `IShellLinkW` shortcut creation)
