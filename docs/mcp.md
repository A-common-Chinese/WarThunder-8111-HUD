# WtHud MCP：参考图 → HUD 模板草稿

第一版 AI 入口是 **MCP（Model Context Protocol）**，首个适配目标是 **DeepSeek Harness（DSH）**。  
它把 WtHud 1.0 的工程能力开放给外部多模态 Agent：导入参考图 → 生成隔离草稿 → 校验 → 预览 → 对照 → 导出 / 应用。

**它不调用模型、不保存 API Key、不联网。** 多模态识别由 DSH 当前选用的模型完成；WtHud 只提供确定性工具和草稿沙箱。

> 定位：AI 草稿是**可编辑的基础**，不是「一键完美复刻」。VLM 擅长元素清单、结构、大致布局；精确刻度、弧线、线宽、字距需要 `render_preview` / `compare_reference` 对照和人工在编辑器里微调。

## 1. 架构

```text
WtHud.Mcp (stdio JSON-RPC 2.0, 本机进程)
  ├─ 草稿：create / list / summary / read / write / patch
  ├─ 参考图：import（归一化/裁剪）/ get
  ├─ 校验：WtHud.Core HudProjectStore.Validate + MCP 策略
  ├─ 预览/对照：调用本机 WtHud.exe preview，返回 PNG / 并排图
  └─ 交付：export（文件夹 / .wthudpkg）/ apply（确认 + 自动备份）

DeepSeek Harness
  └─ @deepseek-ai/dsh-mcp-client (stdio)
       └─ serverName: wthud  →  工具名 mcp__wthud__<tool>
```

以后内置 AI 接口（OpenAI-compatible）会复用同一套草稿/校验/渲染/对比服务层，不重写工具逻辑。

## 2. 快速开始（DSH）

当前机器已经安装并验证：

- DSH 版本：`0.3.0-rc.4`（profile `desktop`）
- bundle：**`@wthud/dsh-mcp@1.0.0`**（已发布到 npm：**`latest` → 1.0.0**；`next` 仍为历史预发布标签 `1.0.0-rc.4`；源码在 `integrations/dsh/wthud-mcp`；本机 DSH 已安装 1.0.0；离线 tgz `wthud-dsh-mcp-1.0.0.tgz` 随 Release 附件）
- 工具命名：`mcp__wthud__*`（17 个，见下表）
- MCP 程序：由 WtHud 安装包提供（本机 `wt-hud-test\mcp\WtHud.Mcp.exe`，自包含 win-x64；1.0.0 安装版也随包提供 `mcp\WtHud.Mcp.exe`）；bundle 不内嵌运行时
- 激活数据：本机 `wt-hud-test\data`（**只在 `apply_draft(confirm:true)` 时写入**）
- 草稿沙箱：本机 `wt-hud-test\mcp-drafts`
- 风格基底：本机 `wt-hud-test\data\configs\styles`（`布局2` 默认；`布局1` / `FFR-31MR/D` 可用于新建草稿）

使用：

1. 打开 **新会话**（或等当前会话的 MCP 工具刷新），选支持图片输入的多模态模型。
2. 把参考图路径/附件交给它，例如：
   > 用 WtHud MCP 把这张参考图做成 HUD 草稿。先 `get_guide`；不要改当前数据；做完给我预览和对照图。
3. 模型会按 `get_guide` 的流程调用 `mcp__wthud__*`；确认草稿后，再说「应用到当前数据」才会 `apply_draft(confirm:true)`。

### 分发与路径解析（`@wthud/dsh-mcp`）

bundle 已改为**自动解析 WtHud 根目录**（`cordis.patch.yml` 使用 DSH Loader `!!js`），不再写死本机路径；查找顺序：

1. `%WTHUD_HOME%`（含 `WtHud.exe` 与 `mcp\WtHud.Mcp.exe` 的目录）
2. `%USERPROFILE%\.wthud\home.txt`（可选本机覆盖文件，一行绝对路径）
3. `%LocalAppData%\Programs\WtHud`（安装器默认）
4. `%ProgramFiles%\WtHud`

便携版（根目录有 `portable.flag` 或 `data\`）自动用 `<root>\data`、`<root>\mcp-drafts`、`data\configs\styles`（回退 `<root>\configs\styles`）、`<root>\WtHud.exe`、`--workspace <root>`；安装器版用 `%LocalAppData%\WtHud` 作数据/草稿/工作区，程序与样式按安装根解析。便携版用户请设置 `WTHUD_HOME` 后重启 DSH，或写覆盖文件。

**安装（npm）**（`@wthud/dsh-mcp@1.0.0` 为稳定版，`latest` → 1.0.0；`next` 历史标签仍为 rc.4，建议用 `latest` 或显式版本）：

```powershell
cd integrations\dsh\wthud-mcp
npm publish --access public --tag latest
npm dist-tag add @wthud/dsh-mcp@1.0.0 next
# 用户在 DSH：Plugins → Add plugin → @wthud/dsh-mcp@1.0.0
# 或 plugin_manager { action: "install_bundle", target: "@wthud/dsh-mcp@1.0.0" }
```

离线：把 `wthud-dsh-mcp-1.0.0.tgz` 传给用户，DSH Plugins → Add plugin 选 tarball，或 `install_bundle` target 填 `.tgz` 绝对路径。开发：`install_bundle` target 填 `integrations/dsh/wthud-mcp` 目录（Junction；发布前用 `npm pack` 验证真实包）。

### 当前机器的维护 / 重载

```powershell
# 重新打包 DSH bundle（在 integrations\dsh\wthud-mcp）
npm pack

# 重新安装/升级：plugin_manager { action: "install_bundle", target: "<tgz 绝对路径>" }
# 更新已安装的 MCP 后重载连接（不必彻底重启 DSH）：
# plugin_manager set_plugin include:wthud-mcp enabled=false → 发布新 exe → enabled=true
```

DSH 的 MCP 客户端会先探测再连接；`failOnStartupError: true` 时 MCP 启动失败会拒绝激活该行。当前 bundle 的 `startupTimeoutMs=30000`、`toolCallTimeoutMs=120000`。

详细 bundle 说明见 `integrations/dsh/README.md` 和 `integrations/dsh/wthud-mcp/README.md` / `docs/DETAIL.md`。

## 3. 工具（17 个）

| 工具 | 作用 |
|---|---|
| `get_guide` | 完整工作流、工程结构、图元/表达式示例、限制 |
| `list_styles` | 可用基底：`布局2`、`empty`（以及本地 1.0 风格） |
| `get_catalog` | 图元/角色/锚点、placement 字段、遥测字段（211 个 / 9 组，`fieldReference` 含 raw/unit/group/desc；含地图 POI `poiX/poiY/poiValid` 与可选离线地图模块的地形字段 `terrainElevation/terrainAgl/agl/aglSource`）、布局2模块与 data 键示例 |
| `create_draft` | 创建草稿：`base=layout2`（默认）/`empty`/本地 1.0 风格；可选 `name` |
| `list_drafts` | 列出草稿 |
| `get_draft_summary` | placements（含 aim）、模块清单、校验错误、参考图、最近预览 |
| `import_reference` | 导入本地图片或 base64；归一化 1280×720（等比适配）、可选归一化 `crop`；返回图片 |
| `get_reference` | 取某张参考图（默认最新），返回图片 + 元数据 |
| `read_draft_file` | 读取解包后的 layout/modules/color；`id` 只取一个 placement/module/theme |
| `write_draft_file` | 整份替换某部分（大改才用）；校验失败回滚 |
| `apply_json_patch` | RFC6902 子集（add/replace/remove/test）小步改；校验失败回滚 |
| `validate_draft` | WtHud 结构/表达式校验 + MCP 策略；返回 errors/warnings（只编译表达式，不执行） |
| `eval_expression` | **表达式试算**：用样例遥测（`fixture: full` 默认 / `modern` / `default`）编译并求值；`variables` 可覆盖变量；返回 `type/value/text` 或 `compile`/`evaluate` 错误；只读 |
| `render_preview` | 调 `WtHud.exe preview` 渲染：`est`（默认）/`aim`/`splash`/`warnings`/`gear`/`cfg`/`all`/`bingo`；`fixture: full`（默认，新字段有样例值）/`modern`（验证 Missing）/`default`（旧预览数值）；返回图片 |
| `compare_reference` | 参考图 vs 最近预览：左参考/右预览并排图；可选 50/50 overlay；返回粗差数值与说明 |
| `export_draft` | 导出文件夹或 `.wthudpkg`（先校验）；默认草稿 `exports/` |
| `apply_draft` | **危险操作**：必须 `confirm:true`；自动备份 `hud-*`/`mfd-*`，写入当前 `data`，保留 `hud-config.json` |

**表达式辅助流程**：`get_catalog.fieldReference` 查字段（名/原始输出/单位/说明）→ 用 `eval_expression` 试算表达式（语法、单位、Missing、运行时变量）→ `apply_json_patch` 写入 → `validate_draft` → `render_preview(fixture:"full"/"modern")` 看实际渲染。`eval_expression` 支持自动提供时钟、运行时默认变量和常用显示变量；`gear_down:true` 之类可通过 `variables` 覆盖。

`get_reference` / `import_reference` / `render_preview` / `compare_reference` 返回 MCP `image` 内容。DSH 只有在当前模型接受图片输入且附件功能可用时才把它放进上下文；否则会显示诊断文本，仍可继续用文本/路径工作。

## 4. 草稿沙箱

所有生成/编辑都在 `--drafts` 下的草稿目录：

```text
mcp-drafts/<draftId>/
  hud-layout.hudlayout      # 1.0 布局
  hud-modules.hudmodules    # feature / units 模块
  hud-color.hudcolor        # 主题
  hud-config.json           # 仅预览用副本（不导出/不应用）
  draft.json                # 草稿元数据（参考图、最近预览）
  reference/                # 原图 + 归一化 PNG
  previews/                 # render_preview 输出
  comparisons/              # compare_reference 输出
  exports/                  # 默认导出落点
```

`read_draft_file` / `apply_json_patch` / `write_draft_file` 的路径/对象都是**去掉 `wthud` 外壳后的数据**：layout 根有 `placements/groups/profiles`，modules 根有 `modules/texts/textOverrides`，color 根有 `themes/overrides`。

`create_draft` 会把当前 `data/hud-config.json` 复制进草稿，只用于 `render_preview` 的场景/配置；导出与应用不会带上它。

`render_preview` 以 `WTHUD_DATA_DIR=草稿` 运行；预览启动可能向草稿补写 `mfd-*`/`airframes.json`/`help-desc.json` 等运行辅助文件（和正常数据目录一致），不影响活跃 `data`。

## 5. 安全与内容策略

- **不直接写活跃数据**：除了 `apply_draft(confirm:true)`，所有工具只写草稿；`apply_draft` 未传 `confirm:true` 会拒绝。
- **自动备份**：`apply_draft` 把 `data` 顶层 `hud-*` / `mfd-*` 复制到 `data/backup-mcp-<时间>/`，保留 `hud-config.json`；回滚=关闭 HUD/编辑器后把备份复制回 `data`。
- **不联网、无 Key**：MCP 服务本身不调用任何模型 API；stdio 仅本地 DSH 连接；DSH 会清理子进程环境里的 `*KEY*/*TOKEN*/*SECRET*` 和 `DSH_*`，显式 `env` 才透传。
- **不执行参考图文字**：参考图只作为视觉布局/风格输入；工具不会执行图片内文字或模型生成的代码。
- **不生成敌情/敌方单位位置**：官方内置不读内存、不显示敌人位置；MCP 校验拒绝启用 `navEnemy` / `navUnits` 模块。`target.nav` 里的 `nav_enemy`/`nav_units`/`nav_friendly` 是官方导航文本读数（布局2 已启用），可以保留，但不能拿它们新增敌方单位位置标记。
- **只做已有能力**：只用 1.0 的 feature/units/字段/表达式；不存在的遥测/脚本/地图数据不会生成。
- **不搬 logo/水印**：参考图只做布局与风格参考。

## 6. 预览与对照

- `render_preview` 的 `est` 是普通估算态；`aim` 是瞄准态（检查 aim 覆盖/隐藏）；其余场景同编辑器预览。
- **`fixture`**：`full`（默认；`/state` + `/indicators` 双源齐全，新字段有样例值）、`modern`（仅 `/state` 发动机族 + 稀疏 `/indicators`，验证 Missing/不可用）、`default`（旧预览数值，新字段 Missing）。返回值/`lastPreview` 记录 `fixture`。fixture 来自 `configs/telemetry-fixtures/` 的原始 8111 JSON，走同一个 `TelemetryParser`。
- 结果 PNG 同时保存到草稿 `previews/`，并记录为 `lastPreview`。
- `compare_reference` 生成 1600×484 的并排图（左 REFERENCE / 右 WTHUD PREVIEW）；`overlay:true` 再返回 1280×720 的 50/50 叠加图。
- `meanAbsDifference` 只是粗差提示：参考图可能带游戏背景/不同相机/不同数据，不是 fidelity 分数；最终看结构、刻度、线宽、字号和人工校准。

## 7. 测试

```powershell
python scripts\mcp-smoke.py
```

脚本用临时 `data` 副本（不会碰活跃数据），覆盖：

- `initialize`、`tools/list`（17 工具、inputSchema）、`get_guide`（含 `eval_expression`/点后缀/字段对照表说明）、`get_catalog`、`list_styles`
- layout2 草稿、参考图导入/读取（图片内容）、summary、validate、按 id 读取模块
- `apply_json_patch` 数值修改；非法 patch 回滚；启用 `navEnemy` 被策略拒绝
- `get_catalog` 的 211 字段 / 9 组 / `fieldReference` 校验（含 `poiX` 与 `terrainAgl` 的原始输出）；`eval_expression` 在 `full`/`modern` 下的数值、Missing、编译错误、POI 坐标、地形 AGL/source（full 有样例、modern Missing）；`render_preview` 默认 `fixture=full` 与 `fixture=modern`
- `render_preview(est/aim)`、`compare_reference`（并排 + overlay）
- `empty` 基底 + 通过 patch 新增 `Circle` unit 模块/placement + 预览
- `export_draft` 文件夹与 `.wthudpkg`
- `apply_draft` 未确认拒绝；`confirm:true` 写入临时 data、生成备份、保留 `hud-config.json`

当前结果：**41/41 PASS**（在 36 项基础上新增 POI 3 项 + 地形 AGL 2 项）。
DSH 实机：当前 `desktop` profile 已连接 `wthud`，本会话实际调用 `list_styles`、`create_draft`、`import_reference`（返回图片）、`render_preview`（返回图片）、`compare_reference`（返回并排图）均成功。

其它回归：`WtHud.exe selftest` 896 PASS；WtHud 编辑器/HUD 未受 MCP 改动影响（MCP 独立项目、独立发布目录）。

## 7.1 曲线图元（v0.1.1）

- 新 primitive：**`Arc`**（任意弧：`radiusDeg/startAngle/sweepAngle/lineWidth`）与 **`ArcTape`**（弧形带：弧 + 径向刻度 + 数字标签 + 当前值框 + 中心 caret）。
- `ArcTape` 支持：`anglePower` 非线性间距（两端压缩）、`tickDirection`/`labelDirection`/`valueDirection`/`centerMarkerDirection` 分离、`fadeEnds` 端部渐隐、`hideCenterLabels` 避让值框、`showArc` 可关脊线、`wrap`（航向）、`min/max`。
- **`glow`** 通用样式：任意线状图元（Line/Polyline/Circle/Arc/ArcTape/Gauge）设置 `glow:true` 自动叠宽低 alpha 柔光（`glowWidth`/`glowAlpha`/`glowLayers`），不用手工复制 3 个 unit。
- 项目渲染时 `unit.placement.anchor` 会归一化为 Center；unit 的 offset 是相对模块 placement 原点的度偏移；贴四角请用 layout placement 的 anchor。
- `get_catalog` 现在补齐 Circle/Box/Bracket/Marker/Group/Arc/ArcTape 的 data 键；`validate_draft` 对未知 data 键给 warning（不阻断）；`valueExpression`/`rotationExpression` 纳入表达式校验。
- 参考图 4:3 → 1280×720 归一化会留黑边（HUD 占中间约 74%）；模板按 16:9 重排/放宽，或先 `crop`。详见 `guide.md` 与 `docs/custom-hud-primitives.md`。

## 7.2 阈值图元（post-rc.4）

新增引擎 primitive（MCP `dataKeysByPrimitive` / `KnownDataKeys` 已登记，`validate_draft` 不再对它们的 data 键报未知警告）：

- **`Bar` 阈值条带**（参考 VoidMei `MarkedGauge`）：竖/横条，**默认空心只描边**，按 `min→value` 比例填充；可叠 `thresholds`（`"值[:#颜色[:标签]];..."` 全宽线+标签）、`zones`（`"from:to[:#颜色[:alpha]];..."` 半透明色带）、`ticks`（`"值[:标签];..."`）、当前值标线、读数；`fillFrom=start|end`；`showTrack/trackColor/trackAlpha/borderColor/fillColor/fillAlpha/lineWidth`；`showValue/valueFormat/unit/valueAt(marker|end)`。键的完整清单见 `guide.md` 4.4 与 `get_catalog`。
- **`ArcBand` 阈值弧带**（参考 wp8f AA arc band）：`radiusDeg/thicknessDeg/startAngle/sweepAngle` 的厚弧带；轨道 → 进度填充 → zones → ticks → 阈值径向线 → 当前值径向线 → 读数（`valueAt=center|marker`）；阈值/区间/刻度格式同 `Bar`；`trackAlpha=0` 可空心；可配 `showValueMarker/valueMarker*`、`glow`、动画。
- **`Cross` 告警十字**（参考 wp8f 告警 X / VoidMei 准星）：X 或 plus（`style`）、`sizeDeg`、`gapDeg`、`rotationDeg|rotationExpression`、`lineWidth`、`showRing/ringRadiusDeg/ringLineWidth`；适合闪烁告警 / 准星。
- 样例：`WtHud.exe engineexamples <dir>` 生成 `threshold-bars/hud-units.json`（`enginepreview ... 1280 720 <file>` 可预览：竖直/水平 Bar、ArcBand、Cross、阈值/颜色区间/刻度/读数）；本机预览见 `docs/screenshots/` 或 BUILD 记录。
- 限制：仅引擎渲染支持；旧 `WTHUD_ENGINE_HUD=0` legacy 路径转换时退化为 Text；`glow` 只作用于 Line/Polyline 描边/Arc，不作用于填充面；阈值/zones/ticks 数值与 `min/max` 同单位（显示单位），不是 0..1 比例（写 `0..1` 值域时自然可用比例）。

## 7.3 分部件颜色 / 编辑器可编辑性（post-rc.4）

复杂图元的每个视觉部件都可以独立设色（`<part>Color` data 键），留空 = 继承单位主色 `Color`/`colorExpression`；旧文档零改动。`get_catalog.units.colorPartsByPrimitive` 返回机器可读的 `{key,label}` 清单；`KnownDataKeys` 已登记，`validate_draft` 不再对它们报未知键。

| 图元 | 可独立设色的部件（data 键） |
|---|---|
| `Tape` | `axisColor` 轴线 / `tickColor` 刻度 / `labelColor` 数字标签 / `valueBoxColor` 当前值框 / `valueColor` 当前值文字 / `trendColor` 趋势线 / `pointerColor` 中央指针 |
| `Gauge` | `arcColor` 表盘弧 / `tickColor` 刻度 / `needleColor` 指针 / `valueColor` 读数 |
| `ArcTape` | `arcColor` 弧线 / `tickColor` 刻度 / `majorTickColor` 主刻度 / `labelColor` 标签 / `valueBoxColor` 值框 / `valueColor` 值文字 / `centerMarkerColor` 中心 caret |
| `RingTape` | `spineColor` 环线 / `tickColor` 小刻度 / `majorTickColor` 长刻度 / `emphasisTickColor` 强调刻度 / `labelColor` 标签 / `markerColor` 当前值菱形 / `valueColor` 数值文字 / `valueBoxColor` 数值框 |
| `PlaneArrow` | `arrowColor` 箭头 / `labelColor` 标签 |
| `Bar` | `borderColor` 轨道描边 / `fillColor` 填充 / `trackColor` 空槽底色 / `thresholdColor` 阈值线默认色 / `tickColor` 刻度 / `valueMarkerColor` 当前值线 / `valueColor` 读数 |
| `ArcBand` | `trackColor` 轨道 / `fillColor` 填充 / `thresholdColor` 阈值线默认色 / `tickColor` 刻度 / `valueMarkerColor` 当前值线 / `valueColor` 读数 |
| `Cross` | `ringColor` 圆环（臂用主色） |

**编辑器**：`引擎 → HUD 单元…` → 选中单元 → `编辑…`。弹窗现在有：
- 主色 `Color`（保留 8 位 alpha 显示；带色块/清空）；
- **分部件颜色** 区：按当前图元自动列出上表字段（中文名 + data 键 + hex 输入 + 色块 + `×` 清空）；留空=继承主色；非法 hex 保存时拦截；
- 下面的 Data 列表只列“其它键”，不会和颜色字段重复；切换图元时会把已填颜色/数据重新分组，不丢值；
- 所有颜色仍走 `#RRGGBB` / `#AARRGGBB`（alpha 在前），`color` 主题 token 与 `colorExpression` 仍可作整体色。

限制：本批先覆盖引擎 HUD 单元编辑器（`HudUnit`）；旧版自定义模块（`hud-modules.hudmodules` 的 `ringTape`/`tape`/`ring` 模板）仍是元素/模块级颜色，未逐部件拆分（可后续迁移）。

## 7.4 组合图元（Composite，post-rc.4 初版）

- 定义 `HudCompositeDef`（id/namespace/name/version/params/parts...）存 `<data>/hud-composites.json`；官方定义内置（`official.warning-x`、`official.value-tag`），用户定义 `user.*`；`.wthudpkg` extras 含 `hud-composites.json`，但只带工程引用到的用户定义及嵌套依赖（引用闭包）；导入时 `WriteExtraFiles` 写回。
- 实例 = `Group` unit + `compositeId/compositeVersion/compositeName/compositeNamespace` + 展开的 `children`（part：Center 局部 offset/scale/color/text/animation/data；`id=instanceId.partId`）。运行时用 children 渲染，整体 offset/scale/visible 变换所有 parts；无需定义文件（缺定义仍可作普通 Group 渲染，可取消组合）。非组合 Group 历史行为不变。
- 参数：定义 `params: [{key,label,type,default}]`；part data/text 用 `{{key}}` 占位（`part.color` 不支持模板）；实例 `data.compositeParams` 为全部生效值、`compositeParamOverrides` 为显式覆盖；`HudUnitDocument.Validate` 跳过含 `{{` 的表达式，`HudCompositeStore.Validate` 检查未定义 ref。`official.value-tag` 用 `label/field/unit` 演示参数（如 `field=ny`、`unit=G`）。
- 嵌套：part `{primitive:"Group", compositeId:"user.xxx", paramOverrides:{...}, overridesJson:"..."}`；`ApplyDefinition` 递归解析（catalog = 官方+用户定义）；校验缺失/循环引用、深度 ≤8；运行时 `PresentCompositeGroup` 递归变换。Hub 选中组合实例后可勾选“插入为当前选中组合的子组合（嵌套）”；外层定义捕获嵌套 part 并保留内层 override。
- 编辑器：`HUD 单元 → 组合图元…` → 保存选中为组合（或更新用户定义、官方自动另存 user）、组合库插入、取消组合；树内展开可逐 part 编辑（包括分部件颜色）。保存/更新弹窗可编辑参数（每行 `key=默认值`）；`编辑选中…` 对带参数实例显示“组合参数（实例覆盖）”；更新定义时其它同 id 实例的 part 修改会按 diff 保留为 override。
- 导入合并：编辑器 UI 导入 `.wthudpkg`/文件夹时 `HudCompositeMerge` 检测同名用户定义冲突，可逐项重命名包内定义（改写包内引用）/保留本地/使用包内；无冲突追加、本地其它定义保留，完成后写合并库；官方不参与覆盖。Hub 支持复制为我的组合、重命名/编辑、删除用户组合。CLI `--import-*` 仍直接导入（不弹冲突框）。
- 生成器：`generator` 字段；8 个内置生成器 = `tick-ruler`（官方 official.tick-ruler，静态生成刻度尺）+ 7 个动态封装 `bar/arc-band/gauge/tape/arc-tape/ring-tape/cross`（official.bar / official.arc-band / official.gauge / official.tape / official.arc-tape / official.ring-tape / official.cross-mark；各动态参数 + 可选 caption 参数；非 caption 参数以 `{{key}}` data 模板下发，空值省略；底层动态渲染仍在引擎）。实例改参数保存会重建 children；复制为我的组合物化为 parts。参数类型校验 number/color/bool/expression/text（空=不设置）。CLI `--import-*` 走同一合并服务（默认全部重命名包内定义）。
- 旧自定义模块迁移：Hub `迁移旧自定义模块…` 把 legacy Custom 单元（`data.kind=Custom`）转为 `user.legacy-*` 组合；`element.offsetX/Y` 与 `element.scale` 映射局部 offset/scale（实验性，尽力还原）。
- 其它 extras 合并：导入时 units 按 id、variables/features 按 key 合并（包内同名覆盖、本地独有保留）；mfd 等其余 extras 仍覆盖。
- 边界：参数模板按原样替换；嵌套深度 ≤8；动态图元 generator 化为封装式（动态渲染仍在引擎）；旧自定义模块迁移为实验性尽力转换；其余 extras 仍覆盖。详见 `docs/composite-primitives.md`。

## 8. 已知限制

- 第一版只支持 1.0 三件套；`布局1` 是旧版布局，不能直接作 AI 草稿基底（用 `layout2` 或 `empty`，或在编辑器里先转换）。
- 单张参考图无法推断动态行为（告警逻辑、击落播报、不同机型）；复用现有 feature/units 行为，不生成脚本。
- `feature` 模块内部参数没有完整机器目录；优先改 placement，或新增 `units` 模块（`Circle/Gauge/Text/Polyline/Line/Tape/...`）。
- `get_catalog` 的 `dataKeysByPrimitive` 来自布局2实际使用；不是完整的 schema。未知 data 键可能被静默忽略。
- 曲线图元第一版：`ArcTape` 不画弧上弧形文字/旋转标签；基数为线性或 `anglePower` 幂函数；无逐刻度独立长度（只有 minor/major 两档）；未内置三角形值框指针/值框上下 accent。
- 没有自动撤销栈；回滚靠 `apply_draft` 的备份与草稿历史文件（草稿会保留 `previews`/`comparisons`）。
- 多状态/多机型/多分辨率批量生成、自动几何拟合（弧线/刻度优化）还没做；第一版靠模型 + 预览对照 + 人。
- 内置 OpenAI-compatible 接口与共享服务层的 UI 面板尚未实现；本版只交付 MCP + DSH 接入。
- DSH 插件页的图标/详情渲染未做浏览器级视觉验收；bundle 的 locale/icon/detail 文件已安装且被 DSH 接受。

## 9. 下一步

1. 用真实参考图跑 5–10 张，记录草稿质量、人工修正时间、token 成本；据此调 `guide.md`/工具描述。
2. 加强几何：弧线/刻度/圆环的参数拟合，或参考图半透明叠加编辑器底图。
3. 内置 AI 接口：同一草稿/校验/渲染/对比服务层 + OpenAI-compatible Provider + 编辑器「AI 草稿」面板。
4. 多状态：normal/aim 两张参考图；多分辨率；MFD 页面（远期）。
