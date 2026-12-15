# Engine Examples

Generate or refresh the built-in example documents:

```powershell
WtHud.exe engineexamples examples
```

Output:

```text
examples/
  legacy-default/
    hud-layout.json     active legacy layout snapshot
    hud-units.json      semantic mapping of its modules
  formation/hud-units.json
  tapes/hud-units.json
  showcase/
    hud-units.json
    hud-variables.json
  mission-clock/hud-units.json
  README.md
```

## What each example is

- `legacy-default`: the active 0.7.4 HUD layout mapped into `HudUnit` documents, including
  module kind/group/slot expression data and known screen placements. This is the migration
  reference for the old HUD and the starting point for a custom HUD that keeps the old look.
- `formation`: built-in formation marker/readout units from the shared feature; also shows
  formation guidance data for custom pages.
- `tapes`: built-in speed/altitude tape units using the generic `HudDraw.Tape` path; the
  legacy-parity tape is `EngineLegacyTapeFeature` in the runtime.
- `showcase`: a complete editable sample using every current engine primitive plus user
  variables/expressions and animation, suitable as a starting point for a custom HUD.
- `mission-clock`: a **new module added without C# code** — local/UTC/date and mission
  elapsed `T+MM:SS` via `clock`/`utc`/`date`/`elapsed` expressions. Copy it as a template for
  new modules; validated with `enginevalidate`, previewed with `enginepreview`, and loaded as
  a `customFeatures` package (`hud-features.json`).

## Old HUD on the engine

Enable every migrated module at once:

```powershell
$env:WTHUD_ENGINE_HUD = "1"
WtHud.exe
```

or set `"legacyEngine": true` in `hud-features.json` / tick `旧 HUD 全量引擎路径` in the
editor. The old HUD then renders through `Engine*Feature` / `Legacy*Feature` units while the
default (no flags) path remains the 0.7.4 renderer.

`navEnemy` (enemy airfield text) is intentionally **not** part of the engine feature layer;
only the official built-in path may draw it. Engine navigation preserves its row offset.

## Editor and runtime

- Open any `hud-units.json` in the editor (`引擎 → HUD 单元… → 打开/导入`).
- Preview it with `enginepreview out.png 1280 720 <file>`.
- Install one as a custom feature with `hud-features.json.customFeatures`, or copy it and edit.
- Examples never contain enemy position/target data.
