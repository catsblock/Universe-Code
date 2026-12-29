# Security Policy

## Reporting a Vulnerability

Report security issues privately through GitHub Security Advisories on `catsblock/Universe-Code`. Include reproduction steps, affected version, and architecture (`x86`, `x64`, or `ARM64`).

## Implemented Protections

- **Archive Extraction Safety**: Every `.rmskin`, `.zip`, `.rar`, and `.7z` entry is canonicalized with `Path.GetFullPath` and verified to stay within the target directory. Rooted paths, drive specifiers, `..` traversal, and oversized archives are rejected.
- **Strict RMSKIN Validation**: Renamed `.zip` archives lacking the exact 16-byte `RMSKIN\0` footer and `RMSKIN.ini` `[rmskin]` section are rejected.
- **Pre-Install Inspection**: Imported packages are scanned for `.lua` scripts, `.dll`/`.exe` binaries, `RunCommand` measures, and `WebParser` URLs before execution.
- **Explicit Approval Gates**: Lua scripts, `RunCommand` invocations, and native DLL plugins require explicit user approval tied to SHA-256 digests. Approvals can be revoked at any time in Diagnostics.
- **Native DLL Disclaimer**: Native Rainmeter DLL plugins run **in-process and are not sandboxed**. Only approve DLLs from sources you trust.
- **Per-User Privileges**: Both Setup and the main application run with `asInvoker` privileges and require no administrator elevation.
- **Checksum Verification**: Setup validates every extracted file against `payload.manifest.json` SHA-256 hashes, and GitHub Releases ship `SHA256SUMS.txt`.
- **Code Signing Preparation**: Release workflows integrate with SignPath Foundation via `SignPath/github-action-submit-signing-request@v3` with manual approval and Authenticode verification. See [CODE_SIGNING_POLICY.md](CODE_SIGNING_POLICY.md) and [docs/security/signpath-setup.md](docs/security/signpath-setup.md).
