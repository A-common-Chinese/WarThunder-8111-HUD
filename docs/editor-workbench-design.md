# 编辑器工作台设计（Editor Workbench）

## 1. 产品定位

两个界面解决两个时间点的问题，但**编辑器是功能超集**，MFD 是同一套能力在游戏内的快捷入口：

| 界面 | 使用时机 | 定位 |
|---|---|---|
| **桌面编辑器** | 没有进入对局时 | 完整工作台：布局、单元、表达式、变量、自定义页面、主题、功能包，以及全部 MFD 设置 |
| **游戏内 MFD** | 已进入对局时 | 游戏内快捷入口：常用设置快速调整、页面执行、绑定/动作运行、重载配置、打开编辑器 |

核心原则：

> 编辑器负责全部“定义 + 设置”；MFD 负责“在游戏里快速操作同一份设置”。

因此：

- **编辑器可以直接操作 MFD 的设置页**，功能上覆盖 MFD；
- MFD 只做游戏内快捷访问，不承担页面/单元/表达式/绑定/动作的创作；
- 两边共用同一套设置定义、读写服务和文件，不各自维护一份 getter/setter；
- 编辑器里可以展示 MFD 的“快速项”标记；MFD 的快速页是编辑器设置页的子集。

## 2. 职责边界

### 2.1 编辑器（authoring + full settings）

只在编辑器中修改：

```text
hud-layout.json
hud-units.json / customFeatures
hud-variables.json
mfd-pages.json（自定义页面 + 允许的 override）
主题 / 颜色 / 文本
hud-features.json 全量开关与功能包
```

编辑器同时可以完整操作 MFD 设置：

```text
HUD 显示设置
编队设置
数据链设置
姿态设置
告警阈值
键位绑定
面板/显示项
机型数据库管理
快照管理
飞行日志查看
诊断信息查看/导出
引擎功能开关（全量，含 legacyEngine 与功能包）
```

### 2.2 MFD（in-game quick access）

MFD 只做：

```text
常用设置快速调整（同一套设置定义，带 quick 标记）
页面跳转、绑定、动作执行
自定义页面运行
快照/配置档快速切换
重载配置
打开桌面编辑器
```

MFD 不做：

```text
新建/删除自定义页面
编辑页面行、绑定、动作、表达式
编辑 HudUnit 树、placement、主题
自定义功能包管理
```

MFD 中所有“设置类”操作都必须能在编辑器中找到对应入口；编辑器中可以有更完整的表单、搜索、批量/高级操作。只有纯实时性的页面（例如实时的飞行日志/诊断图表）在离线编辑器里以只读方式呈现，并注明“需运行中查看”。

### 2.3 共享只读

两边都可以只读展示：

- 当前生效设置；
- 内置 MFD 页面；
- `mfd-catalog.json` 绑定/动作目录；
- 当前项目 / 配置档；
- 校验结果与告警。

## 3. 共享设置层（关键）

为了避免“MFD 和编辑器各写一套”，把 MFD 设置页从 UI 中抽出来，变成共享定义：

```text
HudSettingDefinition
  Id / Category / Label
  Kind        Toggle | Number | Enum | Text | KeyBinding | Preset | Action | Info | Detail
  Get / Set
  Min / Max / Step / Choices / Unit
  Quick      是否出现在 MFD 快速页
  EnabledWhen / DisabledReason
  ActionId   持久化动作（快照、导入、重置等）
```

分层：

```text
WtHud.Core
  HudSettingDefinition
  HudSettingsCatalog        ← 唯一的设置项定义清单
  HudSettingsService        ← 读写 HudConfig / 键位 / 快照 / 功能开关
        │
        ├─ WarThunderHud/MFD  把定义渲染成游戏内 MFD 页（按 Quick 过滤/排序）
        └─ WtHud.Editor       把定义渲染成设置表单（全量 + 搜索/分类）
```

规则：

- `HudSettingsCatalog` 是唯一设置项清单；
- MFD 的 `Engine()` 页、编辑器的“引擎功能”都从同一份功能开关定义生成，不再出现 MFD 6 项、编辑器 12 项；
- `Get/Set` 只实现一次，两个 UI 共用；
- MFD 和编辑器写同一份 `hud-config.json` / `hud-features.json` / 键位文件；
- 编辑器保存后 MFD 重载；MFD 保存后编辑器通过文件时间戳检测并提示重新载入；
- 设置页的 row ID 稳定，和 MFD 使用同一套 ID，便于测试与诊断。

### 3.1 当前 Phase 1 实现状态

Phase 1 的首个可用切片已落地：

- **引擎开关共享定义**：`WtHud.Core/Engine/HudFeatureSwitches.cs` 是唯一清单；
  - 编辑器列出全部 12 项 + `legacyEngine`；
  - MFD `Engine()` 页使用 `Quick` 子集（6 项）；
  - 两边写同一份 `hud-features.json`。
- **MFD 设置页已抽到共享项目 `WtHud.Mfd`**：
  - `MfdPages` / `MfdItem` / `MfdTheme` 及 `AirframeDb`、`SettingsRouter`、`EditScope`、
    `ConfigSnapshots`、`PodViewState`、`FormationProfile`、`FlightLogBridge`、`DiagProbe`
    从 `WarThunderHud` 移到 `src/WtHud.Mfd/`；
  - 运行时和编辑器都引用 `WtHud.Mfd`；编辑器不再引用 `WarThunderHud` exe 程序集；
  - 运行时依赖通过 `MfdRuntimeHost` 注入（`Program.InitializeMfdRuntimeHost()`）；
    编辑器默认 `RuntimeAvailable=false`，不会偷偷调用运行时单例。
- 编辑器菜单：`引擎工作台 → 运行时设置（MFD）…`；
- 覆盖 12 个 MFD 页面：显示、编队、数据链、姿态与校准、告警、按键、面板/语言、机型、
  回归快照、记录、诊断、HUD 引擎；
- 设置值变更立即写 `hud-config.json`；HUD 引擎页写 `hud-features.json`；
- 编辑范围：`全局（默认）` 或按机型覆盖（`EditScope.UseGlobal/UseVehicle`，
  写 `perVehicleOverrides`）；
- 按键行：文本编辑 + `捕获按键` 模态捕获（CTRL/SHIFT/ALT + 键名）；
- 运行时动作：编辑器内标记为“游戏内动作（编辑器只读）”，不静默执行；
- 冲突检测：800ms 轮询 `hud-config.json` / `hud-features.json` 时间戳，外部修改时提示
  “重新载入”，保存前询问是否覆盖；
- 只读/实时行（诊断、飞行日志、数据链状态）复用 MFD 自身取值，离线时显示为空/只读。

### 3.2 引擎开关归属

编辑器是 `hud-features.json` 的完整编辑入口：

```text
formation / tapes / dataBlock / alerts / status / navigation /
heading / fpm / bankScale / attitude / custom / legacyEngine
+ 自定义功能包列表
```

MFD 只提供其中高频项的快速开关（`Quick = true`），仍写同一份文件；集合来自共享定义，不再手写第二份列表。

## 4. 页面模型边界

需要区分两种“页面”：

### 4.1 MFD 设置页

```text
HUD 显示 / 编队 / 数据链 / 姿态 / 告警 / 键位 /
面板 / 机型 / 快照 / 飞行日志 / 诊断 / 引擎
```

- 运行时由共享设置定义构建；
- 编辑器通过 `运行时设置（MFD）` 完整操作；
- 不是 `mfd-pages.json` 中可自由编辑的行结构；
- 编辑器里以表单/列表形式呈现，而不是直接编辑内置页面的 JSON 行。

### 4.2 自定义页面

```text
mfd-pages.json:
  customPages    用户创建/可编辑的页面
  overrides      明确允许覆盖的内置页面字段（可选）
  builtinPages   不写入；运行时自有
```

页面记录建议带来源：

```json
{
  "origin": "builtin | custom | override",
  "editable": false
}
```

规则：

- `builtin` 页面在编辑器里只读参考；
- `custom` / `override` 才允许编辑页面树、行、绑定、动作；
- `mfdpageexport` 默认只导出自定义页面；
- `mfdpageexport --all` 仅用于检查/参考，不作为可编辑配置；
- MFD 的“自定义”页只保留入口与状态：打开桌面编辑器、重载配置、当前项目/配置档。

## 5. 编辑器工作台布局

```text
┌──────────────────────────────────────────────────────────────┐
│ 顶部：项目 / 保存全部 / 撤销重做 / 校验 / 预览 / 运行          │
├──────────────┬──────────────────────────────┬─────────────────┤
│ 左侧：结构    │ 中间：实时预览 / 页面预览      │ 右侧：Inspector  │
│ HUD 布局      │                              │ 单元 / 页面行 / 变量│
│ 自定义页面    │                              │ 设置项 / 功能包     │
│ 运行时设置(MFD)│                             │ 主题               │
│ 变量          │                              │                 │
│ 功能包        │                              │                 │
│ 主题          │                              │                 │
├──────────────┴──────────────────────────────┴─────────────────┤
│ 底部：问题列表（error / warning / info） + 状态栏                │
└──────────────────────────────────────────────────────────────┘
```

`运行时设置（MFD）` 面板：

- 分类：显示 / 编队 / 数据链 / 姿态 / 告警 / 键位 / 面板 / 机型 / 快照 / 飞行日志 / 诊断 / 引擎；
- 显示每个设置的当前值、默认值、`Quick` 标记；
- 可搜索、可重置单项/整页；
- 动作类操作（快照、导入、重置、导出）在编辑器中也可执行；
- 只读项（实时诊断/飞行日志）标注“运行中查看”。

窗口交互约束：

- 核心编辑不弹模态窗口；
- 文件选择、确认、退出提醒可以用 dialog；
- 保存、校验结果用状态栏 / 问题面板，不再弹“已保存” MessageBox；
- 所有面板可调大小，内容可滚动，适配 100%/125%/150% DPI；
- 表格表头/数据行统一主题色。

## 6. 典型流程

### 对局前准备

```text
打开编辑器
→ 布局 / 自定义页面 / 运行时设置(MFD)
→ 校验
→ 预览
→ 保存全部
→ 启动游戏
```

### 游戏内快速调整

```text
MFD 设置页 → 调整常用项（同一份 HudSettingsCatalog）
→ 写 hud-config.json / hud-features.json
→ 回到编辑器时提示重新载入
```

### 自定义页面

```text
编辑器：自定义页面 → 行/绑定/动作 → 保存
MFD：只执行和跳转
```

### 新增模块

```text
编辑器：新建模块 → 类型/数据源/位置 → 预览 → 保存为自定义单元
```

## 7. 文档服务

建立统一文档层：

```text
EditorDocument
  ├─ Undo / Redo 命令栈
  ├─ DirtyState
  ├─ Validate()
  ├─ SaveAll()
  ├─ Selection
  └─ FileStamp（运行时/外部修改检测）
```

所有面板只通过该层改数据，不再各自读写 JSON。设置类面板通过 `HudSettingsService` 写同一份配置文件。

## 8. 落地阶段

### Phase 0：观感与小交互修复（已完成）

- 引擎功能窗口加高并支持滚动，保存按钮不再被裁；
- 引擎功能标签改为真实实现；
- 功能包表头深色主题；
- 去掉“已保存”弹窗；
- `引擎` 菜单改为 `引擎工作台`，移除 `设置` / `视图` 中重复入口；
- MFD 页面入口明确为 `MFD 自定义页面`。

待办：

- `mfdpageexport` 的 `engine.row.engineFile.7: unknown bindingKey`；
- 无 `mfd-pages.json` 时提供“新建 / 导入”选择；
- 变量窗口和 MFD 页面窗口的 DPI 细节。

### Phase 1：共享设置层 + 编辑器运行设置（已完成）

- `WtHud.Mfd` 共享项目：`MfdPages` / `MfdItem` / `MfdTheme` + 运行时设置 helpers；
  运行时与编辑器都引用，编辑器不再引用 `WarThunderHud` exe；
- `MfdRuntimeHost` 注入运行时依赖；编辑器 `RuntimeAvailable=false`；
- `HudFeatureSwitches` 共享引擎开关定义；MFD Quick 子集 + 编辑器全量；
- 编辑器 `运行时设置（MFD）` 窗口，覆盖 12 个页面；
- 切换设置写 `hud-config.json`；HUD 引擎页写 `hud-features.json`；
- 机型覆盖 scope；
- 按键捕获；
- 运行时动作标记 / 禁用；
- 800ms 外部修改检测 + 重新载入 + 保存覆盖确认。

后续增强（不阻塞 Phase 2）：

- 设置页搜索、重置单项/整页；
- 实时行的“运行中查看”更明确提示；
- 引擎功能与功能包窗口并入统一壳。

### Phase 2：单窗口壳（已完成）

已完成：

- 主窗口三栏工作台：左侧 HUD 结构树 / 中间工作区 / 右侧 Inspector；
- 顶部工具栏：撤销、重做、刷新预览、校验、运行时设置、保存至本机设置、帮助；
- 中间工作区七个标签：
  `HUD 预览`、`HUD 画布`、`运行时设置（MFD）`、`HUD 单元`、`MFD 页面`、`变量`、`引擎功能`；
- 工具标签自动隐藏右侧 Inspector，使用整行宽度；`HUD 预览` / `HUD 画布` 保留 Inspector；
- `运行时设置（MFD）` 不再是模态窗口，嵌入中间工作区；`返回布局` 切回预览；
- `HUD 预览` 调用 `WtHud.exe preview`：
  - 启动时、保存后、手动“刷新预览”时更新；
  - 未保存编辑通过 700ms 去抖，把当前 `_set` 写到临时数据目录后生成预览，
    状态栏标注“未保存编辑”；
- 底部问题/校验面板：`HudLayoutValidator` 错误、预览/保存异常；
- 结构树搜索框接线：按模块/槽位/区域名称过滤，保留匹配祖先并展开；
- `EditorDocument` 轻量实现：状态快照（Layout/Text/Theme/Color），
  修改时压入撤销栈，支持工具栏/菜单/`Ctrl+Z`/`Ctrl+Y` 撤销重做；
- 修复 `SuccessBrush` 缺失导致的保存崩溃；
- 初始状态显示 `● 未修改`，不再一打开就显示已修改；
- 窗口 1600x920，左 260 / 右 320 列，预览固定 760x427，避免控件把窗口撑出屏幕。

保留为动作弹窗的瞬态交互：

- 文件选择（`mfd-pages.json`）、新增页面、新增行、绑定/动作编辑器；
- HUD 单元功能包信息、导入/导出文档；
- 按键捕获窗口；
- 这些是“动作/选择”对话框，不再承载主工作区工具。

已知细节（非阻塞）：

- 文本/主题表格里“尚未保存”的逐格编辑只在保存后进入 `_set`，撤销栈覆盖的是
  `_set` 状态与 Inspector/树操作；
- 选择同步目前是“树 → Inspector”，跨标签选择联动尚未做。

### Phase 3：HUD 单元与画布（已完成）

已完成：

- `HUD 画布` 工作区标签；
- 真实位置：`WtHud.exe preview ... <boxes.json>` 额外输出模块包围盒 sidecar：
  - `{ width, height, pixelsPerDegree, modules: [{ id, x, y, w, h, visible }] }`；
  - 编辑器画布优先用真实包围盒绘制模块标记（测试样张 10 个模块，16 px/°）；
  - 预览中未生成的模块回退为“锚点 + 偏移”示意标记并 fan-out 展开；
  - 运行时不可用时整体回退为锚点示意，并在问题面板提示；
- 画布交互：
  - 拖动：按 `pixelsPerDegree` 把像素位移换算成模块 `offset`（度），
    多选时整组拖动；
  - 多选：Ctrl 点击切换选中；空白处拖动框选；选中标记高亮；
  - 对齐：左/水平居中/右/顶/垂直居中/底；单选对齐画布基准，多选按选区包围盒对齐；
  - 复制：批量复制模块（新 id、偏移 +0.5、真实包围盒平移）；
  - 显示/隐藏：批量切换 `enabled`；
  - 重置偏移：按当前包围盒回退到原始位置；
  - 移动到其他 `group.region`（批量）；
  - 选择与左侧树、右侧 Inspector 同步；修改进入撤销栈并触发实时预览；
- 现有 HUD 单元能力：
  - 单元树、创建单元、添加子单元、删除、编辑（角色/图元/锚点/偏移/缩放/文字/
    StyleId/AnimationId/Color/Data）；
  - 保存 `hud-units.json` 并启用 `custom` 功能、导入/导出 HudUnit 文档、功能包元信息；
- 自定义功能包管理保留在 `引擎功能` 标签；
- 新建模块入口保留（`添加模块`）。

### 自定义图元增强（目标 HUD 验证后补齐）

为把参考图搓到接近 1:1，补齐了：

- `polyline` 自定义图元 + 点列 + `rotationDeg` + `dashDeg/gapDeg` + `closed`；
- `tape` 可配置滚动刻度带（数值表达式、标签格式、刻度/标签步长、像素/单位、当前值框/单位/次级读数开关）；
- `pitchLadder` 独立横向倍率：`bracketScale/gapScale/labelGapScale/hookScale/labelFontScale/maxRungDeg`；
- `heading` 可配置：`labelEveryDeg/tickEveryDeg/showValue/valueTens/showCurrentMark/labelFontScale`；
- `bankScale` 可配置为真实滚转刻度盘：`linear`（线性/弧形）、`horizontalScale`、`rotateWithBank`（刻度随滚转滑动/固定）、`tickEveryDeg/labelEveryDeg/tickSpanDeg/tickLenScale/labelFontScale`、`showPointer/showReadout`；
- 自定义图元/元素新增 `rotation` 表达式槽（如 `bank`），W 折线随滚转转动；编辑器的模块级/元素级 Inspector 均可编辑；
- 折线开放/闭合可控：`HudPrim.Closed`，自定义 `polyline` 默认开放、`closed=1` 才闭合；修复 W 旋转后被强制闭合的问题；
- `preview` 样例数据注入：`WT_PREVIEW_IAS/TAS/MACH/ALT/HDG/G/AOA/VY/FUEL`，以及 `WT_PREVIEW_ATT="pitch,bank"`；
- 滚转指示器验证：`bank=0` 两侧 15 固定、W 水平；`bank=+15` W 顺时针转 15°；`bank=-20` W 逆时针转 20°（见 `editor-shots/target-roll-strip.png`）；`rotateWithBank=1` 的滑刻度模式保留；
- 编辑器：新图元字段、`复制图元`、`阵列…`、`折线（W 形）` 与 `刻度带` 模板；
- 校验器接受新图元；
- 验证示例：`examples/target-hud-approx/`（对比图 `editor-shots/target-layout-compare.png`）。

仍保留的边界：

- 预览中未生成的模块（如部分告警/边缘/单位模块）仍用锚点示意 fan-out；
- 多选对齐按选区外接框，不是吸附网格/参考线；
- HUD 单元编辑仍是动作弹窗，未内联到 Inspector；
- 画布与机型配置档覆盖层尚未联动；
- 无辉光/粗体字效；`H` = 海拔（`alt`）、`760.0` = 雷达高度（`radioAlt`）、`+66 H` = 垂直速度（`vy`）、`A +00` = 法向加速度余量（`ny - 1`）均已绑定真实字段；参考图 `H4914` 只是另一飞行状态下的数值；
- 参考图 15/5° 刻度已实现为真实 `bankScale` 固定滚转刻度；W 已实现为随滚转转动的姿态/滚转指示符号，均非静态文字；
- 历史录像离线模拟：`replaypreview <record.jsonl> <outDir> [w] [h] [count] [t0] [t1]` 读取 schema 2 录像并渲染帧；`editor-shots/replay-j11b-contact.png` 为 8 帧实测。

### Phase 4：自定义页面、变量与功能（已完成）

已完成：

- **变量面板与使用位置**：
  - 保留变量 Name / Type / Value 编辑、添加/删除/保存；
  - 选中变量后扫描并列出使用位置：
    - `mfd-pages.json`：bindings / actions 的 Variable、Expression、Condition，
      page item 的 EnabledWhen；
    - 当前布局：模块槽位/元素的 Expression、Text、Visibility；
    - `hud-units.json`：单元 Text 与 Data 表达式（textExpression / visibleExpression 等）；
    - 自定义功能包：功能包文件中的 HudUnit 文本/Data 表达式；
  - 使用位置列表显示来源 + 位置 + 详情；双击或 `跳转到使用位置` 切换面板：
    - MFD 页面 → 切到 MFD 页面并选中对应 page/item；
    - 布局 → 切到 HUD 画布并选中模块；
    - HUD 单元 / 功能包 → 切到对应工具标签；
  - 变量保存校验错误进入底部问题面板。
- **自定义页面 docket 编辑**：
  - MFD 页面行补齐字段：Id、Unit、Step、Min、Max、Choices、EnabledWhen；
  - 页面补齐 NoCache；
  - 保存校验错误改为底部问题面板 + 状态栏，不再弹模态 MessageBox；
  - 修复 Min/Max 默认 double.MinValue/MaxValue 被格式化成超大数字/Infinity，
    导致保存 JSON 序列化崩溃的问题（空值恢复默认边界）。
- **catalog 选择器**：
  - 行 BindingKey / ActionId / SubPageId 右侧新增 `目录…` 按钮；
  - 弹出目录选择器：列表 + 过滤框，展示 label/kind/key；
  - 优先用 `mfd-catalog.json`；缺失时回退到当前文档已有 binding/action/subpage；
- **跨面板跳转**：
  - 变量使用位置 → 布局 / MFD 页面（精确选中）/ HUD 单元 / 功能包；
  - MFD 页面内部 `HUD 单元…` 仍可跳转；
- 自定义功能包管理（引擎功能标签）、新建模块入口保留。

已知边界：

- 变量使用位置扫描读的是磁盘上的 `mfd-pages.json` / `hud-units.json` / 功能包文件，
  未保存的 MFD/单元修改在保存前不会出现在使用位置中；
- 变量重命名不会自动改写已有表达式引用；
- 目录选择器在缺少 `mfd-catalog.json` 时只能用当前文档的已有条目；
- 表达式中的变量引用按标识符 token 识别，字符串字面量里的同名文本也会被计为引用。

### Phase 5：项目化与收尾（已完成）

已完成：

- **项目入口 `hud-project.json`**：
  - 数据目录根下的项目文件；记录 `name`、`description`、`dataDirectory`、`activeTab`、
    `selectedModuleId`、`selectedMfdPageId/ItemId`、`selectedVariable`、`files` 清单、
    `updatedUtc`；
  - 首次打开旧数据目录时自动从现有文件迁移生成（`hud-project.json`），不移动旧文件；
  - 启动时恢复上次标签、画布模块、MFD 页面/行、变量选择；
  - 关闭、保存全部、保存项目、切换标签时更新项目状态；
  - `文件 → 项目信息…` 编辑名称/说明；`保存项目`；`打开项目…`（同目录直接加载，
    不同目录重新启动编辑器并切换 `WTHUD_DATA_DIR`）；
  - 底部状态栏显示 `当前配置档 … · 项目 <name>`。
- **保存全部**：
  - `保存至本机设置` 保存布局/文本/颜色 + 项目状态，并刷新预览；
  - 工具标签（MFD 页面 / 单元 / 变量 / 功能）仍各自保存自己的文件。
- **全量校验 / 问题面板**：
  - 工具栏 `校验` 调 `CollectProjectProblems()`：
    - 项目必需文件（layout/text/theme/config；color 可选）；
    - 布局 `HudLayoutValidator`；
    - 变量 `HudVariableStore.Validate`；
    - MFD 页面 `HudPageDocument.Validate` + catalog；
    - HUD 单元 `hud-units.json`；
    - 自定义功能包文件；
  - 所有错误进入底部问题面板，状态栏显示通过/问题数。
- **迁移旧文件**：
  - 兼容旧数据目录：无 `hud-project.json` 时自动创建并登记已有文件；
  - 旧/不完整项目缺字段时补齐 `schemaVersion/dataDirectory/files`；
  - 不重命名、不移动现有 `hud-*.json` 文件。
- **清理旧模态窗口**：
  - 主工具窗（运行时设置 / HUD 单元 / MFD 页面 / 变量 / 引擎功能）均已内联为工作区标签；
  - 保留的模态窗仅是动作/选择对话框（文件选择、添加页面/行、绑定/动作编辑、单元编辑、
    按键捕获、项目信息、目录选择、帮助/确认）。

已知边界：

- `保存全部` 不自动触发 MFD 页面 / 单元 / 变量 / 功能包内部未保存表单的保存；
- 跨数据目录 `打开项目…` 会重启编辑器；
- 项目清单只登记根目录的已知 JSON 文件，不包含 presets/recordings 等目录；
- 单元编辑仍是动作弹窗。

## 9. 验收标准

- 编辑器可完整操作 MFD 设置页的全部设置项：显示、编队、数据链、姿态、告警、键位、面板、机型、快照、飞行日志、诊断、引擎；
- MFD 是同一套设置定义的快捷入口，不是第二套实现；
- 引擎开关只有一套定义，编辑器全量、MFD 快速子集，数量/项数一致；
- 纯实时页面在编辑器中只读或标注需运行中查看，不伪造数据；
- MFD 不存在页面/绑定/动作/单元结构编辑入口；
- `mfd-pages.json` 只包含自定义/覆盖页面；
- 核心编辑不弹模态窗口；
- 默认路径仍保持 0.7.4 parity；
- 编辑器 0 error / 0 warning，启动 smoke 通过。


### 运行时变量与自定义告警

- 宿主每帧将 alert/gear/flaps/airbrake/nav/edge/notice 状态注入 `HudEvalContext.Variables`（`HudRuntimeVariables`），供自定义模块的 `visibility`、文本、旋转、tape 表达式使用；
- 自定义表达式编译已传入 `context.Variables.Keys`，用户变量（`hud-variables.json`）也可用于自定义模块；
- 目标布局用 `target.alerts` / `target.notice` / `target.nav` / `target.edge` 重做告警/导航/边缘区，旧 `bottomAlerts`/`speedAlerts`/`edgeReturn`/`nav*` 保持停用；
- `horizon`/`noseRef` 保持关闭（参考图无地平线/机头基准线，姿态由俯仰梯+FPM+滚转刻度承担）；
- 回放告警判定为近似：超速/失速/AOA/起落架/襟翼/减速板可由录像计算；地形/燃油流量不在录像中，`PULL UP`/`SINK RATE`/`BINGO`/提示不触发；
- 验证：`editor-shots/alert-showcase.png`、回放 `replay-overspeed/frame-001.png`（IAS 1512 → REDUCE SPEED）、`selftest` 781。


### 减速板与 A-10 deceleron

- 实时 overlay 保留原逻辑：普通机型按百分比变化判收放并显示 `AIR BRAKE OUT/IN`；A-10 家族用减速板按键状态显示 `AIR BRAKE` 稳态、不推断收放；
- 新风格告警条通过 `airbrake_out`/`airbrake_transit`/`airbrake_text`/`airbrake_transit_text` 消费；
- 预览变体 `airbrakesteady`/`airbrakeout`/`airbrakein`/`deceleron`；回放中 A-10 不显示减速板（无按键记录）、普通机型只判稳态；
- 验证：`editor-shots/airbrake-showcase.png`、selftest 786。


### 三文件项目格式（1.0）

- 新工程拆为 `hud-layout.json`（placements）+ `hud-modules.json`（引擎原生 feature/units 模块）+ `hud-color.json`（主题/样式/文本）；布局按模块 id 引用，缺失模块只提示并忽略；
- 旧包由 `HudProjectStore` 自动识别并转换，旧文件备份到 `legacy-v1/`；
- CLI：`projectconvert` / `projectvalidate`；详见 `docs/project-format.md`；
- 编辑器和引擎渲染路径的切换是下一步；当前渲染仍走旧路径，selftest 786。


### 1.0 三文件工程：渲染与编辑器接入

- `HudProjectRenderer` 用新引擎渲染 layout/modules/color：feature 模块（heading/pitchLadder/bankScale/fpm，参数化并复刻旧梯子的旋转/包围盒缩放/偏移）与 units 模块（Text/Line/Polyline/Tape，表达式/显隐/颜色 token/自定义闪烁/旋转，目标刻度带）；`preview`、`replaypreview`、实时 overlay 自动识别新格式；
- 目标参考图 vs 新引擎渲染：0 像素差异（pitch 8 / bank 0）；bank +15/-20：4 像素抗锯齿差异；
- 编辑器通过 `HudProjectBridge` 新格式 ↔ 旧 UI 模型桥接：打开新工程、保存只写三文件、旧包打开时自动转换；
- 每个 JSON 文件带 `wthud: { format, version, data }` 壳子；`AppPaths` 不再向新工程目录补种旧的 `hud-theme.json` / `hud-text.json`；
- 目标示例 `examples/target-hud-approx` 已转为新格式，旧包备份曾在 `legacy-v1/`（已随 v1.0.3 仓库瘦身清理）；`examples/target-hud-v2` 已合并删除。


### 专属后缀、文本归模块与单文件包

- 1.0 三文件使用专属后缀：`hud-layout.hudlayout` / `hud-modules.hudmodules` / `hud-color.hudcolor`；
  自定义导出名（如 `布局1.hudlayout`）由后缀识别内容，`wthud` 壳子保留并校验；旧 `.json` 兼容。
- 文本覆盖移入模块文件（`texts` / `textOverrides`），颜色文件只负责主题/样式覆盖；旧 split 颜色
  文件里的文本在加载时迁移到模块。
- 单文件包 `.wthudpkg`：`format: "package"`，data 含 layout/modules/color；Core 提供
  `SavePackage`/`LoadPackage`，CLI `projectpack`/`projectunpack`，编辑器导出/导入。
- 编辑器「导出配置」：`完整工程…` 先输入自定义文件名（`布局1` → 三件套 + extras），`单文件工程包…` 导出
  `.wthudpkg`，`自定义范围…` 选内容后同样输入文件名；`仅布局…/仅模块…/仅颜色…` 单文件导出；
  导入按后缀/内容分发，`.wthudpkg` 可选择导入布局/模块/颜色；缺失模块只提示忽略。
- 内置默认文件保留在数据目录（`hud-layout.hudlayout` 等）；导出的自定义文件不覆盖内置文件。


### 分辨率适配、uiScale 与实时修复

- 1.0 渲染以 1280×720 为设计基准：自定义单元的字体/刻度间距/线宽随屏幕高度缩放，feature 用
  `PxPerDeg`；实时 overlay 的参考像素由 `720 / VerticalFovDeg` 推导（不再受 `PxReferenceHeight` 影响）；
- 布局 `uiScale`（默认 1.0，目标 0.65）在渲染后围绕屏幕中心统一缩放 prim；编辑器保存/导出保留；
- 修复实时 overlay 仍调用旧 `HudCustomizationLoader` 生成旧文件的问题：新工程走 `HudProjectBridge`
  桥接，不再写入 `hud-layout.json` / `hud-theme.json` / `hud-text.json`；
- 目标示例预览/回放/告警图按 `uiScale 0.65` 重新生成；1.0 为参考图校准态。


### 俯仰梯固定机头基准

- 目标 pitchLadder 不再按可见 rung bbox 缩放/平移（旧自定义模块变换会随 rung 进出裁剪或滚转
  改变 bbox 中心，导致整体跳位并拖动 noseRef 粗短横线）；
- 改为绕固定机头基准 `BaseCenterYDeg` 旋转/缩放；模块参数 `noseOffsetDeg` 决定机头基准相对屏幕
  中心的位置（目标 1.235°）；`engine.attitude.noseRef.l/.r` 水平固定，rung 间距 = `GeometryScale`×度数；
- 参考态仍与旧渲染 0 像素差异；新增 selftest（pitch 变化机头线不动、rung 线性、bank 不动机头线）；
- 编辑器通过 `HudProjectBridge` 保留 `noseOffsetDeg` 参数。


### 三环仪表、击落播报与编辑器桥接补充

- Gauge 支持 `valueExpression` / `showNeedle` / `showValue`；三环仪表 `target.gauges` 横向排布
  AOA / IAS / FUEL：AOA 用 `aoa`、IAS 用 `ias`、FUEL 用 `fuelFrac * 100` 驱动指针，中心分别显示
  `fmt(aoa,1)°` / `fmt(ias,0)` / `fuel_time_text`（新增运行时变量 `fuel_time` / `fuel_time_text`）；
- 击落播报 `target.splash` 由工程渲染器按旧 SPLASH 风格绘制（`opt.SplashMain/Sub/Alpha`），
  位置由布局 placement 决定（目标：顶部中央 -23°）；live `/hudmsg` 触发；
- 编辑器桥接新增 Gauge ↔ 旧 `ring` 形状，`showNeedle/showValue` 通过参数往返，目标工程保存后
  三环仪表/击落播报/机头基准参数均保留；
- 目标布局微调：A/H 短线居中对齐数字；机头基准线内移到 A/H 内侧（`noseRefInnerDeg/OuterDeg=3.5/5.1`）；
  高度带/数据块与左侧镜像（altTape (-12.6, 0)、dataTR +3.5°）。


### 瞄准模式迁移

- placement 新增 `aim`（offset/scale/visible）；`HudProjectRenderer` 按 `opt.ZoomBlend` smoothstep 混合，
  覆盖 feature 模块、units、placement 偏移/缩放/隐藏和 splash；
- 目标 aim 布局：heading/bank/W 上移 7°，ladder 下移 5°，左右条带/数据块外移 ±7°，三环下移 4°，
  splash 上移 7°；A/H、告警、导航保持；
- `HudProjectBridge` + 转换器双向映射旧 `Aim` 与 `placement.aim`；编辑器保存保留；
- 修复 pitchLadder 在 aim 下被 `BaseCenterYDeg` 抵消的问题；`preview ... zoom` 可验证。


### 俯仰梯裁带与 90° 范围

- target `pitchLadder`：`maxRungDeg=90`、`clipTopDeg=-15.87`、`clipBottomDeg=18.37`（屏幕中心相对的基础度数）；
  `EngineAttitudeFeature.ClipTopYDeg/ClipBottomYDeg` 对主梯级做整条丢弃、对跨边界线/钩裁剪、标签按字形框
  收缩；机头基准线带内才画；裁带屏幕固定，aim 下梯子下移。
- 参考态 pitch 8 与裁剪前 diff 0；`WT_PREVIEW_ATT="45,0"` / `"85,0"` / `"-20,0"` 可验证。


### 新功能在编辑器里的入口

- 项目信息：`HUD 整体缩放 uiScale`（写回 layout）；提示瞄准/俯仰梯参数位置；
- 模块「瞄准覆盖」：旧 `HudAimOverride` 字段直接映射 placement.aim（target 的 10 个模块可编辑）；
- pitchLadder 参数面板补充：`noseOffsetDeg`、`noseRefInnerDeg`、`noseRefOuterDeg`、`clipTopDeg`、
  `clipBottomDeg`（`maxRungDeg`/`rungClipDeg` 已在参数目录）；
- target.gauges：Gauge ↔ 旧 `ring` 形状往返，可编辑位置/角度/量程/刻度/半径；文字单位可编辑；
- 保存仍写新三件套；目标经编辑器保存后普通/瞄准预览 diff 0。


### 画布防误触与面包屑修复

- 「HUD 画布」工具栏右侧新增 **拖动位置** 开关（默认关闭）：
  - 关闭：点击模块只选中；点击空白只清空选择；不启动拖动、不启动框选；
  - 开启：可拖动已选模块（3px 死区，点击不位移）、空白拖动框选、Ctrl 多选；
  - 选择高亮不再改变边框厚度（原 1px→2px 会让内容位移 1px），改为固定 1px 边框 + 背景/描边高亮；
  - 拖动结束仅在真正移动时 RefreshCanvas/MarkDirty；普通点击不再重建画布，修复“选中后自己动”。
- 右侧检查器顶部面包屑由硬编码「G 值行」改为动态 `区块 › 区域 › 模块 › 元素 › 槽位`，
  随树选择/画布选中/框选/清空/撤销更新。
- 项目模式下 `ReloadCustomization` 走项目桥接而不是旧加载器，避免把旧 `hud-layout.json` /
  `hud-text.json` / `hud-theme.json` 写回 1.0 目录。
- 选中模块不再自动挂空 `Animation`（原 `KeyframeEditor` 无条件 `module.Animation ??= new` 会让
  点击后保存多出 `animation: none`）；只有添加关键帧时才挂载。验证：点选 target.dataTL 后保存，
  三个工程文件与保存前 SHA-256 完全一致。


### MFD 引擎文档化与引擎默认开启（1.0 收尾）

- MFD 页面导出/加载改为全量引擎文档：`mfd-pages.json` 26 页 / 229 行（12 顶层 + 14 子页），动态页
  （机型列表、收到的配置、ConfigConfirm）带 `builderKey`；`MfdPageRegistry` / `MfdBindingCatalogAdapter`
  递归注册子页。
- `MfdPageRenderer` 只从文档构建顶层页/子页；缺失自动生成、旧 12 页部分文档自动补齐（备份 `.bak`）；
  非法文档回退内置页不覆盖。
- 编辑器 `MFD 页面` 首开自动 `EnsureDocument`；`运行时设置（MFD）` 与 F1 面板共用同一 `BuildEffective`；
  `mfd-pages.json` / `mfd-catalog.json` 随发布包/安装器发放并种子到数据目录。
- 12 个引擎开关默认 `true`（含 `legacyEngine`）；`hud-features.json` 缺失键按默认开补齐，显式 `false`
  可关闭；默认 HUD 走引擎路径，parity 保持 OK。
- 官方风格更名：布局1 = 经典（`legacyEngine` 引擎迁移），布局2 = 目标（1.0 工程）。
- 旧格式目录只在编辑器“保存”时迁移：打开不写盘；保存前备份 `legacy-v1/`，`hud-config.json` 不动。


### 统一「导入布局」入口（布局1/布局2/自定义）

- 顶部 `导入布局` 按钮 + `文件 → 导入布局…`；官方与自定义布局是同一套配置，共用
  `OfficialStyleApplier.ImportFolder` / `ImportColorFile` / `ImportPackage`。
- 文件夹整套导入；单文件只替换对应配置（`.hudcolor`→仅颜色、`.hudlayout`→仅布局、`.hudmodules`→仅模块）；
  官方快捷项只是 `configs/styles` 文件夹 + 颜色；导入前 `backup-import-*`，`hud-config.json` 不动。
- CLI：`--import-layout <folder>`、`--import-color <file>`、`--apply-style <tag>`。


### 工作流优化（2026-12-17）

- 统一导入：`ImportFolder` 任意命名识别（三件套/旧布局/单色）+ 扩展随文件夹；多选走临时目录同路径；
  官方经典保留本机功能开关；`--import-package` / `--restore-backup`。
- 可移植工程：`HudProjectPackage{name,description,extras}`；`CollectExtraFiles/WriteExtraFiles`；
  完整工程导出与 `.wthudpkg` 带 MFD/变量/单元/功能；`hud-project.json` 绝对路径失效回退项目目录。
- 项目工作区：`EditorWindow.Workspace.cs`（新建/另存/转换、便携启动、备份恢复、未保存守卫）；
  `新建/另存/转换` 共用对话框，来源可为空白/当前/布局1/2/布局文件夹；旧布局转 1.0。
- 保存与名称：`保存项目` = 全部保存；`LayoutName/LayoutDescription` 经 bridge 往返；项目信息可改两套名称；
  恢复默认按 1.0/经典分支；关闭未保存三选。
- 文字：`全部文本` 1.0 模式列目标单元 textExpression；覆盖写入 `texts[unitId]`，渲染层字面量优先。
- 预览：场景/分辨率控件；`aim`/`warnings` 预览变体；未保存预览写同格式临时工程。
- 单元/模块：修复 BuildDocument 递归，草稿保留，安装仅新增单元；添加模块支持恢复官方目标模块/克隆。
