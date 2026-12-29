# Additional Language Packs

Universe Widgets loads external UTF-8 JSON language packs automatically from:

1. `<AppDirectory>\locales\<culture>\*.json`
2. `%APPDATA%\CatsBlock\UniverseWidgets\locales\<culture>\*.json`

Each pack must match `config/schemas/language-pack.schema.json`. Missing keys fall back to `en-US`.

Set `"isRightToLeft": true` for right-to-left scripts such as Arabic (`ar-SA`) or Hebrew (`he-IL`); the interface updates `FlowDirection` automatically when selected.
