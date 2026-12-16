# Target HUD 近似布局示例

这是用当前引擎/编辑器的**自定义图元**搓出来的参考图近似布局。

![preview](preview.png)

对比图见仓库 `editor-shots/target-layout-compare.png`。

## 用到的能力

- 内置 `heading`：`labelEveryDeg=10`、`tickEveryDeg=5`、`showValue=0`、`showCurrentMark=0`，得到 22/23/24 式 2 位航向条；
- 内置 `pitchLadder`：`bracketScale/gapScale/labelGapScale/hookScale` 独立压缩括号，`maxRungDeg=10` 只保留 10/5 梯级；
- 自定义 `tape` 图元：
  - `target.speedTape`：`value=ias/10`，标签 110/105/100，`labelFormat=0`；
  - `target.altTape`：`value=alt/1000`，标签 05.5/05.0，`labelFormat=00.0`；
- 自定义 `polyline` 图元：
  - `target.w`：真正的双 V 折线；
  - `target.reticle` 下方虚线十字：`dashDeg/gapDeg`；
- 自定义文本：`target.dataTL`（G/M/TS）、`target.dataTR`（H/TAS）、`target.aoa`、`target.href`、`target.is`、`target.b`、`target.bank15`；
- 预览样例数据注入：`WT_PREVIEW_*`。

## 预览

在仓库根目录：

```powershell
$env:WTHUD_DATA_DIR = "$PWD\examples\target-hud-approx"
$env:WT_PREVIEW_HDG  = "230"
$env:WT_PREVIEW_IAS  = "1050"
$env:WT_PREVIEW_ALT  = "5250"
$env:WT_PREVIEW_G    = "1.1"
$env:WT_PREVIEW_MACH = "1.1"
$env:WT_PREVIEW_TAS  = "1360"
$env:WT_PREVIEW_AOA  = "0"
.\src\WarThunderHud\bin\Release\net8.0-windows\WtHud.exe preview .\preview-check.png 1280 720 est
```

## 在编辑器打开

```powershell
$env:WTHUD_DATA_DIR = "$PWD\examples\target-hud-approx"
.\src\WtHud.Editor\bin\Release\net8.0-windows\WtHud.Editor.exe
```

编辑器会自动生成 `hud-project.json`；树中可以看到 `target.*` 自定义模块，可直接改偏移、参数、图元表达式，画布可拖拽，预览/校验/撤销均可用。

## 与参考图的差异

- 参考图 `H4914` / `760.0` 与当前 `H5250` / `1360.0` 不一致：这两个字段在参考图中的语义不确定
  （可能是高度/指示空速等不同字段），当前示例分别绑定 `alt` 和 `tas`；
  可在 `target.dataTR` 中改成别的表达式或字段。
- 参考图有辉光/粗体字效；当前渲染是纯绿色 Consolas，无发光。
- 参考图 15 标记在两侧；本示例用 `target.bank15` 文字 + 短刻度实现，未实现真正的滚转刻度盘。
- 参考图准星下方虚线十字用 `polyline + dashDeg/gapDeg` 近似。

## 能力文档

见 `docs/custom-hud-primitives.md`。
