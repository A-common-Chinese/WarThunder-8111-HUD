# War Thunder HUD (8111)

**简体中文** | [English](#english)

用官方 `localhost:8111` 接口驱动的**战争雷霆平视显示器（HUD）叠加层**，反作弊安全：**不注入、不读内存、不改游戏文件、不拦截网络、不自动操作**。

A military-style HUD overlay for **War Thunder**, driven entirely by the official local API on `http://127.0.0.1:8111`. Read-only: no injection, no memory reads, no game-file modification, no packet interception, no automation.

[![Latest Release](https://img.shields.io/github/v/release/A-common-Chinese/WarThunder-8111-HUD?label=latest%20release&color=green)](../../releases/latest)

---

## 这是什么

WtHud 把 War Thunder 的 8111 遥测画成一套可自定义的军用风格 HUD，叠加在游戏画面上：

- **三套官方布局**：布局1（经典绿色全功能）、布局2（三环 + 双数据带）、FFR-31MR/D（科幻风格）；都可在编辑器里整套切换，或作为自建 HUD 的起点。
- **游戏内 MFD 设置面板**（`F1`）：不用退出游戏，改显示、单位、告警阈值、AOA 单位、视角、键位、数据链、编队、面板与语言、快照与诊断。
- **可视化编辑器**（`WtHud.Editor.exe`）：实时预览、画布拖动、HUD 单元与组合图元、全部文本、全局主题、MFD 自定义页面、变量、引擎功能与遥测字段。
- **飞行日志分析 FlightLog**：把录制数据或 `.wrpl` 回放生成翻页式 HTML / PDF 复盘报告。
- **离线地图包 / 地形撞击告警**（可选）：基于离线地形预测 AGL，配合 8111 数据提前提示地形撞击。
- **编队辅助与数据链**：双机编队引导、长机/僚机参数、转向辅助，局域网 UDP 交换高度。
- **AI / MCP**：把参考图交给 MCP Agent 生成可编辑 HUD 草稿（草稿是基础，不是一键完美复刻）。

完整操作、截图与排障见 [使用手册（user_manual.pdf）](../../releases/latest/download/user_manual.pdf)；下文只做速览与入口说明。

## 下载

所有安装包都放在 [最新 Release](../../releases/latest)（标记 `Latest` 的版本）；不要下载 `Source code` 压缩包（那是源码，不能直接运行）。

| 文件 | 用途 |
|---|---|
| `WtHud-<版本>-setup.exe` | **统一安装器**（推荐）：主程序 + 可选「离线地图包 TerrainKit」「飞行工具 FlightLog」；自带 .NET 8 Desktop Runtime，缺失时自动安装 |
| `WtHud-<版本>-portable-win-x64.zip` | 便携版：解压即用，不需要安装 .NET |
| `WtHud-<版本>-tools-win-x64.zip` | 独立 FlightLog 工具包（未装统一安装器的 FlightLog 附件时使用） |
| `WtHud-<版本>-terrain-kit-win-x64.zip` | 独立离线地图包（TerrainKit） |
| `user_manual.pdf` | 《使用手册》正式 PDF；**不随安装包/便携包内置**，请从这里下载 |
| `SHA256.txt` | 各下载文件的 SHA-256 校验值 |

### 安装版（统一安装器）

1. 运行 `WtHud-<版本>-setup.exe`。安装路径固定为 `%LocalAppData%\Programs\WtHud`，不提供改路径选项。
2. 「可选附件」页可勾选/取消 **离线地图包 TerrainKit**（约 250 MB）与 **飞行工具 FlightLog**（约 80 MB）；两者默认勾选，不需要可取消，之后重跑安装器也能补装。分别装在程序目录的 `terrain-kit\` 与 `FlightLog\`。
3. 「附加任务」页默认勾选 **创建桌面快捷方式**：自动创建桌面 `WtHud`、`WtHud 自定义编辑器`，以及勾选 FlightLog 时的 `WtHud FlightLog`。
4. 开始菜单会创建 `WtHud`、`WtHud 自定义编辑器`、`WtHud 飞行工具 FlightLog`、`WtHud 离线地图包（首次转换）` 等入口。
5. 程序装到 `%LocalAppData%\Programs\WtHud`，用户数据在 `%LocalAppData%\WtHud`；升级不会覆盖用户配置。
6. 安装器本身不需要管理员权限；只有系统缺少 .NET 8 Desktop Runtime 时，自动安装它才会弹一次 UAC。

> 安装器**不会**创建《使用手册》快捷方式。手册请从 [最新 Release 的 user_manual.pdf](../../releases/latest/download/user_manual.pdf) 下载（`使用说明.txt` 也会提示位置）。

### 便携版

1. 下载并解压 `WtHud-<版本>-portable-win-x64.zip` 到任意**可写目录**。
2. 双击 `WtHud.exe`；配置、日志与录制写在程序目录的 `data\`。
3. 升级时替换程序文件、保留 `data\` 即可。
4. 不用装 .NET，也不写注册表；不要把程序放进游戏根目录（启动器可能清理第三方 exe）。

### 校验与 SmartScreen

每个 Release 附带 `SHA256.txt`。PowerShell 校验：

```powershell
Get-FileHash .\WtHud-<版本>-setup.exe -Algorithm SHA256
```

结果应与 `SHA256.txt` 中对应项一致。当前版本没有代码签名证书，Windows SmartScreen 可能提示「Windows 已保护你的电脑」；确认来源是本项目 GitHub Releases 后，可选择「更多信息 → 仍要运行」。

## 快速上手

1. 把 War Thunder 的显示模式设为 **无边框窗口（Fullscreen Window）**；独占全屏无法叠加。
2. 先启动游戏（8111 服务随游戏启动；试飞 / 自定义战斗需勾选「允许使用网页界面」）。
3. 启动 `WtHud.exe` 或桌面快捷方式 `WtHud`。HUD 会自动叠加在游戏上；游戏不在前台时自动隐藏。
4. 按 **`F1`** 打开 MFD 设置面板；按 **`F10`** 开关 HUD；按 **`F11` 两次** 退出；托盘图标右键也可显示/隐藏、检查更新或退出。
5. 想换布局或改 HUD：启动 `WtHud.Editor.exe` → 顶部「导入布局」选官方布局 → 或「新建 HUD 项目…」开始自己的工程。

第一次使用建议先读 [使用手册](../../releases/latest/download/user_manual.pdf) 的第 01–04 章；MFD 与编辑器分别见第 08、10 章。

## 官方布局

三套官方布局随程序提供，放在 `configs/styles/`，都是 1.0 工程格式；可在编辑器顶部「导入布局」直接切换，或「新建 HUD 项目…」以其为起点。

| 布局 | 风格与内容 | 适合 |
|---|---|---|
| **布局1** | 经典绿色主题：左右速度/高度带、左上数据块、俯仰梯与坡度盘、构型提示、告警、击落播报等；地形撞击告警 Cross 仅此布局启用 | 习惯传统读数布局、想要功能最全 |
| **布局2** | 三环（AOA / IAS / FUEL）+ 双侧数据带；读数分层更清楚、画面更简洁；瞄准模式（`Z` / 鼠标右键）平滑重排 | 喜欢干净、易读的现代 HUD |
| **FFR-31MR/D** | 模仿《战斗妖精雪风》的科幻风格：顶部半环航向、左右立体环、俯仰梯、FPM、燃油环表、四类告警变色、POI 方向指示 | 喜欢科幻风格 |

预览与各布局说明：[布局1](configs/styles/布局1/README.md) · [布局2](configs/styles/布局2/README.md) · [FFR-31MR/D](configs/styles/FFR-31MR-D/README.md) · [总览](configs/styles/README.md)

切换布局：编辑器 → 顶部「导入布局」→ 选「布局1 / 布局2 / FFR-31MR/D」→ 确认。导入前会自动备份当前 `hud-*` / `mfd-*`；键位、玩家昵称、数据链等本机设置（`hud-bus.json`）不受影响。切回旧布局随时可用同一入口。

## HUD 上有什么

![HUD 第三人称](docs/screenshots/hud-01-third-person.jpg)

- **姿态与基准**：俯仰梯、地平线、坡度盘与滚转读数、飞行路径矢量 FPM；支持瞄准布局平滑重排（`Z` 开关 / 鼠标右键长按）。
- **两侧数据带**：速度带 / 高度带（或环表）；趋势条零点对齐屏幕中心；米/公里、英尺/海里、km/h、节、ft/min 等显示单位可选；内部与数据链始终公制。
- **数据块与数值**：速度、高度、马赫、G、升降率、AOA、燃油/续航等；AOA 指示器可按机型选「默认（归一）/ 度数 / 关闭」。
- **构型提示**：起落架、襟翼、减速板、机翼/座舱相关状态；A-10 家族减速板按切换常亮显示。
- **击落播报（SPLASH）**：自己击落玩家时提示；需在「显示 → 显示效果 → 玩家昵称」填入与游戏一致的昵称（中文可 `Ctrl+V` 粘贴），并在「显示 → 导航与提示」开启。
- **导航与提示**：网格坐标、最近友方/敌方机场方位距离、边界告警、低油量 BINGO、失速/迎角/超速/下降率/PULL UP 等告警；只使用自身/机场/友军数据，不显示敌方单位。
- **编队辅助与数据链**：友机方位与距离、400 m 编队引导、长机/僚机参数、转向辅助；数据链通过局域网 UDP 48017 交换高度（两台都开 WtHud，首次自动分配节点 ID，无需手工配对；需放行防火墙）。
- **按机型覆盖**：失速迎角、迎角告警、超速阈值/提前量/余量、下降率、PULL UP、俯仰零点/符号、坡度/矢量修正、雷达高度单位、AOA 指示器等 15 项可按机型分别设置。
- **地形撞击告警**（需离线地图包）：按当前飞行矢量预测未来 AGL，在设定提前量/安全余量内触及时提示；仅布局1显示 Cross，不替代 PULL UP/SINK RATE。

> 顶级喷气没有原生姿态数据时，用航迹角 + AoA、滚转率积分等合成姿态，HUD 标注 `AHRS EST`；精度与限制见「已知限制」。

## MFD 设置面板（`F1`）

![MFD 显示页](docs/screenshots/mfd-display.png)

游戏内按 `F1` 打开；再按 `F1` 或 `CANCEL` 关闭并放弃本次修改，`SAVE`（底键 / `F12`，`Ctrl+F12` 也可）保存并关闭。

- 机框共 **25 个实体键**：顶键 `CONFIRM / BACK / UP / DOWN / HELP`；底键 `RESET / PAGE◂ / PAGE▸ / CANCEL / SAVE`；左右各 5 个侧键对应每页 10 行（左 n = 第 n 行左列，右 n = 第 n 行右列）。鼠标可点按屏幕行与机框按钮。
- 顶层页：**快捷 / 显示 / 数值 / 功能 / 记录 / 键位 / 地形地图**（地形页需离线地图包）。`PAGE◂/▸` 翻当前页内列表；回主菜单请按 `BACK`。
- 常用入口：`显示 → 单位制` 改单位；`显示 → 吊舱 / 导引头 / 视角` 开关视角；`显示 → 显示参数` 调刷新率（10–60，默认 30）与渲染挡位（原生 1.0× / 自动 / 平衡 0.75× / 性能 0.5×）；`显示 → 燃油 · AOA → AOA 指示器` 改 AOA 单位；`数值 → 告警阈值` 调告警；`键位` 改键 / 从战雷 `.blk` 导入；`记录 → 快照 / 机型 / 诊断` 处理恢复与排查。
- **保存语义**：绝大多数修改先进入本次会话草稿，按 `SAVE` 才写入并生效；HUD 元素显示开关（HUD 总开关、FPM、俯仰梯、读数/告警开关）是即时项，切换即写盘；数据链「使用数据互联」改后需重启；MFD 缩放/紧凑/位置需重开面板；地形页设置直接写变量即时生效。
- 按机型项（如 SU-33 的 AOA 指示器）会写入当前识别机型的覆盖；数值编辑页顶部会显示「写入层」，可选「手动选择机型 → 全局数据」改全局默认。改乱了可用 `记录 → 快照` 恢复上次成功 SAVE 的整份配置；按机型覆盖可在 `记录 → 机型` 重置。
- 不熟悉某项时在任意页面按 `HELP` 打开手册（中英双语）；`UP/DOWN` 选条目、`PAGE` 翻页，再按 `HELP`/`BACK`/`Esc` 关闭。

详细操作、各子页清单、SAVE/CANCEL/RESET 全部语义见 [使用手册第 08 章](../../releases/latest/download/user_manual.pdf)。

## 编辑器（`WtHud.Editor.exe`）

编辑器负责改 HUD 工程，HUD 负责绘制；默认编辑当前 HUD 数据目录。

![编辑器工作台](docs/screenshots/overspeed-iasaccel-workbench.png)

8 个工作区标签：

| 标签 | 用途 |
|---|---|
| **HUD 预览** | 按当前工程渲染；可选 8 种场景（默认/瞄准/击落播报/告警/起落架/构型/全场景/低油量）、4 种分辨率、3 种数据样本（full / modern / default） |
| **HUD 画布** | 拖模块改偏移、多选/对齐、复制/显隐/重置偏移；缩放与细项去 Inspector 或 HUD 单元 |
| **运行时设置（MFD）** | 在桌面编辑与游戏内 MFD 同一套设置（全局/按机型），改动即时写本机 |
| **HUD 单元** | 新建/编辑自定义图元、组合图元库、安装自定义功能、导入/导出 JSON |
| **MFD 页面** | 编辑 MFD 页面/行/绑定/动作、快捷页、备注、导入导出与恢复官方 MFD |
| **变量** | 数据变量（字面值）、只读状态机变量、备注与使用位置 |
| **引擎功能** | 12 个引擎功能开关（默认全开，环境变量优先） |
| **遥测字段** | 只读字段浏览器：变量名、原始输出、单位、分组，可复制变量名 |

右侧 Inspector（仅在 HUD 预览/画布显示）有 **编辑 / 全部文本 / 全局主题** 三个页签：改结构树节点属性；按字面量覆盖目标单元文本（如把 `target.gauges.ias.label` 改成 `SPD`）；改主题颜色/字体。

**保存别混**（完整总表见手册 10.15）：

- 顶栏 **保存至本机设置** / 文件 → 保存项目 / 保存全部：写布局/模块/颜色/文本 + 项目状态并刷新预览、通知热重载；**不保存** MFD 页面草稿、HUD 单元草稿、变量、功能包草稿。
- **全部文本 → 保存文本**、**全局主题 → 保存主题**：会保存并刷新预览。
- **HUD 单元 → 安装为自定义功能**：只安装顶层新增单元到 `hud-units.json`，需重启 HUD；基础布局单元不能靠安装持久化；重开编辑器不会读回已安装单元（草稿请导出 JSON）。组合定义立即写 `hud-composites.json`，实例仍需安装。
- **MFD 页面 → 保存**：校验通过才写 `mfd-pages.json`；关闭再打开 MFD 或重启 HUD 生效。
- **变量 → 保存**：写 `hud-variables.json`；引用前先保存，安装/校验读的是磁盘文件。
- **运行时设置（MFD）**：每项改动立即保存，无撤销；外部改动会被检测，可点「重新载入」。

**限制提示**：1.0 工程里区块/区域的偏移与缩放不参与渲染（只用于分组/树）；要调位置请选具体「模块」。画布标记不即时跟随 Inspector，离开再进画布才重算；以 HUD 预览为准。编辑器内置「帮助」仍是较早文案，路径冲突时以《使用手册》和实际界面为准。

手把手教程见 [使用手册第 10 章](../../releases/latest/download/user_manual.pdf)。

## 飞行日志分析（FlightLog）

独立工具（也可在 MFD「记录 → 飞行记录」里直接看分析图）：

- 从 HUD 录制 `recordings/*.jsonl` 或导入 War Thunder `.wrpl` 回放；
- 生成可翻页的 HTML / PDF 复盘报告：概览、速度、比能量 Es、姿态、舵面/配平/指令轴、事件条、选区与像素包络、横版/竖版与高清导出；
- 启动：开始菜单 `WtHud 飞行工具 FlightLog` / 桌面 `WtHud FlightLog`，或直接运行 `FlightLog.exe`（安装版 `{app}\FlightLog\`，便携附件包解压到任意目录）；
- 安装版勾选 FlightLog 时，自动读取 `%LocalAppData%\WtHud\terrain` 补充缺失的无线电高度（原生 ralt 优先）。

![FlightLog 概览](docs/screenshots/flightlog-overview.jpg)

## 离线地图包（TerrainKit）与地形撞击告警

- 统一安装器勾选「离线地图包 TerrainKit」，或使用独立 zip；装好后从开始菜单运行 **WtHud 离线地图包（首次转换）**（`first-run.cmd`），把本机 War Thunder 地图转换成离线地形数据（写入 `%LocalAppData%\WtHud\terrain`）。
- 游戏内 MFD 会出现 **地形地图** 页：选择地图 / 恢复自动识别 / 当前选择 / 地形撞击告警 / 预测提前量 n（默认 5 s）/ 安全余量 Δ（默认 50 m）/ 离线地图切换热键（默认 `Ctrl+Alt+M`）。
- 新的自定义战斗地图未识别时，可先手动选择该地图或按热键循环；打完一局后会自动学习指纹。只有 `air_afghan` 经过真实无线电高度验证，其它地图需按实际飞行校准。
- 地形撞击告警只在布局1显示 Cross；它是沿当前飞行矢量的直线预测，不含树冠/建筑/桥梁，不替代 PULL UP/SINK RATE，也不给规避方向。

详细设置与校准见 [使用手册第 06 章](../../releases/latest/download/user_manual.pdf)。

## AI / MCP：参考图 → 可编辑 HUD 草稿

`WtHud.Mcp` 把 1.0 工程能力开放给外部多模态 Agent（首个适配 DeepSeek Harness，工具名 `mcp__wthud__*`）：

导入参考图 → 生成隔离草稿 → 校验 → `WtHud.exe preview` 渲染 → 并排对照 → 导出 `.wthudpkg` 或确认后应用（自动备份）。

- MCP 本身**不调用模型、不保存 API Key、不联网**；多模态识别由外部 Agent 完成。
- 草稿定位是「可编辑的基础」，不是一键完美复刻；刻度、弧线、字距仍需在编辑器/预览里人工校准。
- 接入与工具说明：[docs/mcp.md](docs/mcp.md) · [DSH 接入](integrations/dsh/README.md)。

## 默认键位

全部键位都能在 `F1 → 键位` 里改；有状态动作分「开关键位」（按一下切换）和「长按键位」（按住生效、松开恢复）。

| 功能 | 默认键 |
|---|---|
| 显示 HUD · 开关 / 长按 | `F10` / `U` |
| 瞄准布局 · 开关 / 长按 | `Z` / `MOUSE2`（鼠标右键） |
| 战术地图 · 开关 / 长按 | 空 / `M` |
| 记分板 · 开关 / 长按 | `TAB` / 空 |
| 纯机体固连 · 开关 / 长按 | `F9` / 空 |
| 退出（连按两次） | `F11` |
| 设置面板（再按关闭） | `F1` |
| 俯仰零位校准 / 坡度方向翻转 | `F7` / `F8` |
| 保存配置 | `CTRL+F12` |
| 光标洞尺寸循环 | `CTRL+ALT+H` |
| 视角循环 / 导引头 / 吊舱 / 第三人称 | `V` / 空 / 空 / 空 |
| 减速板 / 编队辅助 / 长机转向辅助 | `H` / `CTRL+SHIFT+F` / `CTRL+SHIFT+T` |
| 状态复位 | `F5` |
| 布局上移 / 下移 0.5° | `CTRL+ALT+↑` / `CTRL+ALT+↓` |
| 视场角 −1° / +1° | `CTRL+ALT+PgUp` / `CTRL+ALT+PgDn` |

- 键位页的「键位工具 → 从战雷 (.blk) 导入按键」可读取战雷导出的 controls `.blk`，导入减速板、记分板、导引头/吊舱/第三人称等对应按键；HUD 专有键不从 `.blk` 导入。
- 捕获页三行：「保存为开关键位 / 保持为长按键位 / 确认」「清空键位（再确认）」「取消」；`RESET` 恢复默认键。清空是明确不绑定，不等于恢复默认。
- MFD 面板内 `F12`（或 `Ctrl+F12`）保存并关闭面板；与 HUD 的「保存配置」热键 `CTRL+F12` 是不同场景。
- 绑定 `MOUSE1/MOUSE2` 可能与游戏开火/瞄准同时触发；空默认的直键（导引头/吊舱/第三人称等）需自行绑定或导入。完整键位表见使用手册第 15 章。

## 安装位置与数据

| 内容 | 位置 |
|---|---|
| 安装版程序 | `%LocalAppData%\Programs\WtHud` |
| 便携版程序 / 数据 | 解压目录 / 其下 `data\` |
| 安装版用户数据 | `%LocalAppData%\WtHud` |
| 运行时设置（权威） | `hud-bus.json`（当前权威；`hud-config.json` 只用于旧数据迁移读取） |
| MFD 页面文档 | `mfd-pages.json` |
| 自定义变量 / 数据链 / 地形设置 | `hud-variables.json` |
| 自定义 HUD 单元 / 组合 | `hud-units.json` / `hud-composites.json` |
| 飞行记录 / 快照 | `recordings\*.jsonl` / `temp\*-save.json` |
| 日志 | `wthud-overlay.log` |

- 键位、玩家昵称、数据链设置、按机型覆盖**不随布局包/工程包导出**；导出工程后接收方需自行设置（见手册第 11 章）。
- 升级安装不会删除用户数据；重装/换机前请退出 HUD 并备份整个数据目录。

## 常见问题

- **看不到 HUD**：确认游戏是「无边框窗口」、8111 正常（游戏中能打开 `http://localhost:8111`）、没有被 `F10`/`U` 隐藏、没有重复运行 WtHud。详见手册 1.4 / 第 14 章。
- **有 HUD 但读数为空/`--`**：确认进入试飞或对局、8111 正在更新；自定义战斗需勾选「允许使用网页界面」。
- **F1/F10 没反应**：键位被改过或与其它程序冲突；看 `F1 → 键位` 与 `记录 → 诊断 → 重复热键`；也可从托盘菜单打开设置。
- **按 F1 后改了没生效**：多数 MFD 修改要按 `SAVE`；HUD 元素显隐是即时项；数据链开关需重启；MFD 缩放/位置需重开面板。编辑器里确认点了对应页的「保存 / 安装」。
- **编辑器改了看不到**：预览是否刷新；新 HUD 单元是否已「安装为自定义功能」并重启 HUD；画布/预览见手册 10.16。
- **中文昵称输不进 MFD**：文本页只直接键入 ASCII；中文请复制后 `Ctrl+V` 粘贴（最多 40 字符）。
- **SmartScreen 拦截**：确认来源后「更多信息 → 仍要运行」；校验 `SHA256.txt`。
- **日志反馈**：附 `wthud-overlay.log` 尾部、复现步骤、版本、当前布局；先去掉玩家名/IP 等个人信息。

## 运行要求与已知限制

**要求**：Windows 10/11 x64、DX11 显卡、游戏显示模式为无边框窗口、游戏运行中（8111 服务随游戏启动）；试飞/自定义战斗需允许网页界面。

**限制**：

- 顶级喷气无原生姿态时，俯仰 = 航迹角 + AoA，坡度由滚转率积分与转弯率/Ny 门控融合估算，HUD 标注 `AHRS EST`，精度有限；原生姿态（`AHRS GAME`）为座舱仪表读数。
- 无航向机型用地图航迹推算航向；接口约 17–25 Hz，有轻微滞后；续航、襟翼档位等为推算值。
- 地形撞击告警是直线外推的估算，不含树冠/建筑/桥梁，不替代 PULL UP/SINK RATE；仅布局1显示 Cross；仅 `air_afghan` 经真实无线电高度验证。
- 不提供敌方单位位置/ESP；数据链只交换高度等少量数据；不读取、不转发游戏网络流量。
- 光标洞、光标看门狗、单实例、后台自动隐藏等行为见手册第 02、14 章；编辑器内置「帮助」文案较旧，以使用手册与实际界面为准。

## 数据来源与合规

| 数据 | 来源 |
|---|---|
| 速度/高度/马赫/G/AoA/升降率/油量/襟翼/起落架/减速板等 | `/state` |
| 航向/原生姿态/弹药等 | `/indicators`（部分机型有） |
| 网格 / 友军方位 / 机场 | `/map_obj.json`（只取友军与自身；敌方在解析前过滤） |
| 击落播报 | `/hudmsg`（仅匹配自己击落玩家） |
| 编队高度差 | 局域网 UDP 48017（可选，两台 WtHud） |

- **只读**：仅访问本机 8111 官方接口，不注入、不读内存、不改游戏文件、不拦截网络、不自动操作。
- **不显示敌人位置 / 不做 ESP**；只取自身、机场与友军数据。
- 数据链只在局域网广播自己的高度等状态，不碰游戏流量；关掉即不收不发；两端需放行防火墙。
- 非官方工具，与 Gaijin Entertainment 无关；使用前请自行确认所在服务器/用户协议允许；风险自负。

## 从源码构建

需要 **.NET 8 SDK**：

```powershell
dotnet build WtHud.sln -c Release
```

- 主 HUD：`src/WarThunderHud`（构建后 `bin\Release\net8.0-windows\WtHud.exe`；`./build.ps1` / `./run-hud.ps1` 可用）
- 编辑器：`src/WtHud.Editor`（`WtHud.Editor.exe`）
- 更新器：`src/WtHud.Updater`；MCP：`src/WtHud.Mcp`；离线地图：`tools/offline-map`
- 诊断：`WtHud.exe selftest`、`preview <png>`、`probe`、`replay <jsonl>` 等；具体见源码 `Program.cs`
- 完整发布打包：`scripts/build-release.ps1`（本机环境需 .NET SDK、Inno Setup 6、Chrome 等）

## 目录结构

```text
src/WarThunderHud/   HUD 主程序（遥测、合成、渲染、覆盖层、MFD）
src/WtHud.Mfd/       MFD 页面模型、图元、设置绑定
src/WtHud.Editor/    可视化编辑器工作台
src/WtHud.Updater/   更新器
src/WtHud.Mcp/       MCP 服务（参考图 → 草稿）
src/WtHud.Core/      配置/总线/状态机/表达式/主题等共享层
tools/offline-map/   离线地图 / 地形伴侣（OfflineMap）
tools/flightlog/     FlightLog 飞行日志分析
configs/styles/      官方布局（布局1 / 布局2 / FFR-31MR-D）
docs/                设计文档、接口、手册源与构建脚本
installer/           统一安装器脚本（Inno Setup）
scripts/             构建、发布、签名与校验脚本
```

## 许可

**[GNU AGPL-3.0](LICENSE)**：可自由使用、修改、分发；衍生作品必须以 AGPL-3.0 开源；若把修改版作为网络服务提供给他人，也需公开源码（AGPL 第 13 条）。如需商业授权（豁免上述条款），请联系作者。

更多合规与许可信息见 [NOTICE](NOTICE)；本项目与 Gaijin Entertainment 无关，War Thunder 是 Gaijin Entertainment 的商标。

---

<a id="english"></a>

# English (summary)

**War Thunder HUD (8111)** is a read-only HUD overlay driven by War Thunder's official local API (`http://127.0.0.1:8111`). No injection, memory reads, game-file edits, packet interception, or automation.

[![Latest Release](https://img.shields.io/github/v/release/A-common-Chinese/WarThunder-8111-HUD?label=latest%20release&color=green)](../../releases/latest)

- **Download** all packages from the [latest release](../../releases/latest): `WtHud-<ver>-setup.exe` (unified installer: HUD + optional TerrainKit offline maps and FlightLog, bundles .NET 8 Desktop Runtime), `WtHud-<ver>-portable-win-x64.zip`, standalone tools/terrain-kit zips, `SHA256.txt`, and `user_manual.pdf` (the manual is **not** bundled; download it from the release).
- **Requirements**: Windows 10/11 x64; War Thunder in **borderless window** mode; game running (8111 service); for test flights / custom battles enable "Allow web UI".
- **Quick start**: start the game → run `WtHud.exe` → `F1` opens MFD settings, `F10` toggles the HUD, `F11` twice exits. The tray menu can also show/hide, check for updates, or exit.
- **Features**: three official layouts (布局1 classic, 布局2 three-ring + dual tapes, FFR-31MR/D sci-fi); attitude/FPM/tapes/data block/config hints/SPLASH/nav & alerts; formation assist + LAN data link (UDP 48017); per-airframe overrides; offline terrain-impact warning (layout1 only); in-game MFD settings (`F1`); visual editor (preview/canvas, custom HUD units & composites, all-text overrides, global theme, custom MFD pages, variables, engine features, telemetry fields); FlightLog debrief tool (HTML/PDF, `.wrpl`); reference-to-draft MCP server.
- **Hotkeys**: `F10`/`U` show-hide toggle/hold, `Z`/right mouse button aim-layout toggle/hold, `M` map hold, `TAB` scoreboard, `F9` body-fixed, `F7`/`F8` pitch-zero/bank-flip, `F11`×2 exit, `F1` settings. All rebindable under `F1 → 键位`.
- **Saving**: in the MFD most edits are staged until `SAVE` (`F12`/`Ctrl+F12` also save and close); HUD-element display switches apply immediately; data-link enable needs a restart; MFD scale/position reopen. In the editor, use **Save to local settings** for layout/modules/colors/text; MFD pages, HUD units, variables and feature switches have their own Save/Install buttons.
- **Limitations**: attitude for jets without native data is estimated (`AHRS EST`); ~17–25 Hz API; endurance/flaps are estimates; terrain-impact alert is a straight-line estimate and only drawable on layout1; no enemy position/ESP, no game-traffic interception; non-official tool, use at your own risk.
- **Manual**: [user_manual.pdf from the latest release](../../releases/latest/download/user_manual.pdf) — Chinese, with English help texts inside the MFD. **License**: GNU AGPL-3.0.
