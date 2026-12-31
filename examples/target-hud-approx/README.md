# Target HUD (1.0 three-part project)

This directory is the reference target layout, stored in the **1.0 project format**:

```text
hud-layout.hudlayout    placements only (references modules by id)
hud-modules.hudmodules  engine-native modules: feature (heading/pitchLadder/bankScale/fpm) + units
                        and text overrides (texts / textOverrides live here, not in color)
hud-color.hudcolor      theme + style overrides only (colors)
hud-config.json         runtime config (verticalFovDeg=45, rollCouplingMode=auto, alert thresholds)
```

Each JSON file has a small recognisable shell:

```json
{
  "wthud": {
    "format": "layout",
    "version": 2,
    "data": { "...": "payload" }
  }
}
```

`format` is `layout` / `modules` / `color`; unwrapped files and the old split `.json` names are
still accepted. A single-file package (`.wthudpkg`, `format: "package"`) carries all three parts:

```powershell
WtHud.exe projectpack layout1.wthudpkg examples\target-hud-approx
WtHud.exe projectunpack layout1.wthudpkg restored
```

## Preview / replay

The target layout renders through the **engine project renderer**:

```powershell
$env:WTHUD_DATA_DIR = "$PWD\examples\target-hud-approx"
$env:WT_PREVIEW_HDG="230"; $env:WT_PREVIEW_IAS="1050"; $env:WT_PREVIEW_ALT="5250"
$env:WT_PREVIEW_RALT="760"; $env:WT_PREVIEW_VY="66"; $env:WT_PREVIEW_G="1.1"
$env:WT_PREVIEW_MACH="1.1"; $env:WT_PREVIEW_TAS="1360"; $env:WT_PREVIEW_ATT="8,0"
$env:WT_PREVIEW_NAV="0"; $env:WT_PREVIEW_AOA="5.2"
$env:WT_PREVIEW_FUEL="6300"; $env:WT_PREVIEW_FUEL0="9400"; $env:WT_PREVIEW_ENDURANCE="1439"
WtHud.exe preview preview.png 1280 720
WtHud.exe preview splash.png 1280 720 splash       # 击落播报 / SPLASH
WtHud.exe preview aim.png 1280 720 zoom            # 瞄准模式（Z / 按住右键）
```

`preview.png` is the reference state (pitch 8, bank 0, HDG 230, IAS 1050, ALT 5250, RALT 760,
VY +66, G 1.1, M 1.10, TAS 1360). The layout carries `"uiScale": 0.65`: the original target was
calibrated 1:1 against the reference crop, which fills the whole frame; the reference composition
is pixel-identical at `uiScale: 1.0` (`0` differing pixels), while `0.65` keeps the same
composition at a normal live-HUD size. Change `uiScale` in `hud-layout.hudlayout` to resize the
whole HUD (1.0 = reference crop size, 0.5 = smaller, 0.75 = larger); the editor preserves it.

Resolution adaptation: the 1.0 renderer uses a 1280×720 design canvas. Feature coordinates and
fonts scale with `PxPerDeg`; custom-unit fonts, tape spacing (`pixelsPerUnit`), and line widths are
scaled with the same height factor, so a 4K screen is a uniform scaling of 720p (not huge feature
text next to fixed 720p unit text). `uiScale` is then applied uniformly around the screen centre.

```powershell
# historical replay frames (project renderer; alert state from recording)
WtHud.exe replaypreview recordings\wtlog-20261217-113650-j_11b.jsonl replay-overspeed 1280 720 3 5384 5392
WtHud.exe replaypreview recordings\wtlog-20261215-213839-j_11b.jsonl replay-j11b 1280 720 8 4198 4400
```

- `editor-shots/target-layout-compare.png` — reference vs 1.0 engine output
- `editor-shots/target-roll-strip.png` — bank 0 / +15 / -20 (W rotates with bank; fixed 15/5 marks; rotating ladder)
- `editor-shots/replay-j11b-contact.png` — 8-frame historical replay
- `editor-shots/alert-showcase.png` — new-style alert / nav / edge states
- `editor-shots/airbrake-showcase.png` — normal AIRBRAKE/AIR BRAKE OUT/IN vs A-10 deceleron

## Layout contents

- Built-in feature modules (4 enabled): `heading`, `pitchLadder`, `bankScale`, `fpm`.
  Old `speedTape` / `altTape` / `horizon` / `noseRef` / `speedAlerts` / `dataBlock` /
  `bottomAlerts` / `edgeReturn` / `nav*` remain `enabled=false` in the layout.
- Custom unit modules (13 enabled):
  - `target.speedTape` / `target.altTape` — Tape units (value expressions `ias/10`, `alt/1000`,
    absolute tick grid, labels 100/105/110 and 05.0/05.5)
  - `target.dataTL` / `target.dataTR` — G / M / TS and H / radar altitude
  - `target.accel` / `target.vy` — `+00 A` (ny−1) and `+66 H` (vy)
  - `target.is` / `target.b` — IS / B labels
  - `target.w` — open W polyline, `rotationExpression: "bank"`
  - `target.alerts` — bottom alert strip: `STALL`, `REDUCE SPEED`, `PULL UP`, `SINK RATE`, `AOA`
    (danger + blink); `GEAR`/`GEAR...`, `FLAPS`/`FLAPS...`, `AIRBRAKE`/`AIR BRAKE OUT/IN`,
    `BINGO` (warn/green; transit blink)
  - `target.notice` — one-shot notice green/amber
  - `target.nav` — right-bottom nav lines
  - `target.edge` — `edge_arrow + EDGE`
  - `target.gauges` — three ring gauges (each Gauge: 360°/12 ticks/needle) laid out horizontally
    in the bottom-centre area (screen-centre offset +4.8°, +23.6°):
    `AOA` (range -10..30, centre `5.2°`), `IAS` (0..1600 km/h, centre `1050`),
    `FUEL` (0..100%, needle = remaining fuel fraction, centre `23:59` fuel time, small `67%`)
  - `target.splash` — own-kill announcement (`SPLASH` / `击落` solid green box + target name),
    rendered by the project renderer from `opt.SplashMain/Sub/Alpha` at the top-centre
    (offset -23°); works in live overlay (`/hudmsg` + player name) and `preview ... splash`
- Alert/nav/edge units read runtime variables (`alert_*`, `gear_*`, `flaps_*`, `airbrake_*`,
  `nav_*`, `edge_arrow`, `notice_text`) through `visibleExpression`.

## Old package / converter

The old `legacy-v1/` backup of the single-file package was removed in the v1.0.3 repository cleanup
(git history keeps it). The auto-converter still backs up old packages into `legacy-v1/` when saving a legacy project. A fresh conversion:

```powershell
WtHud.exe projectconvert examples\target-hud-approx <outDir>
WtHud.exe projectvalidate examples\target-hud-approx
```

`HudProjectStore.Load` detects old packages and converts automatically (backup in
`legacy-v1/` when saving). Missing module definitions in a layout only warn and skip that placement; they
never fail validation.

## Editor

The editor loads new projects through `HudProjectBridge` (new ↔ legacy UI model) and saves only
the three dedicated-extension files. UI entry points for the newer features:

- **项目信息**：`HUD 整体缩放 uiScale`（1 = 参考校准，当前 0.65）；保存后写回 layout；
- **模块「瞄准覆盖」**（heading / bankScale / pitchLadder / target.w / target.speedTape /
  target.altTape / target.dataTL / target.dataTR / target.gauges / target.splash）：瞄准偏移 X/Y、
  缩放、瞄准时隐藏——对应 placement 的 `aim`；
- **pitchLadder 模块参数**：`maxRungDeg`（90）、`rungClipDeg`（6.5）、`noseOffsetDeg`（1.235）、
  `noseRefInnerDeg/OuterDeg`（3.5/5.1）、`clipTopDeg/clipBottomDeg`（-15.87/18.37）已加到参数面板；
- **target.gauges**：作为自定义模块按 `ring`（Gauge）露出，可调圆环位置、半径、量程、刻度、
  起止角与数值表达式；文字单位（AOA/IAS/FUEL 标签和读数）也可编辑；
- **target.splash**：显示位置/瞄准偏移可调（模块偏移 + 瞄准覆盖）；字体大小目前由
  `target.splash.parameters.fontScale` 保留，需在 JSON 改；
- 编辑后「保存至本机设置」写回 `hud-layout.hudlayout` / `hud-modules.hudmodules` /
  `hud-color.hudcolor`；目标预览（含瞄准模式）与实际渲染一致。 `导出配置 → 完整配置…` asks for a custom base name (e.g.
`布局1`) and writes `布局1.hudlayout` / `布局1.hudmodules` / `布局1.hudcolor`;
`导出配置 → 单文件包…` writes a `.wthudpkg`. Import filters by extension and accepts old `.json`.
Text overrides are saved inside the modules file; the color file only carries colors/theme.
Old packages are auto-converted when opened.

## Pitch ladder and nose-reference bars

The two short thick bars at the left/right of the ladder (near the `+00 A` / `+66 H`
readouts) are the **nose-reference bars** (`engine.attitude.noseRef.l/.r`), i.e. the fixed
aircraft-nose datum. They are not speed/alt tape pointers and not the accel/vy underlines
(those are `target.accel.line` / `target.vy.line` right next to `+00` / `+66`).

The target layout moves the nose-reference bars further inward, between the A/H readouts and the
ladder (`noseRefInnerDeg: 3.5`, `noseRefOuterDeg: 5.1`; at 720p they sit at x 449..509 and
771..831, while A/H are at x 424 / 853) and centres the `accel.line` / `vy.line` underlines on the
`+00` / `+66` text (`offsetXDeg` 15.1 / -17.6 with a 2.2° line). The fuel clock row and kill
announcement are target-specific additions on top of the original reference composition.

The two tapes are mirrored: speed tape at x 386.2 and alt tape at x 893.8 (720p, uiScale 0.65),
same vertical span; `target.altTape` unit offset is (-12.6, 0) and `target.dataTR` is shifted to
x≈929 so its `H`/radar block mirrors `target.dataTL` at x≈351.

The target ladder pivots around this fixed nose datum; its position is set by the pitch-ladder
module parameter `noseOffsetDeg` (1.235 deg from screen centre, calibrated to the reference).
Previously the target transform scaled/translated around the *visible* rung bbox (a mirror of
the legacy custom-module transform): when rungs entered/left the clip window or bank changed,
the bbox centre moved, so the whole ladder jumped and the nose bars were dragged around.
Now the nose bars stay fixed (relative to the HUD centre), rung spacing is linear in pitch and
no rung enter/leave can shift the ladder. The original reference-state calibration matched the
old render pixel-for-pixel (`uiScale=1.0`); the current target additionally carries the requested
clock, kill announcement, centred A/H underlines and inward nose bars, so it intentionally
differs from the raw reference crop.

## Aiming / zoom mode

Aiming mode is migrated into the project format: each placement may carry an `aim` override
(`offset`, optional `scale`, optional `visible`), blended by `opt.ZoomBlend` with a smoothstep.
In live overlay press `Z` to latch aiming layout, hold the right mouse button (config
`aimOnRightMouse`) or use the editor 「预览瞄准模式」; the switch animates (~0.28 s).

Target aim layout (`hud-layout.hudlayout`):

| element | normal (deg) | aim offset | result |
|---|---|---|---|
| heading / bankScale / target.w | centre-relative | y −7° | move up (heading/bank/W) |
| target.splash | y −23° | y −7° | stays above heading |
| pitchLadder | y 4.8° | y +5° | ladder drops, clears reticle |
| target.speedTape / target.dataTL | left cluster | x −7° | move outward |
| target.altTape / target.dataTR | right cluster | x +7° | move outward (mirrored) |
| target.gauges | bottom | y +4° | rings drop slightly, clear 5° rung |
| target.accel / target.vy / alerts / notice / nav / IS / B | — | none | stay |

`editor-shots/target-aim-compare.png` shows normal vs aim; `target-aim-mode.png` is aim alone.

## Pitch-ladder display range (red-line clip)

The target ladder is limited to a vertical band so it cannot cover the heading / W above or the
three rings below (the two red lines in the screenshot):

```json
"maxRungDeg": 90.0,
"rungClipDeg": 6.5,
"clipTopDeg": -15.87,
"clipBottomDeg": 18.37
```

- `clipTopDeg` / `clipBottomDeg` are **screen-centre-relative degrees in the pre-uiScale render
  space**; at 1280×720, uiScale 0.65 they land at final y ≈ 195 / 551 (the red lines). The band
  is fixed on screen in aim mode while the ladder drops 5°, so lower rungs clip sooner.
- Rungs whose main line is outside the band are dropped whole (no stray hooks at the edge);
  hooks crossing the boundary are clipped exactly; labels are hidden when their glyph box would
  cross the band.
- `maxRungDeg` is 90 so the ladder covers ±90° (rungs 35..90 appear at steep pitch, e.g. 85° at
  pitch 85, 90 at 88); `rungClipDeg` still limits rungs to ±6.5° around the current pitch.
- `editor-shots/target-ladder-clip.png` shows pitch 45°/85°/−20° and aim mode with the band marked;
  `WT_PREVIEW_ATT="45,0"` etc. reproduce them.

## Known boundaries

- `horizon` / `noseRef` stay disabled by design; attitude is carried by pitch ladder + FPM + roll
  scale (the old pitch ladder's nose-ref bars are part of the `pitchLadder` feature).
- Replay alert evaluation is approximate: overspeed / stall / AoA / gear / flaps / brake come
  from the recording; pull-up / sink-rate / bingo / notice are not inferred (preview variants
  cover them; live overlay uses the full evaluator).
- A-10 deceleron: live overlay follows the airbrake key and shows steady `AIR BRAKE`; replay has
  no key state and hides the brake rather than showing a false one.
