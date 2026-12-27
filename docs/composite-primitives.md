# 组合图元（Composite Primitives）

> post-rc.4 初版。目标：把「可复用的图元组合」作为编辑器的一等公民，为以后用户自定义图元铺路。

## 概念

- **基础/参数化图元**：`Text`、`Line`、`Polyline`、`Circle`、`Arc`、`Box`、`Bracket`、`Marker`、`PlaneArrow`，以及 `Tape`、`Gauge`、`ArcTape`、`RingTape`、`Bar`、`ArcBand`、`Cross`。它们仍由引擎渲染。
- **组合图元**：一个具名定义（`HudCompositeDef`）= 有序的 `parts`，每个 part 是一个图元 + 相对偏移/缩放/颜色/文字/动画/data。
  - **静态组合**：由基础图元拼成；part 可用任意非 `Group` 图元（含上述参数化图元）。**嵌套组合**：part 可设置 `primitive: "Group"` + `compositeId` 引用另一组合；嵌套参数覆盖用 `paramOverrides`，实例内部 part 修改捕获为 `overridesJson`。校验拒绝缺失引用/循环引用，嵌套深度上限 8 层（展开深度上限 12）。
  - 动态参数化图元（`Tape`/`RingTape`/`Bar`…）暂时仍作为“内置参数化图元”参与组合，不强行拆成静态 JSON。
- **定义与实例分离**：
  - 定义：`hud-composites.json`（用户）或代码内置（官方 `namespace=official`）。
  - 实例：`HudUnit`，`Primitive=Group`，`data.compositeId / compositeVersion / compositeName / compositeNamespace`，`children` 是**展开后的部件**（`Anchor=Center`，offset 相对组合原点，`id = 实例 id + "." + part id`）。
  - 存储时组合图元**就是多个图元**：运行时只读 `Group` + `children`，不依赖 `hud-composites.json`；旧版本/缺定义时至少按普通 Group 渲染。
- **整体变换**：渲染器对带 `compositeId` 的 Group 做整体变换：`children` 的位置/缩放 = 组合 Group 的屏幕位置 + 部件局部 offset × 组合 scale；`Visible=false` / `visibleExpression` 控制整个实例。非组合的旧 Group 行为不变（子单元仍用各自锚点）。

## 文件与格式

`<data>\hud-composites.json`：

```json
{
  "schemaVersion": 1,
  "composites": [
    {
      "id": "user.my-warning.3f2a1b",
      "namespace": "user",
      "name": "我的告警标记",
      "description": "...",
      "author": "",
      "version": "1.0",
      "parts": [
        {
          "id": "x", "role": "Alert", "primitive": "Cross",
          "text": "", "offsetXDeg": 0, "offsetYDeg": -0.6, "scale": 1,
          "color": "#F87171", "animationId": "", "visible": true,
          "data": { "style": "x", "sizeDeg": "1.15", "showRing": "true" }
        },
        {
          "id": "label", "role": "Alert", "primitive": "Text",
          "text": "WARN", "offsetXDeg": 0, "offsetYDeg": 2.15, "scale": 1,
          "color": "#F87171", "data": { "fontScale": "0.8", "fontWeight": "Bold" }
        }
      ]
    }
  ]
}
```

- 官方定义内置在 `HudCompositeStore.OfficialDefinitions()`，不写入文件、不随包分发：
  - `official.warning-x`：`Cross` + `Text("WARN")` 告警标记
  - `official.value-tag`：深色 `Box` + 标签 + 实时数值（`textExpression: "ias"`）+ 单位
- 用户定义 id 形如 `user.<slug>.<6位随机>`；`namespace` 为 `user`。官方 id 以 `official.` 开头，不可被用户文件覆盖。
- 校验（`HudCompositeStore.Validate`）：id 唯一/非空、parts 非空 ≤128、part id 唯一、part 不能是 `Group`、offset/scale 有限、颜色 `#RRGGBB`/`#AARRGGBB`。

## 编辑器用法

`WtHud.Editor.exe` → 左侧 `HUD 单元` → 工具栏 **`组合图元…`**：

1. **保存选中为组合图元…**
   - 选中一个普通 Group：把它的子单元作为 parts（同锚点的相对偏移精确；混用锚点时按 1280×720 参考画布换算锚点差）。
   - 选中一个基础/参数化单元：变成单 part 组合。
   - 选中一个已是组合的实例：更新其用户定义（官方组合则自动另存为新的 `user.*` 定义，不改官方）。
   - 弹窗填名称/版本/作者/说明 → 写 `hud-composites.json`；当前单位立即变成组合实例（Group + 展开 parts + 元数据）。
2. **组合图元库**：列出官方 + 本机用户定义；**插入选中组合** → 在根列表新增一个 `comp.<name>.<rand>` 实例（`Anchor=Center`），可在“编辑选中…”里改整体位置/缩放。
3. **取消组合**：删除实例上的 `compositeId/Version/Name/Namespace`，保留展开的 children；之后就是普通 Group。
4. **编辑内部 part**：树里展开组合实例，选中子单元 → `编辑选中…`（可改颜色/文字/data/可见性）；或只改实例整体（Group 的 offset/scale）。改定义会按新定义重建所有同 id 实例的 children（实例级改动会被覆盖，弹窗说明）。
5. `AddUnitNode` 标题：组合实例显示 `[组合 · 名称 / Role]`；普通单元保持 `[Role / Primitive]`；详情里显示 `Composite: id · name · v版本 [namespace] · N parts`。

### 参数（params）与实例覆盖（post-rc.4 第二版）

- 定义可声明 `params: [{ key, label, type(text|number|color|expression|bool), default, description }]`；part 的 `data` 值 / `text` 中用 `{{key}}` 引用（例如 `textExpression: "{{field}}"`、`text: "{{label}}"`、`color: "{{tint}}"`）。`part.color` 不支持模板（用 data 的 `color`/`fillColor` 等）。
- **实例**：`data.compositeParams` = 全部生效参数（默认值 + 覆盖；运行时读它）；`data.compositeParamOverrides` = 仅显式覆盖的键（定义默认值变化时，未覆盖的实例跟新默认，覆盖的保持）。children 保留 `{{key}}` 模板，渲染时由 `PresentCompositeGroup` 用实例参数替换（`HudUnitDocument.Validate` 跳过模板表达式校验；`HudCompositeStore.Validate` 检查未定义 `{{ref}}`）。
- **实例级 part 覆盖**：tree 里改某个 part 的 text/color/data/offset/visible 即实例级修改（children 是每个实例自己的）。当“更新定义”时，编辑器会对**其它的同 id 实例**做 diff（当前 children vs 旧定义用其参数解析后的期望值），保存为 `overrides` 并在新定义展开后重新应用；被选中的实例的修改成为新定义。不会丢其它实例的局部改动。
- **编辑器**：
  - 保存/更新组合弹窗新增“参数（每行 key=默认值）”文本；可在部件 Data/Text 里写 `{{key}}`。
  - `编辑选中…` 对带 params 的组合实例显示“组合参数（实例覆盖；留空/默认 = 不覆盖）”，保存写 `compositeParams/compositeParamOverrides`；不用重建 children，改动即时在渲染生效（含预览/运行）。
  - `official.value-tag` 现在演示参数：`label=IAS`、`field=ias`、`unit=KM/H`；可在实例上覆盖为 `field=ny` / `unit=G` 等。
- 参数类型校验（第四版补充）：`HudCompositeStore.ValidateParamValue` 检查 `number`（有限数字）、`color`（`#RRGGBB`/`#AARRGGBB`）、`bool`（true/false/1/0）、`expression`（非空）、`text`（任意）；定义默认值在 `Validate` 时检查，实例覆盖在编辑弹窗“应用”时检查并拦截；运行时仍以字符串替换/表达式求值为准。
- 限制：模板只能用于 `data` 值/`text`，不能用于 `color`（用 data 颜色键）、`offset/scale`；无嵌套参数作用域；参数替换本身不转义（值按原样拼入 data/text）。

## 嵌套组合（第三版）

- **定义**：part 增加 `compositeId`（非空时即嵌套组合实例，`primitive` 必须为 `Group`）、`paramOverrides`（外层给内层组合的参数覆盖）、`overridesJson`（内层 part 的实例覆盖，JSON 字符串，由 `CaptureOverrides` 生成）。
  ```json
  { "id": "inner", "primitive": "Group", "compositeId": "user.leaf",
    "paramOverrides": { "label": "INSIDE" }, "offsetXDeg": 2, "offsetYDeg": 1, "scale": 1 }
  ```
- **展开**：`ApplyDefinition`/`CreateInstance` 递归解析 catalog（官方 + 用户定义）；嵌套子实例仍存为 `Group + compositeId + 展开 children`，并带自己的 `compositeParams`。运行时 `PresentCompositeGroup` 递归变换（外层 offset/scale × 内层 offset/scale），不需要定义文件。
- **校验**：`HudCompositeStore.Validate(file, allowOfficial, catalog)` 解析嵌套引用；未知引用/嵌套参数覆盖不存在/循环引用/深度 >8 都报错。`HudUnitDocument.Validate` 的嵌套深度上限放宽到 12。
- **编辑器**：Hub 里选中一个组合实例后，勾选“插入为当前选中组合的子组合（嵌套）”再插入组合库条目 → 新组合作为该实例的子 Group；展开树可继续编辑内层 part。保存/更新外层组合时 `CaptureDefinition` 把子组合捕获为嵌套 part（保留其参数覆盖与 `overridesJson`）；`CaptureOverrides`/`ApplyOverrides` 递归处理 `nestedOverrides`，更新外层定义时其它实例内层 part 的修改也会保留。
- **限制**：嵌套深度 ≤8；循环引用会被拒绝；嵌套子实例的编辑器操作沿用“树内展开 + 逐 part 编辑”，没有独立面包屑；导入同名用户组合仍会覆盖本地 `hud-composites.json`（未做冲突合并 UI）。

## 分享 / 打包

- `.wthudpkg` 的 `extras` 机制已把 `hud-composites.json` 纳入 `HudProjectStore.ExtraFileNames` / `CollectExtraFiles`：导出完整工程/单文件包时，**只带当前工程引用到的非官方组合定义及其嵌套依赖**（`HudCompositeStore.BuildClosureJson`；扫描 extras、项目 layout/modules/color 与 data 顶层 `.json/.hudlayout/.hudmodules/.hudcolor` 的 `compositeId`）；未被引用的用户定义、官方定义不打包；没有引用时省略该文件。
- 导入包/工程时 `WriteExtraFiles` 写回 `hud-composites.json`；已有的 extras 流程也覆盖 `OfficialStyleApplier.ImportPackage/ImportFolder`。
- **当前简化**：已做引用闭包（含嵌套依赖）；尚未做同 id 冲突/版本合并 UI（导入时 `WriteExtraFiles` 仍会用包内 `hud-composites.json` 覆盖本地文件）。
- 运行期：`.wthudpkg` 里的组合实例本身已带展开 children；即使接收端没有定义文件也能渲染成 Group；只是编辑器里没有定义可编辑（仍可 `取消组合` 展开）。

## 导入冲突合并 + 用户组合库管理（第四版）

- **导入合并**（编辑器导入 `.wthudpkg` / 文件夹 / 多文件时）：
  - 导入前读取包/文件夹内的 `hud-composites.json`（用户定义）与本机 `hud-composites.json` 比较；官方定义永不参与覆盖/入库。
  - 同名同内容 → 复用，不提示；同名不同内容 → 弹出 **“组合图元冲突”** 对话框，每个冲突可选：
    1. **重命名包内定义再导入（推荐）**：本地定义保留，包内定义换新 `user.*` id；包内 layout/modules/color/extras 里的 `compositeId` 引用同步改写；嵌套引用也改写。
    2. **保留本地定义**：不导入包内该定义；包内布局仍引用旧 id（用本机定义）。
    3. **使用包内定义**：用包内版本替换本机同名用户定义（引用不变）。
  - 无冲突的包内用户定义追加进本地库；本地未参与冲突的用户定义保留（不再整文件覆盖）；导入完成后写回合并后的完整 `hud-composites.json`。
  - 实现：`HudCompositeMerge.Analyze/Build/RewriteText/RewriteProject/CopyFolderRewritten`（Core）；编辑器 `EditorWindow.CompositeImport.cs` 负责对话框、包/文件夹暂存改写、导入后写回合并库。若选择重命名，包内 `.wthudpkg` 先暂存为改写后的临时包再走原导入；文件夹先复制到临时目录改写；导入成功后写回合并结果；取消对话框则中止导入。
  - 命令行 `--import-package` / `--import-layout` 也走同一合并服务（无交互，默认 **全部重命名包内定义** 并改写引用，输出提示合并项数）；布局-only 导入（文件夹含布局文件 + 用户组合定义）同样合并；若文件夹里只有 `.hudlayout`/`.hudmodules` 单文件或没有组合定义则走原路径。其它 extras（variables/units/features 等）仍按既有覆盖策略（`hud-units.json` 在整包导入时被包内版本替换）。
- **用户组合库管理**（Hub 内）：
  - **复制为我的组合…**：把选中的官方/用户定义复制为新的 `user.*`（名称加“副本”），可改参数/说明后使用。
  - **重命名/编辑…**：仅用户定义；可改名称/版本/作者/说明（id/parts/params 不变）；当前编辑器草稿中同 id 实例的 `compositeName/compositeVersion` 同步更新。
  - **删除用户组合**：确认后从 `hud-composites.json` 删除；已经插入的实例仍保留展开的部件与当前参数（画面不丢，但之后无法从定义更新）；官方定义不可删/不可改名。

## 生成器（Generator，第五版起步）

- 定义增加 `generator`（内置生成器名）；非空时 `parts` 由生成器在展开时计算（静态 `parts` 被忽略）。当前内置：`tick-ruler`。
- 官方定义 `official.tick-ruler`（名称“刻度尺（生成器）”）：
  - 参数：`lengthDeg`（总长，度）、`start`、`majorStep`、`minorPerMajor`、`labelEvery`、`tickLenDeg`、`orientation`（`h` 水平 / `v` 垂直）、`showLabels`、`color`、`labelColor`、`labelScale`、`lineWidth`。
  - 生成部件：轴线 `Line` + 主/次刻度 `Line` + 主刻度数值 `Text`（颜色以 `{{color}}`/`{{labelColor}}` 模板保留，实例改色即时生效；几何/标签数值在展开时按生效参数计算）。
  - 实例参数修改（`编辑选中…` → 组合参数）：保存时自动 `ApplyDefinition` 重新生成 children（几何/标签随 `lengthDeg/start/majorStep/orientation` 等变化），树节点子项同步刷新。
  - **复制为我的组合…** 对生成器定义会 `MaterializeGenerator`：按默认参数生成一次静态 parts 并清空 `generator`，得到可逐 part 编辑的用户组合；之后再改参数不会自动重排几何（已是静态组合）。
  - `Validate`：`generator` 非空时允许 `parts` 为空、检查生成器名已知；嵌套组合生成可在生成器部件中继续使用 `compositeId`（本版 tick-ruler 不生成嵌套）。
- **动态图元封装生成器（v6）**：`HudCompositeGenerators` 现内置 `bar / arc-band / gauge / tape / arc-tape / ring-tape / cross` 七个封装生成器，对应官方定义：
  `official.bar`、`official.arc-band`、`official.gauge`、`official.tape`、`official.arc-tape`、`official.ring-tape`、`official.cross-mark`。
  - 生成结果：一个该动态图元的 part（`Data` 里按官方参数表写入 `{{key}}` 模板），可选一个 `caption` 标签 Text（`caption/captionColor/captionScale/captionOffsetXDeg/captionOffsetYDeg`）。`Diagnostic`：参数名为空则不下发该 data 键（用引擎默认）。
  - 值/量程/阈值/颜色等运行时仍由该动态图元引擎渲染；改**几何类**参数（lengthDeg/radiusDeg/orientation 等）时，生成器在 `ApplyDefinition` 时重新写 part 的 data，因此编辑器改实例参数保存会重建（同 tick-ruler）。
  - 说明：这是“把动态图元纳入组合定义/参数/物化/复制编辑链路”的 generator 化；**没有**把动态填充/滚动刻度算法重写成静态 parts（完全静态化需要表达式几何能力，后续再做）。
  - `MaterializeGenerator` / “复制为我的组合…”：按默认参数生成一次 parts 并清空 generator；Bar/Tape 等仍是单个动态图元 part + 标签，可逐 part 编辑其 data/颜色。
- 后续新增生成器：在 `HudCompositeGenerators` 注册并加官方定义；目前共 8 个生成器（tick-ruler + 7 个动态封装）。

## 旧自定义模块迁移 + 其它 extras 合并（第六版）

- **旧自定义模块 → 用户组合（实验性）**：Hub 新增 `迁移旧自定义模块…`。
  - 扫描当前 HUD 单元草稿中 `Source=legacy.*` / `data.kind=Custom` 且未是组合的单元（即 `HudLegacyModuleAdapter` 从旧 `hud-modules.hudmodules` Custom 模块/子元素转换出的单元/Group）。
  - 对每个：`CaptureDefinition` → `user.legacy-<moduleId>.*` 新用户定义（名称“旧自定义 · moduleId”）；若单元有 children 但 primitive 非 Group，先用临时 Group 包裹再捕获；保存后 `ApplyDefinition` 把该单元变为组合实例，树刷新。
  - `CaptureDefinition` 识别 legacy 子元素的 `data["element.offsetX/Y"]` 与 `data["element.scale"]`，把它们作为组合 part 的局部 offset/scale，避免所有子元素叠在原点。
  - 注意：旧模块原本由 legacy 渲染器（`HudCustomizationRenderer`）绘制，多元素的槽位/样式语义与引擎并不完全等价；迁移是经 `HudLegacyModuleAdapter` 的**尽力转换**，多元素位置/样式可能与旧画面有差异，需在树/预览里检查微调。迁移后原 legacy 布局保留，HUD 单元树里该单元变组合；不会自动删除旧模块。
- **其它 extras 合并（导入时）**：`HudProjectStore.WriteExtraFiles(..., mergeCollections: true)`（`OfficialStyleApplier` 的文件夹/包导入调用）对以下文件合并：
  - `hud-units.json`：按 `units[].id` 合并；包内同名 unit 覆盖本地，本地独有 unit 保留；顺序 = 本地独有 + 包内全部。
  - `hud-variables.json`：按 `variables` 的 key 合并；包内同名覆盖，本地独有保留。
  - `hud-features.json`：按 `features` 的 key 合并；包内同名覆盖，本地独有保留（其它顶层字段以包内为准）。
  - 其余 extras（`mfd-pages.json`、`mfd-catalog.json`、自定义 feature 文档等）仍按原覆盖策略；`hud-composites.json` 仍走冲突合并服务。
  - 注意：包内同名 unit 覆盖本地会导致本地旧 unit 被替换（原文件已在 `import-*` 备份中）；本地独有的保留。

## 组合图元库 Hub 交互（第七版）

窗口重做为 **两栏可调整大小** 的「组合图元库」（980×720，可拖拽缩放；`docs/screenshots/composite-library-hub.png`、`docs/screenshots/composite-library-hub-tick-ruler.png`）。

**美术风格（第八版）：与工作台蓝图主题统一**——直接加载工作台同一份 `Themes/Colors.xaml` 资源（不复制色值）：
- 窗口背景 `BlueprintGridBrush`（蓝本网格 `#0A2E63`）；卡片/详情 `PanelBrush` `#0B346B`；输入/列表 `InputBrush` `#082958`；边框 `BorderBrush`/`BorderStrongBrush`；分隔线 `DividerBrush`。
- 强调色 `AccentBrush` `#8DEBFF`（主按钮青底深蓝字；悬停 `#B3F4FF`、按下 `#5CC8E8`）；次按钮 `RaisedBrush` 蓝底、`RaisedHoverBrush` 悬停；圆角沿用主题：面板 10、按钮 8、字段/列表 6–8、徽标 6。
- 字体 `UiFontFamily`（Microsoft YaHei UI）+ `BodyFontSize`；标题 24（接近工作台 `PageTitleFontSize`），副标题 `TextSecondaryBrush`，次级文字 `TextMutedBrush`。
- 徽标：官方=强调青；用户=`SuccessBrush` 绿；生成器=`WarningBrush` 黄；使用数=raised 蓝 + 边框；选中项=`SelectionBrush` 蓝底 + `SelectionBorderBrush` 亮青边；悬停=`RaisedHoverBrush`。
- 禁用态：沿用工作台 `TextDisabledBrush`，面板底 + 边框 + 0.62 透明度（修复旧版白底白字）；所有主要按钮统一走同一套 `HubButtonStyle`（primary / secondary 两种，含 hover/pressed/disabled 触发器）。
- 范围：本次统一的是 **Hub 库窗口**；从 Hub 打开的 `保存/更新组合`、`重命名/编辑`、冲突对话框等子弹窗仍沿用既有编辑器表单样式。

功能布局：

- **顶部“当前画布选中”卡片**：显示选中单元/组合实例与定义状态；主按钮随上下文变化：
  - 普通单元/Group → `保存选中为组合图元…`
  - 用户组合实例 → `用当前实例更新定义…`
  - 官方组合实例 → `另存实例为用户组合…`
  - 定义缺失的组合实例 → `另存为用户组合…`
  - `取消组合…` 仅对组合实例启用，并新增确认框（删除元数据、保留部件；定义不删）。
- **左侧库**：搜索框（名称 / id / 说明；placeholder；`Ctrl+F` 聚焦）+ 分段筛选 `全部 / 官方 / 用户`（高亮当前项，避免浅色 ComboBox 不可读）；列表项为结构化卡片：名称 + 官方/用户/生成器/使用数徽标 + id + 元信息（parts/params/v）+ 单行说明；选中态/悬停态用深色主题触发器；`AutomationProperties.Name` 便于读屏/CUA。
- **右侧详情**：名称/徽标/说明、`复制 id`、元信息（类型、版本/作者、部件数量、参数数量、草稿实例使用数）、参数 chips（含默认值/tooltip）、部件预览（前 8 个 + 总数；生成器按默认参数展开预览）、嵌套插入复选框（仅当画布选中组合实例时启用，文案带目标实例 id）、`插入选中组合`、管理操作（复制为我的组合 / 重命名编辑 / 删除用户组合；官方置灰并提示先复制）、说明提示。
- **交互细节**：
  - 双击列表项或按 `Enter` 插入（并关闭窗口、在树中选中新实例）；`Esc` 关闭；`Ctrl+F` 搜索。
  - 插入后关闭窗口；取消组合/重命名/复制原地更新并刷新树/列表。
  - 复制/重命名/迁移后若新定义不匹配当前搜索/筛选，会**自动重置为“全部”并清空搜索**，并 `ScrollIntoView` 滚动到选中的新条目；切换详情时右侧滚动回到顶部。
  - 删除确认提示当前草稿有多少个实例引用该定义；取消组合也有确认。
  - 禁用按钮不再被系统模板变白（统一 `HubButtonStyle`：禁用=面板底 + 弱化文字，悬停/按下=工作台色阶），修掉旧版“取消组合…”白底白字不可读的问题。
  - 列表空状态（搜索/筛选无结果或用户库为空）显示说明；初始详情自动选中当前/首项；列表计数“共 N 个 / 匹配 M / N”。
  - 迁移旧自定义模块入口放在左下角；提示“双击或 Enter 插入 · Esc 关闭 · Ctrl+F 搜索”。
- **实测（CUA，`wt-hud-test`）**：打开 Hub；搜索“刻度”→ 匹配 7/10；切“用户”+ 搜索→ 空状态；“全部”清空→ 选中 `official.tick-ruler`，详情显示“由 tick-ruler 生成 39 parts（默认参数）”、12 个参数 chips、部件预览；双击插入→ Hub 关闭，树出现 `comp.tick-ruler.16683a [组合 · 刻度尺（生成器）]` 及子部件；重开 Hub（选中该实例）→ 顶部显示“组合实例「刻度尺（生成器）」”、主按钮“另存实例为用户组合…”、`取消组合…` 启用、嵌套复选框启用且文案带目标 id；`复制为我的组合…` → 生成物化 39-part 用户副本并自动选中/滚动到可见；切“用户”筛选可见；删除确认后回到官方列表。测试后关闭编辑器并删除测试生成的 `hud-composites.json`（草稿未安装）。

## 限制 / 后续

- 参数是字符串替换（`{{key}}`），无强类型校验；嵌套组合已支持（见下节），但导入同名组合的冲突合并 UI 尚未实现。
- 动态参数化图元尚未改造成内置组合 generator；本版组合可把它们当 part。
- 编辑器 UI 初版是 Hub 弹窗 + 树节点，不是画布级组合框/进入组编辑；实例级 part override 尚无独立存储层。
- 编辑器 UI 导入已支持冲突/版本合并（重命名/保留本地/使用包内）；命令行 `--import-*` 仍为直接导入；其它 extras 仍覆盖。
- 旧版 `hud-modules.hudmodules` 自定义模块模板不走组合系统（仍是旧格式/元素级）。
