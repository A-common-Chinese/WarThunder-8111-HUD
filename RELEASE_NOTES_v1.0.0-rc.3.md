# WtHud 1.0.0-rc.3（Pre-release · 预发布）

> ⚠️ 这是 **1.0.0 的第三个预发布版（Pre-release，rc.3）**，用于验证工作台遥测字段全量暴露、MCP 表达式辅助，以及 rc.2 之后合入的 FFR 构型提示重做、燃油环低续航告警、新建工程经典功能占位符与 MFD 完整种子。不是稳定版；不覆盖 stable 更新通道。反馈请附 `wthud-overlay.log`、布局名与复现步骤。
>
> GitHub 发布：tag **`v1.0.0-rc.3`**，设为 **Pre-release**。rc.2 之后的所有改动均在 `v1.0.0-rc.2..v1.0.0-rc.3` 内；已有布局/样式不会自动改动。

![FFR-31MR/D × 雪风 封面](https://github.com/A-common-Chinese/WarThunder-8111-HUD/blob/engine/1.0/docs/covers/ffr-31mr-d-xuefeng-cover-1920.jpg?raw=true)

## 包内文件与校验

| 文件 | 大小 | SHA-256 |
|---|---|---|
| `WtHud-1.0.0-rc.3-portable-win-x64.zip`（免安装，推荐先试） | 145,175,907 B | `711B538785F9B1E959E5F591614718969AAB404FFF2DF8BF527AEBCC065AADD2` |
| `WtHud-1.0.0-rc.3-setup.exe`（安装器，可覆盖安装） | 7,160,712 B | `DBC96559E9E6CB9EA216F495ADDD166C4008EAB5D47B4345036886B21A7ABF0E` |
| `wthud-dsh-mcp-1.0.0-rc.3.tgz`（DSH MCP 插件，npm 离线兜底） | 104,353 B | `7AA4AEEC65C0D07F16A215980B6206595018EC1FCBF56B96F0FAA76E8F0C3806` |

校验：`Get-FileHash .\WtHud-1.0.0-rc.3-setup.exe -Algorithm SHA256`，或见 Release 附件 `SHA256.txt` / `dist/release-v1.0.0-rc.3/SHA256.txt`。

- 免安装：解压到独立目录 → 运行 `WtHud.exe`。首次运行生成 `data\`；可在编辑器/命令行切到 FFR-31MR/D。
- 安装器：默认装到 `%LocalAppData%\Programs\WtHud`；已有 `%LocalAppData%\WtHud` 的配置与布局保留。
- **只运行一个 WtHud 实例**；重复启动会导致日志占用与热键冲突。
- 便携版内含：WtHud、WtHud.Editor、WtHud.Updater、`mcp\`（MCP 1.0 服务，17 工具）、三套官方布局 + `经典功能占位符`、`configs\telemetry-fixtures\`、文档与预设。

## 1. 工作台：8111 遥测字段全量暴露（203 个变量名 / 8 组）

- **字段目录**：`docs/expression-catalog.json` 与 `get_catalog.fieldReference` 扩到 **203 个变量名**（原有 57 个 + 新增 146 个），分 **8 组**：`core` 核心飞行 34、`engine` 发动机 66、`config` 构型与告警灯 21、`gauges` G 表与传统仪表 19、`controls` 操纵与配平 17、`weapons` 武器与告警灯 25、`derived` 聚合与派生 9、`meta` 状态与能力 12。
- **来源**：`/state`（固定 19 字段 + 12 个发动机族 × 1..4）+ `/indicators`（78 个航空字段）+ 原先仅进快照/记录的舵面、配平、杆量与弹量。**过滤 `army` 与 14 个地面载具专属字段**；未知字段不进目录。
- **命名**：旧名字全部保留（`ias`、`tas`、`mach`、`alt`、`gear`、`flaps`、`fuel`…，兼容别名）；新字段统一带来源后缀：
  - `.state`：`mach.state`、`gear.state`、`flaps.state`、`airbrake.state`、`fuel.state`、`throttle1.state`..`throttle4.state`、`rpm1.state`..`rpm4.state`、`thrust1.state`、`manifold1.state`、`oilTemp1.state`、`waterTemp1.state`、`power1.state`、`efficiency1.state`、`mixture1.state`、`radiator1.state`、`magneto1.state`、`pitch1.state`、`aileron.state`、`elevator.state`、`rudder.state`；
  - `.indicators`：`mach.indicators`、`gear.indicators`、`flaps.indicators`、`airbrake.indicators`、`throttle1..3.indicators`、`rpm.indicators`、`gMeter.indicators` / `gMeterMax.indicators` / `gMeterMin.indicators`、`ammo1..4.indicators`、`wingSweep.indicators`、`blister1..16.indicators`、`weapon1..4.indicators`、`pedals1..8.indicators`、`stickAilerons.indicators`、`trimmer.indicators` 等；
  - 同名成对：`mach.state` ↔ `mach.indicators`、`gear.state` ↔ `gear.indicators`、`throttle1.state` ↔ `throttle1.indicators`、`rpm1.state` ↔ `rpm1.indicators`、`waterTemp1.state` ↔ `waterTemp1.indicators` 等；
  - 聚合：`engineCount`、`throttleMax`、`rpmMax`、`thrustTotal`。
- **单位/缺失**：`/state` 的 0..1 比例量（`gears/flaps/throttle/airbrake_indicator/airbrake_lever/flaps_indicator`）已 ×100 → `%`；`speed.indicators` m/s ×3.6 → `km/h`；油压/水温/燃油表/后掠翼等原始仪表量保留原值并标注“原始值（未换算）”；缺失 = Missing（不是 0），`ammoN.indicators` 的 `-1` 也按 Missing；`wingSweep.indicators` 可为数值或字符串。
- **表达式**：词法支持一个点后缀（`mach.state` / `mach.indicators`）；`mach.nope` 编译期报错。
- **编辑器工作台**：
  - 新标签页 **遥测字段**（菜单 `引擎工作台 → 遥测字段…`）：按 8 组折叠、搜索/分组/来源筛选；**主列表只显示变量名**；双击复制；每项 `ⓘ` / 右键 / “查所选字段” → 打开对照表并定位。
  - **字段对照表**非模态弹窗（菜单 `字段对照表（原始字段 / 单位）…`）：`变量名 | 原始输出 | 单位 | 分组 | 说明`，可搜索 `/state M`、`/indicators mach`、单位、说明，按来源/分组筛选，双击复制变量名。
  - **HUD 预览 → 数据样本**：`full · 完整双源`（默认）/ `modern · 现代喷气` / `default · 保留旧预览数值`；对应 `WT_PREVIEW_FIXTURE=full|modern|default`。
- **Fixture**：`configs/telemetry-fixtures/{full,modern}.{state,indicators}.json`（原始 8111 JSON；full 42 state + 97 indicators 键；modern 42 + 27 键）；`WtHud.exe preview` 与 MCP 都用同一 `TelemetryParser` 解析，已在便携包/安装包中随 `configs\telemetry-fixtures` 分发。
- **文档**：新增 `docs/telemetry-fields.md`；`docs/expression-catalog.json` 203 字段（含 `raw/unit/group/desc`）；`docs/expression-reference.md` 补点后缀/来源说明。

## 2. MCP 表达式辅助：`eval_expression` + `render_preview(fixture)` + guide 重写

- 工具数 **16 → 17**，新增 **`eval_expression`**：用真实 `HudExpression` 编译器和真实 fixture 快照只读试算。
  - 输入 `{expression, fixture?: "full"|"modern"|"default", variables?: {...}}`；默认 `full`；
  - 返回 `{ok, expression, fixture, type, value, text, missing}`；失败返回 `{ok:false, stage:"compile"|"evaluate", error, position}`；
  - 自动提供时钟、运行时默认量（`gear_down`、`gear_transit`、`alert_bingo`、`fuel_time`、`speed_value`、`alt_value`、`aim_blend`、`airfield_*`…）和常用显示变量；`variables` 可覆盖/追加数字/布尔/字符串（如 `{"gear_down": true}`）；支持 203 个字段与点后缀。
- **`render_preview` 新增 `fixture`**：`full`（默认；新字段有样例值）/ `modern`（验证 Missing）/ `default`（旧预览数值）；预览环境传 `WT_PREVIEW_FIXTURE`，返回值与 `lastPreview` 记录 `fixture`；fixture 查找支持 draft 数据目录、运行时根目录、`configs/telemetry-fixtures`，草稿无需复制 fixture。
- **`get_guide §5` 重写**：203 字段/8 组/`.state`/`.indicators` 命名、原始输出/单位/Missing、常见写法（`fmt(throttle1.state,0)+'%'`、`gMeterMax.indicators > 8`、`gear_down ? 'DN' : 'UP'` 等）、`eval_expression` 流程、`render_preview` fixture；`get_catalog.notes` 同步；`get_catalog` 新增 `fieldGroups` 与 `fieldReference`（203 条：`name/group/label/raw/unit/desc/stability`）。
- **内部**：`TelemetryParser` 从 `WarThunderHud` 移到 `WtHud.Core`（同命名空间），运行时与 MCP 共用同一解析器。
- **实测**：`eval_expression("fmt(throttle1.state,0)+'%'", full)` → `96%`；`gMeterMax.indicators` full → `7.8`、modern → `Missing`；MCP 草稿用新字段渲染 `full` → `THR 96% / GMAX 7.8 / SWEEP 35 / AMMO 510`，`modern` → `0.0 / 空 / 0`，`default` 新字段 Missing。
- **DSH 插件**：`@wthud/dsh-mcp` 版本同步 `1.0.0-rc.3`；README/DETAIL 更新为 17 工具；`scripts/mcp-smoke.py` 扩到 **36/36 PASS**。离线安装用本 Release 的 `wthud-dsh-mcp-1.0.0-rc.3.tgz`（或 `plugin_manager install_bundle` 指向该绝对路径）。
  - **npm 已发布**：`@wthud/dsh-mcp@1.0.0-rc.3` → https://www.npmjs.com/package/@wthud/dsh-mcp 。`next` 标签已指向 `1.0.0-rc.3`；`latest` 仍为 `1.0.0-rc.2`，安装请固定版本或使用 `@next`。registry tarball 与 Release 附件 `wthud-dsh-mcp-1.0.0-rc.3.tgz` 逐字节一致（SHA-256 `7AA4AEEC65C0D07F16A215980B6206595018EC1FCBF56B96F0FAA76E8F0C3806`；shasum `dc5d92737f0f3bcbe888601ab1206fc012c14d49`；integrity `sha512-3WQgDpyruYAe3l9KNl8UGKK6T9yyi7y5byAyPJVjIJBrcq19ImxtaMuTSyRPokwRIi4ICC6vdP0QCNQsut5ZEQ==`）。发布经 `acc2007` 浏览器 2FA（EOTP web auth）授权；`npm publish` 返回 202 异步处理，约 2 分钟后可在 registry 查到。

## 3. FFR-31MR/D：构型提示重做 + 燃油环低续航告警

- **`sci.config` 构型提示**（仍 21 units）：按真机俯视参考直接提取机体剪影（135 采样点，剔除挂弹/挂架，保留长机头、座舱、后掠主翼、水平尾翼、双发尾喷口）；仅保留三组简化部件（起落架 3 方框、中央减速板、翼后缘襟翼条带）。
  - 三态语义不变：收起 = FFR HUD 同色 `#F8D6FCF4`；移动 = 黄 `#FFFFD24A` + 标签 `… ....` 2.5Hz 闪烁；展开 = 绿 `#FF5CFF8F` 常亮。
  - 标签移到左侧、右对齐自上而下 `起落架 / 襟翼 / 减速板`，三条引线互不相交；减速板引线按红线示意走左下，模块整体 `offset (-20.0°, +16.5°)`，与右侧燃油环中心 y 对齐。
- **`sci.fuel` 低续航告警**：`alert_bingo`（续航时间 < `bingoFuelSeconds`，默认 180s，可在设置调整）且 `show_alert_bingo` 开启时，**仅内圈 `inner`、内圈描边 `rim.inner`、时间数字 `time`** 变红 `#FFFF3B3B`，以 2.5Hz 闪烁（`animationMin=0.2`、`animationMax=1`）；正常状态颜色不变。修复 FFR fuel 单元 fixed `color` 覆盖 `colorExpression` 的问题。
- 预览变体 `bingo` 设为 `EnduranceSeconds=110`（1:50）以展示有效续航时间红色告警；新增/更新 `ffr-fuel-bingo.png`、`ffr-fuel-normal.png`、`ffr-cfg-*.png` 等截图。

## 4. 新建 HUD / MFD 工程与封面

- **新建 HUD 默认来源「功能占位符 · 经典全功能（推荐）」**：新增 `configs/styles/经典功能占位符`（17 个占位模块 / 42 units，中性极简占位图形，覆盖布局1全部经典功能：heading / bankScale / speedTape / altTape / pitchLadder / fuel / alerts / target / formation / config 等）；模块 id `ph.*`，可逐个替换；`layout.bus`/`formation.only.keep`/中性 `hud-color`/`hud-features` 齐备。
  - 编辑器“新建 HUD 项目”默认选中该风格（仍可选当前副本/官方布局1/2/FFR/文件夹/空白）。
  - **修复新建 1.0 风格工程路径**：新风格直接复制原生 `hud-*` 文件，不再走旧 legacy bridge（此前会压平自定义 units/丢表达式/颜色）。
- **新建 MFD 默认经典完整功能文档**：`MfdDocumentService.NewScratch` 复制官方完整 pages/items/controls/bindings/actions/动态页元数据，仅换新根 ID；旧 MFD 仍先归档 `backup-mfd-*`。
- **封面**：新增 `docs/covers/ffr-31mr-d-xuefeng-cover.png` 与 `-1920.jpg`（FFR-31MR/D × 雪风；HUD 在机头前方、羽化 logo 面板、WtHud 头盔徽标；底图右移 140px、HUD 放大 1.15×）。
- 以上仅影响**新建**工程与文档/封面；已有工程不会自动改动。

## 5. 兼容性、已知限制

- **不迁移/不改写已有布局**：布局1/布局2/FFR 的样式与旧表达式字段保持兼容（原 57 个名字不变）；rc.3 的字段/工作台/fixture 为增量能力。
- **原始仪表量**：油压、水温、缸头温度、燃油表、后掠翼等原始字段量纲随机型不同，保留原始值并标“未换算”；`gMeter*`、`altimeter*`、`compass`、`vario` 等仅部分机型有值，缺失=Missing（fixture `modern` 可验证）。
- **MCP**：`validate_draft` 只做编译级校验，不执行表达式；运行时类型/除零异常在真实渲染里可能静默回退，请用 `eval_expression` 先试算边界值；预览为 2D 合成样例，不连接游戏；`eval_expression` 的运行时变量是默认值，可用 `variables` 覆盖。
- 1.0 自定义模块/图元布局需按新 `HudUnit` 语义校准；AI 草稿不是一键完美复刻，请在编辑器/预览中人工校准。
- 无代码签名证书，SmartScreen 可能提示未知发布者；仅从本仓库 Release 下载。当前为预发布版，更新通道不覆盖 stable。

## 6. 验证

- `WtHud.exe selftest`：**896 PASS**（含 203 字段目录同步、比例换算、聚合、`army`/地面过滤、点后缀词法、旧别名兼容等新增 9 项）。
- `python scripts/mcp-smoke.py`：**36/36 PASS**（17 工具、guide 新章节、203 字段/8 组/`fieldReference`、`eval_expression` full/modern/坏后缀、`render_preview` default full 与 modern、既有回归）。
- **便携包实测**：解压 `WtHud-1.0.0-rc.3-portable-win-x64.zip` 到独立目录 → `selftest` 896 PASS；portable MCP `eval_expression`/`get_catalog`/`get_guide`/`render_preview(full|modern)` 全通过；FFR test data 预览 `default/full/modern/aim` 均 `project=11/11`（prims 986/986/886/986）。
- 安装器、便携包由 `scripts/build-release.ps1 -Version 1.0.0-rc.3` 生成（`dist/release-v1.0.0-rc.3/build-1.0.0-rc.3.log`）；`SHA256.txt` 与上表一致。
- 发布构建源提交：`69fdafe`（二进制 `ProductVersion=1.0.0-rc.3+69fdafe`）。发布包内 `WtHud.exe` SHA-256 `0AC70420…9382`、`WtHud.Editor.exe` `358C58F5…DF12`、`mcp\WtHud.Mcp.exe` `D91345DA…4827`。

## 7. 从 rc.2 升级

- 直接覆盖安装或替换便携目录；`data\` 与已有布局/配置保留。首次启动可按需把新建默认设为「功能占位符 · 经典全功能」，旧工程不变。
- **工作台**：打开编辑器 → “遥测字段”标签页 / “引擎工作台 → 遥测字段…” 查 203 变量；“字段对照表…”弹窗查原始输出与单位；HUD 预览“数据样本”选 `full` / `modern` / `default`。
- **MCP**：把 `mcp\WtHud.Mcp.exe` 升级到本包（或覆盖安装）；DSH 用 `wthud-dsh-mcp-1.0.0-rc.3.tgz` 安装；重启/重载 MCP 连接后工具列表应为 17 个（含 `eval_expression`）。
- 旧 rc.2 的字段/布局使用方式完全兼容；新表达式可逐步迁移到 `.state`/`.indicators` 以区分来源（旧名保持可用）。

---

**AI 草稿是基础，不是完美复刻；精确刻度、弧线、字距请在编辑器/预览中人工校准。**
