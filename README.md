# Universe Widgets By CatsBlock

A native Windows 10 and Windows 11 desktop customization platform by CatsBlock Corporation featuring an independent widget engine, real hardware monitoring, weather integration, Windows Shell icon support, and Rainmeter 5.0.3 compatibility.

## Key Capabilities

- **Independent Desktop Widget Engine**: 17 built-in data-driven widgets (Clock, Date, Calendar, CPU, Memory, Disk, GPU, Network, Uptime, Weather, Battery, Audio Volume, Media Controls, System Information, Custom Text, Performance Graph, Application Launcher) with multi-monitor clamping, locking, click-through, always-on-top, opacity, and isolated `Loading`/`Ready`/`Unavailable`/`Error`/`Retry` states.
- **Rainmeter 5.0.3 Compatibility**: Managed INI/INC parser, `@Include`/`#@#`, variables, `MeterStyle`/`@Inherit`, math parser, built-in measures, 12 meter renderers (including `Shape`, `SVG`, and `TextEdit`), chained bangs, MoonSharp Lua scripting with UTF-8 helpers, PE-checked native DLL plugin host, and an out-of-process upstream `Rainmeter.exe` `WM_COPYDATA` bridge.
- **Skin Management and Explorer**: Windows 11 Explorer-inspired tree with genuine `SHGetFileInfoW`/`SHGetStockIconInfo` icons, strict binary `.rmskin` validator (rejecting renamed `.zip` archives), ZIP/RAR/7Z/folder importing with path-traversal protection, pre-install script/plugin inspection, and genuine `.rmskin` packaging.
- **Background Operation and Startup**: System tray icon with full menu, single-instance IPC, per-user startup (`HKCU\...\Run`), Safe Start recovery mode, and per-user matte-black Setup/Uninstaller executables.
- **Localization**: External JSON language packs (`en-US` and `pt-BR` bundled), pluralization, RTL layout flow support, and zero hardcoded XAML UI strings.
- **Multi-Architecture Builds**: Native `win-x86`, `win-x64`, and `win-arm64` executables built and PE-header verified via GitHub Actions.

## Code Signing Policy

Free code signing provided by SignPath.io, certificate by SignPath Foundation.

See [CODE_SIGNING_POLICY.md](CODE_SIGNING_POLICY.md) for the certificate arrangement, publisher distinction, approval process, and privacy statement. When approved and configured, Windows signatures will identify **SignPath Foundation** as the certificate holder, while product metadata identifies **Universe Widgets By CatsBlock** / **CatsBlock Corporation**. Releases clearly distinguish signed and unsigned artifacts; only artifacts whose Authenticode signatures pass verification in GitHub Actions are labeled as signed.

Verify a downloaded Windows executable signature in PowerShell:

```powershell
Get-AuthenticodeSignature .\UniverseWidgets-Setup-win-x64.exe | Format-List Status, StatusMessage, SignerCertificate, TimeStamperCertificate
```

A valid signature confirms publisher identity and integrity, though Microsoft Defender SmartScreen warnings are governed independently by Microsoft reputation systems.

## Documentation

- [DESIGN.md](DESIGN.md)
- [BUILDING.md](BUILDING.md)
- [INSTALLATION.md](INSTALLATION.md)
- [COMPATIBILITY.md](COMPATIBILITY.md)
- [CODE_SIGNING_POLICY.md](CODE_SIGNING_POLICY.md)
- [SECURITY.md](SECURITY.md)
- [CONTRIBUTING.md](CONTRIBUTING.md)
- [CHANGELOG.md](CHANGELOG.md)
- [docs/architecture/overview.md](docs/architecture/overview.md)
- [docs/security/signpath-setup.md](docs/security/signpath-setup.md)

## License

Original source code is licensed under the MIT License (`LICENSE`). Upstream Rainmeter attribution and GPLv2 notice are preserved under `third_party/rainmeter/README.md` and `third_party/licenses/RAINMETER-GPLv2.txt`.
