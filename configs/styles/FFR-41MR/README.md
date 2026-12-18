# FFR-41MR（新官方布局 · 科幻三环）

![FFR-41MR](preview.png)

1.0 工程三件套 + `hud-features.json`（FPM 关闭旧引擎绘制）。参考科幻 HUD 的「三环 + 中央 W/姿态梯 + 右下燃油环表」布局，全部由 1.0 图元/表达式驱动，不依赖参考图的游戏 UI。

## 文件

```text
configs/styles/FFR-41MR/hud-layout.hudlayout
configs/styles/FFR-41MR/hud-modules.hudmodules
configs/styles/FFR-41MR/hud-color.hudcolor
configs/styles/FFR-41MR/hud-features.json
configs/styles/FFR-41MR/preview.png
```

- 7 placements / 7 modules / 38 units。

## 布局内容

| 模块 | 内容 |
|---|---|
| `sci.heading` | 顶部半环航向（180°，0..180；`currentAngle=90`；竖直刻度 `tickOrientation=angle`、`tickAngleDeg=90`）；标签 `HDG`。`tape/marker/caption` 均 `visibleExpression:"hasHeading"`：无 compass 时引擎用地图航迹角（course over ground）兜底，真罗盘优先；无航迹（半初始化/机库）隐藏，不显示假 0/-6.5 刻环。 |
| `sci.speed` | 左侧纵向立体环（270°，45..315；水平向外刻度，顶点自动减密；`tickStep=2`、`anglePerUnitDeg=-2.25`、`labelStep=20` → 4.5° 刻度 / 45° 标签）；`IAS` 标签 + 值框/指针/深色底板；`min/max=0/3000`。 |
| `sci.alt` | 右侧纵向立体环（270°，-135..135；水平向外刻度，与速度环完全对称的 4.5° 刻度 / 45° 标签）；`ALT` 标签；`min/max=0/30000`。 |
| `sci.pitch` | 俯仰梯 `RingTape` 左右半环（`deflectionPx=380`，`labelOffsetDeg=1.2`；`valueExpression=pitch`，`rotationExpression=-bank`）；位于滚转指示器外侧。 |
| `sci.reticle` | 固定 W + 地平线（滚转指示器）左右段：`rotationExpression=-bank`，**无 pitch 平移**；每段 4.375°（原 5.5° 的 79.5%，约短 1/5），径向 60..130px，在 W 与俯仰梯之间。 |
| `sci.fpm` | 自定义 FPM（圆 r0.72° + 左右 0.84° 水平翼线 + 顶部 0.56° 短竖线）；`offsetXExpression=-aos`、`offsetYExpression=aoa - 1.8`（旧 LayoutOffsetY 1.8）；颜色 `#F8D6FCF4`。`hud-features.json` 设 `fpm:false`，关闭旧引擎 FPM 避免重影。 |
| `sci.fuel` | 右下燃油环表（中心 1280×720 设计坐标 `(1053,624)`，背景半径 4.05°）：外圈 `fuel` 0..10000 kg（0.036°/kg，100 kg 小刻度 / 1000 kg 长刻度 / 2000 kg 标签），内圈 `fuel_time/60` 0..60 min（6°/min，2 min / 10 min，`fuel_time<0` 时隐藏），中心 `fmt(fuel,0)` kg + `fuel_time_text` + `TIME`，黄色三角形当前值指针；外/内 rim 用 Circle。 |

## 告警变色（`colorExpression`，未告警保持原色）

| 告警 | 表达式变量 | 变红对象 |
|---|---|---|
| 超速 | `alert_overspeed` | 左速度环带、值框、指针、主数字、小标签、accent |
| AOA | `alert_aoa` | 滚转指示器（左右地平线段） |
| 失速 | `alert_stall`（`StallWarnLevel>0`，L1/L2 均红） | 俯仰梯左右环 |
| 下降率 | `alert_sinkrate` | 右高度环带、值框、指针、主数字、小标签、accent |

- 红色 `#FFFF3B3B`；W、FPM、顶部航向、燃油表不随告警变色。
- 告警变量由引擎 `HudRuntimeState` 填入，触发阈值/延时与老版本共用同一评估器（超速 IAS/Mach、AOA、失速 L1/L2、下降率 `SinkRateAlert = !PullUpAlert && sinkNow`）。
- 与老 HUD 的显示差异：本布局为**常亮变色，不闪烁**；失速 L1 也变红（老 HUD 文字 L1 为琥珀、L2 红）；SINK RATE 按用户要求也用红色（老文字为琥珀）。详见 `docs/1.0-acceptance.md` §47。

## 总线联动（hud-bus / MFD 页）

- 布局 `bus`：`hud_master`（总开关，target `layout`）→ `show_fpm`→`sci.fpm`、`show_pitch_ladder`→`sci.pitch` + `unit:sci.horizon.`、`ffr_fuel_show`→`sci.fuel`、`ffr_heading_show`→`sci.heading`；父关子失效、子不改父。
- 自定义 MFD 页 `ffr-41mr`（增量、官方根 ID `000000000000.00000000`）：FFR 总开关 / FPM 显示 / 俯仰梯 / 燃油环表 / 航向环，全部绑定总线控件。
- 备注全局 `hud-bus-remarks.json`；项目导出经 layout.bus.remarks 携带并合并。

## MFD 联动

- **生效**：MFD「HUD 显示」→ **FPM** 开关（隐藏 `sci.fpm`）；**俯仰梯** 开关（隐藏 `sci.pitch` 与 `sci.horizon`，W 不动）；HUD 总开关 / 座舱 / 机头 / 地面隐藏等全局开关。
- **不生效**：速度/长度单位（本布局固定 km/h、m、kg 与英文标签）、仪表块布局微调（旧 block 专用）、`hud-features.json` 引擎开关（旧引擎 feature 专用；本布局是自定义 units）。
- 实现：`show_fpm` / `show_pitch_ladder` / `show_horizon` 运行时变量 + 各 unit 的 `visibleExpression`。

## 使用

- 编辑器：「文件 → 导入布局…」→ 官方布局 **FFR-41MR · 科幻三环**；或「新建 HUD 项目…」→ 布局来源 **官方 FFR-41MR**。
- CLI：`WtHud.Editor.exe --apply-style FFR-41MR --dir <数据目录>`（切换前自动备份，`hud-config.json` 不改动）；或把整个文件夹作为自定义布局导入。
- 需要带 `colorExpression`、`RingTape.labelOffsetDeg` / `tickOrientation` / `rotationExpression` 的 1.0 引擎（本次源码 `693b6bd` 之后）。旧引擎请先更新。

## 预览说明

`preview.png` 为 1280×720 默认遥测 + `WT_PREVIEW_ENDURANCE=368` 样张（燃油 4100 kg / 6:08）。实机显示 8111 的当前 `fuel`、`fuel_time`（由 `EnduranceSeconds` 估算）与实时告警状态。
