# WtHud Engine Examples

These documents are editable starting points for custom HUD features. Open any
`hud-units.json` with `WtHud.exe enginepreview out.png 1280 720 <file>` or through
the editor (`引擎 → HUD 单元… → 打开 / 导入 JSON…`).

- `legacy-default`: the active HUD layout mapped to HudUnits (semantic reference and
  migration example for the old HUD).
- `formation`: formation marker/readout units from the built-in feature.
- `tapes`: speed/altitude tape units from the generic tape feature.
- `showcase`: a complete sample using text, tapes, gauge, box, bracket, line,
  marker, group, expressions, user variables and animation.
- `mission-clock`: a new data-driven module (local/UTC/date/elapsed) added without
  C# code; copy it as a template for new modules.

Enable one as a custom feature with `hud-features.json.customFeatures`, or copy
and edit it in the editor. To run the whole old HUD through the engine feature layer,
set `"legacyEngine": true` in `hud-features.json` or `WTHUD_ENGINE_HUD=1`.
Enemy position/target data is never part of any sample; `navEnemy` stays on the
official built-in path.