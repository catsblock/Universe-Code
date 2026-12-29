# Installation

## Setup Executable (Recommended)

Run the binary matching your CPU architecture from GitHub Releases:

- `UniverseWidgets-Setup-win-x64.exe` (64-bit Intel/AMD)
- `UniverseWidgets-Setup-win-arm64.exe` (Windows on ARM64)
- `UniverseWidgets-Setup-win-x86.exe` (32-bit x86)

Installation runs per-user under `%LOCALAPPDATA%\Programs\CatsBlock\UniverseWidgets` without administrator privileges. The option `Start Universe Widgets when I sign in to Windows (Recommended)` is enabled by default and can be toggled later in Settings. Every extracted file is verified against `payload.manifest.json` using SHA-256.

## Silent Installation

```powershell
UniverseWidgets-Setup-win-x64.exe --silent --dir "C:\Path\To\Install" [--no-shortcuts] [--no-registry] [--no-startup]
```

## Portable Mode

Extract `UniverseWidgets-Portable-<rid>.zip` to any writable folder. Because `portable.mode` is present beside `UniverseWidgets.exe`, settings, layouts, skins, and caches are stored in a sibling `Data\` folder.

## Verifying Checksums and Signatures

Compare the downloaded file hash against `SHA256SUMS.txt` from the GitHub Release:

```powershell
Get-FileHash .\UniverseWidgets-Setup-win-x64.exe -Algorithm SHA256
```

For releases explicitly labeled as signed (see [CODE_SIGNING_POLICY.md](CODE_SIGNING_POLICY.md)), verify the Authenticode signature:

```powershell
Get-AuthenticodeSignature .\UniverseWidgets-Setup-win-x64.exe | Format-List Status, StatusMessage, SignerCertificate, TimeStamperCertificate
```

Unsigned builds are labeled as unsigned on the release page until SignPath Foundation approval and signing credentials are configured.

## Uninstallation

Use Windows **Settings > Apps > Installed apps**, **Control Panel > Programs and Features**, or run `UniverseWidgets-Uninstall.exe` directly. The uninstaller closes running background instances gracefully, removes application binaries, subdirectories, shortcuts, startup entries, uninstall registration, and temporary extraction files, and schedules post-exit cleanup for the uninstaller binary itself.

User settings, layouts, and installed skins in `%APPDATA%\CatsBlock\UniverseWidgets` are preserved by default unless you check the removal option or pass `--remove-data`.

```powershell
UniverseWidgets-Uninstall.exe --silent --dir "C:\Path\To\Install" [--remove-data] [--no-shortcuts] [--no-registry]
```

Exit codes: `0` success, `1` fatal error/cancelled, `2` invalid or unsafe install directory, `3` failed to stop running processes, `4` incomplete removal (details written to `%TEMP%\UniverseWidgets-Uninstall-Error.log`).
