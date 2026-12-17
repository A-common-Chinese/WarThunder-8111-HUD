# Target HUD 近似布局示例

这是用当前引擎/编辑器的**自定义图元 + 可配置内置模块**拼出的参考图近似布局，包含真实可用的滚转刻度盘。

![preview](preview.png)

告警 / 导航 / 边缘提示（`editor-shots/alert-showcase.png`）：

![alerts](D:/Documents/deepseek-harness/default-workspace/wt-hud/editor-shots/alert-showcase.png)

对比图见 `editor-shots/target-layout-compare.png`；滚转刻度盘 0° / +15° / -20° 动态对照见
`editor-shots/target-roll-strip.png`。

## 用到的能力

- 内置 `heading`：`labelEveryDeg=10`、`tickEveryDeg=5`、`showValue=0`、`showCurrentMark=0`，得到 22/23/24 式 2 位航向条；
- 内置 `pitchLadder`：`bracketScale/gapScale/labelGapScale/hookScale` 独立压缩括号，`maxRungDeg=30` + `rungClipDeg=6.5`：参考姿态 pitch≈8 时只显示 10/5，高俯仰时自动出现 15/20/25；
- 内置 `bankScale` 滚转刻度盘（本示例的核心）：
  - `linear=1`：线性滚转刻度，`tickSpanDeg=15`、`tickEveryDeg=5`、`labelEveryDeg=15`，两侧 15 标记 + 5° 刻度；
  - `rotateWithBank=0`：15/5° 刻度固定，作为滚转参考；
  - `showPointer=0`、`showReadout=0`：参考图无三角指针/读数；
- 飞行矢量标志 FPM（内置 `fpm`）：
  - 圆环 + 两侧短翼 + 上方短刻度；随 `AoS` 横向、`AoA` 纵向偏移；
  - 不使用固定十字准星；若想放大，可调 `fpm` 的 `scale`；
- 新风格告警 / 导航 / 边缘提示（替代旧 `bottomAlerts`、`speedAlerts`、`edgeReturn`、`nav*`；旧模块保持 `enabled=false`）：
  - `target.alerts`：底部两行
    - 告警行：`STALL`、`REDUCE SPEED`、`PULL UP`、`SINK RATE`、`AOA`（danger 色 + blink）；
    - 状态行：`GEAR`（绿）/`GEAR...`、`FLAPS`/`FLAPS...`、`AIRBRAKE`（稳态）/`AIRBRAKE OUT` / `AIRBRAKE IN`（收放中，闪烁）、`BINGO`（warn 色）；文案来自原 L10n，A-10 减速板（deceleron）仍按原逻辑用按键状态；
  - `target.notice`：一次性提示，绿色/琥珀色（`notice_warn`）；
  - `target.nav`：右下新风格导航行（`nav_friendly` 绿 / `nav_enemy` 琥珀 / `nav_units` 暗绿）；
  - `target.edge`：`edge_arrow + EDGE` 新风格边缘提示（danger 色 + blink）；
  - 所有元素通过运行时变量 `alert_* / gear_* / flaps_* / airbrake_* / nav_* / edge_* / notice_*` 的 `visibility` 条件控制；没有条件时完全不显示，不影响参考图静态画面；
  - 预览对照：`editor-shots/alert-showcase.png`、`editor-shots/airbrake-showcase.png`；
- 滚转指示器 W（`target.w`）：
  - 开放的双 V `polyline` 折线（无顶边闭合线）；`rotation` 槽表达式 `bank`，随滚转转动，提示飞机姿态；
  - bank=0 时 W 水平；bank=+15 时 W 顺时针转 15°；bank=-20 时逆时针转 20°；
  - 若想让刻度盘也随滚转滑动、W 固定，把 `bankScale.rotateWithBank` 设为 1 并移除 W 的 `rotation` 表达式；
  - 若想要指针+数字读数，把 `showPointer/showReadout` 改为 1；若想要弧形刻度盘，把 `linear` 改为 0；
- 自定义 `tape` 图元：
  - `target.speedTape`：`value=ias/10`，标签 110/105/100，`labelFormat=0`；
  - `target.altTape`：`value=alt/1000`，标签 05.5/05.0，`labelFormat=00.0`；
- 自定义 `polyline` 图元：
  - `target.w`：真正的双 V 折线，`rotation=bank`，随滚转转动；
- 自定义文本与数据绑定：
  - `target.dataTL`：G（`ny`）、M（`mach`）、TS（`tas`）；
  - `target.dataTR`：`H` = 海拔高度（`alt`）；`760.0` = 雷达高度（`radioAlt`）；
  - `target.accel`：`A +00` = 法向加速度余量（`ny - 1`，单位 g，显示两位整数）；
  - `target.vy`：`+66 H` = 垂直速度（`vy`，带正负号）；
  - `target.is` / `target.b`：IS / B 标签；
- 预览样例数据注入：`WT_PREVIEW_*`、`WT_PREVIEW_ATT`；`WT_PREVIEW_NAV=0` 可关闭预览默认的导航行；`WT_PREVIEW_NOTICE="!文本"` 可触发一次性提示；
- 告警预览：`preview ... <variant>` 的 `all` / `stall` / `pullup` / `sink` / `gear` / `bingo` / `aoa` / `edge` 可直接触发对应新风格告警；`REDUCE SPEED` 用超速录像回放验证；减速板另有 `airbrakesteady` / `airbrakeout` / `airbrakein` / `deceleron` 四个变体。

## 预览

在仓库根目录：

```powershell
$env:WTHUD_DATA_DIR = "$PWD\examples\target-hud-approx"
$env:WT_PREVIEW_HDG  = "230"
$env:WT_PREVIEW_IAS  = "1050"
$env:WT_PREVIEW_ALT  = "5250"     # 海拔高度 -> H5250 / 高度带 05.5/05.0
$env:WT_PREVIEW_RALT = "760"      # 雷达高度 -> 760.0
$env:WT_PREVIEW_VY   = "66"       # 垂直速度 -> +66 H
$env:WT_PREVIEW_G    = "1.1"      # 过载 -> G1.1；A 显示 (ny-1)=0.1 -> +00
$env:WT_PREVIEW_MACH = "1.1"
$env:WT_PREVIEW_TAS  = "1360"
$env:WT_PREVIEW_ATT  = "8,0"       # pitch,bank；改 "8,15" / "8,-20" 看 W 随滚转转动
.\src\WarThunderHud\bin\Release\net8.0-windows\WtHud.exe preview .\preview-check.png 1280 720 est
```

## 在编辑器打开

```powershell
$env:WTHUD_DATA_DIR = "$PWD\examples\target-hud-approx"
.\src\WtHud.Editor\bin\Release\net8.0-windows\WtHud.Editor.exe
```

编辑器会自动生成 `hud-project.json`；树中可以看到 `target.*` 自定义模块与 `bankScale`，可直接改偏移、参数、图元表达式，画布可拖拽，预览/校验/撤销均可用。


## 减速板 / A-10 deceleron 特殊逻辑

![airbrake](D:/Documents/deepseek-harness/default-workspace/wt-hud/editor-shots/airbrake-showcase.png)

- **普通机型**（实时 overlay）：沿用原判定——减速板百分比变化 `>1%` 且 350ms 内 → 收放中，按增减显示 `AIR BRAKE OUT` / `AIR BRAKE IN` 并闪烁；稳定 `>5%` → `AIRBRAKE` 稳态，不闪；
- **A-10 家族**（`a_10*`，deceleron）：沿用原特殊分支——不用百分比（会跟随副翼乱跳），改用减速板按键状态；显示 `AIR BRAKE` 稳态，不推断收放中、不闪烁；
- 新风格告警条通过运行时变量 `airbrake_out` / `airbrake_transit` / `airbrake_text` / `airbrake_transit_text` 消费原逻辑结果，A-10 特殊分支在实时 overlay 中保留；
- 预览变体：`deceleron`（A-10 稳态 `AIR BRAKE`）、`airbrakesteady`（普通稳态 `AIRBRAKE`）、`airbrakeout` / `airbrakein`（收放中方向文案 + 闪烁）；
- 回放限制：录像没有减速板按键状态，A-10 的百分比又不可用，所以回放中 A-10 不显示减速板（避免误报）；普通机型回放只判断 `>5%` 稳态，不推断收放方向；A-10 特殊逻辑的完整验证在实时 overlay + 预览变体（当前录像库没有 A-10 录像）。

## 历史录像回放（离线模拟）

`replaypreview` 读取 `recordings/*.jsonl`（当前 schema 2 `type:"sample"`，兼容旧 `state/ind` 格式），把每个采样解析为遥测 + 姿态，再用当前数据目录里的布局/主题渲染 PNG 帧，不需要开游戏。

```powershell
$env:WTHUD_DATA_DIR = "$PWD\examples\target-hud-approx"
.\src\WarThunderHud\bin\Release\net8.0-windows\WtHud.exe replaypreview `
  "D:\Documents\deepseek-harness\default-workspace\wt-hud-test\data\recordings\wtlog-20261215-213839-j_11b.jsonl" `
  .\replay-out 1280 720 8 4198 4400
```

参数：`replaypreview <record.jsonl> <outDir> [w] [h] [count] [t0] [t1]`；`t0/t1` 为录像时间戳（秒），帧在区间内按时间均匀取样。

实测 `wtlog-20261215-213839-j_11b.jsonl`（t=4198–4400s，8 帧，见 `editor-shots/replay-j11b-contact.png`）：

```text
IAS  778 → 1251 → 704        ALT  10871 → 6149
HDG  188 → 349 → 30          pitch 4.6 → 20.6 → -7.9
bank -128 → +74              G     8.4 → 0.4 → 7.5
```

回放中可以看到：

- 航向 34/35/36（360° 正确显示 36，不再出现 00）；
- 速度带、高度带按 `ias/10`、`alt/1000` 滚动；
- `H` 跟随海拔，`--` 表示录像没有雷达高度字段；
- `+151 H` 跟随垂直速度，`A` 跟随 `ny-1`（过载低于 1G 时为负，如 `-01`）；
- W 随 bank 转动；15/5° 滚转刻度固定；俯仰梯随 bank 旋转；FPM 随 AoS/AoA 偏移。

回放采用配置里的 `rollCouplingMode=auto`（→1.0），所以俯仰梯会随滚转倾斜；`preview` 仍使用 45° 标定、rollCoupling=0 的静态参考姿态。

回放里的告警判定是近似实现：超速（IAS/Mach 阈值）、失速（AoA+过载+下降率）、AOA 警告、起落架/襟翼/减速板可由录像直接算（减速板只判断 >5% 稳态，录像里不推断收放中方向；A-10 回放不显示减速板）；`PULL UP`/`SINK RATE` 依赖地形/无线电高度、`BINGO` 依赖燃油流量，录像里没有这些状态，所以回放时不会出现（预览用 `pullup`/`sink`/`bingo` 验证）；实时 overlay 使用完整的原始判定逻辑。

已知现象：极端的 bank/pitch 下，旋转后的俯仰梯可能与两侧 A/H、速度/高度带标签交叠（当前没有 HUD 遮罩/裁剪）；这是目标布局的覆盖范围边界，不是数据错误。旧 `bottomAlerts` / `speedAlerts` / `edgeReturn` / `nav*` 均已停用并由上面的自定义模块替代；`horizon`/`noseRef` 保持关闭，姿态由 `pitchLadder` + `FPM` + `bankScale` 承担（参考图也没有地平线/机头基准线）。

## 与参考图的差异

- 语义已对齐：`H` = 海拔（`alt`）、`760.0` = 雷达高度（`radioAlt`）、`+66 H` = 垂直速度（`vy`）、`A +00` = 法向加速度余量（`ny - 1`）；
- 参考图 `H4914` 是目标飞行状态下的海拔；本示例注入 `ALT=5250` 时显示 `H5250`、高度带 `05.5/05.0`；雷达高度注入 `RALT=760` 显示 `760.0`；数值随真实数据变化，不再写死；
- 参考图有辉光/粗体字效；当前渲染是纯绿色 Consolas，无发光；
- `H`/`760.0`/`+66 H`/`A` 在真实录像中都有数据；雷达高度字段缺失时显示 `--`。
- 滚转指示器按参考图采用**线性 15/5° 刻度（固定）+ W 随滚转转动**；内置弧形刻度盘仍可用（`linear=0`）。

## 能力文档

见 `docs/custom-hud-primitives.md`。


## 新项目格式（1.0）

此目录仍是旧版单文件布局包（当前渲染/编辑器仍使用）。1.0 三文件格式（layout / modules / color）与自动转换见 [docs/project-format.md](../../docs/project-format.md)：

```powershell
WtHud.exe projectconvert examples/target-hud-approx <outDir>
```

转换会把内置模块变成 feature 模块、自定义模块变成 engine units，并备份旧文件到 `legacy-v1/`；布局引用缺失模块时只提示并忽略。
