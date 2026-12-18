# 经典功能占位符（中性极简）

新建 HUD 项目的默认起点：**自动带齐布局1（经典）的全部 17 个功能模块**，用一套中性极简的占位图形/读数呈现；不是经典外观的克隆，也不是空白工程。占位符直接接真实遥测/表达式/控件总线，原样可运行；后续逐个替换为自己的模块即可。

## 覆盖的经典功能（17 个占位模块）

| 经典模块 | 占位模块 id | 占位内容 |
|---|---|---|
| heading | `ph.heading` | `HDG 000°` + 航向线 + 中心刻度 |
| bankScale | `ph.bankScale` | `BNK 0°` + 小刻度线 |
| speedTape | `ph.speedTape` | `IAS 000 KM/H`（随单位制）+ 竖线占位 |
| altTape | `ph.altTape` | `ALT 0000 M`（随单位制）+ 竖线占位 |
| speedAlerts | `ph.speedAlerts` | `SPD ALERT` 占位，超速/失速时变红并显示 `OVERSPEED` / `STALL` |
| pitchLadder | `ph.pitchLadder` | `PITCH +0.0°` + 4 条短横线占位 |
| horizon | `ph.horizon` | 中性地平线（支持 `-bank_coupled` 滚转）+ `HORIZON` 标注 |
| fpm | `ph.fpm` | 圆圈 + `FPM` 标注，按 `fpm_aos_sign/aoa/fpm_trim` 偏移 |
| noseRef | `ph.noseRef` | 中心十字 + `NOSE` 标注 |
| dataBlock | `ph.dataBlock` | `DATA BLOCK` 读数块：IAS/TAS/MACH、ALT/RADAR、AOA/G/V-S、GEAR/FLAPS/AIRBRAKE、FUEL/ELAPSED |
| bottomAlerts | `ph.bottomAlerts` | `ALERTS OK`；有告警时列出 `OVERSPEED/STALL/PULLUP/SINKRATE/BINGO/AOA/NOTICE` 并变红 |
| edgeReturn | `ph.edgeReturn` | `EDGE —`；告警时 `EDGE ←/↑/...` 变红 |
| navFriendly | `ph.navFriendly` | `NAV AF ...`（`nav_friendly`，无数据时 `—`） |
| navEnemy | `ph.navEnemy` | `NAV AF! ...`（仅 `nav_enemy` 文本读数，不添加敌方位置标记） |
| navUnits | `ph.navUnits` | `NAV UNITS ...`（无数据时 `—`） |
| formation | `ph.formation` | `FORMATION ON/OFF · GUIDE/NO GUIDE` 编队核心状态占位 |
| classic.formation | `ph.classicFormation` | `HDG / TGT 速度 / TGT 坡度 / LEAD / WING` 编队文本提示 |

- 所有 `source` = `placeholder`，模块 `name` 前缀「占位符 ·」，`description` 记录对应经典模块；编辑器结构树可直接看到。
- 布局总线（`layout.bus`：master/fpm/heading/pitch_ladder/horizon/bank_scale/nose_ref/data_block/speed/alt/nav/edge）与 `formation.only.keep` 已按新模块 id 重建；面板开关、仅显示编队、目标提示等行为照常。
- 颜色：`hud-color.hudcolor` 是一套中性浅白/冷灰配色；可在编辑器改主题，或把整个占位模块换成自己的。
- **不是成品皮肤**：作用是把「功能清单 + 基础读数/占位图形」先给到新项目，避免从 0 开始；视觉可随意重做。

新建时选择：`文件 → 新建 HUD 项目…` → 布局来源默认「功能占位符 · 经典全功能（推荐）」。

验证：`WtHud.exe projectvalidate <数据目录>` → `placements=17 modules=17 errors=0`；`preview` 正常（`preview.png`）。
