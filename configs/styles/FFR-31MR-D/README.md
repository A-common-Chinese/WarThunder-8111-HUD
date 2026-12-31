# FFR-31MR/D（官方布局）

![FFR-31MR/D](preview.png)

1.0 工程三件套 + `hud-features.json` + `hud-bus-remarks.json`：顶部半环航向、左右纵向立体环（IAS/ALT）、中央 W / 姿态梯、右下燃油环表、POI 方向指示器与四类告警变色；全部由 1.0 图元/表达式驱动。

## 文件

```text
configs/styles/FFR-31MR-D/hud-layout.hudlayout
configs/styles/FFR-31MR-D/hud-modules.hudmodules
configs/styles/FFR-31MR-D/hud-color.hudcolor
configs/styles/FFR-31MR-D/hud-features.json
configs/styles/FFR-31MR-D/preview.png
```

- 12 placements / 12 modules / 67 static units（含 POI 方向指示器 `poiIndicator`、formation / sci.formation 编队 cues）。POI 是 feature 模块，运行时 1–2 个 marker；颜色用主题 token `poi`（本主题里 `poi: accent` → 青蓝 `#8FC6E8`）。

## 布局内容

| 模块 | 内容 |
|---|---|
| `sci.heading` | 顶部半环航向（180°，0..180；`currentAngle=90`；竖直刻度 `tickOrientation=angle`、`tickAngleDeg=90`）；标签 `HDG` 位于方向三角标正下方（`sci.heading.caption offsetY=-17.4°`，原 -12.0°）。`tape/marker/caption` 均 `visibleExpression:"hasHeading"`：无 compass 时引擎用地图航迹角（course over ground）兜底，真罗盘优先；无航迹（半初始化/机库）隐藏，不显示假 0/-6.5 刻环。 |
| `sci.speed` | 左侧纵向立体环（270°，45..315；水平向外刻度，顶点自动减密；`tickStep=2`、`anglePerUnitDeg=-2.25`、`labelStep=20` → 4.5° 刻度 / 45° 标签）；`IAS` 标签 + 值框/指针（**透明底，无黑色底板**；原 `sci.speed.fill` 底板已移除）；**Mach 读数** `sci.speed.mach` 移到 **IAS 框内侧三角标的右边紧邻**（`offsetX=-18.0°`、`offsetY=-0.79°`，与值框/指针同高，不再放框下）：`"M " + fmt(mach, 2)` → `M 0.87`，`fontScale=0.95`、accent 青蓝、超速时变红；文字 bbox 约 x=327..376，三角标右沿 x≈318，间隙约 9px；不再占用滚动数字/POI 区域。`min/max=0/3000`。 |
| `sci.alt` | 右侧纵向立体环（270°，-135..135；水平向外刻度，与速度环完全对称的 4.5° 刻度 / 45° 标签）；`ALT` 标签 + 值框/指针（**透明底，无黑色底板**；原 `sci.alt.fill` 底板已移除）；**RALT 读数** `sci.alt.ralt` 放在 **ALT 框内侧三角标的左边紧邻**（`offsetX=16.5°`、`offsetY=-0.79°`，与值框/指针同高）：`"RALT " + if(radio_alt_value, fmt(radio_alt_value, 0), "--")` → `RALT 760` / 无雷达高度时 `RALT --`；`fontScale=0.95`、accent 青蓝、sinkrate 告警时变红；文字 bbox 约 x=840..936，三角标左沿 x≈953，间隙约 17px；`min/max=0/30000`。 |
| `sci.pitch` | 俯仰梯 `RingTape` 左右半环（`deflectionPx=380`，`labelOffsetDeg=1.2`；`valueExpression=pitch`，`rotationExpression=-bank_coupled` 随机体滚转耦合，`offsetYExpression=ladder_offset_ydg - layout_offset_ydg`；**瞄准时** `offsetXExpression=±aim_blend*4.0`，左右半环分别外移、边缘抵到左右环带）；位于滚转指示器外侧。 |
| `sci.reticle` | 固定 W + 地平线（滚转指示器）左右段：`rotationExpression=-bank_coupled`，**无 pitch 平移**；每段 4.375°（原 5.5° 的 79.5%，约短 1/5），径向 60..130px，在 W 与俯仰梯之间。**瞄准布局**：placement `aim.offset.y=+7.5°` → 滚转指示器与 W 一起下移，让出中心瞄准视野。 |
| `sci.fpm` | 自定义 FPM（圆 r0.72° + 左右 0.84° 水平翼线 + 顶部 0.56° 短竖线）；`offsetXExpression=fpm_aos_sign * aos`、`offsetYExpression=aoa - 1.8 + fpm_trim - layout_offset_ydg`（保留旧 LayoutOffsetY 1.8 基线，支持 FPM 配平/AOS 符号）；颜色 `#F8D6FCF4`。| |
| `poiIndicator` | **POI 方向指示器**（`feature: poiIndicator`）：激活 POI 时在中心画一条竖线；横向偏移 = POI 相对机头方位角（+右 / -左，0 = 机头对准 POI），超 ±35° 贴边并在顶部显示箭头；`halfHeightDeg=4.6`、`lineWidth=1.25`、`order=147`。**颜色走FFR-31MR/D 主题**：`hud-color.hudcolor` 定义 `poi: accent`（青蓝 `#8FC6E8`）；改 accent 会一起变。布局1/2 未定义 `poi`，仍回退 `warn`（琥珀）。 |
| `sci.config` | **构型提示**（按真机俯视图描摹的黑色剪影：长尖机头 + 座舱 + 后掠主翼 + 水平尾翼 + 双发尾喷口；已排除参考图的武器/挂架/文字）：整体在左下约 **x≈170–356 / y≈551–674px**（1280×720；`offset (-20.0°, +16.5°)`，**图标中心 (320,624) 与右侧燃料表中心 (1053,624) 的 y 对齐**）；**21 units**：黑色实心剪影 `#E6090F16`（135 点外轮廓）+ FFR HUD 色描边 `#D8F8D6FC` + 座舱/中线/发动机线/喷口内环 + 3 个起落架方框（座舱前轮 `(0,-1.55)`、翼根左右主轮 `(±0.46,+0.74)`）+ 中央减速板矩形 `(0,+1.48)` + 两条翼后缘襟翼条带（x≈1.0–2.1，y≈1.0–1.4）+ 3 条状态色引线 + 3 个中文标签。**标签按红线和最新示意错开**（全部右对齐）：`起落架` 左上（y≈551，右缘 x≈255）→ 水平→斜线到鼻轮；`襟翼` 左中（y≈591，右缘 x≈223）→ 水平→斜线到左襟翼；`减速板` 左中下（y≈623，右缘 x≈215）→ 水平→斜线向下→再水平到中央减速板下缘 `(-0.18,1.86)`（红线路径）；三条引线互不交叉。三态：收起/一般 = FFR HUD 同色 `#F8D6FCF4`；移动中 = 黄 `#FFFFD24A`，标签 `起落架 ....` / `襟翼 ....` / `减速板 ....` 2.5Hz 闪烁（`animationGate=*_transit`，透明度 .25..1）；展开 = 绿 `#FF5CFF8F` 常亮。状态来自 `gear_down/gear_transit`、`flaps_down/flaps_transit`、`airbrake_out/airbrake_transit`；仅显示编队时隐藏。预览：`est` 全收起、`gear` 起落架移动、`cfgtransit` 三者移动、`all` 全展开、`bingo` 低续航告警。 |
| `sci.fuel` | **燃油环表**（右下 `(23.45°, 15.6°)` → 1280×720 中心 `(≈1013,585)`；与左侧 `sci.config` 构型指示器视觉中心 `(266.5,585)` 关于 x=640 对称）：外圈 `fuel` 0..10000 kg（白）+ 内圈 `fuel_time/60` 0..60 min（青），中央 `fmt(fuel,0)` 白、`fuel_time_text` 青、`TIME`、黄色指针、FUEL kg。**低续航告警**：当 `alert_bingo`（续航 `EnduranceSeconds < bingoFuelSeconds`，默认 180s，设置内可调）且 `show_alert_bingo` 开启时，**仅蓝色内圈（`sci.fuel.inner` + 描边 `rim.inner`）与时间数字 `fuel_time_text` 变红 `#FFFF3B3B` 并以 2.5Hz 闪烁**（animationGate `(show_alert_bingo && alert_bingo)`，opacity 0.2..1）；白色外圈/外描边、黄色指针、青色 `TIME`、燃油总量大字与 `FUEL kg` 标题**保持原色不动**。颜色通过 `colorExpression` 计算（已移除 fixed color 覆盖）；正常状态恢复青/白/黄。`bingo` 预览：EnduranceSeconds=110（1:50）→ 只有内环 + 1:50 变红闪烁。 |
| `sci.airfield` | 最近友军/敌军机场方向指示 + 地图边缘告警（**3D 平面箭头**，`PlaneArrow`，同一倾斜平面）：**`tiltX=-70°`**、`tiltRollMultiplier=1.2`（侧向投影压扁时绕朝向轴滚转兜底）、原点共用 `(0°, +5.6°)`、`distanceDeg=13°`、长 3.2° / 宽 1.05° / 缺口 0.28。**友军黄色 `#FFFFD24A`、敌军红色 `#FFFF3B3B`**，方向 `airfield_*_dir`（正前=上，指向外侧），尾部整数距离 `4km` / `10km`；**敌军机场进入告警阈值（`EnemyAirfieldAlert`，即 `EnemyAirfieldAlertKm`）时以 5Hz 高频闪烁**（`animationMode=blink, animationSpeed=5, animationGate=airfield_enemy_alert`；未告警常亮）。**地图边缘告警**：同一平面/原点/半径的**白色**箭头 `sci.airfield.edge`，方向 `edge_dir`（指向地图中心），`visibleExpression=show_edge && edge_ok`（仅告警时出现），`labelText=EDGE`（字母、不显示数字），`animationMode=blink, animationSpeed=1` 低频闪烁。无 SPAA 指示；受 `show_nav`/`show_edge` 控制；数据来自 `Program.UpdateNavigation`。 |
| `sci.fuel` | 右下燃油环表（中心 offset `(23.45°,15.6°)` → 1280×720 约 `(1013,585)`，背景半径 4.05°；与左侧构型指示器对称）：外圈 `fuel` 0..10000 kg（0.036°/kg，100 kg 小刻度 / 1000 kg 长刻度 / 2000 kg 标签），内圈 `fuel_time/60` 0..60 min（6°/min，2 min / 10 min，`fuel_time<0` 时隐藏），中心 `fmt(fuel,0)` kg + `fuel_time_text` + `TIME`，黄色三角形当前值指针；外/内 rim 用 Circle。 |

## 告警变色（`colorExpression`，未告警保持原色）

| 告警 | 表达式变量 | 变红对象 |
|---|---|---|
| 超速 | `alert_overspeed` | 左速度环带、值框、指针、主数字、小标签、accent |
| AOA | `alert_aoa` | 滚转指示器（左右地平线段） |
| 失速 | `alert_stall`（`StallWarnLevel>0`，L1/L2 均红） | 俯仰梯左右环 |
| 下降率 | `alert_sinkrate` | 右高度环带、值框、指针、主数字、小标签、accent |

- 红色 `#FFFF3B3B`；W、FPM、顶部航向、燃油表不随告警变色。
- 告警变量由引擎 `HudRuntimeState` 填入，触发阈值/延时与老版本共用同一评估器（超速 IAS/Mach、AOA、失速 L1/L2、下降率 `SinkRateAlert = !PullUpAlert && sinkNow`）。
- 与老 HUD 的显示差异：本布局为**常亮变色，不闪烁**；失速 L1 也变红（老 HUD 文字 L1 为琥珀、L2 红）；SINK RATE 按用户要求也用红色（老文字为琥珀）。详见 `docs/1.0-acceptance.md` §47（历史文件，v1.0.3 已清理，git 历史可查）。

## 共享控制（官方 HUD 元素页 / 角色绑定）

- 本布局**不再自带控件、总开关或独立 FFR MFD 页**；所有元素开关来自 `configs/control/official-control-layout.json` 的共享控制集，官方 MFD 为 1.0 六页结构（快捷/显示/数值/功能/记录/键位），共享开关在 显示 的二级页里（共 29 个控件），原 `ffr-31mr` 页已合并进官方共享 MFD。
- 布局 `bus.bindings` 只用 role：`master`→`layout`（官方 `show_hud` 总开关）、`fpm`→`module:sci.fpm`、`pitch_ladder`→`module:sci.pitch`、`horizon`→`unit:sci.horizon.`、`heading`→`module:sci.heading`、`speed`→`module:sci.speed`、`alt`→`module:sci.alt`、`fuel`→`module:sci.fuel`、`w`→`unit:sci.reticle.w`。
- 告警变色改由共享告警开关门控：`show_alert_overspeed` / `show_alert_aoa` / `show_alert_stall` / `show_alert_sinkrate` 与 `alert_*` 相与；关闭某告警只停止变色、不隐藏元素。其余共享开关（航向/速度/高度/燃油等）按 role 隐藏对应模块/unit；本布局没有的元素（数据块、导航、击落播报、坡度盘等）的开关只改总线值、**不影响 FFR 显示**。视图专属行（高度带雷达、配置调试=布局1；玩家名=布局2）在本布局下灰显「当前布局未使用」。
- 备注全局 `hud-bus-remarks.json`；项目导出经 layout.bus.remarks 携带并合并。

## MFD 联动

- **生效**：显示→显示开关/姿态元素/告警显示等二级页的共享开关（`show_hud` / `show_fpm` / `show_pitch_ladder` / `show_horizon` 等）；座舱/机头/地面隐藏等全局开关。
- **生效**：速度/长度单位（knots/imperial 时速度/高度环按物理刻度换算，IAS/ALT 数值与刻度用对应单位；燃油仍 kg）、滚转耦合（`rollCoupleMode`/`rollCoupling`）、`fpmTrim`、`pitchzero`/`bankSign`/`bankTrim`/`pitchSign`、`ladderOffset`、`yoff`。
- **生效**：`aimRmb`（右键瞄准；本布局已有瞄准布局：W/滚转指示器下移，俯仰梯左右外移）；`tapeRadar`/`radarAltUnit` 仍不生效（本布局没有雷达高度元素，MFD 灰显）；`configDebug`（classic 专属灰显）。
- **瞄准布局（aim）**：`aim_blend` 来自 `opt.ZoomBlend`（0→1 平滑）；`sci.reticle` aim y +7.5°；`sci.pitch` 左右半环 aim X ±4.0°；其它模块（航向/速度/高度/燃油/FPM/编队 cues）保持原位。
- 实现：`HudProjectRenderer` role→target 显隐 + `sci.*` 的 `visibleExpression`/`colorExpression` + 官方 `show_hud` 总清屏。

## AHRS 标识位置

- 布局文件新增 `sourceLabel: { offsetX: -37.5, offsetY: 20.5 }`：把 AHRS 源标识（`AHRS GAME` / `AHRS EST`）移到**左下角**（约 40px, 660px）；其它布局未配置时保持默认（屏幕中心右下 9°/7.8°）。

## 使用

- 编辑器：「文件 → 导入布局…」→ 官方布局 **FFR-31MR/D**；或「新建 HUD 项目…」→ 布局来源 **FFR-31MR/D**。
- CLI：`WtHud.Editor.exe --apply-style FFR-31MR-D --dir <数据目录>`（切换前自动备份，`hud-config.json` 不改动）；或把整个文件夹作为自定义布局导入。
- 需要带 `colorExpression`、`RingTape.labelOffsetDeg` / `tickOrientation` / `rotationExpression` 的 1.0 引擎（本次源码 `693b6bd` 之后）。旧引擎请先更新。

## 预览说明

`preview.png` 为 1280×720 默认遥测 + `WT_PREVIEW_ENDURANCE=368` 样张（燃油 4100 kg / 6:08）。实机显示 8111 的当前 `fuel`、`fuel_time`（由 `EnduranceSeconds` 估算）与实时告警状态。
