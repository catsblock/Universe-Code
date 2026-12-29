# Changelog

## 1.0.2 (2026-12-28)

- Fixed Windows uninstallation failure by adding graceful IPC `SHUTDOWN` handling and `ApplicationProcessManager.StopRunningInstances` to close background tray processes before removing files or installing upgrades.
- Rewrote `UninstallerEngine` with target directory validation, retry-based file and bottom-up directory deletion, real error logging and exit codes (`0`-`4`), deferred post-exit self-deletion for `UniverseWidgets-Uninstall.exe` and `%TEMP%\.net\UniverseWidgets-*`, cleanup of empty `CatsBlock` vendor and Start Menu directories, and optional `--remove-data` support (preserving `%APPDATA%\CatsBlock\UniverseWidgets` by default).
- Fixed Windows application registration (`HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\CatsBlock.UniverseWidgets`) with `DisplayIcon` `,0` index, `--dir` in `UninstallString`/`QuietUninstallString`, `InstallDate`, `VersionMajor`/`VersionMinor`, `URLInfoAbout`, and manifest-backed `DisplayVersion`.
- Fixed GUI uninstaller ignoring `--dir` and deferred registry key removal until after file deletion succeeds.

## 1.0.1 (2026-12-28)

- Fixed Windows startup crash (`EntryPointNotFoundException: Unable to find an entry point named 'ExtractIconW' in DLL 'user32.dll'`) by moving `ExtractIconW` to `shell32.dll`, guarding handle extraction with a fallback system icon, and adding `TaskbarCreated` tray recovery.
- Hardened startup diagnostics with global exception handlers (`DispatcherUnhandledException`, `AppDomain.CurrentDomain.UnhandledException`, `TaskScheduler.UnobservedTaskException`), startup milestone logging, isolated tray initialization, and fatal error reporting to `%APPDATA%\CatsBlock\UniverseWidgets\logs\startup-errors.log`.
- Added embedded multi-size `universe-widgets.ico` application icon for App, Setup, and Uninstaller, and switched theme switching to explicit `pack://application:,,,` URIs.
- Fixed `MainWindow` navigation binding by adding `CurrentSectionIndex` to `MainViewModel` and setting `WorkingDirectory` when launching from Setup and reading `DisplayVersion` dynamically in `InstallerEngine`.
- Redesigned the `MainWindow` title bar with `WindowChrome`, vector icon mark, telemetry divider, and minimalist Windows 11-inspired caption controls (minimize, state-aware maximize/restore, restrained close hover) with DWM dark mode and rounded corners support.
- Added SignPath Foundation code-signing preparation: `CODE_SIGNING_POLICY.md`, XML artifact configurations under `config/signpath/`, `docs/security/signpath-setup.md`, `scripts/validation/verify-authenticode.ps1`, two-stage `build-packages.ps1`, and `.github/workflows/signpath-release.yml` (publishes honestly labeled unsigned artifacts until SignPath Foundation approval and credentials are configured).

## 1.0.0 (2026-12-28)

- Initial release of Universe Widgets By CatsBlock (`catsblock/Universe-Code`).
- Modular .NET 8 / WPF desktop platform targeting Windows 10 and Windows 11 across `x86`, `x64`, and `ARM64`.
- Independent widget engine with 17 data-driven widgets and isolated `Loading`/`Ready`/`Unavailable`/`Error`/`Retry` states.
- Shared hardware monitoring coordinator (CPU, Memory, Disk, GPU, Network, Wi-Fi, Battery, Uptime, CoreAudio) with honest unavailable reporting.
- Open-Meteo HTTPS weather provider with disk caching and offline status.
- Rainmeter 5.0.3 compatibility engine (INI/INC parser, variables, math parser, measures, 12 meters including `SVG` and `TextEdit`, bangs, MoonSharp Lua with UTF-8 helpers, PE-checked DLL plugin host, and out-of-process upstream `WM_COPYDATA` bridge).
- Genuine binary `.rmskin` validator, secure archive/folder importer, Windows Shell icon Skin Explorer, `.rmskin` Packager, and Layout Manager.
- Complete `en-US` and `pt-BR` external JSON language packs with pluralization and RTL flow support.
- Per-user matte-black Setup installer, clean uninstaller, and 10 GitHub Actions workflows.
