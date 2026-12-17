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
