# 自定义 HUD 图元与可配置带子

这轮补齐了把参考图“搓出来”所需要的底层能力：折线/旋转/虚线、独立俯仰梯参数、可配置 tape、2 位航向、预览数据注入，以及编辑器里的图元复制/阵列。

## 1. 自定义图元 `shape`

自定义模块的元素（或模块本身，无元素时）通过 `slots.shape` 选择图元：

```text
text | line | circle | box | cross | ring | polyline | tape
```

通用参数（元素 `parameters` 优先，否则模块 `parameters`）：

| 参数 | 说明 |
| --- | --- |
| `fontSize` | 文字字号 |
| `widthDeg` / `heightDeg` | 线/框/十字的宽高（度） |
| `radiusDeg` | 圆/环半径（度） |
| `lineWidth` | 线宽 |
| `rotationDeg` | 静态旋转角度（度），绕图元锚点旋转；固定表达式 0 |
| `dashDeg` / `gapDeg` | 虚线长度/间隔（度）；`dashDeg=0` 为实线 |
| `xDeg` / `yDeg` | 屏幕锚点下的偏移（`space=screen`） |

**表达式旋转**：元素或模块可加 `rotation` 槽（文字槽），表达式结果作为旋转角度（度），优先于
`rotationDeg`；例如让折线随滚转转动：

```json
"rotation": { "type": "Text", "text": { "expression": "bank" } }
```

这样 W 形折线可以成为真正的滚转指示器/姿态符号；`bank=15` 时顺时针转 15°。

### 1.1 `polyline`

```json
{
  "shape": { "type": "Text", "text": { "literal": "polyline" } },
  "points": { "type": "Text", "text": { "literal": "-5.2,0; -2.6,2.4; 0,0.25; 2.6,2.4; 5.2,0" } }
}
```

- `points` 是 `x,y;x,y;...`，单位为度，x 向右、y 向下；
- **默认是开放折线**（不会自动闭合）；只有 `closed=1` 才闭合；
- 底层 `HudPrim.Closed` 控制是否闭合：旧内置折线默认 `Closed=true` 保持原行为，自定义 `polyline`/虚线按 `closed` 设置；
- 支持 `rotationDeg`、`dashDeg/gapDeg`、`lineWidth`；
- 可实现 W 形、斜线、虚线十字、任意折线。

### 1.2 `tape`（滚动刻度带）

```json
{
  "shape": { "type": "Text", "text": { "literal": "tape" } },
  "value": { "type": "Text", "text": { "expression": "ias/10" } },
  "labelFormat": { "type": "Text", "text": { "literal": "0" } },
  "unit": { "type": "Text", "text": { "literal": "KM/H" } },
  "secondary": { "type": "Text", "text": { "literal": "" } }
}
```

参数：

| 参数 | 说明 | 默认 |
| --- | --- | --- |
| `tickStep` | 刻度步长（显示单位） | 1 |
| `labelStep` | 标签步长 | 5 |
| `pixelsPerUnit` | 每单位像素 | 30 |
| `heightDeg` | 带子总高（度） | 25 |
| `tickLenDeg` | 刻度长度（度） | 0.9 |
| `labelGapDeg` | 标签与刻度间距（度） | 0.5 |
| `tickDir` | `-1` 向左 / `1` 向右 | -1 |
| `min` / `max` | 标签范围 | -1e9 / 1e9 |
| `showCurrent` | 显示中央当前值框（1/0） | 0 |
| `showUnit` | 显示单位（1/0） | 0 |
| `showSecondary` | 显示次级读数（1/0） | 0 |

行为：

- `value` 表达式给出当前显示值（如 `ias/10`、`alt/1000`）；
- 刻度/标签以当前值为中心滚动；
- `labelFormat` 是 .NET 数字格式（`0`、`00.0`、`0.##`）；
- 可选当前值框、单位、次级读数；
- 默认不显示当前值框/单位/次级读数，适合参考图那种“干净刻度带”。

注意：`tape` 的刻度标签使用 `ticks` slot，不会触发元素 `value` 的文本覆盖。

## 2. 内置模块的可配置项

### `heading`

| 参数 | 说明 | 默认 |
| --- | --- | --- |
| `labelEveryDeg` | 数字间隔（度） | 30 |
| `tickEveryDeg` | 刻度间隔（度） | 10 |
| `showValue` | 显示中央 3 位数值 | 1 |
| `valueTens` | 中央数值改为 2 位十位（1/0） | 0 |
| `showCurrentMark` | 显示当前航向三角 | 1 |
| `labelFontScale` | 标签字号倍率 | 1 |

`labelEveryDeg=10` 时标签为 22/23/24 这种 2 位数；配合 `showValue=0`、`showCurrentMark=0` 得到参考图的纯航向条。

### `pitchLadder`

| 参数 | 说明 | 默认 |
| --- | --- | --- |
| `bracketScale` | 括号横向宽度倍率 | 1 |
| `gapScale` | 中央间隙倍率 | 1 |
| `labelGapScale` | 标签与括号间距倍率 | 1 |
| `hookScale` | 端钩长度倍率 | 1 |
| `labelFontScale` | 标签字号倍率 | 1 |
| `maxRungDeg` | 最高梯级（度），例如 10 只画 5/10、30 可画到 25 | 90 |
| `rungClipDeg` | 梯级纵向裁剪（度，缩放前） | 7 |

配合模块自身的 `scale`（纵向/整体缩放）和 `offset`，可以做到“纵向拉大、括号收窄”。

### `bankScale`（滚转刻度盘）

内置 `bankScale` 现在既可做默认的“弧形刻度 + 指针/读数”，也可做参考图那种“线性固定刻度 + 旋转 W 姿态符号”。

| 参数 | 说明 | 默认 |
| --- | --- | --- |
| `linear` | `1` 线性滚转刻度 / `0` 弧形刻度 | 0 |
| `horizontalScale` | 线性刻度横向倍率（每度像素） | 1 |
| `rotateWithBank` | `1` 刻度随滚转滑动（固定索引） / `0` 刻度固定、指针移动 | 0 |
| `tickSpanDeg` | 刻度范围 ±度 | 60 |
| `tickEveryDeg` | 刻度间隔（度） | 10 |
| `labelEveryDeg` | 数字间隔（度） | 30 |
| `tickLenScale` | 刻度长度倍率 | 1 |
| `labelGapDeg` | 弧形标签与刻度间距（度） | 1.2 |
| `labelFontScale` | 标签字号倍率 | 1 |
| `showPointer` | 显示指针/索引三角（1/0） | 1 |
| `showReadout` | 显示滚转读数（1/0） | 1 |

用法说明：

- **默认弧形模式**（`linear=0`）：`radiusDeg` 决定弧半径，刻度固定，指针指向当前滚转，附数字读数；
- **弧形随滚转模式**（`linear=0, rotateWithBank=1`）：刻度随滚转旋转，指针固定在顶部作为索引；
- **线性固定刻度 + 旋转 W**（参考图示例；`linear=1, rotateWithBank=0`）：
  - `15` / 5° 刻度固定，作为滚转参考；
  - W 折线用 `rotation` 表达式 `bank` 随滚转转动，提示飞机姿态；
  - `showPointer=0, showReadout=0` 得到只有 15 标记 + 刻度的干净盘面；
- **线性随滚转模式**（`linear=1, rotateWithBank=1`）：刻度条横向滑动，中央固定符号（如 `polyline` W）作为索引；
  - 设 `showPointer=0, showReadout=0` 也可得到只有 15 标记 + 刻度的盘面；
  - 设 `showPointer=1, showReadout=1` 可额外得到顶部索引三角 + 数字滚转读数。

参考图验证：bank=0 时两侧 `15` 固定、W 水平；bank=+15 时 W 顺时针转 15°；bank=-20 时 W 逆时针转 20°。
`editor-shots/target-roll-strip.png` 为 0°/+15°/-20° 对照；W 是开放双 V 折线（无顶边闭合线）。

## 2.4 历史录像离线回放

```powershell
WtHud.exe replaypreview <record.jsonl> <outDir> [w] [h] [count] [t0] [t1]
```

- 读取 `recordings/*.jsonl`（schema 2 `type:"sample"`，兼容旧 `state/ind`）；
- 解析 `ias_kmh / alt_m / hdg_deg / pitch_deg / bank_deg / ...` 为遥测 + 姿态；
- 用当前 `WTHUD_DATA_DIR` 的布局、主题、变量渲染帧，输出 `frame-000.png`… + `frames.json`；
- 回放使用配置的 roll coupling（auto→1.0），所以俯仰梯随滚转倾斜；`preview` 仍为静态参考姿态；
- 录像缺少 `radio_alt_m` 时，雷达高度表达式可写 `if(radioAlt, fmt(radioAlt,1), "--")` 显示 `--`。
预览用 `WT_PREVIEW_ATT="pitch,bank"` 控制样例姿态（例如 `"8,0"`、`"8,15"`、`"8,-20"`）。

## 2.5 运行时变量（告警 / 导航 / 边缘 / 提示）

旧 HUD 的告警/导航逻辑在宿主侧计算，自定义模块不能直接读 `HudOptions`。现在宿主每帧把这些状态注入
`HudEvalContext.Variables`，自定义模块的 `visibility`、文字 `expression`、`tape` 值、旋转表达式都能直接读取：

| 变量 | 类型 | 含义 |
| --- | --- | --- |
| `alert_overspeed` | bool | 超速（IAS 或 Mach 超阈值） |
| `alert_stall` / `alert_stall_level` | bool / number | 失速 / 等级 1-2 |
| `alert_pullup` / `alert_sinkrate` | bool | PULL UP / SINK RATE |
| `alert_bingo` / `alert_aoa` | bool | BINGO / AOA 警告 |
| `alert_edge` | bool | 边缘提示 |
| `alert_notice_warn` | bool | 一次性提示是否警告色 |
| `gear_down` / `gear_transit` | bool | 起落架放下 / 收放中 |
| `flaps_down` / `flaps_transit` | bool | 襟翼放下 / 收放中 |
| `airbrake_out` / `airbrake_transit` | bool | 减速板放出（>5% 且稳定）/ 收放中 |
| `airbrake_text` / `airbrake_transit_text` | text | 减速板稳态/收放文案（来自原 L10n：`AIRBRAKE` / `AIRBRAKE OUT` / `AIRBRAKE IN`） |
| `nav_friendly` / `nav_enemy` / `nav_units` | text | 导航读数 |
| `edge_arrow` | text | 边缘方向箭头 |
| `notice_text` | text | 一次性提示文本 |

示例（`visibility` 表达式）：

```json
"visibility": { "default": false, "expression": "alert_overspeed" }
"visibility": { "default": false, "expression": "len(notice_text) > 0 && alert_notice_warn < 0.5" }
```

- 自定义表达式编译时现在会带上 `context.Variables.Keys`（用户变量 + 时钟变量 + 运行时变量），
  所以 `hud-variables.json` 里的用户变量也能用在自定义模块的可见性/文字/旋转/tape 里；
- 运行时变量名是保留名，不能再定义同名用户变量；
- 目标布局的 `target.alerts` / `target.notice` / `target.nav` / `target.edge` 就是用这些变量
  重做的新风格告警/导航/边缘区（旧 `bottomAlerts` / `speedAlerts` / `edgeReturn` / `nav*` 保持停用）；
- 预览可用 `WT_PREVIEW_NAV=0` 关闭默认导航行、`WT_PREVIEW_NOTICE="!文本"` 触发提示、`variant=all/stall/pullup/sink/gear/bingo/aoa/edge` 触发对应告警；减速板有 `airbrakesteady` / `airbrakeout` / `airbrakein` / `deceleron`（A-10 按键稳态）变体；
- 回放中 `BuildReplayRuntimeState` 近似计算超速/失速/AOA/起落架/襟翼/减速板；地形和燃油流量不在录像里，`PULL UP`/`SINK RATE`/`BINGO`/提示在回放中不触发（实时 overlay 用完整判定）。

## 3. 预览样例数据注入

`WtHud.exe preview` 支持环境变量覆盖样例遥测，用于对照参考图状态：

```text
WT_PREVIEW_IAS   指示空速 km/h
WT_PREVIEW_TAS   真空速 km/h
WT_PREVIEW_MACH  Mach
WT_PREVIEW_ALT   海拔高度 m
WT_PREVIEW_RALT  雷达高度 m（radioAlt）
WT_PREVIEW_HDG   航向 deg
WT_PREVIEW_G     法向过载 G
WT_PREVIEW_AOA   迎角 deg
WT_PREVIEW_VY    升降速度 m/s
WT_PREVIEW_FUEL  燃油 kg
WT_PREVIEW_ATT   姿态 "pitch,bank"（如 "8,0" / "8,15" / "8,-20"）
WT_PREVIEW_NAV   "0" 关闭预览默认触发的导航读数
WT_PREVIEW_NOTICE 一次性提示文本；前缀 "!" 为警告色
```

示例：

```powershell
$env:WTHUD_DATA_DIR = "$PWD\examples\target-hud-approx"
$env:WT_PREVIEW_HDG="230"; $env:WT_PREVIEW_IAS="1050"; $env:WT_PREVIEW_ALT="5250"; $env:WT_PREVIEW_RALT="760"; $env:WT_PREVIEW_VY="66"
$env:WT_PREVIEW_G="1.1"; $env:WT_PREVIEW_MACH="1.1"; $env:WT_PREVIEW_TAS="1360"; $env:WT_PREVIEW_ATT="8,0"
.\src\WarThunderHud\bin\Release\net8.0-windows\WtHud.exe preview .\preview-check.png 1280 720 est
```

## 4. 编辑器支持

- 自定义模块图元下拉新增 `polyline`、`tape`；
- 元素 Inspector 新增：
  - 点列、闭合、旋转（角度/表达式）、虚线长/间隔；
  - 值固定文字/表达式；
  - tape 标签格式、单位、次级读数、刻度/标签步长、每单位像素、带高、刻度方向、范围、当前值框/单位/次级读数开关；
  - `复制图元` 与 `阵列…`（数量 + X/Y 步进）；
- 自定义模块模板新增：`折线（W 形）`、`刻度带`；
- 画布真实包围盒包含新图元；
- 校验器 `HudLayoutValidator` 接受 `polyline` / `tape`。

## 5. 示例

`examples/target-hud-approx/` 是用上述能力拼出的参考图近似布局（含真实滚转刻度盘：固定 15/5° 刻度 + W 随滚转转动），见其中 `README.md`、`preview.png`，以及 `editor-shots/target-roll-strip.png` 的 0°/+15°/-20° 动态对照。

## 6. 1.0 `units` 的曲线图元（Arc / ArcTape）与 glow

1.0 的 `kind:"units"` 模块在 `HudUnitPrimitive` 中新增：

- **`Arc`**：自由弧。data：`radiusDeg`、`startAngle`、`sweepAngle`（度；0=右，90=下，-90=上；正 sweep 顺时针）、`lineWidth`、`color`、`opacity`、`glow`、`glowWidth`、`glowAlpha`、`glowLayers`。适合角落弧、准星局部弧、俯仰梯弧段。
- **`ArcTape`**：弧形带 = 弧 + 径向刻度 + 数字标签 + 当前值框 + 中心 caret。当前值位于 `centerAngleDeg`，刻度沿弧滚动。
  - 几何：`radiusDeg`、`centerAngleDeg`、`sweepAngleDeg`、`anglePerUnitDeg`（正=数值增大顺时针；左侧带/顶部航向用正，右侧带用负）、`anglePower`（1 线性；<1 两端压缩、中间展开）、`wrap`（航向 = 36/360；0 不循环）、`min`/`max`。
  - 刻度/标签：`tickStep`、`labelStep`、`majorTickStep`、`tickLenDeg`、`majorTickLenDeg`、`tickDirection`（+1 外 / -1 内）、`labelDirection`、`labelGapDeg`、`labelAlign`、`labelFormat`、`fontScale`、`fadeEnds`。
  - 值框/caret：`showValue`、`valueBox`、`hideCenterLabels`、`valueGapDeg`、`valueDirection`、`valueFontScale`、`valueBoxLineWidth`、`showCenterMarker`、`centerMarkerSizeDeg`、`centerMarkerGapDeg`、`centerMarkerDirection`。
  - 通用：`color`、`opacity`、`glow`、`glowWidth`、`glowAlpha`、`glowLayers`、`visibleExpression`、动画键。
- **`glow`**：任意线状 primitive（Line/Polyline/Circle/Arc/ArcTape/Gauge）的 data 加 `glow:"true"`，`AddWithGlow` 自动叠宽低 alpha 副本，`glowWidth`（默认 4.2 倍线宽）、`glowAlpha`（默认 0.16）、`glowLayers`（1–4）。文字不发光。
- **项目锚点**：`HudProjectRenderer.ApplyPlacement` 会把 `unit.placement.anchor` 归一化为 `Center`；unit offset 相对模块 placement 原点。贴四角请用 layout placement 的 `anchor`（BottomLeft 等）或大 offset。
- MCP 的 `get_guide`/`get_catalog` 已包含这些键与示例；`validate_draft` 对未知 data 键 warning；表达式校验包含 `valueExpression`/`rotationExpression`。

最小示例（顶部弧形航向带；完整见 `src/WtHud.Mcp/guide.md` 4.1）：

```json
{
  "id": "sci.heading.tape", "source": "sci.heading", "role": "Readout",
  "primitive": "ArcTape",
  "placement": { "anchor": "Center", "offsetXDeg": 0, "offsetYDeg": 28, "scale": 1 },
  "color": "#D88FF8E6",
  "data": {
    "radiusDeg": "46", "centerAngleDeg": "-90", "sweepAngleDeg": "56",
    "anglePerUnitDeg": "3.5", "anglePower": "0.72",
    "valueExpression": "heading/10-6.5", "wrap": "36",
    "tickStep": "0.25", "labelStep": "3", "majorTickStep": "3",
    "tickLenDeg": "0.55", "majorTickLenDeg": "1.1",
    "tickDirection": "-1", "labelDirection": "1", "labelGapDeg": "0.9",
    "showArc": "false", "showValue": "false", "showCenterMarker": "true",
    "centerMarkerDirection": "-1", "fadeEnds": "0.65",
    "glow": "true", "glowWidth": "4.2", "glowAlpha": "0.18"
  }
}
```

验证：`selftest` 的 `curves:` 3 条断言；`wt-hud-test/reference-input/scifi-sunset-hud.png` 的 MCP 草稿近似（顶弧航向 15..27、左右浅弧带、准星、±10/±20 弧梯、角弧）。


## 7. 纵向立体圆环 `RingTape` 与编辑器预设

编辑器「添加模块 → 自定义模块… → 模板」新增 **纵向立体圆环**（`HudCustomModuleTemplates` 的 `verticalRing`）。它生成 legacy 自定义图元 `shape = "ringTape"`，并自动映射为 1.0 `HudUnitPrimitive.RingTape`；编辑器预览、保存到工程、重新打开、再保存都能往返（`HudLegacyProjectConverter` ↔ `HudProjectBridge` ↔ `HudGeometry` ↔ `HudPresentationLayer` 共用 `HudDraw.RingTape`）。

### 7.1 视觉含义

不是正对屏幕的圆环（`ArcTape` 的弧平面在 XY、法线朝屏幕），而是一个竖立在空间中的环带（平面含 Y/Z、法线水平），在屏幕上呈竖长椭圆：

- 视觉角度：`0°`=正前方中央（最近点），`90°`=顶点，`180°`=正后方中央（最远点），`270°`=底点；
- 投影：`x = cx + (deflectionPx / 2)·cosφ`，`y = cy - R·sinφ`；近侧变大/变亮、远侧变小/变淡；绘制顺序由远到近；
- `圆环偏转`：像素，+向右 / -向左；数值 = 最右点与最左点的水平差（环在 X 上的总跨度）；`0` = 纯正立侧视（退化为竖线）；默认 64；
- `圆环半径`：`radiusDeg`（度），决定环的实际高度（2R）；
- `视觉半圈显示范围`：`visibleStartDeg` / `visibleEndDeg` 两个边缘：
  - `起点 < 终点`：沿角度增大方向画（`0→180` 正前→顶→后；`90→270` 顶→后→底）；
  - `起点 > 终点`：沿角度减小方向、经过背后 180° 画长弧（`270→90` 底→后→顶；`300→60` 240° 背弧）；
  - `0→360` / `360→0`：整圈；相等：不显示；
- `当前值固定角度`：`currentAngleDeg`，默认 **30°**；菱形标记固定在环上该角度，刻度/标签随值沿环滚动；
- `数值框角度`：`valueAngleDeg`；固定数值框（可编辑位置）独立于当前标记：默认跟随 `currentAngleDeg`，预设为 **180° = 环的最左侧**（+偏转时在左外侧）；`valueOffsetX`/`valueOffsetY` 为像素微调（+右/+下），`valueGapDeg`/`valueDirection` 控制径向间距/方向；固定数值框不做远侧缩小/淡化，始终可读；
- 刻度方向：`tickHorizontal` 默认 **true**：刻度线**始终水平**（不随环旋转；前半/右侧向右、后半/左侧向左；标签放在刻度外端水平方向并保持正立）；`tickDirection` 1 向外 / -1 向内；设 `tickHorizontal=false` 可回到径向刻度；
- 默认 `valueExpression` 为空占位；可填 `heading` 等表达式；留空可显示字面量 `value`（默认 0）。

### 7.2 参数（预设默认）

| 键 | 含义 | 默认 |
|---|---|---|
| `visibleStartDeg` / `visibleEndDeg` | 视觉半圈显示范围（起点/终点） | 0 / 360 |
| `radiusDeg` | 圆环半径（度） | 12 |
| `deflectionPx` | 圆环偏转（像素，+右/-左） | 64 |
| `currentAngleDeg` | 当前值标记/刻度固定角度（度） | 30 |
| `valueAngleDeg` / `valueOffsetX` / `valueOffsetY` | 固定数值框角度（180=最左侧）与像素微调 | 180（预设）/ 0 / 0 |
| `anglePerUnitDeg` / `wrap` / `min` / `max` | 数值→角度、循环、钳制 | 1 / 360 / 0 / 360 |
| `tickStep` / `labelStep` / `majorTickStep` | 刻度、标签、长刻度步长 | 15 / 45 / 45 |
| `tickLenDeg` / `majorTickLenDeg` / `tickLineWidth` / `lineWidth` | 尺寸线宽 | 0.55 / 0.95 / 1.1 / 1.6 |
| `tickHorizontal` / `tickDirection` / `labelDirection` / `valueDirection` | 刻度水平固定（1=水平不旋转） / 方向 | 1 / 1 / 1 / 1 |
| `labelGapDeg` / `fontScale` / `labelFormat` | 标签 | 0.45 / 0.95 / 0 |
| `showSpine` / `showTicks` / `showLabels` / `showValue` / `valueBox` / `hideCurrentLabel` | 开关（1/0） | 1 |
| `valueGapDeg` / `valueFontScale` / `valueBoxLineWidth` | 值框（预设把框放最左侧，间距 3°） | 3.0（预设）/ 1.15 / 1.8 |
| `perspective` / `farFade` | 近大远小 / 远侧淡化 | 0.25 / 0.45 |
| `glow` / `glowWidth` / `glowAlpha` / `glowLayers` | 深度分层柔光 | 1 / 4.2 / 0.16 / 2 |

注意：`perspective` 只缩放刻度/标签/线宽与值字号，**不改变** `deflectionPx` 定义的 X 总跨度；`farFade` 只改透明度。

### 7.3 验证

- `selftest` 新增 12 条 `ringTape:`：整圈 X 跨度=偏转 40px、当前值框在 30° 外侧、偏转 0=竖线、270→90 / 300→60 背后长弧、标签/当前标签避让、预设存在、legacy 校验、模板→1.0 转换、工程↔编辑器往返。
- 旧布局 fixture 以 `verticalRing` 模板渲染 `preview`：环线、刻度、标签（45/90/...）、30° 处值框 `0`、远侧淡化与 glow 正常，无 "ringTape" 字面量泄漏（自定义图元文本不可映射到 `shape` 槽）。
- MCP `KnownDataKeys` / `get_catalog` / `get_guide` 已补 `RingTape`；`validate_draft` 不再对 RingTape 键报未知警告。


## 8. 纵向圆环俯仰梯（复合预设 `verticalRingLadder`）与条带刻度长度

### 8.1 组合方式

`HudCustomModuleTemplates` 新增 `verticalRingLadder`「纵向圆环俯仰梯」。一个模块内放两个 `ringTape` 图元：`right`（前半/右侧）和 `left`（后半/左侧），两边共用 `valueExpression = pitch`：

- right: `visible -25→25`、`currentAngle 0`、`anglePerUnit +1`
- left: `visible 155→205`、`currentAngle 180`、`anglePerUnit -1`

两侧同高镜像；当前俯仰在中心；径向 inward rungs、标签外置；`showSpine/showValue` 关，`hideCurrentLabel` 关，`perspective/farFade` 0。保存后仍是两个普通 `RingTape` 单元，可拆开与 `Arc`/`Tape`/`Text` 再组合。

### 8.2 三级刻度与强调簇

`RingTape` 新增：`emphasisTickStep`（abs 倍数如 20）、`emphasisCount`（总条数，默认 4）、`emphasisGapDeg`（组内角度间隔 2.2）、`emphasisTickLenDeg`（4.6）、`majorTickLineWidth`（1.5）、`emphasisTickLineWidth`（2.0）。普通/长/强调分别用 `tickLenDeg`/`majorTickLenDeg`/`emphasisTickLenDeg` 和 `tickLineWidth`/`majorTickLineWidth`/`emphasisTickLineWidth`。强调簇围绕 ±20 生成 4 条径向短线；默认普通预设 `emphasisTickStep=0` 不启用。

### 8.3 编辑器共享参数面板

选中复合模块根节点时，Inspector 显示「纵向圆环俯仰梯 · 共享参数」：俯仰表达式、显示半角（±度）、俯仰方向 ±1、半径、偏转；三级刻度步长/长度/线宽；强调档步长/线数/间隔；标签外距/字号/格式；显示刻度/标签/环线/柔光。修改写入左右两个元素；选中元素仍可看/改原始 RightTape 参数。模板转换/桥接/保存/重开往返保留这些键。

### 8.4 所有条带的刻度长度参数

- `Tape`（1.0）：`tickLenDeg`（普通刻度长，度）与新增 `majorTickLenDeg`（长/标签刻度长）；此前 `tickLenDeg` 被忽略，现在显式设置即生效：非锚定带普通=该值、长=2×或 `majorTickLenDeg`；锚定带普通=`tickLenDeg`、标签刻度=`majorTickLenDeg` 或旧 1.6×。未设置时保持旧自动长度（4/8×lineWidth 或锚定 0.9°/1.6×）以兼容。
- `ArcTape`：已有 `tickLenDeg` / `majorTickLenDeg`（径向/角度弧带），可独立设置小刻度/长刻度长度。
- `RingTape`：已有 `tickLenDeg` / `majorTickLenDeg`，新增 `emphasisTickLenDeg`（三级）；以及对应三级线宽。
- 编辑器旧自定义 `tape` 图元：新增 `majorTickLenDeg`（0=旧 1.6×）；`tickLenDeg` 仍控制普通刻度；`HudCustomModuleTemplates` 的「刻度带」预设已带 `majorTickLenDeg=1.44`；转换到 1.0 时同时写入 `tickLenDeg` 与 `majorTickLenDeg`，桥接反向也保留。

### 8.6 随机体姿态滚转（rotationExpression）

- `RingTape` 新增支持 `rotationExpression`（数据键）：整组 spine/刻度/标签/值框的位置绕 unit 原点（环心）按角度旋转；按旧 HUD / `EngineAttitudeFeature` 的约定用 `-bank`（`rotationExpression: "-bank"`）；文字只旋转位置、保持水平正立（与 `RotatedText` 一致）。
- 复合俯仰梯的两半环同时写 `rotationExpression: "-bank"` 即随机体姿态滚转；中间固定 W 不写旋转，地平线本身用 `-bank` + `offsetYExpression: pitch` 独立变化。`RingTape` 同时支持 `offsetXExpression` / `offsetYExpression` / `scaleExpression` 放置表达式。
- `HudGeometry` legacy `ringTape` 也应用 `rotation` 表达式。
- 验证：`selftest` 的 `ringTape: rotationExpression rolls ladder around centre (bank → -bank)` 断言旋转后值框位置与期望矩阵一致；草稿 `WT_PREVIEW_ATT=10,20` 预览（`draft-roll-att-test2.png`）显示俯仰梯/地平线一起 -20° 滚转、W 固定、俯仰梯随 pitch=10 居中。

### 8.5 验证

`selftest 820/820`：新增 ringLadder 5 条（镜像同高、±20 强调簇 8 条/两侧、模板、校验/转换、桥接/保存往返）、tape 1 条（显式刻度长度生效）。legacy fixture 预设预览 `ladder-preview*.png`（1280×720）显示左右镜像 20..-20、径向内伸横杆、±20 强调簇；MCP 冒烟 30/30。


## 9. 填充面（`filled`）渲染

- `HudDrawer` 消费 `HudPrim.Filled`：
  - `Circle`：`Target.FillEllipse`（实心圆面）；未填时仍 `DrawEllipse` 描边；
  - `Polyline`（含 `Box`，Box 生成闭合 Polyline）：`filled && closed && 点数≥3` 时用 `FigureBegin.Filled` + `Target.FillGeometry`；否则描边；
  - `Line` / `Arc` / `Text` 不填充；`ArcTape`/`RingTape` 的线状图元不参与填充。
- 语义：目前为 **fill-only**（填充面不画描边）；需要填充+描边用两个 unit 叠放（底 filled:true，顶 filled:false）。`closed:false` 的 Polyline 即使 `filled:true` 也不填充。
- 数据键：`Circle.filled`、`Box.filled`、`Polyline.filled`（`true/false` 或 `1/0`）；旧自定义图元 `shape=circle/box/polyline` 支持 `filled` 参数（1/0），编辑器 Inspector 通用行「填充面（1/0）」。
- `HudDraw.Tape` 的固定指针三角形（`Filled=true`）现在显示为实心；其他既有图元默认未开启 `filled`，不受影响。
- 验证：selftest 821/821（`fill:` 断言检查 Circle/Box/闭合 Polyline 的 `Filled` 传播、开折线不填充）；MCP draft `fill-test` 预览 `fill-preview2.png` 可见实心圆、实心矩形、实心五边形与对应描边对比。


## 10. RingTape 非循环带（`wrap=0`）的可见窗口

`wrap=0` 时值→角度不做循环：tick 只出现在 `visibleStartDeg..visibleEndDeg` 的**单次原始角度窗口**内（不按 360° 取模）。否则当 `360°/|anglePerUnitDeg|` 小于值域跨度时，远处数值会周期性别名到可见弧上造成叠字（例如速度 930 与 1080 同现、高度 3400 与 13400 同现）。循环带（heading 等 `wrap>0`）仍按 wrap 取模。

scifi 草稿的 `sci.heading/speed/alt.tape` 已转为 `RingTape` 真圆环（`deflectionPx=2×radius×pxPerDeg`），匹配原弧的中心/半径/可见扇区：heading radius 46.3° visible 68.5..111.5 current 90 anglePerUnit -3.583 wrap 36；speed radius 45.6° visible 160..200 current 180 anglePerUnit -0.8 wrap 0；alt radius 45.6° visible -20..20 current 0 anglePerUnit +0.0714 wrap 0；`tickHorizontal=false`、`tickDirection=-1`、`labelDirection=1`、`showSpine/showValue=false`、`hideCurrentLabel=false`；heading 尖角保留为 `sci.heading.marker` Polyline。
