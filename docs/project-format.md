# 1.0 Project Format (layout / modules / color)

The 1.0 engine uses a three-part project. Each part can be stored, copied and imported on its own:

```text
hud-layout.json    placements only: which module goes where, enabled/order/groups/profiles
hud-modules.json   engine-native module definitions (feature config or HudUnit list)
hud-color.json     themes, style overrides, text overrides
```

Every file carries a small recognisable shell:

```json
{
  "wthud": {
    "format": "layout",
    "version": 2,
    "data": { "schemaVersion": 2, "kind": "wthud-layout", "...": "payload" }
  }
}
```

`format` is `layout` / `modules` / `color`; `version` is the payload schemaVersion. The loader
also accepts unwrapped payloads from the first split-format pass (`kind` + payload at root).

`hud-config.json`, `hud-variables.json`, `hud-units.json`, `mfd-pages.json`, `hud-features.json`
remain separate runtime/engine files. The three-file project is not the old layout package;
`hud-layout.json` no longer contains module bodies.

## 1. `hud-layout.json` (schemaVersion 2, kind `wthud-layout`)

```json
{
  "schemaVersion": 2,
  "kind": "wthud-layout",
  "name": "target",
  "description": "",
  "groups": { "top": { "...": "same group model as before" } },
  "profiles": [ { "id": "default", "match": ["*"], "theme": "default" } ],
  "placements": [
    {
      "id": "heading",
      "module": "heading",
      "group": "top.center",
      "space": "screen",
      "anchor": "Center",
      "widthDeg": 0,
      "heightDeg": 0,
      "offset": { "x": 0, "y": -3.3 },
      "scale": 1,
      "order": 100,
      "enabled": true
    }
  ]
}
```

A placement only references a module by id (`module`); the definition lives in `hud-modules.json`.
`profiles[].modules` still overrides placement fields by placement id.

### Missing module rule

The loader resolves every placement against `hud-modules.json`:

```text
placement.module not found
  -> add a warning: 布局引用了不存在的模块: <id>；已忽略该布局项（不报错）
  -> skip this placement
  -> keep all other placements
  -> validation still returns 0 errors
```

A layout can therefore be imported without its module library (or with only part of it). The
editor/`projectvalidate` reports the missing ids; nothing crashes and nothing is silently
invented.

## 2. `hud-modules.json` (schemaVersion 1, kind `wthud-modules`)

```json
{
  "schemaVersion": 1,
  "kind": "wthud-modules",
  "modules": {
    "heading": {
      "id": "heading",
      "name": "heading",
      "kind": "feature",
      "feature": "heading",
      "parameters": { "labelEveryDeg": 10, "tickEveryDeg": 5, "spanDeg": 14 }
    },
    "target.w": {
      "id": "target.w",
      "kind": "units",
      "units": [
        {
          "id": "target.w.root",
          "source": "target.w",
          "role": "Decoration",
          "primitive": "Polyline",
          "placement": { "anchor": "Center", "offsetXDeg": -0.3, "offsetYDeg": -13.5, "scale": 1 },
          "data": {
            "points": "-5.2,0; -2.6,2.4; 0,0.25; 2.6,2.4; 5.2,0",
            "rotationExpression": "bank",
            "closed": "false",
            "lineWidth": "2.6"
          }
        }
      ]
    }
  }
}
```

Module kinds:

- `feature` — a built-in engine feature (`heading`, `pitchLadder`, `bankScale`, `fpm`, ...) with
  its parameters; replaced/stopped built-ins stay in the file with their old `enabled` placement
  state (converter keeps all old modules, enabled or disabled).
- `units` — engine `HudUnit` records using the existing presentation primitives
  (`Text`, `Line`, `Polyline`, `Box`, `Bracket`, `Marker`, `Circle`, `Tape`, `Gauge`), expressions,
  visibility, color tokens and animations. Legacy custom modules are converted to this form.

No legacy `slots`/`elements`/custom shape body is stored in the new module file.

## 3. `hud-color.json` (schemaVersion 2, kind `wthud-color`)

```json
{
  "schemaVersion": 2,
  "kind": "wthud-color",
  "themes": {
    "default": {
      "fontFamily": "Consolas",
      "fontSize": 16,
      "fontWeight": "Normal",
      "italic": false,
      "colors": { "ink": "#E6F4FF", "warn": "#FFB347", "danger": "#FF5A3C" }
    }
  },
  "overrides": {},
  "texts": {},
  "textOverrides": {}
}
```

`hud-theme.json` and `hud-text.json` are folded into this part. A theme can be selected per
profile (`profiles[].theme`).

## 4. Legacy auto-conversion

`HudProjectStore.Load(dir)` detects the package type:

```text
hud-modules.json exists, or hud-layout.json has kind=wthud-layout
  -> load as new three-file project

else if old hud-layout.json exists (old schema with module bodies)
  -> convert automatically:
       old built-in modules -> feature modules (parameters copied)
       old custom modules   -> units (text/line/polyline/tape; elements + visibility/animation)
       old theme/text/color -> hud-color.json
       old module placement -> placements[]
  -> backup old layout/theme/text/color to legacy-v1/
  -> write hud-layout.json / hud-modules.json / hud-color.json
  -> delete old hud-theme.json / hud-text.json
  -> warnings: detection + backup path
```

Old `hud-config.json` is left untouched (runtime thresholds/FOV/roll coupling are separate).

CLI:

```powershell
WtHud.exe projectconvert [dataDir] [outDir]   # convert old package; add --force not needed
WtHud.exe projectvalidate [dataDir]           # warnings for missing modules; errors for bad structure
```

`projectconvert` with an explicit different `outDir` copies the legacy files there first, so the
source package is not modified.

## 5. Conversion mapping (old -> new)

| old | new |
|---|---|
| built-in module (`heading`, `pitchLadder`, `bankScale`, `fpm`, `speedTape`, `bottomAlerts`, ...) | `kind: feature`, `feature: <old id>`, `parameters` copied; placement keeps `group/space/anchor/offset/scale/order/enabled` |
| custom module `text` / `elements[].shape=text` | `Text` unit with `textExpression`, `visibleExpression`, color token, `fontScale`, custom animation data |
| custom `line` | `Line` unit (`dxDeg`, `lineWidth`) |
| custom `polyline` | `Polyline` unit (`points`, `rotationExpression`, `closed`, dash/gap) |
| custom `tape` | `Tape` unit (`valueExpression`, `tickStep`, `labelStep`, `pixelsPerUnit`, `heightDeg`, `tickDir`, `labelFormat`, `showCurrent/Unit/Secondary`) |
| module/element `visibility` | `visibleExpression` (or `visible=false`) |
| module/element `style` | `data.color` token/hex, `fontWeight`, `opacity`, `fontScale` |
| element `animation` | `animationMode/Speed/Min/Max/Condition` (engine custom animation) |
| module anchor/size/offset | placement `anchor/widthDeg/heightDeg/offset`; unit offsets are relative to the module origin |
| `hud-theme.json` + `hud-text.json` (+ `hud-color.json`) | `hud-color.json` themes/overrides/texts |
| old disabled modules | kept as placements with `enabled=false` + module definitions |

Unsupported custom shapes are skipped with a warning (no crash).

## 6. Status (implemented)

- three-file models, shell envelope, load/save/detect (`hud-layout.json`, `hud-modules.json`, `hud-color.json`);
- old package auto-convert + backup (`legacy-v1/`), CLI `projectconvert` / `projectvalidate`;
- layout -> module resolution with warning-only missing modules (never errors);
- engine project renderer (`HudProjectRenderer`):
  - feature modules -> `EngineHeadingFeature` / `EngineAttitudeFeature` / `EngineBankScaleFeature` / `EngineFpmFeature` with target parameters; the pitch ladder reproduces the legacy module transform (rotate -> bbox scale -> offset) for every pitch/bank; heading/bank/FPM use the legacy layout offset; source label (`AHRS EST/GAME`) drawn at the legacy position;
  - unit modules -> `HudPresentationLayer`: text expressions/visibility, color tokens, font weight/family, custom blink/pulse animation, rotated/dashed/open polylines, target tape (absolute tick grid, one-sided ticks, `labelFormat`), lines;
  - layout placements -> anchor/offset/scale/order/enabled; missing module skipped;
- target example converted in place; `legacy-v1/` keeps the old package; old package still auto-converts;
- target parity: reference preview vs 1.0 engine render = **0 differing pixels** (pitch 8/bank 0); bank +15/-20 = 4 anti-alias pixels; replay frames use the project renderer (alert state from recording);
- live overlay, `preview`, `replaypreview` all auto-detect a new package and render through the project renderer;
- editor loads new projects through `HudProjectBridge` (new -> legacy UI model), saves only the three new files, and auto-converts old packages on load;
- `AppPaths` no longer seeds legacy `hud-theme.json` / `hud-text.json` into a new project directory;
- selftests: 784/784 (conversion, shell, missing-module tolerance, editor bridge round-trip);
- preview variants: `all/stall/pullup/sink/gear/bingo/aoa/edge`, `deceleron/airbrakesteady/airbrakeout/airbrakein`, `WT_PREVIEW_NOTICE`, `WT_PREVIEW_NAV=0`.

Known boundaries:

- `horizon` / `noseRef` remain disabled by design; the old pitch ladder's nose-ref bars are part of the `pitchLadder` feature.
- Replay alert evaluation is approximate (overspeed/stall/AoA/gear/flaps/brake from recording; pull-up/sink-rate/bingo/notice not inferred; A-10 hides brake without key state).
- Old feature modules other than the four target ones (speedTape/altTape/dataBlock/bottomAlerts/...) are converted as feature definitions but the project renderer currently only implements heading/pitchLadder/bankScale/fpm; enabling them in a new project is skipped. Default old HUD still uses the legacy renderer.
