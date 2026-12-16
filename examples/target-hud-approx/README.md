# Target HUD 近似布局示例

这是用当前引擎/编辑器的**自定义图元 + 可配置内置模块**拼出的参考图近似布局，包含真实可用的滚转刻度盘。

![preview](preview.png)

对比图见 `editor-shots/target-layout-compare.png`；滚转刻度盘 0° / +15° / -20° 动态对照见
`editor-shots/target-roll-strip.png`。

## 用到的能力

- 内置 `heading`：`labelEveryDeg=10`、`tickEveryDeg=5`、`showValue=0`、`showCurrentMark=0`，得到 22/23/24 式 2 位航向条；
- 内置 `pitchLadder`：`bracketScale/gapScale/labelGapScale/hookScale` 独立压缩括号，`maxRungDeg=10` 只保留 10/5 梯级；
- 内置 `bankScale` 滚转刻度盘（本示例的核心）：
  - `linear=1`：线性滚转刻度，`tickSpanDeg=15`、`tickEveryDeg=5`、`labelEveryDeg=15`，两侧 15 标记 + 5° 刻度；
  - `rotateWithBank=0`：15/5° 刻度固定，作为滚转参考；
  - `showPointer=0`、`showReadout=0`：参考图无三角指针/读数；
- 飞行矢量标志 FPM（内置 `fpm`）：
  - 圆环 + 两侧短翼 + 上方短刻度；随 `AoS` 横向、`AoA` 纵向偏移；
  - 不使用固定十字准星；若想放大，可调 `fpm` 的 `scale`；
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
- 预览样例数据注入：`WT_PREVIEW_*`、`WT_PREVIEW_ATT`。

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

## 与参考图的差异

- 语义已对齐：`H` = 海拔（`alt`）、`760.0` = 雷达高度（`radioAlt`）、`+66 H` = 垂直速度（`vy`）、`A +00` = 法向加速度余量（`ny - 1`）；
- 参考图 `H4914` 是目标飞行状态下的海拔；本示例注入 `ALT=5250` 时显示 `H5250`、高度带 `05.5/05.0`；雷达高度注入 `RALT=760` 显示 `760.0`；数值随真实数据变化，不再写死；
- 参考图有辉光/粗体字效；当前渲染是纯绿色 Consolas，无发光。
- 滚转指示器按参考图采用**线性 15/5° 刻度（固定）+ W 随滚转转动**；内置弧形刻度盘仍可用（`linear=0`）。

## 能力文档

见 `docs/custom-hud-primitives.md`。
