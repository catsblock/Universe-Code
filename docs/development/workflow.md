# Development Workflow

## Source of Truth

GitHub (`catsblock/Universe-Code`) is the single source of truth for repository state. All commits, branches, tags, and releases are performed directly through authenticated GitHub REST / Git Database API calls. Official binaries are compiled, verified, and published exclusively by GitHub Actions runners.

## Build and Verification Stages

1. Make cohesive edits grouped by subsystem.
2. Verify compilation and tests locally using the .NET 8 SDK (`dotnet build UniverseCode.sln -c Release` and `dotnet test UniverseCode.sln -c Release --no-build`).
3. Run `scripts/validation/verify-antislop-hygiene.ps1` to verify zero emojis, zero em dashes in UI/locale/docs, zero secret patterns, and clean code comments.
4. Commit coherent milestones to `main` via Git Database tree operations without force-pushing.
5. Wait for GitHub Actions CI, test suites, `x86`, `x64`, `ARM64`, installer, and portable workflows to finish and verify actual job logs and exit states.
6. Tag intentional releases (`v1.0.0`, etc.) so `release.yml` builds and publishes all six binaries plus `SHA256SUMS.txt`.

## Secret Hygiene

Never place personal access tokens, API keys, or private certificates inside source files, workflow YAML, test fixtures, logs, or release artifacts. GitHub Actions uses only built-in `GITHUB_TOKEN` with minimal per-workflow permissions (`contents: read` by default, `contents: write` strictly on the release publishing job).
