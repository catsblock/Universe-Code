# SignPath Foundation Setup Guide

This document describes the external account and repository configuration required to enable verified Authenticode signing in `.github/workflows/signpath-release.yml`.

## 1. Eligibility Summary

Based on the repository state and [SignPath Foundation Terms](https://signpath.org/terms):

| Requirement | Current Status | Notes |
| --- | --- | --- |
| OSI-approved Open Source license | Met | MIT License (`LICENSE`). |
| Public repository | Met | `https://github.com/catsblock/Universe-Code` |
| Actively maintained and released | Met | Initial public release `v1.0.0` published with multi-architecture artifacts. |
| No malware or unwanted software | Met | Per-user `asInvoker` setup; zero bundled software. |
| Builds from own source on trusted CI | Met | GitHub-hosted runners (`windows-latest`, `windows-11-arm`). |
| No proprietary/GPLv2 binaries signed | Met | Only `UniverseWidgets*` project binaries are staged for signing; zero upstream Rainmeter C++ binaries are linked or signed. |
| Code signing policy published | Met | `CODE_SIGNING_POLICY.md` includes the required SignPath Foundation statement and privacy policy. |
| MFA on GitHub and SignPath | Manual action | Enable MFA on the maintainer GitHub and SignPath accounts. |
| Authors, Reviewers, Approvers roles | Manual action | Currently single maintainer (`@catsblock`); document any additional trusted maintainers once added. |
| Manual approval per signing request | Manual action | Configure the SignPath signing policy to require manual approval (never auto-approve). |
| Foundation application approval | Pending | Apply at `https://signpath.org/` and wait for SignPath Foundation review. |

## 2. SignPath Account Configuration

After SignPath Foundation approves the project:

1. Install the **SignPath GitHub App** on `catsblock/Universe-Code`.
2. Create a project in SignPath matching the repository (for example, slug `universe-widgets`).
3. Create a signing policy configured for **manual approval** by designated Approvers.
4. Upload the two artifact configurations from this repository:
   - `config/signpath/artifact-configuration-inner.xml` (for `signpath-inner-<rid>.zip`)
   - `config/signpath/artifact-configuration-installer.xml` (for `signpath-setup-<rid>.zip`)
5. Create a dedicated CI API token scoped to the project's signing policy.

## 3. GitHub Repository Secrets and Variables

Configure these in **Settings > Secrets and variables > Actions** on `catsblock/Universe-Code`:

### Secrets

| Name | Description |
| --- | --- |
| `SIGNPATH_API_TOKEN` | SignPath API token authorized to submit signing requests for this project. |

### Variables

| Name | Description |
| --- | --- |
| `SIGNPATH_ORGANIZATION_ID` | Organization UUID from SignPath. When empty, `signpath-release.yml` builds and publishes honestly labeled **unsigned** artifacts. |
| `SIGNPATH_PROJECT_SLUG` | Project slug created in SignPath. |
| `SIGNPATH_SIGNING_POLICY_SLUG` | Signing policy slug requiring manual approval. |
| `SIGNPATH_INNER_ARTIFACT_CONFIG_SLUG` | Artifact configuration slug uploaded from `artifact-configuration-inner.xml`. |
| `SIGNPATH_INSTALLER_ARTIFACT_CONFIG_SLUG` | Artifact configuration slug uploaded from `artifact-configuration-installer.xml`. |

Do not commit API tokens, organization IDs obtained privately, or certificates to the repository.

## 4. Two-Stage Signing Flow

When `SIGNPATH_ORGANIZATION_ID` is configured:

1. **Stage 1 (Inner binaries)**: `build-packages.ps1 -Mode StageInner` publishes `UniverseWidgets.App` and `UniverseWidgets.Uninstaller` and packages only project-owned PE files into `signpath-inner-<rid>.zip`.
2. SignPath signs `signpath-inner-<rid>.zip` after manual approval.
3. **Stage 2 (Package & Installer)**: Signed inner binaries are verified with `verify-authenticode.ps1 -RequireValidSignature`, merged back into `stage-<rid>/`, hashed into `payload.manifest.json`, packaged into `UniverseWidgets-Portable-<rid>.zip`, and embedded into `UniverseWidgets-Setup-<rid>.exe`.
4. `signpath-setup-<rid>.zip` is submitted to SignPath for manual approval and signing.
5. Signed Setup and Portable artifacts are verified (including a silent test install in CI to confirm installed files retain valid signatures) and published to the GitHub Release.
