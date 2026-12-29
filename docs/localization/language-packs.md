# External Language Packs

Universe Widgets loads UTF-8 JSON language packs conforming to `config/schemas/language-pack.schema.json`.

Built-in packs:
- `locales/en-US/strings.json` (English, United States)
- `locales/pt-BR/strings.json` (Portuguese, Brazil)

Community packs can be dropped into `%APPDATA%\CatsBlock\UniverseWidgets\locales\<culture>\strings.json` without rebuilding the app. Missing keys fall back to `en-US`, and `"isRightToLeft": true` enables RTL `FlowDirection` automatically.
