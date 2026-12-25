# WtHud 表达式参考

本文档是 HUD 自定义表达式的完整参考，面向需要精确字段、单位和函数行为的用户。
随包速查版见 `公式速查卡.md`；机器可读目录见 `docs/expression-catalog.json`。

## 1. 适用范围

表达式可用于：

- 槽位的显示公式
- 模块/元素/槽位的显隐条件
- 文本覆盖中的表达式

表达式在每次渲染/求值时执行，不能读写文件、网络、系统时间或修改游戏状态。

## 2. 词法

- 数字：`1`、`-2.5`、`0.5`
- 字符串：`'km/h'`（单引号）
- 字段：`ias`、`ny`、`heading`；带来源后缀的字段：`mach.state`、`mach.indicators`、`throttle1.state`、`gMeterMax.indicators`（新字段统一以 `.state` / `.indicators` 标明 8111 端点，完整清单见 `docs/telemetry-fields.md`）
- 函数：`round(ny, 1)`
- 运算符：`+ - * / %`、`< <= > >= == !=`、`&& || !`
- 三元：`条件 ? 真值 : 假值`
- 括号：`(` `)`
- 分隔符：`,`

## 3. 类型

| 类型 | 说明 |
|---|---|
| number | 数值 |
| bool | 布尔 |
| text | 文本 |
| missing | 缺失值；数值上下文按 0，布尔上下文按 false，文本上下文按空文本 |

数字和布尔在需要时可互相转换；文本用于字符串拼接或显示。

## 4. 字段

字段值使用快照原始单位，显示单位由槽位配置决定。

| 字段 | 别名 | 类型 | 单位 | 说明 |
|---|---|---|---|---|
| `ias` | iasKmh | number | km/h | 指示空速 |
| `tas` | tasKmh | number | km/h | 真空速 |
| `mach` | - | number | Mach | 马赫数 |
| `alt` | altM | number | m | 海拔高度 |
| `radioAlt` | radioAltM | number? | m | 无线电高度，无数据时为空 |
| `vy` | vyMs | number | m/s | 垂直速度 |
| `accel` | - | number | m/s² | 纵向加速度，由 TAS 历史计算；仅运行时注入 |
| `aoa` | aoaDeg | number | deg | 迎角 |
| `aos` | aosDeg | number | deg | 侧滑角 |
| `ny` | gLoad | number | G | 法向过载 |
| `rollRate` | rollRateDegS | number | deg/s | 滚转角速度 |
| `heading` | headingDeg | number | deg | 航向 |
| `pitch` | pitchDeg | number? | deg | 俯仰角，无姿态时为空 |
| `bank` | bankDeg | number? | deg | 坡度，无姿态时为空 |
| `flightPathAngle` | - | number | deg | 航迹角 |
| `iasAccel` | - | number | m/s² | IAS 短窗加速度（派生，运行时注入；预测 VNE 用） |
| `fuel` | fuelKg | number | kg | 剩余燃油 |
| `fuel0` | fuel0Kg | number | kg | 初始燃油 |
| `fuelFrac` | - | number | 0..1 | 剩余燃油比例 |
| `gear` | gearPercent | number | % | 起落架放下比例 |
| `flaps` | flapsPercent | number | % | 襟翼放下比例 |
| `airbrake` | airbrakePercent | number | % | 减速板打开比例 |
| `vne` | vneMs | number? | m/s | 不可超过速度 |
| `turnRate` | turnRateDegS | number? | deg/s | 转弯角速度 |
| `elapsed` | elapsedSeconds | number | s | 本局已用时间 |
| `seq` | - | number | - | 快照序号 |
| `aoaIndexer` | - | number? | - | AOA 指示器原始读数 |
| `valid` | - | bool | - | 遥测是否有效 |
| `inflight` | - | bool | - | 是否在飞行中 |
| `hasHeading` | - | bool | - | 是否有航向数据 |
| `stateValid` | - | bool | - | 状态接口是否有效 |
| `indicatorsValid` | - | bool | - | 指示器接口是否有效 |
| `hasNativeAttitude` | - | bool | - | 是否有原生姿态 |
| `hasAmmo` | - | bool | - | 是否有弹药数据 |
| `hasFuelIndicator` | - | bool | - | 是否有燃油指示器 |
| `hasAltimeterIndicator` | - | bool | - | 是否有高度表 |
| `hasVariometer` | - | bool | - | 是否有升降速度表 |
| `vehicle` | vehicleType | text | - | 机型内部名称 |

## 5. 函数

| 函数 | 返回 | 说明 | 示例 |
|---|---|---|---|
| `abs(1)` | number | 绝对值 | `abs(vy)` |
| `floor(1)` | number | 向下取整 | `floor(ias)` |
| `ceil(1)` | number | 向上取整 | `ceil(ias)` |
| `sqrt(1)` | number | 平方根 | `sqrt(2)` |
| `sign(1)` | number | 符号：-1 / 0 / 1 | `sign(vy)` |
| `min(1..n)` | number | 最小值 | `min(ias, tas)` |
| `max(1..n)` | number | 最大值 | `max(ny, 0)` |
| `clamp(3)` | number | 限制到闭区间 | `clamp(ny, -5, 12)` |
| `pow(2)` | number | 幂 | `pow(2, 3)` |
| `round(1..2)` | number | 四舍五入，第二位为小数位 0..8 | `round(ny, 1)` |
| `fmt(1..2)` | text | 数字格式化为文本，第二位为小数位 0..8，默认 2 | `fmt(ias, 0)` |
| `str(1)` | text | 转为文本 | `str(ny)` |
| `upper(1)` | text | 转大写 | `upper(vehicle)` |
| `lower(1)` | text | 转小写 | `lower(vehicle)` |
| `len(1)` | number | 文本长度 | `len(vehicle)` |

### 函数行为说明

- `round(x, n)`：四舍五入，`n` 为小数位，范围 0..8，默认 0
- `fmt(x, n)`：数字转文本，`n` 为小数位，范围 0..8，默认 2；文本输入原样返回
- `clamp(x, min, max)`：限制到闭区间
- `min/max`：至少 1 个参数，可传多个
- `len(text)`：文本长度
- `if` 不是函数；条件请使用 `条件 ? 真值 : 假值`

## 6. 运算优先级

从高到低：

1. 括号、函数调用
2. `!`、一元负号
3. `* / %`
4. `+ -`
5. `< <= > >=`
6. `== !=`
7. `&&`
8. `||`
9. `? :`（右结合）

建议复杂表达式加括号，避免歧义。

## 7. 错误与回退

- 源文本长度上限 2048 字符
- AST 节点数上限 256
- 嵌套深度受限
- 未知字段/函数、参数个数错误、类型错误、除零等会抛出求值错误
- 渲染层捕获错误并回退默认值，不会中断 HUD

## 8. 示例

```text
G 值保留 1 位
round(ny, 1)

G 值状态
ny > 9 ? 'HIGH' : ny < -2 ? 'LOW' : 'OK'

速度与单位
fmt(ias, 0) + ' km/h'

马赫数保留 2 位
round(mach, 2)

航向归一化到 0..360
(heading % 360 + 360) % 360

低高度告警显示
radioAlt < 100 && vy < -3

只在飞行中显示
inflight
```

## 9. 维护约定

- `docs/expression-catalog.json` 是字段和函数的机器可读目录
- 修改引擎函数或字段时，应同步更新目录和本文件
- `公式速查卡.md` 面向用户，保持简洁；本文件保留完整签名与行为说明


## 遥测字段来源与字段对照表

2026-12 起，8111 的 `/state` 与 `/indicators` 中除地面载具专属字段外的航空字段全部暴露给表达式与编辑器工作台（共 211 个名字、9 个分组，含 `/map_obj.json` 的当前 POI 坐标与可选离线地图模块的地形 AGL）：

- **旧名字全部保留**：`ias`、`tas`、`mach`、`alt`、`gear`、`flaps`、`fuel`… 的单位与行为不变；这些名字是兼容别名，指向 `/state`（或原来源）的默认值。
- **新字段带来源后缀**：`<概念>.state` 来自 `/state`（如 `throttle1.state`、`oilTemp1.state`、`aileron.state`、`mach.state`）；`<概念>.indicators` 来自 `/indicators`（如 `throttle1.indicators`、`mach.indicators`、`gear.indicators`、`gMeterMax.indicators`、`wingSweep.indicators`、`ammo1.indicators`）。同名成对（`mach.state` / `mach.indicators`、`throttle1.state` / `throttle1.indicators`、`gear.state` / `gear.indicators` 等）可直接互换比较。
- **缺失值 = Missing**（不是 0）；`ammoN.indicators` 在 8111 返回 `-1` 时也为 Missing；`wingSweep.indicators` 可能是数值或字符串。
- **单位**：`/state` 的 0..1 指示量（`gears` / `flaps` / `throttle` / `airbrake_indicator` / `airbrake_lever` / `flaps_indicator`）已×100 换算为 `%`；`/indicators speed` 由 m/s ×3.6 换算为 `km/h`；`/state` 的 `thrust N, kgs` 以 `kgf` 标注。其余仪表原始量（油压、水温、燃油表、后掠翼等）在字段对照表的说明中注明“原始值（未换算）”。
- **工作台**：编辑器 → “引擎工作台”→“遥测字段…”（或工作区“遥测字段”标签页）按 9 个分组浏览并可搜索变量名；主列表只显示变量名。点每项右侧 `ⓘ` 或“字段对照表…”打开可搜索弹窗，查看 **变量名 ↔ 原始输出（`/state M`、`/indicators mach`）↔ 单位 ↔ 分组 ↔ 说明**；双击条目复制变量名。
- **预览 fixture**：工作台“HUD 预览”的“数据样本”可选 `full · 完整双源`（默认；两份原始 JSON 都填满）、`modern · 现代喷气`（仅 `/state` 发动机族 + 稀疏 `/indicators`，用于查看 Missing/不可用）与 `default`（保留旧预览数值）。`WtHud.exe preview` 对应环境变量为 `WT_PREVIEW_FIXTURE=full|modern|default`；fixture 文件位于 `configs/telemetry-fixtures/`，与实时 8111 共用同一个 `TelemetryParser`；可选 `full.poi.json` 给 POI 字段提供样例，`full.terrain.json` 给地形 AGL 字段提供样例（仅 full）。
- **地图 POI**：`poiX`、`poiY` 是 `/map_obj.json` 中 `type=="point_of_interest"` 的当前 POI（火控/CCRP/GNSS 瞄准点）的 0..1 归一化地图坐标（`x` 向东、`y` 向南，不是米）；`poiValid` 表示当前是否有 POI。无 POI 时 `poiX/poiY=Missing`。8111 只给当前 POI（多路径点不单独列出，切换 POI 后坐标变化），且无高度；对象 `color` 为红色但必须按 `type` 判断。
- **地形 AGL（可选离线地图模块）**：`terrainElevation`（地形高程 m）、`terrainAgl`（地形估算 AGL = H − terrainElevation m）、`agl`（单一生效 AGL 变量，米：真实雷达高度优先（按 `radarAltUnit` 换算）；消失后保持最后值 400 ms 再切 terrainAgl）、`aglSource`（`radio`（含保持期）/ `terrain`）。真实雷达优先，模块只在真实雷达不可用后补地形 AGL；只含地形表面（不含树冠/建筑），是估算不是雷达高度计；无雷达且无模块时 Missing。雷达高度带、`radio_alt_value`、PULL UP、AOA 地面判断与记录统一读该变量；PULL UP 对雷达/地形 AGL 同阈值；SINK RATE 改为下降率超过阈值即告警（取消 `AltM < 500` 门限）。`radioAlt` 仍为真实原始值。
- **过滤**：`army` 本身及地面载具专属字段（`stabilizer`、`crew_*`、`gunner_state`、`driver_state`、`lws`、`ircm`、`first_stage_ammo` 等）不进入暴露目录。

完整的分组计数、字段表与 fixture 说明见 `docs/telemetry-fields.md`；机器可读目录见 `docs/expression-catalog.json`（含 `name` / `raw` / `unit` / `group` / `desc`）。
