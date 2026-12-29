# Code Signing Policy

Free code signing provided by SignPath.io, certificate by SignPath Foundation

## Purpose

Code signing lets Windows and end users confirm that official release binaries of **Universe Widgets By CatsBlock** were built from the public source code in [`catsblock/Universe-Code`](https://github.com/catsblock/Universe-Code) and have not been tampered with since release.

## Certificate Provider and Publisher Identity

- **Product name**: Universe Widgets By CatsBlock
- **Company / organization metadata**: CatsBlock Corporation
- **Signing provider**: [SignPath.io](https://signpath.io/)
- **Certificate authority / program**: [SignPath Foundation](https://signpath.org/) (free Open Source code-signing certificate program)

Important distinction: If and when this project is approved by SignPath Foundation, the signing certificate is issued to **SignPath Foundation**, not to CatsBlock Corporation. Windows User Account Control, File Explorer, and Authenticode inspection will display the publisher identity recorded in the actual SignPath Foundation certificate. Application file metadata (`ProductName` and `CompanyName`) remains `Universe Widgets By CatsBlock` and `CatsBlock Corporation`.

At the time of writing, SignPath Foundation approval is **pending application and external review**. Release artifacts are labeled as signed only after their Authenticode signatures are verified by the release workflow.

## Roles and Responsibilities

| Role | GitHub Account | Responsibilities |
| --- | --- | --- |
| Author / Committer | `@catsblock` | Maintains source code, build scripts, tests, and documentation in `catsblock/Universe-Code`. |
| Reviewer | `@catsblock` (single-maintainer project) | Reviews commits, dependency updates, CI results, and release diffs before tagging a release. |
| Approver | `@catsblock` (single-maintainer project) | Manually reviews and approves each signing request in SignPath before any certificate is applied. |

Additional independent reviewers and approvers are not currently listed because `catsblock/Universe-Code` is presently maintained by a single maintainer. No fictitious team members or multi-person approvals are claimed. Multi-factor authentication (MFA) is required for both GitHub and SignPath accounts used for release management and signing approval.

## Signing and Approval Process

1. Source changes are committed to `catsblock/Universe-Code` (`main` branch).
2. Releases are triggered intentionally via a version tag (`v*`) or manual workflow dispatch on GitHub-hosted runners (`windows-latest` and `windows-11-arm`).
3. Automated tests and hygiene checks run before packaging.
4. Only binaries compiled from this repository's own source code are submitted for signing:
   - Inner project binaries: `UniverseWidgets.exe`, `UniverseWidgets-Uninstall.exe`, `UniverseWidgets.dll`, and `UniverseWidgets.*.dll`.
   - Installer executable: `UniverseWidgets-Setup-<rid>.exe` (built after inner binaries are signed so `payload.manifest.json` records the signed hashes).
5. Third-party NuGet dependencies, .NET runtime binaries, and third-party Rainmeter plugins are **not** submitted for signing with this project's certificate.
6. Every signing request uses manual approval inside SignPath. Automated unattended signing is disabled.
7. Downloaded signed artifacts are checked with `scripts/validation/verify-authenticode.ps1` (signature validity, certificate chain, timestamp, `ProductName`, `CompanyName`, and `ProductVersion`) before being published to GitHub Releases.
8. For the Setup installer, post-install verification extracts the installer in CI and verifies that installed binaries retain valid signatures and matching SHA-256 hashes.

## Privacy Policy

Universe Widgets By CatsBlock does not collect, sell, or transmit personal data by default.

- Anonymous usage telemetry is **disabled by default** (`telemetryOptIn: false`).
- All settings, layouts, skins, logs, and caches are stored locally on the user's device (`%APPDATA%\CatsBlock\UniverseWidgets\` and `%LOCALAPPDATA%\CatsBlock\UniverseWidgets\`, or a sibling `Data\` directory in portable mode).
- Optional weather requests connect directly over HTTPS to Open-Meteo only when weather networking is enabled. Users can disable weather and WebParser network access in Settings.
- This program does not transfer any information to other networked systems unless specifically requested by the user or by a user-approved skin/plugin configured by the user.

## How to Verify Downloaded Releases

1. Download the release artifact and `SHA256SUMS.txt` from [GitHub Releases](https://github.com/catsblock/Universe-Code/releases).
2. Verify the SHA-256 checksum:

```powershell
Get-FileHash .\UniverseWidgets-Setup-win-x64.exe -Algorithm SHA256
```

3. Verify the Authenticode digital signature (applies to releases labeled as signed):

```powershell
Get-AuthenticodeSignature .\UniverseWidgets-Setup-win-x64.exe | Format-List Status, StatusMessage, SignerCertificate, TimeStamperCertificate
```

4. Check file metadata matches the official release:

```powershell
(Get-Item .\UniverseWidgets-Setup-win-x64.exe).VersionInfo | Format-List ProductName, CompanyName, ProductVersion, FileVersion
```

Note on Microsoft Defender SmartScreen: A valid Authenticode signature verifies publisher identity and file integrity, but it does not guarantee immediate removal of every SmartScreen warning. SmartScreen reputation is determined independently by Microsoft.
