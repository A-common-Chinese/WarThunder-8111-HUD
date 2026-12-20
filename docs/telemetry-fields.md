# 遥测字段暴露与工作台字段对照表（8111）

本页说明 2026-12 新增的“8111 字段全量暴露给工作台”能力。目标：不改动任何已有布局，只把 `/state`、`/indicators` 中航空相关字段做成可搜索、可查询的表达式变量，并给工作台提供 `full` / `modern` 预览 fixture。

## 1. 数量与范围

| 来源 | 说明 |
|---|---|
| `/state` | 19 个固定字段（`valid`、`IAS/TAS/M/H/Vy/AoA/AoS/Ny/Wx/Mfuel/Mfuel0/gear/flaps/airbrake/aileron/elevator/rudder/radio_altitude`）+ 12 个发动机编号族（每族 1..4）：`throttle`、`rpm`、`thrust`、`manifold`、`oilTemp`、`waterTemp`、`power`、`efficiency`、`mixture`、`radiator`、`magneto`、`pitch`。 |
| `/indicators` | 78 个航空相关字段：起落架/襟翼/减速板状态与灯、G 表、高度表/升降速度/罗盘/时钟、油压/水温/缸头温度/燃油压力、转速/油门表、武器/告警灯 `blister1..16`、弹药计数、后掠翼、多通道脚蹬等。 |
| 原有敏感量（现已暴露） | `aileron/elevator/rudder`、`trimmer`、`stickAilerons/stickElevator/pedals`、`ammo1..4` — 之前只进飞行记录/快照，现在配置表达式可用。 |
| 聚合量 | `engineCount`、`throttleMax`、`rpmMax`、`thrustTotal`（由 `/state` 发动机族派生；缺失=Missing）。 |

合计 **203 个变量名**（原有 57 个名字 + 新增 146 个），分 8 组：

| 分组 key | 显示名 | 数量 |
|---|---|---:|
| core | 核心飞行 | 34 |
| engine | 发动机 | 66 |
| config | 构型与告警灯 | 21 |
| gauges | G 表与传统仪表 | 19 |
| controls | 操纵与配平 | 17 |
| weapons | 武器与告警灯 | 25 |
| derived | 聚合与派生 | 9 |
| meta | 状态与能力 | 12 |

**过滤**：`army` 与地面载具专属字段（`stabilizer`、`gear_neutral`、`has_speed_warning`、`driving_direction_mode`、`cruise_control`、`lws`、`ircm`、`roll_indicators_is_available`、`first_stage_ammo`、`crew_total/current/distance`、`gunner_state`、`driver_state`）不暴露。未知的新字段也不自动进表，只在诊断里查看。

## 2. 命名规则

- **旧名字**（`ias`、`tas`、`mach`、`alt`、`gear`、`flaps`、`fuel`…）保持原样，布局零改动。它们作为兼容别名，默认指向 `/state` 或原来源。
- **新字段一律带来源后缀**：
  - `<概念>.state` 来自 `/state`，如 `throttle1.state`、`oilTemp1.state`、`power1.state`、`mach.state`、`gear.state`、`fuel.state`、`aileron.state`；
  - `<概念>.indicators` 来自 `/indicators`，如 `throttle1.indicators`、`mach.indicators`、`gear.indicators`、`gMeterMax.indicators`、`wingSweep.indicators`、`ammo1.indicators`。
- **同名成对**（重复变量）：`mach.state` / `mach.indicators`、`gear.state` / `gear.indicators`、`flaps.state` / `flaps.indicators`、`airbrake.state` / `airbrake.indicators`、`fuel.state` / `fuel.indicators`、`throttle1..3.state` / `throttle1..3.indicators`、`rpm1.state` / `rpm1.indicators`、`waterTemp1.state` / `waterTemp1.indicators` 等。
- 表达式词法允许**一个点后缀**（`名称.state` / `名称.indicators`）；`mach.nope` 会在编译期被拒绝。

## 3. 单位与缺失

- 统一规范单位，见字段对照表“单位”列；`/state` 的 0..1 比例量（`gears`/`flaps`/`throttle`/`airbrake_indicator`/`airbrake_lever`/`flaps_indicator`）已×100 换算为 `%`，原始 0..1 在说明列注明；`/indicators speed` 从 m/s ×3.6 换算为 `km/h`。
- 原始仪表值（`oilPressure`、`waterTemp`、`fuelPressure`、`fuel` 仪表、`altimeterHour` 等）量纲随机型不同，保留原始值并在说明列标“原始值（未换算）”；不要和 `/state` 的 kg/°C 直接等同。
- **缺失 = Missing**，不是 0；`ammoN.indicators` 遇到 `-1` 按 Missing；`wingSweep.indicators` 可能返回数值或文本。
- 预览 fixture 与实时 8111 都走同一个 `TelemetryParser`，原始字段名与字段对照表一一对应。

## 4. 工作台使用

1. 打开编辑器 → 菜单“引擎工作台”→“遥测字段…”，或工作区标签页“遥测字段”。
2. 主列表按 8 个分组折叠显示 **变量名**（不显示原始字段/单位）；顶部支持搜索变量名/中文名/说明，并按分组、来源（`/state` / `/indicators` / 派生）筛选。
3. 点条目右侧 `ⓘ`（或右键“查看原始字段 / 单位”、或工具栏“查所选字段”）打开非模态弹窗 **字段对照表**，搜索框自动填入该变量并定位高亮；弹窗内也可按变量名、原始输出（如 `/state M`）、单位、说明搜索，并按来源/分组筛选。
4. 双击主列表条目 / 弹窗表格行可复制变量名；“复制变量名”按钮作用在选中项。
5. 预览页“数据样本”下拉：`full · 完整双源`（默认；全部新字段有示例值）、`modern · 现代喷气`（只有 `/state` 发动机族 + 稀疏 `/indicators`，用来验证 Missing/不可用）、`default · 保留旧预览数值`。命令行为 `WT_PREVIEW_FIXTURE=full|modern|default`。

## 5. Fixture 文件

`configs/telemetry-fixtures/`：

| 文件 | 内容 |
|---|---|
| `full.state.json` / `full.indicators.json` | 双发喷气；`/state` 42 键（含 1/2 号发动机、无 3/4 号——验证缺失），`/indicators` 97 键（G 表、灯位、时钟、弹量、油压、后掠翼、ammo_counter4=-1 哨兵等） |
| `modern.state.json` / `modern.indicators.json` | 同状态但只带 27 个 `indicators` 键（无 compass/G 表/传统仪表）；验证现代喷气下大量字段 Missing |

fixture 为原始 8111 JSON 键名，不是预烘焙快照；修改 fixture 即可测试解析、单位换算与缺失行为。

## 6. 代码位置

- 字段注册表/分组/说明：`src/WtHud.Core/Customization/HudFieldCatalog.cs`
- 求值与映射：`src/WtHud.Core/Customization/HudFields.cs`
- 词法（点后缀）：`src/WtHud.Core/Customization/HudExpression.cs`
- 原始值存储：`src/WtHud.Core/Telemetry/TelemetrySnapshot.cs`、`src/WarThunderHud/Telemetry/TelemetryParser.cs`
- 预览 fixture：`src/WarThunderHud/Program.cs`（`LoadPreviewFixture` / `WT_PREVIEW_FIXTURE`）、`configs/telemetry-fixtures/`
- 工作台：`src/WtHud.Editor/EditorWindow.TelemetryFields.cs`、`EditorWindow.xaml`（“遥测字段”标签页、预览“数据样本”下拉）
- 机器可读目录：`docs/expression-catalog.json`；MCP `get_catalog` 附带 `fieldGroups` 与 `fieldReference`（name/raw/unit/group/desc）。

## 7. MCP 里的表达式辅助

- `get_catalog.fieldReference` 与工作台字段对照表同源（`HudFieldCatalog`）：`name / group / label / raw / unit / desc / stability`，共 203 条；`fields` 为完整变量名单，`fieldGroups` 为 8 组。
- **`eval_expression`**：`{expression, fixture?: "full"|"modern"|"default", variables?: {...}}`，用与 HUD 相同的 `HudExpression` 编译器和真实 fixture 快照只读试算，返回 `{ok, type, value, text, missing}` 或 `{ok:false, stage:"compile"|"evaluate", error, position}`。时钟、运行时默认量、常用显示变量自动提供；`variables` 可覆盖/追加（如 `{"gear_down": true}`）。写表达式前先试算，再 `apply_json_patch` → `validate_draft` → `render_preview`。
- **`render_preview` 的 `fixture`**：`full`（默认；新字段有样例值）/`modern`（验证 Missing）/`default`（旧预览数值，新字段 Missing）。MCP 草稿预览会通过 `WT_PREVIEW_FIXTURE` 使用同一批 `configs/telemetry-fixtures`；运行时在 draft 数据目录、运行时根目录、`configs/telemetry-fixtures` 中按顺序查找 fixture。
- `get_guide` §5 已重写：203 字段分组/命名/单位/Missing、`eval_expression` 用法、fixture 预览与常见写法。`scripts/mcp-smoke.py` 覆盖 17 个工具、203 `fieldReference`、`eval_expression`（full/modern/编译错误）与 `render_preview(fixture=...)`。
