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
  threshold-bars/hud-units.json
  README.md
```

> `legacy-default/` (0.7.4 legacy mapping reference) is no longer checked into the repository after the v1.0.3 cleanup; running the generator above still creates it locally if needed.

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
- `threshold-bars`: the threshold primitives: hollow vertical/horizontal `Bar`, thick
  `ArcBand` gauge, and `Cross` warning marker (see `guide.md` 4.4).

## Old HUD on the engine

Enable every migrated module at once:

```powershell
$env:WTHUD_ENGINE_HUD = "1"
WtHud.exe
```

or (since 1.0 this is the default — all 12 engine switches default on, including
`legacyEngine`) set `"legacyEngine": false` / `WTHUD_ENGINE_HUD=0` to return to the 0.7.4
renderer. The old HUD renders through `Engine*Feature` / `Legacy*Feature` units by default.

`navEnemy` (enemy airfield text) is intentionally **not** part of the engine feature layer;
only the official built-in path may draw it. Engine navigation preserves its row offset.

## Editor and runtime

- Open any `hud-units.json` in the editor (`引擎 → HUD 单元… → 打开/导入`).
- Preview it with `enginepreview out.png 1280 720 <file>`.
- Install one as a custom feature with `hud-features.json.customFeatures`, or copy it and edit.
- Examples never contain enemy position/target data.
