# Compatibility Reference

See root [COMPATIBILITY.md](../../COMPATIBILITY.md) for the live Rainmeter 5.0.3 feature matrix and [compatibility-plan.md](../architecture/compatibility-plan.md) for architecture boundaries.

- Managed engine works on Windows 10 and Windows 11 across `x86`, `x64`, and `ARM64`.
- Upstream `Rainmeter.exe` 5.0.3 bridge targets 64-bit Windows 10 (1903+) and Windows 11 via `DummyRainWClass` `WM_COPYDATA`.
- Legacy 32-bit upstream hosts use the Rainmeter 4.5.x line.
