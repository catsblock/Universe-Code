# Repository Map

```text
Universe-Code/
├── src/
│   ├── UniverseWidgets.Core/           # Domain models, contracts, interfaces, security policy types
│   ├── UniverseWidgets.Platform/       # PE architecture inspector, runtime & OS detection
│   ├── UniverseWidgets.Application/    # App services, validation, localization, backup orchestration
│   ├── UniverseWidgets.Infrastructure/ # Atomic config store, rolling logger, Open-Meteo weather client
│   ├── UniverseWidgets.Windows/        # Shell icons, tray icon, startup, IPC, DXGI/PDH/WLAN/CoreAudio
│   ├── UniverseWidgets.WidgetEngine/   # Desktop widget host, state overlays, 17 built-in widgets
│   ├── UniverseWidgets.Rainmeter/      # INI parser, math, measures, meters, bangs, Lua, plugin & bridge
│   ├── UniverseWidgets.SkinManager/    # RMSKIN format, safe archive import, Explorer, Packager, Layouts
│   └── UniverseWidgets.App/            # Main WPF application shell, views, viewmodels, themes, resources
├── tests/
│   ├── Architecture/                   # Project graph, central packages, config schemas, PE parser tests
│   ├── Unit/                           # Config migration, recovery, ring buffer, weather, security tests
│   ├── Localization/                   # Locale parity, RTL/plural rules, XAML & anti-slop hygiene tests
│   ├── Hardware/                       # Live telemetry provider & honest-null contract tests
│   ├── WidgetEngine/                   # State machine, fault isolation, clamping, 17 widget VM tests
│   ├── RainmeterCompatibility/         # INI, math, measures, meters, bangs, Lua, plugin, matrix tests
│   ├── SkinPackaging/                  # RMSKIN binary footer, renamed ZIP rejection, zip-slip, packager tests
│   └── Integration/                    # Backup/restore, layouts, Safe Start, silent setup/uninstall tests
├── installer/
│   ├── UniverseWidgets.Installer/      # Native matte-black Setup executable (interactive + --silent)
│   └── UniverseWidgets.Uninstaller/    # Native clean uninstaller (preserves user data by default)
├── config/
│   ├── defaults/                       # Version-controlled default JSON configs (schemaVersion 1)
│   ├── schemas/                        # JSON Schemas matching each settings, layout, and locale file
│   ├── examples/                       # Example layout and skin configuration presets
│   └── build/                          # Build metadata and runtime identifier configuration
├── locales/
│   ├── en-US/                          # Complete English language pack
│   ├── pt-BR/                          # Complete Brazilian Portuguese language pack
│   └── additional-language-packs/      # Drop-in guide and starter es-ES template pack
├── third_party/
│   ├── licenses/                       # Upstream license notices (including RAINMETER-GPLv2.txt)
│   └── rainmeter/                      # Upstream Rainmeter 5.0.3 integration notes and boundaries
├── docs/
│   ├── architecture/                   # Architecture, repository map, ADRs, dependencies, compatibility plan
│   ├── development/                    # Workflow, coding standards, Anti-Slop Delivery Gate report
│   ├── compatibility/                  # Detailed Rainmeter 5.0.3 compatibility matrix reference
│   ├── installation/                   # Setup, portable mode, silent install, and uninstall docs
│   ├── localization/                   # External language pack specification
│   ├── security/                       # Archive, script, RunCommand, and native plugin security model
│   └── user-guide/                     # End-user widget, skin, layout, and diagnostics manual
├── scripts/
│   ├── validation/                     # PE architecture validator and Anti-Slop hygiene script
│   ├── release/                        # Multi-RID staging, manifest hashing, Setup & Portable builder
│   └── maintenance/                    # Cleanup and local diagnostic helpers
├── .github/workflows/                  # 10 minimal-permission CI, test, build, packaging, release workflows
├── DESIGN.md                           # Visual identity, contrast-verified tokens, Anti-Slop dials
├── Directory.Build.props               # Shared compiler, nullability, assembly, and versioning props
├── Directory.Packages.props            # Centralized NuGet package versions
└── UniverseCode.sln                    # Complete .NET 8 solution
```
