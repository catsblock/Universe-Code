# Universe Widgets By CatsBlock: Design System

Dial: ENERGY 2 / RHYTHM 2 / MOTION 1

## Product Identity

Universe Widgets By CatsBlock is a native Windows 10/11 desktop widget host and Rainmeter-compatible skin workstation. It sits quietly beside the user's wallpaper and opens into a structured, low-noise management instrument.

If the name and mark are removed, the visual character remains identifiable through three concrete traits:
1. Matte graphite surfaces framed by crisp 1px structural hairlines instead of nested glowing cards.
2. Tabular lining numerals across all telemetry, clocks, coordinates, and memory counters so live updates never shift column widths.
3. Genuine Windows Shell file and folder icons inside the Skin Explorer paired with flat geometric vector icons for navigation and widget states.

## Design Read and Dials

- **ENERGY 2 (Restrained instrument)**: High legibility and clear focal hierarchy without saturated banners, hero gradients, or marketing flourishes.
- **RHYTHM 2 (Purpose-driven variation)**: Asymmetric master-detail workspaces tailored to each task (status strip + live tables in Overview; catalog + property inspector in Widgets; Explorer tree + list + preview in Skin Library; category rail + form grid in Settings).
- **MOTION 1 (Functional state cues only)**: Short 120-160ms opacity and hover transitions for state changes, plus a bounded vector loading rotation while data initializes. All transitions automatically disable when Windows reduced motion (`SystemParameters.ClientAreaAnimation == false`) is active.

## Color System

Both **Matte Dark** (default) and **Crisp Light** themes are implemented and selectable via Settings -> Appearance -> Theme (`Dark`, `Light`, `System`). Dark mode is the default per R-21 because a desktop widget utility should recede visually behind arbitrary wallpapers and low-glare desktop setups.

### Palette Cap (R-29)

Three neutral cores (Canvas, Pane, Control/Border) plus one restrained accent (`AccentPrimary`). Semantic status colors (`StatusReady`, `StatusWarning`, `StatusError`) are reserved strictly for live engine states and always paired with a vector glyph and text label.

### Matte Dark Tokens (Verified WCAG 2.x AA)

| Token | Hex | Paired Against | Ratio | Verdict |
| :--- | :--- | :--- | :--- | :--- |
| `SurfaceCanvas` | `#0B0C0E` | - | - | Base window plane |
| `SurfacePane` | `#121417` | - | - | Secondary workspace pane |
| `SurfaceControl` | `#1A1D22` | - | - | Inputs, buttons, rows |
| `SurfaceHover` | `#22262E` | - | - | Pointer hover state |
| `BorderHairline` | `#2A2F37` | `#121417` | Structural divider | Non-interactive separator |
| `BorderInteractive` | `#5E6775` | `#121417` | 3.23:1 | PASS (>= 3.0:1 UI boundary) |
| `BorderInteractiveControl` | `#6A7484` | `#1A1D22` | 3.58:1 | PASS (>= 3.0:1 UI boundary) |
| `TextPrimary` | `#EDEFF2` | `#0B0C0E` | 16.99:1 | PASS |
| `TextPrimary` | `#EDEFF2` | `#121417` | 16.02:1 | PASS |
| `TextSecondary` | `#A4ACB8` | `#121417` | 8.06:1 | PASS |
| `TextMuted` | `#87909E` | `#1A1D22` | 5.24:1 | PASS |
| `AccentPrimary` | `#5B9BF8` | `#121417` | 6.58:1 | PASS |
| `TextOnAccent` | `#080A0D` | `#5B9BF8` | 7.07:1 | PASS |
| `StatusReady` | `#4CC38A` | `#121417` | 8.33:1 | PASS |
| `StatusWarning` | `#E5A93B` | `#121417` | 8.85:1 | PASS |
| `StatusError` | `#F06A6A` | `#121417` | 6.13:1 | PASS |

### Crisp Light Tokens (Verified WCAG 2.x AA)

| Token | Hex | Paired Against | Ratio | Verdict |
| :--- | :--- | :--- | :--- | :--- |
| `SurfaceCanvas` | `#F4F6F8` | - | - | Base window plane |
| `SurfacePane` | `#FFFFFF` | - | - | Secondary workspace pane |
| `SurfaceControl` | `#EAECEF` | - | - | Inputs, buttons, rows |
| `SurfaceHover` | `#DFE3E8` | - | - | Pointer hover state |
| `BorderHairline` | `#D0D6DE` | `#FFFFFF` | Structural divider | Non-interactive separator |
| `BorderInteractive` | `#68707C` | `#FFFFFF` | 5.00:1 | PASS (>= 3.0:1 UI boundary) |
| `TextPrimary` | `#13161B` | `#F4F6F8` | 16.74:1 | PASS |
| `TextPrimary` | `#13161B` | `#FFFFFF` | 18.13:1 | PASS |
| `TextSecondary` | `#47505E` | `#FFFFFF` | 8.15:1 | PASS |
| `TextMuted` | `#5A6372` | `#EAECEF` | 5.12:1 | PASS |
| `AccentPrimary` | `#1B5EC2` | `#FFFFFF` | 6.13:1 | PASS |
| `TextOnAccent` | `#FFFFFF` | `#1B5EC2` | 6.13:1 | PASS |
| `StatusReady` | `#18794E` | `#FFFFFF` | 5.41:1 | PASS |
| `StatusWarning` | `#9F580A` | `#FFFFFF` | 5.42:1 | PASS |
| `StatusError` | `#C42B2B` | `#FFFFFF` | 5.63:1 | PASS |

## Typography (R-06)

- **Primary UI Font**: `Segoe UI Variable Text, Segoe UI, Yu Gothic UI, Malgun Gothic, Microsoft YaHei UI, Segoe UI Historic`. Matches Windows 10/11 native chrome and provides broad Latin, CJK, and RTL fallback coverage.
- **Numeric Discipline**: All clocks, percentages, byte rates, pixel coordinates, and PIDs use tabular lining numerals (`FontNumeralAlignment="Tabular"`).
- **Monospace Font**: `Cascadia Mono, Consolas, Courier New`. Used strictly for INI source previews, Rainmeter formulas/expressions, SHA-256 digests, and diagnostic logs, never for display headings.
- **Type Scale**:
  - Workspace Title: `20px` SemiBold
  - Section Heading: `14px` SemiBold
  - Body / Table Cell: `13px` Regular
  - Secondary Metadata / Helper: `12px` Regular
  - Compact Technical Tag: `11px` Medium (sentence or uppercase where abbreviated like `CPU`, `GPU`, `INI`, `DLL`)

## Geometry, Elevation, and Iconography

- **Border Radii (R-11)**: `6px` for panes and dialogs, `4px` for buttons and text inputs, `2px` for inline tags and progress bars. No pill-shaped universal chrome.
- **Elevation (R-12)**: Management window panes are flat with 1px `BorderHairline` separation. Drop shadows are omitted inside the workspace; only floating desktop widgets optionally render user-configured borders or subtle window separation.
- **Gradients, Glass, and Glows (R-01, R-10, R-13)**: Zero background gradients, zero glassmorphism blur across navigation chrome, zero decorative glows.
- **Icons (R-04)**:
  - Skin Explorer files, folders, expanded folders, scripts, fonts, DLLs, executables, images, and packages render real Windows Shell icons via `SHGetFileInfoW` and `SHGetStockIconInfo`.
  - Application navigation, widget states, and toolbar controls use compact single-weight vector `PathGeometry` icons matching native Windows desktop conventions.
  - Zero emojis anywhere in UI, locale files, logs, or installer.

## Purpose-Gate Decisions (R-31)

- **Left vertical navigation rail (212px)**: Seven primary destinations match the desktop tool's core workflows without deep nested submenus; each item has a real icon, label, active indicator bar, and keyboard shortcut (`Ctrl+1` to `Ctrl+7`).
- **Top runtime status bar (36px)**: Displays only real live facts (active layout name, monitoring state, Game Mode state, and process working-set memory in MB).
- **Per-widget state overlays**: Loading, Ready, Unavailable, Error, and Retry states prevent silent blank windows or fabricated sensor values when hardware telemetry or network access is absent.
- **Accent usage**: `AccentPrimary` appears strictly on primary commit actions, the active navigation indicator, keyboard focus rings, and selected list rows.

## Copywriting Rules

- Zero em dashes anywhere in UI text, locale JSONs, installer screens, or documentation (R-02).
- Use direct verb-object labels: `Add Widget`, `Import Skin Package`, `Save Current Layout`, `Create RMSKIN Package`, `Pause Monitoring`, `Retry` (R-15).
- Avoid buzzwords such as "seamless", "revolutionary", "cutting-edge", or "powered by" (R-16).
- All user-visible strings live in `locales/<culture>/strings.json` and support RTL flow direction and pluralization.

## Keyboard and Accessibility (R-32, R-39)

- Full keyboard traversal (`Tab`, `Shift+Tab`, `Enter`, `Space`, `Escape` on dialogs and popups).
- Visible 2px `AccentPrimary` focus ring on interactive controls in both Dark and Light themes.
- Every icon-only button carries `AutomationProperties.Name` and a tooltip.
- Every enabled clickable control uses `Cursor="Hand"` and distinct hover, pressed, and disabled states.
- Disabled or unsupported metrics render explicit text (`Unavailable`) paired with an icon, never color alone.
