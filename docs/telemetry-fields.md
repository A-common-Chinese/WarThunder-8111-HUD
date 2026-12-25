# 遥测字段暴露与工作台字段对照表（8111）

本页说明 2026-12 新增的“8111 字段全量暴露给工作台”能力。目标：不改动任何已有布局，只把 `/state`、`/indicators` 中航空相关字段与 `/map_obj.json` 的当前 POI 坐标做成可搜索、可查询的表达式变量，并给工作台提供 `full` / `modern` 预览 fixture。

## 1. 数量与范围

| 来源 | 说明 |
|---|---|
| `/state` | 19 个固定字段（`valid`、`IAS/TAS/M/H/Vy/AoA/AoS/Ny/Wx/Mfuel/Mfuel0/gear/flaps/airbrake/aileron/elevator/rudder/radio_altitude`）+ 12 个发动机编号族（每族 1..4）：`throttle`、`rpm`、`thrust`、`manifold`、`oilTemp`、`waterTemp`、`power`、`efficiency`、`mixture`、`radiator`、`magneto`、`pitch`。 |
| `/indicators` | 78 个航空相关字段：起落架/襟翼/减速板状态与灯、G 表、高度表/升降速度/罗盘/时钟、油压/水温/缸头温度/燃油压力、转速/油门表、武器/告警灯 `blister1..16`、弹药计数、后掠翼、多通道脚蹬等。 |
| 原有敏感量（现已暴露） | `aileron/elevator/rudder`、`trimmer`、`stickAilerons/stickElevator/pedals`、`ammo1..4` — 之前只进飞行记录/快照，现在配置表达式可用。 |
| 聚合量 | `engineCount`、`throttleMax`、`rpmMax`、`thrustTotal`（由 `/state` 发动机族派生；缺失=Missing）。 |
| POI（地图） | `/map_obj.json` 的 `point_of_interest`：`poiX`、`poiY`（0..1 归一化地图坐标）、`poiValid`（是否存在）。仅当前 POI；无高度；多个瞄准点/路径点不单独列出。 |
| 地形 AGL（**可选离线地图模块**） | 独立 `WtHud.OfflineMap` 程序经 `<data>\agl-feed.json` 提供：`terrainElevation`（当前地形高程，m）、`terrainAgl`（地形估算 AGL = H − terrainElevation，m）、`agl`（单一生效 AGL 变量，米：真实雷达高度优先（按 `radarAltUnit` 换算）；真实雷达消失后保持最后值 400 ms，再切 `terrainAgl`）、`aglSource`（`radio`（含保持期）/ `terrain`）。未安装/未运行模块时 `agl` 退回真实雷达或 Missing；不改现有布局。雷达高度带、`radio_alt_value`、PULL UP、AOA 地面判断、记录统一读该变量；**PULL UP 对雷达/地形 AGL 使用同一阈值**；**SINK RATE 改为下降率超过阈值即告警（取消 `AltM < 500` 门限）**。 |

合计 **211 个变量名**（原有 57 个名字 + 新增 146 个 + POI 3 个 + 地形 AGL 4 个 + 派生 iasAccel 1 个），分 9 组：

| 分组 key | 显示名 | 数量 |
|---|---|---:|
| core | 核心飞行 | 34 |
| map | 地图、POI 与地形 | 7 |
| engine | 发动机 | 66 |
| config | 构型与告警灯 | 21 |
| gauges | G 表与传统仪表 | 19 |
| controls | 操纵与配平 | 17 |
| weapons | 武器与告警灯 | 25 |
| derived | 聚合与派生 | 10 |
| meta | 状态与能力 | 12 |

**过滤**：`army` 与地面载具专属字段（`stabilizer`、`gear_neutral`、`has_speed_warning`、`driving_direction_mode`、`cruise_control`、`lws`、`ircm`、`roll_indicators_is_available`、`first_stage_ammo`、`crew_total/current/distance`、`gunner_state`、`driver_state`）不暴露。未知的新字段也不自动进表，只在诊断里查看。

## 2. 命名规则

- **旧名字**（`ias`、`tas`、`mach`、`alt`、`gear`、`flaps`、`fuel`…）保持原样，布局零改动。它们作为兼容别名，默认指向 `/state` 或原来源。
- **新字段一律带来源后缀**：
  - `<概念>.state` 来自 `/state`，如 `throttle1.state`、`oilTemp1.state`、`power1.state`、`mach.state`、`gear.state`、`fuel.state`、`aileron.state`；
  - `<概念>.indicators` 来自 `/indicators`，如 `throttle1.indicators`、`mach.indicators`、`gear.indicators`、`gMeterMax.indicators`、`wingSweep.indicators`、`ammo1.indicators`。
- **同名成对**（重复变量）：`mach.state` / `mach.indicators`、`gear.state` / `gear.indicators`、`flaps.state` / `flaps.indicators`、`airbrake.state` / `airbrake.indicators`、`fuel.state` / `fuel.indicators`、`throttle1..3.state` / `throttle1..3.indicators`、`rpm1.state` / `rpm1.indicators`、`waterTemp1.state` / `waterTemp1.indicators` 等。
- **POI 坐标**（`/map_obj.json`，无 `.state`/`.indicators` 后缀）：`poiX`、`poiY`、`poiValid`；不是 `telemetry` 轮询里的 `/state`/`/indicators` 字段，而是地图轮询附带。
- **地形 AGL**（可选 `WtHud.OfflineMap` 模块 feed）：`terrainElevation`、`terrainAgl`、`agl`、`aglSource`；模块未运行/缓存未加载/过期时为 Missing，`agl` 回退真实 `radioAlt` 或 Missing。
- 表达式词法允许**一个点后缀**（`名称.state` / `名称.indicators`）；`mach.nope` 会在编译期被拒绝。

## 3. 单位与缺失

- 统一规范单位，见字段对照表“单位”列；`/state` 的 0..1 比例量（`gears`/`flaps`/`throttle`/`airbrake_indicator`/`airbrake_lever`/`flaps_indicator`）已×100 换算为 `%`，原始 0..1 在说明列注明；`/indicators speed` 从 m/s ×3.6 换算为 `km/h`。
- 原始仪表值（`oilPressure`、`waterTemp`、`fuelPressure`、`fuel` 仪表、`altimeterHour` 等）量纲随机型不同，保留原始值并在说明列标“原始值（未换算）”；不要和 `/state` 的 kg/°C 直接等同。
- **缺失 = Missing**，不是 0；`ammoN.indicators` 遇到 `-1` 按 Missing；`wingSweep.indicators` 可能返回数值或文本。
- **POI**：`poiX`/`poiY` 为地图归一化坐标（0..1；`x` 向东、`y` 向南），不是米；无 POI 时 `poiValid=false`、`poiX/poiY=Missing`。8111 只暴露**当前** `point_of_interest`（`color` 是红色、与敌机/bombing_point 同系，必须按 `type=="point_of_interest"` 识别；切换 POI 到某路径点后坐标跟着变；多路径点不单独出现），且没有高度/z。
- **地形 AGL / 有效 AGL 数据流**：`terrainElevation`/`terrainAgl` 来自本机转换的地形栅格（air_afghan 实测：4096² int16 米，双线性采样 `col=x·W−0.5,row=y·H−0.5`，与 `H−radio_altitude` 残差均值≈0、标准差≈1.8 m；无垂直基准偏移）。主程序每帧由 `EffectiveAglResolver` 解析**一个** `EffectiveAglM` + `AglSource` 并写进快照：真实雷达（换算为米）→ 消失后保持最后值 400 ms → 离线模块 `terrainAgl` → Missing；换机型/快照无效时清零保持。告警、雷达高度带、`radio_alt_value`、AOA 地面判断、记录统一读该变量：PULL UP 同阈值；SINK RATE 改为只看 `Vy < -阈值`（无高度门限）。只含地形表面（不含树冠/建筑/障碍物），是 AGL 估算而非雷达高度计；只支持本地已转换的地图（首版 Afghanistan）。模块 feed 缺失/超过 2 秒未更新 → 地形字段 Missing，`agl` 退回真实雷达或 Missing。
- 预览 fixture 与实时 8111 都走同一个 `TelemetryParser`，原始字段名与字段对照表一一对应。

## 4. 工作台使用

1. 打开编辑器 → 菜单“引擎工作台”→“遥测字段…”，或工作区标签页“遥测字段”。
2. 主列表按 9 个分组折叠显示 **变量名**（不显示原始字段/单位）；顶部支持搜索变量名/中文名/说明，并按分组、来源（`/state` / `/indicators` / 派生）筛选。
3. 点条目右侧 `ⓘ`（或右键“查看原始字段 / 单位”、或工具栏“查所选字段”）打开非模态弹窗 **字段对照表**，搜索框自动填入该变量并定位高亮；弹窗内也可按变量名、原始输出（如 `/state M`）、单位、说明搜索，并按来源/分组筛选。
4. 双击主列表条目 / 弹窗表格行可复制变量名；“复制变量名”按钮作用在选中项。
5. 预览页“数据样本”下拉：`full · 完整双源`（默认；全部新字段与 POI 有示例值）、`modern · 现代喷气`（只有 `/state` 发动机族 + 稀疏 `/indicators`，用来验证 Missing/不可用）、`default · 保留旧预览数值`。命令行为 `WT_PREVIEW_FIXTURE=full|modern|default`。

## 5. Fixture 文件

`configs/telemetry-fixtures/`：

| 文件 | 内容 |
|---|---|
| `full.state.json` / `full.indicators.json` | 双发喷气；`/state` 42 键（含 1/2 号发动机、无 3/4 号——验证缺失），`/indicators` 97 键（G 表、灯位、时钟、弹量、油压、后掠翼、ammo_counter4=-1 哨兵等） |
| `full.poi.json` | `/map_obj.json` 的 `point_of_interest` 原始对象（实测捕获：`x=0.540877, y=0.5965`，当前 POI 指向第一个路径点）；供 `poiX/poiY/poiValid` 样例值 |
| `full.terrain.json` | 离线地图模块字段的样例（`mapId=air_afghan, terrainElevationM=1606.7, terrainAglM=3153.3`，来自 2026-12-22 实机校准点；非实时数据）；`full` 同时带 `radio_altitude`，所以 `agl` 取 radio、`aglSource=radio`，`terrainAgl` 为样例值 |
| `modern.state.json` / `modern.indicators.json` | 同状态但只带 27 个 `indicators` 键（无 compass/G 表/传统仪表）；验证现代喷气下大量字段 Missing；无 `.poi.json`/`.terrain.json` → POI 与地形字段 Missing/false |

fixture 为原始 8111 JSON 键名，不是预烘焙快照；修改 fixture 即可测试解析、单位换算与缺失行为。

## 6. 代码位置

- 字段注册表/分组/说明：`src/WtHud.Core/Customization/HudFieldCatalog.cs`
- 求值与映射：`src/WtHud.Core/Customization/HudFields.cs`
- 词法（点后缀）：`src/WtHud.Core/Customization/HudExpression.cs`
- 原始值存储：`src/WtHud.Core/Telemetry/TelemetrySnapshot.cs`、`src/WtHud.Core/Telemetry/TelemetryParser.cs`
- POI 解析：`src/WtHud.Core/Telemetry/PoiMarkers.cs`、`src/WarThunderHud/Telemetry/MapData.cs`（`MapData.PointOfInterest`）；实时循环 `Program.cs` 通过 `snap.WithPoi(...)` 附加；preview/MCP fixture 读可选 `{fixture}.poi.json`
- 可选离线地图模块：`tools/offline-map/`（独立 `WtHud.OfflineMap.exe`，不进 WtHud 解决方案/本体包）；WtHud 侧只读 feed：`src/WarThunderHud/Telemetry/AglFeed.cs`（`AglFeedReader`，默认 `<data>\agl-feed.json`，环境变量 `WTHUD_AGL_FEED`）；`EffectiveRadioAltM` 增加 terrain 兜底；`TelemetrySnapshot.TerrainElevationM/TerrainAglM/TerrainMapId` + `WithTerrain(...)`。地形栅格与转换器不随本体/模块包分发，用户在本地生成到 `<data>\terrain\`。
- 预览 fixture：`src/WarThunderHud/Program.cs`（`LoadPreviewFixture` / `WT_PREVIEW_FIXTURE`）、`configs/telemetry-fixtures/`
- 工作台：`src/WtHud.Editor/EditorWindow.TelemetryFields.cs`、`EditorWindow.xaml`（“遥测字段”标签页、预览“数据样本”下拉）
- 机器可读目录：`docs/expression-catalog.json`；MCP `get_catalog` 附带 `fieldGroups` 与 `fieldReference`（name/raw/unit/group/desc）。

## 7. MCP 里的表达式辅助

- `get_catalog.fieldReference` 与工作台字段对照表同源（`HudFieldCatalog`）：`name / group / label / raw / unit / desc / stability`，共 211 条；`fields` 为完整变量名单，`fieldGroups` 为 9 组。
- **`eval_expression`**：`{expression, fixture?: "full"|"modern"|"default", variables?: {...}}`，用与 HUD 相同的 `HudExpression` 编译器和真实 fixture 快照只读试算，返回 `{ok, type, value, text, missing}` 或 `{ok:false, stage:"compile"|"evaluate", error, position}`。时钟、运行时默认量、常用显示变量自动提供；`variables` 可覆盖/追加（如 `{"gear_down": true}`）。写表达式前先试算，再 `apply_json_patch` → `validate_draft` → `render_preview`。
- **`render_preview` 的 `fixture`**：`full`（默认；新字段有样例值）/`modern`（验证 Missing）/`default`（旧预览数值，新字段 Missing）。MCP 草稿预览会通过 `WT_PREVIEW_FIXTURE` 使用同一批 `configs/telemetry-fixtures`；运行时在 draft 数据目录、运行时根目录、`configs/telemetry-fixtures` 中按顺序查找 fixture。
- `get_guide` §5 已重写：211 字段分组/命名/单位/Missing/POI/地形 AGL、`eval_expression` 用法、fixture 预览与常见写法。`scripts/mcp-smoke.py` 覆盖 17 个工具、211 `fieldReference`、`eval_expression`（full/modern/编译错误/POI/地形 AGL）与 `render_preview(fixture=...)`。
- POI 样例：`full.poi.json` 提供 `poiX=0.540877, poiY=0.5965`；`modern`/`default` 无 POI，`poiValid=false`、`poiX/poiY=Missing`。
