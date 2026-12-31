# WtHud 1.0.3-rc.1 — 动画时间轴 · 表达式二级页 · 显示模型 · 全量蓝主题（预发布）

> 发布日期：2026-12-31 · **Pre-release（预发布）**，非 Latest 正式版
> 许可证：GNU AGPL-3.0-or-later · 非官方工具，与 Gaijin Entertainment 无关
> 基线：1.0.2（tag `v1.0.2`）；本包由 `main` @ 本 tag 构建；1.0.2 的发布物/安装版未改动。

## 这个版本是什么

v1.0.3 的一轮**编辑器大版本**：动画、表达式、显示条件三条创作链路重做，外加全量界面蓝主题统一。首次以 `-rc.1` 预发布形式放出，方便先试用反馈，再决定是否转正式版。

## 本版亮点

### 1. 动画：PR/AE 式嵌入时间轴（模块 / 元素 / HUD 单元）
- HUD 预览页内嵌时间轴 dock：分轨（不透明度 / X 偏移 / Y 偏移 / 缩放）+ 曲线编辑，拖菱形关键帧、改时间/数值、缓动预设、`loop`/`once`、`gate`/`freeze`/`speed`、预设一键生成、撤销/重做（40 步）、关键帧复制/粘贴（Ctrl+C/V）、`↑↓` 状态优先级。
- **触发**：默认 clip 的 trigger 边沿表达式，上升沿从头播 once / 循环，false 回到 base。
- **多状态**：`states[]` 条件列表（按顺序首个命中），每个状态独立 clip（轨道/缓动/循环/速度/冻结/gate），进入状态本地时钟归零；默认 clip 未命中时生效；不嵌套。
- **状态条件/触发接表达式二级页**：状态行「ƒx 编辑…」→ 蓝色表达式页（动画模板优先、变量/函数、试算）；保存回写并刷新预览。
- **按条件自动选状态预览**：复选框开启后预览不强制状态，由 `WtHud.exe preview` 内按条件真实求值；标签显示「自动命中：巡航呼吸 / 告警闪烁」或「强制：…」。
- **预览变量覆盖**（仅预览，不写数据/不影响实机）：`inflight`、`alert_terrain_impact`、`terrain_impact_steady`、`alert_stall` 三态；`terrain_impact_tti`、`terrain_impact_blink_speed`、`aim_blend` 数值 → 可在编辑器直接预览 Cross 慢闪/快闪/常亮等状态机条件，并显示命中状态。
- **HUD 单元时间轴**：HUD 单元页「HUD 单元动画时间轴…」→ 选 `hud-units.json` 自定义单元 → 同一时间轴编辑 `animation`，修改即时写回 `hud-units.json`。
- **Cross 旧动画迁移**：`AnimationId=warning-flash` + `animationSpeedExpression/SteadyExpression` 首次保存转等价 inline clip（hold 关键帧、`(expr)/3.2`、`freeze`、gate/condition 保留）；迁移前后 preview/enginepreview 5 个时间点逐像素一致（10/10 maxdiff=0）；selftest 覆盖动态速度/常亮等价。
- **预览加载自定义 HUD 单元**：preview 1.0 分支追加 `hud-units.json` 单元（与 overlay 一致），自定义单元支持动画时间/状态；overlay 追加范围扩到全部 1.0 布局（classic 专属地形告警计算不变）。
- 播放性能：异步合并预览请求、单 worker、过期 generation 丢弃；播放时按耗时 60% 冷却跳帧（暂停/拖动取精确帧），`预览#N` 帧计数；分辨率不自动降。

### 2. 表达式二级编辑页（IDE 式）
- Inspector 的显示条件/显示公式/动画条件/旋转/俯仰/值表达式等改为整行 `ƒx` 按钮 → 蓝色模态页：多行等宽编辑（粘贴、Ctrl+Enter 保存、Esc 取消）、常用模板、变量/函数搜索插入、4 种样例场景试算、保存前编译校验、写回后自动预览。
- 已接入：显示条件、`Aim.Visible` 迁移、时间轴状态条件/触发、HUD 单元 Data 行（`ƒx 编辑表达式…`，visible* 显示模板 / animation* 动画模板）、MFD `EnabledWhen`、绑定 `Expression`/`Condition`、动作 `ValueExpression`/`Condition`。

### 3. 显示模型收口
- 新增运行时 `aim_active`（= aim_blend > 0.5）；表达式变量/模板提供 `!aim_active` / `aim_active`（保留 aim_blend 写法）。
- Inspector 模块/元素检测旧 `Aim.Visible=false`：黄色「显示模型」提示 + 「把「瞄准时隐藏」并入显示条件」一键合并 `(旧条件) && (aim_blend <= 0.5)`，保留 Aim 偏移/缩放，`Aim.Visible=true`。
- 工具栏「迁移预检」（及 编辑 菜单）：列出全部待迁移模块/元素与合并结果 → 「全部迁移（N 项）」一次应用，可 Ctrl+Z 撤销；保存仍手动。
- 修复多单元 custom 模块 `module.Visibility` 往返丢失（`HudProjectBridge.ReverseUnits` 非 root 分支恢复并按同条件清空元素级重复）。旧 `Aim.Visible=false` 运行时继续兼容；区域/分组/槽位无 Visibility 字段不在预检/迁移范围。

### 4. 全量蓝主题统一
- 旧 `EditorUi` 深灰黑调色板整体并入主页面蓝主题（覆盖 HUD 单元页、变量页、MFD 页面/绑定动作/总线、运行时设置、遥测字段、引擎功能、项目/组合等 382 处引用）。
- App.xaml 对话框 fallback（Button/TextBox/CheckBox/ComboBox）换蓝；`DataGridColumnHeader` 蓝底蓝字；蓝色 `ScrollBar` 模板（纵横双向）；fallback 按钮圆角 8px。
- 时间轴 dock + Canvas 改主蓝（蓝底/蓝行/绿曲线/青关键帧/金选中）。
- 新页面（表达式页、编辑 HudUnit、迁移预检、预览变量覆盖、HUD 单元时间轴选择器）均与主页面统一。

## 预发布已知问题 / 未验证项
- **HUD 单元 Data 行完整回环**（选 Data 行 → 表达式页 → 写回 → 应用）未做键盘级点测；按钮/提示路径已实测。
- **MFD 绑定 Expression / EnabledWhen** 的保存→应用→落盘路径仅编译通过；Actions、绑定 Condition 打开路径已点测。
- HUD 单元时间轴上的多状态/ƒx、元素级时间轴、元素级批量迁移尚未逐个 UI 实测。
- 旧工作台中个别对话框未逐个点开截屏（共用 EditorUi/App fallback，已抽测 HUD 单元/变量/MFD 页面/MFD 绑定动作/时间轴）。
- 使用手册仍为 **1.0.2** 版，未按 1.0.3 新编辑器界面重编。
- 区域/分组/槽位旧 `Aim.Visible` 不在显示模型迁移范围。
- 测试以 `selftest` + CUA 实拍为主，无自动化 UI 测试。
- 版本号 `v1.0.3-rc.1` 为预发布；升级通道/更新清单（stable 通道）未按此预发布更新，请手动下载安装。

## 下载与安装（预发布资产）
- `WtHud-1.0.3-rc.1-portable-win-x64.zip` — 免安装版（自包含 .NET，解压运行）。
- `WtHud-1.0.3-rc.1-setup.exe` — 统一安装器（主程序 + 可选 TerrainKit / FlightLog；内置 .NET 8 Desktop Runtime 8.0.34）。
- `WtHud-1.0.3-rc.1-tools-win-x64.zip` / `WtHud-1.0.3-rc.1-terrain-kit-win-x64.zip` — 可选组件（与 1.0.2 相同的配套，版本号随包）。
- 反馈时请附：WtHud 版本 `v1.0.3-rc.1`、复现步骤、相关工程/截图；已知问题见上。

## 验证
- `WtHud.exe selftest`：**0 FAIL**（含 animation migration v1 等价、trigger/states、aim_active 等新增断言）。
- 关键 CUA 实拍与记录见仓库 `wt-hud-test/`：`anim-hudunit-demo/`、`cross-migration-test/`、`display-model-test/`、`timeline-condition-test/`、`theme-sweep/`、`theme-sweep/全量主题统一测试记录.md`。
