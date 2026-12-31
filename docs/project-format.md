# 1.0 Project Format (layout / modules / color / package)

The 1.0 engine uses a three-part project with dedicated file extensions. Each part can be
stored, renamed, copied and imported on its own; export names are free (`布局1.hudlayout`):

```text
hud-layout.hudlayout    placements only: which module goes where, enabled/order/groups/profiles
hud-modules.hudmodules  engine-native module definitions + text overrides
hud-color.hudcolor      themes + style overrides only (no text)
```

Text overrides live in the **modules** part (`texts` / `textOverrides`); the color part is
colors/theme only. Every file carries a recognisable shell:

```json
{
  "wthud": {
    "format": "layout",
    "version": 2,
    "data": { "schemaVersion": 2, "kind": "wthud-layout", "...": "payload" }
  }
}
```

`format` is `layout` / `modules` / `color`; `version` is the payload schemaVersion.
A single-file package uses `format: "package"` and extension `.wthudpkg`:

```json
{
  "wthud": {
    "format": "package",
    "version": 1,
    "data": { "layout": { "...": "..." }, "modules": { "...": "..." }, "color": { "...": "..." } }
  }
}
```

The extension is the fast type discriminator (`*.hudlayout` / `*.hudmodules` / `*.hudcolor` /
`*.wthudpkg`); the shell format is the content check. Imports by extension, and a mismatch
between extension and shell format is reported. Old `.json` names (`hud-layout.json`,
`hud-modules.json`, `hud-color.json`) and unwrapped split payloads stay readable; the old
legacy single-file package is auto-converted. `hud-config.json`, `hud-variables.json`,
`hud-units.json`, `mfd-pages.json`, `mfd-catalog.json`, `hud-features.json` remain separate
runtime/engine files. `mfd-pages.json` is the full engine MFD page document (26 pages / 229 rows,
top-level + subpages; dynamic pages carry `builderKey`); the runtime builds MFD from it only and
seeds it from the built-in model when absent. `hud-features.json` defaults all 12 switches to
`true` (including `legacyEngine`); explicit `false` opts out. `mfd-pages.json` and
`mfd-catalog.json` ship with the release/installer.

## Official styles

Official 1.0 styles are distributed as separate config files under `configs/styles/` (no
`.wthudpkg`): `布局1/` is the classic style — old 0.7.4 layout + `hud-features.json` (all switches
true, `legacyEngine`) + three separate old color files (`colors/布局1 绿色/紫色/黄色.wthud-color.json`);
`布局2/` is the target style — a 1.0 project (`hud-layout.hudlayout` + `hud-modules.hudmodules` +
`hud-color.hudcolor`). See `configs/styles/README.md`.

## 1. `hud-layout.hudlayout` (schemaVersion 2, kind `wthud-layout`)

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
      "enabled": true,
      "aim": { "offset": { "x": 0, "y": -7 } }
    }
  ]
}
```

A placement only references a module by id (`module`); the definition lives in
`hud-modules.hudmodules`. `profiles[].modules` still overrides placement fields by placement id.
`aim` is the aiming/zoom override (`offset` in degrees, optional `scale`, optional `visible:false`
to hide while aiming); the project renderer blends it with `opt.ZoomBlend` (smoothstep) for
placements, feature modules, units and target splash. Old `HudModuleDef.Aim` maps to
`placement.aim` in the converter/bridge and round-trips through the editor.

### Missing module rule

The loader resolves every placement against the modules part:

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

## 2. `hud-modules.hudmodules` (schemaVersion 2, kind `wthud-modules`)

```json
{
  "schemaVersion": 2,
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
  },
  "texts": {},
  "textOverrides": {}
}
```

Module kinds:

- `feature` — a built-in engine feature (`heading`, `pitchLadder`, `bankScale`, `fpm`, ...) with
  its parameters; replaced/stopped built-ins stay in the file with their old `enabled` placement
  state (converter keeps all old modules, enabled or disabled).
- `units` — engine `HudUnit` records using the existing presentation primitives
  (`Text`, `Line`, `Polyline`, `Box`, `Bracket`, `Marker`, `Circle`, `Tape`, `Gauge`), expressions,
  visibility, color tokens and animations. Legacy custom modules are converted to this form.

`texts` / `textOverrides` are the old `hud-text.json` content (global + per-airframe text overrides).
They are saved with the modules file; the color file no longer carries text. Old split color files
that still contain `texts` are migrated into modules on load.

## 3. `hud-color.hudcolor` (schemaVersion 2, kind `wthud-color`)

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
  "overrides": {}
}
```

Colors only. A theme can be selected per profile (`profiles[].theme`).

## 4. Legacy auto-conversion

`HudProjectStore.Load(dir)` detects the package type:

```text
new .hudlayout/.hudmodules/.hudcolor files exist, or old split .json with wthud shell/kind
  -> load as new three-file project (old split names are migrated on save)

else if old hud-layout.json exists (old schema with module bodies)
  -> convert automatically:
       old built-in modules -> feature modules (parameters copied)
       old custom modules   -> units (text/line/polyline/tape; elements + visibility/animation)
       old theme/color      -> hud-color.hudcolor
       old text             -> hud-modules.hudmodules (texts/textOverrides)
       old module placement -> placements[]
  -> backup old layout/theme/text/color to legacy-v1/
  -> write the three dedicated-extension files
  -> delete old hud-layout.json / hud-theme.json / hud-text.json / hud-color.json
  -> warnings: detection + backup path
```

Old `hud-config.json` is left untouched (runtime thresholds/FOV/roll coupling are separate).

CLI:

```powershell
WtHud.exe projectconvert [dataDir] [outDir]   # convert old package; in-place or to outDir
WtHud.exe projectvalidate [dataDir]           # warnings for missing modules; errors for bad structure
WtHud.exe projectpack <out.wthudpkg> [dataDir]    # export single-file package
WtHud.exe projectunpack <in.wthudpkg> [outDir]    # unpack package to three files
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
| `hud-theme.json` / `hud-text.json` / `hud-color.json` | `hud-color.hudcolor` themes/overrides + `hud-modules.hudmodules` texts |
| old disabled modules | kept as placements with `enabled=false` + module definitions |

Unsupported custom shapes are skipped with a warning (no crash).

## 6. Editor export / import

File menu `导出配置`:

- **完整工程…** — asks for a custom base name (`布局1`), writes the three files plus collected extras (`hud-features/variables/units/mfd-pages/mfd-catalog`, custom feature docs) into the same folder;
  `布局1.hudlayout` + `布局1.hudmodules` + `布局1.hudcolor` into the chosen folder;
- **单文件工程包…** — asks for a custom name, writes `<name>.wthudpkg` (layout + modules + color + name/description + extras in one shell);
- **自定义范围…** — choose layout/modules/color, then the same custom base name;
- **仅布局… / 仅模块… / 仅颜色…** — single file with the dedicated extension; modules include texts.

`导入布局…` accepts layout folders (any file names), single files (`*.hudlayout;*.hudmodules;*.hudcolor;*.wthudpkg` and old `*.json`)
remains accepted). The extension selects the content; the shell format is checked. Package
import lets you choose layout/modules/color; missing modules only warn + skip. Importing modules
replaces the text overrides (text belongs to modules). Built-in files in the data directory
(`hud-layout.hudlayout` etc.) are never overwritten by exports.

## 7. Status (implemented)

- three-file models with dedicated extensions + shell envelope; single-file `.wthudpkg` package;
- old package auto-convert + backup (`legacy-v1/`), old `.json` split compatibility;
- layout -> module resolution with warning-only missing modules (never errors);
- text overrides stored in modules; color only colors; old color texts migrate to modules;
- engine project renderer (`HudProjectRenderer`):
  - feature modules -> `EngineHeadingFeature` / `EngineAttitudeFeature` / `EngineBankScaleFeature` / `EngineFpmFeature` with target parameters; the pitch ladder reproduces the legacy module transform (rotate -> bbox scale -> offset) for every pitch/bank; heading/bank/FPM use the legacy layout offset; source label (`AHRS EST/GAME`) drawn at the legacy position;
  - unit modules -> `HudPresentationLayer`: text expressions/visibility, color tokens, font weight/family, custom blink/pulse animation, rotated/dashed/open polylines, target tape (absolute tick grid, one-sided ticks, `labelFormat`), lines;
  - layout placements -> anchor/offset/scale/order/enabled; missing module skipped;
- target example migrated to `*.hudlayout / *.hudmodules / *.hudcolor`; its old `legacy-v1/` backup was removed from the repository in v1.0.3 (auto-converter still writes such backups when saving legacy projects);
- resolution adaptation: 1280x720 design canvas; custom-unit fonts, `pixelsPerUnit`/`halfLengthPx`/`trend*` and line widths follow the screen height; feature text/lines use `PxPerDeg`; live overlay derives the reference from FOV instead of `PxReferenceHeight`;
- layout `uiScale` (default 1.0, target 0.65): uniform scale of the whole HUD around the screen centre, preserved by the editor/export; 1.0 is the reference calibration size;
- target calibration: at `uiScale: 1.0` reference preview vs 1.0 engine render = **0 differing pixels** (pitch 8/bank 0); current example ships `uiScale: 0.65` for live readability; replay frames use the project renderer (alert state from recording);
- target pitch ladder pivots on the fixed nose datum (`noseOffsetDeg: 1.235`), not the visible rung bbox; nose-reference bars (`engine.attitude.noseRef.*`) stay fixed and rungs move linearly with pitch, so rungs entering/leaving the clip window or bank changes no longer shift the ladder;
- target pitch-ladder range: `maxRungDeg: 90`, `clipTopDeg: -15.87`, `clipBottomDeg: 18.37` (screen-centre-relative pre-uiScale degrees; 720p red band y≈195..551); rungs outside dropped whole, hooks clipped and labels hidden at the band margin; band fixed in aim; `EngineAttitudeFeature.ClipTopYDeg/ClipBottomYDeg`;
- aiming mode migrated: placement `aim` offset/scale/visible, smoothstep `ZoomBlend` in `HudProjectRenderer`, target aim layout (heading/bank/W up 7°, ladder down 5°, tapes/data outward ±7°, clock down 4°, splash up 7°); editor preserves `aim`; `preview ... zoom` renders it;
- target additions after the reference calibration: three ring gauges (`target.gauges`, Gauge with `valueExpression`, 12 ticks/360°: AOA / IAS / FUEL laid out horizontally; fuel needle = remaining fraction, centre `fuel_time_text`; AoA and IAS values), kill announcement (`target.splash` feature, old `SPLASH`/`击落` green box + target name, live `/hudmsg`), centred `target.accel.line`/`target.vy.line` underlines, nose bars moved inward (`noseRefInnerDeg: 3.5`, `noseRefOuterDeg: 5.1`) to inside A/H, and symmetric tapes (`target.altTape` offset (-12.6, 0), `target.dataTR` +3.5°, mirroring speed tape/dataTL); the raw reference parity claim applies to the pre-addition calibration;
- live overlay, `preview`, `replaypreview` auto-detect a new package and render through the project renderer;
- editor loads new projects through `HudProjectBridge` (new -> legacy UI model), saves only the three new files, auto-converts old packages, exports with custom names / three files / `.wthudpkg`, imports by extension/package;
- `AppPaths` no longer seeds legacy `hud-theme.json` / `hud-text.json` into a new project directory;
- selftests: 786/786 (conversion, shell, text-in-modules, package round-trip, custom-name suffix, editor bridge, uiScale preservation);
- preview variants: `all/stall/pullup/sink/gear/bingo/aoa/edge`, `deceleron/airbrakesteady/airbrakeout/airbrakein`, `WT_PREVIEW_NOTICE`, `WT_PREVIEW_NAV=0`.

Known boundaries:

- `horizon` / `noseRef` remain disabled by design; the old pitch ladder's nose-ref bars are part of the `pitchLadder` feature.
- Replay alert evaluation is approximate (overspeed/stall/AoA/gear/flaps/brake from recording; pull-up/sink-rate/bingo/notice not inferred; A-10 hides brake without key state).
- Old feature modules other than the four target ones (speedTape/altTape/dataBlock/bottomAlerts/...) are converted as feature definitions but the project renderer currently only implements heading/pitchLadder/bankScale/fpm; enabling them in a new project is skipped. Default old HUD still uses the legacy renderer.


## 可移植工程包（1.0.1 扩展）

`.wthudpkg` 在 `layout` / `modules` / `color` 之外可带：

```json
"name": "我的HUD",
"description": "...",
"extras": {
  "hud-features.json": "<raw json>",
  "hud-variables.json": "<raw json>",
  "hud-units.json": "<raw json>",
  "mfd-pages.json": "<raw json>",
  "mfd-catalog.json": "<raw json>",
  "my-feature.json": "<raw json>"
}
```

- `extras` 由 `HudProjectStore.CollectExtraFiles(dataDir)` 收集（含 `customUnitFile` 与
  `customFeatures[].file` 引用的文档）；`WriteExtraFiles` 安全写回（拒绝跳出数据目录）。
- `hud-config.json`（本机按键/玩家名/击落播报）不进入 extras，导入/导出时会明确提示。
- 完整工程导出（三件套 + 同名子目录内的 extras）与文件夹导入同样支持；文件可不使用标准名。
