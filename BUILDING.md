# Building Universe Widgets

## Prerequisites

- Windows 10 or Windows 11
- .NET 8 SDK (`8.0.x`)

## Build and Test

```powershell
dotnet build UniverseCode.sln -c Release
dotnet test UniverseCode.sln -c Release --no-build
```

## Build Architecture Packages

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/release/build-packages.ps1 -Runtime win-x86
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/release/build-packages.ps1 -Runtime win-x64
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/release/build-packages.ps1 -Runtime win-arm64
```

Each invocation verifies the PE machine header of `UniverseWidgets.exe`, `UniverseWidgets-Uninstall.exe`, and `UniverseWidgets-Setup-<rid>.exe` against `0x014C` (x86), `0x8664` (x64), or `0xAA64` (ARM64), and writes `.sha256` checksum files alongside the Setup and Portable outputs.
