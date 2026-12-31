## 1.0.3-rc.1（预发布 · 编辑器体验版）— 2026-12-31

> 说明：Release notes 与发布校验和属于 GitHub Releases 资产，**不随仓库保存**（本文件是开发变更日志；发布说明见 GitHub Releases / 本地 `dist/release-*/`）。

> 预发布 v1.0.3-rc.1：版本号/安装器/便携包已按 rc 重打（`dist/release-v1.0.3-rc.1/`）；完整说明见 `RELEASE_NOTES_v1.0.3-rc.1.md`。1.0.2 发布物未动；手册仍为 1.0.2。

- **仓库瘦身（tag `v1.0.3-rc.1` 之后）**：清理 33 个远端 tracked 旧文件（约 38.8MB）：旧交接/调研草稿（01~05、AI-HANDOFF/HANDOFF*、1.0-acceptance）、旧 rc 发布说明（rc.2/3/4）、旧手册 v1.0.0 备份与旧封面/旧命名重复 docx、与根目录字节相同的重复手册 PDF 及旧封面 png、12 张无引用旧截图、旧 MCP rc.2 tgz；同步更新 `docs/README.md`、`docs/manual/README.md` 与 2 处历史验收引用。保留仓库根 `使用手册.pdf` / `使用手册-可编辑稿.docx`；GitHub Release 附件与 git 历史不受影响。
- **仓库瘦身（二，2026-12-31）**：再清理 19 个旧文件：`archive/legacy/布局1-0.7.4/`（9）、`examples/legacy-default/`（2）、`examples/target-hud-approx/legacy-v1/`（4）、旧 roadmap/兼容性文档 `docs/roadmap-1.0-hud-engine.md`、`roadmap-animation-api.md`、`roadmap-feature-system.md`、`compatibility-0.7.4.md`（4）。同步更新 `configs/styles/布局1|布局2/README.md`、`docs/control-bus.md`、`examples/README.md`、`examples/target-hud-approx/README.md`、`docs/editor-workbench-design.md`、`docs/project-format.md`、`docs/engine-examples.md`（`engineexamples` 仍可在本地生成 legacy-default）。其他旧文档/示例暂不动。
- **动画模型 v1.0.3：一套 clip + 一套 evaluator + 旧数据自动迁移**：
  - 新模型 `HudAnimationClip`：分属性轨道（`opacity / offsetX / offsetY / scale`），每键 `easing`（`linear/hold/easeIn/easeOut/easeInOut/sineIn/sineOut/sineInOut`），`loop/once`；`gate`（false 暂停、保持静态可见）、`freeze`（true 静态全亮）、`speedExpression`（新 clip 为倍率；旧 Hz 表达式经迁移换算）。`HudAnimate` 改为唯一 evaluator；旧 `Mode=blink/pulse` 生成精确等价关键帧（blink=hold 阶跃；pulse=5 键 + sineIn/sineOut）；旧 `keyframes/Easing` 从 1.0.3 起真正生效。
  - runtime：`HudProjectRenderer` 对 **feature 模块 + units 模块** 均落地“模块默认动画 → unit 继承”；`HudUnit.Animation` / `HudUnitRecord.animation` 支持 HUD 单元 inline clip（`AnimationId` preset 仍可用，inline > preset > module > legacy data）；旧 `animationGate/Condition/SpeedExpression/SteadyExpression` 兼容映射；旧 `HudAnimationSpec` / `animationMode` 数据读取时归一化，不再有第二 runtime 分支。`HudLegacyProjectConverter`/`HudProjectBridge` 改为保存/读回 inline clip。
  - 新增 selftest 6 条（分轨合成、loop/once、hold 阶跃、sine 曲线、gate/freeze/speed、hud-units inline clip JSON 往返）；既有动画/Cross/预设测试全通过（0 FAIL）。CLI preview 验证：模块新 tracks 与旧 keyframes 在 `WT_PREVIEW_ANIM_TIME` 下均生效（feature 模块 134→126 prims @opacity0；units 模块 134→131；once @t=2 保持末帧）。
  - **触发 demo**：`wt-hud-test/tutorials/anim-trigger-demo`（target.gauges：`trigger=alert_terrain_impact`、`loop=once`、0.55s 弹出→保持末帧）；`anim-trigger-contact-sheet.png` 四格（t=0 放大1.22/上浮1.8°/opacity0.10；t=.12 全亮；t=.30 回原尺寸；t=.55 末帧0.62/1.04）；t=.70 仍为末帧（once 不循环）。时间轴预览用 `WT_PREVIEW_ANIM_STATE=@default` 强制默认 clip 并以播放头为本地时间，故可直接看完整弹出；真实 overlay 才按 trigger 边沿触发。
- **编辑器预览加载自定义 HUD 单元 + HUD 单元时间轴（2026-12-30 深夜）**：
  - **预览加载自定义 HUD 单元**：`WtHud.exe preview` 的 1.0 分支在项目渲染后，通过 `HudFeatureFile.Load` + `HudCustomFeatureLoader.Load` 加载 `hud-units.json`（及已启用自定义包），把 `hud-units.json` 的自定义单元用 `BuildEngineCustomPrims` 追加进预览；`BuildEngineCustomPrims` 的 `HudPresentationContext` 现在带 `WT_PREVIEW_ANIM_TIME`、`WT_PREVIEW_ANIM_STATE`、`AnimationScopeKey`，所以自定义单元也支持时间轴播放头/强制状态/触发与多状态动画。同步把实机 overlay 追加自定义单元的条件从“仅 classic 布局”放宽到全部 1.0 布局（`classicLayout` 专门的地形撞击告警计算仍只在 classic；Cross 自身仍有 `visibleExpression=alert_terrain_impact`），保证预览与实机一致。
  - **HUD 单元时间轴**：「HUD 单元」页工具栏新增「HUD 单元动画时间轴…」→ 弹出 `hud-units.json` 自定义单元选择器（含子单元，显示 id/图元/文本）→ 选中后在主页面嵌入时间轴编辑该单元的 `animation`（与模块/元素同一 `AnimationTimelinePanel`：分轨、关键帧、预设、loop/once、gate/freeze/speed、触发、多状态、撤销重做、复制粘贴、播放跳帧/精确帧）；上方主预览已加载自定义单元，所选单元动画实时可见。
  - **保存/迁移**：HUD 单元动画修改即时写回 `hud-units.json`（`WriteHudUnitAnimationSpec`：`record.Animation = spec`，清 `AnimationId` 与旧 `animation*` data 键；独立于项目保存，不置 `MarkDirty`）。旧的 `AnimationId` + `animationSpeedExpression/Steady/Gate/Condition`（如官方 Cross `warning-flash`）首次保存时转为等价 inline clip（hold 关键帧；speed 表达式换算为 `(旧表达式) / 基础速度`；steady→freeze；gate/condition 保留），之后在同一时间轴可改；`visibleExpression` 等 data 不动。
  - **验证**：新 demo `wt-hud-test/tutorials/anim-hudunit-demo`（布局2 + `hud-units.json` 的 `demo.badge`：Text “HUD 单元动画”，1.6s loop opacity 0.25↔1 / scale 0.92↔1.08 / offsetX 0↔3°；保留三环呼吸）。真实 preview prims 134→135，左上角黄色像素 t=0/0.4/0.8/1.2 = 0/192/304/192（t=0 极淡），`anim-hudunit-contact-sheet.png` 实拍可见黄色文字从暗小→亮大右移→变暗。编辑器实操：HUD 单元 → HUD 单元动画时间轴… → chooser 列出 `demo.badge` → 打开后时间轴显示三条曲线（0.00/1.60s）→ 播放并暂停在 0.70s：上方主预览同时出现黄字变亮/变大/右移 + 三环呼吸（`ui-hudunit-timeline-0.70.png`、`ui-hudunit-timeline-0.00.png`、`ui-hudunit-chooser.png`）；状态栏保持“未修改”（仅播放未改数据）。`selftest` 0 FAIL。
  - 边界：HUD 单元选择器只列本工程 `hud-units.json`（不列其他包文件）；旧 `AnimationId` 保存会迁移为 inline clip（旧字段清空）；HUD 单元时间轴写盘即时，不走“保存至本机设置”；元素级时间轴 UI 实测、表达式二级页、`aim` 模型仍待做。
- **Cross 旧动画迁移实测（2026-12-30 深夜）**：
  - 测试工程：`_installer-test/hudunit-cross-migration`（layout1 + terrain-impact，测试副本 `visibleExpression=true` 便于 preview 观察；真实 alert 门控逻辑未改）；基线 `_installer-test/hudunit-cross-baseline`；证据副本 `wt-hud-test/cross-migration-test/`；报告 `wt-hud-test/cross-migration-test/Cross旧动画迁移测试报告.md`。
  - UI 实操：HUD 单元 → HUD 单元动画时间轴 → 选中 `official.terrain-impact.cross` → 时间轴读到 `0.00/0.63s`、hold 关键帧、`freeze=terrain_impact_steady`、`speed=(terrain_impact_blink_speed) / 3.2` → `＋状态`/`－状态` 触发写盘 → `hud-units.json` 迁移为 inline `animation`：`animationId=""`、旧 animation* data 清掉、`visibleExpression` 等保留 → 重开时间轴仍正常（`cross-migration-before-ui.png` / `cross-migration-after-ui.png`）。
  - **逐像素对比**：迁移前（legacy）vs 迁移后（inline）在 `WT_PREVIEW_ANIM_TIME=0/0.1/0.25/0.35/0.5` 各渲染；`preview`（layout1+Cross，1280×720）与 `enginepreview`（`WT_PREVIEW_TERRAIN_IMPACT=1`，仅 Cross 文档）共 10 组全部 **maxdiff=0 / changed_px=0**。
  - 新增 selftest `animation migration v1`：`terrain_impact_blink_speed=7.6` 下 legacy 与迁移后 inline clip 在 10 个时间点 hidden/opacity 全等；steady=true 两者都静态全亮（1）；steady=false、0.2s 两者都在暗相位（0）。`selftest` **0 FAIL**。
  - 顺手修：HUD 单元长 id 时时间轴顶栏标题省略（tooltip 全文）+ 预设/循环宽度微调，`0.00 / 0.63 s · 预览#2` 不再被裁切。
  - 未覆盖：真实游戏内 overlay 触发（用 preview/enginepreview + selftest）；alert 门控本身（测试副本强制 visibleExpression=true，真实 Cross 门控未动）。
- **主题统一小残留收尾（2026-12-31 追加）**：App.xaml 新增蓝色 `ScrollBar` 模板（纵向/横向，InputBrush 轨道 + BorderStrongBrush 圆角滑块 + Accent hover/drag）——旧页面与对话框的浅色系统滚动条全部变蓝；fallback 对话框按钮圆角 6→8 与主页面 SecondaryButton 一致。实拍 `wt-hud-test/theme-sweep/theme-variables-scrollbars.png`、`theme-mfd-bindings-scrollbars.png`。补点测：MFD 绑定行选中 →「ƒx 绑定 Condition」→ 打开「编辑表达式 · MFD 绑定 · Condition」，取消关闭。selftest 0 FAIL。
- **全量蓝主题统一（2026-12-31 追加）**：旧工作台页面/弹窗不再用深灰黑 `EditorUi`，整体并入主编辑器蓝主题：
  - `EditorUi` 调色板（Background #0A2E63 / Panel #0B346B / Input #082958 / Border #2A6299 / Text #F5FBFF / Muted #8FB9E0 / Accent #8DEBFF / Warning #FFD166）一处换色覆盖 382 处引用（HUD 单元页、变量页、MFD 页面/绑定动作对话框/总线、运行时设置、遥测字段、引擎功能、项目/组合等）；`EditorUi.Button` 优先用主窗口 SecondaryButton。
  - App.xaml 对话框 fallback Button/TextBox/CheckBox/ComboBox 改蓝；新增 DataGridColumnHeader 蓝底深蓝字样式（表头不再白底）。
  - 时间轴 dock + Canvas 换主蓝（RulerBg #0D3A79 / RowEven #0B346B / RowOdd #0A2F5E / Grid #1C4F85 / Curve #7CE38B / KeyFill #8DEBFF / KeySelected #FFD166）。
  - 实拍：`wt-hud-test/theme-sweep/`（theme-hudunits.png、theme-variables.png、theme-mfd-pages.png、theme-mfd-bindings.png、theme-timeline.png、测试记录）。残留：系统滚动条仍浅色；一部分旧弹窗内联按钮用 6px 圆角 fallback（主页面 8px）；未逐个点测全部旧对话框。selftest 0 FAIL。
- **时间轴预览变量覆盖 + 自动命中状态显示（2026-12-31 追加）**：
  - 仅预览的变量覆盖 `WT_PREVIEW_VAR_OVERRIDES`（`HudPreviewVariables`；WithFlightVariables 末尾 + preview projectContext 应用；aim_blend 自动派生 aim_active；不写数据/不影响实机）。时间轴状态行新增「预览变量…」蓝色对话框：inflight / alert_terrain_impact / terrain_impact_steady / alert_stall 三态（继承/true/false）；terrain_impact_tti / terrain_impact_blink_speed / aim_blend 数值（空=继承）；清空覆盖/应用并刷新。
  - 自动条件预览显示命中状态：`WT_PREVIEW_ANIM_REPORT=1` 时 `HudAnimate.EvaluateStateful` 预览路径输出 `ANIMSTATE<TAB>run<TAB>状态名`，Editor 解析去重后更新时间轴标签「自动命中：巡航呼吸」/「强制：默认 clip」等。
  - 实测：CLI anim-states-demo：默认→cruise；`inflight=false`→未命中→default（2833px diff）；`alert_terrain_impact=true`→alarm（4746px）。Cross：t=0.1 默认亮 vs `terrain_impact_blink_speed=12` 暗（5832px）；`+terrain_impact_steady=true` 常亮（与默认一致）。UI：自动→「自动命中：巡航呼吸」预览#4；预览变量把 alert_terrain_impact 设 true→「自动命中：告警闪烁」预览#6，数据仍「未修改」。截图/记录 `wt-hud-test/timeline-condition-test/`（preview-variables-dialog.png、preview-auto-matched-cruise.png、preview-override-alarm-matched.png）。修复 PreviewVariablesDialog 打开即崩（FindResource→MainWindow.TryFindResource）。selftest 0 FAIL。
- **时间轴状态条件/触发接入表达式页 + 按条件自动选状态预览（2026-12-31 追加）**：
  - `AnimationTimelinePanel` 状态行：条件/触发输入框旁新增「ƒx 编辑…」→ 蓝色表达式二级页（动画模板优先；标题「动画触发（默认 clip）」/「状态条件 · <状态名>」；预填当前表达式）；保存写回条件框并 ApplyToOwner + 刷新预览。
  - 新增「按条件自动选状态」复选框：关闭保持强制当前状态/默认 clip 预览；开启时 `PreviewStateKey=null`（不传 `WT_PREVIEW_ANIM_STATE`），由 `WtHud.exe preview` 内的 `SelectState` 按 states 条件顺序求值（与运行时同一逻辑，用预览场景/样例变量）。挂 `Checked/Unchecked` 而非仅 `Click`，UIA Toggle/程序化切换也能刷新预览。
  - 实测（`_installer-test/states-timeline-auto-test`）：告警状态条件预填 `alert_terrain_impact` → 表达式页改为 `alert_stall` → 保存 → 时间轴条件框 `alert_stall`、状态已修改、预览#4；勾选自动条件后预览#2→#4，预览区 3776 px 变化（est/inflight=true 命中 cruise，opacity 0.55→0.35 起）。截图/记录：`wt-hud-test/timeline-condition-test/`（`timeline-condition-editor.png`、`timeline-condition-saved-alert-stall.png`、`timeline-auto-off.png`、`timeline-auto-on.png`、测试记录）。
  - 未做：自动命中状态名显示；告警类变量在 est 预览中为 false（自动预览只能匹配当前样例为真的条件）；HUD 单元时间轴上的 ƒx 未单独点测。selftest 0 FAIL。
- **MFD 表达式入口收尾（2026-12-31 中午 追加）**：MFD 行编辑 `EnabledWhen` 旁新增「ƒx 编辑表达式…」；绑定/动作对话框 Bindings 网格显示 `Expression`/`Condition` 两列并新增「ƒx 绑定 Expression」「ƒx 绑定 Condition」按钮（与 Actions 的 ValueExpression/Condition 一并走蓝色表达式二级页，保存写回行属性并刷新网格，仍需「应用」/「应用修改」）。UI 实测：MFD 页面 → 绑定/动作… 对话框真实打开；Actions 选中 `terrain.set.auto` →「ƒx 动作 ValueExpression」→ 蓝色表达式页标题「MFD 动作 · ValueExpression」正常，取消关闭。截图 `wt-hud-test/display-model-test/mfd-binding-dialog.png`、`mfd-action-expression.png`。未点测：绑定/EnabledWhen 按钮的保存→应用→落盘完整路径（编译通过）；MFD 主对话框仍为旧深色主题。selftest 0 FAIL；已 push。
- **HUD 单元编辑弹窗主题统一（2026-12-31 凌晨 追加）**：`EditorWindow.EngineUnitEditor.cs` 的完整 `编辑 HudUnit` 弹窗从旧 `EditorUi` 深灰黑改为 `Pal` 蓝主题（与主编辑器一致）；「应用」复用 PrimaryButton，字段按钮/清空按钮复用 SecondaryButton 圆角样式；DataGrid、输入框、颜色框换蓝配色。截图 `wt-hud-test/display-model-test/hudunit-editor-blue.png`。仅视觉改动；DataGrid 表头/滚动条仍为系统浅色默认模板（未自定义）。selftest 0 FAIL。
- **HUD 单元 Data / MFD 动作表达式入口补测与接入（2026-12-31 凌晨 追加）**：
  - HUD 单元 Data：「ƒx 编辑表达式…」按钮在新建/非 base 单元完整编辑对话框中已确认存在、可点；未选行时弹出「先在 Data 表格里选中一行（Key 非空）…」提示。说明：HUD 单元页树为旧布局适配草稿（base 单元弹窗只有偏移/缩放/主色/启用）；`hud-units.json` 自定义单元走「HUD 单元动画时间轴…」。完整「选中 Data 行→表达式页→写回」未点测（DataGrid 单元格输入需键盘），仅编译通过。
  - MFD 页面：绑定/动作对话框 Actions 工具栏新增「ƒx 动作 ValueExpression」「ƒx 动作 Condition」，选中 Action 行打开同一蓝色表达式页，保存写回行属性并刷新网格（仍需「应用」校验）；**仅编译通过，未 UI 点测**。
  - 变量定义页是静态值 + 备注，不是表达式字段，不需要接入二级页。
  - 已 push origin/main；selftest 0 FAIL。测试记录追加到 `wt-hud-test/display-model-test/显示模型与主题统一测试记录.md`。
- **显示模型批量迁移预检 + HUD 单元 Data 接入表达式页（2026-12-31 凌晨 追加）**：
  - 顶部工具栏新增「迁移预检」按钮（同时 编辑 → 显示模型迁移预检…）：弹出蓝色主题预检对话框，列出全部仍 `Aim.Visible=false` 的模块/元素、旧显示条件与将写入的合并表达式（无旧条件→`aim_blend <= 0.5`；有旧条件→`(旧条件) && (aim_blend <= 0.5)`）；「全部迁移（N 项）」一次应用（保留 Aim 偏移/缩放，Aim.Visible→true，MarkDirty，重建树并保持当前选择，可在汇总后 Ctrl+Z 整体撤销）；保存仍手动「保存至本机设置」。区域/分组/槽位无 Visibility 字段不在范围。
  - **修复多单元 custom 模块 module.Visibility 往返丢失**：`HudProjectBridge.ReverseUnits` 非 root 分支恢复 `old.Visibility = module.Visibility`，并把与模块条件相同的元素级条件清空，避免 12 个元素重复条件、模块层显示为空；重开编辑器后 `(ias > 100) && (aim_blend <= 0.5)` 与 `(inflight) && (aim_blend <= 0.5)` 均正确显示并保持未修改。
  - 「HUD 单元 → 编辑选中…」的 Data 表格下新增「ƒx 编辑表达式…」：选中 Data 行打开同一蓝色表达式页（visible* 用显示模板；animation*/trigger*/condition* 用动画模板；其余通用），保存写回行值（仅编译通过，未做 UI 点测）。
  - 实测（`_installer-test/display-model-batch-test`，2 个待迁移模块）：预检列出两条合并结果 → 全部迁移 → 摘要 → Inspector 显示合并条件 → 保存 → 落盘检查 visibility/aim → 重开编辑器仍显示合并条件；selftest 0 FAIL。证据 `wt-hud-test/display-model-test/batch-migration-precheck.png` / `batch-migration-after.png` / 测试记录。
  - 仍未接：变量定义页、MFD 页面、全部文本 的旧表达式文本框。
- **表达式页主题统一 + 显示模型首步（2026-12-31 凌晨）**：
  - **表达式二级页美术统一**：`ExpressionEditorWindow` 从旧 `EditorUi` 深灰/黑改为与主编辑器一致的蓝色主题（`Themes/Colors.xaml` → `Pal`：WindowBackground/Header/Panel/Input/Raised/Selection/BorderStrong/TextMuted/Accent/Success/Danger；Header 蓝条、TitleBar 底栏、左侧圆角 Panel 卡片、蓝色列表/下拉选中；主/次按钮复用主窗口 `PrimaryButton`/`SecondaryButton` 圆角样式）。截图更新：`wt-hud-test/tutorials/anim-hudunit-demo/expression-editor-page.png`。
  - **aim_active 运行变量**：`HudRuntimeVariables.ReservedNames` + 渲染 eval 注入 `aim_active = (aim_blend > 0.5)`；表达式变量列表/模板新增 `aim_active`、`!aim_active`（保留 `aim_blend <= 0.5` 兼容写法）；试算样例同步。selftest formation/aim 增加 aim_active=true 断言，0 FAIL。
  - **Aim.Visible → 显示条件 迁移入口**：Inspector 模块/元素在 `Aim.Visible=false` 时显示「显示模型」提示：无显示条件说明旧隐藏等价 `aim_blend <= 0.5`；已有显示条件提示两者 AND 生效。按钮「把「瞄准时隐藏」并入显示条件」→ `Visibility.Expression := (旧条件) && (aim_blend <= 0.5)`、`Aim.Visible=true`（保留偏移/缩放/缩放 Aim 覆盖）、MarkDirty 并刷新 Inspector；旧隐藏复选框保留，旧数据运行时仍生效，不自动迁移。
  - 实测：临时工程 `_installer-test/display-model-aim-test`（target.gauges aim.visible=false）→ 提示+按钮 → 点击后显示条件按钮 `ƒx aim_blend <= 0.5`、复选框取消、提示消失 → 保存至本机设置 → `hud-modules.hudmodules` 的 visibility 写入 `{default:true,expression:"aim_blend <= 0.5",mode:"SkipDraw"}`，`hud-layout.hudlayout` 的 aim 保留 offset 且 visible=true。证据 `wt-hud-test/display-model-test/`（`aim-migration-hint.png`、`aim-migration-after.png`、`target.gauges.modules.json`、`target.gauges.placement.json`、测试记录）。
  - 未做：仅点击迁移（不自动）；元素级同入口仅编译未 UI 实测；区域/槽位/分组旧 Aim.Visible 无 Visibility 字段未接入；aim_active 未进状态机清单/变量页（仅运行时+表达式页）；时间轴 dock 自带配色未改。
- **表达式二级编辑页（IDE 式，2026-12-31 凌晨）**：
  - Inspector 中的表达式/条件输入框改为按钮（`ƒx  …`，整行宽、hover 显示全文）：显示条件、显示公式、动画条件（模块/槽位/部件）、旋转表达式、俯仰表达式、值表达式等（`TextField` 以 label 含“表达式/显示公式/动画条件”自动走按钮；`VisibilityField` 也改按钮）。非表达式文本框（标签格式、点列、固定文字等）保持原样。点击按钮 → 模态 `ExpressionEditorWindow`（约 1080×700，编辑器暗色风格）。
  - 页面能力：多行等宽编辑区（可直接 Ctrl+V 粘贴整段公式；`Ctrl+Enter` 保存、`Esc` 取消）；左侧“常用模板”（显示·瞄准/姿态/告警/数值/组合、动画·触发/条件、通用格式化；选模板替换编辑区，可继续改；`aim_blend <= 0.5` 等现成模板）；“变量/函数”搜索列表（`aim_blend`/`inflight`/`gear_down`、状态机只读输出、运行时变量、时钟、自定义变量、遥测字段、`fmt/abs/min/max/clamp/...` 函数；双击或“插入”插到光标处，函数自动带 `()`）；右侧“试算样例”下拉（巡航 inflight=true / 瞄准 aim_blend=1 / 地面 / 地形告警）+「试算」，显示编译结果与样例值；保存前编译校验，失败不关闭并在底部报错。
  - 保存后写回原字段并沿用原回调（MarkDirty → 自动预览）；按钮摘要立即更新。旧按钮/旧对话框保留。
  - 实测（`anim-hudunit-demo`，未保存测试已丢弃）：打开 target.gauges 的「显示条件」按钮 → 表达式页；套用“瞄准时隐藏”→ 编辑区 `aim_blend <= 0.5`；试算 巡航 → `✓ 编译通过 · 样例结果：true`，切到 瞄准 → `false`；保存 → Inspector 按钮显示 `ƒx  aim_blend <= 0.5`、状态“已修改”、预览刷新。截图：`expression-editor-page.png`、`expression-buttons-inspector.png`（`wt-hud-test/tutorials/anim-hudunit-demo/`）。
  - 仍待做：HUD 单元 raw Data 表达式行 / MFD 页面表达式 / 变量定义 / 全部文本 仍为旧文本框；显示模型收口（`Aim.Visible`→显示条件迁移、`aim_active`、Aim 字段与显示条件冲突提示）未做——目前模板用现成的 `aim_blend`；试算为内置样例数据（非实机遥测）。
- **动画时间轴 UI（PR/AE 式，模块 / 元素；已可实操，2026-12-30）**：
  - **嵌入编辑器主页面（2026-12-30 晚修正）**：时间轴不是模态弹窗，而是 HUD 预览页底部、**真实预览下方的可收起面板**（`AnimationTimelinePanel`；「收起时间轴」恢复）。打开时 `PreviewImage` 自动适配剩余高度（不再固定 760×427 被裁切；底部三环完整可见），问题/校验区临时收起；预览上方与时间轴同屏可见，播放/改值时**直接看主页面预览的动画**。切换左侧树节点或离开 HUD 预览页自动收起；点击「收起时间轴」后重新选中原模块并恢复预览尺寸/问题区。
  - **修复 `--dir` 工程/演示副本干净状态预览读错目录**：`RefreshPreview` 与 `RefreshCanvas` 改用当前打开的 `_set.BaseDirectory`，不再用全局 `AppPaths.DataDirectory`；此前未修改（`_dirty=false`）时预览显示 active HUD 而不是所打开的 `--dir` 工程（教学/演示副本因此看不到自己保存的动画）；修复后未修改也能看到当前工程动画（已实测：未编辑时预览即出现三环，播放时随时间变亮/变大/变暗）。
  - Inspector（模块与自定义部件「元素」）新增「打开动画时间轴（分轨关键帧）…」；四条分属性轨道（不透明度 / X 偏移 / Y 偏移 / 缩放）带数值曲线、菱形关键帧；拖动菱形同时改时间与数值；双击轨道空白处按点击位置加键；「轨道」下拉 + 关键帧时间/数值/缓动（linear/hold/easeIn/easeOut/easeInOut/sineIn/sineOut/sineInOut）编辑；预设生成（9 个内置模板，选中后可在时间轴上继续改）；loop/once；`gate`（播放门控）、`freeze`（静态全亮）、`speed`（倍率）表达式；播放/暂停/停止，播放头按真实耗时推进（同步真实预览耗时会跳帧但时长按墙钟）。
  - **自动真实预览**：改关键帧/数值/缓动/gate 等后，编辑器把当前播放头通过 `WT_PREVIEW_ANIM_TIME` 传给真实 `WtHud.exe preview`（未保存编辑也参与，`useUnsaved:_dirty`）；保留手动「刷新预览」；时间轴打开期间自动切到 HUD 预览页；关闭后恢复默认预览时间。`HudAnimate.EvaluateSpec` 公开给旧「预览动画」弹窗，新 tracks 也能在旧预览按钮里播放。
  - 旧动画按钮本轮保留并与新模型互通：旧「动画面板」修改模式/速度/最暗最亮/旧关键帧表时清掉新的 `tracks/gate/freeze/speedExpression`（旧字段重新接管）；只改「动画条件」保留新 tracks；旧「预览动画」识别新 tracks。旧 `关键帧` 表与旧字段的已有数据在首次打开时间轴时转换为分轨（不丢值）。
  - 工程桥接修复（实操动画时发现）：`HudProjectBridge.ToLegacySet` 之前对 units 模块丢失 `module.Animation`（只从 unit 数据读，导致编辑器里已有模块动画打不开）；现在模块默认动画保留；`HudLegacyProjectConverter` 只把**元素级覆盖**写到 unit 记录（模块默认由运行时继承，改模块动画能传播到无自有动画的 unit）。
  - **实机小动画验证**：`wt-hud-test/tutorials/anim-demo`（布局2 `target.gauges` 三环的模块默认动画：不透明度 0.25↔1、缩放 1↔1.08、Y 偏移 0↔1，1.8s loop + easeInOut）。真实 `preview` 8 帧 + `WT_PREVIEW_ANIM_TIME`：绿色像素 148@t0→2183@t0.9→148@t1.575，接触表/动图见 `anim-demo/anim-demo-contact-sheet.png`、`anim-demo.gif`；真实编辑器时间轴中改关键帧数值（Y 0→2.5）曲线/数据即时更新，点播放后时间标签推进（0.24→1.20s），编辑器预览同步显示三环变亮/变大/位移，状态栏显示「已修改 / 预览已刷新（未保存编辑）」。截图：`timeline-ui.png`、`timeline-ui-edited.png`、`timeline-real-preview.png`（均在该目录）。
  - **嵌入主页面实拍对比**：`embedded-timeline-compare.png`（同一主页面在 t=0.70s：三环 opacity≈0.91/scale≈1.07/Y≈0.87° 亮大；t=1.40s：opacity≈0.56/scale≈1.03/Y≈0.42° 变暗缩小；上方预览与下方时间轴同屏）；`embedded-timeline-0.70.png`、`embedded-timeline-1.40.png`、`embedded-timeline-0.00.png`、`preview-from-demo-dir.png`。在嵌入面板上实测播放：0.00→0.70→1.40s，主页面预览同步变化（暂停截图对比）。
  - **异步预览 / 请求合并（2026-12-30 深夜）**：`RefreshPreview` 拆为 `BuildPreviewJob`（UI 线程准备未保存快照）→ `RunPreviewJob`（后台 `WtHud.exe preview`）→ `ApplyPreviewOutcome`（回 UI 应用位图/状态）；时间轴走 `RequestTimelinePreviewAsync`：单 worker，运行期间到达的播放头请求合并为最新一条，过期 generation 的结果丢弃（手动同步刷新 / 关闭时间轴会使在途结果失效并清理临时目录）；主预览在异步生成期间保留上一帧，不再每个请求都闪“正在生成预览…”占位。播放计时改为 45ms tick + 墙钟增量，时间轴画布/播放头不等待预览子进程；编辑器自动刷新 timer 在时间轴打开时也走异步路径。实测：从 0 播放，墙钟约 2.02s（含 UIA invoke 开销）时间标签到 1.59/1.80s；播放期间主预览随帧更新（0.79s 三环亮大 → 1.59s 变暗缩小）；手动「刷新预览」仍为同步即时。
  - **播放时主预览更激进跳帧（2026-12-30 深夜，第二轮）**：保持**当前预览分辨率**不变，不自动降分辨率；播放中只给主预览约 60% 的墙钟占空——每次预览子进程耗时 `elapsedMs` 后强制冷却 `clamp(elapsedMs×0.6, 150, 1500)ms`，冷却期间来的播放头请求继续合并为最新一条（只渲染最新、跳过中间帧），时间轴/播放头仍按 45ms tick 和墙钟推进。暂停/拖动/手动刷新立即退出冷却并取精确帧。时间标签增加 `预览#N` 显示主预览实际已显示帧数（初始帧、播放帧、暂停后的精确帧都计数）。实测当前默认 1280×720（单帧 preview≈0.63–0.66s）：播放约 4.5s（含 invoke 开销）→ 预览#6（= 初始 1 + 播放中约 4 帧 + 暂停后精确帧 1），约 1 帧/秒；旧逻辑是子进程完成后立刻接下一帧（≈1.5 帧/秒、预览占空≈100%）。手动把「分辨率」调低后单帧耗时下降，冷却时间同比缩短，会自然得到更多帧；无需改任何隐藏设置。证据：`anim-demo/embedded-timeline-frameskip.png`（暂停后 0.52s / 预览#6，主预览为该时刻精确帧）。
- **触发播放 + 多状态切换（2026-12-30 深夜，动画模型扩展）**：
  - **模型**：`HudAnimationSpec` 新增 `trigger`（默认 clip 的边沿触发表达式）与 `states`（有序 `HudAnimationState { id, name, condition, animation }`）。运行时选择：`states` 按列表顺序第一条 `condition` 为 true 的生效；都不满足用默认 clip。**进入一个状态 / trigger 上升沿时，该目标本地动画时钟归零**；`loop` 状态循环到离开，`once` 状态从头播一次后保持末帧直到离开/再次触发；默认 trigger 为 false 时回静态底图（不隐藏）；下次上升沿重新从 0 开始。旧的无 trigger/states clip 保持全局时钟与原行为；`gate`/`freeze`/`speed` 在新状态上继续生效。`HudAnimationSpec.ClearUnifiedClip` 也会清掉 trigger/states（旧动画控件接管时）。
  - **运行时**：`HudAnimate` 增加有状态 evaluator（`EvaluateStateful`）：实时 overlay 用墙钟 + `ConcurrentDictionary` 播放状态；`HudUnit.AnimationKey` 由 `HudProjectRenderer` 赋值——模块默认动画的多个 unit 共享 `module:<placement>` key（三环/多图元同步触发与同相位），元素覆盖 / HUD 单元自有动画用独立 `unit:<placement>/<unitId>` key。测试/重放可注入 `HudPresentationContext.AnimationWallTimeSeconds`；`ResetAnimationPlayback(scope)` 清状态。预览/时间轴（`AnimationTimeSeconds` 非空）走确定性本地时间：`WT_PREVIEW_ANIM_STATE=<stateId>|@default` 强制显示某状态；不传时按 fixture 条件选状态，`trigger` 不参与预览（播放头=本地时间，方便调触发后的片段）。
  - **时间轴 UI**：新增“状态”行：状态下拉（默认 + 各状态）、`＋状态`/`－状态`、名称、`触发`/`条件` 表达式框与`应用`。选中哪个状态就编辑哪个状态的轨道/循环/gate/freeze/speed；切换前自动保存当前状态 clip；保存时组装 `trigger + states` 根对象（默认 legacy `Condition` 保留）。选中状态会强制主预览显示该状态在播放头时刻的片段（即使条件当前为 false）；`loop/once`、预设模板、关键帧编辑、播放跳帧/暂停精确帧等沿用。状态优先级＝列表顺序（创建顺序）；暂未做拖拽排序。
  - **校验**：`HudLayoutValidator` 递归校验 state（Id 非空/唯一、condition 非空、不可嵌套、clip 合法）；`HudUnitDocument.Validate` 校验 `animation.trigger`、state condition/gate 表达式语法等。
  - **验证**：selftest 新增 4 条全 PASS（trigger once 上升沿/保持末帧/释放回底图/再次触发、同 AnimationKey 多 unit 同步、多状态优先/进入复位/once 保持/切换/回默认、时间轴强制状态预览）；`selftest` **0 FAIL**。多状态演示工程 `wt-hud-test/tutorials/anim-states-demo`（target.gauges：默认常亮0.55 / 告警闪烁`alert_terrain_impact` / 巡航呼吸`inflight`）：真实 preview 四格 `anim-states-contact-sheet.png`；默认 t=0 green_px=1599，强制 cruise t=0.6=2281，强制 alarm t=0.1=2353，**不传状态（est 条件下 inflight=true）t=0.6=2281/均值178.7，与强制 cruise 完全一致**（条件自动选中验证）。时间轴 UI 实操：打开时间轴→＋状态→条件填 `alert_terrain_impact`→选“警告闪烁”预设→状态1 预览变 0.63s 三环闪烁→切回默认恢复 1.80s 原动画（未保存测试已丢弃，原 anim-demo 不变）。
  - **状态优先级 ↑/↓ + 时间轴撤销/重做/复制粘贴（2026-12-30 深夜，收尾）**：
    - 状态行新增 `↑`/`↓`：移动当前自定义状态的列表顺序（= 条件优先级）；移动后当前状态跟随，下拉顺序/运行时优先随之更新；状态仍不可嵌套。
    - 时间轴撤销/重做：本地快照栈（最多 40 步；含所有状态 clip + 条件/触发/名称 + 当前状态/播放头/选中键）；Ctrl+Z / Ctrl+Shift+Z / Ctrl+Y 或底部 `↶ 撤销` / `↷ 重做` 按钮（有内容才启用）。覆盖关键帧增删/拖动/数值/缓动、gate/freeze/speed、预设、状态增删/移动/条件与名称等；撤销/重做后立即强制预览该状态并刷新主预览。
    - 关键帧复制/粘贴：选中关键帧 Ctrl+C，新播放头位置 Ctrl+V（当前选中轨道；同时间同轨道则覆盖值/缓动，否则新增键）；`Delete` 删除选中。
    - 修复：纯切换状态不再 `MarkDirty`（之前只是点状态下拉就显示“已修改”）；状态切换只换编辑目标/强制预览，不做数据提交；未点“应用”的名称/条件在切换前会留在本地待下次提交。
    - 已实测：多状态 demo 中切到告警状态（预览 0.45s 亮闪、0.00/0.45s、预览#2、状态行显示 ↑↓/撤销/重做）；把告警 ↓ 后下拉顺序变“默认/巡航呼吸/告警闪烁”，撤销恢复“默认/告警闪烁/巡航呼吸”且重做可用；再次切默认→告警，状态栏仍“未修改”。Ctrl+C/V 真键盘物理操作未由 CUA 注入（本机无系统级键盘权限），逻辑已编译并接在时间轴按键处理里。
  - 暂未做：HUD 单元时间轴（Cross 仍用 `AnimationId` + 旧 data，经同一 evaluator）、元素时间轴的 UI 实测、撤销/重做与复制粘贴关键帧、逐帧预览降分辨率/更激进跳帧、表达式二级页、`aim` 显示模型。旧按钮/旧字段保留；版本号/手册/发布物待冻结后统一重打。

### 1.0.0 修复重打包（2026-12-27 晚，仍为 1.0.0）

- **HUD 单元 →「编辑选中…」对已有布局模块生效**：此前对话框的「应用」只改编辑器内存草稿 `_engineUnitsDraft`，预览与保存读取布局/模块，已有模块的偏移/缩放/主色改了不生效；`安装为自定义功能` 又只装新增单元。现在已有模块改为写回 `hud-layout.hudlayout` / `hud-modules.hudmodules`（经 `HudLegacyModuleAdapter.ApplyBaseUnitEdits` 写回 offset/scale/enabled/style.color，自动 `MarkDirty` 并进入预览，保存后落盘）；简化对话框只显示可写回的字段并提示其余属性在左侧「模块/元素」编辑；已有模块的子元素点击编辑会提示去左侧树，不再白改。新增 2 条 selftest 断言验证写回链路（1083 → 1085 PASS）。
- **区块/区域缩放/偏移不再误导**：1.0 渲染器 `HudProjectRenderer` 只应用模块 placement，不使用 `Layout.Groups/Regions` 的锚点/缩放/偏移；`EditorWindow` 在 1.0 工程选中区块/区域时改为显示说明（不再给无效输入框），经典旧布局模式保留原控件；帮助与手册 10.4/10.5/常见返工点同步修正。
- **全局主题编辑即时生效**：`InlineTabs` 的 `ColorGrid` / 字体 / 字号 / 字重 / 斜体改动现在自动写回 `_set.Theme` 并 `MarkDirty`，无需先点「保存主题」；`刷新预览`（含 700ms 自动刷新）与 `保存至本机设置` 会先 `CommitPendingThemeUi()` 收口，避免改完颜色/字体被丢掉（仍可点「保存主题」单独保存）。
- **手册同步**：Word 源稿 10.4/10.5/常见返工点更新；重新生成 45 页胶片风格 PDF（`9031CDBD…`）。`使用手册.pdf`、Word、`docs/manual/out`、桌面与 `wt-hud-test` 副本已同步。
- **重新打包 1.0.0**（不升版本；同 tag/同 Release，替换资产）：setup/portable/terrain-kit/tools 重新构建，安装器内 `WtHud.Editor.exe`/`WtHud.exe`/手册已核对；`update-manifest.json` 重新签名；`SHA256.txt` 重算；`WtHud.exe selftest` 1085 PASS / 0 FAIL。

## 1.0.2（地形底图：全部地图）— 开发中
- **旧默认值迁移（渲染挡位）**：`HudControlBus.ApplyRevisedDefaults` 将旧 1.0.2 测试总线的 `overlay_render_scale` 旧默认 `default/value=1.0` 迁移为 `0.0`（AUTO），并同步 `hud-bus.json` settings；手动固定的 0.75/0.5 保留。确保升级后默认生效「自动」，不只是一份新配置的默认值。
- **默认 HUD 渲染挡位改为「自动」**：`HudConfig.OverlayRenderScale` 默认 `1.0 → 0.0`（AUTO）；新配置以及旧配置中缺失该字段时默认按 Present 负载在 1.0×/0.75×/0.5× 间自适应；仍可在 MFD 显示 → 显示参数 → HUD 渲染挡位手动固定原生/自动/平衡/性能。`help-desc` 升至 v73 并同步文案；README、手册（P288/显示子页表/实时生效表）改为「默认自动」，重排 PDF 60 页 `67D7715F…22AB246`；selftest 默认断言更新为 0.0。
- **使用手册同步快捷方式改名**：`使用手册-可编辑稿.docx` 两处开始菜单名改为 `WtHud FlightLog`；重排胶片 PDF（60 页，`7A0C6BF7…E5F3B5`）并同步根目录/out/themed/桌面/wt-hud-test；`使用说明.txt` 同步。
- **修复：修改「HUD 渲染挡位」（显示质量缩放）后 HUD 缩到左上角**：根因不是 DPI 公式——`CreateTargetForHwnd` 在该 per-monitor-aware 进程里把交换链 1:1 映射到物理像素（150% DPI 下 1.0 挡位 identity 正确，旧 96/dpi 逆变换反而会缩到左上角）；真正原因是 `OverlayWindow.ApplyDpiScale()` 调 `_visual.SetTransform(1/RenderScale)` 后**没有调用 `_dcomp.Commit()`**，变换只入队未提交，0.75/0.5 交换链直接以左上角原点显示。现在 `ApplyDpiScale` 在 `_rootSet` 后提交 `_dcomp.Commit()`，`SetRenderScale`（含 AUTO 自适应）、`SetFrame`、`SetVisible` 都会生效。144 DPI（150%）实测 demo overlay：1.0 / 0.75 / 0.5 三挡 HUD 绿色图元 bbox 一致（不再按 r 缩到左上角），0.75/0.5 只降低内部采样清晰度。
- **FlightLog 快捷方式统一改名 `WtHud FlightLog`**：桌面与开始菜单图标均由 `WtHud 飞行工具 FlightLog` 改为 **`WtHud FlightLog`**；升级安装时 `[InstallDelete]` 清掉旧桌面旧 `.lnk` 与旧开始菜单 `.lnk`；`desktopicon` 任务说明、README、`使用说明.txt`、使用手册同步。
- **编辑器状态栏不再遮挡版本号**：底栏改为 `Dirty / Profile / Status(*) / Version` 四列，`StatusText` 占弹性列并右对齐 `CharacterEllipsis`（悬停显示全文），`VersionText` 固定在最后一列，长状态（如「预览已刷新（已保存配置 · 默认（巡航）· 1280×720）」）不会再压住右下角 `v1.0.2`。
- **安装器固定默认安装路径**：`DisableDirPage=yes` + `UsePreviousAppDir=no`，始终安装到 `%LocalAppData%\Programs\WtHud`，不提供改路径、不沿用旧安装目录；用于在默认位置验证/覆盖旧版编辑器与快捷方式。
- **手册源码定稿同步**：仓库 Word 源去掉前置「本次审阅稿」说明、前置「官方风格预览」→「官方布局预览」（正文/PDF 不变，仍 60 页 `22429380…`）；`docs/manual/out` 的 `使用手册-1.0.2-审阅稿.docx` 更名 `使用手册-1.0.2.docx` 并同步最终 DOCX；`wt-hud-test\使用手册-可编辑稿.docx` 从旧 1.0.0 稿更新为最终稿。
- **README 重写为纯功能/用法文档**：移除更新摘要、版本历史、旧版对比与内部实现流水账，仅保留最新 Release 入口；按「这是什么 / 下载安装 / 快速上手 / 官方布局 / HUD 功能 / MFD / 编辑器 / FlightLog / 地形 / MCP / 默认键位 / 数据位置 / 常见问题 / 要求与限制 / 数据来源与合规 / 构建 / 许可」组织，并附中英文摘要与当前界面截图（HUD/MFD/编辑器/FlightLog）。
- **用户手册 1.0.2 定稿 PDF（60 页）**：并入用户审阅修订（官方布局/变量章标题、MFD 表述、安装章节去掉手册在线入口等），按胶片风格重排；封面 1.0.0→1.0.2 并同步「官方布局」措辞（旧封面备份 `cover-1.0.0.pdf`）；目录/书签/页眉页脚/元数据更新 1.0.2，页眉标题加 `·` 分隔、表头跨页重复。同步根目录、`docs/manual/out`、桌面与 `wt-hud-test`；PDF SHA-256 `22429380…C24E3A`。手册仍不随安装器分发；**安装器未重打**（脚本已验证：桌面三快捷方式、移除手册在线入口；待打包时统一生成）。
- **移除开始菜单《使用手册》在线入口**：用户反馈不需要该快捷方式；`installer/wthud.iss` 不再创建「WtHud 使用手册（GitHub Release）」开始菜单项（桌面三个快捷方式与开始菜单 WtHud/编辑器/FlightLog/离线地图转换不受影响）；手册仍从 GitHub Release 的 `user_manual.pdf` 获取，`使用说明.txt` 保留提示。
- **安装器桌面快捷方式**：\u300c附加任务 → 创建桌面快捷方式\u300d（默认勾选）现在会同时创建 **WtHud 本体**、**WtHud 自定义编辑器**，以及已勾选 FlightLog 时的 **WtHud 飞行工具 FlightLog**；开始菜单快捷方式不变；未勾选 FlightLog 时不创建 FlightLog 桌面图标（`installer/wthud.iss`）。
- **用户手册 1.0.2 审阅稿（DOCX 先行，PDF 暂缓）**：按用户要求先输出可编辑 DOCX，待用户改完文本后再重排 PDF。第 08 章 MFD 与第 10 章编辑器工作台整章重写（Word 渲染 72 页；MFD 11 页 + 编辑器 16 页）：25 键/页面地图/按控件改值/全局 vs 按机型（SU-33 AOA 度数）/SAVE-CANCEL-RESET 真实语义/生效时机/高频任务/排障；编辑器 8 标签 + Inspector、项目与数据目录、预览/画布、HUD 单元安装链、组合图元、全部文本、主题、MFD 页面字段与校验、运行时设置、变量、引擎功能/遥测、完整实战、保存范围总表、常见问题。新增 1.0.2 截图 5 张；`使用手册-可编辑稿.docx` 与 `docs/manual/out` 同步，旧稿备份 `docs/manual/backup/`；PDF/封面暂未重排。另修正 `help-desc-default.json` v72：`row.hudFps` 默认 30（原误写 60）。

- **TerrainKit 默认转换全部地图（含陆战/海战）**：`terrain_pool.py first-run` / `convert --ids all` 从“仅 `is_air` 70 张”改为 **全部 `exists` 167 张**（空战 70 + `avg_` 陆战/海战 61 + `avn_` 26 + `hvg_` 5 + hangar/firing/water 等）；`--ids air` 仍可只转空战族。陆战/海战对局里的飞机现在也有对应地形底图，不必再手动 `--ids avg_...`。
- **转换器 `batch.py` 去掉 air-only 过滤**（`eligible = exists`）；`terrain_pool.py` 的工作 catalog 为所有 `exists` 图填本机 source/config 路径。
- **超过 128 张的 level-config 提取分块**：`game_configs.extract_level_configs` 单次上限 128 且拒绝 levels/ 里的“无关”文件；改为每块在空临时目录提取后把 `.blkx` 合并进 `catalog\local-config\levels`（1.0.2 修复）。
- 实测：`avg_northern_india`（陆战/海战图，4096）转换成功 17.9s/32 MiB；`avn_africa_gulf` 成功 0.4s/8 MiB；本机全量 167 张转换进行中/结果见 `RELEASE_NOTES_v1.0.2.md`。
- **性能 P0（4K 呈现）：覆盖层内部渲染缩放 + Present 真实成功率诊断**：`OverlayWindow` 新增 `RenderScale`（自动按 ~2.07 MP 内部目标：4K→0.50=1920×1080、1440p→0.75、1080p→1.0），D2D 用 `Transform` 把物理像素坐标映射进小目标、`IDCompositionVisual` 放大铺满；可用环境变量 `WTHUD_OVERLAY_SCALE=0.5..1.0` / `full` 覆盖。`--perf` 现在输出 `ok`（真正显示的成功 Present）/`attempts`、`skipped`、`okP50/P95/P99`、`scale=0.50 1920x1080`；`fps` 改为成功 Present 帧率（旧口径把被 `DoNotWait` 丢掉的尝试也计为 fps，偏高）。实测 4K、60Hz demo：1.0 时大量 `DXGI_ERROR_WAS_STILL_DRAWING`（skipped 70–95%，有效 3–10fps）；0.5/0.75 明显缓解，但 DWM/GPU 被游戏占用时仍有阻塞（Present 成功调用偶发 80–900ms）；24Hz 下有效 5–12fps（此前显示的 20–24fps 是尝试帧率）。试验过 `FrameLatencyWaitableObject`+3 buffer 先等待再 Present：Present 反而阻塞 300–1000ms，已回退（保留 2 buffer + DoNotWait）。下一步 P0-B：presenter 线程解耦/呈现模式对比；该诊断先让真实瓶颈可见。
- **性能 P0-B：presenter 线程解耦（4K 真实帧率恢复）**：`OverlayWindow` 新增专用 `WtHud Presenter` 线程，`Present(prims)` 只做最新帧快照入队并立即返回；D2D draw + `Present` 全部在 presenter 线程；若 presenter 正在等 DWM，主循环继续 build/poll/hotkey，下一次只取最新 prims（`pendingDrop` 为被合并的旧帧，不是丢图）。实测（本机 4K，飞行中，scale=0.50，60Hz 主循环，live telemetry 14s）：**ok 42–46fps、skipped 0、loop p50 16.6ms / p95 21–23ms、build p50 3.3–4.2ms、draw≈0.6ms、present p50≈0.1–0.6ms（偶发 17ms）、CPU≈0.57 核**；对比之前 24Hz 同步 Present 只有实际 5–12fps 且 loop p95 偶发 100–900ms。presenter 默认使用阻塞 `Present(None)` 以对齐 DWM、不丢帧（`WTHUD_PRESENT_MODE=dontwait` 可回退旧行为）；`hudFps` 本机已设为 60（主循环 60 让 presenter 总能取最新数据，实际显示率由 DWM 消费决定）。`--perf` 增加 `presented/submitted/pendingDrop`。
- 4K 自动渲染缩放按用户要求从 0.50 调为 0.75，继而评估 **原生 1.0（3840×2160）**。实测原生 4K（live 飞行，60Hz 主循环 + presenter 线程）：**40–47fps、skipped 0、loop p95 20–23ms、build p50 3.2–5.6ms、draw 0.56–0.86ms、presenter present 8–22ms（阻塞只发生在 presenter 线程）、pendingDrop 4–20、CPU≈0.66 核**；0.75 时 42–47fps/0.69 核；0.50 时 42–46fps/0.57 核。原生 4K 现已可用，清晰度最高；`WTHUD_OVERLAY_SCALE=0.75/0.5` 仍可降档。
- **4K 渲染挡位改为 MFD 可调挡位（Enum，不是手填数字）**：新增 `HudConfig.overlayRenderScale`（默认 1.0 原生）；MFD **显示 → 显示参数 → HUD 渲染挡位** 三挡循环：**原生 1.0× / 平衡 0.75× / 性能 0.5×**，默认原生；`mfd-pages.json` 自动迁移补入新行（`MigratedNewRows`）；`hud-bus.json` 自动新增 `overlay_render_scale` 控制（`overlayRenderScale`，默认 1.0）。HUD 启动时读取挡位并每 500ms 轮询，切换挡位**运行中即时生效**（`OverlayWindow.SetRenderScale` 重设 swapchain/D2D/visual 并强制重绘，无需重启）；`WTHUD_OVERLAY_SCALE` 环境变量仍可临时覆盖。实测：运行中 `1.0→0.75→0.5` 日志 `overlay render gear -> 0.75x 2880x1620` / `0.50x 1920x1080`，perf 的 `scale=` 与渲染尺寸随之切换。
- **性能第二批（1.0.2）：presenter 背压 + 自动渲染挡位 + prim 池/GC 指标**：
  - **背压**：`OverlayWindow.CanAcceptFrame`（`_visible && !pending && !presenting`）；presenter 被 DWM 卡住/有待呈现帧时主循环**跳过 build**，`lastFrameKey` 不前进，等空闲后直接构建最新状态；`--perf` 新增 `buildSkip=`；overlay 隐藏时也跳过构建。模拟 70ms Present 卡顿（`WTHUD_TEST_PRESENT_DELAY_MS`，QA 用）验证：`buildSkip≈87–91/2s`、`pendingDrop=0`，提交/构建从 90–100 降到 22–25 每 2s，loop p95 约 20–22ms。
  - **自动挡**：MFD「HUD 渲染挡位」从 3 挡扩为 4 挡：**原生 1.0× / 自动（按负载）/ 平衡 0.75× / 性能 0.5×**（默认原生；`OverlayRenderScale=0.0` = 自动）；presenter 每 ~2s 统计成功 Present 的 avg/p95：>25ms/50ms 降一档，>80ms/150ms 直接 0.5；<6ms/15ms 且冷却后升回；实测模拟 70ms 时 `overlay auto gear -> 0.75x` → `0.50x`；`NextAutoGear` 有 selftest；现有 `mfd-pages.json` 自动补齐第 4 个选项（`MfdOfficialLayout.UpgradeNewTree`）。
  - **减少每帧分配**：`Present(prims)` 不再每帧 `ToArray()`；改为可复用 prim 缓冲池 + 精确 `ArraySegment` 切片（修复池化尾部元素导致的 NRE）；`--perf` 新增 `alloc=MB/s gc0/1/2 gcPause=ms`。
  - `selftest`：**1104 PASS / 0 FAIL**。
- **OfflineMap 按需启动 + 空闲快路径 + 池刷新节流（1.0.2）**：
  - **按需启动**：HUD 不再在启动时立即拉起 OfflineMap，改为**首次拿到对局自身位置（`mapData.Self` 非空，试飞/对局均覆盖）时**才启动（`lazy`）；大厅/机库待机时不再常驻 companion；退出仍由 `--parent-pid` / `Stop()` 兜底。
  - **空闲快路径**：`WtHud.OfflineMap` 新增 `--idle-interval`（默认 **1000ms**）；当 `/state.valid=false` 时只请求 `/state` 并保留战后签名学习（`LearnFromTempHeader`），**跳过 `/indicators`、`/map_obj`、`/map_info`**；对局内仍 250ms 重载。假 8111 验证：5 秒内仅 5 次 `/state` 请求，其余端点 0 次。
  - **池刷新节流**：`TerrainPool.Refresh()` 从每 250ms 扫描 165 张地图改为 5 秒一次（自己转换完成后立即刷新）；目标地图查找失败时**按需刷新（最多 1 秒一次）**，新转换/手动选中的地图最迟约 1 秒内发现，不拖慢 feed/AGL/签名学习。
  - 实测（对局中，本机 4K/HUD 60Hz）：HUD ≈ **0.57 核**，OfflineMap ≈ **0.04 核**（此前约 0.1–0.2 核）；`--impact-selftest` / `--hotkey-selftest` 通过；HUD selftest 1104 PASS；正常 HUD 启动后进入对局自动拉起 companion（日志 `interval=250ms idle=1000ms`）。
- **编辑器右下角显示版本号（1.0.2）**：`EditorWindow` 底部状态栏右侧新增 `VersionText`（`v1.0.2`，tooltip 带完整 `1.0.2+commit` 构建号），从 `AssemblyInformationalVersion` 动态读取；用来一眼区分 0.7.x 旧蓝界面编辑器与 1.0.x 新工作台（副标题 `引擎工作台`）。编辑器已重新构建并部署到 HUD 同目录（`src\WarThunderHud\bin\Release\net8.0-windows\WtHud.Editor.exe`）。
- **HELP 文案审计 + 英文补齐（help-desc v71，1.0.2）**：
  - 用 `WT_HELP_DUMP` 导出实际 help 树条目（52 根条目 + 子页条目）对照 `help-desc-default.json`：原模板只有 203 条、其中 42 条是旧页面/旧行（如 `page.camera`、`row.advancedCustom`、`row.cfg*`、`row.f*` 旧值）——已删除；补充当前 42 页、根菜单/子菜单、新行、地形地图页与 165 个地图条目，共 **455 条**、条条 `zh`+`en`（`missing en = 0`，`unused = 0`，所有当前条目均有中英说明）。
  - 修正过时文案：`row.sinkRate` 默认 200→**250**；`row.keyBrake` 默认 B→**H**；`row.overspeedIas/Mach` 去掉「高于 VNE/MNE 会被钳制」旧说法（现为独立绝对兜底、不钳制）；`page.display`/`page.keys` 改为当前页面/子菜单结构；`row.formation` 去掉 0.4.36 历史说明；补充 `row.overlayScale`（4 挡渲染）、`row.hudFps`、`row.aoaIndexer`、`row.podView*`、`row.playerName`、`row.terrain.*` 等新条目。
  - 英文：`ScreenStrings` 增补 43 个 `menu.*` / `page.quick|values|functions|records|terrain` / `row.terrain.*` 标签英译；英文界面 HELP 预览（`mfdpreview ... help 2` + `WT_MFD_SCREEN=en`）整页为英文（标签 + INFO）。
  - `_version` 69→**71**；现有 `help-desc.json` 自动备份为 `help-desc.json.v69.bak` / `v70.bak` 并升级；`selftest` 1104 PASS。
- **MFD HELP / 导航手册可读性修复（1.0.2）**：
  - 根因：`HelpPage` 只认 `L10n.Get(item.LabelKey)`，而 1.0 官方树的行键是旧 snake_case（`row.show_hud` / `row.show_fpm`）或 `menu.mfdp.*`（没有 L10n 条目）；`LabelText`（如「显示开关」「HUD 总开关」/ camelCase 翻译）被忽略，导致树里满屏 `row.show_hud`、`menu.mfdp.display.switches` 等原始 key。右侧说明只查 `help-desc.json`（模板没有 `menu.mfdp.*`）→ 全部落到「暂无说明。可在 help-desc.json 中补充。」。
  - 修复：标签优先 L10n，回退 `LabelText`，再试 `row.xxx_yyy → row.xxxYyy` camelCase 翻译，最后去前缀/下划线的可读文本；页面名同样回退 `MenuText/TitleText`。
  - 新增 `HelpDescriptions.TryGet()`（区分「真有说明」与 `_default`）。没有内置说明时生成上下文回退：页面 → 条目数与操作提示；子菜单 → 显示子项列表（如「续航」→ 包含：续航系数）；普通行 → 名称 + 当前值 + CONFIRM 提示。有 `help-desc.json` 对应说明（含 camelCase 别名）时仍优先用原说明。
  - `mfdpreview <png> help [page]` 现在可选页码，便于逐页检查（`help-after0.png` / `help-after2.png` 为修复后预览）。
- **更新提醒增强（1.0.2）**：**托盘图标红点**：确认有更新时 `UpdateTray.ApplyUpdateBadge()` 用 `System.Drawing` 在托盘图标右上角叠加带白边的小红点（16px 图标半径约 4px），`NotifyIcon.Text` 改为 `WtHud — 有更新`（鼠标悬停可见），并在日志写 `tray update badge applied: red dot + tooltip 有更新`；无更新/跳过版本时保持原图标与 `WtHud` 提示。1.0.0 便携版的更新检查经实测能发现 1.0.1（`updatecheck`: current=1.0.0 new=1.0.1 available=True），但原提醒仅依赖托盘气泡 `ShowBalloonTip`，在 Windows 全屏游戏/勿扰下会被系统抑制（本机连标准 NotifyIcon 测试气泡也不显示），用户容易完全看不到。现在 `UpdateTray` 在签名清单确认有更新时：写日志 `update available: <ver> (current ..., portable=...)`；保留托盘气泡；并通过一次性 `TakePendingNotice()` 让 HUD 主循环绘制**与布局无关的屏内提醒条**（顶部居中、深色底板白字、10 s，文案 `WtHud 1.0.2 可用 · 点击托盘图标更新` / 便携版 `…请前往发布页下载新 zip`），`FrameKey` 混入提醒状态确保出现/到期重绘。已用签名测试清单（9.9.9）实测：日志出现 `update available: 9.9.9`，屏内提醒条正常显示。便携版仍不自动安装（点击托盘/去发布页下载 zip），安装器版点击托盘由 `WtHud.Updater.exe` 安装。**注意：1.0.0/1.0.1 旧二进制本身仍只有托盘气泡；屏内提醒条从 1.0.2 起生效。**
- **离线地形撞击预测精度（1.0.2）**：
  - **采样 0.25 s → 0.1 s**：`ImpactPredictor.DefaultDtS=0.1`，20 s 曲线 81→**201 点**（300 m/s 时 ~30 m/步 ≈ 原生 32 m 地形格），不再跳过 0.25 s 间隔里的窄山脊/谷地；`AglFeed.ParseImpact` 上限 400 点已兼容，HUD 用 `dtS` 插值。
  - **无线电高度锚定 AGL 起点**：`MapSession` 把 `/indicators radio_altitude` 传入 `ImpactPredictor`。实测 f-4j 的原始 `radio_altitude` 是**英尺**（raw 4635 vs 栅格 AGL 1412 m）；新增 `ImpactPredictor.NormalizeRadioAltMeters(raw, geomAgl)` 在“原值 m / ×0.3048 ft”中选与栅格几何 AGL 更一致者（合法性 ≤250 m），feed 的 `radioAltM` 不再误导为米；`AGL(t) = AGL(0) + Vy·t − (E(t) − E(0))`，消除气压高度与栅格/跑道基准差；`radio_altitude` 缺失/不可信时回退 `H(t)−E(t)`。`impact.aglSource` = `radio-alt` / `terrain`。
  - 实测（spain，f-4j，H≈6228 m）：`impact.valid=true dtS=0.1 n=201 aglSource=radio-alt`，`agl0=5872.2`（`radioAltM=5872.2`，栅格几何 AGL=5876.8）；`--impact-selftest` 新增无线电锚定/单位归一化/回退用例全部通过。
  - 精度上限说明：原生 4096²/32 m 栅格、int16 0.5 m 量化；`render_mesh` 图（spain 等）来自游戏网格三角面重采样；树木/建筑/桥梁不在栅格；直线外推不假设拉杆/转弯。这些仍可能造成局部误报/漏报，需要具体地图/位置才能进一步核对栅格与无线电实测。
- **布局2 / FFR 与全图元 build 优化（1.0.2）**：
  - **全图元共同的根因：表达式缓存键**。`HudPresentationLayer` 每次求值 `CompileCached(expr, eval.Variables?.Keys)` 都会对几百个变量名做 `Where + Distinct + OrderBy + Join` 构造缓存键；Text/RingTape/PlaneArrow/Gauge/Tape/Line/Polyline/Circle/Box/Arc 等所有图元都走这条路。新增 `CompileCached(string, IReadOnlyDictionary<string,HudValue>)` 重载：用 `ConditionalWeakTable` 按 eval 字典预先准备一次字段集与 key（每帧/每 build 一次），之后只做一次字典缓存查找；13 处调用点切换。**布局2 Text 单图元 0.05→0.01ms，FFR Text 0.20→0.02ms、RingTape 0.47→0.15ms**。
  - **BusGate**：`OfficialControlLayout.Current` 每 binding 都会 stat 配置文件；layout2 46 条 binding → 每 build 3.4ms。改为 `BuildBusGate` 每 build 取一次 official 快照，再按 role 解析：**bus-gate 3.43→0.14ms（layout2）/0.79→0.11ms（FFR）**。
  - **1.0 工程不再重复 build**：`liveProject` 路径原先先 build 旧 `geo.Build` + 全部 `BuildEngine*`（随后被 `HudProjectRenderer.Render` 整包替换），纯浪费；现只在 `liveProject is null` 时走 legacy/engine build，并复用同一个 `engineEval` 作为 `projectContext`（少一次变量表合并/分配）。active 布局1 live：**build p50 3–6ms → 约 0.9–1.8ms；alloc 33–41 → 11–18MB/s；loop p95 18–20ms；42–48fps**。
  - **WT_PREVIEW_BENCH 诊断增强**：新增 `WT_BUILD_PROFILE=1`，输出各阶段耗时（WithFlightVariables/bus-load/bus-apply/bus-addvars/bus-gate/theme/context/unitsBuild/present/post）与按顶层图元类型（Text/RingTape/PlaneArrow/Gauge/Tape/Line/Polyline/Circle/Box/Arc/…）的耗时；`--perf` GC/alloc 指标已在前一批。
  - **实测（WT_PREVIEW_BENCH，1920×1080，同机）**：布局1 avg 1.89→**0.88ms**（p50 1.67→0.78）；布局2 avg 6.50→**1.22ms**（p50 6.21→1.00）；FFR-31MR/D avg 13.50→**2.36ms**（p50 16.52→2.11，present 13.22→1.86）；`selftest` 1104 PASS。
- **修复「键位又丢了」：旧配置回写覆盖 `pod_view_enabled`（1.0.2）**：
  - 根因：overlay 的 `cfg = HudConfig.Load()` 只在启动时读取；MFD/外部改了 `hud-bus.json` 的 `podViewEnabled` 后内存 cfg 仍是旧值。随后任一 `cfg.Save()` 触发键（`Ctrl+Delete` 导引头快速开关、F12、俯仰符号/攻角检查等）会 `SyncFromConfig(bus, this)` 把旧的整份 cfg 同步回 bus；`pod_view_enabled` 不是 official control，因而被旧值覆盖为 false，直键（Ctrl+V 吊舱/第三人称、Ctrl+Q 导引头）看起来“又丢了”。
  - 修复 1：`HudConfig.Save()` 改为 **3-way merge**（baseline / 当前 cfg / bus 当前值）：只写调用者真正改过的字段，未改字段一律保留 bus 当前值；`HudConfig.Load()` 记录 baseline，保存后刷新 baseline。
  - 修复 2：overlay 每 500ms 检查 `hud-bus.json` 变更，变更时 `cfg = HudConfig.Load()` 热同步（MFD/外部改 `podViewEnabled`、直键等无需重启）；seeker-toggle 保存后立即重读 bus。
  - 已恢复本机 active：`hud-bus.json` + 旧 `hud-config.json` 的 `podViewEnabled=true`；键位保留 `Ctrl+V`（吊舱/第三人称）、`Ctrl+Q`（导引头）、`Ctrl+Delete`（导引头开关）、`V`（视角循环）；备份在 `_backups/20261229-2138-before-restore-keys/`。验证：HUD 重启后 `cfg synced from hud-bus` 热同步生效；`selftest` 1104 PASS。
- **修复 MFD「玩家昵称」在布局1被灰显为「当前布局未使用」（1.0.2）**：
  - 根因：`MfdOfficialLayout.RowViews["row.playerName"] = { Target }` 是早期“只有布局2 SPLASH 用昵称”的遗留；后来布局1（classic）补回 SPLASH，同样用 `hudMsgWatcher` + `playerName` 检测自己的击落，行却被 `MfdPageRenderer` 按 `views` 禁用并标「当前布局未使用」，导致无法在布局1的 MFD 里看到/修改昵称，也掩盖了 `playerName` 被清空的问题。
  - 修复：`row.playerName` 改为**全局行**（从 RowViews 移除）；`UpgradeNewTree` 迁移现有 `mfd-pages.json` 时清掉该行遗留的 `views`（active 文档已验证 `views=null`）。
  - 配合已恢复的 `playerName=ACCvTARDISdevice`、`splashEnabled/show_splash=true`，布局1 的 SPLASH 在下次击落（“击落了”）时会重新触发；此前 `/hudmsg` 的 id 523 击落发生在恢复昵称前，不会补弹。
- **失速迎角：关闭从瞬时 AOA 自动写入 `airframes.stallAoa`**（反馈默认 STALL 阈值太低）：`AirframeDb.Refresh` 去掉 `stallAoaFromDetection` 参数与自动写入（之前把首次进对局时的当前 `s.AoaDeg` 当作失速迎角保存，导致 f_15ex=0.3°、j_7e=6.1°、su_33=6.9° 等，直接压过全局 22°）；`airframes.stallAoa` 现在只保留手动/真实标定值。已清除本机 7 个机型档案的旧 stallAoa 与 `stallAoaByVehicle` 残留（`f_16xl:12.6`、空键 `7.7`）；全局恢复 `stallAoaDeg=22` / `aoaWarnDeg=18`，F-15EX live `thr=22.0 cal=no`；备份 `_backups\before-clear-stall-aoa-*`。
- **超速告警：全局固定兜底不再压 VNE/MNE 表**（反馈 F-15EX 极速告警不对）：`EffectiveSettings.OverspeedFallbackIas/Mach` —— 有 VNE/MNE（座舱或拉取表）时，全局默认 `overspeedKmh=1400 / overspeedMach=1.80` 仅在缺表时作兜底，**不再参与 `min(fixed, dyn)` 压低结构限速**；只有该机型显式设置的 `airframes.overspeedIas/Mach` 或 per-vehicle `row.overspeedIas/Mach` 才会与预测阈值取先触发者。F-15EX（表值 VNE 1629 / MNE 2.55）之前日志 `Mach=2.03 → rules=mach-fixed thrMach=1.80` 提前告警；修复后 live 日志 `fixedIas=0 fixedMach=0.00`，按 `machDyn=2.53 / iasDyn=1614` 预测告警（约 Mach 2.54 / IAS 1615 起，随加速度提前）。新增 5 条 selftest（F-15EX 安全/触发边界、缺表回退、显式固定阈值仍生效）；`selftest` **1100 PASS**；`docs/overspeed-vne.md`、README 同步。
- 版本号统一升到 **1.0.2**（csproj/iss/build scripts）；`README` 稳定版仍待发布时更新。


## 1.0.1（性能优化 · 2026-12-28）

> 重建（build）性能优化版；功能、外观与布局配置不变。重点解决「每帧重建成本过高」：布局1 单次重建 **平均约 20.5ms → 2.0ms（p50 20.1→1.8ms，p95 25.3→2.7ms，1920×1080 全量样例；约 -90%）**，4K 同量级；`preview` 与优化前逐像素 0 差异。

### 重建热路径：一次解析总线可见性（主要收益）
- **根因**：`HudProjectRenderer.BusHidden` 在每个 placement、每个 unit 上遍历全部 visible 绑定，并反复调用 `HudControlBus.EffectiveBool`（每次 `new HashSet<string>`）；布局1 有 13 条 visible 绑定、19 placements + 子单元，单次 rebuild 约 14ms 耗在这里，而不是绘制/求值。
- **修复**：`EffectiveBool` 改为无分配的深度保护循环（保留父链与环语义）；`HudProjectRenderer.Render` 每次重建只解析一次 visible 绑定为 `BusGate`（`HideAll` / 被隐藏模块集合 / unit 前缀），模块与 unit 只做 O(1) 查询。`BusHidden` 保留并复用同一实现。

### 其它重建优化
- **`HudVariableStore.LoadCached`**：对 `hud-variables.json` 按 mtime+length 缓存，hot path 不再每次 rebuild 读盘 + JSON 解析；文件改动/删除自动失效；selftest 覆盖。Program 的 overlay / preview / replay 构建上下文改用 cached load。
- **`ApplyPlacement` 就地修改**：传给它的 `HudUnit` 都是新创建的（`ToUnit()` / feature Collect），不再为每个 unit 克隆 `Data` 字典、分配 child `List<HudUnit>`、创建新 `HudUnit`；保留相同的 placement 数学与样式/动画继承。减少 FFR / 布局2 等 units 较多的布局的分配与 GC。
- **上下文变量合并（通用）**：`HudProjectRenderer` 不再把变量字典连续复制 3 次（attitude → flight → controls）；`WithFlightVariables` 产出的字典直接就地补 attitude 与 `HudControlBus.AddVariables` 控制变量（仍保留旧 `WithAttitudeVariables` / `WithControlVariables` API 供其它调用/测试）。
- **`--perf` 增强**：除平均值外输出 `build` / `loop` 的 **p50 / p95 / p99** 与 `builds=` 次数（`draw` / `present` 仍为均值），便于量化重建次数与抖动。
- **`WT_PREVIEW_BENCH=<n>` 诊断**：`WtHud.exe preview` 在 `WT_PREVIEW_BENCH=200` 时重复执行「上下文构造 + 项目渲染」并输出 avg/p50/p95/p99 与 prims 数（不写预览图；仅诊断用，不影响正常预览）。
- 验证：`selftest` **1086 PASS / 0 FAIL**（新增变量缓存断言）；`preview` 输出与优化前逐像素一致；`WT_PREVIEW_BENCH` 实测见上。

### 备注
- 版本号统一升至 `1.0.1`（HUD / Editor / MCP / Core / OfflineMap / 安装器 / 构建脚本默认值）。
- `@wthud/dsh-mcp` npm 包仍为 1.0.0（bundle 配置无改动，无需重发）。
- FFR-31MR/D 的剩余重建成本主要在 `HudPresentationLayer.Present` 的 RingTape 刻度生成；布局2 主要在 Present / prelude，后续版本继续。

### 1.0.1 完全体补充修复（发布前最后一批）
- **F-15EX 限速告警数据**：`AircraftLimitDb` 加载顺序补回文档约定的 exe 旁 `aircraft-limits.json` 回退（data → exe 旁 → 嵌入），并把 `aircraft-limits.json` 补回数据目录；此前日志里 F-15EX 拿到空表退回 `Mach 1.80 / 1400 km/h`，现恢复 `VNE 1629 km/h / MNE 2.55`；新增 selftest `vne-db: f_15ex VNE=1629 MNE=2.55` 与“限速数据”启动日志（key/from/VNE/MNE）。
- **安装版自动合并增量 MFD 页**：新增 `installer\mfd-install-installed.cmd`（安装为 `apply-terrain-mfd.cmd`）；勾选 TerrainKit 时 `[Run]` 在安装末尾静默执行 `terrain_pool.py mfd --install`，把「地形地图 / 选择地图」页 + `terrain-impact` overlay 合并进 `%LOCALAPPDATA%\WtHud`（不转换底图，首次转换仍由 `first-run.cmd` 触发）。实测干净静默安装 `/TASKS="terrainkit"` 后 `mfd-pages.json` 含地形页（150,463 B），`terrain\` 未创建。
- **手册移出安装包/便携包**：`build-release.ps1` 与 `wthud.iss` 不再打包 `使用手册.pdf`；安装器开始菜单改为在线链接 `.../releases/latest/download/user_manual.pdf`；`使用说明.txt` 指向 Release 的 `user_manual.pdf`；仓库根文件名仍 `使用手册.pdf`；上传脚本/`SHA256.txt` 加入改名后的 `user_manual.pdf`（共 9 资产）。
- **F5 复位包含瞄准状态**：清 `Z` 瞄准布局锁存与编辑器瞄准预览标记；仍按住的 RMB 瞄准按住状态抑制到松开；`zoomBlend` 立即归 0（不走 0.28s 淡出）；两条 F5 路径共用 `ResetAimState`；新增 selftest。
- **默认值**：飞机俯仰符号默认 **自动（0）**；下降率告警阈值默认 **250 m/s**（MFD 上限 200→300）；油量告警 **60 s**；`HudControlBus` 补旧值残留迁移（40→250、200→250、180→60）；本机 `hud-bus.json`/`hud-config.json` 已同步 250/60/0；新增 selftest `defaults: pitch sign auto...`。`selftest` **1095 PASS**。

### 性能第二轮（1.0.1，反馈“优化似乎还是不够”后排查）
- **真凶：`HudAimPreviewSignal` 监听线程整场烧满 1 个 CPU 核心**。`StartListening` 用 `using var on/off` 创建命名事件，方法返回即 Dispose；监听线程随后 `WaitAny` 持续抛 `ObjectDisposedException`，`catch` 里空转 → 专用线程 100% Running。修复：事件句柄静态保活（`KeepAlive`），异常时退避 50ms；新增 selftest 断言句柄存活且重复调用不重复起线程。
- **实测 CPU**（同一 4K 布局1 overlay 12s）：旧 18.6–20.6s CPU（≈1.47 核，其中监听线程≈1 核）→ 新 6.7s（≈0.52 核，**-65%**，释放约 1 核给游戏）；build p50 2.4–3.6ms、draw≈0.6ms、present≈0.1ms。
- **帧调度**：`timeBeginPeriod(1)` + 高分辨率 `CreateWaitableTimerExW` + 最后 ~1ms 自旋。旧 30Hz：p50 31.3ms、p95 46–49ms（15.6ms tick 尖峰，平均 28fps）；新 30Hz：p50 33.2ms、p95 35–38ms，平均 29–30fps。60Hz 实测 p50 16.66ms、平均 44–48fps、CPU≈0.65 核（推荐 F1→显示→显示参数→HUD 刷新率 60；默认仍 30）。
- **4K 实机补充（反馈“还是有一点卡”）**：监听线程修好后，`Present(DoNotWait)` 在 4K 对局里仍会偶发被 DWM 合成反压（DoNotWait 实测最优；None/sync 更差，平均 Present 94ms）。60Hz→循环约 39–40fps、30Hz→约 18–24fps；**24Hz→循环 21–24fps、CPU≈0.48 核**。本机已设 24（备份 `_backups\hud-bus-before-fps60-20261228.json`）；建议 4K 用 24，想 60 需降低覆盖层/游戏分辨率。说明：这是合成带宽限制，不是 build/CPU 回归。
- 活跃数据根 `%LOCALAPPDATA%\WtHud\hud-layout.hudlayout` 的 formation/classic.formation 也已规范为 group.region（旧数据备份 `_backups\LocalAppData-WtHud-root-layout-before-group-normalize-20261228.zip`），加载不再打“布局分组”警告。`selftest` **1092 PASS**。

### 修复：编辑器 4 个问题（1.0.1，发布前）
- **FFR-31MR/D 模板左侧树只有 3 个不能展开的区块，无法选中模块调位置（1.0.0 反馈）**：官方 FFR 布局的 `groups` 是空 `regions: {}`，placement 使用裸 group（`middle`/`bottom`）甚至不存在的 group（`formation`/`nav`）；而编辑器树按 `group.region` 查模块 → 12 个模块全部不显示，只剩 top/middle/bottom 三个空区块。
  - 修复 1（编辑器/桥接通用）：`HudProjectBridge.NormalizeLegacyGroups` 在加载时把每个被引用 group 补 `center` 区域、给不存在的 group 建组、把裸/无效 `module.Group` 规范为 `<group>.center`；旧数据即使仍是 flat FFR 也能在树里展开选中并调偏移，保存后写回规范结构。
  - 修复 2（官方 FFR 数据）：`configs/styles/FFR-31MR-D/hud-layout.hudlayout` 的 top/middle/bottom 补 left/center/right 区域，新增 formation/nav 组；placements 改为 `middle.center`/`bottom.center`/`formation.center`/`nav.center`。渲染器不使用 group（只看 placement offset），修改前后 1280×720 预览**逐像素 0 差异**（prims 893，hash 相同）。
  - 验证：新增 selftest「bridge normalizes flat FFR groups for the editor tree」；**1089 PASS / 0 FAIL**；旧 flat FFR 数据经桥接后所有模块都有有效 group+region（无孤儿）。
- **防线（同批）**：`HudProjectStore.GroupPathIssues` + 加载 `Warnings`：placement 的 group 不能解析到 `group.region` 时给出“布局分组：…”明确提示（不静默）；`selftest` 新增：平铺 FFR 归一化前有 12 条问题、桥接往返后 0 条；三套官方 styles（布局1/19、布局2/33、FFR/12）全部 `Validate==0`、`GroupPathIssues==0`、无缺失模块且 1:1 覆盖。布局1/2 的 `formation`/`classic.formation`/`target.formation` 原也是裸/无效 group，已一并规范（formation → bottom.center，classic/target.formation → formation.center，新增 formation 组）；布局1/2 预览逐像素 0 差异。`selftest` **1091 PASS**。

- **空白项目添加自定义模块后不在结构树里**：`OnAddModule` 现在在没有任何 `*.center` 区域时自动创建默认 `middle` 区块（left/center/right），归属下拉框使用真实存在的路径并默认 `middle.center`；空白项目添加模块后立即出现在 `区块 · 中央 → 区域 · 中 → 模块 · …`，可选中编辑。
- **自定义模块「显示公式」不生效/保存后丢失**：编辑器原来写 `slot.Expression`，而 1.0 转换器读 `slot.Text.Expression`（固定文字走 `Text.Literal` 所以正常）。模块级与槽位检查器的「显示公式」现在读写 `Text.Expression`，并同步旧的 `slot.Expression` 镜像；保存后 unit 的 `data.textExpression` 正确写入、预览按公式显示。
- **同项目重复「打开 HUD 项目」不重载**：打开已打开的同一项目时改为从磁盘 `ReloadEditorSetFromDisk` + 刷新（有未保存修改先确认），不再保留旧内存 `_set`。
- 验证：空白测试项目 → 添加自定义模块 → 树立即可见；`显示文字` 清空 + `显示公式 = fmt(ias, 0)` → 预览 912；保存后 `text: ""`、`data.textExpression = "fmt(ias, 0)"`；布局 `groups: ["middle"]`、placement `group: "middle.center"`；`WtHud.sln` Release 0 错误、`selftest` 1088 PASS。
- 之前一轮修复：`HudComposites.ResolveChild` 深拷贝 children/placement（配合 `ApplyPlacement` 就地修改，避免组合多实例/嵌套子对象被串改）。

### 数据/排查维护（1.0.1，发布前）
- 排查确认 POI 看不到的另一原因是**数据目录不一致**：源码 exe / 安装版默认读 `%LOCALAPPDATA%\WtHud`（当时为 12-17 旧 15 模块布局，无 `poiIndicator`），而编辑器/测试预览用 `wt-hud-test\data`（19 模块新布局1）；便携版又用自带 `data\`。`.wthud\home.txt` 不被 `WtHud.exe` 读取。
- 本机 `%LOCALAPPDATA%\WtHud` 已换成官方新布局1（19 模块，含 POI）+ 同步官方 `configs\styles`；旧 15 模块布局与 legacy 文件已备份到 `_backups\LocalAppData-WtHud-old-layout-20261228.zip` 后删除。
- `wt-hud-test\data` 退休：旧 2.3GB 测试数据已删除；该路径改为指向 `%LOCALAPPDATA%\WtHud` 的目录联接（junction），wthud MCP 的 `--data/--styles` 仍可用且与安装版共用同一份数据。`wt-hud-test\mcp` 等旧测试二进制保留。
- 约定见工作区根 `数据目录说明.md`；默认排查不再设置 `WTHUD_DATA_DIR`（`--dir` 仅临时隔离）。
- **安装器/便携包清理旧 0.7 资源（1.0 不需要）**：移除 `configs\layouts\默认布局1/2.wthud-layout.json`（旧 legacy 15 模块布局）、`configs\colors\默认 紫/绿/黄.wthud-color.json`、`presets\*.wthud-preset.json`（5 个旧 0.7 预设）、`三套默认配色-hud-theme.json`（旧主题包）；`build-release.ps1` 与 `installer\wthud.iss` 不再打包 presets / 旧主题包。`HudPresetStore.EnsureStock` 仍会在运行时自动生成 `默认.wthud-preset.json`，1.0 官方样式库 `configs\styles`（布局1/布局2/FFR）、`configs\control`、`configs\incremental`、`configs\telemetry-fixtures` 保留。旧布局/preset 备份仍在 `_backups\LocalAppData-WtHud-old-layout-20261228.zip` 与 git 历史。

### 修复：POI 方向指示器（1.0.1，发布前）
- **POI 出现/消失/移动时 HUD 不重绘**：`FrameKey` 没有包含 `HudOptions.PoiRelBearingDeg`（POI 方位来自 `/map_obj.json`，不是 8111 状态快照）。其它量不变时，选择/清除 POI、或直线飞向移动 POI，缓存帧不会刷新 → 旧竖线残留、新竖线不出现或位置滞后。`FrameKey` 现在混入 `PoiRelBearingDeg` 的存在位与 0.1° 量化值。
- **竖线只从屏幕中心向下垂、超范围箭头与竖线脱节**：`EnginePoiIndicatorFeature` 线锚点原来放在 `CenterOffsetYDeg` 且 `dyDeg=2*half`，而 Line 图元从锚点向 +dy 绘制 → 实际只覆盖 `[0,+11°]`（说明为“上下总长 11°”）；箭头在 `-half-0.8` → 悬空在中心上方 6.3°。现在线锚点改为 `CenterOffsetYDeg - half`，覆盖 `[-half,+half]` 居中；箭头紧贴竖线上端。
- 验证：`selftest` **1088 PASS / 0 FAIL**（新增 POI 方位比例/环绕/无效值断言、`FrameKey` 出现/变化/清除断言；更新竖线锚点/箭头位置断言）；预览 `WT_PREVIEW_POI_BEARING=12` 线 `pts=[832,272 832,448]`（中心 (640,360)，±88px），`50°` 钳制到 `x=1200` 且箭头 `y=250.4..268` 紧贴竖线顶端 `y=272`。
- 影响布局1 / 布局2 / FFR-31MR/D（同一 `EnginePoiIndicatorFeature` + `FrameKey`）。

## 1.0.0（正式版 · 2026-12-27）

> 首个 1.0.0 正式版；发版准备完成，**尚未上传 / 未打 tag / 未 push**。详见 `RELEASE_NOTES_v1.0.0.md` 与 `RELEASE_CHECKLIST.md`。

- **统一安装器**：`WtHud-1.0.0-setup.exe` 内置可选「离线地图包 TerrainKit」与「飞行工具 FlightLog」（默认勾选、可取消；开始菜单有首次转换与 FlightLog 入口）；安装版补上 `mcp\WtHud.Mcp.exe`；安装器与便携包含 45 页胶片风格《使用手册》及新版 `使用说明.txt`，不再随旧 v0.4 教程/速查卡。
- **状态机只读输出 + 统一变量页 + 本机备注**：6 台状态机 / 32 个只读输出（告警、地形撞击、编队、转向辅助、HUD 隐藏、视角）可在表达式、变量页与 MCP 中使用；数据变量可编辑；状态机 / 数据变量 / 总线控件备注统一存本机 `hud-bus-remarks.json`（不随包）；备注改动同步 MFD 行标签；`hud-bus.json` 缓存同时覆盖备注文件。
- **安装版离线地图**：TerrainKit 装到 `<安装目录>\terrain-kit`，`<安装目录>\first-run.cmd` 包装器把转换结果写入 `%LocalAppData%\WtHud\terrain`；FlightLog 自动发现该目录（原生无线电高度优先），修复旧平铺布局会写错数据目录的问题。
- **文档**：45 页胶片/纸质风格《使用手册》正式版（原版封面 + 44 页内容，17 条书签/页面标签）；布局1 为默认讲解基础；第 2 章布局1 预览、第 5 章干净布局1 超速告警示例；第 01/06/11/12/14/15 章与附录同步统一安装器；封面 Code128 短链；`使用说明.txt` 重写。
- **验证**：HUD `selftest` 1083 PASS / 0 FAIL；FlightLog 源码 `selftest.py` 1356/1356；安装器全选附件 / 取消附件 / 默认任务 / 卸载实测通过；MCP `0.1.0` 与地形 `first-run.cmd --help` 走通；`update-manifest.json` 已签名并经公钥验证。
- **继承 rc.5**：键位系统（清空键位、鼠标键、开关/长按双槽、布局/FOV 自定义、`.blk` 导入）、VNE/MNE 预测告警、布局1 地形撞击 Cross、FlightLog 离线 ralt（B 方案）、MCP、布局1 SPLASH 等 1.0 功能全部包含。

### 地形撞击告警（独立于 PULL UP）+ 官方增量 HUD 布局 + 地形 MFD 增量设置（post-rc.4 第十二版）
- **1.0.0 键位优化（清空键位 / 鼠标键 / 开关-长按双槽 / 布局FOV自定义 / 离线地图键位进增量MFD）**：
  - **清空键位**：`KeyBinding.Parse("")` 改为显式未绑定（`VirtualKey=0`，只有 `null`/缺省才回退默认）；捕获页三行「保存为开关键位 / 保持为长按键位（或 确认）→ 清空键位 → 取消」，`清空` 写入 `""` 需确认才生效、`取消/返回` 保留原键位；列表页 RESET 恢复默认键、捕获页 RESET 填默认待确认；空键位不监听/不注册/不参与冲突；旧 `hud-bus` 的 `aimOnRightMouse=false` 迁移为 `AimHoldKey=""`（true→MOUSE2）。
  - **鼠标键**：`MOUSE1..5`（左/右/中/侧键后退/前进，`LMB/RMB/XBUTTON1/2` 等别名）+ 组合键；捕获页在屏幕空白处点击即录制，三行动作行/侧键/机框照常可点（左键也能录）；`GetAsyncKeyState` 高位/边沿轮询；仅 `RegisterHotKey` 的全局动作在绑鼠标时改走被动轮询（`PollMouseHotkey`，仅游戏前台且面板关闭；不含 F1 面板内点击）；空/鼠标绑定不再注册热键（修复空注册失败）；移除 `OverlayWindow` 构造器的固定预注册；修正 Zoom/Score/Airbrake/AOA/Reset 的修饰键匹配；光标洞鼠标触发不再 Sleep 220ms。
  - **开关/长按双槽**：有状态动作拆两个独立槽并各自可改/清空/恢复默认 —— 显示 HUD（开关 `F10` / 长按 `U` 隐藏）、瞄准布局（开关 `Z` / 长按 `MOUSE2`，替代写死的 `AimOnRightMouse`+VK 0x02）、战术地图（开关 空 / 长按 `M`）、记分板（开关 `TAB` / 长按 空）、纯机体固连（开关 `F9` / 长按 空）；新增 `AimHoldKey/MapToggleKey/ScoreboardHoldKey/BodyFixedHoldKey`；旧 `row.aimRmb` 移除；`row.keyAimHold` 等新行在按键页「状态按键（开关/长按）」；`KeyConflicts` 带槽位模式/默认值元数据，`row.turnKey` 也纳入冲突检测；`KeyBinding` 补齐 `NUM0-9/NUMPAD*/PRIOR/NEXT/MINUS/EQUALS/LBRACKET...` 别名；鼠标别名按 VK 比较冲突。
  - **布局 / FOV 自定义 & 删除 Ctrl+Alt+R**：`LayoutUpKey/LayoutDownKey/FovNarrowKey/FovWideKey` 默认仍 `CTRL+ALT+↑/↓/PgUp/PgDn`，改为按键页可改/可清/可鼠标的普通轮询键（旧固定 RegisterHotKey 与只读 `row.keyFix*` 删除）；`Ctrl+Alt+R` 固定热键及处理分支删除（坡度耦合仍在面板/配置）；README/help-desc 删除失速校准 `Ctrl+Alt+S`/`stallKey` 文案（代码本就没有该键）；help-desc `_version` 66→67。
  - **离线地图快捷键进增量 MFD**：`tools/terrain-pool/terrain_pool.py` 生成的 `mfd-terrain.json` 新增 `terrain.menu.hotkey`（`KeyBinding` 行，默认 `Ctrl+Alt+M`，写入 `hud-variables.json.offline_map_hotkey`）与 `terrain.hotkey` 绑定；`HudPageDocument` 允许 user binding `KeyBinding`；`MfdUserBindingFactory` 支持 KeyBinding（KeyDefault=value）；`MfdItem` 加 `KeyDefault/KeyMode`，MHud 捕获/清空/RESET 对自定义行生效并做冲突检查；`offline-map` 新增 `MfdSelection.ReadHotkey/WriteHotkey` + `HotkeyPolicy`，`HotkeyWatcher` 扩展支持方向键/PgUp/PgDn/OEM/数字键/鼠标键；`OfflineMap` 每轮读取变量、变化时重建 watcher（无需重启）；变量存在优先于 `offline-map.json.hotkey`，空/`none`/`off`=禁用；`--no-hotkey`/`--map` 仍最高；`terrain_pool.py` 安装播种变量并保留已有值；`--hotkey-selftest` 加入。
  - **FlightLog 离线地形 ralt（B：原生无线电优先；rc.5）**：飞行日志 schema **3** —— `ralt_m` 在原始 wtlog 里只记**原生无线电高度**（`FlightRecorder.NativeRadioAltM`，不再把 EffectiveAgl/地形回退写进 ralt）；样本可选带 `map_x`/`map_y`（本机 0..1 地图坐标，来自 HUD `MapData.Self`）与 `map_id`/`map_info`/`map_af`（地图指纹，来自有效 OfflineMap feed 的 `infoSig`/`afSig`；只在首帧/变化时写，FlightLog 按顺序继承，同日志后续架次沿用）。OfflineMap feed 新增 `infoSig`/`afSig`；HUD `AglFeedReader` 读取 `x/y/infoSig/afSig`。FlightLog 新增 `terrain.py`：自动探测已安装的 `<data>\terrain`（`--terrain-dir` / `--hud-dir` 或 env/exe 旁 `data\terrain`），按 OfflineMap 同规则（airfield→runway→仅 info 且无歧义；歧义/未知不猜）用 `map-signatures.json` 识别，int16 双线性采样与 `TerrainStore` 相同，**仅对缺少原生 `ralt_m` 的样本**写入 `terrain AGL`（`−30..50000 m` 校验），原生读数永远保留；被补样本 `ralt_source="terrain"`、原生 `"radio"`；旧日志无指纹 → 完全不变（summary 不出现 `terrain_ralt`）。`--summary`/`model.terrain` 增加 `terrain_ralt` 统计；HTML 概览「解析提示」注明补齐地图/数量；`--mfd-json` 的 `ralt_m` 用补齐后值。测试：HUD selftest **1069 PASS**（schema 3 / 原生-only ralt / 地图指纹去重 / feed 字段）；FlightLog selftest **1356/1356**（合成 raster + 真实指纹规则：原生优先、缺原生补齐、runway 回退、未知/歧义不猜、无地形/旧日志不变、晚到指纹回填、跨架次继承、MFD JSON）；用真实 `air_grand_canyon` raster/指纹 + 最近 wtlog 副本（补 `map_x/y` 与指纹、清除半数 ralt）验证 7496 个样本被地形补齐、非法值被拒绝。tools 包 `WtHud-1.0.0-rc.5-test-tools-win-x64.zip` 重新打包。
- **战雷 `.blk` 导入接入新键位系统（只导入游戏动作键）**：`WtControlsFile` 新增 `ParseDetailed` / `WtActionBinding` / `BuildBindingInfo` / `MouseButtonName`，同时解析 `keyboardKey` 与 `mouseButton`（`0/1/2`→`MOUSE1/2/3`，`5/6`→`MOUSE4/5`，`3/4` 为滚轮不可轮询，报「仅鼠标滚轮/手柄」）；保留 Ctrl/Alt/Shift 修饰（`Alt+左键`→`ALT+MOUSE1`、`Ctrl+中键`→`CTRL+MOUSE3`）；键盘主键优先，无键盘主键时取鼠标键。导入目标**只保留与游戏动作对应的键**：减速板主/直升机、计分板（开关键位）、导引头/吊舱/第三人称视角、人在回路主/直升机；**HUD 专有键（显示 HUD/`ShowKey`、长按瞄准、地图、纯机体固连、布局/FOV）不加入导入**——`ID_HIDE_HUD` 等即使存在也被忽略，`ShowKey` 保持原值。导入全部走新的 `KeyConflicts`（`AimHoldKey=MOUSE2`、`HoldHideKey=U`、布局/FOV 等新槽位参与冲突，冲突跳过并在摘要列出）。`Apply` 保留旧键盘 `Dictionary<string,int[]>` overload；`PickAndApply` 改用 `ParseDetailed`。实测 `PCv5.blk`（170 个动作）：导入 `B / CTRL+N / CTRL+Q / CTRL+V / CTRL+E / U` 等游戏键，`ShowKey` 保持 `F10`；活跃配置副本全部已匹配（「无需修改」）；全新默认配置 `ManLoopKeyHeli=U` 因默认 `HoldHideKey=U` 冲突被跳过并提示。README / help-desc 更新，help `_version` 68→69；selftest **1065 PASS / 0 FAIL**（含 .blk/mouse/new-slot 断言，其中明确断言 `ID_HIDE_HUD` 不导入 `ShowKey`）。
- **官方 MFD 键位子页迁移**：新子页 `mfdp.keys.state/functions/attitude/tools`；修复迁移后旧绑定 id（嵌入索引）失效导致部分行消失：`MfdOfficialLayout.ReferenceRows/RemapRowToReference` 在 `Restructure/RebuildNewTree` 重映射 binding/action id，`UpgradeNewTree` 检测陈旧 id 自动重建一次；`mfd-pages.json/mfd-catalog.json`（根/活跃 data）重新生成；`row.keyBodyFixed` 现在也出现在按键页；`DiagState.DuplicateKeyHint` 纳入新字段。
  - **托盘兜底**：托盘菜单新增「打开设置面板」，即使清空 F1 设置键仍可进面板。
  - **验证**：`WtHud selftest` **1058 PASS / 0 FAIL**（新增空键位/null/鼠标/别名/双槽元数据/冲突/捕获页鼠标/清空/默认/迁移/增量 KeyBinding 断言）；OfflineMap `--hotkey-selftest` PASS、`--impact-selftest` PASS；`mfdpreview` keys/capture/captureclear/captureaim/terrainhotkey 目视通过；活跃数据 `mfd-pages.json` 7 行 terrain.menu（含离线地图快捷键）、`hud-bus.json` 新增 8 个键位控制（`aim_hold_key=MOUSE2`，保留用户 `scoreboard_key=CTRL+N`）；OfflineMap 实机日志验证热键变量实时切换：`Ctrl+Alt+M → CTRL+ALT+K → MOUSE4 → 空(disabled) → Ctrl+Alt+M` 全部无需重启生效；HUD PID 20804 / OfflineMap PID 3960。**复核时另发现并修复**：姿态/布局/视场角页 FOV 两个 row 标签过长与 `CTRL+ALT+PGUP/PGDN` 值列重叠，已缩短为「视场角 −1° / +1°」（符号放大/缩小说明保留在 help-desc）；并用临时工程对真实 `MfdFrameForm` 做了端到端捕获流验证（`PreviewCapture` + 反射调用 `OnMouseDown`）：ShowKey 捕获 `MOUSE4`、MapToggle 捕获 `CTRL+MOUSE5`、清空 ShowKey/AimHold、列表 RESET 回 `F10`、捕获页 RESET 回 `MOUSE2`、冲突 `ViewKey=MOUSE2` 被拒且取消保留 `V`、清空后取消保留 `F10`、空白处左键点击录 `MOUSE1` 再点确认行、右键录 `MOUSE2` 后点清空行/确认行、点取消行不改 `ViewKey`、增量地形热键行捕获 `MOUSE4` → 清空 → RESET 回 `Ctrl+Alt+M` 全部通过。数据备份 `wt-hud-test/data/backup-keys-1.0.0-20261226-141238`、`backup-mfd-20261226-141239`、`mfd-*.bak-keys-*`、`hud-bus.json.bak` 等。
- **修复：低空微小负 AGL 触发自动重评、误删合法指纹（air_grand_canyon 再次变 unknown）**：03:37:32 在大峡谷低空/跑道滑跑时 `agl=-0.1 m`（H=1153.0，terrain=1153.1，x=0.133,y=0.415），`ValidateSample` 对任何 `agl<0` 直接判 INVALID，`auto` 分支随即 `Invalidate` 并删掉当前布局/ info 的 `air_grand_canyon` 绑定 → 之后 map unknown、feed invalid。修复：① `ValidateSample` 允许 **-30 m** 的负 AGL 容差（仅明显错图才拒绝），输出 `TerrainAglM = max(0, agl)`；② `TerrainImpactWarning.Evaluate` 当 `agl0<=0` 直接 `Invalid("at-or-below-terrain")`，地面滑跑不误报；③ 自动重评加**去抖**：同一 map 连续 **3 次** INVALID 且持续 ≥0.5 s 才 `Invalidate`，单次噪声只记 `suspect sample n/3` 并保留绑定；④ 恢复被误删的 `air_grand_canyon` 当前布局指纹（备份 `map-signatures.json.bak-autoclear-20261226-034047`；entries 48→49，GC 3；rw/af/info 索引 → grand canyon）。**live**：重启后 auto → `air_grand_canyon`，feed `valid=true` H=5267 AGL=3862.6 impact=true；debug `lead=5.97 baseLead=4.00 tas=1164 speedBonus=1.97`（用户把 n 调到 4，保留）；HUD PID 38936 / OfflineMap PID 36108；`WtHud selftest` 1035 PASS、OfflineMap `--impact-selftest` PASS。`WtHud.OfflineMap.exe` 重新发布部署。
- **修复：布局1 的击杀播报（SPLASH）在迁移 1.0 时确实漏了**：旧 0.7.4 `HudGeometry.AddSplash` 的绿底 SPLASH/击落 + 目标名播报，1.0 仅给布局2 做了 `target.splash`，布局1 1.0 工程（18 modules）没有对应模块，所以实时只更新 `opt.SplashMain/Sub` 却不显示。补回：`configs/styles/布局1`（及 `wt-hud-test/configs/styles/布局1`、`wt-hud-test/data/configs/styles/布局1`、活动 `wt-hud-test/data` 工程，备份 `backup-layout1-splash-20261226-033313`）新增 `splash` feature 模块（`feature:"splash"`, `parameters.fontScale=1`）、placement（`middle.center` / `space:screen` / `anchor:Center` / `offset(0,-6)` / `order:900`，对应旧 `y=cy−6°`）、`bus.bindings` role `splash → module:splash`（`show_splash` 生效）。活动 `hud-layout.hudlayout` 原无 `bus`，仅加 splash 绑定避免改动其它控件。验证：`projectvalidate` placements=19 modules=19 errors=0；`preview ... splash` 1280×720 → 124 prims、绿底 `SPLASH` + `=FdX= Ghost (F-4S)` 位于中心上方；`preview ... est` 104 prims（补回 +20）；`WtHud selftest` 1035 PASS；已重启 HUD（PID 20072，OfflineMap PID 42516），auto 仍正确 `air_grand_canyon`。样式副本/README 同步。
- **修复：切图后指纹污染 / 误识别（auto 误选 air_afghan，实为 air_grand_canyon）**：用户切到新图（实为 **air_grand_canyon**）时 `terrain_map` 仍是手动 `air_afghan`（早前为测试阿富汗手选），OfflineMap 手动分支把新图 6 条 airfield/info 指纹绑到 `air_afghan`（hits 11/13/17/23/1/10），随后 `auto` 在 `air_grand_canyon` 上查到被污染的 air_afghan（info 网格与 `air_grand_canyon` 相同，airfield 才分得出），按阿富汗算 AGL 出现负值/错值。**数据修复**：备份 `wt-hud-test/data/terrain/map-signatures.json.bak-contam-20261226-032859`；删除 6 条污染 air_afghan 条目并补齐当前多径布局到 `air_grand_canyon`（51 entries；afghan 9 / grand canyon 5 / ambiguous 3）；重建 signatures/airfields/runways 索引。**代码修复**：`MapSignatureStore.ConflictMap(info, af, mapId)` + `MapSession` 手动分支：当前布局已属于另一张已学地图时不再 `Bind`，日志 `manual map X NOT remembered: current layout matches learned map Y`（`InfoOnce`）；布局未知时仍允许手动教学新图/新模式。**live 验证**：auto → `terrain map loaded: air_grand_canyon (4096x4096) source=learned-signature`，feed `valid=true map=air_grand_canyon`（x 0.37683 y 0.352911 H 4590 agl 994.1 impact=true），debug `lead=6.82 baseLead=5.00 tas=1121 speedBonus=1.82`；临时设 `terrain_map=air_afghan` → 日志 NOT remembered、`map-signatures.json` hash 不变；恢复 auto → 再次 `air_grand_canyon`。`WtHud.OfflineMap.exe` 重新单文件发布并部署。
- **默认 n 改为 5 s（按用户澄清「默认5」；撤掉最低 5 s 强制）**：`TerrainImpactSettings.DefaultLeadS` 8→**5**；MFD `预测提前量 n` 默认 seed 8→5（`terrain_pool.py` `_ensure_terrain_map_var`、overlay `hud-variables.json`、`mfd-terrain.json`），范围恢复 **2–20**（Number row/binding min 5→2）；`TerrainImpactSettings.Load`/`Evaluate` clamp 恢复 1–20，移除 `MinLeadS` 与 `lead_eff=max(5,…)` 下限；`lead_eff = n + 0.35×max(0,TAS−600)/100`。默认 n=5：≤600 km/h→5.0 s、900→6.05 s、1000→6.4 s、1200→7.1 s、1500→8.15 s；用户写 n=2 就是 2（TTI≤2 直接常亮），n=8 仍 8+bonus。selftest 更新：`impact-settings: defaults on / lead 5 / clearance 50`、`n=2 allowed (range 2–20; no forced floor)`、`TI 5 > lead 4.5 => no alert`、`impact-speed: default n=5: TAS 900 raises effective lead 5→6.05 s, so TTI 5.5 s alerts` → **1035 PASS / 0 FAIL**；文档/README/overlay README/MFD remark 同步。
- **最低有效阈值 5 s**：`TerrainImpactWarning.MinLeadS=5.0`；`TerrainImpactSettings.Load`/`Evaluate` 把基础 n clamp 到 **5–20 s**，`lead_eff = max(5, baseLead + speedBonus)`；MFD `预测提前量 n` Number/row/binding `min` 2→5（`terrain_pool.py` + 重新生成的 `mfd-terrain.json`），remark 说明 5–20/最低 5 s；`hud-variables.json` 写 `n<5`（如 2）会被 clamp 到 5；默认 n=8 不变。selftest 新增 `impact-settings: n floor 5 s`、`impact-floor: effective lead minimum 5 s (n=2 clamped to 5; TTI 4.5 alerts; LeadS=BaseLeadS=5)`，monitor 滞回改用 lead 5（TTI 6.5 解除）→ **1036 PASS / 0 FAIL**；文档/README 同步（n 范围 5–20）。live：临时写 `terrain_impact_lead_s=2` → `baseLead=5.00 lead=7.89 tas=1425 speedBonus=2.89`（TTI 1.5 → `steady=True`）；恢复 8 → `baseLead=8.00 lead=10.78 tas=1395 speedBonus=2.78`；MFD lead row/binding min=5。
- **速度阈值重新校准（整体过于严格 → 柔和）**：首次实机 0.8 s/100 km/h、参考 450 km/h 在 TAS≈1000 时 lead≈12.4–12.9 s、TTI 10.6 s 就告警，体感过于严格；改为 **`SpeedRefKmh=600.0`、`SpeedGainSPer100Kmh=0.35`**：≤600 km/h 沿用基础 n=8；700→8.35、900→9.05、1000→9.4、1200→10.1、1500→11.15 s（TAS≈1000 只比基础提前约 1.4 s）。触发/滞回/闪烁起始 lead 仍用有效阈值，TTI≤2 s 常亮不变；MFD remark、docs/README/overlay README/kit 文案同步；selftest 断言改为 TTI 8.8 s：450 km/h 不告警、900 km/h（lead 9.05）告警；bonus 曲线/回退断言更新 → **1034 PASS / 0 FAIL**。live（重新校准后）：`03:20:15.574 tti=4.5 lead=9.4 baseLead=8.0 tas=998 speedBonus=1.4 → 地形撞击告警`；debug `lead=9.53 baseLead=8.00 tas=1036 speedBonus=1.53 tti=7.17 blinkSpeed=5.950`、`lead=9.50 baseLead=8.00 tas=1028 speedBonus=1.50 tti=5.66 blinkSpeed=7.708`。
- **速度动态阈值（TAS 越快越早告警）**：`TerrainImpactWarning` 新增 `SpeedRefKmh=450.0`、`SpeedGainSPer100Kmh=0.8`、`SpeedBonusFor(TAS)`；`speedBonus=0.8×max(0,TAS−450)/100`，`lead_eff = n + speedBonus`（默认 n=8：≤450→8.0 s、600→9.2 s、900→11.6 s、1200→14.0 s、1500→16.4 s）。用 **TAS 而非水平地速**（俯冲水平分量会降，但飞机能量/机动时间由真实空速决定）；`impact` feed 新增 `tasKmh`（OfflineMap 从 `/state` `TAS, km/h` 写；旧 feed 回退 `groundSpeedMs*3.6`，都无则不加成）。`TerrainImpactDecision` 新增 `BaseLeadS/SpeedKmh/SpeedBonusS`，`LeadS` 为有效阈值；触发、+1 s 滞回、闪烁加速起始 lead 全部用 `lead_eff`（`BlinkSpeed` 上限放宽到 40）；`opt.TerrainImpactLeadS = 有效 lead`；日志 `lead`=有效阈值并加 `baseLead/tas/speedBonus`，debug 同。MFD `n` 仍是基础提前量（remark 说明速度补偿）。**live 验证**：`03:17:16.800 tti=10.6 lead=11.2 baseLead=8.0 tas=844 speedBonus=3.2 → 地形撞击告警`（旧 8 s 阈值下 TTI 10.6 不会告警）；debug `lead=12.69 baseLead=8.00 tas=1036 speedBonus=4.69 tti=3.17 blinkSpeed=11.039`；feed `tasKmh=1079`。`OfflineMap --impact-selftest` 10/10（JSON 契约含 `tasKmh`）；`WtHud selftest` **1034 PASS / 0 FAIL**（新增 `impact-speed` 两条：TAS 900 把 TTI 10 s 从“不告警”变为告警；bonus 曲线/回退）。
- **动态闪烁（TTI 越近越快，≤2 s 常亮）**：`TerrainImpactWarning` 新增 `SteadyTtiS=2.0`、`BlinkSpeedAtLead=3.2`、`BlinkSpeedMax=12.0`、`ShouldSteady(TTI)`、`BlinkSpeed(TTI,n)`（`closeness=clamp((n−TTI)/(n−2),0,1)`，Speed 3.2→12；HudAnimate 完整周期=2/Speed → 0.625 s→0.167 s ≈1.6→6 次/秒；TTI≤2 s 常亮；n≤2 时一告警即常亮）。新增运行时变量 `terrain_impact_tti`/`terrain_impact_blink_speed`/`terrain_impact_steady`（`HudRuntimeState` + `BuildRuntimeState(opt)` 由 `opt.TerrainImpactTtiS/TerrainImpactLeadS` 计算）；`HudAnimate.Apply` 新增 `animationSpeedExpression`（覆盖 Speed，clamp 0.01–60）与 `animationSteadyExpression`（true → 保持全亮），`HudUnitDocument.Validate` 校验两键；官方 Cross unit 写入这两条表达式（`animationId` 仍 warning-flash）。live debug 实测：TTI 8.0→Speed 3.200，3.8→9.400，3.0→10.510，2.6→11.185，1.8→12.000 steady=True，1.0/0.8→12.000 steady=True，常亮阶段 prims 连续为 4。新增 selftest（blink 公式/is steady/HudAnimate 快慢相位/常亮多相位/runtime 变量/BuildRuntimeState 映射）→ **1032 PASS / 0 FAIL**；文档/overlay README/README 同步。
- **高度再上移（对齐游戏准星）**：按用户截图（2730×1536，游戏自带瞄准圈中心≈(1358, 631.5) → 720p y≈296）把 Cross `offsetYDeg` 从 -1.8 调到 **-4.0**（中心 y=296.0 = 360−64px，向上共 4°），水平仍居中 x=640；`aimOffsetYDeg: 0.0` 使 aim/缩放时保持同一高度（游戏准星是屏幕上的鼠标位置；noseRef 两横杠仅 est 331.2 / aim 411.2 作参考，不再对齐）。selftest 断言改为 est/aim 中心 y≈296 → 1027 PASS；截图重新出图。
- **位置对齐**：Cross 位置上移并与布局1 `noseRef` 两个短横杠中心平齐——`offsetYDeg: -1.8`（向上 28.8 px @1280×720 → 中心 y=331.2，est 两横杠同 y）；`aimOffsetYDeg: +5.0`（aim 总偏移 +3.2° → y=411.2，对准 aim 两横杠）；`BuildEngineCustomPrims` 在 `opt.ZoomBlend > 0.5` 时传 `AimMode`，瞄准态 Cross 跟随 bars 下移 5°。新增 selftest 位置断言（est 331.2 / aim 411.2）→ `WtHud selftest` **1027 PASS / 0 FAIL**；`enginepreview` 绿 X 重新出图。
- **修复（live 布局1 Cross 不显示）**：1.0 项目渲染分支 `prims = HudProjectRenderer.Render(...)` 会替换先前的 engine prims，导致布局1 的 extras-only overlay `official.terrain-impact.cross` 虽被加载、`地形撞击告警` 日志也触发，但画面不显示；现于项目渲染之后、仅布局1（`classicLayout`）追加 `BuildEngineCustomPrims(customDocuments, …)`，legacy 无项目路径保持原逻辑。live smoke（临时 data + stub 8111 + 刷新 feed）：`overlay prims added after project render: 4 (alert=true)`（亮）连续出现；并已重新部署测试目录、重启 HUD/OfflineMap 验证 `classic=True impact=valid`。

- **OfflineMap 预测**（`tools/offline-map/ImpactPrediction.cs`、`MapSession.cs`、`Program.cs`）：沿当前飞行矢量外推——`v_h=sqrt(max(0,(TAS/3.6)^2−Vy^2))`、`x+=sin(ψ)v_h t/spanX`、`y−=cos(ψ)v_h t/spanY`（`catalog.map_coord0/1`）、`H(t)=H+Vy·t`；每 0.25 s 采 `TerrainStore.Sample`，0–20 s → 81 点预测 AGL；写 `agl-feed.json` 的 `impact:{valid,method:"straight-vector",dtS,horizonS,trackDeg,groundSpeedMs,truncated,aglM[81],error}`。严格当前矢量、不给规避方向；出界截断、缺 TAS/Vy/compass 或采样越界 → invalid；`--impact-selftest` 10 项。真实 air_afghan + stub 8111 实测 81 点（track 275、gs 271.1 m/s、AGL 1462→984 m）。
- **HUD 判定**（`src/WtHud.Mfd/TerrainImpactWarning.cs` + `Program.cs`）：读 `hud-variables.json` 的 `terrain_impact_enabled`（默认 true）/`terrain_impact_lead_s`（默认 8 s，2–20）/`terrain_impact_clearance_m`（默认 50 m，0–300）；`AGL0>Δ` 用 Δ 提前预警，已低于 Δ 用实际撞地 AGL<=0（低空平飞不常叫）；`TTI<=n` 告警；`TerrainImpactMonitor` 0.15 s 点亮 / +1 s 滞回 / 0.35 s 解除 / 关闭立即清；换图重置。仅布局1（`viewId=classic` 或旧转换布局名含「布局1/经典」）且 `InFlight`。新状态 `opt.TerrainImpactAlert` → `HudRuntimeState.TerrainImpact` → 运行时变量 **`alert_terrain_impact`**，与 `alert_pullup`/`PullUpAlert`/`PullUpShouldAlert` 完全独立；日志独立「地形撞击告警/解除」；FrameKey 计入 alert 与闪烁；回放默认不触发。
- **官方增量 HUD 布局（extras-only overlay）**：`configs/incremental/terrain-impact/`（`hud-units.json` + `hud-features.json` + `hud-variables.json`）→ `official.terrain-impact.cross`：`Cross` 图元、`style=x`、`sizeDeg=10.5`、`gapDeg=1.2`、`lineWidth=5.5`、`color=#70FF88`、`anchor=Center`、**`showRing=false`（无圆环）**、`animationId=warning-flash`（3.2 Hz 快速闪烁）、`visibleExpression=alert_terrain_impact`；无文字/无方向。
- **按 ID 合并**：新增 `WtHud.exe overlayimport <folder> [dataDir]`（`Program.Overlay.cs`）：拒绝带 layout/modules 的文件夹；`hud-units.json` 按 `units[].id`（同 ID 包内更新、本地独有保留、重复幂等）；`hud-variables.json` local-first；`hud-features.json` 合并并强制 `custom=true`（同步 hud-bus）；不碰 layout/modules；备份 `backup-overlay-*`；输出 added/updated/kept。`WtHud.exe engineinstall` 不变。
- **地形 MFD 增量**（`tools/terrain-pool/terrain_pool.py`）：`build_mfd_document` 在「地形地图」页加 地形撞击告警 Toggle / 预测提前量 n / 安全余量 Δ 三行（Toggle/Number 用户 binding → `hud-variables.json`）；`_ensure_terrain_map_var` seed `terrain_map=auto` + 三个 impact 默认值（不覆盖已有）；`mfd --install` 与 `first-run` 在 `mfdimport` 后默认一并 `overlayimport` 官方增量（`--no-overlay` 可跳过）；`_overlay_dir` 支持 kit `incremental/terrain-impact` 与仓库 `configs/incremental/terrain-impact`；kit README/模板同步。
- **文档/截图**：新增 `docs/terrain-impact-warning.md`、`configs/incremental/README.md`、`configs/incremental/terrain-impact/README.md`；更新 `README.md`、`tools/offline-map/README.md`、`tools/terrain-pool/README.md`、`tools/terrain-pool/kit/terrain-kit-README.txt`；截图 `docs/screenshots/terrain-impact-cross-on.png`、`mfd-terrain-impact-settings.png`。
- **验证**：`WtHud.OfflineMap.exe --impact-selftest` 10/10；`WtHud selftest` **1026 PASS / 0 FAIL**（新增 impact-feed/settings/决策/monitor/runtime 变量/官方 Cross 单元/overlay 合并幂等）；`mfdpreview` 显示新三行与默认值 开/8 s/50 m；`enginepreview` 官方 overlay：on=4 条绿线（X、无圈、居中）、off=0、alert=false=0；`terrain_pool.py mfd --install` 在临时数据与 `wt-hud-test/data` 实测：MFD 行/bindings 合并、vars seed、overlay +1 unit、custom=true、backup-mfd/overlay；`wt-hud-test` 部署新 WtHud + 单文件 OfflineMap（64.5MB）+ overlay/terrain kit 副本。

### 布局1 瞄准态：机头基准双横杠随俯仰梯下移（post-rc.4 第十一版补 2）

- 现象：布局1（经典瞄准布局）进入瞄准态时俯仰梯、地平线按 `aimDropDeg` 下移 5°，但中间那对短横杠（`noseRef` 机头基准）停在原处。
- 根因：经典 `EngineAttitudeFeature.EmitLine` 只给 `kind is "ladder" or "horizon"` 加 `LadderAimOffsetYDeg`，漏了 `"noseRef"`；布局1的 `pitchLadder` 模块同时绘制 rungs 与 noseRef 两横杠。
- 修复：`kind is "ladder" or "horizon" or "noseRef"` → 三组一起下移 `aimDropDeg × aimBlend`（默认 5°）。仅影响经典路径；目标布局（布局2 `TargetStyle` → `CollectTarget`/`LineUnit`）不变。
- 验证：`preview` 1280×720 布局1 aim：梯级/地平线/noseRef 全部 +80px（5°）；noseRef y 331.2→411.2（修复前 331.2 不动）；对比图 `docs/screenshots/layout1-aim-noseref-before-after.png`；新增 selftest `layout1 aim: nose-ref two bars drop with ladder rungs and horizon (5°)`，`WtHud.exe selftest` **1003 PASS / 0 FAIL**；说明 `docs/layout1-aim-attitude.md`；`wt-hud-test` 已部署新 WtHud.exe/dll。

### VNE 优先级确认（post-rc.4 第十一版补）

- **8111 座舱 `vne` 是 VNE 原始数值的最高优先级**：`EffectiveSettings.VneIasKmh` 中，`/indicators vne`（m/s→km/h，>10 m/s）压过 `airframes.json` 的 `vneIas` 手填值与 `aircraft-limits.json` 拉取表；只有座舱 `vne` 缺失时才依次回退手填 / 拉取表。
- **MNE 独立，绝不从 VNE 反推**：`VneMach` 只读 `airframes.vneMach` 或 `aircraft-limits.json` 的 MNE；座舱 `vne` 再大/再小也不会改写/换算 MNE；没有 MNE 数据时 Mach 动态 threshold 不启用（只保留绝对固定兜底）。纯逻辑 `OverspeedWarning` 也不会在 `MNE=0` 时启用 Mach 动态/固定路。
- 新增 5 条 selftest：座舱 VNE 压过手填 `vneIas`；座舱 VNE 不改手填 `vneMach`；只有座舱 VNE 的未知机型不合成 MNE；只有 MNE 不反推 VNE；`VNE` 单独存在时 `HasMach/MachDynamic/MachFixed` 全为 false。

### 超速告警改为 VNE/MNE 预测 + 固定兜底；暴露 iasAccel（post-rc.4 第十一版）

- **VNE/MNE 机型默认值**：新增 `src/WtHud.Mfd/Resources/aircraft-limits.json`（1422 原始键 / 1387 归一；VNE 1422、MNE 1192；嵌入 + exe 旁 + 数据目录可覆盖）与 `scripts/build-aircraft-limits.py`。来源：WTSpeeder FM 快照 `fm-20261223-225601-c135d6f7-automatic`（上游 `gszabi99/War-Thunder-Datamine @ c135d6f7…`）的 `Strength.VNE`（回退 `VneControl`）/ `Strength.MNE`；加入 `AircraftLimitDb`（`-`/`_` 归一、aliases `a_10a`→`a_10a_early`、来源/commit 记录）与 `AirframeProfile.vneIas/vneMach` 手动字段。
- **告警逻辑**：`src/WtHud.Mfd/OverspeedWarning.cs` 纯函数 + `OverspeedMonitor`（0.12 s 点亮、低于生效阈值 10 km/h + 0.01 Mach 并持续 0.30 s 解除、换机型重置）。公式：
  - `dyn_ias = VNE − Δv − clamp(max(0, IAS 加速度), 0, 60 km/h/s) × t`；`fixed_ias = min(旧固定阈值, VNE)`；`eff = min(dyn, fixed)`
  - `dyn_m = MNE − Δm − clamp(max(0, Mach 加速度), 0, 0.10/s) × t`；`fixed_m = min(旧固定阈值, MNE)`；`eff = min(dyn, fixed)`
  - `告警 = IAS >= eff_ias OR Mach >= eff_m`；四路任一先到即报警，日志记录 `rules=ias-dyn/ias-fixed/mach-dyn/mach-fixed`。
  - 默认 `t=5.0 s`、`Δv=15 km/h`、`Δm=0.02`（`hud-config.json`: `overspeedLookaheadS/overspeedMarginKmh/overspeedMarginMach`，可按机型覆盖）；旧 `airframes.json / hud-config.json` 的 `OverspeedIas/OverspeedMach` 保留为**绝对固定兜底阈值**（不再当 VNE/MNE）。
  - 解析顺序：座舱 8111 `vne`（m/s→km/h）> `airframes.vneIas` 手动 > `aircraft-limits.json`；MNE 用 `vneMach` 手动 > 表；缺 VNE/MNE 时对应动态路关闭，只走固定兜底；回放无加速度历史，a=0，等价 `VNE−Δ` + 固定兜底。
- **IAS 加速度与工作台变量**：`Program.cs` 新增 1.2 s 窗口最小二乘 IAS 加速度 `iasAccelKmhS`（EMA 0.5、限幅 ±200）与 Mach 加速度（供告警）；`TelemetrySnapshot.IasAccelMs2` → `HudFields["iasAccel"]` → `HudFieldCatalog`（Derived）→ 编辑器「遥测字段」可见 **211 变量 / 9 组**（m/s²，正=加速；与 TAS 3 s 的 `accel` 区分）。
- **设置/展示**：MFD「数值 → 告警阈值」新增 `预测提前 t (s)`、`IAS 安全余量 Δ`、`Mach 安全余量 Δ` 行；旧 `row.overspeedIas/Mach` 标签改为「固定兜底 IAS / 固定兜底 Mach」；`MigratedNewRows` 让已有 `mfd-pages.json` 自动补行（.bak 备份）；详情页显示 VNE/MNE 与固定兜底；帮助文案与 `SettingScopes` 同步（共 15 项按机型参数）。
- **FlightLog 对齐**：`report.py` 的「限速预警」改为 `airframes.vneIas` 手动 > `aircraft-limits.json` 的 `vneIasKmh`；旧 `overspeedIas/overspeedKmh` 不再当 VNE；缺数据跳过并可用 `--vne-kmh`；portable 布局优先读 `<exe>\data`；`--hud-dir`/帮助/README 更新；VNE 读取自检重写并按新语义重跑。
- **文档**：新增 `docs/overspeed-vne.md`；更新 `README.md`、`docs/telemetry-fields.md`、`docs/expression-reference.md`、`docs/expression-catalog.json`（211 字段）、`docs/mcp.md`、`src/WtHud.Mcp/guide.md`、`WtHudTools.cs`、`scripts/mcp-smoke.py`、`tools/flightlog/README.md`。
- **验证**：`WtHud.sln` 0 error；`WtHud selftest` **997 PASS / 0 FAIL**（新增 35 条：limits 表/别名/来源、VNE/MNE 解析、t/Δ/固定兜底/负加速度/上限/钳位/缺失、Mach 与 IAS 先触发、monitor 时序、iasAccel 字段与表达式）；编辑器遥测字段实际显示 211/211 且 `iasAccel` 可搜索（`docs/screenshots/overspeed-iasaccel-workbench.png`）；`mfdpageexport` 含新行、测试数据 `mfd-pages.json` 已迁移；`FlightLog selftest` **1333/1333**；`mcp-smoke` 通过；`wt-hud-test` / `wt-hud-test/data` 已部署、`aircraft-limits.json` 同步到 test/dist；FlightLog.exe 重建（30.1MB）。`dist-wthud\WtHud.exe` 为 11-27 单文件旧构建，未重打（当前验证在 `wt-hud-test`）。

### 应用图标：工作台 = 图1，飞行日志 = 图2（post-rc.4 第十版）

- **图1 → 工作台 `WtHud.Editor.exe`**：头盔 + 大扳手。`scripts/build-icons.py` 从 `assets/icon-sources/workbench-source.jpg` 去白底/去“豆包AI生成”水印/裁切，合成到蓝图蓝格纹圆角底板，输出 `src/WtHud.Editor/Resources/workbench.ico`（16/20/24/32/40/48/64/128/256）；`WtHud.Editor.csproj` 加 `ApplicationIcon` + `<Resource>`，`EditorWindow.xaml` 加 `Icon="Resources/workbench.ico"`。标题栏/任务栏/资源管理器/安装器快捷方式自动使用新图标。
- **图2 → 飞行日志 `FlightLog.exe` / 报告**：头盔 + 记录板。输出 `tools/flightlog/assets/flightlog.ico`、`flightlog.png`、`flightlog-favicon.png`（64px）。接线：
  - PyInstaller `build_exe.bat` / `scripts/build-tools.ps1` 增加 `--icon` 与 `--add-data`（绝对路径，兼容 `--specpath build_tmp`）；已重建 `tools/flightlog/dist/FlightLog.exe`（30.1MB）并部署 `wt-hud-test/FlightLog.exe`；
  - 新增 `tools/flightlog/appicon.py`，`launch.py` 三个 Tk 窗口 + `picker.py` 玩家选择窗设置 `iconbitmap`（当前 + default；onefile 从 `_MEIPASS/flightlog/assets` 找，源码从 assets 找；PNG iconphoto 兜底）；
  - `report.py` 注入内联 data-URI favicon（`flightlog-favicon.png`），浏览器标签页显示记录板图标；`selftest.py` 自包含检查放行 `rel="icon"` 的 data URI（仍无外链）。
- **素材**：`assets/icon-sources/workbench-source.jpg`、`flightlog-source.jpg`（用户提供原图，含生成水印；产物已去水印/去白底）；预览 `docs/screenshots/icon-workbench.png`、`icon-flightlog.png`、`icons-small-sizes.png`、`icon-*-exe-extracted.png`；说明 `docs/app-icons.md`。
- **验证**：Editor 构建 0 error、启动正常、标题栏新图标可见、exe 提取图标为头盔+扳手；`selftest` 962 PASS / 0 FAIL；FlightLog `selftest` **1327/1327 PASS**；PyInstaller 重建成功，`archive_viewer` 确认 ico/png/favicon 与 `appicon` 在包内；`ExtractAssociatedIcon(FlightLog.exe)` 为头盔+记录板；favicon 注入测试通过。`wt-hud-test` 编辑器与 FlightLog 均已更新，`SHA256.txt` 加入 FlightLog 哈希（`1DBCB558…D8E4`），Editor 变更为 `11BC7289…41A8`。
- 未改：`WtHud.exe` 主 HUD 图标（仍 `wthud.ico`）、`wrpl-acmi.exe`、安装器 setup 图标。

### 编辑器视觉巡检与修复（post-rc.4 第九版）

- **主工作台禁用按钮白底白字**：`EditorWindow.xaml` 的 `SecondaryButton` / `PrimaryButton` 增加自定义 `ControlTemplate`（圆角 8、1px 边、`TextElement.Foreground` 绑定）；hover/pressed 用工作台色阶；disabled = `PanelBrush` 底 + `BorderBrush` 边 + 0.62 透明度 + `TextDisabledBrush` 文字。修复顶部“撤销 / 重做”禁用时变纯白方块的问题，所有使用这些样式的按钮统一受益。
- **HUD 单元工具栏裁切 + 黑色按钮**：旧单行 DockPanel（长提示 + 10 按钮）在窗口稍窄时只剩 3 个按钮可见，另 7 个被裁出视野；“添加子单元/组合图元…/MFD…”等还是本地 `EditorUi.Panel` 黑灰色，与蓝图背景冲突。改为两行：提示可换行（`TextSecondaryBrush`）+ `WrapPanel` 自动换行；10 个按钮全部可见；清除本地颜色套用 `SecondaryButton`，`安装为自定义功能` 用 `PrimaryButton` 青色强调；顺序：添加子单元、组合图元…、编辑选中…、安装为自定义功能、新建单元、删除选中、导入 JSON…、导出 JSON…、功能包信息…、MFD 自定义页面…。
- **弹窗 ComboBox 白底白字（角色/图元/锚点看不到值）**：根因是主窗口自定义 ComboBox 模板只在 `EditorWindow.Resources`，独立弹窗不继承，WPF 原生 ComboBox 忽略深色 Background/Foreground。`App.xaml` 合并 `Themes/Colors.xaml` 并增加应用级弹窗兜底样式：自定义 `ComboBox` 模板（深色输入底/浅色字/下拉弹层用工作台蓝）、`ComboBoxItem`、`TextBox`、`CheckBox`、`Button`（圆角 6、hover/pressed 透明度、disabled 置灰弱化，不再出现系统白色禁用按钮）。主窗口/ Hub 显式样式优先，不受影响。
- **导入布局弹窗**：默认系统按钮变成统一深色圆角；`保存为组合图元` 弹窗：参数说明由单行截断改为两行可换行；窗口 `SizeToContent=Height`（MaxHeight 760）去掉下方大片空白；多行参数框顶部对齐。
- **验证**：CUA 截图实测：主工作台“撤销/重做”暗蓝禁用可读、HUD 单元 10 个按钮全部可见且蓝本配色、单元编辑弹窗三下拉清晰显示 `Readout/Tape/MiddleRight`、导入弹窗按钮统一、保存弹窗说明完整且高度贴合；应用级样式未影响 Hub。`WtHud.sln` 0 error；`selftest` 962 PASS / 0 FAIL（纯 UI）。Editor 部署 `40F61EEA…E28B`；`SHA256.txt` 刷新。
- 文档：新增 `docs/editor-visual-audit.md`；截图 `editor-visual-audit-hud-units.png`、`editor-visual-audit-unit-edit.png`、`editor-visual-audit-import-dialog.png`、`editor-visual-audit-save-dialog.png`。
- 未改：弹窗仍是既有 `EditorUi` 石墨色（未整体换蓝图皮）；HUD 单元树/详情仍为深色内容区；其它弹窗未逐一截图（共享兜底样式，预期改善）。

### 组合图元库 Hub 美术风格统一到工作台蓝图主题（post-rc.4 第八版）

- **直接加载工作台同一份 `Themes/Colors.xaml`**（不复制硬编码色值）到 Hub 窗口资源，并设置 `UiFontFamily`（Microsoft YaHei UI）/`BodyFontSize`：
  - 窗口背景 `BlueprintGridBrush`（蓝本网格 `#0A2E63`）；卡片/详情 `PanelBrush` `#0B346B`；输入/列表 `InputBrush` `#082958`；边框 `BorderBrush`/`BorderStrongBrush`；分隔线 `DividerBrush`。
  - 主按钮 `AccentBrush` 青底深蓝字（hover `#B3F4FF` / pressed `#5CC8E8`）；次按钮 `RaisedBrush` 蓝底 + `BorderStrongBrush` + hover `RaisedHoverBrush`；圆角沿用主题：面板 10、按钮 8、字段/列表 8、徽标 6。
  - 徽标：官方=强调青；用户=`SuccessBrush` 绿；生成器=`WarningBrush` 黄；使用数=raised 蓝 + 边框；列表选中=`SelectionBrush` + `SelectionBorderBrush` 亮青边；悬停=`RaisedHoverBrush`。
  - 统一 `HubButtonStyle(normal, hover, pressed, primary)`：primary/secondary 两套样式 + 自定义 ControlTemplate（`CornerRadius=8`、hover/pressed 色阶、disabled=面板底 + 边框 + 0.62 透明度 + `TextDisabledBrush` 文字）；所有按钮（主操作/次操作/筛选/复制 id/迁移/关闭）都走该样式；筛选按钮切换 `Style` 而不是改本地颜色，修复旧版局部颜色压过悬停状态的问题。
  - 标题 24 semibold（对齐 `PageTitleFontSize`），副标题 `TextSecondaryBrush`，次级文字 `TextMutedBrush`，搜索框/列表/详情/参数 chips/部件预览全部换为工作台蓝本配色；列表/详情加圆角边框卡片。
- **CUA 实测**：打开 `wt-hud-test` 编辑器 → HUD 单元 → 组合图元库：蓝本网格背景 + 深蓝面板 + 青主按钮 + 蓝次按钮；文字/禁用态/徽标/选中项全部可读；切“用户”筛选→空状态并高亮当前筛选；搜索 `tick-ruler` → 选中详情（39 parts / 12 params / 部件预览）；关闭后无测试文件残留。
- 截图：`docs/screenshots/composite-library-hub.png`（主界面）、`docs/screenshots/composite-library-hub-tick-ruler.png`（刻度尺详情）。
- 范围说明：本次统一的是 **Hub 库窗口**；从 Hub 打开的保存/更新、重命名/编辑、冲突对话框等子弹窗仍沿用编辑器既有表单样式；HUD 单元页内部深色树/详情区域未改（工作台原本就是蓝图外框 + 该页深色内容区）。
- 验证：`WtHud.sln` 0 error；`selftest` **962 PASS / 0 FAIL**（纯 UI 样式变更）；Editor 已重新部署到 `wt-hud-test`（exe `01E7C0E2…E8EA`）；`SHA256.txt` 已刷新。
- 改动：`src/WtHud.Editor/EditorWindow.Composites.cs`（`ShowCompositeHub` 主题化）、docs/screenshots、`docs/composite-primitives.md` 第八版、README。

### 组合图元库 Hub 交互重做（post-rc.4 第七版）

- **两栏可缩放窗口**（980×720，可拖拽）：顶部“当前画布选中”上下文卡片 + 主按钮随上下文切换（保存选中 / 用当前实例更新定义 / 另存实例为用户组合 / 定义缺失另存）；`取消组合…` 仅对组合实例启用并加确认；左下迁移旧自定义模块；右下关闭；快捷键 Enter 插入、Esc 关闭、Ctrl+F 搜索。
- **左侧库**：搜索（名称/id/说明 + placeholder）、分段筛选 全部/官方/用户（替换浅色不可读 ComboBox）、结构化卡片（名称 + 官方/用户/生成器/使用数徽标 + id + parts/params/v + 单行说明）、深色选中/悬停态、`AutomationProperties.Name`；计数“共 N / 匹配 M / N”；空状态说明。
- **右侧详情**：名称/徽标/说明、复制 id、元信息（类型/版本作者/部件/参数/草稿使用数）、参数 chips、部件预览（前 8 + 总数；生成器默认参数展开）、嵌套插入复选框（仅选中组合实例时启用并显示目标 id）、插入按钮、复制为我的组合/重命名编辑/删除用户组合（官方置灰 + 提示先复制）、说明提示。
- **细节修复**：自定义深色按钮模板解决禁用按钮白底白字（旧“取消组合…”不可读）；复制/重命名/迁移后重置搜索+筛选为全部并 `ScrollIntoView` 选中的新条目；切换详情滚回顶部；删除确认显示实例使用数；取消组合确认；列表初始详情自动加载。
- **验证**：CUA 实测（`wt-hud-test`）：搜索“刻度”7/10、用户筛选空状态、`official.tick-ruler` 详情 39 parts/12 params/预览、双击插入生成 39 子项、重开选中上下文（“另存实例为用户组合…”/取消组合启用/嵌套复选框带 id）、复制生成物化 39-part 用户副本并自动选中滚动、用户筛选可见、删除确认后回官方列表；关闭编辑器并清理测试 `hud-composites.json`。截图 `docs/screenshots/composite-library-hub.png`。
- `WtHud.sln` 0 error；selftest 962 PASS / 0 FAIL（无核心逻辑变更）；已部署 Editor（dll 新）；SHA256.txt 已刷新；`wt-hud-test` 编辑器已更新。
- 主要改动：`src/WtHud.Editor/EditorWindow.Composites.cs`（`ShowCompositeHub` 重写，约 700 行）；文档 `docs/composite-primitives.md` 第七版、README。

### 组合图元：全部动态图元封装生成器 + 旧自定义模块迁移 + 其它 extras 合并（post-rc.4 第六版）

- **动态图元 generator 化（封装式）**：`HudCompositeGenerators` 新增 7 个动态封装生成器 `bar / arc-band / gauge / tape / arc-tape / ring-tape / cross`（加上 tick-ruler 共 8 个）；官方定义 `official.bar`、`official.arc-band`、`official.gauge`、`official.tape`、`official.arc-tape`、`official.ring-tape`、`official.cross-mark`。生成结果 = 一个对应动态图元 part（官方参数表中的非 caption 参数以 `{{key}}` 写入 part data，空值不下发）+ 可选 `caption` 标签 Text（`caption/captionColor/captionScale/captionOffsetXDeg/captionOffsetYDeg`）；底层动态填充/滚动/指针仍由引擎渲染，几何类参数在编辑器保存时经 `ApplyDefinition` 重新生成 parts。这是把动态图元纳入组合定义/参数覆盖/物化/复制编辑链路的 generator 化；不是把动态算法静态重写。
- **旧自定义模块迁移（实验性）**：Hub 新增 `迁移旧自定义模块…` 按钮：扫描 HUD 单元草稿中 `data.kind=Custom` 且未组合化的 legacy 适配单元；若单元有 children 但 primitive 非 Group 先用临时 Group 包裹；`CaptureDefinition` → `user.legacy-<moduleId>.*` 新用户组合定义 → `ApplyDefinition` 转为组合实例并刷新树。`CaptureDefinition` 现在把 legacy 子元素 `element.offsetX/Y` 与 `element.scale` 映射为 part 局部 offset/scale（避免全部叠在原点）；多元素槽位/样式仍受限于 legacy 适配器，提示用户在树/预览检查微调；不会删除旧布局。
- **其它 extras 合并**：新增 `HudExtrasMerge`；`HudProjectStore.WriteExtraFiles(..., mergeCollections: true)` 在包/文件夹导入（`OfficialStyleApplier.CopyFolderExtras` / `ImportPackage`）时合并：
  - `hud-units.json` 按 `units[].id`（包内同名覆盖本地，本地独有保留）
  - `hud-variables.json` 按 `variables` key（包内同名覆盖，本地独有保留）
  - `hud-features.json` 按 `features` key（包内同名覆盖，本地独有保留；其它顶层字段以包内为准）
  - `hud-composites.json` 仍走冲突合并服务；`mfd-pages/mfd-catalog` 与自定义 feature 文档等仍覆盖；原文件有 `import-*` 备份。
- **验证**：selftest **962 PASS / 0 FAIL**（+3：7 个动态封装官方定义校验 + Bar 参数覆盖结构/模板；legacy element offset/scale → 组合 part 偏移/缩放；extras 合并 units/vars/features 的本地独有保留 + 包内覆盖）。`WtHud.sln` 0 error；`mcp-smoke.py` 通过。
  - 本轮未做新增 UI 烟测：测试布局无 Custom 模块，legacy 迁移按钮与封装生成器编辑未做 CUA 端到端（核心逻辑/构建/既有生成器 tick-ruler UI 烟测已验）；已部署并在 test 目录跑 selftest 962。
- 部署：WtHud E397C873…375A / Editor 9F4CED15…CC92 / MCP DD203908…5972 / OfflineMap 4B335940…9E973；SHA256.txt 已刷新；test selftest 962。

### 组合图元：导入合并 E2E + CLI 合并 + 生成器起步 + 参数类型校验（post-rc.4 第五版）

- **导入合并服务化**（`Editor/CompositeImportService.cs`）：编辑器 UI 与 CLI 共用 `ImportPackage` / `ImportFolder`；交互时弹冲突对话框，非交互（CLI）默认全部 **重命名包内定义** 并改写引用，提示合并项数。`App.xaml.cs` 的 `--import-package` / `--import-layout` 改走该服务；布局-only 文件夹（含布局文件）也参与合并；`EditorWindow.CompositeImport.cs` 精简为对话框 + 薄封装。
- **冲突导入真实 E2E（UI）**：构造同名不同内容用户组合（本地 `user.conflict` v1.0 LOCAL-UI + `user.localonly`；包内 v2.0 INCOMING-UI + `user.onlypkg`，包内 `hud-units.json` 引用两者）。编辑器 `导入布局 → 选择配置文件… → conflict-ui.wthudpkg` → 弹出“组合图元冲突”，显示 `本地 v1.0（1 parts, local） ↔ 包内 v2.0（1 parts, package）`；默认“重命名包内定义再导入”→ 继续 → 结果提示“组合图元冲突 1 项已按选择合并”。落盘：合并库 = 本地 conflict + localonly + 重命名 `user.包内冲突块-imported.4a093d`（INCOMING-UI）+ `user.onlypkg`（PKGONLY-UI）；导入的 `hud-units.json` 引用同步改为 `user.包内冲突块-imported.4a093d`、`user.onlypkg`。测试后关闭编辑器并清理测试 `hud-composites.json`/`hud-units.json`/新备份目录。
- **CLI 合并 E2E**：`WtHud.Editor.exe --dir <tmpLocal> --import-package <pkg>` → 自动重命名冲突定义并改写 units 引用，合并库保留本地定义 + 新增包内定义；再次导入生成新的重命名副本（符合预期）。
- **参数类型校验**：`HudCompositeStore.ValidateParamValue`（number 有限数字 / color `#RRGGBB`|`#AARRGGBB` / bool true/false/1/0 / expression 非空 / text 任意）；`Validate` 检查参数默认值；`EditSelectedUnit` 应用前校验实例覆盖并弹错误拦截。
- **生成器（generator）起步**：
  - `HudCompositeDef.Generator` + `HudCompositeGenerators`（内置 `tick-ruler`）；`ApplyDefinition` 在 `generator` 非空时按生效参数生成 parts（静态 parts 忽略）；`Validate` 接受空 parts 并检查生成器名/参数默认值。
  - 官方新定义 `official.tick-ruler`「刻度尺（生成器）」：params `lengthDeg/start/majorStep/minorPerMajor/labelEvery/tickLenDeg/orientation/showLabels/color/labelColor/labelScale/lineWidth`；生成轴线 + 主/次刻度 `Line` + 主刻度数值 `Text`（颜色模板 `{{color}}/{{labelColor}}` 保留运行时替换；几何/标签按生效参数计算）。
  - 编辑器：`编辑选中…` 对生成器实例保存时重新 `ApplyDefinition` 重建 children 并刷新树节点子项；`复制为我的组合…` 对生成器定义 `MaterializeGenerator`（按默认参数生成静态 parts、清空 generator），得到可逐 part 编辑的用户组合；Hub 列表显示“生成器 tick-ruler”而非“0 parts”。
  - CUA 生成器烟测：Hub 插入 `official.tick-ruler` → 树生成 axis/tick.major.*/tick.minor.*/label.*（91 tree items 含其它单元）；编辑实例参数 `lengthDeg=4`、`orientation=v` → 应用 → 子项重排，树 items 91→73，详情 `Composite: official.tick-ruler ... · 21 parts`；关闭编辑器，无测试文件残留。
- **验证**：selftest **959 PASS / 0 FAIL**（+3：generator tick-ruler 展开+渲染；垂直/起点/步长覆盖重排；复制生成器定义物化为静态且可校验）；`WtHud.sln` 0 error；`mcp-smoke.py` 通过。
- 部署：WtHud 43F9FCDA…F32C / Editor 452FD888…4DA7（dll 含最新逻辑）/ MCP AD86B255…3AD5 / OfflineMap 4B335940…9E973；SHA256.txt 已刷新；test selftest 959。
- 仍未做：动态图元（Tape/Gauge/ArcTape/RingTape/Bar/ArcBand/Cross）逐个 generator 化（当前仅 tick-ruler 起步）；旧 `hud-modules.hudmodules` 自定义模块自动迁移为组合定义/模板（仍由既有 legacy 适配器转 HudUnit）；其它 extras 合并策略（仍覆盖）。

### 组合图元：导入冲突合并 + 用户组合库管理（post-rc.4 第四版）

- **合并引擎**（`Core/Engine/HudCompositeMerge.cs`）：`CompositeResolution { UseIncoming, KeepLocal, RenameIncoming }`、`CompositeConflict`、`Analyze`（同名同内容复用；同名不同内容为冲突；官方不参与）、`Build`（本地+包内用户定义合并；只重命名包内定义并改写嵌套 `compositeId`；`RenameIncoming` 默认）、`RewriteText`（JSON 原文/转义两种 id 形式）、`RewriteProject`（重写包内 layout/modules/color/extras）、`CopyFolderRewritten`（临时文件夹改写）。`HudCompositeStore.CloneDefinition` 支持深拷贝新 id/名称。
- **编辑器导入路径**（`EditorWindow.CompositeImport.cs` + `ImportLayout.cs`）：
  - 导入 `.wthudpkg` / 布局文件夹（含 layout）前读取包内用户组合定义；与本机库比较。
  - 同名不同内容 → **“组合图元冲突”** 对话框：每项可选 `重命名包内定义再导入（推荐）` / `保留本地定义` / `使用包内定义（替换本机同名）`；取消则中止导入。
  - 选择重命名时：包先暂存为改写后的临时 `.wthudpkg`（`RewriteProject` + `SavePackage`）再导入；文件夹用 `CopyFolderRewritten` 暂存；导入成功后写回 `HudComposite.json` 的**合并完整库**（本地其它定义保留、无冲突包内定义追加、官方不写入）。`KeepLocal` 时包内引用旧 id 保留，由本机定义承接。
  - 未走合并的旧路径（无组合定义 / 布局-only 导入 / CLI `--import-*`）保持原行为；其它 extras 仍按原有覆盖策略。
- **用户组合库管理**（Hub）：
  - `复制为我的组合…`：官方或用户定义 → 新 `user.*`（名称加“副本”），刷新并选中。
  - `重命名/编辑…`：仅用户定义；改名称/版本/作者/说明；同步草稿中同 id 实例的 `compositeName/compositeVersion`，重建树；官方提示先复制。
  - `删除用户组合`：确认后删定义；已插入实例保留展开部件/参数（画面不丢，之后不能从定义更新）；官方不可删。
  - 列表说明初始即显示（`UpdateListInfo`）。
- **验证**：selftest **956 PASS / 0 FAIL**（+2：冲突分析 + 三种处理结果/引用重写；嵌套 incoming 重命名后 `compositeId` 同步改写）；`WtHud.sln` 0 error；`mcp-smoke.py` 通过。
  - **CUA 库管理烟测**：Hub 列出官方 2 条；`复制为我的组合…` 生成 `user.告警-x-标签-copy.590144`；`重命名/编辑…` 改为「我的告警副本」并保存，列表更新；`删除用户组合` 确认后列表回到官方两条；关闭编辑器并删除测试生成的 `hud-composites.json`。
  - 冲突对话框/导入合并暂未做 UI 端到端烟测（核心 `HudCompositeMerge` 已 selftest；编辑器编译通过）。
- 部署：WtHud 2942E5F6…9EE6 / Editor 9AB4239B…0DEF / MCP BEE6D6FB…238F / OfflineMap 4B335940…9E973；SHA256.txt 已刷新；test selftest 956。
- 仍限制：CLI `--import-*`/布局-only 导入不走冲突合并；参数是字符串替换；嵌套 ≤8；旧 `hud-modules` 自定义模块未迁移；动态图元未 generator 化。

### 组合图元：嵌套组合 + 引用闭包打包（post-rc.4 第三版）

- **嵌套定义**：`HudCompositePart` 新增 `CompositeId` / `ParamOverrides` / `OverridesJson`；`compositeId` 非空时 part 为嵌套组合实例（`primitive` 必须 `Group`，offset/scale 为外层局部坐标）。`ApplyDefinition`/`CreateInstance` 接受 `catalog`（官方 + 用户定义）递归展开；运行时 `PresentCompositeGroup` 递归整体变换，不需要定义文件。
- **校验**：`HudCompositeStore.Validate(file, allowOfficial, catalog)` 解析嵌套引用：缺失引用、嵌套 `paramOverrides` 键不存在、循环引用（DFS）、深度 >8 均报错；`HudUnitDocument.Validate` 展开深度上限 4→12。
- **覆盖保护递归**：`CaptureOverrides`/`ApplyOverrides` 增加 `catalog`，嵌套 part 的 `nestedOverrides` 递归捕获/重放；`CaptureDefinition` 把子组合捕获为嵌套 part（带 `paramOverrides`/`overridesJson`）。更新外层定义时其它实例内层 part 的修改也能保住。
- **编辑器**：Hub 选中的是组合实例时启用 `插入为当前选中组合的子组合（嵌套）` 复选框；勾选后从组合库插入的条目成为该实例的子 Group（`Anchor=Center` 局部 0,0），树内展开可编辑内层 part；保存外层为组合/更新定义时捕获嵌套引用。`SaveSelectedAsComposite` 全程传 `catalog`。
- **打包引用闭包**：`HudCompositeStore.CollectReferencedIds` + `Closure` + `BuildClosureJson`；`HudProjectStore.CollectExtraFiles` 扫描 extras、项目 `layout/modules/color`、data 顶层 `.json/.hudlayout/.hudmodules/.hudcolor` 里的 `compositeId`，只把被引用的非官方定义及其嵌套依赖写入包内 `hud-composites.json`；未引用定义/官方定义不打包；无引用时省略该文件。`SavePackage` 同样过滤 `project.ExtraFiles`。
- **验证**：selftest **954 PASS / 0 FAIL**（+3：嵌套校验/缺失引用/循环；嵌套展开递归 + 参数覆盖 + 整体变换；引用闭包携带 parent+leaf、丢弃 unused/official、无引用返回 null）。`WtHud.sln` 0 error；`mcp-smoke.py` 通过。
  - **CUA UI 烟测**：HUD 单元 → 插入 `official.warning-x` → 选中后 Hub 的“嵌套”复选框可用；勾选并插入 `official.value-tag` → 树显示 `comp.value-tag.*` 作为 `comp.warning-x.*` 的子节点（含 bg/label/value/unit）；保存父实例为「嵌套测试」→ `hud-composites.json` 中定义 `parts=3`，第 3 个 part `primitive=Group, compositeId=official.value-tag`；关闭编辑器并清理测试文件（草稿未安装）。
- 部署：WtHud B79F4F7B…8864 / Editor 7212F999…25F7 / MCP C6A73451…166F / OfflineMap 4B335940…9E973；SHA256.txt 已刷新；test selftest 954。
- 仍限制：导入同名用户组合仍覆盖本地 `hud-composites.json`（冲突/版本合并 UI 未做）；参数是字符串替换；嵌套深度 ≤8；动态图元未 generator 化；旧 `hud-modules` 自定义模块未迁移。

### 组合图元：参数（params）+ 实例级覆盖（post-rc.4 第二版）

- **参数定义**：`HudCompositeDef.Params` = `[{ key, label, type(text|number|color|expression|bool), default, description }]`；part 的 `data` 值 / `text` 用 `{{key}}` 占位（`textExpression: "{{field}}"`、`text: "{{label}}"`、`color: "{{tint}}"` 等；`part.color` 不支持模板，颜色参数走 data 的 `color`/`fillColor`/...）。`HudCompositeStore.Validate` 检查参数 key 格式/重复/type、未定义 `{{ref}}`、part.color 模板。
- **实例参数**：实例 `data.compositeParams` = 全部生效值（默认+覆盖，运行时读它）；`data.compositeParamOverrides` = 仅显式覆盖（定义默认值变化时未覆盖实例跟新默认、覆盖的保持）。children 保留 `{{key}}` 模板；`PresentCompositeGroup` 渲染前用 `ResolveChild` 替换 data/text（含颜色 data → 十六进制生效）。`HudUnitDocument.ValidateUnit` 跳过含 `{{` 的表达式（由 `HudCompositeStore.Validate` 管模板）。
- **实例级 part 覆盖**：编辑 tree 中某个 part 的 text/color/data/offset/visible 即实例级覆盖。更新定义时（`SaveSelectedAsComposite`）：
  - 被选中实例的当前 children 捕获为新定义；
  - 其它同 id 实例先用 `CaptureOverrides(oldDef, instance)` 做 diff（当前 children vs 旧定义+生效参数解析结果，覆盖 text/color/data/offset/scale/visible/animation/role/primitive），新定义展开后 `ApplyOverrides` 还原；
  - 显式参数覆盖通过 `compositeParamOverrides` 保留。
- **官方示例**：`official.value-tag` 改用参数 `label=IAS`、`field=ias`、`unit=KM/H`；实例可覆盖为 `field=ny` / `unit=G` 等。
- **编辑器**：
  - 保存/更新组合弹窗新增“参数（每行 `key=默认值`）”多行框（更新时保留已有参数的 label/type/description；校验未定义引用）。
  - `编辑选中…` 对带 params 的组合实例显示“组合参数（实例覆盖；留空 = 定义默认值；只在当前实例生效）”；保存写 `compositeParams` / `compositeParamOverrides`，children 模板不重建。
  - 编辑弹窗的“其它 Data”在参数区存在时隐藏 `compositeParams`/`compositeParamOverrides` 两个内部键，避免与字段重复。
- **验证**：selftest **951 PASS / 0 FAIL**（新增 6 条：参数校验/未定义 ref；模板文本+data 颜色替换；默认值；显式覆盖跨默认变更；part 编辑捕获 override；定义刷新后 override 重放）。
  - **CUA UI 烟测**：组合图元 Hub 插入 `official.value-tag` → 编辑弹窗显示组合参数 3 字段（标签/数值字段表达式/单位，默认 IAS/ias/KM/H）；改为 `G/ny/G` → 应用 → 树详情出现 `compositeParams={"label":"G","field":"ny","unit":"G"}` 与 `compositeParamOverrides=...`；重开弹窗三字段仍为 G/ny/G；关闭编辑器（草稿未安装，无测试文件残留）。
  - `WtHud.sln` 0 error；`mcp-smoke.py` 通过。
- 部署：WtHud C90DDAB5…E210 / Editor B0566CA0…B6F1 / MCP 1D06A2B3…5796 / OfflineMap 4B335940…9E973；SHA256.txt 已刷新；test selftest 951。
- 限制：参数是字符串替换，无强类型校验（type 仅提示）；模板仅支持 data 值/text（`part.color` 用 data 颜色键替代）、不支持 offset/scale 参数；无嵌套组合/嵌套参数作用域；`.wthudpkg` 仍是整份用户定义文件（未做引用闭包/冲突合并 UI）。

### 组合图元（Composite）初版（post-rc.4）

- **模型**（`Core/Engine/HudComposites.cs`）：`HudCompositeDef { id, namespace(official|user), name, version, description, author, parts[] }`；part = `{ id, role, primitive, text, offsetXDeg, offsetYDeg, scale, color, animationId, visible, data }`（offset 相对组合原点，暂不允许 Group/嵌套组合）。`HudCompositeFile` 存 `<data>/hud-composites.json`（schemaVersion 1，camelCase + 字符串枚举）；`HudCompositeStore` 提供 Load/Save/All/Find/Validate/CreateInstance/ApplyDefinition/CaptureDefinition/NewUserId。
- **存储 = 展开的 Group**：实例是 `primitive: Group`，`data.compositeId/compositeVersion/compositeName/compositeNamespace`，`children` 为 `id=实例id.partId`、`Anchor=Center` 的展开 parts；运行时渲染只读 Group+children，不依赖定义文件；缺定义/旧版仍按普通 Group 渲染，可“取消组合”保留 parts。
- **整体变换**：`HudPresentationLayer.PresentCompositeGroup` 对带 compositeId 的 Group 应用整体 offset/scale/aim/visible 到所有 parts（非组合的旧 Group 行为不变）；`visible=false` / `visibleExpression` 隐藏整组；子 part 的 offset/scale 表达式不叠加（避免与局部布局冲突）。
- **编辑器**（`EditorWindow.Composites.cs` + `EngineUnits` 工具栏）：
  - `HUD 单元 → 组合图元…` Hub：**保存选中为组合图元**（普通 Group 的子单元→parts；单图元→单 part；已是用户组合→用当前实例更新定义；官方组合→自动另存新 user 定义，不改官方）；弹出名称/版本/作者/说明；写 `hud-composites.json` 并把当前单位变为组合实例。
  - **组合图元库**（官方 + 本机用户）→ 插入选中组合；**取消组合**；树节点标题 `[组合 · 名称 / Role]`，详情显示 `Composite: id · name · v版本 [namespace] · N parts`；展开子 part 可继续用现有编辑器（含分部件颜色）编辑。
- **官方定义**（内置代码，不打包）：`official.warning-x`（Cross + Text WARN，可整体缩放），`official.value-tag`（Box 底 + IAS 标签 + 实时 `textExpression: ias` 数值 + 单位）。
- **分享**：`HudProjectStore.ExtraFileNames` 增加 `hud-composites.json`；`CollectExtraFiles`/`.wthudpkg` 自动带用户定义整份文件；导入包/工程由现有 `WriteExtraFiles` 写回。官方定义不打包。
- **文档**：新增 [docs/composite-primitives.md](composite-primitives.md)（模型/JSON/编辑器步骤/打包/限制）；README、MCP guide 4.6、docs/mcp.md 7.4、catalog notes 同步；`KnownDataKeys["Group"]` 增加 composite 元数据键。
- **验证**：`selftest` **945 PASS / 0 FAIL**（新增 8 条：官方定义校验、拒绝嵌套 Group、hud-composites.json 往返 + extras 清单、实例展开元数据、整体 offset+scale 变换所有 part、整组隐藏、普通 Group 捕获/往返、展开实例文档合法性）；`WtHud.sln` 0 error；test 目录 selftest 945。
  - **真实编辑器 UI 烟测**（CUA，`wt-hud-test\WtHud.Editor.exe`）：HUD 单元 → `组合图元…` Hub 正常列出官方 `official.warning-x` / `official.value-tag`；插入 `official.warning-x` → 树出现 `comp.warning-x.5e4815 [组合 · 告警 X + 标签 / Decoration]` 及 `.x`/`.label` 子节点；选 `altTape` 保存为组合「测试告警块」→ 树 `altTape [组合 · 测试告警块 / Readout]`，详情 `Composite: user.测试告警块.21d40c · 测试告警块 · v1.0 [user] · 1 parts`，`hud-composites.json` 正常写出；关闭编辑器并删除测试生成的 `hud-composites.json`（草稿未安装到 `hud-units.json`）。
- **限制（初版）**：无 params / 实例级覆盖层（改 part 即改展开 children；更新定义会重建同 id 实例）；不允许嵌套组合（part 不能 Group）；动态图元（Tape/Gauge/RingTape/Bar/ArcBand/Cross 等）仍作为内置参数化图元参与组合，未改造成 generator 定义；`.wthudpkg` 带整份用户定义（未做仅引用闭包/版本冲突合并 UI）；旧 `hud-modules.hudmodules` 自定义模块模板不走组合系统。

### 编辑器：复杂图元「分部件颜色」与 HUD 单元编辑弹窗更新（post-rc.4）

- **分部件颜色**（引擎图元）：复杂图元的每个视觉部件可单独设色，data 键为 `<part>Color`（`#RRGGBB` / `#AARRGGBB`），留空/缺省继承单位主色 `Color`/`colorExpression`；旧文档外观不变。
  - `Tape`：`axisColor` 轴线 / `tickColor` 刻度 / `labelColor` 标签 / `valueBoxColor` 值框 / `valueColor` 值文字 / `trendColor` 趋势线 / `pointerColor` 指针
  - `Gauge`：`arcColor` 表盘弧 / `tickColor` 刻度 / `needleColor` 指针 / `valueColor` 读数
  - `ArcTape`：`arcColor` 弧线 / `tickColor` 刻度 / `majorTickColor` 主刻度 / `labelColor` 标签 / `valueBoxColor` 值框 / `valueColor` 值文字 / `centerMarkerColor` 中心 caret
  - `RingTape`：`spineColor` 环线 / `tickColor` 小刻度 / `majorTickColor` 长刻度 / `emphasisTickColor` 强调刻度 / `labelColor` 标签 / `markerColor` 当前值菱形 / `valueColor` 数值 / `valueBoxColor` 数值框
  - `PlaneArrow`：`arrowColor` 箭头 / `labelColor` 标签；`Cross`：`ringColor` 圆环（新增）；`Bar`/`ArcBand` 已有 `borderColor/fillColor/trackColor/thresholdColor/tickColor/valueMarkerColor/valueColor` 纳入统一目录。
  - 新增 `Core/Engine/HudColorParts.cs` 作为唯一键表（键/中文标签）；`HudPresentationLayer`/`HudGauge`/`HudDraw`/`HudArc`/`HudRingTape`/`HudCross` 接线。`ArcTape` 主刻度可单独着色；`RingTape` 三档刻度分别着色（保留远侧淡化 alpha）。
- **编辑器** `引擎 → HUD 单元… → 编辑选中…`（`EditorWindow.EngineUnitEditor.cs`）：
  - 新增「分部件颜色」区：按当前图元自动列出字段（中文名 + data 键 + 文本框 + 色块预览 + `×` 清空）；留空 = 继承主色；非法 hex 保存时拦截；切换「图元」下拉时自动换组，并把旧颜色键/其它 data 值保留（不丢值）。
  - 主色 `Color` 支持 8 位 alpha 显示、色块、清空；下面的「其它 Data」只列非颜色键，不再与颜色字段重复。
  - 弹窗加宽至 580×800，加滚动；`Data` 的键/值行为保持原样。
- **MCP / 文档**：`get_catalog.units.colorPartsByPrimitive` 返回 `{key,label}`；`KnownDataKeys` 补齐新键（validate 不再报未知）；README、docs/mcp.md 7.3、guide.md 4.5、`get_catalog` notes 更新键表与限制。
- 验证：
  - `selftest` **937 PASS / 0 FAIL**（新增 5 条：Gauge/Tape/ArcTape/RingTape/PlaneArrow+Cross 各部件颜色落到对应图元/行/文本/值框）。
  - `WtHud.sln` 构建 0 error；`mcp-smoke.py` 通过。
  - **真实编辑器 UI 烟测**（CUA，`wt-hud-test\WtHud.Editor.exe`）：HUD 单元 → 选中 `altTape [Tape]` → 编辑弹窗显示 7 个 Tape 颜色字段；把「刻度 tickColor」填 `#ff0000` → 应用 → 重新打开弹窗仍为 `#ff0000`（写入编辑草稿，未保存到磁盘）；关闭窗口；截图 `docs/screenshots/editor-unit-color-parts.png`。
- 限制：本批覆盖**引擎 HUD 单元**（`HudUnit`）；旧版 `hud-modules.hudmodules` 自定义模块（`ringTape`/`tape`/`ring` 模板）仍只有元素/模块级颜色，未逐部件拆分。`Bar`/`ArcBand` 单条阈值线/色区颜色仍写在 `thresholds`/`zones` 字符串内（UI 暂未做列表编辑器）。

### 阈值图元：Bar / ArcBand / Cross（post-rc.4）

参考 [VoidMei](https://github.com/tu10ng/voidmei) 的 `MarkedGauge` / `GaugeBarStyle`（阈值条带：空心轨道、按值填充、阈值线/色区/标签、随值移动的分隔线与读数）与 [wp8f](https://github.com/matrixsukhoi/wp8f) 的 miniHUD 竖/横条、AA 圆弧带 `draw_arc_band_aa`、告警 X `draw_warning_x`，新增三个引擎图元：

- **`Bar` 阈值条带**（`Core/Engine/HudBar.cs` + `HudPresentationLayer.AddBar`）：竖/横；**默认内部空心只描边**，按 `min→value` 从底/左（或 `fillFrom=end` 从上/右）填充；`thresholds="值[:#颜色[:标签]];..."` 全宽阈值线+外侧标签；`zones="from:to[:#颜色[:alpha]];..."` 色带；`ticks="值[:标签];..."` 短刻度（`tickSide=both|outside|inside`）；`showValueMarker` 当前值分隔线；`showValue/valueFormat/unit/valueAt(marker|end)` 读数；`trackColor/trackAlpha/borderColor/fillColor/fillAlpha/lineWidth`；`colorExpression` 可让整条随告警变色。
- **`ArcBand` 阈值弧带**（`Core/Engine/HudArcBand.cs` + `AddArcBand`）：有厚度的弧带（`radiusDeg/thicknessDeg/startAngle/sweepAngle`）；轨道→进度填充→zones→ticks→阈值径向线→当前值径向线→读数（`valueAt=center|marker`）；相同 thresholds/zones/ticks 格式；`trackAlpha=0` 空心；`360` 整圈；支持负 sweep、`glow`、动画。
- **`Cross` 告警十字**（`Core/Engine/HudCross.cs` + `AddCross`）：X/Plus 四臂（`style=x|plus`）、`sizeDeg`、`gapDeg`、`rotationDeg|rotationExpression`、`lineWidth`、`showRing/ringRadiusDeg/ringLineWidth`；可配 `animationId` 闪烁，适合 wp8f 式告警 X / VoidMei 准星。
- `HudUnitPrimitive` 追加 `Bar/ArcBand/Cross`（编辑器下拉自动出现）；MCP `DraftStore.KnownDataKeys`、`get_catalog` notes、`guide.md` 4.4、README、`docs/mcp.md` 7.2、`docs/engine-examples.md` 全部补齐键与示例；新示例 `WtHud.exe engineexamples <dir>` → `threshold-bars/`（竖/横 Bar、ArcBand、Cross），`engineexamples` 计数改为动态 5。
- 预览：`enginepreview ... 1280 720 threshold-bars/hud-units.json` → 5 units / 57 prims；截图 `docs/screenshots/threshold-bars-demo.png`（450 KM/H 竖条、1.2 G 横条、AOA 弧带、告警十字）。
- 验证：selftest **932 PASS / 0 FAIL**（新增 4 条：Bar 竖空心 25% 填充+zones/阈值/刻度/读数；横条 fillFrom=end；ArcBand 厚弧/阈值线/读数；Cross 四臂+ring）；MCP smoke 通过；`engineexamples` 写出 5 个示例、校验 0 error；`enginepreview` 渲染并目视检查。
- 限制：三者只走引擎渲染；`WTHUD_ENGINE_HUD=0` legacy 路径转换时退化为 Text；`glow` 仅作用于线/描边/Arc，不作用于填充面；`Bar` 无旋转、无渐变；`ArcBand` 弧端为平头（Direct2D 描边默认）；阈值/刻度标签很密时可能重叠，需调 `fontScale*` / 间距或自行用 Text。

### 安装器内置 .NET 8 Desktop Runtime（方案 B，post-rc.4）

- 目标：普通用户不再需要手动判断/安装 .NET 8 Desktop Runtime；不再出现“装完 WtHud 打不开”。
- 安装器：`installer/wthud.iss` 保持按用户安装（`PrivilegesRequired=lowest`），内置官方 `windowsdesktop-runtime-8.0.34-win-x64.exe`（`dontcopy` 按需解压）。
  - `PrepareToInstall`：若 `{commonpf}\dotnet\shared\Microsoft.WindowsDesktop.App\8.*` 已存在 → 完全跳过、不弹 UAC；缺失 → `ExtractTemporaryFile` + `ShellExec('runas', ..., '/install /quiet /norestart', ..., ewWaitUntilTerminated)`，**仅此时弹一次 UAC** 安装系统共享运行时，随后校验 8.x 存在再继续；UAC 取消/安装失败给出明确错误与微软下载页链接。
  - 安装器自身仍按用户安装，无需管理员；卸载 WtHud 不卸载系统运行时（共享）。
  - 同时把 `LICENSE`、`NOTICE` 纳入安装目录；`NOTICE` 增加 .NET 运行时（MIT）声明。
- 构建：`scripts/build-release.ps1` 在构建安装器时自动下载/缓存运行时到 `installer/prereq/`（gitignored；`-SkipInstaller` 不下载），校验固定 SHA-256 `37AA8A02…02795` 与 Authenticode 签名（Microsoft，CN=.NET），再交给 ISCC；`installer/prereq/README.md` 记录版本/来源/哈希/许可。
- 文档：README 中英文安装说明/包对比、`使用说明.txt` 均改为“无需手动装 .NET；内置 8.0.34，缺时自动安装（一次 UAC），已有则跳过”。
- 验证：
  - 已装运行时静默安装：`WtHud-1.0.0-rc.5-test-setup.exe`（83.2 MB）→ exit 0 / 5.8s，无提权；文件齐全；卸载 exit 0、目录清空。
  - 缺失运行时路径：用临时 fake runtime 根目录 + 假运行时安装程序（临时将 `runas` 改 `open` 以自动测试，不进产品）→ 走 `ExtractTemporaryFile`→启动→等待→重新检测→继续安装→成功，exit 0 / 8s；卸载正常。生产脚本使用 `runas` 触发 UAC（交互式 UAC 弹窗未自动化）。
  - 完整 `build-release.ps1 -Version 1.0.0-rc.5-test`（当前源，2026-12-25 21:32）：成功产出 portable zip 166.7MB、setup **83.2MB**（内置 55.7MB 运行时）；setup 静默安装到临时目录 exit 0 / 4.7s，log 确认 `Administrative install mode: No` 且跳过运行时；装后 selftest **928 PASS / 0 FAIL**；卸载 exit 0、目录清空。

### 关掉第三人称后 HUD 消失的修复（post-rc.4）

- 现象：F1 → 显示 → 吊舱/导引头/视角 里关掉「启用第三人称」后 HUD 整个不见了。
- 根因：当时在第三人称，禁用后 `PodViewState.Normalize` 按 V 序列回退到第一个允许视角。因为 `吊舱/导引头` 总开关开着、`吊舱数量=2`，回退到 **吊舱1**；吊舱/导引头属于外部相机，`HidesHud` 按设计始终隐藏 HUD（日志：`视角 第三人称 已禁用，自动切到 吊舱1` → `hud hide -> on (view)`）。当前配置里 `启用机头视角` 也是关的，所以只剩座舱可用。
- 修复（`PodViewState.Normalize`）：禁用当前 **经典 HUD 视角**（第三人称/座舱/机头）时，优先回退到另一个允许的经典视角：第三人称→座舱→机头；座舱→机头→第三人称；机头→第三人称→座舱；只有经典视角全被禁用时才退到吊舱/导引头。外部相机（吊舱/导引头）被禁用时仍优先回第三人称（旧行为不变）。
- 例：`view_third_enabled=false, view_cockpit_enabled=true, view_nose_enabled=false, pod_view_enabled=true` → 从第三人称自动切到**座舱**（HUD 可见，前提 `hide_in_cockpit=false`，当前正是 false），不再切吊舱1。
- 验证：selftest **928 PASS / 0 FAIL**（新增“禁用经典视角回退到另一个 HUD 视角而非 pod/seeker”4 组断言）。新二进制 `A9FCB475…00AC5` 已落盘；运行中 HUD PID 24736 为旧映像，下次启动生效。临时恢复：按 V 循环到座舱（旧版吊舱1→吊舱2→座舱），或重新打开「启用第三人称」。

### 视角开关入口与旧数据迁移修复（post-rc.4）

- 入口：`F1` → **显示** → **吊舱 / 导引头 / 视角** → `启用第三人称` / `启用座舱视角` / `启用机头视角`（`row.viewThirdEnabled` / `viewCockpitEnabled` / `viewNoseEnabled`，默认全开）；同页 `吊舱/导引头`、`吊舱数量`、`导引头开关`。`第三人称隐藏` 在 显示 → 显示开关；`HUD 刷新率`（`row.hudFps`）在 显示 → 显示参数。
- 修复旧数据里看不到/存不住：
  - `MfdOfficialLayout.UpgradeNewTree` 以前只改/删旧行，不补新增官方行；旧 `mfd-pages.json` 缺少 `row.hideThird`、`row.hudFps`、`row.viewThirdEnabled/Cockpit/Nose` 与“吊舱 / 导引头 / 视角”标题。现在 `MigratedNewRows` 命中缺失即 `RebuildNewTree`（保留绑定/ControlId/自定义页；不复活用户故意删掉的其他行）。
  - `HudControlBus.SyncFromConfig` 以前只更新已有 control；旧 bus（从旧 `hud-config.json` 迁移）没有 `view_*_enabled`、`hide_in_third`、`hud_fps`，MFD 改了也写不进去。现在会自动补建缺失 config controls（值取保存的 cfg；default 取新 `HudConfig`），`LoadOrCreate` 加载/迁移时也执行并落盘；`SyncFromConfig` 返回是否 changed。
- 已迁移本机 `wt-hud-test\data`：`mfd-pages.json`（备份 `mfd-pages.json.bak`）现 `mfdp.display.pod` 6 行（含三个视角开关，标题已更新）、`mfdp.display.switches` 含 `row.hideThird`、`mfdp.display.params` 含 `row.hudFps`；`hud-bus.json` 现有 `view_third_enabled=true / view_cockpit_enabled=true / view_nose_enabled=true / hide_in_third=false / hud_fps=30`。
- 验证：selftest **927 PASS / 0 FAIL**（新增旧 MFD 文档补行 + 旧 bus 补 control 检查）；实数据 harness 验证；其余 926 项保持通过。

### 离线地形自动启动地图工具（post-rc.4）

- 需求：只要下载/转换过离线地形，启动 `WtHud.exe` 就自动启动 `WtHud.OfflineMap.exe` 来提供地形 AGL / RA，不用再手动开地图工具。
- 实现：
  - 新增 `OfflineMapLauncher`：启动 overlay（单实例获得后）检查 `<data>\terrain\maps` 是否至少有一张完整地图（`metadata.json` + `.data`；支持 `WTHUD_TERRAIN_DIR`），有则自动启动同目录 `WtHud.OfflineMap.exe`，参数 `--data <data> --log <data>\offline-map.log --parent-pid <HUD pid>`；找 exe 支持根目录、`tools/offline-map/...` 与 `WTHUD_OFFLINEMAP_EXE`。
  - 没有缓存地图 → 不启动；已有 companion 在运行 → 复用不重复启动、不杀外部实例；HUD 正常退出只停自己拉起的子进程；`--parent-pid` 让 OfflineMap 在 HUD 异常退出后自行停止。
  - 开关：`WtHud overlay ... --no-offlinemap`、`WTHUD_NO_OFFLINEMAP=1`；`WTHUD_OFFLINEMAP_FORCE=1` 仅诊断（跳过多实例检查）。
  - OfflineMap 新增 `--parent-pid <pid>`（循环里检查父进程存活；`--list`/`--once` 忽略）；`--help`/README 更新。
- 验证：selftest **926 PASS / 0 FAIL**（新增自动启动检测单测：不完整地图不触发、完整地图+exe 触发）；launcher harness 在临时数据目录成功拉起子进程（独立 PID，写 `offline-map.log`/`agl-feed.json`，日志 `auto-started by WtHud pid`，Stop 后只杀子进程、外部 companion 保留）；`--parent-pid` 测试（杀父进程后 OfflineMap 2s 内自停，exit=0，日志记录）；真实环境重启 HUD 后自动拉起新 companion（HUD PID 15180 → OfflineMap PID 19460，`auto-started by WtHud pid 15180`）。

### EST 姿态坡度融合实装（post-rc.4）

- 依据 Su-30MKK 原生姿态试飞（`att_src=Game`，38,771 样本 / 748 s 激烈机动）离线拟合后实装：`AttitudeFusion` 的 **有航向 EST** 分支改为 **Wx 滚转率预测 + 门控绝对参考校正（互补滤波）**：
  - 预测：`bank += Wx·dt`（±180° 回绕）；不再无条件 40°/s 回平。
  - 航向趋势：1.6 s 窗口最小二乘斜率（≥0.8 s 才启用）；平直恢复门控（|ω|≤0.6°/s、|Wx|≤2.5、|AoS|≤6°、0.75≤Ny≤1.25 → 0°，即使坡度曾漂到 >90° 也能恢复）。
  - 动态转弯参考：`atan2(V_h·ω, g)`（±80° clamp，V_h=√(TAS²−Vy²)）；|Wx|≤2 全权重，2–8 线性衰减，≥8 关闭；Ny 参考 `acos(1/Ny)`（|Vy|<3、1.08<Ny<2.6、|Wx|<5、|bank|<95，符号取当前坡度/最近滚转）；与转弯参考偏差 >10° 时丢 Ny；合并后 τ=1.2 s 慢校正。
  - 保留原 `HasHeading=false` 路径（F-35/J-35、阵风 C：Wx+Ny+缓慢回平）不变；`AHRS GAME` 原生直通不变；切换机型/失帧重置坡度、航向窗、滚转符号；俯仰仍为 航迹角+AoA。
- 离线最终拟合：**RMSE 21.1° / MAE 8.1° / P95 42.0° / corr 0.668**；旧 turn-rate EST 28.3°/12.3°，旧 Wx+Ny 38.1°/16.9°，纯 Wx 80.2°/69.7°。平直 2.9°/0.9°，稳态转弯 10.2°/2.5°，硬滚转 38.0°/22.5°；**倒飞（|bank|≥90）约 60°/42° 仍是短板**。C# 实际实现 harness 复算一致（22.4°/8.6° 于较早快照）。
- 验证：selftest **925 PASS / 0 FAIL**（新增 2 项：Wx 积分并 level gate 从 >90° 漂移恢复、3°/s 稳态转弯收敛 ~53°）；`fusiontest` 5/5 PASS（含无航向保持 30°、无航向回平）。
- 文档：README 中英文“姿态/已知限制”更新；`attitude-eval` 报告/曲线刷新为最终数据。

### 指纹 v2：同一地图多套指纹 / 多模式布局（post-rc.4）

- 用户提出“同一地图不同模式布局不同，应可存多套指纹”——已实现：`map-signatures.json` 升 v2，**entries 列表**，每条 = `(info, 完整机场/轰炸点布局, 跑道布局) → mapId`；**同一 mapId 可有多条条目**。旧 v1 表自动迁移；`signatures/airfields/runways/ambiguous` 由 entries 派生兼容旧读取者。
- **查找更严格**：完整布局 → 跑道-only（任务轰炸点变化）→ 仅当 `map_obj` **完全没有布局**时才用唯一 info；**有布局但未学过（新模式）→ unknown**，绝不拿同 info 猜别的图/模式；多图同布局用 info 消歧，仍歧义→null。
- `Bind`：同组合同图 hits+1；同图老单字段升级为 pair；同图新布局/模式**追加条目**；同组合异图纠正。`Invalidate` 只删当前指纹对应条目，同图其他布局保留。`Count`=不同地图数，`EntryCount`=指纹套数。
- 实测：在飞对局出现 `air_south_eastern_city` 新布局（6 跑道偏移 + info gen14），旧 info 回退错选 `air_southeastern_cliffs`（−210 m）；v2 严格查找改为 unknown → feed valid:false（HUD 真实雷达/Missing），对局结束由回放标签学习新条目；之后同模式走完整布局、不再依赖 info。
- 验证：签名单测 23 项全 PASS（v1 迁移、同图 3 套布局、同图多模式、共享 runway 消歧、未知布局不猜、invalidate 保留同图其它模式、纠正）；OfflineMap 合成端到端 A/B/C 仍通过；selftest 923 PASS。测试目录 `WtHud.OfflineMap.exe` 改为新 **single-file 自包含**（67.6 MB，`2BAE825F…BDEBCA`），避免 apphost 误用旧 dll/运行时。

### 地形判定与非法 AGL 修复（post-rc.4）

- **负面雷达高度根因**：`spain` 与 `air_afghan` 等图共用 `map_info.grid_size=131144.1`；旧 `MapSignatureStore.Lookup` info 优先，13:10 对局把 spain 错载成 air_afghan（地形 ~2848 m），H=617 m 时 `terrainAgl=-2034 m`，HUD 显示负雷达高度并反复 PULL UP 告警/解除。
- **指纹判定修复**：`MapSignatures.cs` 改为 **完整机场+轰炸点布局 → 跑道-only 布局 → 唯一 info**；info 冲突不再覆盖（标 `ambiguous`，写入 `map-signatures.json`）；`runways` 表从 `airfields` 自动派生；`Invalidate()` 清除嫌疑绑定。已修复当前 `map-signatures.json`（`131144.1` 标 ambiguous；runways 11 条）。
- **非法数值自动重新判定**：`MapSession.ValidateSample` 拒绝 x/y 越界、非有限、地形超栅格范围、**AGL<0**、AGL>50000/高度异常等；自动模式违规时 feed `valid:false`、不输出负值、自动清除该指纹的嫌疑地图绑定并在下一轮重新判定（未知则等对局结束回放重新学习/手动选图）；手动选图违规只报 invalid。`TerrainStore` 读取 `minimum_m/maximum_m`。
- **HUD 防线**：`AglFeedReader.ParseSample` 拒收负/越界 terrainAgl（以及空 mapId、越界 elevation）；`EffectiveAglResolver` 不接受负/越界 radio/terrain（回退真实雷达/地形或 Missing）；`EffectiveRadioAltM` 与 `PullUpShouldAlert` 不放行负值。
- **验证**：selftest **923 PASS / 0 FAIL**（新增负 AGL 拒绝测试）；C# MapSignatureStore 单测 10/10（共享 info 下 spain/afghan/vietnam 均按跑道正确选图、碰撞安全、invalidate）；OfflineMap 端到端合成 8111 测试 A/B/C 通过（spain→valid AGL 1502.8 m；air_afghan H=500→negative AGL 被拒并清绑定→下一轮 unknown；H=30000→valid 27152.3 m）；`wt-hud-test` 新二进制已部署，OfflineMap 已重启（PID 33724）；运行中的 HUD 旧映像保留到下次启动（旧 HUD 收到 valid:false 也会回退真实雷达/Missing）。

### 默认值修订（post-rc.4）：低油量 / 下降率告警 / 光标洞 / 座舱隐藏

- 依据实机体验，把四个全局默认值改为：**`bingoFuelSeconds 180 → 60`**、**`sinkRateMs 40 → 200`**、**`cursorHoleHalfPx 16 → 8`**、**`hideInCockpit false → true`**。
- 代码：`HudConfig` 属性初始值更新（影响新安装/重置默认）；`HudControlBus.ApplyRevisedDefaults` 在加载/迁移旧 `hud-bus.json` 时更新这四项的 `default`；**值仍等于旧默认的未改用户自动采用新默认，已自定义的值保留**（实测：旧默认全部采用新值；`sink_rate_ms` 自定义 500 时保持 500、default 更新为 200）。
- 当前 `wt-hud-test\data`：四项的值与 `default` 均为新默认；`hud-config.json` 同步；旧 `hud-config` 里被改过的值不再回写覆盖 bus。
- 帮助/文档：`help-desc-default.json` / `help-desc.json`（下降率“默认 200”、BINGO 默认 60、光标洞默认 8 px、座舱隐藏默认开启）；README 配置表；FFR README 的 bingo 180→60；英文 README 的 default 40→200。
- 验证：`selftest` 922 PASS；迁移测试通过。**注意：已发布的 rc.4 Release 资产仍带旧默认值**（tag/资产未重切）；本改动进入后续构建/下一版。

# WtHud 1.0.0-rc.4（Pre-release，2026-12-23）

1.0.0 的第四个预发布版，在 rc.3 基础上汇总了 post-rc.3 的改动：**POI 方向指示器**（布局1/布局2/FFR-31MR/D）、**雪风 FFR-31MR/D 更名与样式调整**（POI 走主题 token、IAS/ALT 透明底、Mach/RALT、HDG、燃油表对称）、**可选离线地形伴生程序 OfflineMap + TerrainKit 首次向导 + 增量 MFD「地形地图」选择菜单**（指纹学习自动选图，修复“晚一局”）、**布局1 敌方机场/滚转指针+读数/RETURN 居中/经典字体基准**、**hudFps 与视角开关**，以及编辑器裸名显示、MCP 插件 rc.4。

- 版本：`1.0.0-rc.4`（tag `v1.0.0-rc.4`；Pre-release，不覆盖 stable 更新通道）。
- 主要新增：见 `RELEASE_NOTES_v1.0.0-rc.4.md`。
- npm：`@wthud/dsh-mcp@1.0.0-rc.4` **已发布到 npm**（`next` → rc.4，`latest` 仍为 rc.2；registry tarball SHA-256 与 Release 附件 tgz 一致 `99A15F08…3D2DE43`）；Release 附件仍保留 tgz 作离线兜底。
- 以下 post-rc.3 条目均为本版内容；rc.3 条目保留作历史。

### 补充：布局1 滚转刻度显示坡度数字（showReadout 0→1）

- 布局1 `bankScale.parameters` 的 `showReadout` 由 0 改为 **1**（官方 style + test `data` + `data/configs/styles/布局1`）：三角指针内显示坡度绝对值（如 `24`），下方显示正负号（`+` 正常 / `-` 倒飞）；字号/位置沿用旧 0.7.4 经典 `AddBankScale` 的比例（数值 `0.78×`，符号 `1.05×`，位于三角内部）。
- `EngineBankScaleFeature` 的 `value` / `sign` 单元原本就实现了，无需改代码；只是样式参数关着。此前只开 `showPointer` 时只有三角没有数字；现在两者都开。
- 验证：720 `est` 预览（bank=24°，`WT_PREVIEW_POI_BEARING=12`）`prims=104`，三角内可见 `24` 与 `+`：`wt8111-research/layout1-poi/poi-12-bankreadout.png`；HUD 已重启（layout1）。
### 修复：布局1 滚转刻度三角（bank pointer）不显示

- **原因**：不是代码渲染丢了，而是官方 `configs/styles/布局1/hud-modules.hudmodules` 里 `bankScale.parameters` 写着 `"showPointer": 0, "showReadout": 0`，把三角指针（以及倾角数字/正负号）关掉了；`EngineBankScaleFeature` 一直支持 `showPointer`。1.0 重写时沿用了 0；旧 0.7.4 的 `AddBankScale` 默认是 `showPointer=1`/`showReadout=1`，所以看起来像“三角不见了”。
- **修复**：布局1（官方 style + test 数据 `data` + `data/configs/styles/布局1`）把 `bankScale.showPointer` 改回 **1**；琥珀色三角指针随坡度沿弧线移动（预览 bank=24° 时在右上方 24° 处）。`showReadout` 仍为 0（不显示数字）；需要数字/正负号可再改 1。
- **验证**：720 `est` 预览 `WT_PREVIEW_POI_BEARING=12`：`prims=102`，三角指针可见（`wt8111-research/layout1-poi/poi-12-bankptr.png`）；其它姿态元素（俯仰梯/地平线/坡度弧/刻度/标签/FPM/AHRS EST）均正常；未改代码/遥测字段。HUD 已重启（layout1）。
### 修复：布局1 敌方机场（navEnemy）文字/告警框消失

- **原因**：1.0 引擎导航 `EngineNavigationFeature` 只保留了敌方机场的“行占位”（`EnemyLinePresent`，用于让下面的 navUnits 行距正确），**从未真正输出 `opt.NavEnemy` 文本**；旧版 `HudGeometry.AddNavEnemy` 的绘制只在 legacy 路径。布局1的 navFriendly/navUnits/edgeReturn 都迁移了，`navEnemy` 漏了；日志里 `enemy='AF! ↗ 85.8km'` 一直有值，但 HUD 不画。布局2的 target 导航不走这个 feature，不受影响。
- **修复**：`EngineNavigationFeature` 新增 `EnemyText` / `EnemyAirfieldAlert` / `WarnColor`，按旧经典 `AddNavEnemy` 输出：
  - 普通状态：琥珀色 `WarnColor` 左对齐文字（`0.55*px*NavScale` 字号、0.9 alpha），紧跟在 friendly 下一行（+1.55°），`moduleId/source=navEnemy`；
  - `EnemyAirfieldAlert` 告警：琥珀色闪烁（`NowTicks/300 % 2`）的居中文字 + `Box`（字号 `0.95×`、`lineWidth=0.045*px`，框宽/高沿用旧 `BoxWidthDeg` 公式），闪烁隐藏相位只保留行占位；
  - 无论是否显示敌方文字，都保留 1.55° 行距；`show_nav` 门控与旧逻辑一致（`showNav ? opt.NavEnemy : ""`）。
- **接线**：`HudProjectRenderer` 的 nav 分支传 `EnemyText`、`EnemyAirfieldAlert=opt.EnemyAirfieldAlert`、`WarnColor=opt.WarnColor`。
- **验证**：`selftest` 919 → **921 PASS**（新增：普通敌方机场文字在 friendly 下一行、左对齐、source=navEnemy、navUnits 行距；告警框+文字居中、闪烁隐藏相位不输出 enemy 单元）；720 `warnings` 预览 `prims=122`，右下出现 `AF! ↗ 9.8km` 琥珀色文字（`wt8111-research/layout1-poi/enemy-after.png`）；HUD 已重启（PID 42824，layout1）。无遥测字段/其它布局改动。
### 雪风 FFR-31MR/D：Mach / RALT 移到 IAS / ALT 内侧三角标旁

- 放弃“框下”方案：**Mach** `sci.speed.mach` `offsetX -26.9° → -18.0°`、`offsetY 1.0° → -0.79°`，放在 **IAS 内侧三角标（框右侧 ▶ 向左的那枚）右边紧邻**，与值框/指针同高；文字 bbox 约 x=327..376，三角标右沿 x≈318，间隙≈9px，彻底避开滚动数字（x≈270–310）与 POI 中心线。
- **RALT** `sci.alt.ralt` `offsetX 27.9° → 16.5°`、`offsetY 1.0° → -0.79°`，放在 **ALT 内侧三角标（框左侧 ▶ 向右的那枚）左边紧邻**，与值框/指针同高；`RALT 760` / `RALT --`，`fontScale 0.95`、Bold、accent 青蓝 `#E68FC6E8`、sinkrate 告警红；bbox 约 x=840..936，三角标左沿 x≈953，间隙≈17px。
- 预览：`ffr31-inline-poi-12.png`（POI 12°、`WT_PREVIEW_RALT=760`，`prims=893`）、裁切 `ffr31-inline-ias-crop.png` / `ffr31-inline-alt-crop.png` / `ffr31-inline-row.png`；`preview.png` 更新；67 static units；布局1/2 不受影响。

### 雪风 FFR-31MR/D：右侧燃油环表左移/上移，与左侧构型指示器对称

- `sci.fuel` 全部 12 个 units 的 placement 统一平移：中心 `(25.8125°, 16.5°)` → **`(23.45°, 15.6°)`**（Δx=-2.3625°、Δy=-0.9°，约 -37px / -14px @1280×720）；内部相对布局（外环 3.3° / 内环 2.2° / 背景 4.05° / 文字 / 黄色三角 / FUEL kg 标题）不变。
- 以 1280×720 预览实测：左侧 `sci.config` 构型指示器视觉包围盒 x=177..356、y=525..645，中心 **(266.5, 585)**；燃油表移位后 bbox x=949..1078、y=527..642，中心 **(1013.5, 584.5)** — 关于 x=640 镜像（目标 1013.5），垂直中心差 0.5px，达到对称。
- 预览 `ffr31-fuelalign-12.png`；`preview.png` 更新；`prims` 仍 892、66 static units；布局1/2 不受影响。

### 雪风 FFR-31MR/D：HDG 标签移到方向三角标正下方

- `sci.heading.caption` placement `offsetY` 从 `-12.0°` 改为 `-17.4°`（`offsetX=0`、`align=center` 不变），现在紧贴顶部半环航向的三角标（`sci.heading.marker`，offsetY -19.0°）下面一点，不再悬在屏幕中心；`hasHeading` 显隐规则不变（无航向/航迹时一起隐藏）。
- 预览 `ffr31-hdg-poi-12.png` / 裁切 `ffr31-hdg-crop.png` 确认间距（三角标下沿到 HDG 上沿约 0.8°，不碰刻度）；`preview.png` 更新；其余元素不动。

### 雪风 FFR-31MR/D：IAS 值框下方新增 Mach 读数

- `sci.speed` 新增 Text unit `sci.speed.mach`：`textExpression = "M " + fmt(mach, 2)` → `M 0.87`；placement `offsetX=-25.0°`、`offsetY=1.0°`（IAS 框正下方一点点，居中对齐）；`fontScale=0.95`、`fontWeight=Bold`；`colorExpression` 平时 `#E68FC6E8`（雪风 accent 青蓝），`show_alert_overspeed && alert_overspeed` 时红色 `#FFFF3B3B`。随 `sci.speed` 模块显隐（speed 关闭时一起隐藏）。
- 65 → **66 static units**；预览 `prims` 891 → **892**（POI 50° 时 893）；`wt8111-research/layout1-poi/ffr31-mach-poi-{12,0}.png` + 裁切 `ffr31-mach-crop.png`（确认 `M 0.87` 在 IAS 框正下方、不压框/刻度）；`preview.png` 更新。

### 雪风 FFR-31MR/D：IAS/ALT 值框去掉黑色底板（透明底）

- `FFR-31MR-D/hud-modules.hudmodules` 的 `sci.speed` / `sci.alt` 移除 `sci.speed.fill` / `sci.alt.fill`（原为 `#EE12161A` 的 `Box` 深色底板）；只保留 `frame` 描边、`value`、`pointer`、`accent`、`caption`。值框内直接透出场景背景（透明底），告警描边/数字仍照常。
- 预览 `prims` 893 → **891**（少 2 个 Box；50° POI 箭头时 892）；`wt8111-research/layout1-poi/ffr31-transparent-poi-{12,0,50}.png`；`configs/styles/FFR-31MR-D/preview.png` 更新。
- 计数：12 placements / 12 modules / 67 static units（原 67）；布局1/2 不受影响。

### 雪风布局改名 FFR-31MR/D + 加入 POI 方向指示器（颜色走雪风主题 token）

- **改名**：`FFR-41MR` → **`FFR-31MR/D`**（经核实该 HUD 对应 FFR-31MR/D，而非 FFR-41MR）。风格目录 `configs/styles/FFR-41MR/` → `configs/styles/FFR-31MR-D/`；`hud-layout` 的 `name=FFR-31MR/D`、`viewId=ffr-31mr`；编辑器官方项/新建项目/`--apply-style FFR-31MR-D`、README/文档/风格 README、封面（重新生成 `ffr-31mr-d-xuefeng-cover*.png/jpg`，旧 `ffr-41-*` 删除）同步改名。
  - **兼容旧数据**：`--apply-style FFR-41MR` 与编辑器旧 `style:FFR-41MR` 标签、旧项目 `viewId: ffr-41mr`、旧 MFD 行 `views:["ffr-41mr"]` 都按别名归一到 `FFR-31MR/D` / `ffr-31mr`（`MfdViewContext.Normalize`、`OfficialStyleApplier`、Workspace 均已处理；test data 的 `mfd-pages.json` 与风格副本里 `views` 已更新为新 id）。
- **雪风 POI**：`FFR-31MR-D/hud-modules.hudmodules` 新增 `poiIndicator` feature 模块（`halfHeightDeg=4.6`、`maxOffsetDeg=35.0`、`lineWidth=1.25`）；`hud-layout.hudlayout` 新增 placement（`group=middle`、`anchor=Center`、`offset 0,0`、`order=147`）→ 12 placements / 12 modules / 67 static units。
  - **颜色走雪风主题**：`FFR-31MR-D/hud-color.hudcolor` 的 `colors` 增加 `"poi": "accent"`（accent=#8FC6E8 青蓝；改 accent 时 POI 跟随）；`HudProjectRenderer` 新增 `poiColor = theme.Colors.ContainsKey("poi") ? ResolveColor("poi", theme) : warnColor`，`HudOptions.PoiColor` 传给 `EnginePoiIndicatorFeature`。布局1/2 主题未定义 `poi`，继续回退 `warn`（琥珀），行为不变。`EnginePoiIndicatorFeature` 默认色从青蓝改为 warn 琥珀（仅直接 new 的 fallback；真实渲染由主题决定）。
- **验证**：`selftest` 922 PASS；`WtHud.Editor.exe --apply-style FFR-31MR-D` 与旧别名 `FFR-41MR` 均成功（name=FFR-31MR/D、viewId=ffr-31mr、poi 模块+placement、`poi: accent`）；1280×720 预览 `prims=893`（12/12 模块）`wt8111-research/layout1-poi/ffr31-poi-{0,12,50,-20}.png`：POI 线采样 RGB≈(92,126,149)（accent 青蓝叠底），布局1 POI 同条件仍为琥珀 RGB≈(164,118,54)；`ffr-31mr-d-xuefeng-cover-1920.jpg` 新封面确认标题 FFR-31MR/D。
### 首次使用流程：TerrainKit 首次只转换全部地图（明确提醒、不在对局中自动转）+ 增量 MFD「地形地图」选择菜单

- **首次启动提醒转换（不再游戏内自动转）**：新增 `terrain_pool.py first-run` / `TerrainKit\first-run.cmd`（本机测试包 `wt-hud-test\terrain-kit\`）：
  - 首次运行打印醒目提醒：已转换 X / 目标 N（默认 `air` 全部 70 张，约 2.2 GB，4096），说明**对局中不会自动转换**；交互按 Enter 开始，`--yes` 非交互开始，`--skip`/n 跳过并写 `<pool>\first-run.json`（`status=skipped|prompted|running|done|failed`，下次启动仍提醒）。
  - 转换缺失地图（`batch.py --ids all --resume`）→ 合并可选 `fingerprint-pack.json`（只增不覆盖本地学习；当前预置 4 张已学图）→ 生成 `mfd-terrain.json` 并调用 `WtHud.exe mfdimport` 增量安装 MFD 菜单；种子 `hud-variables.json` 的 `terrain_map=auto`（已有选择不覆盖）。
  - `OfflineMapConfig.AutoConvert` 默认由 true 改为 **false**；`offline-map.json` 的 `autoConvert/converter` 仅保留为高级手动选项，首次流程不开启。对局中缺图只报 `not cached`（feed valid:false；HUD 用真实雷达/Missing），不会在游戏里开始转换。
- **增量 MFD 布局（随 TerrainKit 分发）**：`mfd-terrain.json` 是标准 `HudPageDocument`（官方根 ID，只追加，不改官方页）：
  - 顶层「地形地图」→ **选择地图**（Submenu）→ 二级子页「选择地图」：`自动识别（按已学指纹）` + 每张已转换地图的 Action 列表行（超过 10 行自动分页，实测 21 图 = 1/3 页）；顶层还有只读「当前选择」（显示 `terrain_map`）与「恢复自动识别」。
  - Action `terrain.set.<map>` 写入 `hud-variables.json` 的 `terrain_map`；`OfflineMap` 新增 `MfdSelection` 读取它：变量存在时作为手动选择（`source=mfd-menu`，立即绑定该图指纹）；`auto` 回指纹自动；`--map` 仍最高优先。Ctrl+Alt+M 同时写 `offline-map.json` 与 `terrain_map`，热键与菜单同步。
  - **MFD 合并修复**：`MfdDocumentService.BuildMerged` 原先只合并 controls/pages/items，**不合并 bindings/actions**，增量菜单的 Action/ReadOnly 行会丢；现追加合并 `bindings/actions`（按 key 只增不覆盖已有）与 `remarks`。
  - 新增 CLI `WtHud.exe mfdimport <mfd.json> [dataDir]`（调用 `MfdDocumentService.Import`，自动备份 `backup-mfd-*`）；`mfdpreview` 新增 `terrain` / `terrainselect` 视图用于 QA。
- **验证**：`selftest` 921 → **922 PASS**（新增：增量 MFD 合并后 binding/action 保留、Action 设置 `terrain_map=air_falklands`、只读「当前选择」反映新值）；`mfdpreview terrain` / `terrainselect` 渲染图确认两页（顶部 选择地图/当前选择/恢复自动识别；二级 1/3 页列表）；临时数据 `first-run` 非交互提示（exit 2、state=prompted）与 `--yes` 单图转换+MFD 安装通过；隔离 stub API 下 OfflineMap：`terrain_map=air_falklands` → `source=mfd-menu` valid、改 `auto` → `learned-signature` valid、缺图（air_pyrenees）→ `valid:false` 且不启动转换。真实数据 `first-run --yes` 完成：**69 / 70 张**（约 2.09 GiB；`arcade_phiphi_crater` 转换器拒绝 `render_mesh fallback failed: LandMesh texIndicesOfs is 0`，其余 69 张继续完成菜单安装；`first-run.json` = `partial`, `failedIds`）；真实 MFD 安装成功（42 页 / 70 条 action / 69 图，选择子页 7 页）；`mfdpreview terrain`、`terrainselect` 实图确认（`wt8111-research/layout1-poi/mfd-terrain-*.png`）；TerrainKit 本机包已带 **Python 运行时**（约 277 MB，含 NumPy/Pillow/zstandard），`first-run.cmd` 用随包 python 跑通（`--skip` 与单图转换+MFD 安装测试）。
- 文件：`MfdDocumentService.cs`、`Program.cs`（mfdimport/mfdpreview/self-test）、`Program.SelfTest.cs`、`tools/offline-map/{MapPooling.cs,MapSession.cs,MfdSelection.cs,Program.cs,README.md}`、`tools/terrain-pool/{terrain_pool.py,README.md,kit/*}`；TerrainKit 本机包 `wt-hud-test\terrain-kit`（converter/pyooz/catalog + 启动脚本 + 说明 + fingerprint-pack；不含 `.data`）。
### 修复：自动选图晚一局 → 全图雷达高度错（改用实时指纹学习；temp replay 不再用于选图）

- **根因（实测对局回放时间线确认）**：`%TEMP%\__temp<aces pid>.wrpl` 虽在开局创建，但头部 `levels/<map>.bin` 到**对局结束**才更新为刚打完的地图。旧实现直接拿它当“当前地图”，于是每个对局都用了**上一局的地图**：21:50–21:57 实际 air_kamchatka 却用 air_mysterious_valley、21:58–22:02 实际 air_vietnam 却用 air_kamchatka、22:03–22:08 实际 air_afghan 却用 air_vietnam、22:09–22:14 实际 air_grand_canyon 却用 air_afghan、22:16–22:21 实际 air_falklands 却用 air_grand_canyon → 所有图的 `terrainAgl`/雷达高度都错。**不是地形栅格或坐标映射错了**；air_afghan 的映射仍有效。
- **新自动选图**：用 8111 的 `/map_info.json`（map_min/max、grid_size/zero/steps、map_generation、hud_type）+ `/map_obj.json`（airfield 起终点、bombing_point 布局）生成指纹；`<terrain>\map-signatures.json` 保存 `指纹 → mapId`。
  - **学习**：对局结束时临时回放头变为刚结束的真实地图 id → 把本局观察到的指纹绑定到它（之后同图自动）；手动选图（`offline-map.json map` / Ctrl+Alt+M）也会立即绑定并写盘；`--map` 强制时不写盘。
  - **未知指纹**：feed 写 `valid:false`（`terrain-status.json` source=unknown；HUD 退回真实雷达或 Missing），**绝不再用上一局地图**。首次遇到某图：可按 Ctrl+Alt+M 立刻选当前图；或打完这局自动学会，下一局自动。
  - 临时回放现在**只**用于“对局结束后打标签学习”，不参与当前对局选图。新增 `src` ... 实际文件：`MapSignatures.cs`（`MapFingerprint`/`MapSignatureStore`）、`MapSession.cs`（选图/学习/转换/热键，从 Program.cs 拆出）；`Program.cs` 写 `terrain-status.json`、`--list` 显示已学指纹数/上一局结束地图；`--once` 同一套；`WTHUD_TEMP_REPLAY_FILE` 仅测试用。
- **验证**：隔离 stub API + 临时地形池实测：① 未知指纹 → `valid:false`、`mapId:""`、无错图；② 改 `offline-map.json map=air_falklands` → 自动绑定指纹、`valid:true`、写 signatures；③ 改回 auto → `source=learned-signature`、`valid:true`；④ 模拟对局结束（临时回放头 air_pyrenees → air_falklands）→ 日志 `learned map signature -> air_falklands`，随即自动加载 air_falklands、`valid:true`。测试产生的假指纹已从正式 `terrain` 清除（当前正式库 0 条，需真实对局重新学习）。`selftest`/WtHud 本体未改（919 PASS）。
- **注意**：之前 6 张图的指纹没有历史记录可迁移，第一次更新后每张图需要你按一次 Ctrl+Alt+M（立刻生效）或打完一局让它自动学；学会后自动。地图栅格/池/按需转换不变（21 张 / 648 MiB）。新 OfflineMap hash 199DAA0DD61B33046EB02F149E792C57606AD0E526E4A8E0BDF3BF93D6606F95。
### 地图池：多图离线地形池 + 自动选图 + 按需转换 + 手动兜底（A/B/D）

- **A 本地静态池**：`tools/terrain-pool/terrain_pool.py` 编排本机 wrpl-acmi converter（`batch.py --ids`），把 20 张现代空战图 `air_*` 转进 `<data>\terrain\maps\<id>`（4096；`air_africa_desert` 原生 2048），另加 `arcade_alps` → 测试机共 **21 张 / ~648 MiB**；`status`/`convert`/`detect` 三个命令、`pool.json` 索引、可 `--ids all|air|逗号列表`、`--resolution`；不把 `.data` 放仓库/发布包。
- **自动选图（关键）**：8111 `/map_info.json` 不提供地图 id；改从 War Thunder 战斗中的 `%TEMP%\__temp<aces pid>.wrpl` 头部 `levels/<id>.bin` 读取（与保存的 `.wrpl` 回放同一标记）。`WtHud.OfflineMap` 默认 `map=auto`，每 250ms 检查、换图自动重载栅格；**不再有多图报错，也不会拿单张/上一张图乱算**：无对局/未缓存/转换中写 `valid:false`，HUD 走真实雷达或 Missing。实测自动在 `air_afghan` → `air_ladoga` → `air_mysterious_valley` 间正确切换。
- **B 按需转换**：`data\offline-map.json` 的 `autoConvert/converter/converterArgs/converterTimeoutSec`；自动识别到未缓存地图时后台执行转换命令（占位符 `{map} {pool} {terrain} {data} {game}`），期间 feed `valid:false`，完成后自动加载。测试：删掉池里的 `air_afghan` 后重启，1 秒内自动重转并恢复 `mapId=air_afghan`、`valid:true`。不配转换器时只报 not cached，不乱转。
- **D 手动兜底**：`offline-map.json` `"map":"auto"` 或显式 id，运行中改文件即时生效（实测 `air_pyrenees` 手动覆盖 → 改回 auto 自动回到 `air_mysterious_valley`）；游戏内 **Ctrl+Alt+M** 循环 `auto → 缓存图（按 id）→ auto` 并写回配置（实测 `auto → air_afghan`）；`--map <id|auto>` / `WTHUD_TERRAIN_MAP` 固定进程地图并忽略配置/热键；`--list` 列出池与实时识别图。
- **文件**：新增 `tools/offline-map/MapPooling.cs`（`OfflineMapConfig`、`MapLocator`、`MapConverter`、`HotkeyWatcher`）；重写 `tools/offline-map/Program.cs`（`MapSession` 选图/加载/自动转换/热键、`TerrainPool`）；新增 `tools/terrain-pool/{terrain_pool.py,README.md,terrain-pool.example.json}`；`tools/offline-map/README.md` 更新 A/B/D 与配置；`selftest`/WtHud 本体/MCP 无变化（919 PASS / 41/41）。
- **验证与边界**：测试机 21 图池 `--list` 正常；自动选图、手动配置、热键、按需转换均已实测；`terrainMapId` 来自 `agl-feed.json` mapId；仍只有 `air_afghan` 用真实雷达高度校准过，其余 20 张沿用同一映射公式（待逐张校准）；转换器环境在本机 `wt-hud-test\tools\terrain-converter\`（AGPL 第三方，不进 WtHud 发布包）；`air_afghan.bak` 测试残留已清理。
### 性能：可调 HUD 刷新率 `hudFps` + 瞄准动画降频（90→60 Hz）

- **实测（`WtHud.exe overlay --perf`，布局1，3840×2160，F-35 战斗中）**：`build ≈ 7.4–7.7 ms`、`draw ≈ 0.6–0.7 ms`、`present ≈ 0.1–0.26 ms`、`loop ≈ 25–34 ms`、`fps ≈ 30–39`（含瞄准过渡 60 Hz）。**CPU 的 HUD 重建（build）是主要耗时**；D2D 绘制/提交本身很小（DWM 最终合成 GPU 开销不在这几个数里）。
- **新增 `hudFps`**（10–60，默认 30）：HUD 循环普通状态按此上限；`HudFrameBudget(cfg, aimAnimating)` 统一计算；瞄准布局 0.28 s 过渡动画从 90 Hz 降到至少 60 Hz（上限仍 90），减少按住右键/按 Z 时的重建与合成压力。设为 20–24 可把 build CPU 降到约 2/3–4/5；低于 60 不影响瞄准动画平滑（仍 60 Hz）。
- **MFD**：显示 → 显示参数 新增 `HUD 刷新率`（`row.hudFps`，步进 5 fps，10–60）；L10n 中英文；`mfd-catalog.json` 重新生成 234 entries；`HudConfig.HudFps` 默认 30，旧配置缺省即 30。
- **测试**：`selftest` 918 → **919 PASS**（hudFps 默认 30、20→1/20、aim 20→1/60、60→1/60、下限 10）；`mcp-smoke` 41/41；实机 perf 日志见 `wt-hud-test/data/wthud-overlay.log`（当前 overlay 以 `--perf` 运行）。
- 后续可选：若降到 20 fps 仍在 2K 掉帧，优先怀疑 DWM 全屏透明合成/GPU 或其它覆盖层；可再做 `hudRenderScale`（降低覆盖层内部分辨率）或裁剪覆盖层区域。
### 修复：布局1 RETURN（返回战区）文字错位

- **根因**：`EngineNavigationFeature.Text()` 把文本对齐硬编码为 `"left"`，忽略了调用方传入的 `align`；`edgeReturn` 的 `RETURN ↗` 按居中盒子排版（盒子中心 = HUD 中心），文字却从中心开始左对齐绘制，所以整体向右偏了约半个标签宽。
- **修复**：`Text()` 改用传入的 `align`；`RETURN` 文本现在 `align=center`，与居中盒子同一中心；navFriendly/navUnits 仍为 left 不变。影响布局1（及任何启用经典 `edgeReturn` 的经典布局）；布局2 的 target 导航不经过该 helper，不受影响。
- **验证**：`selftest` 917 → **918 PASS**（新增：`engine.nav.edge.text` align=center 且与 `edge.box` 同位置/同 Y）；720 `warnings` 预览 RETURN ↑ 居中在框内，截图 `wt8111-research/layout1-poi/return-after.png`；其余布局/字段不变。
### 布局2 同步：POI 方向指示器

- 把 `poiIndicator`（与布局1同一个 `EnginePoiIndicatorFeature`、同一组默认参数 `halfHeightDeg=5.5 / maxOffsetDeg=35 / lineWidth=1.3`）加入官方 `configs/styles/布局2` 与 test 数据 `configs/styles/布局2`：模块 32→**33**、placements 32→**33**，placement `middle.center` order 0 enabled；README 更新（“包含”列表 + 33/33）。
- 布局2 的 `uiScale: 0.65` 下按同一 HUD 度坐标缩放；竖线颜色同样用主题 `warnColor`（琥珀）；`WT_PREVIEW_POI_BEARING=12` 预览通过（project=33/33，竖线在中心右侧 12° 位置，线长/粗细随 uiScale 同比缩小），截图 `wt8111-research/layout1-poi/layout2-poi-12.png`。
- 不改布局2其它元素/动画/颜色；未新增遥测字段（仍 210/9 组）；`selftest` 917 PASS 不变；`mcp-smoke` 41/41 不变。
### 新增：布局1 POI 方向指示器（激活 POI 时显示的方位竖线）

- **新布局1模块 `poiIndicator`**（feature：`EnginePoiIndicatorFeature`）：POI 激活时在 HUD 中心区域画一条竖线，横向偏移 = POI 相对机头的方位角（度，+右 / -左）；**竖线在正中间 = 机头对准 POI**；没有 POI 时不显示。默认 `halfHeightDeg=5.5`（上下总长 11°）、`maxOffsetDeg=35`、`lineWidth=1.3`，可在布局1的 `hud-modules.hudmodules` 的 `poiIndicator.parameters` 调整；超出 ±35° 时贴边并在上方画一个小箭头指示方向；颜色暂用 `warnColor`（琥珀）以区别于绿色俯仰梯。
- **方位计算**：新增 `Program.PoiRelativeBearingDeg(selfX,selfY,poiX,poiY,heading,mapSpanX,mapSpanY)`；用 `/map_obj.json` 自机 x/y 与 `point_of_interest` x/y（x 东、y 南）乘以 `MapData.MapSizeM` 还原比例，`atan2(east, north) - heading` 归一化到 (-180,180]；`HudOptions.PoiRelBearingDeg` 每帧由主循环填充（无 POI/无自机/无航向为 null），与 `poiX/poiY/poiValid` 同源，不新增 8111 字段、不读敌方信息。
- **布局1风格**：`configs/styles/布局1/hud-modules.hudmodules` 加 `poiIndicator` 模块（18 个模块）、`hud-layout.hudlayout` 加 `poiIndicator` placement（middle.center，order 0，共 18 placements）；当前 `wt-hud-test/data` 布局1 同步；README 元素清单更新。`WT_PREVIEW_POI_BEARING=0|12|-18` 可在预览注入样例方位（默认无 → 不显示）。
- **测试**：`selftest` 915 → **917 PASS**（POI 北/东/南/西/航向相对方位/同点 null/非方形地图比例；指示器 0°居中、12°右移、50°钳制 35°+箭头、无 POI 隐藏）；720 预览 0/12/-18/50 通过（project=18/18）；`mcp-smoke` 41/41 不变；无新遥测字段（仍 210/9 组）。
### 新增：新版本游戏自定义视角开关 + 俯仰梯坡度耦合 auto 改视角判定

- **auto 坡度耦合改为按视角判定**：`RollCouplingFor(cfg, CurrentView)` 取代原来的“地图无其它飞机标记→全真”的模式判定。`auto` = 当前在**座舱或机头**视角 → 1.0（俯仰梯随坡度滚转），第三人称/导引头/吊舱 → 0.0；`on` 仍为全开、`off` 仍为全关；旧的手动系数配置仍兼容。每帧随视角切换立即生效（`cal.RollCoupling` 刷新）；启动/换视角/预览同源逻辑。`docs/est-mode.md`、README 已更新说明。
- **新配置开关（仿 `podViewEnabled` 的视角开关，全局）**：
  - `viewThirdEnabled` / `viewCockpitEnabled` / `viewNoseEnabled`（默认全开）：控制 WtHud 的 V 键视角循环、直键和自动回退是否包含第三人称/座舱/机头。全开时保持旧序列 第三人称 → 座舱 → 机头；关掉某个后 V 自动跳过；全关兜底保留第三人称；`JumpThird`/`ApplyPodTps` 等直键同样尊重第三人称开关。
  - `hideInThird`（默认关）：第三人称隐藏 HUD；`HidesHud` 新增第三人称分支，座舱/机头仍各看 `hideInCockpit`/`hideInNose`，吊舱/导引头始终隐藏。
  - MFD「显示 → 吊舱 / 导引头 / 视角」与「显示开关」子页新增对应行；`L10n` 中英文标签；`mfd-catalog.json` 重新生成（233 entries）；新行追加在显示页末尾以保持既有动态子页行号（layoutTune id 不变）。
  - 关闭/切换视图导致当前视角不再合法时 `Normalize` 会按允许序列切到下一允许视角并提示（优先回第三人称，第三人称也关掉时按顺序取可用的）。
- **测试**：`selftest` 910 → **915 PASS**（auto 耦合按视角；V 循环跳过座舱/机头/第三人称；全关兜底；第三人称直键禁用；`hideInThird`；旧序列兼容）；`mfd-catalog` 233 entries；`mfd tree`/官方 MFD 结构测试通过。
### 修复：布局1经典字体基准 + 瞄准布局全元素动画（不改 DPI）

- **字体（PULL UP 等）**：布局1 1.0 引擎图元把旧经典的 `0.72*px` 字号直接塞进 `fontScale`，而展示层基数是 `theme.FontSize × DPI 缩放`，导致 PULL UP / SINK RATE / STALL / REDUCE SPEED / 数据块 / 机场距离 / 带子数字等整体偏大 1/0.72≈1.39×，与旧版经典布局1不一致。现统一为**先按主题字号定基准（保留旧经典 0.72/0.55 等相对系数），再走 DPI 缩放**：`EngineStatusFeature` / `EngineAlertFeature` / `EngineLegacyTapeFeature` 的 `fontScale = fontPx/px`；`EngineDataBlockFeature = 0.72×DataBlockScale`；`EngineNavigationFeature` 同 `/px`；`EngineAttitudeFeature` 经典俯仰梯标签、`EngineBankScaleFeature` 弧刻度标签/读数/正负号改回经典比例；PULL UP/SINK RATE 文本现在与盒子/旧经典大小一致（4K 下 em ≈ 0.72×theme×DPI，即 34.5px 而非 48px）。覆盖层 DPI 逻辑保持原样（`dpiScale=1.000`）。
- **瞄准布局动画（Z / 右键）**：旧经典 `HudGeometry` 的 `aimOffsetDeg` / `aimDropDeg` / `aimRadiusDeg` / `aimCenterUpDeg` 在 1.0 引擎 features 中缺失，只有数据块与机场距离（nav）已有 `Blend`。现补齐：
  - 速度带/高度带：水平偏移 12° → 19°（平滑 blend）；
  - 航向带：上移 12.5° → 19.5°；
  - 俯仰梯 + 独立地平线：下压 0 → 5°（`aimDropDeg`），机头基准 `noseRef` 保持不动；
  - 滚转刻度：半径 8.6° → 17.2°，上移 0 → 0.5°；
  - STALL / REDUCE SPEED 告警盒跟随带子外移 12° → 19°；
  - 数据块 / 底部状态 / 通知 / 机场距离沿用已存在的 +2° 下移；FPM 与机头基准按旧经典保持不动。
  - 动画走既有 `opt.ZoomBlend` 0.28 s 平滑，不新增配置项；布局1模块 `parameters` 为空时用 `HudAnimationModuleCatalog` 默认值，和旧版一致。
- **测试**：`selftest` 907 → **910 PASS**（PULL UP/SINK RATE 字号 0.72 基准；tapes 12→19°；bank radius 8.6→17.2° + lift 0.5°）；预览 720/4K：est/aim/warnings 对比一致；实机 4K：`dpiScale=1.000`，PULL UP 字体与旧经典一致，Z 切换时 tapes/heading/ladder/bank/STALL 全部执行动画，`errors=0`。
- 截图：`wt8111-research/layout1-dpi/fix-est-4k.png`、`fix-aim-4k.png`（修复后实机）；`layout1-fixed/{est,aim,warnings}-1280.png`（预览）。
### 高度告警数据流收敛为单一“有效 AGL”变量（post-rc.3）

- **单一变量**：`TelemetrySnapshot.EffectiveAglM` + `AglSource`，每帧由 `EffectiveAglResolver` 解析：真实 `radio_altitude`（按 `radarAltUnit` 换算为米）优先 → 真实雷达消失后**保持最后雷达值 400 ms** → 离线模块 `terrainAgl` → Missing；换机型或无效帧重置保持，避免旧机高度泄漏与来源台阶抖动。
- **告警统一读取该变量**：`PULL UP` 读 `EffectiveAglM`，真实雷达与地形 AGL **同阈值**（`<1500 m`、`Vy < -10`、TTI）；`SINK RATE` 改为**下降率超过阈值即告警**（`Vy < -sinkThr`），取消 `AltM < 500` 高度门限；二者仍有 `!pullUpNow && sinkNow` 互斥与原有延迟/迟滞；日志增加 `agl`/`src`。
- **其余消费者**：雷达高度带、`radio_alt_value`、AOA 地面判断、记录 `Ralt` 通过 `EffectiveRadioAltM` 读同一有效变量；`agl` 字段优先读 `EffectiveAglM`（合成快照回退 radio→terrain），`aglSource` 取 `AglSource`；`radioAlt` 仍为真实原始值；`agl` 已是米（真实雷达按设置换算，`radio_alt_value` 再按显示单位换算一层）。
- **测试**：`selftest` 904 → **907 PASS**（新增：resolver 雷达优先/399→401 ms 保持边界/地形接管/换机型清零/无效帧；单一变量字段与 `EffectiveRadioAltM`；PULL UP 同阈值 + SINK RATE 高下降率无高度门限）；字段仍 **210 / 9 组**；`mcp-smoke` 41/41。
- 文档同步：`tools/offline-map/README.md`、`docs/telemetry-fields.md`、`expression-reference.md`、`expression-catalog.json`、guide、acceptance。

## Unreleased — 可选“离线地图模块”：地形 AGL 补齐雷达高度缺口

- **新可选模块** `tools/offline-map/WtHud.OfflineMap.exe`（不在 `WtHud.sln` / 本体包内）：独立进程读本机 8111 + 本地转换地形栅格（wrpl-acmi 转换器），每 250ms 原子写 `<data>\agl-feed.json`（`mapId/aircraft/x/y/heightM/terrainElevationM/terrainAglM/radioAltM`）；本体不含地形解码、游戏文件读取或转换器。
- **本体侧最小 feed 钩子**：`AglFeedReader`（2s 新鲜度，环境变量 `WTHUD_AGL_FEED` 可覆盖）；`TelemetrySnapshot.TerrainElevationM/TerrainAglM/TerrainMapId` + `WithTerrain`；新增字段 `terrainElevation` / `terrainAgl` / `agl` / `aglSource`（`map` 组 3→7 项；字段目录 206→**210** / 9 组，组名“地图、POI 与地形”）。
- **雷达高度缺口兜底**：`EffectiveRadioAltM` 真实 `radio_altitude` 优先、否则地形 `terrainAgl`；雷达高度带、`radio_alt_value`、PULL UP TTI、AOA 地面判断、记录 `Ralt` 使用有效 AGL；`radioAlt` 保持真实原始值；无模块/feed 过期时行为不变。
- **阿富汗 air_afghan 实测**：本机 `levels/air_afghan.bin` 单图转换 ~0.9s（4096² int16，32MB，bounds ±65536）；映射 `col=x·W−0.5,row=y·H−0.5`（无翻转、零基准偏移）。`mig_23ml`（有 radio_altitude）213 帧（含 667m AGL 俯冲）对比：地形 vs `H−radio_altitude` 均值≈0m、标准差≈1.8m、最大 10–12m；`f_16c_block_52_aesa`（无 radio_altitude）模块实时输出 terrainAgl 2–12m（低空/着陆）并由 `AglFeedReader` 正常读取。
- **fixture**：`full.terrain.json`（`terrainElevationM=1606.7`, `terrainAglM=3153.3`, `mapId=air_afghan`；样例，非实时）；`full` 带 radio_altitude 所以 `aglSource=radio`；`modern`/`default` 无地形样例 → Missing。`WtHud.exe preview` / MCP `eval_expression` 可读。
- **文档/测试**：新增 `tools/offline-map/README.md`；`docs/telemetry-fields.md` / `expression-reference.md` / `expression-catalog.json`（210 字段） / `mcp.md` / `guide.md` / fixtures README 更新；`selftest` 900 → **904 PASS**（terrain 字段、radio 优先/无地形 Missing、EffectiveRadioAltM 兜底、feed 解析）；`mcp-smoke` 39→**41/41 PASS**；实时验证：模块连续运行、feed 更新、`AglFeedReader` 读取最新值（age 0.24s，terrainAgl 10.4m，F-16C）。
- **限制**：仅 air_afghan 已实测坐标/基准；其他地图需逐图验证（`local_bounds` 不同/非方形/基准未知）；地形不含树冠/建筑/障碍物，是估算不是雷达高度计；`agl` 字段雷达优先值为原始值（`radio_alt_value` 仍按雷达单位设置换算）；地图选择目前手动/唯一缓存自动；转换器与 `.data` 不随包分发。

## Unreleased — 地图 POI 坐标字段：`poiX` / `poiY` / `poiValid`

- **新字段（工作台/表达式/字段对照表自动可见）**：`poiX`、`poiY`、`poiValid`，来自 `/map_obj.json` 的 `type=="point_of_interest"`（当前 POI / CCRP / GNSS 瞄准点）。分组新增 `map`「地图与 POI」（3 项）；字段目录 203 → **206 个变量名 / 9 组**。
  - `poiX` / `poiY`：0..1 归一化地图坐标（x 向东、y 向南，与自机/机场同一坐标系）；单位 `0..1`；无 POI 时 Missing；说明注明 8111 只给当前 POI、无高度。
  - `poiValid`：是否存在 `point_of_interest`；false 时 `poiX/poiY` Missing。
  - 识别只按 `type`，不按 `color`（POI 的 `color` 是红色 `#fa0C00`，与敌机/bombing_point 同系）；`bombing_point`、敌机等继续忽略。
- **解析/数据层**：新增 `WtHud.Core/Telemetry/PoiMarkers.cs`（`TryRead` / `TryParseMapObj` / `TryParseObject`）；`MapData.PointOfInterest` 白名单解析并随 `map_obj` 更新（空 body / 无 POI 时清空，避免旧 POI 残留）；`TelemetrySnapshot.PoiX/PoiY` + `WithPoi(...)`；`Program` 实时循环在 heading fallback 后把 `mapData.PointOfInterest` 附到快照；`WithHeading/WithNy/WithTas` 保留 POI。MCP `eval_expression` 与预览共用。
- **Fixture**：新增 `configs/telemetry-fixtures/full.poi.json`（2026-12-22 19:20 实机捕获的 `point_of_interest` 原始对象：`x=0.540877, y=0.5965`）；`full` 有样例 POI，`modern`/`default` 没有 → `poiValid=false`、`poiX/poiY=Missing`；新增 `configs/telemetry-fixtures/README.md`。`WtHud.exe preview` / MCP `render_preview` / `eval_expression` 都会读可选 `{fixture}.poi.json`。
- **工具/文档**：`get_catalog` 206 fields / 206 `fieldReference` / 9 `fieldGroups`；`get_guide §5` 增加 POI 字段/用法/限制；`docs/telemetry-fields.md`、`docs/expression-reference.md`、`docs/expression-catalog.json`、`docs/mcp.md` 同步；`scripts/mcp-smoke.py` 增 3 项（`fieldReference` 含 `poiX`、`eval_expression` full 有值 / modern Missing）→ **39/39 PASS**。
- **自测**：`selftest` 896 → **900 PASS**（4 项：`point_of_interest` 解析、红色 `bombing_point`/敌机不误判、`poiX/poiY/poiValid` 映射、无 POI 时 Missing/false）；实机 `MapData` 探针在试飞中读到 `PointOfInterest`（如 0.296772,0.261585）与 `Self`/`Airfields`。
- **限制**：8111 只暴露当前 POI；激活多个路径点/瞄准点不单独列出，切换 POI 到某路径点后坐标随之变化；无高度/z、无 id/名称；`poiX/poiY` 是归一化地图坐标，不是米（距离/方位换算可后续再加）。本次仅为字段暴露，不改现有布局；rc.3 发布包（203 字段）未重建，改动进入下一版。

# WtHud 1.0.0-rc.3（Pre-release，2026-12-20）

1.0.0 的第三个预发布版，在 rc.2 基础上包含：**工作台遥测字段全量暴露**（203 个变量名、8 组、字段对照表、full/modern fixture）、**MCP 表达式辅助**（`eval_expression` 试算 + `render_preview(fixture=...)` + `get_guide` 重写），以及 rc.2 以来合入的 **FFR 构型提示真机剪影重做 / 燃油环低续航告警 / 新建工程经典功能占位符与 MFD 完整种子 / FFR-31MR/D × 雪风封面**。下方 `Unreleased` 条目（自 rc.2 之后的条目）均包含在本预发布中；已有布局/样式不自动改动。

- 版本：`1.0.0-rc.3`（tag `v1.0.0-rc.3`；Pre-release，不覆盖 stable 更新通道）。
- 主要新增：见 `RELEASE_NOTES_v1.0.0-rc.3.md`。
- npm：`@wthud/dsh-mcp@1.0.0-rc.3` 已发布（`next` 标签；`latest` 仍 rc.2）；发布使用 browser 2FA（EOTP web auth）。

## rc.3 — MCP 表达式辅助：eval_expression、render_preview fixture、guide 重写

- 新工具 **`eval_expression`**（17 个工具）：`{expression, fixture?: "full"|"modern"|"default", variables?: {...}}`，用真实 `HudExpression` 编译器 + 真实 fixture 快照求值；支持 203 个新字段与点后缀、自动提供时钟/运行时默认量/常用显示变量、`variables` 覆盖（如 `gear_down:true`）；返回 `type/value/text/missing` 或 `compile/evaluate` 错误与位置；只读。
- `render_preview` 新增 `fixture`（默认 `full`；`modern` 验证 Missing；`default` 旧预览数值）；预览过程传 `WT_PREVIEW_FIXTURE` 并记录 `fixture` 到 `lastPreview`。`WtHud.exe preview` 的 fixture 查找新增运行时根目录与 `configs/telemetry-fixtures` 回退，draft 目录无需复制 fixture。
- `get_guide §5` 重写：203 字段/8 组/`.state`/`.indicators` 命名、原始输出/单位/Missing、常见写法、`eval_expression` 流程、`render_preview` fixture；`get_catalog.notes` 同步；`docs/mcp.md`、插件 README/DETAIL 更新为 17 工具。
- `TelemetryParser` 从 `WarThunderHud` 移到 `WtHud.Core`（同一 `WtHud.Telemetry` 命名空间），让 MCP 与运行时共用同一解析器；运行时/MCP 行为不变。
- `scripts/mcp-smoke.py` 新增 6 项：17 工具、guide 新章节、203 字段/8 组/`fieldReference`、`eval_expression` full/modern/坏后缀、`render_preview` 默认 full 与 modern；当前 **36/36 PASS**。
- 实测：`eval_expression("fmt(throttle1.state,0)+'%'", full)` → `96%`；`gMeterMax.indicators` full→`7.8`、modern→`Missing`；MCP 草稿用新字段渲染 `full` 显示 `THR 96% / GMAX 7.8 / SWEEP 35 / AMMO 510`，`modern` 缺省为 `0.0 / 空 / 0`，`default` 新字段 Missing。

## rc.3 — 工作台遥测字段全量暴露（分组 + 搜索 + 字段对照表 + fixture）

- **字段目录扩到 203 个变量名（原有 57 + 新增 146），8 个分组**：核心飞行 / 发动机 / 构型与告警灯 / G 表与传统仪表 / 操纵与配平 / 武器与告警灯 / 聚合与派生 / 状态与能力。全部来自 `/state` + `/indicators`，过滤 `army` 与 14 个地面载具专属字段；未知字段不进表。
- **命名**：旧名原样保留（兼容别名）；新字段统一来源后缀 `.state` / `.indicators`：`throttle1.state`、`oilTemp1.state`、`mach.state` / `mach.indicators`、`gear.state` / `gear.indicators`、`gMeterMax.indicators`、`wingSweep.indicators`、`ammo1.indicators`、`aileron.state` 等。重复概念同名成对。表达式词法支持一个点后缀（`mach.nope` 编译期报错）。
- **解析层**：`TelemetryParser` 额外保留原始数字/文本映射（`StateNumbers` / `IndicatorNumbers` / `IndicatorTexts`）；新增 `/state` 12 个发动机族×1..4、`/indicators` 78 个航空字段、原先只进快照/记录的舵面/配平/指令轴/弹量；聚合 `engineCount` / `throttleMax` / `rpmMax` / `thrustTotal`。比例量规范化（`gears/flaps/throttle/airbrake/flaps_indicator` 0..1→%；`speed` m/s→km/h），原始仪表量在目录中标注未换算。
- **工作台**（`WtHud.Editor`）：
  - 新标签页 **遥测字段**（引擎工作台菜单同入口）：按 8 组折叠、支持搜索/分组/来源筛选；主列表只显示变量名（不显示原始字段/单位）。
  - 每项 `ⓘ` / 右键 / “查所选字段” → **字段对照表**非模态弹窗（可搜索变量名/原始输出/单位/说明，带来源+分组筛选，自动定位所选变量，双击复制变量名）；工具栏另有无条件打开入口。
  - HUD 预览新增“数据样本”下拉：`full · 完整双源`（默认）/ `modern · 现代喷气` / `default · 保留旧预览数值`；`RefreshPreview` 传 `WT_PREVIEW_FIXTURE`，临时目录复制 `telemetry-fixtures`。
- **Fixture**：`configs/telemetry-fixtures/{full,modern}.{state,indicators}.json`（原始 8111 JSON；full 42 state + 97 indicators 键；modern 42 + 27 键，覆盖 Missing/`-1` 哨兵/字符串后掠翼）；`WtHud.exe preview` 通过 `WT_PREVIEW_FIXTURE` 使用同一 `TelemetryParser` 解析。
- **目录/文档**：`docs/expression-catalog.json` 扩为 203 字段（含 raw/unit/group/desc）；新增 `docs/telemetry-fields.md`；`docs/expression-reference.md` 补充点后缀与来源说明；MCP `get_catalog` 增加 `fieldGroups` 与 `fieldReference`。
- **自测**：新增 9 项（字段映射/比例换算/聚合/过滤/目录同步/点后缀/旧别名兼容），selftest 887 → **896 PASS**；现有布局/样式/预览默认值未改动。

## Unreleased — FFR 构型提示 v5.2 + 燃油环低续航告警

- `sci.config`（仍 21 units）：
  - `减速板` 标签/引线按绿线重画：标签移到左中下（右对齐，右缘 x≈215 / y≈623）；引线 `(-6.55,-0.05)→(-4.42,-0.05)→(-3.33,1.84)→(-0.18,1.86)`（水平→斜下→水平到中央减速板左下缘）。
  - 整个模块**上移+右移**：`offset (-21.0,+18.8)` → `(-20.0,+16.5)`；图标中心 `(320,624)` 与右侧燃油表中心 y=624 对齐（`sci.fuel` offsetY=16.5）；整组约 x≈170–356 / y≈551–674px，仍避开游戏自身文字（x≥372）/AHRS。
  - 起落架/襟翼标签与引线相对位置不变；三条引线互不交叉。三态颜色/闪烁不变。
- **`sci.fuel` 低续航（低于设置内燃料告警时间）告警**：
  - 触发：`alert_bingo`（`EnduranceSeconds >= 0 && EnduranceSeconds < bingoFuelSeconds`，默认 180s，可在设置中调整）且 `show_alert_bingo` 开启。
  - 视觉（按用户补充“只让蓝色内圈变色闪烁”收窄）：**仅内圈 `sci.fuel.inner`、内圈描边 `rim.inner`、时间数字 `time`** 由青变红 `#FFFF3B3B`，并以 2.5Hz 闪烁（`animationMode=blink`、`animationSpeed=2.5`、`animationMin=0.2`、`animationMax=1`、`animationGate=(show_alert_bingo && alert_bingo)`）；**白色外圈 `outer`、外描边 `rim.outer`、黄色指针 `marker`、`TIME` 标签、燃油总量大字、`FUEL kg` 标题全部保持原色不动**（已从告警中还原）。
  - 修复：FFR fuel 单元原本用 fixed `color` 覆盖了 `colorExpression`，已 pop `color` 让表达式生效；正常状态颜色与原来一致。
- 预览变体：`bingo` 现设 `EnduranceSeconds=110`（1:50）以便展示有效续航时间的红色告警（`prims=986`）；渲染告警图时用 `WT_PREVIEW_ENDURANCE=110` 保证续航有效。新增 `ffr-fuel-bingo.png` / `ffr-fuel-normal.png` / `ffr-fuel-bingo-blink-off.png` 验收图；闪烁 on 红像素 557 → off 0（仅内环/时间区域），外环不变。

## Unreleased — FFR 构型提示 v5.1：按绿线示意重排标签与引线

- 按用户在实机截图上的绿线示意重排（剪影/部件不动；21 units）：
  - `起落架` 文字移到左上（右对齐，右缘 x≈239 / y≈556）→ 水平线到 local x=-1.42 → 斜线指向鼻轮 `(-0.16,-1.62)`；
  - `襟翼` 文字移到左中（右缘 x≈207 / y≈596）→ 水平线到 x=-2.55 → 斜线指向左襟翼 `(-1.78,1.08)`；
  - `减速板` 文字左下（右缘 x≈210 / y≈667）→ 沿翼下缓升长线 `(-5.85,2.36)→(-3.75,2.36)→(-1.60,2.18)→(-0.10,1.90)` 指向中央减速板下缘。
- 三组标签/引线互不重叠、仍整体避开游戏自身文字与 AHRS；颜色/闪烁语义不变。预览与 test 目录同步。

## Unreleased — FFR 构型提示 v5：按真机参考图描摹剪影

- 按用户给的真机俯视图（旋转 180° 翻正）**直接提取机体外轮廓**：剔除翼下挂弹/翼尖导弹/挂架，只保留干净机体；轮廓 135 个采样点（长机头、座舱、后掠主翼、水平尾翼、双发尾喷口），映射到 6.2° 高 × 4.45° 宽的中性局部坐标；深色 `#E6090F16` 实心 + HUD 色 `#D8F8D6FC` 描边。
- 取消“结构必须一样”的执念：只保留三组简化部件（起落架 3 方框、中央减速板矩形、翼后缘两条襟翼带）；把参考图的武器/红鼻/黄色座舱涂装等一律不画（座舱用暗色面板+淡描边示意）。
- 部件位置重新贴合新剪影：前轮 `(0,-1.55)`（座舱处）、主轮 `(±0.46,+0.74)`（翼根）、减速板 `(0,+1.48)`、襟翼沿新翼后缘 x≈1.0–2.1 / y≈1.0–1.4。`offset (-21.0°, +18.8°)`；整组约 x≈190–340 / y≈579–676px，仍在左下并避开游戏自身文字。
- **引线彻底分离**（三条互不相交、标签右对齐左侧）：起落架 `(-0.65,0.42)→(-2.95,0.42)→(-2.95,-0.55)→标签`；襟翼 `(-2.10,1.19)→(-2.40,0.95)→标签`；减速板 `(-0.17,1.80)→(-2.90,1.80)→(-2.90,1.85)→标签`（走机翼后缘下方，不穿越尾翼/其它引线）。
- 21 units；三态/颜色/闪烁不变（收起 `#F8D6FCF4`、移动 `#FFFFD24A` + `....`、展开 `#FF5CFF8F`）；预览与 test 目录同步。

## Unreleased — FFR 构型提示 v4：按真机参考重绘轮廓，引线互不交叉

- 参考用户提供的真机俯视图（上下翻转后）重绘 `sci.config` 黑色剪影（31 units）：长尖机头、座舱、后掠主翼（翼根 y≈0.02..1.48，翼展 ±2.55）、**水平尾翼**（±0.44..1.56，y≈1.98..2.82）、双圆形喷口（带内环）、机身平滑收束；去掉武器/挂架与 AI 残余；继续不复制参考图文字/配色。
- 部件仍按参考图位置：起落架 3 方框（座舱 `(0,-2.00)`、翼根 `(±0.52,+0.48)`）、中央减速板矩形 `(0,+1.10)`、翼后缘襟翼条带（x 1.12..2.36）。
- **标签改到左侧并重排为自上而下 `起落架` / `襟翼` / `减速板`**（右对齐 x≈171–230px；y≈622 / 643 / 660），整体 x≈171–329 / y≈579–676px。
- **引线互不交叉**（各自独立通道）：起落架 `(-0.74,0.48)→(-3.00,0.48)→(-3.00,-0.40)→标签`；襟翼 `(-2.36,1.02)→(-2.55,0.90)→标签`；减速板 `(-0.19,1.55)→(-2.95,1.55)→(-2.95,1.95)→标签`（走翼下/翼外侧，不穿越其它引线或标签）。
- 颜色/三态/闪烁语义不变（收起 `#F8D6FCF4`、移动 `#FFFFD24A` + `… ....`、展开 `#FF5CFF8F`）；预览与 test 目录同步。

## Unreleased — FFR 构型提示 v3：修短尾翼、圆形喷口、标签移到左侧

- 机尾重做：双垂尾缩短为外倾细长尾翼（结束在 y≈2.56，不再长过喷口）；原锯齿尾口改为 **双圆形发动机喷口**（`Circle` 深色实心 + HUD 描边 + 内环，中心 ±0.285/2.64，半径 0.225）；机身尾部平滑收束。整体 31 units。
- **标签与引线镜像到机体左侧**（右对齐，x≈171–230px；`alignment=right`、`offsetX=-3.62°`），引线从减速板/左主轮/左襟翼引出；机体与标签整体 x≈171–338 / y≈579–675px（`offset (-22.0°, +18.8°)`），**避让游戏自身在屏幕中左下的文本提示**（“襟翼：着陆档位 / 引头：正在搜寻目标”，约 x≥371 design）；AHRS（x≈40–120）与速度带不重叠。
- 三态语义/颜色/闪烁不变（收起 HUD 色 `#F8D6FCF4`、移动黄 `#FFFFD24A` + `… ....` 2.5Hz、展开绿 `#FF5CFF8F`）；参考图只取黑色轮廓与部件位置。
- 预览 `ffr-cfg-crop.png`、`ffr-airfield-est/aim.png`、`ffr-cfg-*.png` 已刷新；test 目录同步；HUD 重启（11/11 errors=0）。

## Unreleased — FFR 构型提示按参考图重做轮廓与部件位置

- 按参考图重做 `sci.config`（27 units，placement `(-20.0°, +18.8°)`）：**黑色实心俯视战机剪影**（`#E6090F16` 填充 + FFR HUD 色 `#D8F8D6FC` 描边；机身、后掠双翼、双垂尾、双喷口、座舱、中线/发动机线）；替代原线框小图标。
- 部件按参考图位置/形状：
  - **起落架 = 3 个方框**（绿色方框位置）：前轮在座舱中线 `(0,-2.02)`；左右主轮在翼根两侧 `(±0.58,+0.06)`；尺寸 0.42×0.58 / 0.48×0.80；
  - **减速板 = 中央单个矩形**（黄色矩形位置）：`(0,+1.06)`，0.42×1.04；
  - **襟翼 = 左右翼后缘长条带**（灰色矩形位置）：x 1.02..2.72、y 0.66..1.10 的外侧条带，左右镜像。
- 连线/标签重排：三条引线从减速板右侧/右主轮/右襟翼连到右侧三行标签（x≈378px）；三态语义不变：收起=FFR HUD 同色 `#F8D6FCF4`、移动=黄 `#FFFFD24A` + `… ....` 2.5Hz 闪烁、展开=绿 `#FF5CFF8F` 常亮；状态变量不变（`gear_*/flaps_*/airbrake_*`）。只参考参考图的黑色轮廓与部件位置，不复制其 AI 文字/配色/水印。
- 预览 `ffr-cfg-crop.png`、`ffr-airfield-est/aim.png`、`ffr-cfg-gear/cfgtransit/all.png` 已刷新；部署 test 目录（11/11）。验证：projectvalidate（FFR 独立 21 条既有控制变量告警不变，sci.config 无新增错误）、preview est/aim/gear/cfgtransit/all 正常、闪烁 on/off、selftest 887/887。

## Unreleased — FFR 构型提示配色修正

- `sci.config` 收起（一般状态）颜色由蓝 `#FF4DA6FF` 改为 **与 FFR HUD 相同的 `#F8D6FCF4`**（FFR 主体 HUD 色）；轮廓描边改为 `#D8F8D6FC`；移动黄 `#FFFFD24A` / 展开绿 `#FF5CFF8F` 不变。预览与 README 同步。

## Unreleased — FFR 构型提示（抽象飞机轮廓 + 三态剪影）

- 新增 `sci.config` 模块 / placement：位于左下（1280×720 约 x 268–430 / y 575–665px，红框示意区域；`offset (-20.5°, +17.2°)`），不与 FFR 其它元素重叠（仅显示编队时隐藏）。
- 抽象飞机俯视轮廓：深色填充 `#7A091218` + 浅色描边 `#D8E6EEF8`（机身/机翼/左右尾翼/中线），中性不抢风格；22 units（8 轮廓填充/描边 + 2 减速板 + 2 襟翼 + 3 起落架 + 3 连线 + 3 标签）。
- 可动部分三态：
  - 收起：蓝 `#FF4DA6FF`；
  - 移动中：黄 `#FFFFD24A`，标签变为 `减速板 ....` / `起落架 ....` / `襟翼 ....`，以 2.5Hz 闪烁（`animationMode=blink, animationSpeed=2.5, animationMin=0.25, animationMax=1, animationGate=<state>_transit`）；剪影与连线黄色常亮；
  - 展开：绿 `#FF5CFF8F`，标签恢复 `减速板` / `起落架` / `襟翼`，停止闪烁。
  - 状态全部复用运行时变量：`airbrake_out/airbrake_transit`、`flaps_down/flaps_transit`、`gear_down/gear_transit`（取值沿用现有经典状态机；部分襟翼/减速板展开按 `*_down/*_out` 为绿）。
- 每个剪影用 2–3 段状态色折线连到右侧中文文本；连线/标签与剪影同色；文字 `Bold`、0.82×；状态色常亮/闪烁由 `colorExpression` + `animationGate` 实现，无需新引擎代码。
- 预览新增 `cfgtransit` 变体（三者同时移动）；`gear` 变体用于起落架移动中；`all` 三者展开；`est` 全部收起。截图：`ffr-airfield-est.png`（全蓝）、`ffr-cfg-crop.png`（特写）、`ffr-cfg-gear.png`、`ffr-cfg-cfgtransit.png`、`ffr-cfg-all.png`（新增/已刷新）；FFR `preview.png` 同步。
- 验证：`preview` est/aim/gear/cfgtransit/all 均 project=11/11 errors=0（预览输出无渲染错误；FFR 独立 `projectvalidate` 的 21 条均为已知 `show_alert_*`/`show_nav`/`show_edge` 控制变量告警，与本次无关）；移动态闪烁实测标签黄色像素 290（on）vs 34（off）；部署后 selftest 887/887；test HUD PID 35632（11 placements / 11 modules，errors=0）。

## Unreleased — 新建 HUD/MFD 布局：经典功能占位符（P1）

- **新 HUD 项目默认来源「功能占位符 · 经典全功能（推荐）」**：新增风格目录 `configs/styles/经典功能占位符`（17 个占位模块 / 42 个 units，`placements=17, modules=17, errors=0`）。覆盖布局1全部经典功能：heading / bankScale / speedTape / altTape / speedAlerts / pitchLadder / horizon / fpm / noseRef / dataBlock / bottomAlerts / edgeReturn / navFriendly / navEnemy / navUnits / formation / classic.formation；全部接真实遥测/表达式/控件（`speed_value`、`alt_value`、`alert_*`、`fpm_*`、`formation_*`、`nav_*` 等），不是假数据。
  - 视觉为**中性极简占位图形**：白/冷灰文字读数 + 细线/圆圈/十字/水平线；不复制经典布局装饰。源模块 id 统一 `ph.*`（如 `ph.heading`），`source=placeholder`，模块名「占位符 · …」、description 记录对应经典功能；17 个模块可在编辑器逐个替换。
  - 布局 `layout.bus` 与 `formation.only.keep` 已按 `ph.*` 重建（面板开关/仅显示编队等照常）；中性 `hud-color.hudcolor`、`hud-features.json`；`README.md` 列出功能映射；`preview.png` 已生成。
  - 编辑器「新建 HUD 项目」对话框：新增并默认选中 `功能占位符 · 经典全功能（推荐）`（仍可选当前副本/布局1/2/FFR/文件夹/空白）；`OnNewProject` 默认 base 改为 `style:经典功能占位符`。提示语更新。
  - **修复新建 1.0 风格工程路径**：`CreateProjectFromBase` 对 `isNew` 风格（占位符/布局1/布局2/FFR）改为**直接复制原生 `hud-*` 文件**，不再走旧 legacy bridge（后者会把自定义 units 压平成 Text/丢 `offset*Expression`/颜色等，已实测）；新项目仍然提取 `hud-project.json` 并继承当前 config/extras。
- **新建 MFD 默认经典 MFD 功能占位符**：`MfdDocumentService.NewScratch` 不再创建空白单页，而是复制官方完整功能文档（全部 pages/items/controls/bindings/actions/动态页元数据），仅替换为新的随机数字根 ID（旧 MFD 仍先归档 `backup-mfd-*`）；用户可自由重排页面/行/标题/可见性，功能入口不丢。编辑器「新建 MFD」提示与状态文案更新为「经典功能占位符」。
- 验证：selftest 887/887（MFD new 检查扩展为：新根 ID + pages/items 与官方完整文档一致且 >200 行）；占位符风格 `projectvalidate` errors=0；`preview` est 正常（prims=38, project=17/17）；`all` 变体告警文本/颜色正常。
- 说明：P1 仅新建默认与静态占位；尚未加入 P2 的编辑器“功能占位符”清单/覆盖检查/插入缺失与 P3 替换/同步；已有工程不会自动改动。

## Unreleased — DSH MCP 插件整理为 @wthud/dsh-mcp（npm 分发）

- `integrations/dsh/wthud-mcp` 从本地 `@local/wthud-mcp` 升级为可发布包 **`@wthud/dsh-mcp@1.0.0-rc.2`**：`license`、`repository`、`engines.dsh: ^0.3.0-rc.4`、`files` 白名单、README；`npm pack` 7 文件（约 104 KB）。
- `cordis.patch.yml` 去掉本机绝对路径：用 Loader `!!js` 自动解析 WtHud 根目录（`WTHUD_HOME` → `%USERPROFILE%\.wthud\home.txt` → `%LocalAppData%\Programs\WtHud` → `%ProgramFiles%\WtHud`），并按便携版（`data\`/`portable.flag`）或安装器版解析 `--data/--drafts/--styles/--runtime/--workspace`；MCP 程序仍由 WtHud 安装包提供（bundle 不内嵌约 100MB+ 运行时）。
- 本机 desktop profile 已从 `@local/wthud-mcp`（Junction）迁移为从 tgz 安装的 `@wthud/dsh-mcp@1.0.0-rc.2`，实测 `mcp__wthud__list_styles` 正常返回（stylesDir 指向 `wt-hud-test\data\configs\styles`）；本机开发用 `%USERPROFILE%\.wthud\home.txt` 指向 `wt-hud-test`。
- RC.2 发布材料新增 `wthud-dsh-mcp-1.0.0-rc.2.tgz`（随 `dist/release-v1.0.0-rc.2`）；`RELEASE_NOTES_v1.0.0-rc.2.md` 增补 DSH 插件章节与哈希；**已发布到 npm：`@wthud/dsh-mcp@1.0.0-rc.2`**（发布账号 acc2007 / `@wthud` org；`next` 与 `latest` 当前均指向 rc.2；注册表 tarball SHA-256 与 Release tgz 一致）。
- 不重建 WtHud 便携 zip/setup（哈希不变）；DSH 包独立附件发布。

## Unreleased — FFR AHRS 源标识移到左下角

- `hud-layout.hudlayout` 新增 `sourceLabel: { offsetX, offsetY }`（相对屏幕中心，度；默认 9 / 7.8，保持其它布局现状）；`HudProjectLayoutFile.SourceLabel` + `OfficialStyleApplier` 保留。
- FFR 布局设置 `offsetX=-37.5、offsetY=20.5` → `AHRS GAME/EST` 移到左下角（约 40px,660px）；`HudProjectRenderer` 源标识坐标读取该配置；yoff 仍参与。
- 预览 `ffr-airfield-est.png` 已更新；不打包。

## Unreleased — FFR 机场/边缘箭头半径翻倍

- `sci.airfield` 三个箭头（友军、敌军、EDGE）`distanceDeg` 6.5° → **13.0°**（r 加倍）；原点/倾斜/乘数/尺寸/闪烁等不变。
- 预览 `ffr-airfield-est.png`、`ffr-edge.png`、`ffr-airfield-aim.png` 已刷新；不打包。

﻿## Unreleased — FFR 机场环 -70°、敌军高频闪烁、地图边缘告警

- **FFR `sci.airfield` 倾斜**：`tiltX` 85° → **-70°**（负号；基准仍平行屏幕）；`tiltRollMultiplier=1.2` 保留，作为防止侧向箭头压扁的兜底（负倾斜下补偿公式通用）。
- **敌军机场告警闪烁**：`airfield_enemy_alert`（= `opt.EnemyAirfieldAlert`，`EnemyAirfieldAlertKm` 阈值内）为真时，敌军红色箭头（含其标签/发光）以 **5Hz 高频闪烁**（`animationMode=blink`、`animationSpeed=5`、`animationMin=0`、`animationMax=1`、`animationGate=airfield_enemy_alert`）；未告警常亮。新增 `animationGate` 语义：为假时不播放动画（保持原样显示），与 `animationCondition`（为假时隐藏）区分；`HudAnimate.Apply`、`HudUnitDocument` 校验、`DraftStore.KnownDataKeys` 已支持。
- **地图边缘告警（FFR）**：新增 `sci.airfield.edge` 白色 `PlaneArrow`，与机场箭头同一平面（`tiltX=-70°`、`tiltRollMultiplier=1.2`、原点 `(0°,+5.6°)`、`distanceDeg=6.5°`、同尺寸/缺口/描边发光）；方向 `edge_dir`（`90°-相对地图中心方位`，指向地图中心）；`visibleExpression="show_edge && edge_ok"` 仅告警时出现；`labelText="EDGE"`（字母、无数字）；**低频闪烁** `animationMode=blink, animationSpeed=1`。
  - `Program.UpdateNavigation` 新增 `opt.EdgeRelativeDeg`（告警且有航向时记录相对地图中心方位）；`edge_ok = opt.EdgeWarning && EdgeRelativeDeg.HasValue`。
- **运行时变量**：新增 `airfield_enemy_alert`、`edge_ok`、`edge_dir`（已登记 `HudRuntimeVariables`）。
- **预览**：`WT_PREVIEW_ENEMY_ALERT=1` 可模拟敌军告警；`WT_PREVIEW_ANIM_TIME` 固定动画时间（方便截帧）；`edge` 变体中点设为 180°（预览在下方显示 EDGE，避免预览方向与 FPM 重叠）；新截图 `ffr-airfield-est.png`、`ffr-enemy-alert.png`、`ffr-edge.png`。
- **验证**：selftest 887/887（新增 airfield alert/edge 变量断言、animationGate 高频/稳态测试）；不打包。

## Unreleased — PlaneArrow 新增「倾斜角乘数」侧向滚转补偿；FFR 机场环 tiltX=85°

- **`tiltRollMultiplier`（倾斜角乘数，默认 1.0，0..4）**：`PlaneArrow` 在倾斜平面上投影时，若箭头宽度/整体被压扁（平面接近侧视），沿箭头**朝向轴**滚转一定角度使箭头面重新张开：
  - 以箭头中心处前向/右向/法线经平面旋转后的屏幕投影计算投影面积 `area`（1=正对，0=压成线）；压扁度 `compression=1-|area|`；
  - 求使屏幕面积增大的最优滚转 `ψopt`（不翻面），限制 `|roll| ≤ tiltEffective × tiltRollMultiplier × compression`（tiltEffective = 平面法线与屏幕法线夹角）；
  - 仅倾斜轴有效（tiltZ 纯屏内旋转不触发）；`0` = 关闭补偿、严格贴在平面上。
- **FFR `sci.airfield`**：`tiltX` → **85°**，`tiltRollMultiplier=1.2`；两箭头仍共用原点 `(0°,+5.6°)`、`distanceDeg=6.5°`；85° 时环接近水平线，但箭头侧向时被滚转张开（selftest：85°、方向 0° 时补偿后屏幕面积 > 2× 未补偿）；友黄/敌红、无 SPAA、整数距离、show_nav 门控不变。
- 预设模板/legacy converter/bridge/validator/编辑器/DraftStore 均新增 `tiltRollMultiplier`；解析器/渲染见 `HudPresentationLayer.AddPlaneArrow`。
- 预览 mock 调整为友军 95°、敌军 260°（左右分开，贴近红环示意）；`ffr-airfield-est/aim.png`、`ffr-airfield-crop.png` 已更新。
- 验证：selftest 886/886（新增滚转补偿面积测试）；不打包。

## Unreleased — 机场方向指示平面倾角 10° → 5°

- FFR `sci.airfield` 共享倾斜平面 `tiltX` 从 10° 降为 **5°**（仅极轻微倾斜；其余不变）。
- 预览 `ffr-airfield-est.png` / `ffr-airfield-aim.png` 已刷新；不打包。

## Unreleased — 机场方向指示平面倾角 55° → 10°

- FFR `sci.airfield` 共享倾斜平面 `tiltX` 从 55° 降为 **10°**（只保留轻微倾斜；原点 (0°,+5.6°)、distanceDeg 6.5°、箭头尺寸/颜色/距离字不变）。
- 预览 `ffr-airfield-est.png` / `ffr-airfield-aim.png` 已刷新；不打包。

## Unreleased — 机场方向指示改用中心倾斜环（按示意图）

- FFR `sci.airfield` 两个箭头不再放左下，改为**共用原点 `(0°, +5.6°)`（屏幕中心偏下，围绕机体/中心）**、`tiltX=55°`、`distanceDeg=6.5°`；箭头在倾斜平面圆环上按机场相对方位定位（示意红色圆环即该平面在屏幕上的椭圆投影，中心约 y=+5.6°、rx≈6.5°、ry≈3.7°）。
- 友军黄 / 敌军红、无 SPAA、整数距离、show_nav 门控、箭头尺寸/尾部距离字等不变；README 同步。
- 预览：`ffr-airfield-est.png` / `ffr-airfield-aim.png` 已更新；不打包。

## Unreleased — 新预设图元「3D 平面箭头」+ FFR 机场方向指示

- **新 primitive `PlaneArrow`**（1.0 单位图元 + 编辑器预设「3D 平面箭头（光标形）」）：
  - 平面固定于 HUD（不随机体姿态旋转）；原点 = 单位 placement 偏移（`offsetXDeg/offsetYDeg`）；`tiltXDeg/tiltYDeg/tiltZDeg` 绕 HUD X/Y/Z 轴，按 **X→Y→Z** 顺序倾斜；虚拟透视距离 `perspectiveDeg`（默认 60°），透视投影使用 HUD FOV。
  - 方向：`directionExpression` 求值为角度 θ（0°=平面 +X 右，90°=+Y 上）；位置 = 原点 + `distanceDeg`·(cosθ, sinθ)；箭头指向 θ 方向；`inward=true` 时改为指向原点（θ+180°），位置不变。
  - 形状：细长光标/飞镖形（主三角 + 底部反向三角缺口）：`lengthDeg`、`widthDeg`、`notch`（缺口深度 0..0.95）；`filled`、`lineWidth`、`glow/glowWidth/glowAlpha/glowLayers`、颜色/`colorExpression`、`visibleExpression` 等。
  - **底部距离小字**：`labelExpression`（如 `airfield_enemy_dist_text`）画在箭头尾部外侧；`labelBackDeg`（沿尾方向外移，默认 0.35°）、`labelGapDeg`（屏幕下移）、`labelFontScale`；与箭头同色、粗体。
  - 接入：`HudUnitPrimitive.PlaneArrow`、`HudPresentationLayer.AddPlaneArrow`、`HudUnitDocument` 表达式校验（`directionExpression`/`labelExpression`）、`DraftStore.KnownDataKeys["PlaneArrow"]`、`HudLegacyModuleAdapter`/`HudLegacyProjectConverter`/`HudProjectBridge` 双向映射、`HudLayoutValidator`、编辑器形状下拉与参数面板、`HudCustomModuleTemplates` 预设。
- **FFR-31MR/D 机场方向指示**（`sci.airfield`，单位：friendly/enemy 两个 `PlaneArrow` + 标签）：
  - 友军黄色 `#FFFFD24A`、敌军红色 `#FFFF3B3B`；无 SPAA 指示；受 `show_nav` 控制。
  - 原点：友 `(-25°, +14°)`、敌 `(-15.5°, +14°)`；`tiltX=35°`、`tiltY=tiltZ=0`；`distanceDeg=2.8`；长 3.2° × 宽 1.05°、缺口 0.28、描边+发光（非填充），拉长光标形。
  - 数据：`Program.UpdateNavigation` 新增 `opt.AirfieldFriendlyDistM/RelDeg`、`opt.AirfieldEnemyDistM/RelDeg`（仅当有航向时给相对角）；`WithFlightVariables` 注入 `airfield_*_ok`、`airfield_*_dir`（`90 - rel`：0°=前→上，90°=右→右）、`airfield_*_dist_text`（整数：公制 `<1000m` 显示 `850m`，否则 `4km`/`10km`；英制 `NM` 取整）。
  - 预览 mock：友军 4200m/155°、敌军 9800m/45° → `4km`/`10km`；`WT_PREVIEW_NAV=0` 同时隐藏。
- **验证**：`ffr-airfield-est.png`、`ffr-airfield-aim.png`、`ffr-airfield-crop.png`；selftest 885/885（新增 PlaneArrow 投影/倾斜/向内/标签测试、airfield 变量测试、预设转换+桥往返测试）；mcp-smoke PASS；不打包。

## Unreleased — 续航系数移入 数值

- `row.endurance`（续航系数）从 显示 → 显示参数 移到 **数值 → 续航**（新二级页，单行）；显示参数剩 FOV、垂直偏移、俯仰梯偏移、光标洞 X/Y/半径。
- 数值入口：告警阈值、续航。
- `IsCurrentTree` 增加 `mfdp.values.endurance` 与「显示参数不含 endurance」判断；旧文档自动重建迁移（保留行对象/覆盖/动态页/自定义页，幂等）。
- test data 迁移为 40 页 / 223 项；备份 `backup-mfd-ia-20261218/before-endurance-move/`；预览 `mfd-ia-values.png` 待更新。
- 验证：selftest 880/880；mcp-smoke PASS；不打包。

## Unreleased — FFR-31MR/D（雪风）新增瞄准布局

- **瞄准时（右键瞄准 / Z，`aim_blend` 0→1）**：
  - **W + 滚转指示器（`sci.reticle` 的 W、地平线左右段）整体下移 7.5°**：placement `sci.reticle.aim.offset.y = +7.5`；W 中心从 y≈331 移到 ≈451，避开中央 FPM（≈385）与机头瞄准视野。
  - **俯仰梯左右半环分别向左右外移 4.0°**：`sci.pitch.left/right` 增加 `offsetXExpression = aim_blend * ∓4.0`（左 -4.0 / 右 +4.0），边缘抵到左右速度/高度环带；无瞄准时仍为 0。
  - 其余模块（航向环、速度/高度环、燃油环、FPM、编队 cues）在瞄准时保持原位。
- **运行时变量**：`aim_blend`（`opt.ZoomBlend` 平滑后的 0..1）、`layout_offset_ydg`（`cal.LayoutOffsetYDeg`）；已登记 `HudRuntimeVariables`。
- **yoff 修正（FFR）**：带 `offsetYExpression` 的 FFR 单元此前会丢掉模块 origin 的 `-LayoutOffsetY`；`sci.pitch` 的 Y 表达式改为 `ladder_offset_ydg - layout_offset_ydg`，`sci.fpm` 改为 `aoa - 1.8 + fpm_trim - layout_offset_ydg`（top `aoa - 2.5 ...`），使 W、环、俯仰梯、FPM 统一跟随 `yoff`；其它模块不受影响。
- **MFD**：`row.aimRmb` 视图标签改为 target + ffr-31mr（显示→显示开关的「右键瞄准」在 FFR 不再灰显）。
- **配置**：FFR 三处风格副本（`configs/styles/FFR-31MR-D`、test configs、data configs）与 `wt-hud-test/data` 同步更新；README 更新瞄准说明。
- **验证**：`ffr-aim-layout.png`（bank 24°）、`ffr-aim-layout-bank0.png`（bank 0°）；selftest 880/880（aim_blend/layout_offset_ydg 断言）；mcp-smoke PASS；不打包。

## Unreleased — 编队系统全部归入 功能→编队辅助（恢复旧编队页的分组结构）

- **功能 → 编队辅助** 现在是完整编队页（三级分组，和旧 `page.formationTune` 一样）：
  - 主页：角色、编队辅助、只显示编队、**队形 ▸**、完成保持、**僚机参数 ▸**、**长机参数 ▸**、完成带宽、脱离带宽。
  - **队形**：预设队形、槽位、间距、斜距、判定余量、侧位、侧向偏移、后距、上偏。
  - **僚机参数**：长机机型、呼号、站位判定、垂直引导、跟随 PID/融合/低通、转弯提前量、长机过载告警、速度前馈上下限（`fLeadFeed` 移到这里）。
  - **长机参数**：长机航向、全向跟随（`formationOmni`）、长机马赫、**转向辅助 ▸**。
  - **转向辅助**：转向按键（`turnKey` 从「键位→姿态与转向按键」移回）、目标 G、容差、转向广播（`turnBcast`）、目标坡度/状态/僚机坡度只读行。
- **数据链保持独立**：`dataLinkLeadId` / `dataLinkLeadState` 在功能→数据链；`dataLinkWings` 在功能→数据链状态；`row.formationOnly`、`leadIcon/fCallsign` 从显示页移回编队辅助（编队显示子页删除）。
- **显示（13 入口）**：去掉「编队显示」；显示开关去掉只显示编队；其余不变（单位制、姿态与校准、显示参数、显示效果、导航提示、地图翻转等仍在显示）。
- **数值（1 入口）**：只剩告警阈值（编队基础/编队翼机/编队长机与转向已全部并入功能→编队辅助）。
- **键位**：姿态与转向按键不再含转向按键（4 项：俯仰零点/坡度翻转/固连/重置）；转向按键在编队辅助→长机参数→转向辅助。
- **嵌套页面支持**：`MfdOfficialLayout` 的 `RowRef` 增加 `Sub` 菜单项；`Restructure` 与 `RebuildNewTree` 递归生成三级/四级页面（`mfdp.functions.formation.{shape,wing,lead,lead.turn}`），菜单行仅带 SubPageId，`MfdPageRenderer` 通过现有 SubPage 解析。迁移幂等；旧行 BindingKey/ControlId/LabelText/Views 保留。
- **test data**：再次自动迁移为 39 页（显示 13 / 数值 1 / 功能 5 / 记录 5 / 键位 5 入口）；编队辅助主页 9 行 + 队形 9 / 僚机 21 / 长机 3+转向辅助 7；旧文档备份 `backup-mfd-ia-20261218/before-formation-consolidation/`；重复运行 hash 不变；快捷页正常。
- **验证**：selftest 880/880（新增嵌套编队页断言 + 更新迁移/数量断言）；mcp-smoke PASS；预览 `mfd-ia-functions.png`；不打包。

## Unreleased — MFD 信息架构重排（显示相关项归入显示，数值只留数值）

- **显示（14 个二级入口）**：显示开关、姿态元素、航向·速度·高度、燃油·AOA、数据元素、导航与提示、告警显示、吊舱/导引头、**编队显示**、**单位制**、**姿态与校准**、**显示参数**、显示效果、面板与语言。
  - 显示开关：HUD 总开关、座舱/机头/地面隐藏、**地面隐藏速度/延迟**、插值平滑、**只显示编队**（原功能→编队辅助）、**右键瞄准**（原功能→其他功能）。
  - 航向·速度·高度：新增 **高度带雷达**（原显示开关）。
  - 燃油·AOA：新增 **AOA 指示器**（原数值→姿态与校准）。
  - 编队显示（新）：**长机机型、呼号**（原数值→编队翼机）。
  - 单位制（原数值→单位制）：速度单位、高度/距离单位、**雷达高度单位**（原数值→姿态与校准）。
  - 姿态与校准（原数值→姿态与校准）：俯仰零点、坡度耦合方式/系数、坡度方向、俯仰符号/重新检测、坡度修正、矢量修正。
  - 显示参数（原数值→显示参数）：FOV、垂直偏移、俯仰梯偏移、光标洞 X/Y/半径、续航系数。
  - 显示效果：构型调试块、玩家昵称、**调试：显示全部 HUD 元素**（原记录→诊断）。
  - 导航与提示：新增 **地图 Y 翻转**（原记录→诊断）。
- **数值（4 个入口，只留数值/调参）**：告警阈值、编队基础、编队翼机、编队长机与转向。
  - 编队翼机移出 长机机型/呼号（→显示）、长机节点 ID/当前长机（→功能→数据链）。
  - 编队长机与转向移出 僚机站位（只保留在功能→数据链状态，避免重复）。
- **功能（5 个入口）**：编队辅助（formation/fLeadFeed/formationOmni/turnBcast）、数据链（新增 长机节点 ID/当前长机）、数据链状态、配置传递、配置收件箱；移除空的「其他功能」。
- **记录（5 个入口）**：快照、飞行记录、机型、**记录设置**（记录飞行数据/记录保留条数，原诊断）、诊断（移出 recEnabled/recKeep/debugShowAll/mapFlip）。
- **自动迁移**：`MfdOfficialLayout.UpgradeNewTree` 对已迁移的六页文档做一次性 IA 重排：重建官方页（移动行、保留每行 BindingKey/ControlId/LabelText/视图标记等覆盖）、补回缺失行、保留动态页（快照/飞行记录/机型/配置收件箱）、保留快捷页与用户自建页；再次运行幂等（测试数据哈希不变）。旧扁平文档仍走 `Restructure` 直接生成新树。
- **test data**：`data/mfd-pages.json` 已迁移为 39 页/222 项（184 个唯一 row，无丢行；dataLinkWings 去重 1 条）；旧文件备份 `backup-mfd-ia-20261218/`；快捷页（row.show_hud/FPM/俯仰梯/FOV/失速迎角/高度带雷达//state 状态）迁移后仍解析正常。
- **验证**：selftest 878/878（更新树结构断言 + 新增 IA 迁移保留覆盖/自定义页/幂等测试）；mcp-smoke PASS；不打包。

## Unreleased — 编队模式改为按布局组织（共享核心提示 + 各布局原生编队 cues）

- **问题修复**：FFR 同时开「编队辅助 + 只显示编队」全空、只开编队辅助无变化。原因：`FormationOnly` 白名单在 FFR 只留 `formation`，而 `LegacyFormationGuidanceFeature` 在无 `Guide/LeadStatus` 时直接返回，`FormationHint/Notice` 也不画；只开编队辅助时 FFR 的 `sci.*` 不消费编队数据。
- **共享核心提示**：`LegacyFormationGuidanceFeature` 新增 `CoreOnly` 模式；`formation` feature 现在只画共享核心：L/R 转向、ACCEL/DECEL/HOLD、当前距离→目标距离、过 G/长机转向率警告、`FormationNotice/Hint/Link`、转向圆圈；无 Guide 时也会显示 hint/link；不再画长机/僚机大表、速度条、转向带等整块旧 overlay。
- **布局 profile**：`hud-layout.hudlayout` 新增 `formation: { core:{enabled}, only:{keep:[...]}, cues:{headingTarget} }`（`HudFormationConfig`，Editor `OfficialStyleApplier` 保留）。`FormationOnly` 改读当前布局 `only.keep`，不再用硬编码白名单；`formation` 与各布局 `*.formation` 模块自动保留。
  - 布局1 keep：formation、classic.formation、heading/speedTape/altTape/pitchLadder/horizon/bankScale/fpm/dataBlock、speedAlerts/bottomAlerts、nav*、noseRef。
  - 布局2 keep：formation、target.formation、heading/bankScale/pitchLadder、target.speedTape/altTape/gauges/dataTL/dataTR/w/nav/edge/alerts/notice。
  - FFR keep：formation、sci.formation、sci.heading/sci.speed/sci.alt/sci.pitch/sci.reticle/sci.fpm（燃油环隐藏）。
- **编队运行时变量**（`WithFlightVariables`）：`formation_active/only/has_guide`、`formation_target_heading(_ok)`、`formation_target_bank(_ok)`、`formation_target_speed_ok`、`formation_speed_target/current`、`formation_lead_status`、`formation_wing_status`；已登记 `HudRuntimeVariables`。
- **各布局原生编队 cues**：
  - 新增 units 模块：布局1 `classic.formation`、布局2 `target.formation`、FFR `sci.formation`（同模块 id 的 placement）；用表达式显示 `HDG 287°`、`TGT 550 KM/H`（随单位制）、`TGT BNK R/L 38°`、长机/僚机状态行；不依赖整块 overlay。
  - heading feature 原有 `TargetHeadingDeg` 保留/验证（目标航向三角）。
  - 偏移：布局1/2 放到航向带右侧/梯子旁避免重叠；FFR 新 cues 位于环内/下方（HDG 287° 顶中、TGT ... 速度环旁、TGT BNK 中心上方、LEAD/WING 底部）。
- **预览**：`formation` 变体（FormationOnly）三布局不再空白：布局1 109 prims、布局2 128、FFR 554；`WT_PREVIEW_FORMATION_FULL=1` 正常 HUD + 编队 cues：布局1 106→（带 guide/leadbank 108）、布局2 140→142、FFR 961→962；无 Guide 仅开 formation_only：布局1 101、目标 122、FFR 548（保留模块，不空白）。
- **验证**：selftest 877/877（新增 formation 共享状态测试）；mcp-smoke PASS（layout2 32/32）；预览图 FFR-31MR/D-formation_guide.png、ffr-formation_only.png、布局1-formation_guide.png、布局2-formation_guide.png；不打包。

## Unreleased — 统一三布局 HUD 功能/校准（姿态耦合、FPM、单位、雷达高度、编队引导、构型状态）

- **共享飞行变量**：`HudProjectRenderer.WithFlightVariables` 一次注入 `roll_coupling`、`bank_coupled`、`fpm_trim`、`fpm_aos_sign`、`ladder_offset_ydg`、`speed_value`、`tas_value`、`speed_unit_label`、`alt_value`、`alt_unit_label`、`radio_alt_value`、`alt_tape_value`；engine features 与 FFR/target 自定义 unit 共用同一计算结果。
- **滚转耦合**：FFR `sci.pitch`、`sci.reticle`（地平线）的 `rotationExpression` 从写死 `-bank` 改为 `-bank_coupled`（= bank × cal.RollCoupling）；`rollCoupleMode/RollCoupling` 现在三布局都生效。经典/目标 pitchLadder 原已用 `cal.RollCoupling`；target W/坡度盘仍为实际坡度基准（设计）。
- **FPM 校准**：FFR `sci.fpm` 偏移由写死 `aoa - 1.8` / `-aos` 改为 `aoa - 1.8 + fpm_trim` / `fpm_aos_sign * aos`（左右/顶部保留相对常量）；`fpmTrim` 三布局生效；`fpmAosSign`（配置内部项）对 FFR 生效；保留 FFR 默认 `-1.8` 基线。
- **俯仰方向反转**：确认 `AttitudeFusion.ForcedPitchSign` 统一乘到 `att.PitchDeg`，三布局（含 FFR 的 `pitch` 变量）共用；新增 selftest（融合负符号）+ `WithFlightVariables` 变量测试。`WtHud preview` 现也按配置应用 calibration。
- **俯仰梯偏移** `row.ladderOffset`：之前三布局全失效（只有旧 HudGeometry/legacy builder 读）；现接到 1.0：classic pitchLadder、target pitchLadder（`BaseCenterYDeg`）与 FFR `sci.pitch`（`offsetYExpression: ladder_offset_ydg`）都生效，±8° 夹取。
- **布局纵向偏移** `row.yoff`：FFR/target 自定义 unit 与 splash 现在也按 `cal.LayoutOffsetYDeg` 上移（features 原本已有）；target pitchLadder 在 `noseOffsetDeg` 存在时也叠加 yoff；三布局统一。
- **单位制**：FFR/target 自定义 unit 支持 `speedUnit`/`lengthUnit`：
  - target：速度带/三环 IAS 表 `speed_value`、IAS 标签 `speed_unit_label`、TAS `tas_value`、高度带 `alt_tape_value`、数据块 `alt_value`/`radio_alt_value`；IAS 表盘 max 在 kt 下按 1600/1.852 调整。
  - FFR：`sci.speed.tape/value` 用 `speed_value`、`sci.alt.tape/value` 用 `alt_value`；knots 时 RingTape `anglePerUnitDeg/tickStep/labelStep/max` 按 1.852 换算保持同物理刻度，imperial 时 alt ring 按 0.3048 换算；`sci.fpm` 等不变。
  - 布局1 classic 原已支持；三布局统一 `单位制`。
- **雷达高度**：target 高度带 `alt_tape_value` 在 `tapeRadarAltitude` 开且 `RadioAltM` 可用时切雷达高度（`radarAltUnit` 输入换算同时生效）；`tapeRadar`/`radarAltUnit` 标记为 classic+target，FFR 无雷达高度元素→灰显。
- **瞄准**：`aimRmb` 标记为 target 专属（布局1/FFR 无 aim offsets，元素差异）；其余布局灰显「当前布局未使用」，不再看似可改却无效。
- **编队辅助接进 1.0**：`HudProjectRenderer.BuildFeature` 新增 `formation` 分支，复用 `LegacyFormationGuidanceFeature`（Guide/LeadStatus/TurnAssist/FormationNotice/Hint/Link 等，中心偏移含 cal）；三布局 `hud-modules` 新增 `formation` feature 模块 + placement；`FormationAssist` 开即显示编队引导；`FormationOnly` 在 1.0 渲染循环中生效（只保留 formation 与告警/状态模块：classic speedAlerts/bottomAlerts、target alerts/notice/edge）；`fLeadFeed`/`formationOmni`/`turnBcast`/`fMapOnly`/`LeadMode` 等编队/数据链开关重新有可见效果。
- **布局1 构型状态回归**：classic `bottomAlerts` 的 `EngineStatusFeature` 恢复 `Gear*/Flaps*/Airbrake*/DeceleronAirbrake/TransitScale/TransitOffsetY` 等 props（之前重写时被设 false），起落架/襟翼/减速板稳定/过渡/配置调试块恢复；预览 `all`：布局1 100→113 prims（含 STB/FLAPS/AIRBRAKE/BINGO/AOA/PULLUP/RETURN 等）。
- **预览**：`WtHud preview` 现按配置应用 `SpeedUnit/LengthUnit/FpmTrimDeg/FpmAosSign/LadderOffsetYDeg/FormationAssist/FormationOnly/RollCoupling/LayoutOffsetYDeg/TapeRadarAltitude`，便于三布局矩阵验证。
- **验证**：selftest 876/876（新增 shared flight vars + fusion pitch sign 测试）；预览矩阵：roll on/off、fpmTrim=5、ladder=2、yoff=4、units=1/1 在三布局 hash 均变化；target radar on/off 变化；formation 变体三布局各 6 prims、`formationOnly` 只剩编队+告警；布局1 `all` 113 prims 恢复 status；FFR units 1008 prims；仍不打包。

## Unreleased — MFD 清理：编队辅助改名 / 撤掉无用旧设置 / 视图专属行扩展

- **改名**：「功能 → 自动编队辅助」→「编队辅助」（菜单/子页标题/文档一致）。
- **撤掉无用/过时项**（1.0 项目渲染路径不消费者）：
  - `数值 → 经典校准（布局1）` 整页（原「布局微调」16 行）：1.0 布局调参应在编辑器/工程文件里；这些旧 `cfg.Layout.*` 偏移/缩放只服务旧 classic 引擎。相关 `cfg.Layout` 字段仍保留为旧配置兼容读取（默认值不变），但不再作为 MFD 设置暴露。（其中 `hdgOffY/hdgScale/trOffY/trScale/fmOffY/fmScale` 6 行在当前 classic BuildFeature 中也已无消费者。）
  - `功能 → 引擎` 整页（旧的 6 个 `row.engine*` feature 开关 + state/file 只读）：1.0 项目走 `HudProjectRenderer`，不再读 `HudFeatureFile` 开关；仅旧非项目旧引擎路径使用。
  - `功能 → 高级自定义（旧）` 整页（`customEditor`/`customProfile`）：旧 0.6 自定义编辑器入口，1.0 工程请用 WtHud.Editor。
  - 共享控件 `show_formation`、`show_custom`：三套布局均无 role/binding/表达式消费者，从官方控制集移除（31→29 控件、31→29 role）。
- **视图专属扩展**（非当前布局灰显「当前布局未使用」，快捷页同样）：
  - `row.tapeRadar`（高度带雷达，`显示→显示开关`）→ classic 专属；
  - `row.configDebug`（配置调试，`显示→显示效果`）→ classic 专属；
  - `row.playerName`（玩家名，`显示→显示效果`）→ target（布局2 击落播报）专属。
- 树规模：41→38 文档页；数值 8→7 个二级入口；功能 8→6 个二级入口。`MfdOfficialLayout.UpgradeNewTree` 对已迁移到六页树的文档做幂等清理（删旧子页/菜单入口/旧共享控件行、改名、补 Views），不升 MFD ID、无 backup-mfd；`Restructure` 对新旧文档同样生效；`MfdOfficialControls` 29 行。
- 验证：selftest 874/874；test data 升级后 38 页、数值 7 入口、功能 6 入口（编队辅助…）、无 classic/engine/custom 页、无 show_formation/custom 行；`row.tapeRadar/configDebug=classic`、`row.playerName=target`；MFD 实拍更新：`mfd-v2-menu.png`、`mfd-v2-quick.png`（7 项，高度带雷达灰显）、`mfd-v2-values.png`、`mfd-v2-functions.png`；仍不打包。

## Unreleased — MFD 1.0 页面重构（快捷/显示/数值/功能/记录/键位 + 二级入口 + hud-quick.json）

- **顶层 6 页**：快捷 → 显示 → 数值 → 功能 → 记录 → 键位（首屏第一行=快捷页）；每页均为二级入口菜单，不再把所有开关挤在一起。旧扁平官方页（显示/编队/数据链/相机/告警/按键/面板/机型/快照/飞行记录/诊断/引擎/HUD 元素）自动迁移到新树；旧文档迁移不升 MFD ID、不产生 `backup-mfd-*`。
- **显示**：显示开关（HUD 总开关+座舱/机头/地面隐藏+插值+雷达高度显示）、姿态元素、航向/速度/高度、燃油/AOA、数据元素、导航与提示、告警显示、吊舱/导引头（`podViewEnabled`/`podViewCount`/`seekerViewEnabled`）、显示效果、面板与语言 = 10 个二级入口（共 50 行）。
- **数值**：单位制、显示参数（FOV/偏移/光标孔/地面隐藏速度/延迟/续航）、告警阈值（10 项）、姿态与校准、编队基础/编队翼机/编队长机与转向、经典校准（布局1 专属，16 行；其他布局灰显「当前布局未使用」）。
- **功能**：自动编队辅助（formation/formationOnly/fLeadFeed/formationOmni/turnBcast）、数据链（dataLinkOn/fMapOnly/dataLinkPeer/PeerNow/Id）、数据链状态、配置传递（cfgBroadcast/Export/Import）、配置收件箱（动态 Builder）、引擎（旧 8 行）、高级自定义（旧）、其他功能（aimRmb）。
- **记录**：快照（原 page.snapshots 特殊页）、飞行记录（page.flightlog 特殊页）、机型（airframe 动态 Builder）、诊断（原 15 行 + source 只读，共 16 行）。
- **键位**：显示与界面按键、功能按键、姿态与转向按键（相机 4 键 + turnKey）、键位工具、面板按键（realisticKeys）。
- **快捷页**：新 `hud-quick.json`（本机、不随官方风格/项目导出），保存 `{schemaVersion, items:[{key,label}]}`；引用行 `LabelKey`（不复制状态），支持 Toggle/Number/Enum/Text/ReadOnly（查看）/Action/Submenu 等克隆；快捷页始终存在，空时显示引导行；顺序按文件；引用的行失效自动跳过。编辑器 MFD 页新增「快捷页…」按钮：勾选所有官方二级页行、右侧已选列表可上移/下移/移除并保存到 `data\hud-quick.json`；`MfdPageRenderer.GetStamp` 纳入 `hud-quick.json` 与布局文件。
- **视图专属灰显**：`HudProjectLayoutFile.viewId`（`classic`/`target`/`ffr-31mr`）+ `HudPageItemRecord.views` + `MfdViewContext`；`MfdItem.WithDisabled` 门控，非当前视图的行保留显示但灰显并显示「当前布局未使用」（快捷页同样生效）；当前「经典校准（布局1）」16 行为 classic 专属。
- **迁移/引擎**：`MfdOfficialLayout.Restructure` 声明式重建；`MfdPageRenderer.LoadDocument` 先补齐旧 partial 文档缺失页再迁移；`ResolveItems` 支持纯 Submenu 入口行（label+subPageId，无需绑定 delegate）、视图门控；`MfdPage.WithItems` 保留非空 Key（修复旧 built 页 Key 为空）；`MfdDocumentService.Analyze` 先迁移旧版 incoming 文档；`EnsureOfficialControlsPage` 在新树幂等 no-op。
- **验证**：selftest 874/874（新增 6 页顺序/31 共享控件位置/二级入口全部解析非空/快捷页顺序与共享总线/只读/视图专属灰显/classic 启用测试）；MFD 实拍 `mfd-v2-menu.png`、`mfd-v2-quick.png`、`mfd-v2-display.png`、`mfd-v2-values.png`、`mfd-v2-functions.png`、`mfd-v2-records.png`、`mfd-v2-keys.png`；test data 迁移后 41 页、ID 仍官方根；仍不打包。

## Unreleased — 三布局共享控制布局（官方 HUD 元素页 / role 绑定 / 布局1 重写 1.0）

- **共享控制布局**：新增 `configs/control/official-control-layout.json`（`OfficialControlLayout`）：唯一官方控制集 + 语义 role 表；`hud-bus.json` 启动/迁移时自动合并官方控件（`show_hud` 总开关、`show_fpm`、`show_pitch_ladder`、`show_horizon`、`show_heading`、`show_speed`、`show_alt`、`show_fuel`、`show_aoa`、`show_bank_scale`、`show_w`、`show_data_block`＋`show_g/mach/tas/accel/vy`、`show_nose_ref`、`show_nav`、`show_edge`、`show_notice`、`show_splash`、`show_formation`、`show_custom`、7 个 `show_alert_*`），保留既有用户值并从旧 feature 控件（`feature_heading`/`tapes`/`dataBlock`/`bankScale`/`navigation`/`formation`/`alerts`/`splash_enabled`）播种默认值。
- **总开关**：使用官方 `showHud` → 控制 `show_hud`（默认开）；替代旧的 `hud_master`/未接线的 `hud_visible`。`Program` 实时/预览在最外层按 `show_hud` 清空 prims，三个布局全部隐藏；官方 `row.showHud`、`row.ladder`、`row.fpm`、`row.splashEnabled` 改绑 `show_hud`/`show_pitch_ladder`/`show_fpm`/`show_splash` 总线控件（旧 delegate 行自动迁移，不升 MFD ID）。
- **官方 MFD 页面**：新增官方共享页 `page.elements`「HUD 元素」4 页/31 行（每行 `ControlId` 绑共享控件）；`MfdOfficialControls.EnsureOfficialControlsPage` 在官方基线与旧文档加载时幂等补齐；FFR 的自定义页 `ffr-31mr` 及 `hud_master`/`ffr_fuel_show`/`ffr_heading_show` 已移除/合并；未在当前布局使用的开关只改总线值，不影响显示。`HudControlBus.SyncFromConfig` 不再用旧 `HudConfig` 工作副本覆盖官方共享控件（MFD SAVE 不丢总线开关）；`BuildConfig` 将 `show_hud/show_fpm/show_pitch_ladder/show_splash` 生效值投影回 legacy 字段。
- **角色绑定**：`HudLayoutBusBinding` 新增 `Role`；`HudControlBus.ResolveBindingControl` 把 role 解析到官方控件；校验未知 role；`BusHidden` 按 role 生效值隐藏模块/unit。布局 bus 删去重复的 controls/parents/remarks，只留 `bindings`。
- **布局2**：全部元素映射到 role（feature: fpm/pitchLadder/heading/bankScale；target units: speedTape/altTape/gauges.aoa/ias/fuel、w、dataTL/dataTR/accel/vy/is/b、nav/edge/notice/splash、alerts 分项）；预览矩阵：baseline 134 / 总开关 0 / FPM 130 / 梯 120 / 航向 126 / 速度 98 / 高度 124 / 燃油 116 / 坡度 125 / 数据块 121。
- **FFR-31MR/D**：全部改用官方共享控件 role（master/fpm/pitch_ladder/horizon/heading/speed/alt/fuel/w）；告警色 `colorExpression` 加 `show_alert_*` 与门；移除自有控件与页；预览（无 endurance）baseline 861 / 总开关 0 / FPM 849 / 梯 797 / 航向 761 / 速度 677 / 高度 677 / 燃油等 role 正常；带 `WT_PREVIEW_ENDURANCE=368` 仍为 955 基线。
- **布局1 重写为 1.0**：原 0.7.4 经典布局经转换器落成 1.0 工程三件套（15 feature 模块/15 placements，默认经典绿；旧文件与紫/黄旧预览归档 `archive/legacy/布局1-0.7.4/`）；`HudProjectRenderer.BuildFeature` 补齐 classic `speedTape/altTape`（EngineLegacyTapeFeature 一次成对）、`dataBlock`、`speedAlerts`、`bottomAlerts`、`horizon`、`noseRef`（并回 pitchLadder 内）、`navFriendly/navEnemy/navUnits/edgeReturn`（EngineNavigationFeature 一次成组）及 classic 模式 pitchLadder/bankScale（无 pointer/readout 调参）；role 绑定 master/fpm/pitch_ladder/horizon/heading/bank_scale/nose_ref/data_block/speed/alt/nav/edge；告警按 `show_alert_*` 在渲染内分项门控。预览 100 prims，与旧版 104 prims 视觉对齐（仅预览缺 `AFI ↑` 一条运行时导航文本；银行刻度/梯形/数据块/告警/导航/文案位置一致）；矩阵：总开关 0 / FPM 96 / 梯 78 / 地平线 98 / 鼻基准 98 / 航向 89 / 坡度 83 / 速度 83 / 高度 83 / 数据块 90 / 导航 99。
- **编辑器**：官方风格切换里 `布局1` 变为单个 1.0 选项；`OfficialStyleApplier` 按新布局处理；旧 `布局1:绿/紫/黄` spec 兼容映射到新 1.0 布局。
- 验证：selftest 868/868（新增官方控制集/role/官方元素页/总线权威保存/显示页改绑测试）；三视图预览矩阵；mcp-smoke 待跑；不打包发布。

## Unreleased — 控制转接层（hud-bus）/ 数字 MFD ID / 通用合并 / FFR 总线页

- **设备号 + MFD ID**：`DeviceId` 8 位纯数字，安装/便携首次运行写入 `%LocalAppData%\WtHud\device.id`，存在即复用、无修改入口、不随项目/导出/备份走；仅缺失/无效时重发。`MfdId`：官方段 `000000000000.00000000`；用户段 `<12位随机>.<8位设备号>`，`-` 连接；只追加（非增量）或新建根；12 位随机与本机已知 ID 查重；判断只看段数+前缀（短前缀=通用合并、相等=增量合并、其余=替换）。
- **非增量判定**：只算已有控制键行为改变（控制定义 Type/Default/Parent/Scope 修改或删除、已有页面项改 ControlId/BindingKey）；纯新增页面/项/控件、备注/标签/顺序/纯展示性隐藏/覆盖不升 ID；布局 bus 绑定与 MFD ID 无关。非增量保存自动追加段并把旧 ID 文档归档 `backup-mfd-*`。
- **hud-bus.json**：新唯一权威；旧 `hud-config.json` + `hud-features.json` 首次自动迁移（备份到 `backup-migrate-*`，旧文件不再读写；1.0.0 不保留双写）。自动展开旧标量配置为扁平控件（`show_fpm`、`show_pitch_ladder`、`show_horizon`、`layout_*` 等），旧 features 为同名控制（与只读字段冲突的 `heading`→`feature_heading`）。`HudConfig.Load/Save`、`HudFeatureFile.Load/Save` 改走总线（`BuildConfig`/`SyncFromConfig`/`BuildFeatures`/`SyncFeatures`）。`hud-bus-remarks.json` 全局备注表；项目导出经 layout.bus.remarks 携带并合并，页面项 label 可覆盖；备注可在编辑器「备注…」改。
- **布局 bus**：`hud-layout.hudlayout` 新增 `bus`：`controls`（作用域/默认/父级/备注）、`bindings`（`layout` / `module:<id>` / `unit:<prefix>`）、`parents`、`remarks`、`mfdPages`；随布局导出。`HudControlBus.EffectiveBool` 自顶向下 AND：父关→子失效但保留子本地值，子不改父。同目标绑定必须为祖先链，否则 `Validate` 报 `target conflict`。`HudProjectRenderer` 合并总线变量并应用绑定；`Program` 每帧将 `show_fpm/show_pitch_ladder/show_horizon` 生效值同步到 opt。FFR-31MR/D 布局加 `hud_master`（总开关，target `layout`）→ `show_fpm` / `show_pitch_ladder`（+ `unit:sci.horizon.`）/ `ffr_fuel_show` → `sci.fuel` / `ffr_heading_show` → `sci.heading`；预览验证 baseline 955、master_off 1、fuel_off 548、fpm_off 943、ladder_off 891、heading_off 855。
- **单一 MFD 文档**：`HudPageDocument` 加 `id`、`controls`、`remarks`、item `controlId`；`MfdDocumentPolicy` 保存时判 ID/归档；`MfdDocumentService` 导入按 ID 关系自动 合并/替换，冲突清单（同名控制键定义不同、同一项绑定不同控制键、同/短 ID 合并规则；逐项保留当前/采用导入，失败方新增项不并入）；`RestoreOfficial` 归档当前自定义页/增量/覆盖到 `backup-mfd-*` 并恢复纯官方；`ListBackups/RestoreBackup`；`NewScratch` 新根 ID；`ApplyControlsToBus` 同步文档控制定义与备注到总线。`MfdBusControlFactory` 让自定义页面行直接读写总线控件（父关闭时禁用、子本地值保留）。编辑器 MFD 页新增：新增总线开关、备注、导出/导入 MFD、新建 MFD、恢复官方 MFD、备份/恢复；`EditorWindow.MfdBus.cs` 冲突选择窗。test data 加 FFR-31MR/D 页面（5 个开关）+ doc.Controls + bus 控件/父级。
- **验证**：selftest 859/859；`MfdDocumentPolicy`/merge/restore/bus/FFR 页单测；FFR 预览 955 与总线父级/显隐矩阵；schema/建模说明见 `docs/control-bus.md`。仍不打包发布（用户未说发包）。
## Unreleased — FFR-31MR/D 联动 MFD「HUD 显示」开关（FPM / 俯仰梯）

- 新增运行时变量 `show_fpm`、`show_pitch_ladder`、`show_horizon`（`HudRuntimeVariables`；`BuildRuntimeState` 取自 `opt.ShowFpm/ShowPitchLadder/ShowHorizon`）；预览也按 `hud-config` 的 `showFpm/showPitchLadder` 设置 opt，便于验证。
- FFR 数据：`sci.fpm.*` → `visibleExpression:"show_fpm"`；`sci.pitch.*` → `visibleExpression:"show_pitch_ladder"`；`sci.horizon.left/right` → `visibleExpression:"show_pitch_ladder && show_horizon"`（与老 HUD 相同：关俯仰梯同时隐藏地平线，W 不动）。style/draft 同步并 apply（备份 `backup-mcp-20261218-180649`）。
- `HudProjectRenderer.BuildFeature`：`pitchLadder` 遵守 `opt.ShowPitchLadder`、`fpm` 遵守 `opt.ShowFpm`（feature 型项目也生效）。
- 实机/预览验证（FFR 1280×720）：baseline prims=955 sha b3fbd796ec；`showFpm=false` → 943 / 8abb8cd467；`showPitchLadder=false` → 891 / 5bd188dba2；`layoutTune` 与 `speedUnit/lengthUnit` 仍 955 同图（不联动，见下）。
- 仍未联动（有意/待定）：速度/长度单位（FFR 固定 km/h、m、kg 与英文标签）、仪表块布局微调（老 HUD 专用）、`hud-features.json` 引擎开关（老引擎 feature 专用，FFR 为自定义 units）；全局开关（HUD 总开关/座舱/机头/地面隐藏、FOV 缩放、EnduranceScale）照常生效。
## Unreleased — FFR-31MR/D 俯仰梯/地平线跟随融合姿态（修“俯仰梯不动”）

- 现象：f_15ex 等无原生姿态机型上，8111 `/indicators` 无 `aviahorizon_pitch`/`bank`（日志 `pitch= n/a bank= n/a`），HUD 融合层已给 `att=Estimated pitch=4.1 bank=0/75.7`，但 FFR 的 `valueExpression:"pitch"`、`rotationExpression:"-bank"` 读 snapshot 原生字段为 null → Missing→0，俯仰梯/地平线被冻在 0。
- 根因在 HUD 表达式绑定，不是 8111 没给姿态数据（8111 本来就不给这些机型原生姿态，老 HUD 用 fusion 的 att）。修复：`HudProjectRenderer.WithAttitudeVariables(eval, snap, att)` 把统一姿态注入项目表达式变量 `pitch/pitchDeg/bank/bankDeg`（变量优先于 snapshot 字段），`Render` 开头统一替换 eval；FFR 俯仰梯/地平线立即跟随 Estimated；W/FPM/航向不变。
- 验证：selftest 833/833（新增 2 条 project expr 断言：null 原生姿态下 pitch=7.25/bank=-24.5/-bank=24.5，保留已有变量）；预览 att pitch=8 bank=24 → 俯仰梯倾斜 24°、标签随姿态偏移、地平线倾斜（prims 955）；FFR preview.png 更新。
- 影响：仅项目（1.0 自定义工程）表达式；旧 v1 自定义/legacy 模块不在本次范围。
# WtHud 1.0.0-rc.2（Pre-release，2026-12-18）

1.0.0 的第二个预发布版，用于验证 1.0 自定义工程引擎、新官方布局 **FFR-31MR/D**、燃油环表/告警变色、针对 0.7.4 反馈的**航向缺失兜底**，以及 **rc.1 实机发现的 FFR 俯仰梯/地平线冻结修复**（07cb62a）。下方 `Unreleased` 条目均包含在本预发布中；**rc.1 有俯仰梯不随 Estimated 姿态移动的问题，请改用 rc.2**。

- 版本：csproj（HUD/Core/Editor/MCP）→ `1.0.0`；发布脚本/安装器默认版本 → `1.0.0`；发布包 `WtHud-1.0.0-rc.1-portable-win-x64.zip` + `WtHud-1.0.0-rc.1-setup.exe`（`dist/release-v1.0.0-rc.1/`）。验证：portable selftest 831/831；portable preview 961 prims（`WT_PREVIEW_NO_HDG=1` → 861，航向环隐藏）；安装器静默安装到临时目录并通过卸载验证；zip 含 FFR-31MR/D 6 个文件、不含 data。
- 预览：`WT_PREVIEW_NO_HDG=1` 模拟无航向；默认 `HasHeading=true`（修复合入 visibleExpression 后预览航向环被误隐藏）。
- 更新器：`UpdateVersion.IsNewer` 允许稳定版覆盖同号本地预发布（`1.0.0-rc.1 → 1.0.0`）；`GitHubUpdater` 改用同一规则（避免把 rc 当新版或漏掉正式版）；selftest 新增断言。

## Unreleased — 航向缺失兜底（compass missing → 地图航迹角；无数据隐藏）

- 报告分析（0.7.4 build 日志 3 份）：303 条快照全部 `hasHdg=False/Hdg 0.0`；早期 `state=True ind=False map=False` 为 8111 HALF-READY；新对局 `saab_jas39e` 后 `ind=True map=True` 但 `/indicators` 无 compass/attitude（pitch/bank n/a，att=Estimated）；另发现 14:58:50 重复启动了第二个 overlay（日志占用/热键注册失败）。
- 修复：`TelemetrySnapshot.WithHeading()`；`Program.ApplyHeadingFallback(snap, map.CourseDeg)` 仅在没有 compass 且地图有 course-over-ground 时兜底（移动>250m 后），真罗盘优先；无 course 时保持 `HasHeading=false`。live 循环应用 fallback（FrameKey 会触发重绘）。
- FFR-31MR/D：`sci.heading.tape / marker / caption` 加 `visibleExpression:"hasHeading"`，无航向且无航迹时隐藏，不再显示假 0/-6.5 刻环；有航迹兜底时正常显示（显示的是地面航迹，不是磁航向）。
- 1.0.0 的 API 健康度已能区分 HALF-READY / NoIndicatorsOnly / NoMapOnly / Ok。
- 验证：selftest 830/830（3 条 heading fallback 断言）；FFR 重新导出/apply → 备份 `backup-mcp-20261218-151652`；runtime 重发，HUD PID 32120 7/7。
## Unreleased — 新官方布局「FFR-31MR/D」（科幻三环）

- 新增官方 1.0 风格 `configs/styles/FFR-31MR-D/`：`hud-layout.hudlayout`（name=FFR-31MR/D）、`hud-modules.hudmodules`、`hud-color.hudcolor`、`hud-features.json`（`fpm:false`，旧引擎 FPM 关闭）、`preview.png`、`README.md`；**7 placements / 7 modules / 38 units**。
- 内容：顶部 180° 半环航向；左右 270° 纵向立体环（IAS/ALT，4.5° 刻度 / 45° 标签对称，水平向外刻度+顶点减密）；外置俯仰梯（deflection 380、labelOffsetDeg 1.2、-bank）；只滚转地平线（每段 4.375°、径向 60..130px、无 pitch 平移）；自定义 FPM（#F8D6FCF4，表达式 `-aos` / `aoa-1.8`）；右下燃油环表（中心 design (1053,624)、外圈 kg 0..10000、内圈 min 0..60）；超速/AOA/失速/下降率告警变色（红 #FFFF3B3B，`colorExpression`）。
- 编辑器官方入口：导入布局弹窗新增「FFR-31MR/D（新布局）」；新建 HUD 项目来源新增「官方 FFR-31MR/D」；`OfficialStyleApplier.Apply` 支持 `--apply-style FFR-31MR-D`（无头测试通过，自动备份，写 hud-features.json，preserveFeatures=false）。
- 文档：README 增加 FFR-31MR/D 章节；`configs/styles/README.md` 表与说明更新；`FFR-31MR-D/README.md` 记录模块/告警/预览/依赖（需 1.0 引擎 colorExpression、labelOffsetDeg、tickOrientation、rotationExpression）。告警与老版差异（常亮不闪烁、失速 L1 也红、SINK RATE 按需求红）写入 README 与 acceptance §47。
- 验证：style headless apply 成功（layout name FFR-31MR/D / features fpm=false）；MCP list_styles 可见 FFR-31MR/D；草稿 validate 无错；HUD 重启 PID 35304（7/7）。
## Unreleased — 右下角燃油环表 + 四类告警变色

- 新模块 `sci.fuel`（order160，Center→右下 px1128,588）：暗色圆盘 + 外圈 0..10000 kg 燃油重量环形刻度（100kg 小刻度/1000kg 长刻度/2000kg 标签，当前值在正下方）+ 内圈 0..60 min 剩余时间环形刻度（2min/10min/10标签，`fuel_time/60`，不可用时隐藏）+ 中心 kg 大数字 `fmt(fuel,0)` + `fuel_time_text` + TIME + 黄色三角形当前值指针；外/内 rim 用 Circle（非 RingTape spine）减少 prim；整体仿参考图环形表。
- 告警变色（`colorExpression`，保留原色 fallback）：
  - 超速 `alert_overspeed`：左速度环带/值框/指针/主数字/标签 → 红 `#FFFF3B3B`。
  - AOA `alert_aoa`：滚转指示器（地平线左右段）→ 红。
  - 失速 `alert_stall`：俯仰梯左右环 → 红。
  - 下降率 `alert_sinkrate`：右高度环带/值框/指针/主数字/标签 → 红。
- MCP KnownDataKeys 为全部支持颜色的图元补 `colorExpression`（13 个图元表）；validate errors/warnings 空。
- 验证：预览 prims=967（7 modules/38 units/7 placements）；`warnings`/`speed`/`aoa`/`stall`/`sink` 场景分别只红对应元素；apply → 备份 `backup-mcp-20261218-150325`；HUD PID 10412，7/7。
## Unreleased — 草稿加入 FPM（淡薄荷色）+ 关闭旧引擎 FPM 叠画

- 草稿新增 `sci.fpm` 模块（order 145，Center）与 placement：沿用旧 FPM 形状（r=0.72° 圆 + 左右水平线 + 顶部短竖线），位置表达式 `x=-aos`、`y=aoa - 1.8`（旧 LayoutOffsetY 1.8），颜色改为 HUD 主色 **#F8D6FCF4**；glow 2.0/0.12。
- 草稿 `hud-features.json` 设 `features.fpm=false`，关闭旧引擎 FPM，避免与自定义 FPM 重影；导出/apply 作为 extra 一并写入。
- MCP `KnownDataKeys`：`Line`/`Circle` 增加 `rotationExpression`、`offsetXExpression`、`offsetYExpression`、`scaleExpression`（引擎 `EffectivePlacement` 本就支持 data 表达式键），消除 validate 警告。
- 验证：草稿 validate errors/warnings 空；预览 prims=554，FPM 在 W 上方偏左（aoa=5.2/aos=1.1）；apply → 备份 `backup-mcp-20261218-145339`；HUD PID 25020，6/6。
## Unreleased — RingTape 标签径向距离 labelOffsetDeg + 俯仰梯/滚转指示器/左右环对位

- `RingTape` 新增 `labelOffsetDeg`（可选，>0 覆盖 `maxTickLen+labelGapDeg`）：直接指定标签离环点的径向距离；`HudGeometry`、Converter/Bridge、Inspector、KnownDataKeys、guide 同步。用于俯仰梯 5° 强调刻度较长时把标签拉近环，防止与外移后的侧环标签相撞。
- 草稿：俯仰梯 `deflectionPx 300→380`（回到外圈，位于滚转指示器之外）；`labelOffsetDeg=1.2`；滚转指示器（地平线）每段 `5.5°→4.375°`（79.5%，约短 1/5），径向 60..130px（W 与俯仰梯之间），仍只 `-bank` 旋转；俯仰梯 0° 刻度径向约 136..190px，位于指示器之外，最小间隙约 5px。左右环密度/标签间距保持对称（tick pitch 4.5°、label pitch 45°）；侧环 `labelGapDeg=0.2`。
- 验证：selftest 827/827；默认/拟真预览（IAS686 ALT886 HDG215 bank20）无叠字；validate 无错误；apply → data 备份 `backup-mcp-20261218-144716`；HUD PID 15476。
## Unreleased — 修复 RingTape 发光被二次缩放（实机边缘大块光晕）

- 实机反馈：缩放修复后线条/刻度边缘出现巨大方块状“过渡像素”。根因：`glowWidth` 是**线宽倍数**，但 `AddRingTape` 和 legacy ringTape 在上次缩放修复中把它也乘了 `designScale`；`HudDraw.RingTape` 再 clamp 到 12 → 3× 分辨率下 tick 光晕宽度 = 基础 4.8px × 12 = 57.6px，形成大块矩形光晕。
- 修复：`GlowWidth` 恢复为原始倍数，不再乘 designScale（基础线宽已缩放）；新增 selftest `ringTape: glowWidth stays a line-width multiplier at every resolution (no double scaling)`（1280/2560 下 glow/核心线宽比均≈2.0）。
- 草稿统一收紧发光（38 个 glow unit）：RingTape/W/horizon glowWidth≈2.2，frame/mark≈2.0，pointer/dashes≈1.8，alpha 0.10–0.16；光晕改为紧贴线条的细描边。已再次 apply → data 备份 `data/backup-mcp-20261218-142926`。
- 验证：selftest 827/827；1280 `draft-final-preview.png`、2730 `preview-2730-glowfixed.png`/`preview-applied-2730.png` 边缘干净；HUD PID 38664，6/6。
## Unreleased — RingTape 随分辨率等比缩放 + 草稿实机适配

- **实机诡异根因**：`RingTape.deflectionPx`（以及线宽/发光宽度/valueOffset）是 1280×720 设计像素，却未按分辨率缩放；`radiusDeg` 随 `PxPerDeg` 放大后，在 2730×1536 / 4K overlay 上环变得又高又窄（速度/高度像单列梳子、俯仰梯变窄），2560×1440 预览可复现。
- 修复：`HudPresentationContext` 新增 `ReferencePxPerDeg`（`HudProjectRenderer` 设为 `720/VerticalFovDeg`，标准 16）；`AddRingTape` 以 `designScale = PxPerDeg / ReferencePxPerDeg` 缩放 `deflectionPx`、`valueOffsetX/Y`、`lineWidth/tickLineWidth/major/emphasis/valueBoxLineWidth`、`glowWidth`；legacy `HudGeometry.ringTape` 以 `c.PxDeg/16` 同等缩放。1280×720 下 designScale=1，预览不变；2560×1440/2730×1536 下环比例与 720p 预览一致。
- 草稿：高度环 `min/max` 由 3300/3900 放宽为 **0/30000**（实机高度 4712 时原范围外导致右环整个消失）；速度环 0/3000。新增 `IAS` / `ALT` / `HDG` 小标签；顶部环可见角 240°→**180°**（0..180）；已再次 apply 进当前 data。
- 验证：selftest 826/826（新增 1280→2560 几何/线宽/刻度长/发光尺寸 2× 断言）；2560×1440 预览 `preview-2560-after.png`、2730×1536 applied 数据预览 `preview-applied-2730.png` 比例正常；HUD 重启加载 6/6。
## Unreleased — RingTape 水平刻度顶点自动减密（恢复密集刻度）

- `HudRingTape` 水平刻度模式新增长/窄环顶点自动减密：只对同侧纵向间距 <3px 的**次刻度**跳过，主刻度/标签刻度始终保留；不改变刻度映射与角度，只去掉上下顶点会叠线的个别次刻度。`tickOrientation=radial/tangent/angle` 不受影响。
- 草稿恢复密集刻度：速度 `tickStep 2→1`（6° 间距）、高度 `20→10`（4.5° 间距）；`tickDirection=1` 保持向外；上下顶点无重叠，中段刻度密度恢复。
- 验证：selftest 825/825（新增 `ringTape: dense horizontal ticks are thinned at the ring apex (no same-side overlap)`：45→<45 且 ≥30 条、同侧纵向间距 ≥2.9px、顶点仍有刻度）；预览 `draft-final-preview.png` prims=572。
## Unreleased — RingTape 刻度朝向参数 + 草稿三环收紧/径向刻度

- `RingTape` 新增 `tickOrientation`（`horizontal` / `radial` / `tangent` / `angle`）+ `tickAngleDeg`：控制刻度线朝向；留空兼容旧 `tickHorizontal`。`radial` 沿半径随环旋转；`tangent` 沿切线；`angle` 为固定屏幕角度（0=右/90=下/180=左）。`HudGeometry` legacy、Converter/Bridge、编辑器 Inspector、MCP KnownDataKeys/guide 同步。
- 草稿三环收紧角度：速度/高度 `visible` 270°（speed 45..315、alt -135..135），航向 240°（-30..210）；航向环 `radiusDeg=4`、`deflectionPx=440`（顶宽环），速度/高度 `radiusDeg=12`/`deflectionPx=64`；三环改用 `tickOrientation:"radial"`、`tickDirection:-1`、`labelDirection:1`、`labelAlign:center`，刻度随环朝向不再统一水平。
- 速度/高度映射随范围调整：speed `anglePerUnit=-6`（45..315 可见 890..930）、alt `.45`（-135..135 可见 3300..3800）、heading `-10`（-30..210 可见 12..33）；值框/指针/910/3500 保留。
- 验证：selftest 824/824（新增 tickOrientation 四模式断言）；草稿 validate errors/warnings 空；预览 `draft-smallrings-preview1.png`。

## Unreleased — 环形航向/速度/高度带改圆环 + RingTape 非循环刻度防别名

- 修复 `RingTape` 非循环模式（`wrap=0`）的刻度别名：此前 tick 循环会按 `360°/|anglePerUnit|` 周期性把远处数值重新映射进可见弧（如速度 930 与 1080、高度 3400 与 13400 等叠字）；现在 `wrap=0` 只接受单次原始角度窗口 `visibleStartDeg..visibleEndDeg` 内的刻度，不取模。`HudRingTapeSpec.Wrap` 默认仍 360（循环带）；速度/高度这类非循环带必须显式 `wrap=0`。
- 草稿 `sci.heading.tape` / `sci.speed.tape` / `sci.alt.tape` 从 `ArcTape` 改为 **`RingTape`** 真圆环（`deflectionPx = 2×radiusDeg×16`，圆心/半径/可见扇区按原弧位置匹配）：heading 46.3° 圆、visible 68.5..111.5、current 90、anglePerUnit -3.583；speed 45.6° 圆、visible 160..200、current 180、anglePerUnit -0.8；alt 45.6° 圆、visible -20..20、current 0、anglePerUnit +0.0714；均 `tickHorizontal=false` 径向向内、标签在外、无环线/值框；`wrap`: heading 36，speed/alt 0；保留原 heading caret 为 `sci.heading.marker` Polyline。
- 验证：selftest 823/823（新增非循环 tape 防别名断言：5 个标签 890..930、无 1080/10、线段 <90）；草稿 validate errors/warnings 空；预览 `draft-final-preview.png`（prims=626）恢复干净标签。

## Unreleased — RingTape 随机体姿态滚转（rotationExpression）

- `HudPresentationLayer.AddRingTape` 读取 `rotationExpression`，把整组 RingTape 图元绕 unit 原点（环心）旋转（文字位置旋转、字形保持正立）；`HudGeometry` legacy `ringTape` 也应用 `rotation`。`KnownDataKeys` / guide 增加 `rotationExpression`、`offsetXExpression`、`offsetYExpression`、`scaleExpression`。
- 草稿 `sci.pitch` 两个 RingTape 半环都加 `rotationExpression: "-bank"`：俯仰梯像旧 HUD 一样随机体姿态滚转；固定 W 与地平线独立（W 不动，地平线 `-bank` + `offsetYExpression: pitch`）。
- 验证：selftest 822/822（新增 bank→-bank 旋转断言）；`WT_PREVIEW_ATT=10,20` 预览 `draft-roll-att-test2.png` 正常；草稿 validate errors/warnings 空。

## Unreleased — 填充面（filled）落地

- `HudDrawer` 真正消费 `HudPrim.Filled`：`Circle` → `FillEllipse`；闭合 `Polyline` / `Box` → `FigureBegin.Filled` + `FillGeometry`；open Polyline 不填充；fill-only（要填充+描边用两个 unit）。
- `Box` 新增 `filled` 支持；`Circle`/`Polyline` 既有 `filled` 键现在生效（此前 `Filled` 只进快照未绘制）；`Polyline.filled` 仅在 `closed=true` 时置位。
- 旧自定义 shape `circle`/`box`/闭合 `polyline` 支持 `filled` 参数；编辑器 Inspector 加「填充面（1/0）」；`HudDraw.Tape` 指针三角形变为实心（原本就 `Filled=true`）。
- MCP `KnownDataKeys`（Box.filled）/ guide / docs 补充；selftest 821/821；填充预览 `wt-hud-test/fill-preview2.png`（圆、矩形、五边形实心 + 描边对比）。

## Unreleased — 纵向圆环俯仰梯复合预设 + 条带刻度长度参数

- **复合预设**：`HudCustomModuleTemplates` 新增 `verticalRingLadder`「纵向圆环俯仰梯」：一个模块含 `left`/`right` 两个 `RingTape` 半环，共用 `valueExpression=pitch`；right 0°/+1/-25→25，left 180°/-1/155→205；镜像同高、径向内伸、标签外置、隐藏环线/值框、`perspective/farFade=0`、`hideCurrentLabel=false`。
- **三级刻度 + 强调簇**：RingTape 新增 `emphasisTickStep`、`emphasisCount`、`emphasisGapDeg`、`emphasisTickLenDeg`、`majorTickLineWidth`、`emphasisTickLineWidth`；±20 默认 4 条强调径向短线；通用预设 `emphasisTickStep=0` 不受影响。
- **条带刻度长度**：`Tape` 显式 `tickLenDeg`/新增 `majorTickLenDeg` 现在真实驱动刻度长度（未设置保持旧自动）；旧 `tape` 图元新增 `majorTickLenDeg`；模板「刻度带」带 0.9/1.44；`ArcTape` 既有 tickLenDeg/majorTickLenDeg 保持；`RingTape` 三级长度/线宽；Converter/Bridge 往返保留。
- **编辑器**：新增俯仰梯共享参数面板（俯仰表达式、显示半角、方向、半径/偏转、三级刻度步长/长度/线宽、强调簇、标签、开关）；写入左右两个元素，元素树高级可看原始参数；Tape 旧图元 Inspector 增加长刻度长度。
- **MCP/Docs**：KnownDataKeys、guide、catalog note 更新（Tape majorTickLenDeg、RingTape 三级/强调键、4.3 俯仰梯）。
- **验证**：`selftest 820/820`；legacy fixture 俯仰梯预览正常；MCP 冒烟 30/30。

## Unreleased — 新增预设「纵向立体圆环」（伪 3D 立式环带）

- **图元**：新增 `HudUnitPrimitive.RingTape` / `HudRingTapeSpec` / `HudDraw.RingTape`（Core 共享投影）。环竖立在空间中，屏幕呈竖长椭圆；`x = cx + (deflectionPx/2)·cosφ`、`y = cy - R·sinφ`；`0°` 正前（近）、`90°` 顶、`180°` 正后（远）、`270°` 底；`deflectionPx` 为水平总跨度（px，+右/-左，0=正立侧视）；`currentAngleDeg` 默认 30°；默认 `valueExpression` 空占位。
- **显示范围**：`visibleStartDeg` / `visibleEndDeg`；起点<终点沿增大方向；起点>终点沿减小方向经背后 180° 画长弧（270→90 背半圈；300→60 240° 背弧）；±360 整圈。
- **伪 3D**：`perspective` 近侧刻度/标签/线宽放大、远侧缩小（不改变 X 跨度）；`farFade` 远侧淡化；远→近绘制；`glow` 自带深度分层。支持 `showSpine/showTicks/showLabels/showValue/valueBox/hideCurrentLabel`、`tickStep/labelStep/majorTickStep`、`anglePerUnitDeg/wrap/min/max`、`labelFormat` 等。
- **预设**：`HudCustomModuleTemplates` 新增 `verticalRing`「纵向立体圆环」（和刻度带并列）；`HudGeometry` 支持 legacy `shape="ringTape"`；`HudLegacyProjectConverter` 映射为 RingTape 单元；`HudProjectBridge` 反向还原；编辑器图元下拉与 Inspector 增加 RingTape 参数（视觉半圈显示范围/圆环半径/圆环偏转/当前值角度/刻度/伪3D/柔光等）。编辑→保存→重开往返保留 RingTape。
- **其他**：`HudLayoutValidator` 允许 `ringTape`；MCP `KnownDataKeys`/guide/catalog 补充 RingTape；旧自定义图元文本不映射到 `shape` 槽，避免把数字标签替换成 `ringTape` 字面量。
- **验证**：`selftest 808/808`（新增 9 条 `ringTape:`）；legacy fixture `preview` 渲染正常；MCP `validate_draft` 无未知键警告；MCP 冒烟 30/30。

### 补充（12-18）：刻度水平 + 数值框放最左侧（可编辑）

- `RingTape` 新增 `tickHorizontal`（默认 true）：预设刻度线**始终水平、不随环旋转**；前/右半向右、后/左半向左，标签放刻度外端水平方向并保持正立；`tickHorizontal=false` 可切回径向。
- 数值框位置独立可编辑：`valueAngleDeg`（预设 **180°=环最左侧**）、`valueOffsetX` / `valueOffsetY`（px 微调）、`valueGapDeg`（预设 3.0°）、`valueDirection`；当前值刻度/菱形仍由 `currentAngleDeg=30` 控制。数值框不随远侧缩小/淡化，保持全尺寸可读；`hideCurrentLabel` 也隐藏数值框附近标签。编辑器 Inspector、模板、Converter/Bridge、MCP 键与文档同步。
- `selftest 812/812`（新增 4 条：水平刻度、左侧值框全尺寸、值框角度+像素偏移、数值框附近标签隐藏）；legacy fixture preview 复验通过。

## Unreleased — 修复：导入 1.0 布局后关闭编辑器，旧布局与目标布局重叠

- **现象**：HUD 以旧布局（legacy）运行时，在编辑器「导入布局」为 1.0 项目后直接关闭编辑器，HUD 同时绘制旧布局（速度/高度带、左上数据块等）与新项目（弧形准星/目标布局等），画面重叠；重启 HUD 后正常。
- **原因**：`RunOverlay` 的项目快照 `liveProject` 只在启动时读取一次（局部变量）。编辑器导入/保存/关闭后发出 `HudReloadSignal.Notify()`，`ReloadCustomization` 只热更新了 `CurrentCustomization`（legacy 桥接模型），`liveProject` 仍为 null；渲染走 `HudCustomizationRenderer.Apply(旧 engine prims, 新 CurrentCustomization)`，于是旧布局 prims + 新项目叠加。
- **修复**：把 `liveProject` 改为 `Program.Customization` 中的静态快照；`ReloadCustomization` 在 1.0 项目分支重新 `HudProjectStore.Load` 并替换 `liveProject`，legacy 分支置空；每次成功重载递增 `CustomizationVersion` 并混入 `FrameKey` 强制重建。导入/保存后 HUD 自动切换为仅新项目；无需重启（重启仍可用）。同时更新导入完成提示文案：已通知 HUD 自动热重载。
- **验证**：以旧布局（`data/import-20261218-115856`）启动 HUD，替换为 1.0 布局2 三件套并发送 `Local\WtHud.ReloadConfig`：日志出现 `1.0 项目布局已热重载 placements=30 modules=30 missing=0`；4 秒后截图仅剩余目标布局（旧速度带/左上中文数据块消失），无叠加。`selftest 799/799`，MCP 冒烟 30/30。已重新启动 HUD（PID 16620）加载当前 `data`（布局2 30/30）。
## Unreleased — 曲线图元 Arc / ArcTape + glow（参考图科幻 HUD 实验）

- **新增 `Arc` primitive**：`radiusDeg/startAngle/sweepAngle/lineWidth` 任意弧；可用于底部角落弧、准星局部弧、俯仰梯弧段。
- **新增 `ArcTape` primitive**：弧形带 = 弧 + 径向刻度 + 数字标签 + 当前值框（可关）+ 中心 caret；支持 `wrap/min/max`、正负 `anglePerUnitDeg`（左带正/右带负，数值越大越靠上）、`anglePower` 非线性间距（两端压缩）、`tickDirection`/`labelDirection`/`valueDirection`/`centerMarkerDirection` 分离（参考图：刻度朝内、标签/值框朝外）、`fadeEnds` 端部渐隐、`hideCenterLabels` 避让值框、`showArc` 关脊线、`labelAlign/labelFormat/fontScale/tickLineWidth/...`。
- **通用 `glow`**：Line/Polyline/Circle/Arc/ArcTape/Gauge 等线状图元 `glow:true` 自动叠宽低 alpha 柔光；`glowWidth/glowAlpha/glowLayers` 可调，不需要手工复制 3 个 unit。
- **MCP/校验**：`get_catalog.dataKeysByPrimitive` 补齐 Circle/Box/Bracket/Marker/Group/Arc/ArcTape；`validate_draft` 未知 data 键给 warning；`valueExpression`/`rotationExpression` 纳入表达式校验；验证会把 modules 解析失败/缺失模块当作错误（此前可能误报 ok）。
- **测试**：自检 796 → **799/799**（Arc 半径/角度/glow、ArcTape 刻度/标签 15..27/朝内 caret/无脊线、速度值框+朝内刻度）；MCP 冒烟 30/30。
- **实测**：参考图 `scifi-sunset-hud.png`（4:3 科幻 HUD）→ 1280×720 草图：顶部弧航向 15..27（刻度朝内、labels 朝外、caret）、左右浅弧速度/高度带（圆心 ±23°、R≈45.6°、值框）、中央准星、弧形俯仰梯 ±10/±20、底部角落弧、青绿 glow。数值使用真实字段（ias/alt/heading），因此与参考图示意数字不同；样式/结构可辨识。
- 参考图几何标定、子代理探针与最终草稿：`wt-hud-test/mcp-drafts/...`（不随仓库提交）；文档更新 `docs/mcp.md` §7.1、`docs/custom-hud-primitives.md`、`guide.md`。

## Unreleased — MCP / AI 草稿（DSH 接入）

- **新增 `WtHud.Mcp`**（`src/WtHud.Mcp`，独立 stdio MCP 服务，不调用模型/不存 Key/不联网）：
  16 个工具覆盖 `get_guide/get_catalog/list_styles/create_draft/list_drafts/get_draft_summary/import_reference/get_reference/read_draft_file/write_draft_file/apply_json_patch/validate_draft/render_preview/compare_reference/export_draft/apply_draft`。
- **参考图 → 可编辑草稿**：导入 PNG/JPEG/BMP/GIF（≤40MB）→ 归一化 1280×720（等比适配、可 crop）→ 草稿沙箱（`mcp-drafts`）→ JSON Patch 小步改 → `HudProjectStore.Validate` + MCP 策略校验 → `WtHud.exe preview`（est/aim/...）返回图片 → 并排/叠加对照 → 导出或确认应用。
- **安全**：只写草稿；`apply_draft` 必须 `confirm:true`，自动备份 `data/hud-*/mfd-*`、保留 `hud-config.json`；拒绝启用 `navEnemy`/`navUnits` 敌情模块；`target.nav` 官方导航文本保留。
- **DeepSeek Harness 接入**：`integrations/dsh/wthud-mcp`（`@local/wthud-mcp` 配置型 bundle，插入 `@deepseek-ai/dsh-mcp-client`，`serverName=wthud`，stdio，`failOnStartupError:true`）；已在本机 DSH 0.3.0-rc.4 desktop profile 安装并实测调用（`list_styles`、`create_draft`、`import_reference`、`render_preview`、`compare_reference` 返回图片成功）。
- **测试/文档**：`scripts/mcp-smoke.py` 30/30 PASS（临时 data）；`docs/mcp.md`、`integrations/dsh/README.md`、bundle 的 locale/icon/详情；`build-release.ps1` 便携包增加 `mcp/` 子目录；`WtHud.Mcp` 加入解决方案。WtHud selftest 仍 799/799。

## Unreleased — 1.0 官方风格

### 新增
- 官方风格目录 `configs/styles/`（只发独立配置文件，不发 `.wthudpkg` 整包）：
  - **布局2（目标风格）**：`configs/styles/布局2/`（`hud-layout.hudlayout` + `hud-modules.hudmodules` +
    `hud-color.hudcolor`）；三环 AOA/IAS/FUEL、击落播报、瞄准布局、俯仰梯裁剪/±90°、镜像条带、
    `uiScale 0.65`。
  - **布局1（经典风格 · 引擎迁移）**：`configs/styles/布局1/`（`hud-layout.json` + `hud-features.json` +
    `colors/布局1 {绿色,紫色,黄色}.wthud-color.json`）；旧 0.7.4 布局走 `legacyEngine` 全量引擎路径，
    与旧渲染器 diff 0；旧三套颜色仍单独保存。
- 风格说明：`configs/styles/README.md`、各风格目录 `README.md`；README 增加“官方风格（1.0）”。
- 全部 12 个引擎功能开关默认开启（含 `legacyEngine`）；显式 `false` 仍可关闭；默认 HUD 走引擎路径，
  与旧渲染器仍保持 diff 0。
- MFD 全量迁移到引擎页面文档：`mfd-pages.json` 为 26 页 / 229 行（12 顶层 + 14 子页），动态页带
  `builderKey`；运行时/编辑器只从文档构建，缺失自动生成、旧部分文档自动补齐；`mfd-catalog.json`
  递归包含子页；`mfd-pages.json` / `mfd-catalog.json` 随发布包与安装器发放。
- 风格更名：布局1 = 经典（引擎迁移），布局2 = 目标；颜色 `布局1 绿色/紫色/黄色`。
- 编辑器统一为「导入布局」入口（顶部按钮 + `文件 → 导入布局…`）：官方布局与自定义布局走同一套配置导入；
  可导入文件夹整套或单个 `.hudlayout/.hudmodules/.hudcolor`（单文件只替换对应配置）；布局1/2 作为快捷项；
  导入前自动备份 `backup-import-时间戳`，`hud-config.json` 不动；CLI `--import-layout` / `--import-color` /
  `--apply-style`。
- **修复旧布局瞄准动画不生效**：`legacyEngine` 下 heading/speed&alt 条带/俯仰梯/坡度盘由引擎 feature 绘制时
  未乘 aim blend；现接入 0.28s `AimBlendOf`（航向 +7°、条带外移 7°、俯仰梯 −5°、坡度盘半径 8.6→17.2），
  Z/右键瞄准状态与动画一致；目标布局2 原有 aim 不受影响。
- **编辑器工作流优化**：统一导入按后缀/内容识别任意命名三件套与旧配置；工程包/完整工程导出携带
  MFD/变量/单元/功能等扩展；新增 `新建 HUD 项目 / 另存为 / 转换为 1.0 项目`（旧布局转 1.0、独立目录）；
  `保存项目` 保存全部、关闭未保存提示、项目名/布局名双向同步、`hud-project.json` 跨机回退目录；
  `恢复默认` 在 1.0 恢复布局2、经典保留旧默认；`全部文本` 可直接覆盖目标单元文字；预览支持
  瞄准/击落播报/告警/起落架/构型/低油量场景与 4 种 16:9/21:9 分辨率；未保存预览走同格式路径；
  `HUD 单元` 修复递归崩溃、草稿保留、只安装新增单元；`添加模块` 支持恢复/克隆目标模块；
  `备份与恢复…` + `--restore-backup`；`hud-config.json` 不随工程走并在导入/导出提示。
- 修复编辑器打开旧格式数据目录会自动转换并覆盖旧布局：现在仅在编辑器中保存时才迁移，保存前把旧
  `hud-layout.json` / `hud-theme.json` / `hud-text.json` 备份到 `legacy-v1/`；`hud-config.json` 不受影响。

### 移除
- 过时的俄式风格预览：`configs/俄式风格.wthud-config.json`、
  `configs/layouts/俄式风格.wthud-layout.json`、`configs/colors/俄式荧光绿.wthud-color.json`、
  `docs/screenshots/russian-hud-style.png` 与 README 对应段落（历史 v0.7.4 记录保留）。

## v0.7.4 — 稳定版修复与俄式布局

### 修复
- **调试显示状态泄漏**：关闭「调试：显示全部 HUD 元素」后不再残留 `DEBUG NOTICE`；调试强制打开的显示开关会在构建后恢复；起落架/襟翼/减速板过渡框不再永久停留。
- **自定义编辑器关闭后 HUD 不恢复**：编辑器关闭时恢复覆盖层显示，不再需要按 F10。
- **控制台日志过噪**：控制台只保留启动、配置、数据链、热键、保存、更新和真正的 WARN/ERROR；完整逐帧诊断仍写入 `wthud-overlay.log`，`--verbose` 可恢复全量。
- **俯仰符号**：
  - 按机型作用域写入，不再默认写全局。
  - 新增「重新自动检测」。
  - 忽略 `dummy_plane` 占位机型，避免进局采样污染。
  - 对 `Estimated` 姿态也生效。
  - 默认俯仰梯/地平线 source 改用修正后的姿态，不再绕过俯仰符号。
  - 滚转显示保持兼容，不随俯仰符号修复一起翻转。
- **失速告警快捷键**：移除失速迎角校准快捷键及其设置项；已有按机型数据保留。

### 新增
- 表达式变量 `accel`（由 TAS 历史计算的纵向加速度）与「加速度仪表」模板。
- 俄式布局示例：
  - `configs/layouts/俄式风格.wthud-layout.json`
  - `configs/colors/俄式荧光绿.wthud-color.json`
  - `configs/俄式风格.wthud-config.json`
- 俄式布局包含荧光绿主题、G/AoA/加速度环形仪表、底部状态条、瞄准模式隐藏外围仪表；不包含 8111 无法提供的目标锁定/挂架数据。

### 说明
- 自动俯仰检测只对原生姿态机型有采样来源；`Estimated` 机型需手动选择符号。
- 目标锁定/敌人位置显示不开放给自定义层。

## v0.6.0 — 界面与数据自定义

### 新增
- **四层自定义模型**：大模块 `top/middle/bottom` → 区域 `left/center/right` → 叶子模块 → 槽位。
  默认归属：top.center 滚转梯/航向带；middle.left 速度带(含 accel)；
  middle.center 俯仰梯/地平线/矢量/机头基准/速度告警；middle.right 高度带(含 climbRate)；
  bottom.left 数据块；bottom.center 下方告警/返回战区；bottom.right 机场/导航。
- **独立 JSON**（不再混入 `hud-config.json`）：
  `hud-layout.json` 结构/表达式/显隐/样式绑定与机型 profiles；
  `hud-text.json` 文本覆盖；`hud-theme.json` 字体/字号/颜色 token。
  单文件损坏只回退该文件并保留 `.bad`；旧 `layout` 自动迁移。
- **安全表达式引擎**：字段目录 + 算术/比较/三元 + `if/clamp/round/fmt` 等白名单函数；
  编译缓存、节点/长度/嵌套限制，非法表达式回退默认值。
- **显示/隐藏、改文本、字体/字号/颜色** 接口：模块/区域/槽位级继承与覆盖。
- **机型配置档**：精确机型 > 前缀/后缀通配 > `*`，可绑定主题，换机自动切换。
- **自定义编辑器**：MFD 菜单「自定义」或 `WtHud.exe customedit`，树 + PropertyGrid
  编辑大模块/区域/模块/元素/槽位；另有文本页、主题颜色页；SAVE 原子写回三个 JSON。
- `WtHud.exe customdump [目录] [机型]` 离线检查结构、归属、表达式与配置档。
- **用户预设库**：exe 同目录 `presets/*.wthud-preset.json`，编辑器顶部可保存/加载/加载并应用/删除/刷新，预设包含布局+文本+主题，可直接分享。

### 说明
- 不做游戏内拖拽；布局通过编辑器数值/结构设置。
- 动画类只开放数据源 + 增益/偏置，几何模板固定；`smoothTau` 已预留，暂不做时间平滑。
- 默认配置的布局偏移全 0，不改变 0.5.12 的原有画面；表达式只在和默认不同时候覆盖文本。
- 自检：**662 PASS / 0 FAIL**。

## v0.5.12（2026-12-04）— 键位冲突检测

### 修复
- **同一组合键被两个动作占用**（典型：`U` 既是默认「长按隐藏 HUD」，又被 `.blk`
  导入成 `ID_CAMERA_SHELL_FPV` 人在回路键）：长按隐藏的同时锁存了人在回路，
  松手后 HUD 仍被 P1 压住，需要再按一次。
  - **按键捕获**：提交前先查冲突，命中就留在捕获页并提示「该键已被「…」占用，请换一个键」，
    不再静默覆盖/写出冲突配置。
  - **`.blk` 导入**：冲突动作跳过不写，并在导入小结里列「冲突未导入：…」。
  - **启动检查**：旧配置里已有的冲突逐条写 `WARN`，便于定位。
  - 允许的同键组合（吊舱/第三人称组合键、减速板飞机/直升机备用键、人在回路飞机/直升机键）
    不受影响。
- `WtHud.exe selftest`：**626 PASS / 0 FAIL**（新增 4 项键位冲突断言：U/长按隐藏、修饰键区分、
  吊舱/第三人称白名单、冲突对枚举）。

## v0.5.11 — AOA 指示器按机型自检、统一日志分级

### 修复
- **座舱 AOA 指示器量纲不一致导致 STALL 常亮**（su_34 / su_25tm / su_27sm /
  f_16c_block_52_aesa / f_5e 等机型一动杆就报警）：
  `/indicators` 的 `aoa_indexer1` 在多数机型是 **0–1 归一值**，在少数机型是**迎角度数**；
  旧代码按归一值写死 `idx > 0.9`，度数制机型 0.9° 就触发。现在按机型配置量纲：
  **默认（归一）/ 度数 / 关闭**，度数制把 `idx / stallAoa` 折算后走同一套
  `0.9 / 0.97 + 200 ms` 防抖。**默认 0 = 未自检机型行为与 0.5.10 完全一致。**
- **不做系统自动判断**：值域推断不可靠（归一机型大迎角时 `idx` 也可能 > 1.2），
  所以只给用户一个自检开关，判定权在用户手里。

### 新增
- **AOA 指示器自检热键**（`aoaIndexerCheckKey`，**默认不绑定**，在「按键」页自己绑）：
  飞行中、非地面（起落架放下且雷达高度 < 30 m 视为地面）且有指示器读数时按下，
  采样约 1.0 s（10–30 帧）同时记录 `(idx, AoA)`，用残差比较两种量纲假设：
  - 度数假设：允许固定偏置（`idx − AoA` 中位数），去偏置后残差 p90 ≤ max(0.6°, 8%×最大|AoA|)
  - 归一假设：`idx ∈ [-0.05, 1.05]` 且 p90(|idx − AoA/stallAoa|) ≤ 0.12
  - 有效样本 ≥ 10，且迎角跨度 ≥ 1.5° 或 |AoA| ≥ 3°；只有一个成立就取它，都成立取残差小的，
    都不成立则失败（**不改配置**）
  - 成功：写入该机型的 `row.aoaIndexer`（`perVehicleOverrides`）并保存配置；
    失败 / 前置条件不满足：只提示「保持 5–10° 迎角、速度稳定后再按一次」
  - 采样期间**不启用 indexer 分支**（避免自检过程误报 STALL），AoA 阈值兜底照常
- **HUD 一次性提示**（`HudOptions.NoticeText`，2.5 s 过期，画在构型提示块下方）：
  自检成功/失败都显示；不复用击杀 splash 队列。
- **「疑似度数制」提示**：单位为默认且 `|idx| > 1.2` 时，每个机型本次运行只提示一次
  （日志 + HUD 提示），**只提示、不改配置**。
- **机型表新增 `row.aoaIndexer`**（沿用 `row.pitchSign` 的 per-airframe 覆盖机制）与
  `row.aoaIndexerAuto`（来源标记：自检 / 手动）：
  - 「姿态与校准」页新增行「AOA 指示器：默认（归一）/ 度数 / 关闭」
  - 「机型」详情页新增只读行，显示生效值与来源（默认 / 自检 / 手动 / 全局）
  - 「按键」页新增行「AOA 指示器自检」
- **日志统一为三级格式**：`LEVEL: [<机型>] HH:mm:ss.fff key=value… 中文内容`
  - `INFO`：游戏内告警/事件（STALL 触发与解除、超速、VNE、下沉率 / PULL UP、AOA 自检结果、
    疑似度数制）、对局开始、录制开始/停止、配置保存成功等
  - `WARN`：可能影响功能但不致命（热键被占用、覆盖层 resize/DPI 失败、配置快照
    session/snapshot 失败、recorder 清理失败、数据链坏节点、8111 轮询偶发失败、
    配置迁移写失败）
  - `ERROR`：对程序有害（SAVE FAILED、配置加载失败、recorder 写盘失败、快照恢复失败、
    提权重启失败、轮询线程退出、MFD 设置保存失败）
  - 机型为空写 `[-]`；数值一律不变文化（不会出现 `4,41`）；同一份 stdout 仍写入
    `wthud-overlay.log`（Console 重定向未改）。
  - 信息/调试/自检输出（selftest/scopetest/perf/dump/probe/启动 banner、按键操作日志）
    保持原样，不加前缀。

### 新增（第二批：导引头/吊舱视角 + 人在回路 + blk 双套导入）
- **导引头 / 瞄准吊舱视角**（「显示」页 3 个全局项，默认关闭 = 旧行为）：
  - `podViewEnabled` 总开关、`podViewCount` 吊舱数量 1–2、`seekerViewEnabled` 导引头快速开关状态
  - V 序列：总开关关闭 = 旧序列 `第三人称 → 座舱 → 机头 → 第三人称`；
    开启后 `第三人称 →（导引头）→ 吊舱1..N → 座舱 → 机头 → 第三人称`
  - 导引头/吊舱都按 P1「视角隐藏」隐藏 HUD；第三人称显示，座舱/机头照旧
  - 总开关或导引头在飞行中被关掉时，若正停在该视角 → 强制回第三人称 + HUD 提示
  - 「按键」页新增 6 行：导引头/吊舱/第三人称直键、导引头快速开关、人在回路隐藏（飞机/直升机），
    默认全部空（游戏里默认也没绑）
  - 直键幂等（按导引头只进不出）；吊舱/第三人称绑成同一个键时按组合语义切换（Ctrl+V 那种）；
    两键不同则各自直跳。离开导引头/吊舱主要靠 V
  - 导引头快速开关：按键即切换并写回配置，HUD 提示「导引头视角：开/关」
  - 视角状态从 `int 0/1/2` 魔数改为 `ViewKind` + 吊舱序号（`Hud/PodViewState.cs` 纯函数，
    V 序列/直键/组合键/隐藏规则全部可单测）
- **人在回路隐藏**（新 hide 来源 `HideReason.ManLoop`，P1 与视角同级、独立锁存）：
  飞机/直升机两键任一按下切换；两键同键时同帧只 toggle 一次；V / F5 / 失焦 / 换局清除，
  Esc（只清 P2）不清；不参与 V 视角序列
- **.blk 导入支持「一个逻辑动作 → 主键 + 备用键」**：
  - 减速板 `ID_AIR_BRAKE` → `airbrakeKey`；`ID_AIR_BRAKE_HELICOPTER` → 新增 `airbrakeKeyHeli`
  - 人在回路 `ID_CAMERA_SHELL_FPV` → `manLoopKey`；`..._HELICOPTER` → `manLoopKeyHeli`
  - 导引头/吊舱/第三人称：`ID_CAMERA_SEEKER` / `ID_CAMERA_OPTICS` / `ID_CAMERA_TPS`，
    主键缺失时可用 `_HELICOPTER` 变体兜底
  - 导入提示分别写清「主键=…」「直升机键=…」；同键提示「已去重」；
    吊舱/第三人称同键提示「组合键模式」
  - 运行时主键/备用键两个都轮询，同键去重（否则 airbrake / 人在回路会双触发抵消）
- **按键页可清除单个键位**：选中键位进入捕获页后按 RESET 标记清除（页面显示「已清除」+ toast），
  CONFIRM 写入空绑定、BACK 取消；以前键位只能改绑不能解绑，清空只能手改 json。

### 测试
- `WtHud.exe selftest`：**622 PASS**（0.5.10 基线 550 + 0.5.11 新增 72），覆盖
  自检纯函数判定矩阵（度数含 1–3° 偏置 / 归一 / 噪声 / 低迎角 / 样本不足 / 坏值）、
  地面判定与采样条件、运行时单位映射（stallAoa=25 时 AoA 24 报警、AoA 5 不报警、
  默认与旧逻辑一致、关闭跳过）、机型表读写与 JSON 往返、手动覆盖优先、
  疑似度数制每机型只提示一次、日志三级格式、HUD 提示显示与过期；
  以及视角状态机真值表（V 序列 N=1/2、seeker 开/关、总开关关）、直键幂等、
  Ctrl+V 组合四种状态、两键不同退化行为、人在回路 P1 锁存与 Esc/ClearAll 语义、
  blk 双套导入（主键/直升机键、Ctrl+E/U、同键去重、变体兜底）、空键安全、配置 JSON 往返。
- `scopetest` 全 PASS（per-airframe 覆盖语义未变）。

## v0.5.10（未发布）— 录制舵面、配平与指令轴

### 新增
- **飞行记录多记 7 个字段**（`schema` 2；旧日志不需要迁移，解析侧 `get()` 兼容）：
  - 舵面实际偏转：`aileron_pct` / `elevator_pct` / `rudder_pct`
    （`/state` 的 `"aileron, %"` 等，−100..100，**1% 量化**）
  - 俯仰配平量：`trimmer`（`/indicators`，−1..1）
  - 舵面指令轴：`stick_ailerons` / `stick_elevator` / `pedals`（`/indicators`，−1..1，
    与上面三个同源同量，但**精度高一个数量级**：0.001 级）
  - 机型不提供某字段时**整条省略**，解析侧得到 `None`；不写 0 —— 0 会被读成「舵面在中立位 / 配平归零」
- **代价（真实日志实测）**：样本行 412 B → 513–543 B（**+25%…+32%**，看数值位数）；
  27.5 分钟一局 33.9 MB → 约 43–45 MB
- **不出「操纵输入 vs 舵面」报告页**：实测证明这个差值不存在，见下

### 实测结论（2026-11-27，F-16C Block 52，约 2 500 组样本）
- **`stick_*` 不是原始杆量，是「杆 + 配平 + 增稳」后的最终指令**：打入 `trimmer = +0.0875` 后
  松开杆，`stick_elevator` 仍是 `+0.087`、`elevator, %` 跟着变 `+9`，三者恒等
- 三轴比值 `舵面 / (杆量 × 100)` 中位：副翼 **1.000**、升降 **1.000**、方向 **1.003**；
  互相关 0.999，最佳移位 **0 个样本**（分辨率 22 ms）
- 所以 8111 不暴露原始杆量，「输入 − 舵面」恒为 0，没有配平/SAS/限幅可拆 —— 报告页砍掉
- **仍然记 `stick_*` 的理由只有一个：精度**。`elevator, %` 是 1% 整数（0 / 7 / 100），
  `stick_elevator` 是 0.001 级连续值，同一物理量的细粒度版本，适合看小幅修正
- 另记：`stick_ailerons1` 与 `stick_ailerons` 在 336 条样本里完全一致；`pedals1…8` 同值，
  带后缀的不是第二套输入

### 修复
- **进程退出时多出一个空壳录制文件**（665 B / meta + 1 条样本 + end，只存在 40 ms）：
  主循环先摘掉记录器、后停轮询，中间轮询线程还会再投一帧有效快照，把记录器重新拉起来。
  改成**先 dispose 遥测、再收录制器**。实测改前跑一次必出空壳，改后连跑两次都没有。

### 已知限制
- `/indicators` 每两轮拉一次并复用缓存，`trimmer` / `stick_*` 最多滞后一个轮询周期
  （实测 state 约 50 Hz / indicators 约 25 Hz）
- ★ `trimmer` **只在关掉「航电增稳 / 教练模式」时才有值**：开着时 WT 由教练系统自行配平，接口恒报 0
  （实测连采全 0；关掉后立刻变成 +0.0721 并稳定保持）。所以 0 = 这局没有配平在生效，不是字段坏了。
  对默认开着增稳的玩家，这个字段基本恒为 0 —— 想要人工输入痕迹只能看 `stick_*` 的细粒度变化
- `.wrpl` 回放（`wrpl-acmi` → ACMI）不输出舵面/配平字段，该来源无法做这类分析
- A-10 系列的分裂副翼（deceleron）让 `airbrake, %` 跟随副翼，记录舵面时该机型需单独判断
- 地面静止时 `AoS, deg` 是垃圾值（实测 −81.8），与既有「地面 AoA/AoS 不可用」的判定一致

### 验证
- HUD `selftest` 550 PASS（+15：舵面/配平/指令轴解析、缺键与 null 值都不得兜底成 0、三类数据互不顶替；
  recorder 写盘带 7 字段 / `schema`=2 / 缺字段整条省略）
- FlightLog `selftest` 936 PASS（+11：schema 2 解析、缺键 None、不进图表、不生成舵面页）
- 端到端：把一局真实录制（A-10，74 样本，含 1 条截断尾行）转成 schema 2 后过 FlightLog ——
  `--summary` 正常、HTML/PDF 正常、`--mfd-json` 仍输出 schema 1（MFD 不受影响）
- 现场：本机 8111 实测 7 个键全部存在（F-16C），舵面 −100…+100 全程可采
- 录制端闭环（真实对局）：12 秒 504 样本 `trimmer` 504/504 有值（+0.0720 恒定）、`elevator_pct` 恒 +7；
  10 秒 382 样本 7 字段全部 382/382 有值

## v0.5.9（2026-11-26）— 隐藏状态机、按键防抖、友军标记分层

### 修复（issue #2）
- **记分板切换反转**：去掉 180/200 ms 的切换冷却，Z / V / TAB / H 统一走 `ToggleEdge`
  （按下边沿 / 两次轮询之间的短按都算一次；按住不放不重复触发）。快速连按不再出现
  “游戏已关记分板、HUD 还隐藏”或“瞄准布局/视角切换反转”。
- **HUD 隐藏统一成状态机**：`HudHideState` 每帧扫描聚合，任一来源为 true 即隐藏；
  来源互相独立，释放一个不会误放行另一个：
  - P0 手动隐藏（长按隐藏键 U）
  - P1 座舱/机头视角隐藏（V）与 Esc 重置触发器本身
  - P2 地图（M，按住）、记分板（TAB，切换）
  - 地面静止自动隐藏不进状态机，仍按每帧条件判断
- **Esc 重置（新增可配置键 `hideResetKey`，默认 ESC）**：只清 P2（地图/记分板），
  P0/P1 不动；没有可清状态时不动作，不干扰游戏 Esc 菜单。轮询边沿，不注册热键。
- **F5** 升级为“清全部隐藏状态”（含 P0/P1）+ 视角归零；失焦 / 换局自动清全部，
  防止松键丢失后状态卡死。
- **打开记分板后 HUD 又自己冒出来**：`armed` 不再包含光标启发式（`cursorOverlayMode`）；
  打开记分板时游戏显示光标，原来会让 `armed=false` 清掉记分板隐藏状态并让 Tab/Esc 失灵。
- **友军标记重叠**：方位接近的友军三角 + 距离自动分层（最多 4 行，行距 2.6°，
  超出屏幕的少画），数据来源/数量/格式不变。

### 调整
- **编队开关联动**：`编队辅助` 是总开关；`只显示编队` 仅在辅助打开时生效，
  辅助关闭时勾选值保留但失效（HUD 恢复完整显示），重新打开辅助后恢复。
- **地图最近友军 · 无链路**：数据链开关关闭时不显示该行；行位置上移到 `+4.9°`，
  不再与「左转 / 右转」引导大字重叠。
- **Steam 新版覆盖层检测**：新版覆盖层不创建独立窗口，窗口枚举无效；改用光标启发式——
  本次飞行曾连续隐藏光标 ≥2 s、之后持续可见 >900 ms 即判定覆盖层打开并隐藏 HUD。
  窗口化玩家光标一直可见，不会误触发。
- 验证：HUD `selftest` 535 PASS；FlightLog `selftest` 925 PASS。

## v0.5.8（2026-11-25）— PDF 封面与页码统一

### 新增
- 完整 PDF 的**第 1 页为封面**，版式与 PNG「复盘卡」完全一致（复用同一 SVG 画法）：
  - 屏幕浏览不显示封面（不占翻页、不影响页号记忆）；
  - 打印 / A 预生成 / B 浏览器内导出都包含封面，顺序「封面 → 9 页内容 = 10 页」；
  - 封面跟随「保留批注」开关切换 annotated / clean 卡。
- B 路径进度改为 1/10…10/10，保存设置页文案更新为「10 页 · 档案纸（封面 + 9 页内容）」。

### 调整
- 完整 PDF 页码统一为 **10 页制**：封面 `SHEET 01/10`；内容页打印/PDF `SHEET 02/10 … 10/10`；
  屏幕保持 `SHEET 01/09 … 09/09`；PNG 复盘卡仍是 `SHEET 01/01`。
- 实现为页脚双 span（`.bp-sheet` 屏幕 / `.bp-sheet-print` 打印），`@media print` 与 B 的 `.pdf-capture` 共用规则。

### 验证
- FlightLog `selftest` 925 PASS；A 预生成 PDF 10 页页脚逐页核对 `01/10…10/10`；B 打印态同样。

## v0.5.7— 网页端 Es 断崖高亮减淡

2026-11-25

### 调整
- Es 断崖「曲线加粗标红」在**网页端**减淡减细：颜色 `#E03A2F` → `#FF7A6B`，线宽 5.0 → **2.6 px**，
  不透明度 0.95 → **0.62**，端点圆点 3.2 → 2.0 px；不再压住曲线。
- 打印/PDF/复盘卡保持深红加粗（4.2 px）不变，导出效果不受影响。

## v0.5.6— 轮询线程修复、Es 断崖高亮、PDF 直接下载

2026-11-25

### 修复
- **8111 轮询线程 5 项加固**：
  1. 录制启停不再占轮询锁（`Stop` 锁外执行），`Cleanup` 移后台线程；
  2. `StreamWriter AutoFlush=false`，保留 100 行/1 s 批量落盘；
  3. `/state` 失败时不再用旧 `/indicators` 拼无效快照；
  4. interval=0 时加 15 ms 最小周期，避免本地 100+ Hz 空转（实测 57–62 Hz）；
  5. gap 判定改用单调 `ElapsedSeconds`，系统时钟跳变不再误报。
- **PDF 导出**：
  - 有 Chrome/Edge 时预生成矢量 PDF（9 页，约 6.5 s），http 打开报告时「导出 PDF」直接下载；
  - **file:// 下自动走浏览器内生成（jsPDF + html2canvas，约 22 s，真下载）**，不再只弹打印；
  - 每份报告内联约 551 KB vendor（MIT，含许可证），HTML 约 3.9 MB。
- **Es 断崖改为曲线加粗标红**：不再画斜纹带/括号，直接把 `[t0,t1]` 段的 Es 曲线叠为红色加粗（屏幕 5px / 打印深红 4.2px / 复盘卡蜡笔红），标注与 legend 保留；区间口径保持 30% 双侧、最长 10 s。

### 验证
- HUD `selftest` 501 PASS；FlightLog `selftest` 901 PASS；CDP 24/24（file:// B 分支真下载 9 页、http A 分支直下、高亮与开关联动、打印 WYSIWYG）。

## v0.5.5— 曲线可手动显示/隐藏

2026-11-25

### 新增
- **图例即开关**：点击图例隐藏/显示对应曲线（曲线、面积、断口桥、批注圈、批注对照行联动）；
  隐藏项变灰 + 划掉；双击图例 = 只看这一条（再双击恢复）。
- **每页独立**，状态存 `localStorage`（键 `wtflightlog:<日志文件名>:p<页号>`），重开保持；
  存储不可用时自动退化为内存，不影响功能。
- **默认隐藏清单**（减少画面噪音）：速度页 Mach、姿态页 Roll rate、高度页雷达高度；
  其余页面默认全部可见。
- 每张图右侧工具条：`全部显示` / `仅看主线`（恢复默认清单） / `重置`（清记忆回默认）。
- 图例支持 Tab 聚焦、Enter/Space 切换；`@media print` 下工具条与隐藏曲线都不打印（PDF 所见即所得）。
- PNG 复盘卡是独立静态图，不受页面开关影响。
- 验证：FlightLog `selftest` 797 PASS；headless CDP 32/32（默认隐藏、点击切换、localStorage、solo、打印态、9 页无溢出）。

## v0.5.4— 跳过全 0 快照、曲线辨识度、文案清理

2026-11-25

### 修复
- **全 0 快照不再写进记录**：8111 掉线/冻结时返回 `valid=true` 但速度/高度/油量/航向/姿态全 0
  且 `inflight=false` 的快照，现在视为无效并跳过（连续 2 帧确认，单帧抖动会补写）；
  真实地面静止不会被误杀；跳过期间 >1 s 仍写 `gap` 事件。
  日志：`record: skip zero snapshot`，之后每 5 s 汇总一次 `record: skip zero xN`。
- **速度页 / 姿态页曲线可分辨**：颜色 + 线型双编码
  - 速度：IAS 实线青、TAS 长虚线橙、Mach 点线紫、平均速度短虚线灰
  - 姿态：Pitch 实线蓝、Bank 长虚线橙、Roll rate 点线红（接入原本没画的 `roll_rate_dps`）
  - 图例改为与曲线同色/同 dash/同线宽的线段；6 套主题与打印态都适配
- **文案**：
  - 高度页：「气压高度 （实线）+ 雷达高度（虚线）」
  - 比能量页：「Es = 高度 + 速度² / 2g（米）」
  - 能量变化率页：「绿色 = 获得能量，红色 = 损失能量（m/s）」
  - 页眉删除「主题 …」，不再显示当前主题名
- 验证：HUD `selftest` 494 PASS；FlightLog `selftest` 770 PASS。

## v0.5.3— 数据中断可诊断、轮询独立线程

2026-11-25

### 修复
- **记录文件出现大量采样空洞**（某局 104 s 内 43 处 >0.2 s、8 处 >1 s，最长 2.66 s）：
  - 8111 轮询从覆盖层渲染循环拆到**专用后台线程**（AboveNormal），渲染卡顿不再制造采样空洞；
  - 每 5 s 输出 `poll: hz=.. p50/p95/p99/max .. errors=..` 轮询延迟日志；
  - 新样本与上一条间隔 **>1 s** 时写 `event kind:"gap"`（带 `gap` 秒数）并打 `record gap ...` 日志。
- **报告不再用直线假装连续**：
  - 曲线改**三次贝塞尔平滑**（防过冲），相邻样本间隔 **>1 s 实线断开**；
  - 断口用**虚线贝塞尔桥**连接，并画淡灰斜纹中断带；
  - 图下 legend 增加 `GAP 数据中断 1.87s · T+00:06`；
  - 概览页新增 `数据完整性：2088 样本 / 43 空洞 / 最大 2.66 s（>1 s 中断 8 处）`（空洞 = 间隔 >0.2 s）。
- `gap` 是录制诊断事件，不进 MFD 事件轴（MFD 保持简化版）。
- 验证：HUD `selftest` 486 PASS；FlightLog `selftest` 688 PASS；真实问题文件出图核对。

﻿## v0.5.2— 击落事件

2026-11-25

### 新增
- **飞行记录写入击落事件**：HUD 识别到「自己击落了谁」时写一行
  `{"type":"event","kind":"kill","utc":"...","target":"<被击落目标名>"}`
  （依赖配置里的「玩家昵称」，与死亡/复活事件互不影响；`target` 为空时不写该字段，
  旧工具/旧日志解析无感）。
- **FlightLog 报告画「击落」**：事件竖线新增 `KILL`（青绿/蓝，六套主题各自取色，和 DEATH 红区分），
  **每页都画**；图下 legend / PDF / 复盘卡 `ANALYST REMARKS` 增加
  `KILL 击落 <target> · T+mm:ss`（编号顺延在数据批注 / DEATH 之后，不与 5 条数据批注冲突）；
  事件时间线条也带目标名。`kill` 不切架次、不参与数据批注与死亡窗口统计。
- **`--mfd-json`**：`events` 里的击落事件可选带 `target` 字段（`schema` 仍为 1；
  HUD 的 MFD 解析忽略该字段，MFD 图表 / 页面不变）。
- selftest：HUD **475 PASS / 0 FAIL**，FlightLog **641 PASS**；版本 0.5.2。

## v0.5.1— 修复部分用户 HUD 启动后不显示

2026-11-23

### 修复
- **部分用户启动后 HUD 不显示（F10 也无效，旧版本正常）**：0.4.39 起加入的覆盖层检测在两处过于激进：
  1. Steam 检测把 `steam`/`steamwebhelper` 等 **Steam 客户端**窗口也算作游戏内覆盖层；
  2. 光标启发式（飞行中光标持续可见 900 ms）会把 HUD 整个隐藏。
  两处都会让 `wantVisible` 长期为 false，而 F10 只切换 `show`，所以按 F10 没有反应。
- 现在：
  - Steam 检测只认 `gameoverlayui` 进程（以及游戏窗口里的子浏览器窗口）；
  - 光标启发式只用于**释放光标 / 暂停热键**，不再隐藏 HUD；
  - 新增紧急开关 `WTHUD_NO_OVERLAY_DETECT=1`，可彻底关闭覆盖层检测。
- selftest 472 PASS / 0 FAIL；版本 0.5.1。
## v0.5.0（2026-11-18）— 正式发布

本版把 0.4.39 之后的编队反馈、飞行数据记录、MFD 内置日志分析和独立分析工具合并为正式版。

### 编队
- 长机端只显示「编队完整 / 僚机未到位」；长机不再需要填写队形（入口被拦截）。
- 到位/掉出门槛可调，排在编队页末尾；垂直门槛固定 10/20 m，保持 2 s。
- 侧距/高度差带正负号（正=右、负=左、0=尾随），侧位只读自动判定。
- 近距 <100 m 水平位置改用本机 map_obj，高度仍走数据链；间距/后距下限 25 m。
- 僚机呼号（数据链第 14 段）；飞行记录中的死亡/复活/换机型事件。

### 面板
- HUD 不再遮挡面板；文本输入页与数值页交互统一；队形页去重。
- 面板可拖动、位置记忆、紧凑模式；NVIDIA/Steam 覆盖层不再误隐藏 HUD。

### 飞行数据记录
- 诊断页开关 + 保留条数；自动按对局起停，复活不中断；JSONL 存在 exe 旁 `recordings/`。
- 雷达高度单位按机型设置（米/英尺），修正公制座舱机型偏低 3.28 倍。
- 死亡识别优先用 8111 `/hudmsg` 击落/击毁/坠毁消息（需填「玩家昵称」），昵称留空时退回 valid 判断。

### 分析工具 FlightLog（独立 exe）
- 翻页式 HTML 报告（概览/速度/高度/比能量/能量变化率/Vy/AoA+Ny/姿态），速度页可设范围求平均。
- 直接导入 `.wrpl` 回放：调用 `wrpl-acmi.exe` → 列出玩家多选 → 同款报告（标注为估算数据）。
- 报告/缓存改为 exe 相对目录；随包附 AGPL 许可证、源码包与第三方声明。
## v0.4.47— 报告/缓存路径改为相对 exe

2026-11-18

### 变更
- **FlightLog 不再把报告写到 `%LOCALAPPDATA%`，ACMI 缓存不再写到 `%TEMP%`**：
  - 报告 → `FlightLog.exe` 旁边的 `reports\`（不可写时才退回用户目录）
  - 回放 ACMI 缓存 → `FlightLog.exe` 旁边的 `cache\acmi\`（可用 `FLIGHTLOG_CACHE` 覆盖）
  - MFD 调 FlightLog 的中间 JSON → `WtHud.exe` 旁边的 `cache\`
- `launch.py` 去掉写死的 `D:/C:/Program Files` 与「桌面\WtHud-发布」路径：
  - 记录目录只按 exe 旁边的 `recordings\` 查找
  - 回放目录优先 exe 旁边 `Replays\`，其次注册表里的 War Thunder 安装路径、Steam libraryfolders.vdf、`Documents\My Games`
- `selftest` FlightLog **338 PASS**、HUD **472 PASS**。
## v0.4.46— 修复 NVIDIA 覆盖层导致 HUD 启动即隐藏

2026-11-18

### 修复
- **一启动 HUD 就消失**：Steam 覆盖层检测把 `NVIDIA Overlay`（窗口类 `CEF-OSC-WIDGET`）也当成 Steam，
  于是启动后立刻判定“覆盖层打开”→隐藏 HUD 并停止光标控制，且不会恢复。
  现在只认 `steam / gameoverlayui / steamwebhelper` 进程，并显式排除 `nvidia` 与 `CEF-OSC` 类窗口。
- 日志里会出现 `steam overlay window: ...` 的误报已消失；selftest **472 PASS / 0 FAIL**。
- 版本 0.4.46。
## v0.4.45— 识别坠毁

2026-11-18

### 修复
- **坠毁没有死亡事件**：8111 `/hudmsg` 的坠毁文案是「`昵称 (机型) 已坠毁。`」（**没有击杀者**），
  与击落格式不同。`HudKillFeed.IsOwnDeath` 现在同时支持：
  - `killer (机型) 击落了/击毁了 自己 (机型)`（原有的被击落/被击毁）
  - `自己 (机型) 已坠毁。`（实测文案；兼容「坠毁了」「坠机」「crashed」）
  坠毁时返回空击杀者，记录器照常写 `death`。
- 实测抓取样例：`^DFCN^ ACCvTARDISdevice (F-15A) 已坠毁。`（含 WT 插入的零宽字符，清洗后匹配）。
- `selftest` **471 PASS / 0 FAIL**（新增 3 项坠毁断言）；版本 0.4.45。

## v0.4.44— 用 /hudmsg 识别自己的死亡

2026-11-18

### 改进
- **飞行记录的死亡事件优先用 8111 `/hudmsg` 击落/击毁消息判定**（复用现有 SPLASH 击杀播报的解析）：
  - 当设置里填了「玩家昵称」时，监听 `killer (机型) 击落了/击毁了 自己 (机型)` 消息；命中即写 `death`，
    不再依赖 `valid` 抖动，也不会被载入闪断误触发；
  - 复活仍由「恢复有效遥测 + 1.5 s」写 `spawn`；
  - **昵称留空时退回原来的 `valid` 判断**（无效持续 ≥1.5 s 才算死亡），与上一版行为一致。
- `HudKillFeed` 新增 `IsOwnDeath`（空中「击落了」+ 地面「击毁了」都认）；`HudMsgWatcher` 新增 `OwnDeath` 事件。
- 帮助文本更新（`help-desc` 版本 65），说明昵称同时用于 SPLASH 与飞行记录死亡识别。
- 版本 0.4.44；`selftest` 468 PASS / 0 FAIL（新增 5 项 IsOwnDeath 断言）。

## v0.4.43— 死亡/复活事件去抖

2026-11-18

### 修复
- **MFD 图表上死亡和复活竖线重叠**：载入/切场景时 `valid` 会闪断 0.1–0.5 秒，旧记录器把它当成死亡，
  每次写出一对 `death`+`spawn`，两条线几乎重合。
  - 记录器：`invalid` 持续 **≥1.5 s** 才写 `death`（时间戳取无效起点），恢复有效才写 `spawn`；
    不再产生成对的假事件（新记录生效）。
  - 图表：兼容旧日志，`death` 与 `spawn` 相距 **≤2 s** 时只画复活线，避免重叠（旧文件也能正常看）。
- 版本 0.4.43；`selftest` 463 PASS / 0 FAIL；已用多架次样例出图复核（只剩单条“复活”线）。

## v0.4.42— 修复「记录」列表空

2026-11-18

### 修复
- **「记录」模块列表永远为空**：`EnterFlightLog` 创建 `FlightLogListPage` 后没有调用 `Build()`，
  而列表只在 `Build()` 里扫描 `recordings/*.jsonl` → 目录里有记录也显示「recordings 目录里没有 .jsonl 记录」。
  现在创建后立即 `Build()`；`mfdpreview flightlog` 已复核能列出 9 个真实记录。
- 版本 0.4.42。

## v0.4.41— MFD 内置飞行记录分析

2026-11-18

### 新增
- **MFD 内置飞行记录分析（记录 / FLIGHTLOG）**：主菜单新增「记录」模块，直接在面板里看 HUD 自己录的飞行记录。
  - **列表页**：扫 exe 同目录 `recordings/*.jsonl`，按修改时间倒序（最多 30 条，每页 10 条）；
    UP/DOWN 选择（选中项跨页时页码跟随）、PAGE 翻页、CONFIRM 分析、BACK 回主菜单。
  - **图表页**：**左侧约 62% 折线图 + 右侧约 38% 统计卡**，每页一个主题，左右（PAGE）翻页：
    速度（IAS/TAS）、高度（气压/雷达）、比能量 Es、能量变化率 dEs/dt、垂直速度 Vy、
    迎角与过载（AoA 左轴 + Ny 右轴）、姿态（俯仰左轴 + 坡度右轴）。
  - **右侧统计**：速度页 → 最大/平均 IAS、最大/平均 TAS、最大 Mach（另加去尖峰最大 IAS）；
    高度页 → 最大/平均高度、高度范围；能量页 → Es 范围、能量变化、平均/最大/最小 dEs/dt；
    Vy 页 → 最大爬升/最大下降/平均；迎角页 → 最大/平均 G、最大/平均迎角；
    姿态页 → 最大/平均 G、最大迎角、俯仰范围、最大坡度。
  - **不做手动时间范围**：平均速度/高度直接用 FlightLog 写进 JSON 的 `avg_*`（工具侧已自动剔除
    「死亡前 10 秒」样本，且只在死亡前 30 秒窗口内按 MAD 3σ 判尖峰；窗口外的机动峰值不受影响）；
    JSON 里没有的平均 G / 平均迎角 / 平均 dEs/dt 用同一套规则从序列复算，口径与 JSON 的
    `avg_filter`（含 `spike_window_s`）一致。
  - **多架次**：UP/DOWN 切换 `flights[i]`；**事件竖线**标出 death（琥珀虚线）/ spawn（绿点线）。
  - **桥接 FlightLog.exe**：先找 exe 同目录，再逐级向上找 `tools/flightlog/dist/`；
    `--mfd-json <log> --out <temp>`，`CreateNoWindow`、15 s 超时、System.Text.Json 解析，
    按「路径 + 大小 + mtime」缓存（记录还在增长时不会拿到旧结果）；失败显示 toast，
    schema ≠ 1 一律提示「数据版本不兼容 / 请更新 FlightLog」。
  - **单位跟随设置**：km/h ↔ kt、m ↔ ft、m/s ↔ ft/min 只影响显示，数据恒为公制。
  - 图表配色沿用面板主题（主曲线绿、次曲线琥珀、事件竖线用同一语义色）；不新增任何可调设置。
- `mfdpreview` 新增视图：`flightlog`（记录列表，第 4 参数可给测试目录）、
  `flightlog-speed` / `flightlog-energy` / `flightlog-alt` / `flightlog-des` / `flightlog-vy` /
  `flightlog-aoa` / `flightlog-attitude`（用 `tools/flightlog/out/mfd/*.json` 样例直接出图，
  第 4 参数可给样例路径；`WT_FLIGHTLOG_FLIGHT=2` 可定位到第 3 架次）。
- 面板帮助：`help-desc` 新增「记录」页说明（版本 63 → 64）；`L10n` 新增中英文案 62 条。
- `selftest` 新增 33 条：JSON 解析/schema 兼容性、进程参数、记录列表排序与上限、错误文案、
  像素映射（时间 → 横轴 / 数值 → 纵轴 / 退化区间）、平均过滤（死亡窗口）、
  7 个主题的标题/统计标签、统计值来自 `avg_*`、单位换算、62/38 布局与轴留白，共 **463 PASS / 0 FAIL**。
  - 另有一条默认跳过的端到端检查：`WT_FLIGHTLOG_E2E=1` 时真跑一次 FlightLog.exe（发布前用）。

### 说明
- 需要 `FlightLog.exe`（发布包与 WtHud.exe 同目录）。没有时面板提示「未找到 FlightLog.exe」，
  不影响 HUD 其它功能。
- 记录尾部的地面/机库样本可能单独成为一个很短架次；图表照实显示，不做过滤。

## v0.4.40— 飞行数据记录

2026-11-17

### 新增
- **飞行数据记录（只本机，自动按对局）**：诊断页新增开关 `记录飞行数据`、`记录保留条数`（默认 20）。
  - 开启后，第一次拿到有效遥测自动开始；**只有 5 秒没有新数据包才结束**（写 `end`），退出程序时补写结尾。
  - **复活模式**：玩家死亡不停止记录，只写一行 `event/death`；复活写 `event/spawn`，复活换机型写 `event/vehicle_change`，
    同一个对局文件继续；每条 sample 都带 `vehicle`，可以分辨复活后换了什么机型。
  - 文件写到 exe 同目录 `recordings/wtlog-yyyyMMdd-HHmmss-<机型>.jsonl`，JSONL：首行 meta、逐帧 sample、
    事件行、结尾 end。
  - 每帧记录本机：IAS/TAS/Mach、气压高度、雷达高度（有则）、Vy、AoA/AoS、Ny、滚转角速度、航向、
    估计姿态 pitch/bank/来源/置信度、起落架/襟翼/减速板、油量、机型。
  - **按当前遥测速率**记录（约 25 Hz，只在新快照到达时写一行，不重复渲染帧）；不涉及编队/数据链。
  - 保留策略：最多保留 `记录保留条数` 个文件，超出删除最老的（文件名带时间戳，按名称排序）。
  - 写盘在独立线程 + 有界队列，主循环只入队；磁盘慢时丢弃最旧行，不阻塞 HUD。
- 诊断页：2 行新设置；`help-desc` 新增 2 条帮助（版本 62）。`selftest` 新增 4 条（保留策略 3 + JSONL 端到端 1），
  共 **429 PASS / 0 FAIL**。

### 修复
- **雷达高度单位随机型**：8111 的 `radio_altitude` 用的是**座舱仪表单位**，不是固定英尺——JH-7A 等中苏机型是米，
  A-10/F-16 等美英机型是英尺。之前一律 ×0.3048，导致公制座舱机型（如 JH-7A 座舱显示 700 m）HUD 只显示 200 m。
  现在解析层保留原始值，按设置换算成米；面板「雷达高度」下方新增 `雷达高度单位：米/英尺`，**按机型记忆**（默认米）。
  PULL UP / RA 带 / 记录器都使用换算后的值。

## 未发布（v0.4.39）— 编队反馈第一批

2026-11-15

### 调整
- **长机端只显示「到位 / 未到位」**：不再显示僚机掉队多少米、冲出、偏离站位、数据错误、掉线秒数。
  长机主状态：全部到位 → `编队完整`，否则 → `僚机未到位`；僚机表每行只有 `到位 / 未到位`。
  （飞行员反馈：长机只需要知道能不能开始机动，不需要看每架的偏差细节。）
- **到位 / 掉出门槛改为开发者定死的米数**（飞行员反馈：容差不该让用户设）：
  - 到位：水平 ≤ 15 m 且高度 ≤ 10 m（+ 站位容差角度、保持 2 s）
  - 掉出：水平 > 30 m 或高度 > 20 m
  - 编队页原来的「完成误差 % / 掉出门槛 %」输入行改成只读的「到位门槛 / 掉出门槛」；
    `hud-config.json` 里的 `formationDonePct / formationDropPct` 保留但不再参与判定（配置兼容）。
  - 判定余量行改为显示固定门槛 + 链路一拍延迟，不再有 ✗（固定门槛下高速时延迟必然大于门槛，只作参考）。
- `selftest` 425 PASS / 0 FAIL（原 426：删了百分比门槛的 2 条断言，新增固定门槛/二值状态断言）。
- **侧距/高度差改为带正负号的输入**：侧距正 = 长机右侧、负 = 左侧、0 = 尾随；高度差正 = 比长机高。
  「侧位」变成只读项，由侧距符号自动判定（左/尾随/右）。配置迁移到 `formationModel = 4`
  （旧配置一次性把 `侧位 × 横偏` 折算成带符号值）。报文仍按「侧位 + 绝对值」发送，老版本互通。

- **面板可拖动 + 记忆位置 + 紧凑模式**（编队时别再挡视线）：
  - 右键/中键按住机框（屏幕玻璃以外的区域）拖动；松手记录位置，SAVE 后持久化（`mfd.panelX/panelY`）
  - 「紧凑面板」开关（面板设置页）：约 0.62 倍、默认贴屏幕右下角，重新打开面板生效
  - 左键仍用于机框上的实体按键，屏幕内的行/按键逻辑不变

- **近距只用高度差**：僚机与长机水平距离 < 200 m 且目标来自数据链时，HUD 不画水平引导
  （站位/距离/油门建议），只保留高度差，提示「近距 · 仅高度 · 目视编队」。
  4 Hz 链路一拍 35 m 级误差，近距水平量不可信，目视更稳。

### 待办（同批反馈的剩余项）
- 僚机自填呼号（替掉 W1/W2/W3），需要报文追加字段
- 长机端已拦掉队形/僚机参数入口（提示「由僚机各自填写」）；呼号仍待做

## v0.4.38 — HUD 布局微调：各仪表块可单独移动与缩放（预发布）

2026-11-15

### 新增
- **俯仰梯偏移**（显示页）：俯仰梯、地平线、机头基准线一起上下平移（±8°，向上为正）。
  只平移不缩放，机头基准线对准的刻度仍是当前俯仰、读数不错；代价是平飞时 0° 线与真实地平线
  错开这个量（瞄准布局按 Z 本来就会压 5°，已接受过这个代价）。偏移**叠加**在瞄准布局的自动下压上。
- **仪表块布局微调**（显示页 → 布局微调二级页）：每个块独立调「水平 / 上下偏移 + 字号缩放」，
  覆盖速度带、高度带、航向带、数据块、导航行、构型提示、编队块。偏移单位是度，字号是无量纲倍数，
  默认全 0 / 1.0 = 和以前完全一样。
- **数据块与带子下沿解耦**：以前数据块 `y = 带子下沿 + 1.6°`，下移速度带会把它一起拖走；
  现在它的上下偏移是独立的，两者真正分开。
- 只给**仪表家具**开调节：俯仰梯/地平线/FPM/坡度尺/转向带这些要和真地平线对齐的元素**没有**缩放/偏移入口
  （俯仰梯只给了整块平移，因为平移不破坏 1°=1°）。
- 预览新增 `WT_PREVIEW_LADDEROFF`、`WT_PREVIEW_LAYOUT` 两个环境变量，出样张时直接看偏移/缩放效果。

### 说明
- 偏移与字号在每帧从配置同步、当场生效（不用重启）；偏移夹到 ±8~12°、字号夹到 0.8~1.5，
  手改 json 写成夸张值也会被夹回，不会把块推出屏幕。
- **位置偏移只在普通模式生效**：按 Z 进瞄准布局时平滑归零，块回到瞄准布局默认位置 —— 瞄准布局已把
  带子外推到 19°、航向带到 19.5°，再叠加用户偏移会把块顶出屏幕。字号缩放两种模式都生效（只变大不位移）；
  俯仰梯偏移维持「叠加瞄准布局」的独立决策。
- 配置新增 `layout` 子对象 + `ladderOffsetYDeg`；旧配置缺键 = 全默认，无需迁移。
- 自检 421 → 426（+5：俯仰梯偏移、布局默认值、clone 独立、速度带水平偏移、瞄准模式丢弃位置偏移、瞄准模式保留字号）。

## v0.4.37 — 单位制：km/h ↔ 节、米 ↔ 英尺（正式版）

2026-11-15

### 新增
- **速度 / 高度距离两个独立单位开关**（面板「显示」页顶部）：`km/h ↔ 节`、`米·公里 ↔ 英尺·海里`。
  和游戏里一样分开设置 —— 飞英尺的老玩家不一定想用节。
- 只改显示与输入：内部状态、判定阈值、数据链包、`hud-config.json` 永远是公制。切回公制零漂移，
  也不会和没开英制的僚机对不上。
- 英制刻度不是把公制刻度换算成 27、54、81 这种读不顺的数字，而是**重新生成在整数节 / 整数百英尺上**：
  速度 25 kt 一格（主标 50）、高度 250 ft 一格（主标 500）。公制分支代码路径不变。
- 距离 ≥1 NM 用海里、以内用英尺；`V/S` 与编队爬升率换 ft/min。
  单位后缀按场景分：**普通模式不标**（单位制是玩家自己设的，数字即口径）；**引导模式（编队）标**，
  因为那边屏幕上只剩几个读数，没有别的参照：`V/S +2441 ft/min`、`ACC +2.4 m/s²`（ACC 不换算，两种单位制都是 m/s²），
  爬升引导行同样带单位（`↑ 390 ft   886 ft/min`）。
- 面板 13 个带物理单位的数值行跟着换算；手输按当前显示单位解释（英制输入 `500` = 存 152.4 m），
  上下限仍按公制夹取。步长换算后对齐到 1/2/5×10ⁿ，不会出现「+2.7」这种点不圆的步进。
- 预览新增 `WT_PREVIEW_UNITS="kt,ft"`，出样张时直接检查英制排版。
- **面板缩放**（面板页，5 档 100/90/80/70/60%）：相对自动尺寸缩小，自动值仍是「铺满工作区 92%」。
  没有做「放大」档 —— 自动值已经贴边，实测 ×1.2 会渲出 1920×1536 顶出屏幕；放大改由**底图分辨率**解决：
  `MaxFitFor = 底图宽 / 1330`，1x 底图封顶 1.0、2x（4K）底图到 2.0，换图即解锁且不需要改代码。
  打开面板时控制台打印 `panel: WxH fit=… (bezel …px, scale …, max …)`，便于现场判断。

### 修复
- **`G` / `%` 六行手输静默失效**：手输初值原来是从显示串上 `TrimEnd('X','x','M','s','k','m','h','/','p','°',' ')`
  剥单位，白名单里没有 `G` 和 `%`，缓冲变成 `3.0G` / `10%` → `TryParse` 必然失败，而失败分支
  什么都不做：不写入、不提示、直接回列表。改为从数值本身取初值，并给解析失败补一条提示。

### 说明
- 不换算的量：马赫、G、`°`、`%`、`px`、`ms`、`ACC`（m/s²，工程读数）。
- 自检 354 → 407（+53）：换算常数、公制路径逐字符不变、面板往返与夹取、六行手输回归、
  以及公制/英制各实际渲染一次的文本断言。

# Changelog

> 首页只放这一页版本历史：每版一节，最新在最上面。
> 0.4.7 起由发布说明并入；0.4.6 及以前是逐版工程记录。

## v0.4.36 — 全项目体检：两个必修 bug、事件缓存、死代码（预发布）

2026-11-14

### 修复（真 bug）
- **「接收配置」页被缓存，永远不刷新**：面板的子页缓存只认 Key，而 `MfdItemsPage` 在构造时把
  条目绑死。第一次打开时没包 → 空态被永久缓存；之后有人广播，摘要写着 `● 1 个配置`，
  点进去还是空的。给 `MfdPage` 加 `NoCache`，接收列表与确认页每次进入都重建。
- **确认页同样被缓存**：Key 只含 IP + 节点号，对方改了队形再广播，点进去仍是上次那份档案，
  「导入」会把旧配置写进去。同样走 `NoCache`。
- **SAVE 静默失败 + 非原子写**：`SaveTo` 原先是 `File.WriteAllText` 加 `catch { }`。
  文件被占用 / 目录只读 / 磁盘满时按 SAVE 看着正常，重启全丢；写一半崩掉还会留下截断的 JSON。
  改为写 `.tmp` 再 `File.Replace`，失败返回 `SaveResult`：面板留在原地并显示
  「保存失败：没有写权限 / 文件被占用或磁盘只读」，命令行路径打到控制台。
- **地图停更时位置外推硬推 0.5 s**：`map_obj` 卡住（换局、8111 抽风）时 `Self` 停在旧值、
  年龄却一直涨，500 km/h 下会凭空偏移 69 m，恢复那帧又跳回来。上限收到 0.3 s，
  且年龄 > 0.6 s 直接不外推（数据已不可信，用原值）。
- **配置差异漏了「间距」**：两个预设四个数值恰好相同时，只有间距不同，导入会静默改掉它。
  差异表补上 `row.fSpacing`。

### 架构收口
- **`编队辅助` 与 `只显示编队` 拆成两个开关**。以前开辅助会顺手把 `FormationOnly` 也置上，
  于是「选个角色」= 整个 HUD 只剩编队信息；两件事共用一个开关，谁也不知道界面为什么变了。
  现在辅助只管引导，精简界面单独一行（默认关）。角色也不再动界面。
- **数据链开关的值列会说「重启生效」**：收发包线程只在启动时建一次，运行中改开关不生效。
  以前面板写「开」而实际没在监听 —— 队员说「我开了」对面却收不到，是最难查的假象。
- **相对方位公式去重**：地图友机列表原先内联了一份与 `FormationResolver.Relative` 相同的算法，
  改一处就会让两条路的方位悄悄分家。现在统一调用。
- **`Program.cs` 第一步拆分**：自检 1284 行移到 `Program.SelfTest.cs`（`partial`），
  主文件 6482 → 5197 行。断言输出逐行对比一致。
- 时间基准说明写进 `ResolveFormationTarget` 的注释：`nowS` 是遥测时基，包龄/地图年龄是墙钟，
  两套不能相减。

### 死代码清理
- 删除 12 个零调用方法：`ExtrapolateAttitude`、`WithFlaps`、`PresetRow`、`MfdTheme.PresetName`、
  `MfdTheme.Inset`、`MfdLayout.RectForSlot`、`MfdInputRouter.ReleaseSlot`、`MfdInputRouter.SelectedRect`、
  `ConfigSnapshots.History`、`AirframeDb.Ensure`、`OverlayWindow.AttachTo`、`OverlayWindow.SetCursorHoleAt`，
  以及随之失效的 `OverlayWindow._parent`、`MapData._lastSample`。
- 删除 20 个失效文案键（`row.leadMode`、`row.fBackM`、`row.formationLeadFeed`、`help.body`、
  `hint.nav/lang/help`、`opt.ias/mach`、`overspeed`/`aoaAlert`/`stallAlert` 等）与 3 条对应帮助条目。
- **保留** `MfdGeometry.Raw`：分析器报「从未实例化」，实际由 `JsonSerializer` 反射构造，删了就崩。

### 验证
- 自检 **354 PASS / 0 FAIL**（新增 11 条：缓存标记、角色不碰界面、间距差异、原子写/失败上报、
  数据链重启提示）。
- `formationsim` 与 0.4.35 外推组**逐行一致**（这次改动不碰制导）。
- 出图核对：编队页 10 行整页放得下；数据链页显示 `开 · 重启生效`。

## v0.4.35 — 位置外推：把「一包 250 ms」补回来（预发布）

2026-11-14

### 修复
- **链路位置和本机地图位置采样时刻不同，年龄差会直接变成距离误差。** 两个源都是 4 Hz，
  最坏相位差 250 ms：600 km/h 时 42 m。以前没修，所以僚机**实际站位比仪表显示的更靠后**
  （仿真：仪表说 400 m，真值 443 m），而「到位」判定用的就是这个偏了的数。
- 现在两边都按各自速度外推到同一时刻：链路速度由连续两包位置差分估（EMA 平滑），
  本机用 TAS + 航向，本机位置年龄取 `map_obj` 的刷新时间戳。
- 效果（`formationsim`，250 ms 延迟）：直线段真值从 **−443 恢复到 −400**，与无延迟基线逐位一致；
  转弯段内外圈误差减半（内圈 cross 185→75，不修则 55）。

### 仿真补了延迟模型
- `formationsim` 以前用真实位置，等于假设「瞬时知道长机在哪」——这正是这个偏差一直测不出来的原因。
- 现在默认按 250 ms 延迟跑（两个源取最坏相位）；`WT_SIM_LAT=0` 回到旧的理想化基线，
  `WT_SIM_NOCORR=1` 只延迟不修正，用来量差距。摘要头部会写明当前设定。

### 验证
- 自检 **343 PASS / 0 FAIL**（新增 6 条：一包滞后读成 365 m、外推回到 400 m、无年龄/无速度/封顶/NaN）。
- 仿真三组并排：无延迟 / 250 ms 外推 / 250 ms 不修；直线、转弯、三个站位全覆盖。

## v0.4.34 — 配置互传 · 角色行 · 连上谁 · 判定余量（预发布）

2026-11-14

### 新增：编队配置互传（独立端口 48018）
- **广播本机配置**：连发 3 包，对方在 48018 上收 —— **数据链没开也能收**，这是「新装机上线就能飞」的入口。
  队标不符的包直接丢（复用状态链那套机场锚点）。
- **接收配置**：数据链页 →「配置传递」→「接收配置」，值列出现 `● N 个配置`；进去是来源列表
  （昵称 · 机型 · 节点号），再进去是确认页：谁发的、什么角色、队形是什么、**会改你哪些项**。
- **导出/导入文件**：`.wtcfg`，一行文本；文件里不带机场锚点（换局换图必然对不上）。
- **只改草稿**：确认导入只写工作副本，仍需 SAVE 落盘 —— 别人一发就改掉你正在飞的设置是另一种事故。
- 同一来源只留最新一包（连发 3 包不会变 3 行），最多 4 个来源，30 s 过期。

### 新增：「角色」取代「长机模式」
- 编队页第 1 行 `长机 / 僚机#1 / #2 / #3`。**不是新字段**：读 `LeadMode + 编号`，写回也是这两个。
- 选僚机#N 连带写好：辅助开、数据链开、编号=N、套「梯队·N」预设。
- **只在角色值变化时套队形** —— 手调过数值再回来看一眼角色，不会被重置。切长机不动队形。

### 新增：僚机侧「连的是哪个长机」
- HUD 一行 `长机 #48213 · 0.2s`（>1 s 变琥珀），收敛阶段常驻、编队完成后 3 s 淡出、掉队立刻回来。
- 没有链路只有地图友军时写 `地图最近友机 · 无链路`，不再让人误以为是链路在起作用。
- 面板「当前长机」行升级：`#48213 · 角色/手填/唯一/最近 · 0.2s`（以前自动模式只写「未指定」）。

### 新增：判定余量 + 后距下限
- 队形页只读行 `判定余量 门槛 103 m / 延迟 35 m`：延迟 = 当前 TAS × 0.25 s，超门槛带 ✗。
- 后距下限 100 → **200 m**：再近的话链路延迟就已经超过完成门槛。

### 验证
- 自检 **337 PASS / 0 FAIL**（新增 16 条：角色三态、余量两态、配置包往返/清洗/应用/差异、端口切换、广播回退）。
- **真实 UDP 端到端**：本机起 ConfigLink，向 127.0.0.1:48018 发 3 包 → 收到 1 条、字段全对；
  再发一次仍是 1 条（去重生效）。
- 出图核对：编队页首行=`角色 僚机#2`、队形页=`判定余量 门槛 103 m / 延迟 —`、
  配置传递四行、接收空态、确认页（差异项改短名后不再压字）。

## v0.4.33 — 贴近飞行时「长机不在图上」不再闪（预发布）

2026-11-13

### 修复
- **两机离得很近时，提示「长机不在图上」一直闪。** 根因是地图判定只用了固定角度容差
  （25°）：40 m 处 25° 只有 17 m 横向余量，而 4 Hz 报文在 500 km/h 时就滞后 35 m。
  实测几何：真方位 20°、长机横向切过、滞后 35 m → 60 m 处的角度差正好 **24.6°**，
  贴着门限，噪声一抖就翻转；40 m 处 32° 直接被拒。所以贴得越近越容易闪。
- 判据改成**按米比**：把两边位置拆成横向 / 纵向两个轴，横向 120 m、纵向 180 m 起，
  再按距离的 15% / 20% 放宽。角度在这个尺度上本来就不是稳定量。
- **200 m 以内直接算看得见**：这个距离上地图图标可能因重叠而不画，而肉眼都看得见对方，
  「图上有没有」已经没有意义。
- 判定加 **0.8 s 锁存**：命中一次就保持 0.8 s，连续判不到才放掉。长机刚好压在 1 km 上时
  也不会逐帧翻转。

### 说明
- 这项只是「要不要用链路位置」的闸门，实际引导用的仍是链路位置 ——
  所以宁可放宽也不能抖：误放行的代价是一次规则松动，误拦的代价是仪表一直闪。
- 帮助文本（地图判定）同步成新容差，并写明 200 m 内与 0.8 s 锁存。

### 验证
- 自检 **321 PASS / 0 FAIL**（新增 7 条：无图标近距离、近距离角度抖动、210 m 处
  30° 也能认、远处隐藏长机不被近处僚机顶替、锁存三态）。

## v0.4.32 — 键位导入不再误报「文件里没有键位」（预发布）

2026-11-13

### 修复
- **导入 controls .blk 时会误报「文件里没有减速板/计分板键位」**。根因是三种不同的结局共用了一句话：
  以前只有「值被改动」才算导入成功，所以**文件里明明有、但两边键位本来就一样**时，也报「文件里没有」。
  重复导入同一份文件、或游戏里本来就是 H / TAB（= HUD 的默认值）的人，一导入就会看到这句。
- 现在分成四句：`已导入：减速板=B · SAVE 保存` / `无需修改：… 已是当前键位` /
  `… 只绑了鼠标/手柄，没有键盘键` / `解析到 0 个动作 · 确认选的是 controls .blk`。
  最后一句带解析到的动作数，文件选错（比如 machine.blk）一眼能看出。

### 顺带
- 解析器保留「动作存在但没有 keyboardKey」的条目（空数组），否则「只绑鼠标」和「没有这条动作」在代码里
  无法区分，提示只能二选一地瞎猜。
- 减速板有飞机 / 直升机两条动作（`ID_AIR_BRAKE` / `ID_AIR_BRAKE_HELICOPTER`）时，**取飞机那条**：
  以前是后写的覆盖先写的，直升机那条会把飞机的键位盖掉。
- 帮助页面同步说明四种提示的含义。

### 验证
- 用反馈者同款 `PCv5.blk` 实测：解析出 170 个动作，导入结果 `减速板=B、计分板=CTRL+N`；
  键位已是 B / CTRL+N 时输出 `无需修改`。
- 自检 **314 PASS / 0 FAIL**（新增 6 条：空条目保留、三种结局、鼠标only、飞机优先）。

## v0.4.31 — 地图判定的帮助措辞定稿（预发布）

2026-11-13

### 变更
- 帮助正文按作者给的措辞改写，警示单独一行：**★★ 在全真模式对局关掉此开关后果自负 ★★**。
- 去掉「（全真 1 km 外不显示友机图标）」这半句，正文压到四行，稳定装进帮助栏。

## v0.4.30 — 地图判定的帮助里加了免责提示（预发布）

2026-11-13

### 变更
- 「地图判定」的帮助正文重写：说明压短，**「关掉之后后果自负」放在正文中段**（不是最后一行）——
  帮助栏右侧高度固定、超长会直接截断，把警示塞在末尾等于大概率看不到。
- 警示内容：关掉等于用对方自报的坐标绕过游戏给的可见性，报文只有 4 Hz（1000 km/h 时滞后 70 m），
  读数偏了、队形散了与本软件无关。

## v0.4.29 — 设置改名「地图判定」并挪到数据链页（预发布）

2026-11-13

### 变更
- 原「只跟地图可见」→ **「地图判定」**，从「编队 → 僚机参数」挪到 **「数据链」页**（紧挨着「使用数据互联」）。
  它管的是数据链认出的长机要不要看地图，和数据链一起更好找；行为不变，默认仍是开。
- 长机模式下这一行变灰并显示「仅僚机」——它只影响僚机的水平引导。

## v0.4.28 — 「只跟地图可见」：不靠报文绕过全真的 1 km（预发布）

2026-11-13

### 新增
- **设置「只跟地图可见」，默认开**（当时放在编队 → 僚机参数，0.4.29 改名并挪到数据链页）。
  数据链认出了长机、但地图上没有这架友机时（全真 1 km 外不显示友机图标），**不给水平引导**，
  HUD 提示「长机不在图上 · 超出显示范围」。关掉之后才允许只用报文坐标引导，可超过 1 km。

### 为什么默认开
- 报文里带对方坐标，纯靠它确实能绕开游戏的可见性限制；但那既是绕规则，又吃 4 Hz 的延迟
  （1000 km/h 时位置差 70 m，越远角度越毛）。默认按游戏给的可见性来，想超再自己开。

### 判定方式
- 用**距离 + 相对方位**匹配地图友机（容差 500 m / 25°），不是逐帧比坐标 ——
  链路 4 Hz、地图刷新更慢，两边采样时刻不同，硬比坐标会一直对不上。

## v0.4.27 — 队标校验收紧：找不到机场也算异队（预发布）

2026-11-13

### 变更
- **锚点只取友军机场**：友军机场两边都永远可见，所以「我这边找不到这座机场」直接算异队。
  全真模式下敌方机场不点亮就不显示，靠这条把超距的敌方锚点拦住。
- **找不到也拦**：0.4.26 的「判不出来就放行」在事实层面留了个洞 —— 敌方报的机场我这边根本没有，
  于是被当成「校验不了」。现在「本机机场表为空」才放行（刚进图那几秒），其余一律按异队处理。
- 顺带修掉一个误伤：僚机飞过我没点亮的敌方机场时，锚点会锚到那座机场、被我判成敌人；
  改成只锚友军机场之后不会了。

## v0.4.26 — 异队过滤：机场队标对不上就不认这个节点（预发布）

2026-11-13

### 新增
- **队标锚点（报文第 13 段）**：每架飞机报出「离自己最近的机场的归一化坐标 + 在我眼里它是不是友军」。
  机场位置固定、两队看到的颜色相反，所以同一座机场在两边各有一个确定的颜色。
- **接收侧比对**：收到包后拿本机 `map_obj` 的机场表找同一座机场（容差 0.5% 地图边长），
  颜色相反 = 另一队 → **整包丢弃，不建节点**；同一 ID 若已经在表里，顺手踢掉，
  不让它在 3 秒超时线内继续出现在长机表和「在线节点」里。
- **面板可见**：数据链 → 链路状态新增「异队过滤」，显示累计丢弃包数与最近一次的时间。
  一直是「无」说明网段里只有自己人。

### 设计取舍
- **判不出来就放行**：刚进图时机场表还没读到、对方是老版本没发第 13 段 —— 都按「校验不了」处理，
  不会因为还没加载完就断链。
- **不封杀来源**：只丢当前包；同一台机器重开一局换了队，还能重新连上。
- **不做加密**：这条过滤解决的是「两队恰好在一个网段里互相污染」；
  有人用抓包工具偷看，属于对方的行为，不在本软件的责任范围内。

### 兼容
- 老版本收到第 13 段会直接忽略；新版本收到 12 段老包照收（校验不了 = 放行）。

## v0.4.25 — 队形模型重做 + 引导模式可切（预发布）

2026-11-13

> 从 0.4.19 到这里的全部改动。**预发布**：队形几何和爬升阶段的显示逻辑都变了，
> 建议先用自定义队形实飞一轮，再决定要不要打正式版。单机显示不受影响。

### 先说三件事

1. **队形只剩一套模型。** 以前「槽位」在具名队形里决定你站哪、在自定义里只是个编号，
   同一个词两个意思；「侧位」又只在自定义生效。现在统一成**四个数值**：
   侧位、侧位横偏、后距、站位高度。预设队形（梯队 / 纵队 / 菱形）退化成「填数按钮」。

2. **引导模式可以选了。** 一段式（默认）：圈、航向、距离、油门一起给；
   两段式：高度没到位时只留一条爬升率。之前的「先爬高度、别分心」保留成后者。

3. **老配置自动迁移。** 尾随距离并进唯一的后距，**当前站位一个数都不变**；
   原文件留一份 `hud-config.json.bak`。

### 队形

| 项 | 现在怎么算 |
|---|---|
| 几何来源 | 侧位 + 横偏 + 后距 + 高度，**只有这一套** |
| 斜距 | `√(横偏² + 后距²)`，面板只读值就是判定用的值 |
| 预设 | 一按把四个值填好，标签只是标签 |
| 改数值 | 立刻变「自定义」 |
| 切回自定义 | 还原套预设之前的那套数值（快照存配置里，重启不丢） |
| 编号 | 只是编号（W1/W2/W3），不参与几何 |
| 间距 | 每个预设各一份基准间隔，等比缩放整体，改它**不**退回自定义 |

- **修复：自定义侧位的判定基准。** 以前三个站位一律按「尾随距离」判，横偏一调大就会出现
  「长机显示到位、本机永远等不到编队完成」。现在按真实斜距判。
- **修复：自定义下三架僚机全报 W1。** 编号全程可用，长机那张表终于分得清谁是谁。
- **长机侧不再按僚机编号推站位**（编号已经不含几何），兜底状态机改用长机自己的配置。

### 引导

- **引导模式**：一段式（默认）/ 两段式。两段式的门槛仍是「高度到位门槛」，默认 30 m，
  退出用 60% 迟滞。
- **爬升显示距离**（只对两段式有意义）：`0` = 任何距离都显示（默认）、`-1` = 不显示、
  正数 = 超过这个距离才显示。
- 一段式下 PID 在爬升阶段照常积分，油门建议不再「场外冻结」。

### 兼容与迁移

| 变化 | 影响 |
|---|---|
| `formationRangeM` 并入 `formationStationBackM`（默认 370 → 400） | 尾随位不变；**切到左/右时斜距从 399 → 427**（150/400 的真实几何），想要 399 把后距改 370 |
| 新增 `formationVerticalFirst`、三个预设间距、四个快照字段 | 旧配置缺省即默认值，不用手填 |
| 首次启动迁移 | 原文件留 `hud-config.json.bak`；`formationModel` 从 0 一路升到 3，之后不再重复迁移 |

### 已知限制

- **未在游戏内验证多机行为。** 上面的结论来自自检（292 项）和编队仿真，真机还需要一轮。
- 长机那张表完全依赖僚机自报：僚机没开编队辅助，就不会出现在表里。
- 预设的几何只在面板与仿真里校验过，实飞手感仍需确认（尤其梯队 3 号位的 1545 m）。

---

## v0.4.19 — 编队与数据链大改（预发布）

2026-11-12

> 从 0.4.8 到这里的全部改动。**预发布**：多机编队和数据链需要真机实飞确认；
> 单人飞行与原有显示功能不受影响。

### 先说三件事

1. **长机能看见每个僚机的状态了。** 僚机把自己的站位写进数据链报文（第几号位、到位 / 掉队 / 偏离、
   差多少米），长机 HUD 在状态行下面列一张表：

   ```
   W1  到位
   W2  掉队 480m
   W3  数据错误
   W4  掉线 42s
   ```

2. **两家长机不再互相串表。** 报文新增第 12 段「我跟的长机」，长机只列跟自己的、以及没指定跟谁的。
   每架僚机在面板填一次长机节点 ID 即可，填错时面板直接显示「离线」。

3. **一批「看起来像游戏坏了」的问题。** 8111 半初始化、配置文件被静默重置、阵风稳盘坡度读成 0、
   主菜单侧键按第二个键打开第三个模块 —— 都修了。

### 修复

- **主菜单侧键错位**：格号（0/2/4/6/8 两列）和物理键号混用，按第 2 个键会进第 3 个模块。
  现在按格号注册，10 个模块全部对位。
- **配置文件读坏就静默重置**：`hud-config.json` 解析失败时整份配置被换成默认值，还没有任何提示。
  现在原文件保留为 `hud-config.json.bad`，控制台和日志里写明原因。
- **8111 半初始化**：`/state` 正常、`/indicators` 和 `/map_obj.json` 返回空 —— 端口通、外面看不出毛病，
  实际姿态退化成估算、编队拿不到自机坐标，只有重启客户端才好。面板「接口状态」现在区分
  `ok / 未进对局 / 半初始化 / 无仪表 / 无地图`，不用再猜是不是游戏更新。
- **无罗盘机型稳盘坡度读成 0**（阵风等）：坡度改由 Ny 锚定，稳盘 55° 时读数 55°，回平后正常归零。
- **十个符号键绑不上**：`~ - = [ ] \ ; ' , . /` 保存后静默回默认值（表现为"按了没反应"）。
  现在按键页显示符号本身，已经存成 `OEMTILDE` 之类的旧配置也能直接生效，不用重绑。
- **速度差读数位置**：从高度带旁边挪到速度框下方，与本机速度框左边缘对齐。

### 编队

- **两条路径分开**：有数据链按节点认长机，没有就退回「最近的友机」；之后 PID、两阶段、
  垂直引导、绘制全部共用一套 —— 不会出现两边增益不一样。
- **保持 = 在槽位上**，不只是距离对：正后方 500 m 和左后 45° 500 m 不再都算「到位」。
- **长机用僚机自报的槽位算期望距离**：三机时按长机自己的槽位算，僚机永远对不上。
- **数据错误**：僚机在编队里、但这一帧给不出坐标或判定时，长机表里写「数据错误」。
  它不参与「编队完整」，长机也不会退回地图距离去猜「800 m 外那架是不是他」。
- **掉线**：3 秒收不到包 →「掉线 42s」，60 秒后才撤行；一架都没判定时，主状态说「僚机掉线」。
- **编队模式显示**：速度带换成真实刻度 + 目标速度三角，速度差贴在速度框下方；
  琥珀零位只在编队模式出现，普通模式完全不受影响。

### 数据链

```
WTDL2|id|alt|vy|hdg|turn|x|y|bank|role|slot,state,err|leadId
```

- 第 7/8 段（坐标）拿不到时留**空段占位**，角色和站位照发，段位不挪。
- 第 11 段 `槽位,状态,误差m`；状态 `-1` = 在编队里但这一帧算不出。
- 第 12 段 `leadId`：我跟的长机节点 ID，`0` = 没指定。
- 全部是**追加段**：老版本照收前 6 段，新版本遇到老包按 0 处理，两边可以混飞。

其他：

- 长机现在回包给**所有给它发过包的节点**。原来只回手填的那一个地址，三人编队第二架永远收不到。
- 面板：编队拆成「通用 / 僚机参数 / 长机参数」，数据链独立成模块；链路状态页有两个入口。
  「长机节点 ID」下面新增只读的「长机在线」。
- 僚机侧：场上有两个 `role=1` 又没填 ID 时，HUD 直接提示「长机不唯一 · 填节点 ID」，
  不再让你看着引导在两架之间来回跳。
- `dlprobe` 支持第二个参数 = 本机节点 ID，按长机视角过滤僚机表；每个包多打一列 `lead=`，
  两台机器联调不用进游戏就能核对。

### 兼容性

- 配置兼容：覆盖 `WtHud.exe` 即可，`hud-config.json` 不用动。
- `help-desc.json` 的版本号提升，启动时自动把旧文件备份成 `.bak` 再重写；自己改过的内容在备份里。
- 新旧版本可以混飞：新段都是追加的，老读端忽略。
- 数据链端口仍是 UDP 48017。

### 已知限制

- **本版未在游戏内验证多机行为**（预发布的原因）。两家长机 + 各自僚机的实飞是第一轮。
- 具名队形 3 个槽位（加长机共 4 架）；友机列表最多保留 4 架。
- 长机僚机表不设行数上限，5 架以上会画到屏幕外（由屏幕自然裁切）。
- 长机侧取「僚机槽位」仍按地图上最近的友机配对，两家长机靠得很近时可能取到对方僚机的槽位（已知，未改）。

---

## v0.4.8 — 多机编队：引导锁定真正的长机（预发布）

2026-11-12

### 修复
- **三机以上编队会跟错人**：引导目标原来取「离我最近的友机」。
  两机时最近的就是长机，没问题；三机时如果另一架僚机更近，
  圈和转向会指向那架僚机，而高度差来自真正的长机 —— 两个读数互相矛盾。

  现在按**位置**把数据链节点和地图友机配成同一架（`map_obj` 两边坐标一致到 1–2 m，
  容差 50 m），引导锁定「认出来的长机」那架；配不上（长机不在本机友机列表、
  或位置超出容差）才退回原来的「最近」逻辑。

### 说明
- 两机编队的表现不变：只有一个友机时配对必然命中，与旧逻辑等价。
- 位置表和方位列表现在一起排序、一起截断，避免两张表错位后「圈指 A、高度取 B」。
- 新增 5 条断言：配对返回节点下标、按长机下标找到友机、长机不在表内退回最近、
  没有长机时退回最近、配对表为空时不越界。

### 已知限制（多机）
- 具名队形每个只有 3 个槽位（加长机共 4 架）；自定义队形 1 个槽位。
- 友机列表最多保留 4 架（按距离），第 5 架及更远不进引导。
- 僚机之间不做全局最优配对，仍是贪心一对一；间距几百米时不会互相抢。
- 本版仍**未在游戏内验证**，多机实飞是第一次。

---

## v0.4.7 — 数据链角色 / 长机识别 / 双栈（预发布）

2026-11-12

### 新增
- **数据链带角色**：报文追加第 10 段 `role`（1 = 长机，2 = 僚机）。
  由面板已有的「长机模式」推导，不需要再填一遍；僚机端靠它认出谁是长机，
  不再靠「最近发包的那个」猜。
- **长机识别规则**：手填节点 ID → 唯一自称长机的节点 → 场上只有一个节点 → 最近活跃（标歧义）。
  面板新增「长机节点 ID」一行，自动认不出来时可以强制指定。
- **在线节点可见**：编队页新增「在线节点」行，形如 `#777777L 3143m 0.2s`，
  L/W 是对方自报的角色，后面的秒数是包龄。联调时谁在丢包一眼就能看出来。
- **双栈套接字**：同一个 UDP 48017 同时收 IPv4 和 IPv6。
  两边宽带都有 IPv6 时可以直接填对方的 v6 地址，不需要任何组网软件；
  对端地址支持 `192.168.1.7:48017`、`[2001:db8::1]:48017`、裸 `2001:db8::1` 三种写法。
- **远距例外**：爬升阶段本来只给爬升率，被长机甩开超过 2000 m 时破例多显示一行距离。
  门槛在「编队 → 远距例外」可调，0 = 关掉。

### 改进
- **垂直读数平滑**：4 Hz 的高度差直接上屏会每 250 ms 跳一格，现在加了一阶低通（τ = 0.3 s）。
  只影响显示与升降率指令，**两阶段判定仍用原始值**；数据断流 0.5 s 自动重置。
- **解析加固**：节点 ID 限定 1–999999、首尾空白与 BOM 容错、单包 256 字节上限。
- **三方以上编队可用**：以前只有「链路上只有一个节点」才敢用对方自报的转向率，
  现在只要长机认准了就用 —— 这是角色段的直接收益。
- `dlprobe` 每行带 `role=L/W/-`，结尾多一个 `lead=#ID(by reason)`，用来验证识别结果。

### 兼容
- **老版本互不影响**：9 段报文照收，role 记为未知，选择逻辑退回旧行为。
- 配置文件只多一个 `dataLinkLeadId`（默认 0 = 自动），旧配置直接加载。
- 面板与 HUD 的元素位置未改动（远距例外那行是新增，不挤压既有内容）。

### 说明 / 已知限制
- 本版**未在游戏内验证**：跨省链路、报文、角色识别都用模拟节点验过；
  编队引导的整体联动、`map_obj` 位置配对、三机以上真机编队仍待真机确认。
- 两台都开「长机模式」会让对方看到两个 role=1，面板会标 `ambiguous!`，
  这时需要其中一台关掉，或手填「长机节点 ID」。
- 数据链仍是明文、无重传 —— 这是有意的：4 Hz、50 字节、高度是慢变量，重传没有收益。

---

## v0.4.6 — 2026-11-11（预发布）

> 编队引导从「一条趋势条 + 一个角度」变成能在座舱视角里真正飞的东西。
> 下面是本轮全部改动；0.4.0 的内容见下一条。

### 编队引导界面
- **两条条取代一条趋势条**：速度条（轴心 = 目标真空速，绿色块 = 本机真空速）和
  加速度条（琥珀块 = 建议的 Δv）。两条共用同一个 120 km/h 满量程，
  「油门打满」和「条走到头」是同一个位置。
- **琥珀 = 系统希望你，绿色 = 你现在在哪**：航向带上的目标航向三角、速度条上的目标速度三角、
  加速度条的琥珀块，三处同一套语义。
- **引导圈与 FPM 同基准**：圈原来钉在屏幕中心，FPM 画在 `cy + 迎角` 处，巡航迎角 3–5° 时
  两者天然差半屏，横向修得再准也套不上。现在同一个纵向基准，上限 6° 防压文字。
- **精简模式补回 FPM**：`formationOnly` 分支原先根本没画 FPM，
  「把 FPM 套进圈里」这套交互无从谈起。
- **编队完成提示**：40 m 内持续 2 s 显示 `FORMATION SET`，长机同样收得到。

### 长机模式
- 速度条按「设定马赫 × 当前音速」给目标速度，不再只有一句 ADD POWER。
- 长机也跑到位状态机，终于能看到「编队完成」。
- 状态行下移到 7.4°（原来 5.2° 正好和巡航迎角上的 FPM 重合，字被压）。

### 站位与参数
- **僚机侧位**进面板（左僚机 / 尾随 / 右僚机）。三个站位到长机都是 400 m
  （150² + 370² ≈ 400²），换侧位不用重标速度前馈。
- **新增「编队调参」页**（19 项）：站位三项、判定五项、制导增益六项、提前量三项、包线两项。
  原先只能改 `hud-config.json` 的十一个制导参数和五个阈值全部进面板，
  每个都写了默认值与调大调小的实测后果。
- **状态机阈值可配**：完成误差 40 m / 保持 2 s / 掉出 120 m / 保持死区 5°·20 km/h。

### 两阶段引导
- 收敛阶段给明确指令；保持阶段把 <5° 转角、<20 km/h 的 Δv 归零，
  界面安静下来，指针不再每帧抖。

### 找不到长机时会说明原因
- 区分「附近没有友军」和「有友军但机型不匹配」。原先两种情况都是一个像素都不变。

### 修复
- **解除键失效**：`if/else` 缺大括号，`Guide` 赋值逃出 `else`，每帧又把引导设回来，
  `CTRL+SHIFT+F` 等于没按。
- **绿色编队友军被漏掉**：旧的颜色判据只认蓝通道，双机编队里绿色队友直接消失。
- **中文昵称播报失效**：`^[A-Za-z0-9]{2,10}^` 剥不掉中文战队标签；
  非贪婪 actor 遇到昵称里的括号就截断；动词写死「击落了」，英文客户端全无效。
- `formationWingMaxRatio` 注释写 1.60、实际 1.30（回滚时漏改）。
- README 版本号停在 0.3.20。
- `opt.on` / `opt.off` 文案缺失，坡度耦合三选一会显示原始键名。


## 未发布（v0.4.0）

> 这一版是 **0.4.0**：数据链独立成模块、菜单分页、页面按钮接 router、删除俯仰检测页、
> 一级模块页独立成页面、转弯提前量，以及几个排版修复都收在这里。中间为了赶验证一度
> 停在 0.3.20 累积，作者拍板直接叫 0.4.0。

### 新增（编队：转弯提前量）
- **问题**：僚机的转向建议一直是「指向长机当前位置」的纯追位。长机转弯时，僚机追的是它
  **已经走过**的轨迹，轨迹被甩到弯道外圈，距离先变大再被 PID 拉回 —— 队形在转弯中必然晃。
  按 400 m 间距、600 km/h 算，长机 10°/s 转弯时正确的前置角是 `asin(ω·R/V)` = **24.8°**，
  而引导把 ±3° 就当"对准"了，差了整整一个量级。
- **现在**：转向建议指向长机的**未来位置**，前置角 `asin(ω·R/V)`；
  `formationLeadMaxDeg`（默认 45°）钳制上限，`formationLeadMinRate`（默认 1.5°/s）以下不启用，
  TAS < 180 km/h 时不给（低速下 asin 被噪声主导）。
- **转向率来源两级**：数据链里长机自报（`WTDL2|id|alt|vy|hdg|turn`，1.5 s 窗口首尾差算 °/s）→
  没有就退化为「相对方位变化率 + 自己的转向率」反推（距离稳定时 `d(rel)/dt = ω_长机 − ω_我`）。
  两个来源在界面上区分：估算的淡一档。
- **HUD**：主行上方加一行小字「长机右转 10°/s」，只在 |ω| ≥ 1.5 时出现，平飞完全不占视觉。
  长机模式的副行在**没有**数据链伙伴时才提示「无数据链」—— 僚机的提前量靠这条链路。
- **面板**：显示模块新增「转弯提前量」开关（`formationLeadFeed`，默认开）；
  帮助文案 `_version` 6 → 7（实测 v6→v7，旧文件备份成 `.v6.bak`）。
- **协议兼容**：老版本只发 4 段，新版本收到照样取高度、转向率按 null 处理并自动退化；
  新版本多发两段，老版本只读前 4 段 —— 两个方向互通。

**验证**：`selftest` 从 22 条加到 **37 条**。新增 15 条覆盖 asin 数值（400 m / 600 km/h / 10°/s →
24.77°）、左转符号、上限钳制、低速守卫、报文回环（含航向 359.6→0 归一化与负转向率）、
老格式 4 段兼容、坏包拒绝、转向率估计器（20°/s 稳态、罗盘跳变免疫、相对方位反推 + 自身转向率补偿）。
`preview ... formation` 出图核对：有提前量时主行上方多一行小字、主行与距离/油门/读数各行位置不变；
`WT_PREVIEW_GUIDE` 里转向率传 0 时该行不出现。
版本号 0.3.20 → **0.4.0**（作者定版）。

### 重构（一级模块页独立成页面）
- 以前一级模块页的四件事分散在表单里：`DrawItems` 画、`RowHitTest` 点、`SidePressed` 选、
  `_itemSel` / `_itemPage` 两个 int 存状态 —— 改一处要同步另外三处。
- 新增 `Pages/MfdItemsPage : MfdPageBase`，持有模块数据 + 页号 + 选中序号，负责：
  绘制、10 格命中、选中、本页 10 格内循环移动、翻页，以及为每个有内容的格子造一个
  `VirtualButton`（槽位 = 格号，命令 `items.select <绝对序号>`）。
- 表单删掉 `DrawItems`（48 行）和那两个 int；`SelectedItem` 改读页面，
  `Step` / `MoveSelection` / `CyclePage` / `Confirm` / `EnterPage` 全部转发给页面。
- **一级模块页并入 `ActivePage`**，侧键走和二级页同一条 router —— 页面按钮不再是死数据，
  `SidePressed` 里「侧键 → 格号 → 选中」的硬编码消失（只剩一句「其余情况不改变选中」）。
- `MfdFrameForm` 2077 → 2049 行；新增页面文件 200 行（含注释）。

**验证**：用 git worktree 检出上一版（`e42cc43`）单独构建基准二进制，同一份 `hud-config.json`，
20 个视图（9 个模块 × 选中第 1 / 第 6 行，加显示页与按键页的第 2 页）逐像素比对 ——
**全部完全相同**，连页眉版本号那一条带也一样。交互侧：侧键 0..9 → 选中 0,2,4,6,8,1,3,5,7,9
（`CellFromSideKey`）；模块第 2 页按 side7 → 15；`PAGE+` → 第 2 页且选中 10；单页模块翻页不动。
`selftest` 22 PASS / 0 FAIL，连跑两次。

**行为说明（设计如此，勿当缺陷）**：最后一页不满时，点击空格会高亮一行 `—`、按确认无反应 ——
判断用的是「格号 vs 模块项数」，空格子可被选中但选中项本身不存在。这是刻意的：翻页后
点哪儿都能看清「当前指到第几格」，不必因为末页不满就把点击区截短。重构保持原样。

### 修复（题头版本号挤到标题上）
- `Application.ProductVersion` 读的是 `AssemblyInformationalVersion`，SDK 会自动拼上 40 位 commit，
  于是题头写着 `v0.3.20+cd56ea85a76878da1c82caffae8531b0d4be9eed`——比标题还长。
  英文页「TEXT INPUT」的右缘和它只隔不到 12 px，出图上两个字块直接连成一片（y=145..168 的横向聚类
  从 625 一路连到 1082，中间分不开）。
- 新增 `Program.ShortVersion`（取 `+` 之前那段），题头、DIAG 页「版本」行、更新检查拿的当前版本
  三处统一用它；完整版仍保留在日志和 exe 文件属性里，排查时照样能追到 commit。
- 顺带修 `mfdpreview diag`：写死 `PreviewOpen(7)`，模块顺序调整后 7 号已经变成 Airframes，
  这个变体一直在出机型页 —— 拿它核对诊断页会看错页。改成 8。

**验证**：同一视图（`textedit`，中文）改前/改后逐像素比对，差异只有 **y=151..160 / x=704..1084**
这一条带（就是版本号本身），其余 0 差异。页眉实测量值：改前标题+版本号连成一块 x=625..1082；
改后标题 625..703、版本号 1029..1083，间隔 326 px。`selftest` 22 PASS / 0 FAIL。

### 修复（文本输入页排版）
- **提示行压在「确认」上**。页面自己画的那句 `tedit.hint` 落在 `by + boxH + 26×s`
  （`by = 玻璃顶 + 0.30 × 玻璃高`），行几何统一到 `MfdPageLayout.ListRowRect` 之后，
  「确认」行正好在侧键 2 的槽位（约 `0.443 × 面板高`）——两者相差不到 3 px，
  出图可见绿色实心条的左半截把「直接打字 · Ctrl+V 」整段盖掉，只剩后半句露在条右侧。
  而页脚本来就按 `HintKey` 画了同一句：同一行提示被画了两遍。删掉页面自绘的那一份。
- **输入框随文本无限变宽**。原来是 `boxW = max(文字宽 + 80×s, 520×s)`，没有上限；
  40 字符（`Append` 的上限）的昵称把框撑到约 1160×s，比玻璃还宽，
  直接压到面板边框和右侧键上。改成固定宽度 `min(760×s, 玻璃宽 − 2×pad − 40×s)`，
  文本超宽时只保留尾部（光标所在端）并补前导 `…` —— 正在输入的那一段永远可见。
- 预览新增两个变体：`textedit`（只打开、不按键，用来核对排版）与 `textedifull`
  （灌满 40 字符，用来核对长文本），配套 `MfdFrameForm.PreviewTextBuffer`。

**验证**：同一份 `hud-config.json`、同一分辨率（1330×1064，s=1）改前/改后各出图，逐像素量绿框边界——
改前：输入框上下边框在 y=337..339 / 421..423，x 铺满 225..1105，**正好等于玻璃的左/右边界**
（框比玻璃还宽，两侧被裁掉，压住边框和侧键）；自绘的提示行占 y≈449..472（`by + 84 + 26`，17 px 字），
与 y=451..491 的「确认」行几乎完全重合 —— 绿色实心块把它左半截盖掉，只余右半句露在块外侧。
改后：框 x=284..1046（宽 763），玻璃仍是 225..1105，左右各留 59 px；提示只剩页脚那一份（y≈780）。
`selftest` 22 PASS / 0 FAIL，连跑三次 exit=0；其余二级页（显示/确认/数值/预设/快照/菜单）重新出图无变化。

### 变更（标题与页脚提示改由页面提供）
- 表单里两个 `switch (_mode)` 退役：标题（6 分支）与页脚提示（10 分支）改为取
  `MfdPageBase.TitleKey` / `HintKey`，表单只保留**没有页面类**的三种情况（主菜单、模块页、键位捕获）。
- 补上缺失文案 `preset.title`（面板配色 / PANEL COLOURS）。预设页此前从没显示过自己的标题 ——
  表单一直用底层模块的 `page.panel`，所以这个键缺失很久都没暴露。
- 顺带修正三处标题：帮助页显示「说明」、机型选择页显示「选择机型」、预设页显示「面板配色」。
  以前它们都显示底层模块名（机型选择页甚至显示的是「显示」）。
- 修 `mfdpreview` 的相对路径回退：以前拼到 `%TEMP%`，写出来的图不在身边且**不覆盖旧文件**，
  核对时会一直看到上一张（本轮因此误判过一次），现在按当前目录解析。

**验证**：同一份 `hud-config.json`、改动前后两个二进制同批出图逐像素比对（屏蔽版本号区域）——
9 个视图里 6 个完全相同，另外 3 个只在标题带（y≈149..162）有差异，就是上面那三处；
发布产物再单独核对这三个标题的像素，与验证图逐字节一致。

### 变更（几何收敛到 MfdPageLayout）
- **行几何从三份合成一份**。原来 `DrawItems`（画）、`RowHitTest`（点）、`MfdPageLayout.ListRowRect`
  （通用层）各算一遍，而且数值不一致：
  - 行高：绘制/命中 `40 × s`，通用层 `RowHeightDip = 44`；
  - 右列缩进：绘制 `中心 + 18 × s`，通用层 `中心 + 7.2 × s`（`_pad * 0.4`）。
  结果就是「画的地方」和「能点的地方」差几个像素，注释里"画在哪里就能点在哪里"并不成立。
  现在统一取历史绘制的值（行高 40、两列同缩进），`DrawMenu` / `DrawItems` / `DrawDecisionRows` /
  `RowHitTest` 全部向 `ListRowRect` 取矩形，`ConfirmPage` 的高亮块也改用 `row.Height`。
- 顺手删掉随之失效的参数：`DrawMenu(g, s, glass, left, pad)` → `DrawMenu(g, s)`，`DrawItems`、
  `DrawDecisionRows` 同理。
- **验证方式**：同一份 `hud-config.json`、改动前后两个二进制，同一批预览逐像素比对（只屏蔽版本号区域）：

  | 页面 | 结果 |
  |---|---|
  | 显示页 1/2、确认页 | **逐像素相同** |
  | 主菜单 | 仅两处模块计数不同（机型 55→11、快照 10→0），因为两次运行工作目录不同、计数读本地文件 |
  | 预设 / 机型 / 快照 / 数值编辑 | 只差行高 4 px（44→40），出图确认与侧键对齐、文字无裁切无重叠 |

  也就是说：改动没有让任何既有页面发生位移，只有那些原本用 44 的页面按统一值收紧 4 px。

### 删除
- **移除「俯仰方向自动检测」采样页**（连同它的采样引擎），净减 **297 行**。这是一整套不可达的死流程：

  | 环节 | 状态 |
  |---|---|
  | 面板入口 | 全仓没有任何 `MfdItem` 引用 `row.pitchDetect`，只有文案键残留 |
  | 触发 | `PitchDetect.Request()` 零调用，`BeginRequested` 事件零订阅 |
  | 开始采样 | `Begin()` 零调用 → `Active` 永远 false |
  | 进入页面 | `RunPending()` 里 `if (PitchDetect.Active) EnterPitchDetect()` 因此永不成立 |
  | 页面按钮 | `Build()` 建了 finish/cancel，`Draw()` 只画四行文字，按钮不可见 |

  它来自 `b4fc47b`（v0.2.2 WIP 快照，和 MfdPageBase 页面层同一提交），本意是手动采 5 秒、
  用「游戏俯仰 vs 航迹角」相关系数判定符号。该职责已由 `Telemetry/AttitudeFusion.cs` 的
  **自动投票**（60 样本点积判号，按机型记忆，日志 `native pitch sign for <机型>: ±1`）
  和面板 `pitchSign`（自动 / 正 / 负）覆盖。

  删除内容：`Hud/PitchDetect.cs`、`UI/Mfd/Pages/PitchDetectPage.cs`、`Mode.PitchDetect` 及其
  12 处分支（枚举 / ActivePage / 标题 / 绘制 / 页脚 / Confirm / Back / Enter / RunPending / 预览 / SAVE 落盘）、
  `Program.cs` 的 `Feed` 与 2 秒探针、7 条 L10n 文案。

### 验证
- 编译 0 error / 0 warning；`selftest` 连跑 3 次均 exit 0（Debug + 发布版）。
- 全仓（含 json）搜索 `pitchdetect|PitchDetect` **零残留**。
- 18 个预览变体全部 exit 0：显示 1/2 页、帮助、预设、数值编辑、确认、机型、快照（含确认/恢复）、
  详情、主菜单、菜单翻页，以及 `sidekey:edit/preset/pick` 三条侧键路径 —— 说明删掉这一页没有碰坏
  导航栈和 `Mode` 分支。

### 变更（更早的一批）

### 变更
- **二级页面的按钮真正接上 router**。之前 `ConfirmPage` / `NumberEditPage` / `TextEditPage` /
  `PickVehiclePage` / `SnapshotsPage` 都在 `Build()` 里造了 `VirtualButton`，但全仓只有主菜单调用过
  `SetButtons` —— 这些按钮从没被读过，侧键仍由表单按 `index == 2 / 3 / 7` 硬编码分发。
  现在每页自己声明「槽位 + 侧键 + 命令」，`SidePressed` 只做转发：
  - 新增 `_pageRouter` 与 `RouteSideKeyToPage()`；`ActivePage` 把「当前是哪个页面」集中成一处（原来
    分散在 8 个 `if (_mode == ...)` 里）。
  - 按钮命令：确认页 `confirm.ok/cancel`（与原行为一致，按下即执行）；数值页 `edit.select`（选中，
    CONFIRM 才提交）；文本页 `tedit.commit/cancel`（按下即执行）；机型/快照 `pick.select` / `snap.select`
    （选中）；预设 `preset.select`（新增，预设页此前完全没有按钮对象）。
  - `SidePressed` 从 8 个 mode 分支缩到 2 个（CaptureKey、Menu）+ Items 兜底。
- **槽位定义统一**：新增 `MfdPageLayout.CellFromSideKey()` / `SideKeyFromCell()`，物理侧键与
  「两列五行格子号」的换算只此一份。表单和页面都用它，不再各算一遍。
- 修掉两处按钮矩形与画面错位（此前无人消费所以没暴露）：
  - `PickVehiclePage` / `SnapshotsPage` 把 `Slot` 当成格子号、`Column` 当成列号，`RectFor` 会落到另一列；
    现在 `Slot = 行`、`Column = 列`，与 `Draw` 的 `ListRowRect(i % 2, i / 2)` 一致。
  - `ConfirmPage` / `NumberEditPage` / `TextEditPage` 的 `Slot` 原来是物理侧键号（>4 时 `RectFor` 会钳到
    第 4 行），现在按 `sideKey % 5` / `sideKey / 5` 拆成行列。

### 验证
侧键走真实入口（`PreviewSideKey` → `SidePressed` → router → 页面命令），断言选中序号：

| 页面 | 侧键 → 选中 |
|---|---|
| 数值编辑 | 2→确认(0)、3→取消(1)、7→手动选择机型(2)、9→不变(0) |
| 预设 | 0→白(0)、1→紫(2)、2→红(4)、5→绿(1) |
| 机型选择 | 0→0、5→1、9→9 |
| 快照 | 0→0、5→1 |
| 确认页 | 3→取消并返回上一层（截图确认回到语言页） |
| 文本页 | 9→不变（未绑定）、3→取消并回到显示页 3/3 |

另外出图确认：数值页侧键 3/7 高亮落在「取消」「手动选择机型」；预设页侧键 2 后红色格出现绿框。

### 遗留（未改，等定）
- `PitchDetectPage` 声明了两个按钮但页面根本不绘制它们，所以没有 `ActivateBy` —— 接上会变成"看不见的
  可点区域"。要么给它画两行，要么删掉这两个按钮。
- 文本编辑页的提示文字（"直接打字。Ctrl+V 粘贴…"）压在「确认」那一行上，是既有排版问题，与本次改动无关。

## v0.3.19 — 2026-11-11（仅本地构建）

### 修复
- **主菜单没有分页**。`CyclePage` 里本来留了菜单分支，但判断完页数就直接 `return`，注释还写着
  "目前模块不足 10 个，单页" —— 实际上已经有 10 个模块，再加就**静默不显示**（`DrawMenu` 里 `i < 10`）。
  现在主菜单和模块页一样能翻：每页 10 个（两列五行，正好用满 10 个侧键），页眉右上角显示 `1/2`，
  单页时不显示页码，按「下页」提示"本页已全部显示"。
- 顺带修掉三个只有翻页后才暴露的既有问题：
  - `EnsureMenuPage` 把 `Slot/Column` 写死成 0，所有模块的矩形都落在第一行 —— 鼠标点任何位置都只
    选中第 0 个模块。现在按 `cell % 2` / `cell / 2` 生成真实行列。
  - `ActivateBy` 用的是**全局索引** `SIDE{i}`，和画面上的位置错位（第 3 个模块绑的是左列第 3 行，
    实际画在左列第 2 行）。现在按槽位 `SIDE{column * 5 + row}` 绑定。
  - 不同菜单页的按钮共用同一批侧键，`PressSlot` / `MouseDown` 会命中**另一页同位置**的模块
    （在第 2 页双击"PAGE 11"会打开第 1 页的"显示"）。两者都加了 `pageIndex` 参数，只认当前页。
- 选中项与页号联动：UP/DOWN 跨页时菜单跟着翻过去；翻页后选中该页第一个模块；进入模块再返回时
  回到它所在的那一页。`_menuRouter` 增加 `Select(index)`，按全局索引同步，不再用 `Move(delta)`
  （后者在列表边界会钳制，和循环选中项脱节）。

### 验证
- 临时插入 3 个占位模块（共 13 个）出图：第 1 页 10 个、页眉 `1/2`；第 2 页只有 3 个、其余留空。
- **按「下页」得到的画面与直接设第 2 页逐字节相同**（sha256 一致，含高亮位置）—— 按钮路径确实走通。
- 末页再按「下页」：停在 `2/2` 并提示"已到最后一页"。
- 删掉占位模块回到真实 10 个后：按「下页」提示"本页已全部显示"，页眉不显示页码。
- 占位模块已完全删除（`MfdPages.cs` 与上一提交逐字节一致）。

## v0.3.18 — 2026-11-11（仅本地构建）

### 变更
- **数据链只在首页作为独立模块存在**，显示页里那行「数据链设置 ▶」入口删除。之前同一件事有两个入口，
  其中一个是"跳转到另一个页面"的动作行，容易让人以为它是显示设置的一部分。
  - 顺带删掉为那个入口加的 `MfdFrameForm.NavigateToPage` 与静态自身引用（`_current`）——
    这是唯一调用点，留着会变成"面板关掉后仍持有已释放窗体的引用"的隐患。
  - 也删了随之空出来的 `MfdPages.ActionDirect` 辅助（`ActionDirectMsg` 是另一个方法，仍在用）。
- 显示页条目 24 → 23，仍是 3 页（2/3 页末行现在是「长机马赫 / 续航系数」）。
- 帮助文案：删 `row.dataLinkSettings`，新增 `page.datalink` 页级说明（说明这是独立模块、关掉即回到平面逻辑），
  模板 `_version` 升到 6（实测 dist-wthud 那份 v5 → v6，生成 `.v5.bak`）。

### 说明
- 首页菜单当时只画前 10 个模块（`DrawMenu` 里写死 `i < 10`），10 个正好占满两列五行。
  这条限制在 v0.3.19 已通过菜单分页去掉。

## v0.3.17 — 2026-11-11（仅本地构建）

### 变更
- **数据链设置单独成页**：主菜单新增「数据链」模块（5 项），显示页原来的开关换成
  **「数据链设置 ▶」**，点一下直接跳过去。页内含：
  - `使用数据互联`（开关）—— **关掉就回到只看平面的旧逻辑**：只用水平距离与方位，不显示高度差行。
  - `节点 ID`（只读）—— 首次启用自动分配并存盘，之后一直沿用。
  - `链路状态`（只读）—— `off` / `no partner` / `linked`（多机时 `linked x2`）。
  - `端口`（只读）—— `48017 / UDP`。
  - `说明` —— 一句话提示关掉的效果。
- 面板加了按菜单键跳页的能力（`MfdFrameForm.NavigateToPage`）：面板单窗口，用静态引用让行内 Action
  能切模块页——原来的 Action 只拿得到 `HudConfig`，够不到面板实例。
- 帮助文案：`row.dataLink` 改为 `row.dataLinkSettings` + 新增 `row.dataLinkOn`，模板升到 `_version: 5`。

### 说明
- 数据链默认仍然是**关**。想用要进这一页打开，且两台机器都要开。
- `linked` 只表示"收到过对方的包且未超时"（3 秒），不校验对方是不是同一局 —— 同网段另一个人开着
  同款 HUD 也会显示已连接（双人场景够用，多机目前不做身份绑定）。

## v0.3.16 — 2026-11-11（仅本地构建）

### 新增
- **数据链：只交换气压高度**（面板新行「数据链高度」，默认关）。
  - UDP 广播，端口 **48017**，4 Hz，一行 ASCII：`WTDL2|节点ID|气压高度m|升降速度0.1m/s`。
  - **自动配对、自动分发 ID**：首次启用时生成一个 6 位节点 ID 并写进 `hud-config.json`，以后一直沿用，
    不需要人工填任何东西。收到别人 ID 的包即视为编队伙伴；同 ID 冲突会被检测并记录。
  - 高度差显示在编队模式距离行**下方**：`↑ 120 m`（对方比你高）/ `↓ 85 m`（对方比你低）/
    `高度一致`（15 m 内，且用淡色）。取整到 5 m，不给假精度。
- 为什么只传高度：位置单机已经准到 1–2 m（实测 27 m–31 km），传了也是浪费；而 `map_obj` **没有 z**，
  高度是单机无论如何拿不到的量。高度又是慢变量（Vy 通常 0–5 m/s），100 ms 延迟只差半米，
  对时间同步几乎没有要求 —— 是整个数据链里性价比最高的一项。
- 帮助文案补 `row.dataLink`，模板 `_version` 升到 4。

### 说明
- ★ **只在同一网段有效**（UDP 广播）。蒲公英之类的 VPN 组网能否通广播需要实测。
- ★ Windows 防火墙首次可能弹窗要求放行；被拦时功能静默降级（不会崩，只是没有高度行）。
- 两台机器撞同一个随机 ID 的概率约百万分之一，撞了会收到"自己"的包，代码里记了冲突标志，
  但目前只在内部记录，界面上还没有提示 —— 真要排查可以看日志。
- 仍然没有经过双机实测。

## v0.3.15 — 2026-11-11（仅本地构建）

### 新增
- **长机模式**（显示页新行，默认关）：僚机逻辑不变（追到长机后方 400 m），长机则完全不追人 ——
  只按「长机航向 + 长机马赫」保持自己的姿态，而且**只报状态不给数字**，避免长机被引导去追僚机。
  - 主状态：`FORMATION`（僚机在位）/ `WINGMAN LATE`（>1 km 或在拉开）/ `TOO CLOSE`（<200 m）/
    `NO CONTACT`（看不到友机）；后三者用警告色。
  - 副状态：偏离设定航向 >5° → `TURN L` / `TURN R`；马赫偏差 >0.02 → `ADD POWER` / `REDUCE POWER`。
    两条可同时出现，用 `·` 分隔。
  - 航向留空（`leadHeadingDeg = -1`）时**锁存打开编队模式那一刻的航向**，之后偏离仍会提醒回来。
  - 马赫默认 **0.70**。比较时按当前音速把马赫换算成真空速再比，避免高度变化造成误判。
- 面板显示页新增三行：`长机模式` / `长机航向`（−1 = 留空）/ `长机马赫`（0.30–2.00）。
- **编队模式的速度读数改成真空速（TAS）**，原来是指示空速。长机按马赫飞、僚机追的是相对速度，
  TAS 才是两边一致的量。
- 帮助文案补 `row.leadMode / row.leadHeading / row.leadMach` 三条，模板 `_version` 升到 3
  （老用户那份 `help-desc.json` 会在启动时自动备份并更新）。

### 说明
- ★ **两人必须约定好角色**。都设成僚机会互相追尾；程序之间没有通信，无法自动发现角色冲突，
  只能靠面板上那行 `长机模式 开/关` 自查。
- 长机模式也要开着「编队模式」才会显示状态（和僚机引导一致）。
- 长机模式不依赖友机数据：僚机没装 HUD 时仍能保持航向与马赫，只是主状态会报 `NO CONTACT`。

## v0.3.14 — 2026-11-11（仅本地构建）

### 变更
- **外环比例增益改成按距离分段（增益调度）**：距离误差大时用 `formationKp`（默认 **0.04**，慢慢追），
  逼近 400 m 时过渡到 `formationKpNear`（默认 **0.20**，快速收尾），中间按 `formationBlendM`
  （默认 800 m）线性插值。
  - 为什么不做"两套逻辑硬切换"：切换点会造成指令突变，反而更容易抖。插值是连续函数，没有跳变。
  - 动机来自仿真诊断：原来固定 0.07 时，前 30 秒已经跑在 30 m/s 满速（加速能力 4 m/s² 是硬顶），
    真正的浪费在末段 —— 30~60 秒只走了 325 m。所以远段该更保守、近段该更激进，方向与直觉相反。
- 仿真对比（同一初始条件，侧后方 1591 m）：

  | 控制律 | 到位时间（400±50） | 交叉接近最近距离 |
  |---|---|---|
  | 纯比例 0.035（0.3.11） | 93.5 s | 250 m |
  | 固定 PID 0.07（0.3.13） | 49.7 s | 249 m |
  | **分段增益 0.04→0.20（0.3.14）** | **40.0 s** | **251 m** |

  五场景平均到位时间 41.5 s → **32.3 s**，交叉场景安全性不劣化。
- 日志的 `guidance(...)` 改为打印两档增益与混合距离：`guidance(kp=0.040/0.20 blend=800m ki=0.0060 kv=1.00)`。

### 说明
- ★ `formationKp` 的语义变了：它现在是**远景增益**（旧版是唯一增益，默认 0.07）。老配置里若已写入
  `formationKp: 0.07`，会变成"远景 0.07 + 近景 0.20"，比默认略激进 —— 想要新默认值就删掉这一行。
- 仍然没有真机验证；仿真用的是简化模型（20°/s 转向、4 m/s² 油门响应），绝对值只能当量级参考。

## v0.3.13 — 2026-11-11（仅本地构建）

### 变更
- **编队引导的控制律改成级联 PID**：外环 PI 把距离误差换成「期望接近率」，内环 P 把接近率之差
  换成油门。三个增益放进 `hud-config.json`，改完重启生效：
  `formationKp = 0.07`、`formationKi = 0.006`、`formationKv = 1.0`。
  - 为什么不是直连 PID：直连形式会丢掉「期望接近率限幅」（原逻辑夹在 −20…+30 m/s）。实测放开后，
    1.5 km 外会索要 120 m/s 以上的接近率，而按 4 m/s² 减速需要 10 km 才能停下 —— 物理上刹不住。
    级联结构把限幅留在外环输出，是安全底线。
  - 抗积分饱和：外环顶到限幅、或油门已经饱和时停止累积（积分限幅 ±400）。
- **仿真结果**（同一初始条件，侧后方 1591 m，简化飞行动力学：20°/s 转向、4 m/s² 油门响应）：

  | 参数 | 到位时间（400±50） | 交叉接近场景最近距离 |
  |---|---|---|
  | 旧 0.035 / 0 / 1 | 93.5 s | 250 m |
  | 新 0.07 / 0.006 / 1 | **49.7 s** | **249 m（不劣化）** |

  另外四个场景（正后方、近距离、友机转弯、侧后方）平均到位时间从 81 s 降到 41.5 s。
- 启动日志的 `cfg:` 行补上 `guidance(kp=... ki=... kv=...)`，看日志就知道当前跑的哪套参数。

### 说明
- 三个增益的物理含义：`kp` 越大追得越急；`ki` 消除残余偏差（过大易冲过头）；`kv` 是油门跟手程度。
- 仍未真机验证；仿真用的是简化模型，绝对值只能当量级参考。

## v0.3.12 — 2026-11-11（仅本地构建）

### 修复
- **改过的帮助文案到不了老用户**：`help-desc.json` 是"外部文件优先"，程序里改名/删掉的行会永远
  留在已经生成过该文件的机器上。现在内置模板带 `"_version": 2`，加载时：
  - 外部文件版本更低 → 备份成 `help-desc.json.v<旧版本>.bak`，再用内置模板重写；
  - 外部文件损坏 → 备份成 `help-desc.json.broken.bak`，同样重写恢复；
  - 版本相同 → **完全不动**，用户自己改过的内容不会被覆盖。
  检查放在 **overlay 启动时**做（不是等按 HELP），否则没人打开帮助页时文件一直是旧的。
  > 维护约定：以后改 `Resources/help-desc-default.json` 的文案，必须把 `_version` 加一，
  > 否则新文案到不了已经生成过文件的机器。

### 变更
- 文案补写：`page.display` 补上编队；`row.formation` 补"超出航向带范围退化成端头箭头"；
  `row.formationOnly` 补编队引导三行的说明（往哪转 / 距目标 400 m / 油门加减多少）。

### 验证
- 70 条无版本号的老文件 → 启动后自动变成 73 条 + `_version: 2`，生成 `.v0.bak`
- 版本相同但手动改过文案 → 不被覆盖（PASS）
- 文件写成非法 JSON → 生成 `.broken.bak` 并自动恢复（PASS）
- overlay 与 mfdpreview 两条路径都测过

## v0.3.11 — 2026-11-10（仅本地构建）

### 变更
- **编队目标改成 400 m 闭环**。原来是"距离 500 m 以上就想追"的松散规则，现在是比例控制：
  `期望接近率 = clamp((距离 - 400) × 0.035, -20, +30)`，400 m 处正好为 0。1 km 处期望约 21 m/s，
  远处限幅到 30 m/s，避免给出过猛的追法。
- **油门量做了平滑与收窄**：一阶低通（时间常数 1.2 s）+ 限幅从 ±300 收到 **±120 km/h**。
  仿真对比（同一条 2000 m→400 m 轨迹、同样 3 m 测量噪声）：相邻帧跳变 p95 从 22.8 降到 **4.9** km/h，
  最大从 180 降到 **46** km/h。原来数字会从 +144 直接跳到 -10，现在不会了。
- **动作有滞回**：进入加速/减速要偏差 ≥18 km/h，已经在动作里只要还 ≥8 就继续，避免在两个动作间来回切。
  "保持"同样有滞回（已稳住时门槛放宽到 140 m / 12 m/s）。
- **新增「保持」状态**：距离进入 400 m ±100 且接近率 <8 m/s 时显示「保持」（主色，不带数值），
  这是"已经进入稳定编队"的正反馈，比什么都不显示清楚。偏角 >50° 时不给油门建议（先转向）。

### 显示
- 第二行从 `820m  ▼ 42 m/s` 改成 **`820m → 400m`**（当前 → 目标）。
  接近率撤掉了：它本身是 4 Hz 数据算出来的实测斜率，抖得厉害，而油门量已经把它的信息吃进去了。
  现在三行分别是「往哪转」「现在多远、要去多远」「油门怎么动」，一条线读完就能照做。

## v0.3.10 — 2026-11-10（仅本地构建）

### 新增
- **编队引导的油门行带数值**：以前只有「加速 / 减速」两个字，不知道要动多少。现在写成
  `减速  -90 km/h` / `加速  +140 km/h`。
  - 数值由「期望接近率」和「实际接近率」之差反推：期望值随距离线性变化（1.2 km 处约 35 m/s，
    500 m 处为 0，再近转成 -10 m/s），再按偏角做 `1/cos` 修正（斜着飞时沿视线的速度分量更小）。
  - 按 **10 km/h 取整**、限幅 ±300 km/h。编队时"加 80"比"加 83.6"好读，也没人会照着个位数修油门。
  - **偏角大于 50° 时不给油门建议** —— 先转向，斜着几十度去修速度没有意义。
- 数值是按 TAS 估的近似值；HUD 显示的是 IAS，高速时两者有差，当参考即可。

## v0.3.9 — 2026-11-10（仅本地构建）

### 新增
- **编队引导**（跟随「编队辅助 / 编队模式」开关，不单独设开关）：编队模式下在准星下方直接给"该做什么"。
  - **往哪转**：`右转 12° ▶` / `◀ 左转 28°`，偏差 ≤3° 时显示「对准」。主行用最大字号 —— 编队时眼睛
    大部分时间在窗外，扫一眼就得能照做。
  - **距离 + 接近率**：`820m  ▼ 42 m/s`（▼ 靠近 / ▲ 拉开）。接近率在 **2 秒窗口取首尾斜率**，
    不是逐帧差分：`/map_obj` 只有 ~4 Hz，逐帧差分会在 0 和几百 m/s 之间乱跳。
  - **加减速**：贴翼仍在靠近（<200 m 且 >3 m/s）、追得太猛（<2 km 且 >55 m/s）、掉队（>1.2 km 且
    <8 m/s）三种情况才给「减速 / 加速」，其余时候不显示，不占视觉。
- 引导只按**最近一架**友机计算。目标切换会让距离突变上千米，检测到 >1 km 跳变就清空历史，
  避免算出一个荒唐的接近率。

### 说明
- **依然没有高度差**：`/map_obj` 没有 z 坐标，单机拿不到友机高度，所以引导里不给"爬升/下降"。
  这一项只能靠数据链（见 docs/AI-HANDOFF.md），单机版到此为止。
- 引导只在**编队模式**下绘制。普通 HUD 的中心要留给俯仰梯，不往那儿塞东西。
- 预览样张：`WT_PREVIEW_GUIDE="转角,距离,接近率,动作"`（动作 0=无 1=加速 2=减速），
  配 `WT_MFD_ALERTS=zh` 看中文排版。

## v0.3.8 — 2026-11-10（仅本地构建）

### 新增
- **编队辅助**（显示页新行，默认关）：在航向带**上方**标出友机方位与距离 —— 近距离直接显示米
  （取整到 10 m），超过 1 km 显示公里；超出航向带范围（±25°）时退化成端头指向箭头，提示往哪边转。
  只显示**友军**：按 `/map_obj` 的 `color` 做白名单（蓝系友军 / 红系敌人），敌人位置永远不会被画出来。
  关闭时连友机数据都不解析（`MapData.CollectFriendlies`）。
- **编队模式**（显示页新行，默认关）：收掉俯仰梯、数据带、数值区、导航与构型提示，视野中心完全留给外部视觉，
  只保留友机方位 + 速度/高度/航向三个读数。地形、失速、超速告警与击落播报仍然保留（平时不显示，触发才出现）。
  打开编队模式时编队辅助自动生效。

### 说明
- **高度差没做**：`/map_obj` 不含 z 坐标，单机拿不到对方高度。位置类信息（方位/距离/航向）都是单机数据。
- 依据来自 `tools/maperr_*` 两轮实测：友机位置与对方自报位置一致到 **1–2 m**（27 m–31 km 全距离段无衰减），
  所以位置类辅助不需要局域网数据链。

## v0.3.7 — 2026-11-10

### 修复
- **游戏在后台时，游戏那块屏（主屏）整块点不动**（反馈者："像被 HUD 蒙住了"，单实例也一样）。
  根因是 `wantVisible` 里的 `|| !cfg.HideWhenInactive`：把「后台不隐藏 HUD」打开后，覆盖层会一直
  留在游戏那块显示器上；而它自己的代码注释早就写了"顶层窗口即使返回 HTTRANSPARENT 也可能吃掉整片
  区域的点击，导致桌面不可用"。两者互相矛盾，这就是那个不可用状态。
  现在**无条件在游戏不进前台时隐藏覆盖层**（F1 面板打开期间仍然显示）。真机验证：同一份
  `hideWhenInactive=false` 配置，修前 `WindowFromPoint` 返回 `class=WtHudOverlayClass`，修后返回
  桌面窗口。

### 移除
- **删除「显示 > 后台隐藏」开关（连同 `hideWhenInactive` 字段）**。它当初是为了解决"HUD 一直显示在
  最前面"，而隐藏现在已经无条件生效，这个开关只剩一个坏处：关掉之后会造出上面那个"整块屏点不动"
  的不可用状态，等于给未来留了一个能重新踩回去的口子。老配置里残留的 `hideWhenInactive` 会被
  `System.Text.Json` 当未知字段忽略，不报错，下次 SAVE 自动消失（已实测 JSON 仍可正常加载）。

### 诊断
- **日志第二行打印关键配置**：`cfg: cursorHole=... show=... settings=... reset=... view=...
  pitchZero=... bankFlip=... bodyFixed=... exit=... save=... playerName=...`。
  以前排查 F10 / 点击问题只能反复问用户要 `hud-config.json`，现在一份日志就够。

## v0.3.6 — 2026-11-10（仅测试包）

### 修复
- **同时跑两个 WtHud 导致的热键失灵 / 整块屏幕点不动**（这是 F10 反馈与「像被 HUD 蒙住」的共同根因）：
  双开（重复双击，或自动提权重启时旧进程没退干净）时，后起的实例 `RegisterHotKey` 报
  `err=1409`（F10/F1 的热键归先起的那个实例），而先起的旧实例压在游戏窗口上会把点击吃掉 ——
  旧版本连点击回跳都没有，于是表现成「HUD 还在，但整块屏幕什么都点不了，只能 Alt+Tab」。
  现在加**单实例互斥锁**（`Local\WtHudOverlaySingleInstance`）：第二个实例直接提示并退出，
  不再出现两个 HUD 互相抢热键/抢鼠标。自动提权重启走 `--elevated-retry`，最多等 10 秒让旧进程退出。

## v0.3.5 — 2026-11-10（仅测试包）

### 修复
- **多显示器：切到另一块屏后点游戏画面回不到游戏**（只能 Alt+Tab，或点任务栏图标）。
  游戏以「无边框窗口」运行时，游戏没最小化、窗口还在屏幕上，但那一块屏被 HUD 覆盖层压着；
  在部分合成状态下覆盖层会把这一下点击吃掉（`WindowFromPoint` 实测能返回 `WtHudOverlayClass`），
  点击既不进游戏也不会切前台。现在覆盖层一旦真收到左键（正常穿透时收不到），就把这次点击
  转成「激活游戏」：`IsIconic` 时先 `SW_RESTORE`，再用 `AttachThreadInput` 借前台权限调
  `SetForegroundWindow`。日志会写 `overlay absorbed a click while the game was inactive -> activating game <hwnd>`。
  健康状态下这段代码永不触发，不影响穿透。

### 改进 / 诊断
- **日志被静默吞掉**：第二个实例（双开、或自动提权重启时旧进程还没退干净）打不开
  `wthud-overlay.log`（`append=false` + `FileShare.Read`），异常被 `catch { }` 吞掉，输出直接丢失
  —— 排查时会误以为"日志里只有一次 overlay start，所以没有双实例"。现在改落到
  `wthud-overlay-<pid>.log`，并在首行标注 `(main log busy -> ...)`。
- **`overlay start` 行补 `pid` / `ver` / `elevated`**：以前无法确认这份日志属于哪一次运行、
  哪个版本、是否管理员，自动提权重启（一次启动 = 两个进程接力）时尤其分不清。

## v0.3.4 — 2026-11-10

### 修复
- **游戏以管理员身份运行时，游戏内热键全部失效**（F1/F10/F9/F7/F8/F11 按了没反应，必须先按 Win 切到桌面才灵）：
  游戏进程提权后，Windows UIPI 会把非管理员进程的全局热键挡在前台窗口之外。现在启动时（以及游戏重启后）比较游戏与
  WtHud 的权限：游戏是管理员而 WtHud 不是 → **自动以管理员身份重启自己**（一次 UAC；`--elevated-retry` 防循环；
  UAC 被取消时日志明确提示手动以管理员运行）。反馈者已验证管理员运行后 F1/F10 正常。
- **F1 面板打开时 HUD 自动隐藏**：可见性判断 `wantVisible` 漏了 `settingsOpen`，面板抢到前台后 `foreground=false`
  就把覆盖层藏了。现在面板打开期间强制显示 HUD（改设置能实时看到效果）。
- **面板 SAVE 后热键重注册全部失败**（日志 `hotkey N ... could not be registered (already in use?)`）：
  `ApplyHotkeys` 在 MFD 的 STA 线程执行，而 `UnregisterHotKey/RegisterHotKey` 是线程绑定的，注销不掉原注册。
  现在改回由 overlay 线程重建；失败日志带 Win32 错误码；注册失败会自动重试最多 3 次（覆盖自动提权重启时旧进程
  还没释放热键的瞬间）。

## v0.3.3 — 2026-11-09

### 新增
- **PULL UP 提前量可配置**：`告警页 → PULL UP 提前量`（秒，默认 **5.0**，范围 1.5–10）。
  触发条件改为 `TTI < 提前量`（原来硬编码 3.5 s，高速俯冲时来不及拉）。
  解析顺序同其它按机型参数：**机型覆盖 > 机型档案（`pullUpTti`）> 全局（`pullUpTtiS`）**。
- **SPLASH 视觉加强**：位置在**屏幕中心上方**（俯仰梯中部），实心绿底 + 深色字，
  下面用无框绿字显示被击落目标名；**无动画**（直接出现、1.2 s 后直接消失）。
  告警语言为中文时显示「击落」（两字按固定字距排、框宽按内容收紧，避免中间空/分太开），英文为 `SPLASH`。
- **删除「极速依据」开关**：现在本来就是 IAS / Mach **双路同时判断**（任一超限即告警），
  该开关只影响日志文案，已从告警页和配置里移除（`overspeedByMach` 字段删除，旧配置里多余字段会被忽略）。
- **SPLASH 击落播报**：自己击落敌机时在 HUD 中央下方弹出大号 `SPLASH` 绿框 + 被击落目标名（2.2 s，
  淡入淡出；连续击杀排队播放）。
  - 数据源：8111 `/hudmsg`，4 Hz 增量轮询，按 `id` 去重（8111 会重复推送同一条）
  - **只认「击落了」**：AI/地面目标的「击毁了」、自己被打下、其它玩家的击杀都不播报
  - 解析前清洗：`^DFCN^` 这类联队/颜色标记（因人而异）、U+200B 零宽字符、前导 `⋇ ◄`
  - 网络/解析失败完全静默，不影响 HUD 主循环
- **显示页新增两行**（追加在末尾，不打乱现有行）：`击落播报` 开关、`玩家昵称` 文本输入
  - 文本输入页：ASCII 直接打字、`Ctrl+V` 粘贴（中文昵称用粘贴）、确认保存 / 返回取消
  - 昵称为空时开播报会提示「先填玩家昵称」；8111 没有可靠的自我标识，必须手动填

### 修复
- **F/A-18A 一拉杆就闪 `STALL`**：座舱 AOA 指示器（`aoa_indexer1`）之前是单帧 `>0.9` 立刻点亮 STALL；
  F/A-18A 的指示器在 0.9 附近抖动，于是拉杆瞬间就闪。现在要求**持续 200 ms** 才点亮、回落到 0.85 以下才复位。
  同时 `stall level` 日志补充 `cal/idx` 字段，仍闪时可直接看是「指示器」还是「AoA 超阈值」触发。
- **「写入层：自动」不生效**：识别到机型时，自动模式下的编辑仍然写进**全局**层，必须手动选一次机型才会写覆盖。
  原因：`Scoped.Set` 用 `EditScope.IsGlobal`（`Target == null`）判断，而自动模式下 `Target` 本来就是 null。
  现在：非按机型行 / 显式全局 → 写全局；自动且识别到机型 → 写该机型覆盖；自动且没识别到机型 → 退回全局（编辑页有琥珀色提示）。
- `scopetest` 扩到 **38 项**（新增：自动写覆盖 / 不动全局 / 显式全局 / 无机型退回全局 / 非按机型行永不写覆盖 / PULL UP 提前量三层）。

### 工具 / 内部
- 新增 `Telemetry/HudKillFeed.cs`（清洗 + 只解析「击落了」）与 `Telemetry/HudMsgWatcher.cs`（轮询/去重）。
- `selftest` 新增 6 项 killfeed 检查；`preview ... splash`、`mfdpreview ... display2` 可出图检查。


## v0.3.2 — 2026-11-09

### 新增
- **旧设置窗体剩余可调项迁入 MFD 面板**（迁完后旧窗体已删除）：
  - 显示页：`地面延迟`（0–3000 ms，原仅诊断页只读）、`续航系数`（0.5–3.0，原只读）、`构型调试块`开关
  - 告警页：`极速依据`（IAS / MACH，即原来的"超速按马赫数判定"）
  - 显示页移除与诊断页重复的 5 个只读诊断行（state/indicators/map_obj/map_info/版本）
- **删除旧设置窗体** `UI/SettingsForm.cs`（307 行）与 `Program.OpenSettings()`（82 行，已无调用点）。
  至此 F1 面板是唯一设置入口；旧窗体里除了「纯机体固连」（运行态，F9 切换）之外的功能已全部覆盖。
- **恢复「从战雷 (.blk) 导入按键」入口**：旧 `SettingsForm` 从 F1 切换到 MFD 面板后就没有调用点，导入按钮等于失联。
  现在按键页第 2 页底部有「从战雷 (.blk) 导入按键」动作行：选战雷导出的 controls .blk → 自动读取
  **减速板 / 计分板**两个键（DirectInput scan code → `H` / `CTRL+N` 这种格式），写入草稿并提示「记得 SAVE」
  （CANCEL 可回退）。
- **告警页新增「下降率告警」**（m/s，默认 40）：与其它阈值一样支持三层解析
  **机型覆盖 > 机型档案（`sinkRate`）> 全局（`sinkRateMs`）**；详情页显示带来源标记。
- **按键页补全可编辑键**：俯仰零位校准 `F7`、坡度方向翻转 `F8`、纯机体固连 `F9`、状态复位 `F5`、
  长按隐藏 `U`、失速迎角校准 `CTRL+ALT+S` —— 这些以前只能在旧版设置窗体/F1 面板里改，
  现在直接进按键页对应行 → 捕获页重新按键即可。
- **按键页只读区显示固定组合键**（不可改）：
  `CTRL+ALT+↑/↓`（HUD 上下偏移）、`CTRL+ALT+PgUp/PgDn`（视场角 ∓1°）、`CTRL+ALT+R`（滚转耦合 0/1）。

### 修复
- **雷达高度单位（重要）**：8111 的 `radio_altitude` 实际是**英尺**，之前当米用，导致 HUD 的 RA（雷达高度带）
  和 PULL UP 判定偏高 **3.28 倍**。现在解析时换算成米（1000 ft → 304.8 m），RA 阈值（<50 m 黄 / <10 m 红）
  和 PULL UP 的 tti 估算随之正确。
  验证方法：同一帧里 baro=91 m 时 raw=205，若按米算「离地 > 绝对高度」物理上不可能；按英尺 205 ft = 62 m AGL 才合理。
- **机型详情页串台**：详情页改用 `SettingsRouter.GetForVehicle(cfg, 本页机型, ...)` 读取；
  之前用 `Scoped.Get` 会跟随面板当前编辑的机型，导致后改的 j16 数据覆盖 f4j 的显示。
- **按机型参数真正生效**：`perVehicleOverrides` 接入 HUD 运行时（新增 `Hud/EffectiveSettings.cs`）——
  俯仰零点 / 坡度修正 / 矢量修正 / 失速迎角 / 迎角告警 / 极速 IAS / 极速 Mach / 下降率告警
  现在都按当前机型解析（机型覆盖 > 机型档案 > 全局）。之前这些按机型值只在面板里显示，HUD 实际仍用档案/全局值。
- 极速阈值优先级：机型显式覆盖 > 座舱 Vne > 机型档案 > 全局（用户设置优先）。
- 删除遗留的 `AirframeDb.StoreAlertOverrides`：旧逻辑在 SAVE 时把全局告警值写进当前机型档案，
  形成和 `perVehicleOverrides` 并存的第二套按机型数据（也是数值对不上的来源之一）。

### 显示 / 交互
- 机型详情页改为显示「生效值 + 来源」：`机型` / `档案` / `全局`。
  之前没有按机型覆盖时显示「默认」，看起来像改了没生效；现在全局回退会明确标「（全局）」——
  例如在未识别机型时改的值会显示成 `850 km/h（全局）`，一眼能看出它影响了所有机型。
- 数值编辑页顶部改为显示**写入层**，而不是游戏检测到的机型：
  - 已选机型：`写入层：机型 a_10a`
  - 自动识别的机型：`写入层：机型 xxx（自动）`
  - 没选机型：`写入层：全局（未识别机型，会影响所有机型）`（琥珀色警告）
  - 非按机型的行：`全局设置（所有机型共用）`

### 工具
- 新增自检 `WtHud.exe scopetest`（28 项：覆盖独立、优先级、回退、来源标注、详情页不串台、下降率三层）。
- `mfdpreview <out.png> detail <机型id>` 可直接渲染指定机型的详情页。
- `mfdpreview <out.png> editscoped` 渲染按机型行的编辑页（看写入层提示）。
- `mfdpreview <out.png> alerts|keys|keys2` 渲染告警页 / 按键页两页。

## v0.3.1 — 2026-11-08

### 调整
- **地平线更醒目**：加长到 ±7.4°、线宽 ×2，平飞时与两侧短线连成一条贯穿的长横线。
- **俯仰梯新增机头基准短线**：固定在梯子锚点高度、不随坡度旋转；梯子移动时读短线对准的刻度即机头
  当前俯仰；平飞时短线内端与地平线端头相接，读作一条完整长线。
- 为避让加长后的地平线，`ACC`/`M`、`V/S`、导航 `AF/AF!` 读数做了 0.3°–2.4° 的微调（不压字）。

### 工具 / 内部
- `preview` 新增 `level`/`pitch5`/`bank30` 视图与 `WT_PREVIEW_ATT="pitch,bank"` 任意姿态覆盖；
  `dumpgeo` 支持指定俯仰/坡度，便于做布局碰撞检查。
- 删除无调用的 `FusionNativeBias` 遗留测试函数；HUD 几何常量集中到 `HudGeometry` 顶部。

## v0.3.0 — 2026-11-08

### 新增
- **参数作用域**：8 项按机型参数（俯仰零点/俯仰符号/坡度修正/矢量修正/失速迎角/迎角告警/极速 IAS/极速 Mach）
  支持机型覆盖；生效顺序「机型覆盖 > 全局 > 内置默认」；`perVehicleOverrides` 持久化；
  编辑页顶栏显示当前层，数值行可「手动选择机型」切换；开关与点击式枚举保持全局。
  清单自动生成到 `docs/settings-scope.md`。
- **回归快照**：F1 面板第 9 个模块，列出 `temp\` 下 SAVE 快照（倒序），二次确认后恢复；
  恢复不自动 SAVE，清本次会话快照并写 `*-restore.json` 审计。
- 每次改动写 `temp\session` 中间快照；CANCEL 回退到 F1 打开时的快照点。
- 面板所有二级页支持鼠标单击选中、双击执行（确认页可直接点「确认/取消」）。
- DIAG「复制诊断信息」写入剪贴板（`/state`、`/indicators`、`/map_obj`、`/map_info`）。

### 修复
- CANCEL 未清空会话中间快照。
- 机型详情 RESET 后仍显示旧的按机型覆盖值。
- 俯仰方向检测改为对比「游戏俯仰 vs 实际显示的估计俯仰」（原用航迹角）。
- 切换作用域后编辑页输入框仍显示旧层数值。
- 确认页鼠标无响应；高亮「取消」时 CONFIRM 仍执行确认。
- 快照确认页按「取消」侧键进入空白页。

### 调整 / 内部
- 面板二级页（确认/数值/色板/选机型/俯仰检测/快照/帮助/详情）全部迁入页面层；
  `tools/scan_page_migration.py` 8 页全部 CLEAN。
- 编译 0 error / 0 warning（含可空性清理）；删除大量遗留旁路字段与死分支（无行为变化）。

## v0.2.1 — 2026-11-08

### 修复
- **多显示器下点击回游戏失效**：覆盖层改为只覆盖游戏所在的那块显示器（之前铺满整个虚拟桌面，
  可能影响其它屏幕的点击与焦点）。
- 覆盖层重新显示时位置被重置到 (0,0)，导致副屏上 HUD 跳到屏幕左上角。
- 游戏换到另一块显示器时，覆盖层与 HUD 偏移不同步（现在检测到换屏会跟随）。

## v0.2.0 — 2026-11-08

### 新增
- **多显示器支持**：覆盖层铺满整个虚拟桌面，HUD 按游戏窗口中心定位；F1 面板在游戏所在
  显示器居中打开，不再「随机出现在某块屏幕上」。
- **窗口化 / 非 100% 缩放适配**：HUD 的中心偏移与角度→像素比例按游戏客户区计算，
  1080p 窗口、150% 缩放下都能正确居中且大小正常。
- **光标洞自定义**：「显示」页新增 `光标洞 X / Y`（±1200px），可与原有半径一起手动对准
  游戏光标。
- **HUD 文案中文化**：起落架（收/放）、襟翼（收/放）、减速板（收/放）、燃油、高度、网格。

### 修复
- 面板保存后自定义按键不生效（需重启）——现在 SAVE 即重新解析键位并刷新热键。
- 中文告警文字被英文宽度算法裁切（`下降率` 等框过窄）——按 ASCII 0.62em / 中文 1.0em 计算。
- 机型数据库误收坦克（`tankModels/*`）——现在只收集飞机，并清理了已误收条目。

### 调整
- 「显示」页收纳：插值平滑、地面隐藏、地面隐藏速度、座舱隐藏、机头视角隐藏。
- 「视角与姿态」页收回：俯仰零点。

## v0.1.8 — 2026-11-07

### 新增
- **全真导航 · 友军防空**：HUD 显示最近友方 SPAA 的方位与距离（`AA ↗ 190° 7.8km`），
  距离上限默认 60 km，可在「告警」页调整（0 = 关闭）。
- **坡度耦合方式**：新增「自动 / 开 / 关」，全真座舱视角下坡度梯随滚转。

### 修复
- 全真模式地面单位解析用错字段（`sx/sy` → `x/y`），导致坐标恒为 0、AA 永不显示。
- `GroundUnits` 解析后未赋值，列表始终为空。
- 关闭俯仰梯时地平线仍在显示（现随俯仰梯一起隐藏）。

### 内部
- MFD 面板底层重构起步：新增 `VirtualButton` / `RealButton` / `MfdInputRouter` / `MfdPageLayout`
  / `MfdScreenPage` 等可复用控件层，首页菜单已切到新框架。
## v0.1.7 — 2026-11-06

### 新增
- **MFD 设置面板（F1）**：机框与 25 个实体按键为 Blender 建模渲染；三级结构（主菜单 → 模块页 → 二级页）；
  侧键 = 选择、CONFIRM = 执行；鼠标可点选行（双击确认）。
- **数值手输页 / 键位捕获页**：数值可直接键入；键位按住组合键**实时显示**，松手冻结、再按重新开始。
- **执行类二次确认**：重置/导入/检查更新等需再确认；有未保存改动时 CANCEL 也会二次确认。
- **PAGE 仅在本模块内翻页**，顶栏显示页码；HELP 浮层；未保存 `*` 标记。
- **三作用域语言**：外板 / 屏幕 / 告警可分别设中英文，可跟随系统。
- **告警本地化**：STALL/PULL UP/SINK RATE/REDUCE SPEED/RETURN/AF/BINGO/AOA 支持中文，
  告警框宽度按当前语言文本实测宽度重算。
- **DIAG 实时诊断**：`/state`、`/indicators`、`/map_obj`、`/map_info` 的延迟与有效性，
  `/map_obj` 显示字节数与机场数量。
- **检查更新**：读取 GitHub 最新 release 并比对版本，只提示版本号，不下载。
- **面板自适应缩放**；按贴图轮廓裁剪窗口 region（无黑底）；F1 可开关面板（不再叠出多个窗口）。
- 新应用图标（头盔）；新增 `mfd`（独立面板）与 `mapprobe`（地图诊断）命令。

### 修复
- `map_obj.json` 空响应导致 JSON 解析异常中断整个地图轮询，连带 GRID/导航失效。
- 地图空帧导致机场指示/边界告警闪烁消失（加 5 秒宽限缓存）。
- 按键按下状态被永久保留（改为按下才暗、松开恢复）。
- SAVE 后关闭时仍弹「放弃修改」确认。
- 主菜单按 BACK 会误退出面板（根层级不再退出）。
## v0.1.6 — 2026-11-06

### 修复（重要）
- **外推快照丢失构型字段**：`Extrapolate()` 构造插值快照时没有复制 `gear/flaps/airbrake` 百分比，
  导致 `extrapolate: true`（默认）时这三个值恒为 0，**起落架/襟翼/减速板指示框永远不显示**。
  现已原样传递所有离散字段（含 `radio_alt` / `vne` / `aoa_indexer` / `hasHeading`）。
- **重绘条件缺失**：`FrameKey` 未包含构型框状态与文字，状态变化不会触发重绘；已补全，
  并为闪烁元素加入时间相位（否则闪烁会冻结在某一相位）。
- **起落架框缺失**：部分机型（如 J-16）起落架瞬间 0%→100%，没有过渡帧；新增状态直读，
  放下时恒显示 `GEAR DOWN`。

### 新增
- **A-10 家族减速板按键化**：A-10 采用副翼分裂式减速板（deceleron），`airbrake, %` 会随滚转抖动。
  `a_10*` 机型改为**按减速板键切换**常亮 `AIR BRAKE`，其它机型逻辑不变。
- **F1 支持导入战雷按键文件**：新增「减速板键」输入框与「从战雷按键文件(.blk)导入…」按钮，
  解析 `controls{hotkeys{ID_XXX{keyboardKey:i=<扫描码>}}}` 并翻译成 HUD 键位（支持组合键）。
- F1 新增「显示构型调试块」：在屏幕角落显示 gear/flaps/airbrake 原始值与标志位，便于排障。
- **俯仰符号按机型持久化**：自动判定（60 帧干净数据投票）后写入 `pitchSignByVehicle`，
  下次启动直接读取，不再每次重新猜测；`pitchSign` 手动覆盖仍优先。

## v0.1.5 — 2026-11-05

### 修复
- **无罗盘机型坡度不动**（阵风 C 等）：这类飞机的 `/indicators` 完全没有姿态与 `compass` 字段，
  转弯率推算恒为 0。现在改用**滚转速率积分**（低通后积分，停止滚转后 ~3 秒衰减回平飞）。
- **无罗盘机型导航方向反了**：航向缺失时"相对机头方位"退化成绝对方位。现在用
  **地图位置变化推算航迹（COG）** 代替航向：最近 2.5 秒位移 > 250 m 且跨度 > 0.8 s 时生效，
  航迹不可用时只显示距离、不显示箭头（`RETURN` 同样处理）。
- **超速/失速告警框在 Z 瞄准布局里与数据带脱节**：`REDUCE SPEED` / `STALL` 现在使用随动画外移的
  刻度带偏移计算位置，切换布局时始终贴着 `ACC` / `V/S` 读数。

## v0.1.4 — 2026-11-05

### 修复
- **俯仰梯方向颠倒**（F/A-18E 等）：部分机型（F/A-18E、MiG-19）的 `aviahorizon_pitch` 符号是反的，
  而 v0.1.2 起的"原生直通"不再纠正符号，导致梯子上下颠倒。现在按机型**自动判定符号**
  （用物理俯仰估计投票 40 帧），日志会打印 `native pitch sign for <机型>: -1`；
  也可用配置项 `pitchSign`（0=自动，+1/-1=强制）覆盖。

### 新增
- **敌方机场接近告警**：距最近敌机场小于 N 公里时，右下角 `AF! ↖ 8.4km` 从文本变成**闪烁框**，
  离开范围自动恢复。N 默认 **12 km**，F1 面板可调（`enemyAirfieldAlertKm`，0=关闭）。
- 诊断日志增加 `pitchSign=`，方便确认当前机型的俯仰符号判定结果。

## v0.1.3 — 2026-11-05

### 新增
- **失速告警**：三级判定 —— ①按机型校准（`Ctrl+Alt+S` 在抖振边缘记录该机型临界迎角，存 `stallAoaByVehicle`）
  ②座舱迎角指示灯（`aoa_indexer`）③通用兜底（默认 22°）。要求机翼"卸载"（Ny < 2.5）才告警，
  避免高速大过载拉杆误报；琥珀 = 预失速，红色 = 失速，显示在 `REDUCE SPEED` 同一列上方。
- **超速可按马赫数判定**：F1 面板新增「马赫阈值」与「按马赫数判定」开关；机型提供 `vne` 时仍优先用 vne。
- **`REDUCE SPEED` 闪烁红框**：超速时在 ACC / V-S 上方各闪一个（左框左边对齐 ACC 文本，右框右边对齐 V/S 文本）。
- 全要素预览模式 `all`（README 示意图即由此渲染）。

### 修复
- **续航偏短**：油耗估计把"地面加油/挂载导致的燃油上涨"误算成油耗，且过期估计一直沿用。
  现在燃油上涨会清空统计窗口，超过 8 秒未更新的油耗直接作废（显示 `--:--`）。
- 默认续航标定系数 1.30 → **1.00**（纯实测油耗）。
- `overspeedByMach` / `overspeedMach` 未被读取导致马赫超速判定失效。
- `RETURN` 边界警示上移，避免与 `AOA` 告警框重叠。

## v0.1.2 — 2026-11-05

### 新增
- **导航**：左下数值区增加 `GRID`（地图网格，如 F2）；右侧显示最近友方/敌方机场的相对方位与距离；
  距地图边缘过近时中下方闪烁红色 `RETURN ↑`（不随瞄准布局移动）。只读取玩家自身坐标与机场，**不显示敌方单位**。
- **地形告警**：`SINK RATE`（海拔 < 500 m 且下降率 < −40 m/s 持续 1 s）对所有机型生效；
  机型带雷达高度表时升级为 `PULL UP`，触发高度随下降率动态提高（按撞击剩余时间 3.5 s 判定）。
- **AOA / BINGO 告警**：迎角超过阈值闪 `AOA`，续航低于阈值闪 `BINGO`，阈值可在设置面板调整。
- **雷达高度带**：机型提供 `radio_altitude` 时高度带显示离地高度（标注 `RA`，< 50 m 黄、< 10 m 红），否则仍显示海拔。
- **超速阈值**：机型提供 `vne` 时自动使用（如 A-10A 921 km/h），否则用配置值。
- **地面隐藏**：停稳在地面 0.5 s 后隐藏 HUD（滑行时显示），速度/延迟可配置。
- **全部热键可配置**：除整体偏移、视场角、滚转耦合三个固定组合外，其余键位均可在设置面板自定义。

### 修复
- **坡度数据源错误**：内置地平仪机型（F/A-18E 等）此前读取 `bank` 字段（范围仅 ±8，并非坡度），
  导致坡度几乎不动；改为读取 `aviahorizon_roll`。
- **飞行矢量左右镜像**：横向偏移的 AoS 符号反了，可配置 `fpmAosSign` 修正。
- **F12 保存失效**：F12 被 Steam 截图占用，默认改为 `CTRL+F12`，注册失败会写日志。
- 热点键（M / CTRL+N 等）在按住修饰键时失效、修改后需重启才生效的问题。
- 双击 exe 无反应（默认走 probe 模式）与 30 秒自动退出。

### 调整
- 构型提示改用固定槽位（GEAR / FLAPS / AIRBRAKE / BINGO / AOA），框宽统一 5°、文字居中。
- 趋势条移到刻度带与读数之间；`AOA` 槽与 `FLAPS` 同行，`BINGO` 与 `GEAR` 同行。

## v0.1.1 — 2026-11-04

### 修复
- **坡度显示错误（重要）**：内置地平仪机型（如 F/A-18E）原来优先读取 `/indicators` 的 `bank` 字段，
  而该字段是一个范围仅 ±8 的其它量，导致坡度长期几乎不动。改为优先读取 `aviahorizon_roll`
  （真实滚转角，单位度，符号取负对齐约定），`bank` 仅作为无地平仪机型的兜底。
- **双击 exe 无反应**：无参数启动时默认走 `probe` 模式（6 秒后退出），现改为默认直接启动 HUD。
- **HUD 30 秒自动退出**：`overlay` 模式默认时长改为 0（一直运行，直到连按两次 F11）。
- **原生姿态被过度"修正"**：`AHRS GAME` 机型此前会做符号判定 / 偏置学习 / 滚转速率融合，
  在整圈横滚后反而失真；现改为**原生数据直通**。

### 新增
- `Ctrl+Alt+H`：循环光标洞尺寸（0 → 32 → 48 → 64 → 80 → 112 → 140 px），F12 保存。
  洞越小，越不会遮挡飞行矢量等中心符号。
- 光标看门狗：游戏在前台且系统报告光标可见时，每 150ms 补发一次 `WM_SETCURSOR`，
  让游戏重新隐藏光标（修复"残留箭头"）。
- 数据块 `FUEL` 显示剩余续航时间（滑动窗口最小二乘油耗估计 + 标定系数，`<2 min` 红色）。
- `ACC` 纵向加速度读数与趋势条（3 秒窗口最小二乘，平滑不跳）。
- 超速阈值、续航标定系数、光标洞尺寸均可在 F1 设置面板调整。
- 起落架 / 襟翼 / 减速板构型提示（运动中闪烁、到位常绿 `STB` 或常亮位置）。
- 坡度指针内显示滚转角与正飞/倒飞符号。

## v0.1.0 — 2026-11-04

首个公开版本：基于官方 `localhost:8111` 接口的只读 HUD 叠加层
（俯仰梯 / 地平线 / 坡度尺 / 飞行矢量 / 速度带 / 高度带 / 航向带 / 数值块 / 瞄准布局）。





