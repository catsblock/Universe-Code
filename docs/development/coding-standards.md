# Coding Standards

## C# and .NET

- Target C# 12 with `Nullable` enabled and `ImplicitUsings` enabled via `Directory.Build.props`.
- Keep classes focused on one responsibility; separate WPF views, MVVM viewmodels, orchestration services, Windows interop, and persistence.
- Use `CommunityToolkit.Mvvm` source generators (`[ObservableProperty]`, `[RelayCommand]`) to avoid boilerplate and reflection overhead.
- Use `async`/`await` for I/O and network operations; never block the WPF dispatcher thread on filesystem, archive, or HTTP calls.
- Always release Win32 handles (`DestroyIcon`, `PdhCloseQuery`, `WlanCloseHandle`, `Marshal.ReleaseComObject`) deterministically inside `finally` blocks or `IDisposable`.
- Freeze WPF `ImageSource` and `Geometry` instances shared across threads or cached in memory.

## Localization and Copy

- Never hardcode user-visible strings in XAML or ViewModels; place keys in `locales/en-US/strings.json` and `locales/pt-BR/strings.json` and resolve them through `LocalizationService` / `{loc:Str Key}`.
- Use plain, direct technical English without emojis, em dashes, or marketing buzzwords.

## Comments (Anti-Slop Code Hygiene)

- Write comments only to explain non-obvious constraints, Win32 ABI details, security rules, or architectural trade-offs.
- Avoid decorative separator banners, line-by-line narration, changelog comments, empty labels, and vague TODOs.
- Keep comments concise (one line, or two when the second carries a separate fact).
