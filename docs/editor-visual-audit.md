# 编辑器视觉巡检与修复（post-rc.4 第九版）

方式：用 CUA 打开 `wt-hud-test\WtHud.Editor.exe`，按原生像素截图检查主工作台、HUD 单元工具栏、单元编辑弹窗、导入布局弹窗、保存组合弹窗与 Hub 库窗口；再对照 `Themes/Colors.xaml`、`EditorWindow.xaml` 与 `EditorUi` 定义定位原因。

## 发现并修复的问题

### 1. 主工作台禁用按钮白底白/灰字（“撤销 / 重做”）

- **现象**：顶部工具栏 `撤销`、`重做` 在禁用时变成纯白方块 + 浅灰文字，在蓝图蓝背景上非常刺眼；其它禁用按钮同样受影响。
- **原因**：`SecondaryButton` 只设置了 `Background/Foreground`，没有自定义模板；WPF 默认 Button 模板在 `IsEnabled=False` 时套用系统白色 disabled 外观。
- **修复**（`EditorWindow.xaml`）：
  - 给 `SecondaryButton` 与 `PrimaryButton` 各加一套 `ControlTemplate`：`CornerRadius=8`、1px 边框、`TextElement.Foreground` 绑定；
  - hover / pressed 使用工作台 `RaisedHoverBrush` / `InputBrush` / `AccentHoverBrush` / `AccentPressedBrush`；
  - disabled 统一为 `PanelBrush` 底 + `BorderBrush` 边 + 0.62 透明度 + `TextDisabledBrush` 文字。现在“撤销/重做”是低对比的暗蓝按钮，仍可辨认但明显不可点。

### 2. HUD 单元工具栏按钮被裁掉 + 黑色按钮与蓝图主题不搭

- **现象**：`HUD 单元` 页单行 `DockPanel` 里左侧长提示 + 右侧 10 个按钮，窗口宽度稍窄时只剩 `添加子单元 / 组合图元… / MFD 自定义页面…`，其它 7 个按钮被裁出视野（自动化树里存在但点不到、看不到），且按钮是本地 `EditorUi.Panel` 深灰，和蓝图蓝背景冲突。
- **修复**（`EditorWindow.EngineUnits.cs`）：
  - 改为两行 `StackPanel`：提示文本 `TextWrapping=Wrap` 独立一行（用 `TextSecondaryBrush`），下方 `WrapPanel` 放全部按钮，窗口变窄时自动换行；
  - 按钮清掉本地 `Background/Foreground/BorderBrush`，套用窗口的 `SecondaryButton` 样式；`安装为自定义功能` 改用 `PrimaryButton`（青底深蓝字）；
  - 顺序调整为：添加子单元、组合图元…、编辑选中…、安装为自定义功能、新建单元、删除选中、导入 JSON…、导出 JSON…、功能包信息…、MFD 自定义页面…；现在 10 个按钮全部可见、可点。
- 截图：`docs/screenshots/editor-visual-audit-hud-units.png`。

### 3. 单元编辑弹窗下拉框白底白字（角色 / 图元 / 锚点完全看不到值）

- **现象**：`编辑选中…` 弹窗顶部三个 ComboBox 是白色空框，选中值（如 `Readout` / `Tape` / `MiddleRight`）不可见；其它独立弹窗里的 ComboBox 同样受影响。
- **原因**：主窗口 `EditorWindow.Resources` 有自定义深色 ComboBox 模板，但弹窗是独立 `Window`，不继承主窗口资源；WPF 原生 ComboBox 忽略 `Background`/`Foreground` 的本地设置，所以白底 + 浅色字。
- **修复**（`App.xaml`）：把工作台 `Themes/Colors.xaml` 合并进 `Application.Resources`，添加**应用级弹窗兜底样式**：
  - `ComboBox` 自定义模板（输入底色 `#11151B`、1px 边框、圆角 6、浅色文字、右侧箭头、下拉弹层使用 `PanelAltBrush`/`BorderStrongBrush`）；
  - `ComboBoxItem`、`TextBox`、`CheckBox` 的深色兜底样式；
  - `Button` 兜底模板（圆角 6、1px 边、hover/pressed 用透明度反馈、disabled 降透明度 + 置灰文字），修掉弹窗里禁用按钮的白色系统外观；
  - 主窗口自带更完整的样式（Window.Resources 优先于 App.Resources），Hub 用显式 `HubButtonStyle`，均不受兜底样式影响。
- 验证：`编辑选中…` 三个下拉框现在清晰显示 `Readout` / `Tape` / `MiddleRight`，深色输入底 + 浅色字；`清空（用主题色）` 等弹窗按钮统一为深色圆角。
- 截图：`docs/screenshots/editor-visual-audit-unit-edit.png`。

### 4. 导入布局弹窗的默认按钮观感

- 之前使用系统默认按钮（浅色立体感）与深色内容不搭；应用级 Button 模板后，`FFR-31MR/D` / 文件夹 / 文件选择与 `取消` 全部为深色圆角按钮，hover 有透明度反馈；深色背景、浅色文字可读。
- 截图：`docs/screenshots/editor-visual-audit-import-dialog.png`。

### 5. 保存组合弹窗：参数说明被裁切 + 下方大片空白

- **现象**：`保存为组合图元` 弹窗里参数说明是一行超长文本，右侧被窗口截断（`…颜色参数用 data 的 color/` 后面看不到）；窗口 600 高但内容只到 ~450，下方空一大块。
- **修复**（`EditorWindow.Composites.cs`）：
  - 参数说明拆成两行可换行文本（“参数（可空；每行 key=默认值）” + “部件 Data/Text 用 {{key}} 引用；颜色参数用 data 的 color/fillColor 等。”）；
  - 弹窗改为 `Width=580, SizeToContent=Height, MaxHeight=760`，随内容收高；
  - 多行参数输入框 `VerticalContentAlignment=Top`，输入多行时从顶部开始。
- 截图：`docs/screenshots/editor-visual-audit-save-dialog.png`。

## 检查结论 / 未改项

- Hub 库窗口在上一版已统一为工作台蓝图主题（`composite-library-hub.png`），本轮应用级 `Button/TextBox/ComboBox` 兜底样式不影响 Hub 的显式 `HubButtonStyle` 与主题资源。
- 弹窗（单元编辑、导入、保存组合等）仍是既有 `EditorUi` 石墨深色，不是蓝图蓝；这是编辑器原有表单风格，本轮只修可读性/裁切/禁用态，**没有**把所有弹窗整体换皮（如需可下一步统一）。
- `HUD 单元` 页的树/详情内容区仍是深色（工作台原本就是蓝图外框 + 深色内容区），本轮把其工具栏按钮改回蓝图样式；树/详情未换皮。
- 其它未逐一截图复核的弹窗（MFD、变量、遥测等）会共享应用级 ComboBox/Button/TextBox 兜底样式，理论上同样改善；如需全量走查可继续逐页截图。

## 验证

- `WtHud.sln` 0 error；`selftest` **962 PASS / 0 FAIL**（纯 UI 样式/布局变更，无核心逻辑改动）。
- CUA 截图实测：主工作台（撤销/重做禁用态、10 个 HUD 单元按钮全部可见）、单元编辑弹窗（下拉可读）、导入布局弹窗、保存组合弹窗、Hub 蓝图主题。
- Editor 重新部署到 `wt-hud-test`；`SHA256.txt` 已刷新；测试过程未写入 `hud-composites.json` 等数据。
