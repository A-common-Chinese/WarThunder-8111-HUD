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
  README.md
```

## What each example is

- `legacy-default`: the active legacy layout mapped into `HudUnit` documents, including
  module kind/group/slot expression data and known screen placements. This is the migration
  reference for old modules; it is not yet a pixel-identical legacy renderer.
- `formation`: built-in formation markers, guidance and readouts as units.
- `tapes`: built-in speed/altitude tapes as units.
- `showcase`: a complete editable sample using every current engine primitive plus user
  variables/expressions, suitable as a starting point for a custom HUD.

## Editor and runtime

- Open any `hud-units.json` in the editor (`引擎 → HUD 单元… → 打开/导入`).
- Preview it with `enginepreview out.png 1280 720 <file>`.
- Install one as a custom feature with `hud-features.json.customFeatures`, or copy it and edit.
- Legacy default behavior remains the code path until module parity is accepted; examples
  never contain enemy position/target data.
