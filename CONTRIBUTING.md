# Contributing

1. Read `docs/development/coding-standards.md`, `DESIGN.md`, and `docs/architecture/overview.md` before submitting changes.
2. Keep UI, business logic, Windows interop, hardware monitoring, persistence, and Rainmeter compatibility separated in their respective projects.
3. Add localized strings to both `locales/en-US/strings.json` and `locales/pt-BR/strings.json` instead of hardcoding UI text.
4. Run `dotnet test UniverseCode.sln -c Release` and `scripts/validation/verify-antislop-hygiene.ps1` before opening a pull request.
5. Never commit credentials, build outputs (`bin/`, `obj/`), or unverified compatibility claims.
