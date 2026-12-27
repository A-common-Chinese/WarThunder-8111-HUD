# War Thunder HUD (8111)

**简体中文** | [English](#english)

用官方 `localhost:8111` 接口驱动的**战争雷霆平视显示器（HUD）叠加层**，反作弊安全：**不注入、不读内存、不改文件、不拦截网络、不自动操作**。

A military-style HUD overlay for **War Thunder**, driven entirely by the official local API on
`http://127.0.0.1:8111`. Read-only: no injection, no memory reads, no file modification,
no packet interception, no automation.

**当前稳定版** [![latest release](https://img.shields.io/github/v/release/A-common-Chinese/WarThunder-8111-HUD?label=release&color=green)](../../releases/latest) · [Releases](../../releases) · [版本历史](CHANGELOG.md) · [使用教程](使用教程.md) · [编队速查卡](编队速查卡.md) · [AGPL-3.0](LICENSE)

---

## 下载

### 从哪里下载

打开 [Releases](../../releases) 页面，根据需要的版本选择：

| 版本 | 位置 | 适合谁 |
|---|---|---|
| 稳定版 | Release 列表中标记 `Latest` 的版本 | 普通玩家，优先选这个 |
| 预发布版 | 标记 `Pre-release` 的版本 | 想提前测试、愿意反馈 bug 的用户 |

**不要下载 `Source code` 压缩包**，那是源码，不是可直接运行的程序。

当前状态：

- 最新稳定版：以 [Releases](../../releases/latest) 为准
- 最新预发布版：`v1.0.0-rc.4`（Pre-release；见 [Releases](../../releases)）
- 旧稳定版：`v0.6.1`

### 两个程序包的区别

| 下载文件 | 安装方式 | 是否需要 .NET | 数据位置 | 推荐场景 |
|---|---|---|---|---|
| `WtHud-<版本>-setup.exe` | **统一安装器**，按用户安装；安装时可勾选「离线地图包」「飞行工具」附件 | 不需要手动装；内置 .NET 8 Desktop Runtime 8.0.34（缺失时自动安装） | `%LocalAppData%\WtHud` | 日常使用，推荐 |
| `WtHud-<版本>-portable-win-x64.zip` | 解压即用 | 不需要，自带运行时 | 程序目录下 `data\` | 便携使用、测试、放在 U 盘 |

两个包功能相同，区别只在安装方式和数据位置。

> **1.0.0 起（统一安装器）：** `WtHud-1.0.0-setup.exe` 一个安装包内含主程序与两个可选附件——**离线地图包（TerrainKit）**与**飞行工具（FlightLog）**。安装时在「可选附件」页勾选/取消（默认勾选，不需要可取消）；不勾选也可之后重跑安装器补装，或继续使用 Release 里的独立 zip。离线地图包安装到 `{app}\terrain-kit`，开始菜单「WtHud 离线地图包（首次转换）」调用 `{app}\first-run.cmd` 包装器，把地图转换到 `%LocalAppData%\WtHud\terrain`；飞行工具安装到 `{app}\FlightLog`。安装后从开始菜单运行「WtHud 离线地图包（首次转换）」完成一次地图转换。主包仍内置 `WtHud.OfflineMap.exe`（离线地形 AGL 伴生程序，自包含单文件）；地形数据不随主包分发。**下载/转换完成后无需手动启动地图工具：只要 `<data>\terrain\maps` 里有至少一张完整地图，启动 `WtHud.exe` 就会自动拉起 `WtHud.OfflineMap.exe` 来提供地形 AGL/RA；没有缓存地图时不启动。已有手动运行的实例会被复用；HUD 正常退出会停掉自动拉起的子进程，异常退出由 `--parent-pid` 兜底。** 调试时可加 `--no-offlinemap` 或 `WTHUD_NO_OFFLINEMAP=1` 关闭自动启动；更多选项见 [TerrainKit 说明](tools/terrain-pool/README.md) 与 [OfflineMap 说明](tools/offline-map/README.md)。

### 安装版

1. 下载 `WtHud-<版本>-setup.exe`
2. 运行安装器，按提示安装：在「可选附件」页勾选/取消「离线地图包 TerrainKit」（约 250 MB）与「飞行工具 FlightLog」（约 80 MB）；两者默认勾选，取消后仍可后补。**无需手动安装 .NET**：安装器自带官方 .NET 8 Desktop Runtime x64 8.0.34；系统已有 8.x 运行时则跳过，没有则自动安装并弹出一次 UAC 管理员授权
3. 程序安装到 `%LocalAppData%\Programs\WtHud`（按用户安装，安装器本身不需要管理员权限）
4. 用户配置、日志和录制保存到 `%LocalAppData%\WtHud`
5. 开始菜单和桌面会创建快捷方式
6. 以后升级安装器不会删除用户配置；运行时已装过，更新时不会再弹 UAC

安装版适合绝大多数用户：不需要手动找目录，升级和卸载都通过 Windows 应用列表完成。

### 便携版

1. 下载 `WtHud-<版本>-portable-win-x64.zip`
2. 解压到任意**可写目录**
3. 双击 `WtHud.exe` 运行
4. 配置、日志和录制保存在程序目录下的 `data\`
5. 升级时下载新的 zip，解压覆盖，保留 `data\` 即可

便携版不需要安装，不需要 .NET，也不会写注册表。  
不要把它放进游戏根目录，启动器可能删除第三方 exe。

### 飞行日志工具（可选）

> 应用图标：工作台为头盔+扳手（图1），飞行日志为头盔+记录板（图2）；来源、生成与接线见 [docs/app-icons.md](docs/app-icons.md)。

**1.0.0 统一安装器**可在安装时勾选「飞行工具 FlightLog」，安装到 `{app}\FlightLog`，并在开始菜单创建「WtHud 飞行工具 FlightLog」快捷方式（不需要可取消勾选）。也可以继续使用独立 zip：

```text
WtHud-<版本>-tools-win-x64.zip
```

包含：

```text
FlightLog.exe      独立日志 / 回放分析器
wrpl-acmi.exe      .wrpl 回放转换器
README-FlightLog.md
compliance/
```

使用方式：解压到任意独立目录，双击 `FlightLog.exe`，选择 `recordings/*.jsonl` 或 `.wrpl` 回放。

- HUD 本体不依赖 FlightLog
- FlightLog 不依赖 HUD 运行
- 报告默认写到 `FlightLog.exe` 旁边的 `reports/`（安装版为 `{app}\FlightLog\reports\`）
- 同一版本的统一安装器装了离线地图包时，FlightLog 会自动读取 `%LocalAppData%\WtHud\terrain`，用于补齐缺失的无线电高度（原生 ralt 优先）
- 源码和许可证说明在压缩包的 `compliance/` 中
- **离线地形 ralt（rc.5 新，B 方案：原生优先）**：装了离线地形时，若 `wtlog-*.jsonl` 带地图指纹（`map_info`/`map_af`）且被 `terrain\map-signatures.json` 识别成功，解析器会用离线地形 AGL 补齐**缺少原生无线电高度**的 `ralt_m` 样本；**原生无线电高度永远优先**（即使离线地形有值也不覆盖）。没装地形、无指纹、指纹未识别/歧义时保持原样（`ralt_m` 缺失的曲线断开）；旧日志没有指纹 → 完全不变。地形目录自动探测 `WTHUD_TERRAIN_DIR` / `WTHUD_DATA_DIR\terrain` / `FlightLog.exe` 旁的 `data\terrain`（tools 解压在 WtHud 目录或其子目录下可直接找到）；tools 放在别处时用 `FlightLog.exe <日志> --terrain-dir <WtHud data>\terrain` 或 `--hud-dir <WtHud data>`（Python CLI 同名参数同样可用）。HTML 概览的「解析提示」会注明被地形补齐的样本数，`--summary` 的 `terrain_ralt` 给出 `filled/native_radio/map_id/matched_by`。详见 [tools/flightlog/README.md](tools/flightlog/README.md)。

### 校验下载

每个 Release 都附带 `SHA256.txt`。下载后可以校验：

```powershell
Get-FileHash .\WtHud-1.0.0-rc.4-setup.exe -Algorithm SHA256
```

结果应与 `SHA256.txt` 中对应文件一致。

### SmartScreen

当前版本没有代码签名证书，Windows 可能提示：

```text
Windows 已保护你的电脑
```

如果确认下载来源是本项目 GitHub Releases，可以选择「更多信息 → 仍要运行」。

---

## 官方风格（1.0）

官方风格统一放在 `configs/styles/`，随发布包一起分发。**只发独立配置文件，不发 `.wthudpkg`
整包**；旧版经典风格的三套颜色仍单独保存。过时的俄式风格预览已移除。

官方布局和自定义布局本质上是同一套配置文件：编辑器统一用 **导入布局** 入口（顶部按钮或
`文件 → 导入布局…`）。可以导入官方布局、任意自定义布局文件夹，或单个 `.hudlayout` /
`.hudmodules` / `.hudcolor` / 旧配置；**单文件只替换对应部分**（只选 `.hudcolor` 就只换颜色）。
文件夹按整套导入（缺少颜色文件时保留当前颜色）；文件名不必是标准名（按后缀/内容识别，
导出时自定义的 `我的HUD.hudlayout` 等可直接整套导入）。导入前自动备份当前 `hud-*` 与 `mfd-*`，
`hud-config.json` 不改动。

编辑器工作流（1.0 优化）：

- `文件 → 新建 HUD 项目…`：在空目录创建独立工程，来源可选空白 / 当前布局副本 / 布局1/2 /
  布局文件夹；旧布局在新工程里转换为 1.0。`另存为 HUD 项目…`、`转换为 1.0 项目（另存为）…` 同入口。
- `打开 HUD 项目…` 读取 `hud-project.json`；数据目录绝对路径失效时回退到项目文件所在目录，便于换机。
- `保存项目（布局 + 配置）` 会保存布局/模块/颜色 + 项目状态；关闭窗口时对未保存修改弹“保存/放弃/取消”。
- `导入布局`/`另存为`/`恢复默认` 都会保留 `hud-config.json`；`恢复默认布局…` 在 1.0 工程里恢复官方
  布局2 的布局与模块（保留颜色、项目名、自定义区块/模块），经典模式下才恢复旧默认。
- `备份与恢复…` 列出 `backup-import-*` / `backup-style-*` / `import-*` / `legacy-v1`，可一键恢复；
  恢复前再备份为 `backup-restore-*`，不覆盖 `hud-config.json`。
- `全部文本`：1.0 工程会列出所有目标单元文本及原表达式；填写“覆盖文本”即写入模块 `texts`
  （按单元 ID 的字面量覆盖），留空沿用原表达式。例如把 `target.gauges.ias.label` 的 `IAS` 改成 `SPD`。
- `HUD 预览`：场景可选 默认/瞄准/击落播报/告警/起落架/构型/全场景/低油量，分辨率可选
  1280×720 / 1920×1080 / 2560×1440 / 3440×1440；`视图 → 瞄准预览` 同时切换编辑器预览与运行中 HUD。
  未保存预览与保存后走同一格式（1.0 工程或经典旧格式），不再是旧格式临时目录。
- `HUD 单元`：修复“安装/导出”递归崩溃；新建/编辑单元保存在草稿，安装只写入**新增**单元（避免与布局
  重复绘制），并写 `hud-units.json` + `features.custom=true`；功能包信息持久。
- `HUD 单元 → 编辑` 的**分部件颜色**（post-rc.4）：主色 `Color` 之外，复杂图元可按部件分别设色，留空 = 继承主色；每个颜色字段带色块预览、`×` 清空、hex 校验，切换图元时自动换组且不丢其它 data：
  `Tape`（轴线/刻度/标签/值框/值文字/趋势/指针）、`Gauge`（表盘弧/刻度/指针/读数）、`ArcTape`（弧线/刻度/主刻度/标签/值框/值文字/caret）、`RingTape`（环线/小刻度/长刻度/强调刻度/标签/当前值菱形/数值/数值框）、`PlaneArrow`（箭头/标签）、`Bar`（轨道描边/填充/空槽底色/阈值/刻度/当前值线/读数）、`ArcBand`（轨道/填充/阈值/刻度/当前值线/读数）、`Cross`（圆环）。键表见 `get_catalog.units.colorPartsByPrimitive` 与 MCP guide 4.5。
- **组合图元（post-rc.4）**：`HUD 单元 → 组合图元…` 可把选中单元/Group 保存为具名可复用组合；实例存为 `Group + 展开的部件`（`compositeId/Version/Name/Namespace`），运行时整体移动/缩放/隐藏；组合定义存 `hud-composites.json`，随 `.wthudpkg` 的 extras 一起打包，官方定义内置（`official.warning-x`、`official.value-tag`）；支持插入组合、取消组合（保留部件）、展开后逐 part 调色/编辑。**参数**：定义 `params` + part data/text 的 `{{key}}`；弹窗按 `key=默认值` 编辑；`编辑选中…` 可改当前实例参数覆盖；改定义时其它实例的局部 part 修改（override diff）会保留。**嵌套**：part 可用 `compositeId` 引用另一组合（Group），Hub 可把组合插入为选中组合的子组合；校验拒绝循环/缺失引用；展开递归。**打包**：`.wthudpkg` 只带被引用的用户定义及其嵌套依赖（引用闭包），不带未使用定义/官方定义。 **导入冲突**：编辑器导入包/文件夹时检测同名用户定义冲突，可逐项选择“重命名包内定义再导入 / 保留本地 / 使用包内”，并同步改写包内引用；合并后保留本地其它定义。**组合库管理**：Hub 支持复制为我的组合、重命名/编辑、删除用户组合（官方不可改）。 **生成器**：`official.tick-ruler`（刻度尺，静态生成轴线/刻度/标签）+ `official.bar/arc-band/gauge/tape/arc-tape/ring-tape/cross-mark`（封装 7 个动态图元为可参数化官方组合，带可选 caption 标签；底层动态渲染仍在引擎）；改实例参数自动重建，复制为我的组合时物化。**旧自定义模块**：Hub `迁移旧自定义模块…` 把 legacy 适配出的 Custom 单元/子元素转成 `user.legacy-*` 用户组合（实验性，尽力还原 offset/scale）。**其它 extras**：导入时 `hud-units` 按 id、`hud-variables`/`hud-features` 按 key 合并（包内同名覆盖、本地独有保留），其余仍覆盖。**CLI 导入**：`--import-package` / `--import-layout` 同样走组合合并（无交互默认重命名包内定义+改写引用）。 **Hub 交互**：组合图元库为两栏可缩放窗口，**美术风格直接复用工作台蓝图主题**（`Themes/Colors.xaml`：蓝本网格背景、深蓝面板、青色强调按钮、圆角 10/8/6、Microsoft YaHei UI、蓝底次按钮与弱化禁用态）——顶部当前选中上下文主按钮（保存/更新/另存/取消组合带确认）、左侧搜索+官方/用户筛选+卡片列表、右侧详情（参数 chips/部件预览/嵌套插入/管理）、双击或 Enter 插入、Ctrl+F 搜索、Esc 关闭；复制/迁移后自动滚动到新条目。截图：[主界面](docs/screenshots/composite-library-hub.png)、[刻度尺详情](docs/screenshots/composite-library-hub-tick-ruler.png)。详见 [docs/composite-primitives.md](docs/composite-primitives.md)。
- `添加模块…`：1.0 工程里可“恢复官方目标模块”或“克隆当前模块”；目标模块删掉后可从布局2加回。
- 导出：`完整工程…` 写三件套 + `hud-features/variables/units/mfd-pages/mfd-catalog` 等扩展文件；
  `单文件工程包…` 的 `.wthudpkg` 同样携带这些扩展与项目名/说明；本机设置 `hud-config.json` 不随包走，
  接收方需配置按键/玩家名/击落播报。

### 布局1（经典风格 · 引擎迁移）

![布局1-经典-绿色](configs/styles/布局1/布局1-绿色.png)

老 HUD 现役布局通过引擎 `legacyEngine` 全量路径迁移；与旧渲染器逐像素一致，保留旧版完整功能。
三套旧颜色仍然单独保存：

```text
configs/styles/布局1/hud-layout.json
configs/styles/布局1/hud-features.json
configs/styles/布局1/colors/布局1 绿色.wthud-color.json
configs/styles/布局1/colors/布局1 紫色.wthud-color.json
configs/styles/布局1/colors/布局1 黄色.wthud-color.json
```

布局1 是旧版数据目录（`hud-layout.json` + `hud-features.json` + 选一套颜色复制为
`hud-color.json`），不要与 1.0 三件套混放。编辑器统一「导入布局」→ 官方布局「布局1 · 绿/紫/黄」
可切回（自动备份当前数据，`hud-config.json` 不动；官方经典切换会保留你本机的引擎功能开关）；
CLI：`WtHud.Editor.exe --import-layout <布局1文件夹> --dir <数据目录>`（旧颜色用 `--import-color`，只换颜色）。
想以经典布局为底继续用 1.0 引擎能力，用 `新建 HUD 项目…` / `转换为 1.0 项目（另存为）…`，
旧布局会转换为 1.0 工程。经典布局的瞄准模式（`Z` 切换 / 按住右键）会平滑移动航向、速度/高度条带、
俯仰梯与坡度盘（target 风格的三环/数据块/击落播报瞄准位置见布局2）。
详见 [布局1说明](configs/styles/布局1/README.md)。

### 布局2（目标风格）

![布局2-目标风格](configs/styles/布局2/preview.png)

目标参考布局（1.0 工程三件套）：三环 AOA / IAS / FUEL、击落播报、瞄准模式（Z / 右键）、
俯仰梯裁剪与 ±90°、镜像条带、A/H 居中、`uiScale 0.65`。

```text
configs/styles/布局2/hud-layout.hudlayout
configs/styles/布局2/hud-modules.hudmodules
configs/styles/布局2/hud-color.hudcolor
```

使用：

- **编辑器统一入口**：顶部「导入布局」按钮，或 `文件 → 导入布局…` → 官方布局「布局2」；
  当前数据先备份到 `data\backup-import-时间戳\`，`hud-config.json` 不改动；
- 想保留布局2 另做自己的 HUD：`文件 → 新建 HUD 项目…`（来源选布局2 或当前副本），
  新项目独立目录；或导入后在 `项目信息…` 改项目名/布局名；
- 改文字：`全部文本` 直接改 AOA/IAS/FUEL 等目标单元文本；改瞄准/动态状态：`HUD 预览` 场景选
  瞄准/击落播报/告警等，不必进游戏；
- 自定义布局：在同一个入口选择 `configs/styles/布局2` 这类文件夹，或放入自己的布局文件夹；
- CLI：`WtHud.Editor.exe --import-layout <文件夹> --dir <数据目录>`（`--apply-style 布局2` 等价）；
- 或把三个文件放进全新 1.0 数据目录。

`hud-config.json`（按键、玩家名、击落播报开关）保留本机设置，不随风格覆盖。
详见 [布局2说明](configs/styles/布局2/README.md)。

### FFR-31MR/D（新官方 · 科幻三环）

![FFR-31MR/D](configs/styles/FFR-31MR-D/preview.png)

参考科幻三环 HUD 的新官方布局（1.0 工程三件套 + `hud-features.json`）：
顶部半环航向、左右纵向立体环（IAS / ALT，4.5° 刻度 + 45° 标签对称）、
外置俯仰梯、只滚转不上下移动的地平线、FPM、右下燃油环表（外圈 kg / 内圈 min）、
超速 / AOA / 失速 / 下降率四类告警变色。

```text
configs/styles/FFR-31MR-D/hud-layout.hudlayout
configs/styles/FFR-31MR-D/hud-modules.hudmodules
configs/styles/FFR-31MR-D/hud-color.hudcolor
configs/styles/FFR-31MR-D/hud-features.json
```

- 7 placements / 7 modules / 38 units；`hud-features.json` 只关旧引擎 `fpm`（由 `sci.fpm` 自定义 FPM 接管）。
- 含 **POI 方向指示器**（`poiIndicator`），颜色走雪风主题 `poi → accent` 青蓝；
- 编辑器：「导入布局…」→ 布局 **FFR-31MR/D**；或「新建 HUD 项目…」→ **FFR-31MR/D**；
  CLI：`WtHud.Editor.exe --apply-style FFR-31MR-D --dir <数据目录>`；也可按自定义布局文件夹整套导入。
- 需带 `colorExpression`、`RingTape.labelOffsetDeg / tickOrientation / rotationExpression` 的 1.0 引擎。

详见 [FFR-31MR/D说明](configs/styles/FFR-31MR-D/README.md)。

完整风格清单与说明：[configs/styles/README.md](configs/styles/README.md)。

## AI / MCP：参考图 → HUD 模板草稿

第一版 AI 入口是 **MCP**，首个适配目标是 **DeepSeek Harness**。WtHud.Mcp 把 1.0 工程能力开放给外部多模态 Agent：
导入参考图 → 生成隔离草稿 → 校验 → `WtHud.exe preview` 预览 → 与参考图并排对照 → 导出文件夹/`.wthudpkg` → 确认后应用（自动备份）。
MCP 本身**不调用模型、不保存 API Key、不联网**；多模态识别由 DeepSeek Harness 当前模型完成。

- DSH bundle：`@wthud/dsh-mcp@1.0.0`（npm 稳定版；本机 DSH 已安装；工具名为 `mcp__wthud__*`，17 个）。
- 详细说明：[docs/mcp.md](docs/mcp.md)；DSH 接入：[integrations/dsh/README.md](integrations/dsh/README.md)。
- 冒烟测试：`python scripts/mcp-smoke.py`（使用临时 data 副本，30 项检查，不碰活跃数据）。
- 1.0 新增曲线图元：`Arc`（自由弧）与 `ArcTape`（弧+径向刻度+标签+当前值框+中心 caret），以及通用 `glow` 柔光、`anglePower` 非线性间距、`fadeEnds` 端部渐隐；参考图那种科幻弧形 HUD 的可辨识近似已可用 MCP 草稿复现。
- 1.0 新增**阈值图元**（post-rc.4）：`Bar` 空心阈值条带（竖/横；min→value 填充、阈值线/标签、颜色区间、刻度、当前值标线与读数；参考 VoidMei `MarkedGauge`）、`ArcBand` 厚弧带进度/阈值弧（参考 wp8f 圆弧带）、`Cross` X/Plus 告警十字（参考 wp8f 告警 X / VoidMei 准星）。样例：`WtHud.exe engineexamples <dir>` → `threshold-bars/`；键与示例见 MCP guide 4.4 / `get_catalog.dataKeysByPrimitive`。三者是引擎图元，legacy 渲染（`WTHUD_ENGINE_HUD=0`）不实现；`glow` 只作用于线/描边/弧，不作用于填充面。
- 定位是「可编辑草稿」，不是一键完美复刻；精确刻度/弧线/字距仍靠预览对照与编辑器人工微调。
- 内置 OpenAI-compatible 接口与共享服务层 UI 是下一步；本版只交付 MCP + DSH 接入。

## 效果截图

第三人称（HUD 全要素）：

![第三人称 HUD](docs/screenshots/hud-01-third-person.jpg)

近距离视角：

![近距离视角](docs/screenshots/hud-02-close-view.jpg)

全部要素示意（模拟渲染，非游戏截图）：

![HUD 全部要素](docs/screenshots/hud-all-elements.jpg)

## 飞行日志分析（FlightLog）

独立的日志分析工具：读取 HUD 记录（`recordings/*.jsonl`）或导入 War Thunder `.wrpl` 回放，
生成翻页式 HTML / PDF 复盘报告；MFD 里也能直接查看分析结果。

| 概览 | 速度 |
|---|---|
| ![日志概览](docs/screenshots/flightlog-overview.jpg) | ![速度页](docs/screenshots/flightlog-speed.jpg) |

| 比能量 Es | 姿态 |
|---|---|
| ![比能量页](docs/screenshots/flightlog-energy.jpg) | ![姿态页](docs/screenshots/flightlog-attitude.jpg) |

| 舵面 / 配平 / 指令轴（0.5.11 新增） | 3:4 手机竖版（0.5.11） |
|---|---|
| ![舵面页](docs/screenshots/flightlog-surface.jpg) | ![手机竖版](docs/screenshots/flightlog-mobile.jpg) |

| 框选时间段：所有图表与概览只看区间，像素包络保留尖峰 | 保存设置：横版 / 竖版、高清 / 标准 |
|---|---|
| ![选区与包络](docs/screenshots/flightlog-selection.jpg) | ![保存设置](docs/screenshots/flightlog-save.jpg) |

**PDF 封面 / PNG 复盘卡**（完整 PDF 第 1 页；封面 + 内容页共 11 页，无舵面数据时 10 页）：

![复盘卡封面](docs/screenshots/flightlog-debrief.jpg)

> 截图由当前版本（0.5.11）的分析工具在真实记录上现场渲染；舵面页为 F-16C（450.3 s · 18,149 样本），其余为 J-16（3 架次 · 983.6 s · 57,781 样本）。

## 特性

### MFD 设置面板（F1）

- 机框与 25 个实体按键为 Blender 建模渲染，按键与屏幕 10 行一一对应：**侧键 = 选择，CONFIRM = 执行**
- 主菜单 → 模块页（显示 / 视角与姿态 / 告警 / 按键 / 面板 / 语言 / 数据链 / 机型 / 诊断 / 回归快照）→
  二级页（数值输入 / 键位捕获 / 文本输入 / 二次确认）
- **视角开关在哪**（`F1` → **显示** → **吊舱 / 导引头 / 视角**）：`启用第三人称`、`启用座舱视角`、`启用机头视角`（默认全开；对应新版本游戏可自定义 V 循环哪些视角；关掉某个后 WtHud 的 V 循环/直键/自动回退都跳过它）；同页还有 `吊舱/导引头` 总开关、`吊舱数量`、`导引头开关`。另有 `第三人称隐藏` 在 **显示 → 显示开关**，`HUD 刷新率` 在 **显示 → 显示参数**。关掉当前正在用的经典视角时，WtHud 会优先回退到另一个**允许的经典视角**（如关掉第三人称→座舱/机头），不会再掉进默认隐藏 HUD 的吊舱/导引头相机（2026-12-25 修复）。
- 模块超过 10 个时主菜单自动分页：页眉显示 `1/2`，底部 `PAGE +/–` 翻页（单页不显示页码）
- 数值可直接键入；键位**按住组合键实时显示**（Ctrl → `CTRL`，再按 Q → `CTRL+Q`）
- 外板 / 屏幕 / 告警可分别设中英文；告警框宽度按当前语言的文本实测宽度自动重算
- 诊断页显示 `/state`、`/indicators`、`/map_obj`、`/map_info` 的实时延迟与状态，并可检查 GitHub 最新版本
- F1 可开关面板；面板按屏幕尺寸自适应缩放；机框轮廓做了窗口裁剪，无黑底
- **面板缩放**（面板页）：100%（自动 = 铺满工作区 92%）/ 90 / 80 / 70 / 60%，只能调小 ——
  自动值已经贴边，再往里乘会顶出屏幕。想「更大」换 4K 底图：高分辨率屏上自动从 1.0 倍铺到约 1.8 倍，
  而且清晰（上限由底图分辨率决定：1x 底图封顶 1.0，2x 底图可到 2.0）


### 姿态与基准符号

- **俯仰梯 + 地平线 + 坡度尺**（第三人称相机不滚转，梯子保持水平；相机俯仰耦合已补偿）
- **坡度指针**：沿圆弧指示坡度，指针内显示**滚转角度数**与 `+`（机腹朝下）/ `-`（机腹朝上）
- **飞行矢量标记（FPM）**：实时显示航迹方向，可微调偏置

### 两侧数据带

| 位置 | 内容 |
|---|---|
| 左侧（速度带） | IAS 数字框、`M` 马赫数、`ACC` 纵向加速度 + 趋势条 |
| 右侧（高度带） | 气压高度（`H`）、`V/S` 升降率 + 趋势条 |
| 顶部 | 航向带，读数随航向滚动 |

- 两条趋势条**零点对齐屏幕中心线**，起点各有一段短横线基线，量程：爬升率 0–100 m/s → 5°，加速度 0–10 m/s² → 5°
- 走带刻度：公制每 50 km/h / 100 m 一格（主刻度 100 / 200）；英制每 25 kt / 250 ft 一格（主刻度 50 / 500）

### 单位制（英制显示）

面板「显示」页顶部有两个**独立**开关，和游戏里一样分开设置：

| 开关 | 选项 | 影响 |
|---|---|---|
| 速度单位 | `km/h` / `节 (kt)` | 速度带读数与刻度、目标速度、加减速量、接近率 |
| 高度/距离单位 | `米 / 公里` / `英尺 / 海里` | 高度带读数与刻度、`V/S`、编队距离、导航行、雷达高度 |

- **只改显示和输入**：内部状态、判定阈值、数据链包、`hud-config.json` 永远是公制（km/h、米）。
  切回公制不会有任何数值漂移，也不会影响和数据链对端的一致性。
- 距离超过 1 NM 用海里、以内用英尺；`V/S` 与编队爬升率换 ft/min。
- 单位后缀分两种场景：**普通模式不标**（单位制是玩家自己设的，数字本身就是他要的口径）；
  **引导模式（编队）标**——那边屏幕上只剩几个读数，没有带子位置可以帮忙判断口径：
  `V/S +2441 ft/min`、`ACC +2.4 m/s²`，爬升引导行同理（`↑ 390 ft   886 ft/min`）。
- 面板里带物理单位的 13 个数值行（编队间距、告警半径、速度阈值等）跟着换算，**手输按当前显示单位解释**：
  英制下输入 `500` 表示 500 ft，写入后存成 152.4 m。上下限仍按公制夹取。
- 不换算的：马赫、G、`°`、`%`、`px`、`ms`、以及 `ACC`（m/s²，工程读数，两种单位制都不用它）。

### 左下数值区

| 行 | 内容 | 颜色规则 |
|---|---|---|
| `G` | 法向过载 | ≥9 黄，≥12 红；≤−2 黄，≤−4 红 |
| `AOA` | 迎角 | 绿 |
| `FUEL` | **剩余续航时间**（`mm:ss`） | <5 min 黄，<2 min 红；无油耗数据时 `--:--` |
| `ALT` | 气压高度 | 绿 |
| `GRID` | 地图网格坐标（如 F2） | 绿 |

> `FUEL` 是"按当前油耗还能飞多久"，用 12 秒滑动窗口最小二乘估计油耗，可在设置里用标定系数对齐游戏内显示。

### 构型提示（中偏左）

| 提示 | 运动中 | 到位后 |
|---|---|---|
| 起落架 | 琥珀**闪烁** `GEAR DOWN` / `GEAR UP` | 绿色常亮 `STB` 0.8 秒 |
| 襟翼 | 琥珀**闪烁** `FLAPS DOWN` / `FLAPS UP` | 常亮 `FLAPS <档位>`（收回 0 后消失） |
| 减速板 | 琥珀**闪烁** `AIRBRAKE OUT` / `AIRBRAKE IN` | 常亮 `AIRBRAKE`（提示仍处于展开状态） |

三者共用同一列、随 `Z` 瞄准布局一起下沉。

### 击杀播报（SPLASH）

- 自己击落**玩家**时，屏幕中心上方弹出**实心绿框**：告警语言中文显示「击落」，英文显示 `SPLASH`；
  框下面用无框绿字显示被击落目标名；**无动画**，1.2 秒后直接消失（连续击杀排队）
- 数据来自 8111 `/hudmsg`（4 Hz 增量轮询、按 id 去重、解析失败完全静默）
- **只认「击落了」**：AI / 地面目标的「击毁了」、自己被击落、其它玩家的击杀都不播报
- 用法：`F1` → 显示页第 2 页 → `玩家昵称`（与游戏内一致；ASCII 直接打字、中文用 `Ctrl+V` 粘贴）→ 打开 `击落播报`

### 编队辅助（双机编队）

- **编队辅助**：在航向带上标出友机方位与距离（1 km 内用米，超出用公里）；超出航向带范围时
  退化成端头箭头，提示往哪边转。**只画友军**——按 8111 给出的颜色白名单过滤（蓝 = 友、红 = 敌），
  红系永远进不来；关掉开关时连地图数据都不解析
- **编队模式**：隐藏俯仰梯、数据带、数值区与导航提示，只留友机方位 + 速度/高度/航向三个读数
- **准星下方的直接引导**，三行，按「先方向、再距离、最后动作」排：

  | 行 | 内容 | 说明 |
  |---|---|---|
  | 大字号 | `右转 12° ▶` | 相对方位；±3° 内显示「对准」 |
  | 中字号 | `820m → 400m` | 现在多远、要追到多远 |
  | 中字号 | `加速 +80 km/h` | 需要时出现；稳住时显示「保持」 |

- 距离**闭环到 400 m**：级联 PID（外环 PI 把距离误差换成期望接近率，内环 P 换成油门），
  1.6 km 追尾约 40 秒到位；增益按距离分段（远端 0.04，逼近 400 m 切到 0.20），
  外环输出夹在 −20…+30 m/s 是安全底线
- **长机模式**：长机不追人，只保持设定航向（留空 = 锁存进入时的航向）与设定马赫（默认 0.7）；
  主行只报「编队完整 / 僚机掉队 / 距离过近 / 无僚机」，副行只给方向（`TURN L/R`、`ADD POWER`），
  不给任何数字
- **转弯提前量**：长机转弯时，僚机的转向建议指向它的**未来位置**而非当前位置
  （前置角 `asin(ω·R/V)`，400 m / 600 km/h / 长机 10°/s 时约 25°），队形不会被甩到弯道外圈；
  主行上方会显示「长机右转 10°/s」说明为什么数值比目视更大
- **数据链**（独立模块，两台机器都要开）：交换气压高度，引导里多一行
  `↑ 120 m` / `↓ 85 m` / `高度一致`。首次启用自动分配 6 位节点 ID，无需手工配对；
  UDP 48017 广播，4 Hz，约 50 B/s，**两端都要放行防火墙**。
  只传高度不传位置——8111 给出的友机位置本身就有 1–2 m 精度，缺的只是高度

### 按机型参数（作用域）

- 15 项参数支持**按机型单独覆盖**：俯仰零点 / 俯仰符号 / 坡度修正 / 矢量修正 / 失速迎角 / 迎角告警 /
  固定兜底 IAS / 固定兜底 Mach / 预测提前量 t / IAS 安全余量 Δ / Mach 安全余量 Δ / 下降率 / PULL UP 提前量 / 雷达高度单位 / AOA 指示器量纲
- 生效顺序：**机型覆盖 > 机型档案（`airframes.json`）> 全局配置**
- 编辑页顶部显示**写入层**（机型 / 全局，未识别机型时琥珀色提示）；机型详情页显示数值**来源**（机型 / 档案 / 全局）
- **结构限速 VNE/MNE**：每机默认值来自 `aircraft-limits.json`（FM 拉取；1422 个键）；**8111 座舱 `vne` 是 VNE 原始数值的最高优先级**（压过 `airframes.json` 的 `vneIas` 手填值）；MNE 独立来自 `airframes.vneMach` 或拉取表，**绝不从 VNE / 声速反推**，缺 MNE 时 Mach 路只保留固定兜底。详见 [docs/overspeed-vne.md](docs/overspeed-vne.md)

### 告警（原有）

- **超速**：VNE（IAS）与 MNE（Mach）双路**预测告警**：`阈值 = 限速 − 加速度×t − Δ`（t 默认 5 s，Δ 默认 15 km/h / 0.02 Mach），并与固定兜底阈值（绝对 km/h / Mach）**取先触发者**；速度数字变红 + 闪烁 `REDUCE SPEED`。旧 `airframes.json` 的 `overspeedIas/overspeedMach` 即固定兜底阈值。IAS 加速度作为工作台变量 `iasAccel`（m/s²）暴露
- **过载**：见上表 G 值配色
- **油量**：续航低于 2 分钟变红

### 导航与告警

- **导航**：`GRID` 网格坐标；最近友方 / 敌方机场的相对方位与距离（`AF ↗ 4.2km`）；距地图边缘过近时闪烁红色 `RETURN ↑`；
  距**敌方机场**小于设定距离（默认 12 km，可调）时 `AF!` 变为闪烁框
- **地形告警**：`SINK RATE`（低空 + 大下降率，阈值按机型/全局可调）；有机型雷达高度表时升级为 `PULL UP`
  （`PULL UP 提前量` 可配置，默认 5 s：距撞地时间小于该值即告警，按机型覆盖）
- **地形撞击告警**（独立于 PULL UP，先做给布局1）：地形伴侣沿**当前飞行矢量**（TAS/Vy + 航向）预测未来 20 s、每 0.25 s 的 AGL 曲线；用户设置 `n` 秒内预测触及安全余量 Δ（默认 5 s / 50 m）就告警——不给规避方向。告警阈值还按 **TAS 速度动态加大**：`lead_eff = n + 0.35×max(0, TAS−600)/100`（默认 n=5：900 km/h→6.05 s、1200 km/h→7.1 s、≤600 km/h 不加成），越快的飞机越早告警。效果为官方增量 HUD 布局的**大 Cross（X 形、无圆环、中心高度对齐游戏自带准星（y≈296/720，aim 保持）；**距撞击越近闪越快，TTI≤2 s 直接常亮**）**。开关/数值在地形伴侣的增量 MFD「地形地图」页；`terrain_pool.py mfd --install` 会与地形 MFD 一起按 ID 合并官方 extras-only overlay。详见 [docs/terrain-impact-warning.md](docs/terrain-impact-warning.md)
- **超速**：速度数字变红 + 左右各一个闪烁红框 `REDUCE SPEED`；**VNE / MNE 预测告警 + 固定兜底**：
  动态阈值 `VNE − IAS 加速度×t − Δv`、`MNE − Mach 加速度×t − Δm`（t 默认 5 s，Δv=15 km/h，Δm=0.02），
  固定兜底是 `airframes.json` 的 `overspeedIas/overspeedMach`（绝对 km/h / Mach；0 回退全局 `overspeedKmh/overspeedMach`），
  四路任一先到即告警；座舱 8111 `vne` 是 VNE 最高优先级（压过手填/拉取表），MNE 独立不反推
- **失速**：闪烁 `STALL`（琥珀=预失速，红=失速）。判定优先用**按机型阈值**（`stallAoaByVehicle`），
  其次用座舱迎角指示灯（200 ms 防抖 + 0.85 回差，避免拉杆瞬间误闪），最后用通用阈值；且要求机翼卸载（Ny < 2.5）才告警
- **A-10 家族减速板**：A-10 使用副翼分裂式（deceleron）减速板，遥测值随滚转抖动，
  因此改为**按减速板键切换**常亮 `AIR BRAKE`（键位可在 F1 设置，或从战雷 `.blk` 导入）
- **其它告警**：`AOA` 过大、`BINGO` 油量见底、`RETURN` 边界警示
- **只读且只取自身/机场数据**：不读取、不绘制任何敌方单位（见合规说明）

### 布局与交互

- **Z 瞄准布局**：数据带外推、俯仰梯下移、数值区下沉、航向带置顶、坡度圆弧放大，**0.28 s 平滑过渡**
- **视角感知**：座舱内自动隐藏 HUD（机头视角可选），`V` 键计数视图切换
- **地图 / 计分板 / 纯机体固连 / 瞄准**：每个有状态动作都有「开关键位（按一下切换）」和「长按键位（按住生效、松开恢复）」，可分别绑定/清空；地图默认 M（长按），记分板默认 TAB（开关），机体固连默认 F9（开关），瞄准默认 Z（开关）+ 鼠标右键（长按）
- **地面也显示数据类符号**（姿态类自动淡出，避免地面 AoA/AoS 噪声）
- **光标洞可调**：`Ctrl+Alt+H` 循环 0/32/48/64/80/112/140 px（默认 32 px），
  越小越不会遮挡飞行矢量；配合光标看门狗自动清理残留箭头
- **后台行为**：游戏不在前台时叠加层整窗隐藏（不遮挡其它窗口的点击），F1 面板打开期间保持显示。
  v0.3.7 起「显示 > 后台隐藏」开关已删除——隐藏是无条件的
- **单实例**：同一时间只允许一个 WtHud 运行。重复启动会弹提示并退出（两个实例会互相抢热键，
  F10/F1 会失灵、HUD 会叠在一起）
- **点击回跳**：切到别的窗口再点回游戏时，万一叠加层吃掉了那一下点击，会自动把游戏激活到前台

### 工程

- **双机型适配**：
  - 有原生地平仪（`aviahorizon_pitch` / `aviahorizon_roll`）→ **原生数据直通**，标注 `AHRS GAME`
  - 顶级喷气无姿态数据 → 合成姿态：`俯仰 = 航迹角 + AoA`；坡度以 `Wx` 滚转率积分为主，航向转弯率/Ny/平直恢复门控校正融合（2026-12-25 实装），标注 `AHRS EST`
- 面向 17–25 Hz 的接口做了**变化才提交**渲染（4K 下约 15 次/秒合成，CPU ≈ 15% 单核）
- 全部参数可现场热键标定并保存到 `hud-config.json`（exe 同目录）

## 运行要求

1. **Windows 10/11**，DX11 显卡
2. 游戏**显示模式设为「无边框窗口」（Fullscreen Window）** —— 独占全屏无法叠加
3. 游戏运行中（8111 服务随游戏进程启动）
4. 自定义战斗 / 自定义难度（试飞）需在自定义设置里勾选 **「允许使用网页界面」（Allow web UI）**

## 安装与首次运行

详细的下载包区别见上方 [下载](#下载)。

### 安装版

- 安装到 `%LocalAppData%\Programs\WtHud`
- 用户数据在 `%LocalAppData%\WtHud`
- 内置官方 .NET 8 Desktop Runtime x64 安装包（8.0.34）：系统缺失时自动安装（仅此一步需 UAC 管理员授权），已有则跳过
- 升级安装器不会覆盖用户配置

### 便携版

- 解压到独立目录即可
- 用户数据在程序目录下的 `data\`
- 不需要安装 .NET
- 升级时替换程序文件，保留 `data\`

### 首次运行

1. 先启动 War Thunder，并确认游戏使用**无边框窗口**模式
2. 启动 `WtHud.exe`
3. 按 `F1` 打开设置面板
4. 按 `F10` 显示 / 隐藏 HUD
5. 托盘图标右键可以显示/隐藏、检查更新或退出
6. 连按两次 `F11` 也可以退出 HUD

修改布局请使用 `WtHud.Editor.exe`（安装版在开始菜单，便携版在同一个文件夹）。

## 快捷键

**全部键位都可以在 F1 设置面板里自定义**（支持 `CTRL+N`、`SHIFT+TAB`、`ALT+F1` 这类组合键，也支持鼠标键）。原固定组合 `Ctrl+Alt+↑/↓`、`Ctrl+Alt+PgUp/PgDn` 已可改；`Ctrl+Alt+R` 已删除（坡度耦合在面板里设值）。

### 键位模型（1.0.0）

- **有状态动作**拆成两槽：**开关键位**（按一下锁存/切换）和**长按键位**（按住生效、松开恢复）；对应按键页「状态按键（开关 / 长按）」子页：
  - 显示 HUD：开关 `F10`（原显示/隐藏） + 长按 `U`（按住临时隐藏）；
  - 瞄准布局：开关 `Z`（锁存） + 长按 `鼠标右键`（`MOUSE2`，按住进入）；
  - 战术地图：开关 默认空 + 长按 `M`；
  - 记分板：开关 `TAB` + 长按 默认空；
  - 纯机体固连：开关 `F9` + 长按 默认空。
- **单键动作**（保存/退出/设置/视角循环/俯仰零位/坡度翻转/状态复位/AOA 自检/导引头/吊舱/第三人称/减速板/编队辅助/长机转向辅助/布局与视场角步进等）各自一键。
- **鼠标键**：`MOUSE1` 左键、`MOUSE2` 右键、`MOUSE3` 中键、`MOUSE4` 侧键后退、`MOUSE5` 侧键前进；支持 `CTRL+MOUSE4` 这类组合。捕获页里**在屏幕空白处按鼠标键**即录制（点「保存…/清空键位/取消」行仍然执行按钮；左键也能录：空白处点左键 → MOUSE1，再点确认行）。左/右键通常对应游戏开火/瞄准，绑定后会随开火/瞄准触发，建议优先用中键/侧键。
- **清空键位**：捕获页三行「保存为开关键位 / 保持为长按键位 / 确认 → 清空键位 → 取消」；「清空键位」写入空串 = 明确不绑定（不是恢复默认），需再按确认才生效；取消/返回保留原键位。列表页 `RESET` 才是恢复默认键；捕获页 `RESET` 填入默认键（待确认）。
- 空键位不再回退默认键，也不参与冲突检测；同一组合键仍做冲突提示（鼠标别名等同按 VK 比较）。
- 需要 `RegisterHotKey` 的全局动作（显示 HUD、退出、设置面板、俯仰零位、坡度翻转、保存、光标洞、长机转向辅助、纯机体固连开关）在绑定键盘键时仍走系统热键；绑定鼠标键时改走**被动轮询**（不吞游戏点击；仅游戏前台且 F1 面板关闭时触发）。其它键位一直都是被动轮询，不吞游戏输入；被其它程序占用的系统热键会在日志提示。

### 默认键位

| 功能 | 默认键 |
|---|---|
| 显示 HUD · 开关键位 / 长按键位 | `F10` / `U` |
| 瞄准布局 · 开关键位 / 长按键位 | `Z` / `MOUSE2`（鼠标右键） |
| 战术地图 · 开关键位 / 长按键位 | 空 / `M` |
| 记分板 · 开关键位 / 长按键位 | `TAB` / 空 |
| 纯机体固连 · 开关键位 / 长按键位 | `F9` / 空 |
| 退出（连按两次） | `F11` |
| 设置面板 | `F1` |
| 俯仰零位校准 / 坡度方向翻转 | `F7` / `F8` |
| 保存配置 | `CTRL+F12`（F12 被 Steam 截图占用） |
| 光标洞尺寸循环 | `CTRL+ALT+H` |
| 视角循环 / 导引头 / 吊舱 / 第三人称 | `V` / 空 / 空 / 空 |
| 减速板 / 编队辅助 / 长机转向辅助 | `H` / `CTRL+SHIFT+F` / `CTRL+SHIFT+T` |
| 状态复位 | `F5` |
| 布局上移 / 下移 0.5° | `CTRL+ALT+↑` / `CTRL+ALT+↓` |
| 视场角 −1°（符号放大） / +1°（符号缩小） | `CTRL+ALT+PgUp` / `CTRL+ALT+PgDn` |

> 按键页「键位工具」子页可「从战雷 (.blk) 导入按键」：选战雷导出的 controls `.blk`，自动导入 HUD 关心的绑定，并接入 1.0.0 新键位系统：
> - **导入目标**：只导入与游戏动作对应的键 —— 减速板主键/直升机键、计分板·开关键位、导引头/吊舱/第三人称视角、人在回路主键/直升机键。**显示 HUD、长按瞄准、地图、纯机体固连、布局与视场角等 HUD 专有键不从 `.blk` 导入**（文件里有 `ID_HIDE_HUD` 等也会被忽略，`ShowKey` 保持原值）。
> - **鼠标键**：同时解析 `keyboardKey` 与 `mouseButton`：`0/1/2` → `MOUSE1/2/3`，`5/6` → `MOUSE4/5`（`3/4` 是鼠标滚轮，无法轮询，提示「仅鼠标滚轮/手柄」）；`Ctrl/Alt/Shift` 修饰保留（`Ctrl+中键`→`CTRL+MOUSE3`、`Alt+左键`→`ALT+MOUSE1`）。
> - **冲突检测**：导入值走新的 `KeyConflicts`（含 `AimHoldKey=MOUSE2`、`HoldHideKey=U` 等新槽位）；冲突的跳过并在结果页脚列出；`RESET`/`取消` 可回退（需 SAVE 才落盘）。
> - 以 `PCv5.blk` 为例：`ID_AIR_BRAKE`→`B`，`ID_MPSTATSCREEN`→`CTRL+N`，`ID_CAMERA_SEEKER`→`CTRL+Q`，`ID_CAMERA_OPTICS/TPS`→`CTRL+V`，`ID_CAMERA_SHELL_FPV`→`CTRL+E`，`_HELICOPTER`→`U`；`ID_HIDE_HUD`（`HOME`）不导入，`ShowKey` 保持 `F10`。若默认 `HoldHideKey=U` 未改，`人在回路·直升机键=U` 会作为冲突跳过并提示。
> **离线地图手动切换热键**（默认 `Ctrl+Alt+M`）在**地形伴侣的增量 MFD「地形地图」页**里改（`离线地图快捷键` 行，写入 `hud-variables.json` 的 `offline_map_hotkey`，可清空=禁用；OfflineMap 实时读取并重建监听，无需重启）。

## 配置项（`hud-config.json`）

| 字段 | 含义 | 默认 |
|---|---|---|
| `speedUnit` | 速度单位：0 = km/h，1 = 节（**只影响显示与输入**） | 0 |
| `lengthUnit` | 高度/距离单位：0 = 米/公里，1 = 英尺/海里（只影响显示与输入） | 0 |
| `verticalFovDeg` | 垂直视场角（角度→像素换算） | 43 |
| `hudFps` | HUD 覆盖层刷新率上限（10–60 Hz；瞄准过渡动画至少 60 Hz）；卡顿时可调到 20–24 降 CPU/合成开销 | 30 |
| `layoutOffsetYDeg` | HUD 整体垂直偏移（度） | 1.8 |
| `pitchZeroDeg` | 俯仰零位 | 0 |
| `bankSign` / `bankTrimDeg` | 坡度方向 / 微调 | 1 / 0 |
| `fpmTrimDeg` / `fpmAosSign` | 飞行矢量纵向偏置 / 横向符号 | 0 / -1 |
| `rollCoupling` | 相机滚转耦合 | 0 |
| `extrapolate` | 速度/高度预测（默认关） | false |
| `hudVisible` | HUD 总开关 | true |
| `showPitchLadder` / `showFpm` | 显示俯仰梯 / 飞行矢量 | true / true |
| `hideInCockpit` / `hideInNose` / `hideInThird` | 座舱 / 机头 / **第三人称**隐藏 | true / false / false |
| `viewThirdEnabled` / `viewCockpitEnabled` / `viewNoseEnabled` | 启用第三人称 / 座舱 / 机头视角（WtHud 的 V 循环与直键；仿 `podViewEnabled` 的视角开关；新游戏可自定义 V 键视角，按实际开启的视角设置） | true / true / true |
| `hideOnGround` / `groundHideSpeedKmh` / `groundHideDelayMs` | 地面隐藏 / 判定速度 / 延迟 | true / 5 / 500 |
| `tapeRadarAltitude` | 高度带优先显示雷达高度（机型支持时） | true |
| `cursorHoleHalfPx` | 光标洞半径（px，0 = 关闭） | 8 |
| `overspeedKmh` / `overspeedMach` | **固定兜底**阈值（绝对 km/h / Mach；高于 VNE/MNE 时钳到限速）；与预测阈值取先触发者 | 1400 / 1.80 |
| `overspeedLookaheadS` / `overspeedMarginKmh` / `overspeedMarginMach` | 预测提前量 t（s）/ IAS 安全余量 Δ（km/h）/ Mach 安全余量 Δ | 5.0 / 15 / 0.02 |
| `sinkRateMs` | 下降率告警阈值（m/s） | 200 |
| `pullUpTtiS` | PULL UP 提前量（秒，距撞地时间小于它即告警） | 5.0 |
| `terrain_impact_enabled` / `terrain_impact_lead_s` / `terrain_impact_clearance_m`（`hud-variables.json`，地形 MFD 页写入） | 地形撞击告警开关 / 提前量 n（s）/ 安全余量 Δ（m）；由 OfflineMap `impact` 预测曲线 + 布局1 官方增量 Cross 使用 | true / 5 / 50 |
| `splashEnabled` / `playerName` | 击杀播报开关 / 自己游戏昵称（用于判断「自己击落」） | true / `""` |
| `formationAssist` / `formationOnly` | 编队辅助 / 编队模式（只留三个读数） | false / false |
| `leadMode` / `leadHeadingDeg` / `leadMach` | 长机模式 / 设定航向（-1 = 锁存进入时的航向）/ 设定马赫 | false / -1 / 0.7 |
| `formationKp` / `formationKpNear` / `formationBlendM` | 编队外环增益（远景 / 近景）/ 增益过渡距离（m） | 0.04 / 0.20 / 800 |
| `formationKi` / `formationKv` | 外环积分 / 内环增益（期望与实际接近率之差 → 油门） | 0.006 / 1.0 |
| `formationLeadFeed` / `formationLeadMinRate` / `formationLeadMaxDeg` | 转弯提前量开关 / 启用门槛（°/s）/ 前置角上限（°） | true / 1.5 / 45 |
| `dataLinkEnabled` / `dataLinkId` | 数据链开关 / 节点 ID（首次启用自动生成 6 位） | false / 0 |
| `perVehicleOverrides` | 按机型覆盖表（机型 → 参数），10 项可覆盖 | `{}` |
| `stallAoaDeg` / `stallAoaByVehicle` | 失速迎角通用阈值 / 每机型阈值表（无校准按键） | 22 / {} |
| `enemyAirfieldAlertKm` | 敌机场告警距离（km，0=关闭） | 12 |
| `friendlySpaaKm` | 友军防空（SPAA）显示距离（km，0=关闭） | 60 |
| `rollCouplingMode` | 坡度耦合方式：`auto` **按当前视角**（座舱/机头 → 开，第三人称/导引头/吊舱 → 关）/ `on` 全开 / `off` 全关 | auto |
| `pitchSign` | 原生俯仰符号（0=自动判定，±1=强制） | 0 |
| `aoaWarnDeg` | AOA 告警阈值（度） | 18 |
| `bingoFuelSeconds` | BINGO 油量阈值（秒） | 60 |
| `enduranceScale` | 续航标定系数（对齐游戏读数） | 1.30 |
| `mapYFlip` / `edgeMarginFraction` | 地图 Y 轴翻转 / 边界告警范围 | true / 0.06 |
| `viewKey` `zoomKey` `aimHoldKey` `mapKey` `mapToggleKey` `scoreboardKey` `scoreboardHoldKey` `holdHideKey` `resetKey` `settingsKey` `pitchZeroKey` `bankFlipKey` `bodyFixedKey` `bodyFixedHoldKey` `showKey` `exitKey` `saveKey` `cursorHoleKey` `layoutUpKey` `layoutDownKey` `fovNarrowKey` `fovWideKey` 等 | 全部可自定义键位（鼠标键 `MOUSE1..5`；空串 = 明确未绑定；旧 `aimOnRightMouse=false` 迁移为 `aimHoldKey=""`） | 见上表 |

## 从源码构建

需要 **.NET 8 SDK**：

```powershell
cd src/WarThunderHud
./build.ps1          # 编译
./run-hud.ps1        # 运行
./run-hud.ps1 -Demo  # 不开游戏也能看 HUD 长什么样
```

发布单文件 exe：

```powershell
dotnet publish src/WarThunderHud/WarThunderHud.csproj -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true -o dist
```

其他诊断模式（命令行参数）：`overlay`（HUD）、`probe`（实时遥测）、`selftest`（解析单测）、
`fusiontest`（姿态融合场景）、`preview out.png`（渲染 PNG）、`replay <file.jsonl>`（回放）、`dumpgeo`。

## 数据来源与限制

| 数据 | 来源 | 说明 |
|---|---|---|
| 速度/高度/马赫/G/AoA/AoS/升降率/油量/襟翼/起落架/减速板 | `/state` | 所有机型都有 |
| 航向/原生姿态/弹药 | `/indicators` | 仅部分机型有 |
| 地图网格 / 友机方位与距离 / 机场 | `/map_obj.json` | **只取友军与自身**，敌方单位在解析前按颜色过滤掉 |
| 击杀播报 | `/hudmsg` | 只匹配「自己击落了玩家」这一种事件 |
| 编队高度差 | 数据链（局域网 UDP 48017） | 可选；两端都开 WtHud 并打开数据链才有 |

已知限制：

- **顶级喷气无原生姿态**：俯仰 = `航迹角 + AoA`；坡度 = **Wx 滚转率积分（高频跟手）+ 航向转弯率 / Ny / 平直恢复门控校正（低频绝对参考，τ=1.2 s）**，HUD 标注 `AHRS EST`。用 Su-30MKK 原生姿态试飞离线对照（38,771 样本/748 s 的激烈机动）：RMSE 21.1° / MAE 8.1°，旧转弯率 EST 为 28.3° / 12.3°；平直段 2.9° / 0.9°。**连续筋斗/倒飞/低能量大迎角仍有偏差**（`Wx` 不能完整反映大迎角时的坡度变化，8111 也无俯仰/偏航角速率或横向加速度）。
- **无航向机型（F-35/J-35、阵风 C 等）**：保留原有 Wx 滚转率积分 + 稳态 Ny 锚定 + 缓慢回平（停止滚转后约 4 s 回平）；导航用地图航迹兜底，
  导航方位改用地图位置推算的航迹（COG）；航迹不可用时只显示机场距离
- **原生姿态是座舱陀螺仪读数**：`AHRS GAME` 机型按游戏数据直通显示，极端姿态下与真实姿态可能有偏差（这是仪表本身的特性）
- 接口更新率约 17–25 Hz（游戏侧节流），HUD 用预测/插值补偿但仍有轻微滞后
- 续航、襟翼档位等为**推算值**，可能与游戏内显示不同（续航可用标定系数对齐）
- 游戏使用**软件光标**，叠加层与光标归属存在竞争，因此保留了可调光标洞 + 看门狗机制

## 合规说明（重要）

- 本工具**只读取**游戏自带的本地 HTTP 接口，不修改客户端、不注入进程、不读取内存、不修改游戏画面渲染
- **不显示敌人位置、不做 ESP**。`/map_obj.json` 只用于友军与自身，敌情在解析前就按颜色过滤掉了
- **数据链是本机局域网广播，完全不碰游戏流量**：它只向 `255.255.255.255:48017` 发一行自己的
  气压高度（可选带航向与转向率），并接收同样运行 WtHud 的队友发来的同类包；
  不监听、不解析、不转发任何游戏数据，关掉开关就既不收也不发
- 官方论坛口径：使用 localhost 数据做 overlay 一般允许，但官方不对第三方工具作任何保证，**使用风险自负**
- 请遵守 Gaijin 用户协议与各服务器规则；因使用本工具产生的任何后果由使用者承担

## 目录结构

```
src/WarThunderHud/
  Telemetry/   8111 客户端、解析、能力探测、姿态融合、数据链（局域网 UDP）
  Hud/         符号基元、几何布局、标定、配置
  Graphics/    D3D11/D2D 画布、绘制器、PNG 输出
  Overlay/     Win32 窗口、DirectComposition、光标洞、热键
  Input/       按键绑定解析（支持组合键）
  UI/          设置面板（WinForms）
docs/          设计文档、接口调研、视角实验
```

## 1.0 新项目格式（.hudlayout / .hudmodules / .hudcolor / .wthudpkg）

1.0 引擎的 HUD 工程拆成三个可独立保存、可自定义文件名、靠后缀识别内容的部分：

```text
hud-layout.hudlayout     只保存布局：模块放置、enabled/order/group/profile
hud-modules.hudmodules   引擎原生模块定义：feature（内置引擎功能 + 参数）或 units（HudUnit 列表）
                         以及文本覆盖 texts / textOverrides
hud-color.hudcolor       主题与样式覆盖（只负责颜色，不含文本）
```

每个文件都带 `wthud: { format, version, data }` 外壳；`format` 为 `layout` / `modules` / `color`。
导出时可以自定义主文件名，例如 `布局1.hudlayout` / `布局1.hudmodules` / `布局1.hudcolor`；
文件对话框按后缀过滤，导入时后缀决定内容、外壳格式做校验。旧 `.json` 文件名与旧单文件布局包
仍然兼容，旧包加载时自动转换并备份到 `legacy-v1/`。布局按模块 id 引用；导入时模块缺失只提示并
忽略对应布局项，不报错。详见 [docs/project-format.md](docs/project-format.md)。

单文件工程包使用 `.wthudpkg`：

```json
{
  "wthud": {
    "format": "package", "version": 1,
    "data": {
      "name": "我的HUD", "description": "...",
      "layout": {}, "modules": {}, "color": {},
      "extras": { "hud-features.json": "...", "hud-variables.json": "...", "hud-units.json": "...",
                  "mfd-pages.json": "...", "mfd-catalog.json": "..." }
    }
  }
}
```

`extras` 为可选扩展（MFD 页面/目录、变量、HUD 单元、功能开关及自定义功能文档）；旧包没有 extras
时保持当前扩展不变。`hud-config.json`（本机按键/玩家名/击落播报）按设计不随包导出。

布局支持全局 `uiScale`（整层按屏幕中心等比缩放，编辑器保存会保留）；目标示例默认 `0.65`，
参考图标定态为 `1.0`。1.0 渲染器以 1280×720 为设计基准：feature 与自定义单元的字体、刻度间距、
线宽会随屏幕高度统一缩放，避免 4K 下“头显/俯仰梯巨大、数据/刻度仍是 720p 小字”。

编辑器「导出配置」：`完整工程…` 输入自定义文件名后写出三件套，并把 `hud-features/variables/units/
mfd-pages/mfd-catalog` 等扩展一起写到同一目录；`单文件工程包…` 写出含扩展的 `.wthudpkg`；
`三件套自定义范围…` / `仅布局… / 仅模块… / 仅颜色…` 只导出对应布局配置；
`导入布局…` 支持布局文件夹、任意命名的三件套、单文件、`.wthudpkg` 和旧 `.json`；单文件只替换对应配置，
缺模块等依赖警告会保留在问题面板。`仅模块` 会同时带入文本覆盖；颜色文件不再保存文本。

```powershell
WtHud.exe projectconvert [dataDir] [outDir]
WtHud.exe projectvalidate [dataDir]
WtHud.exe projectpack <out.wthudpkg> [dataDir]
WtHud.exe projectunpack <in.wthudpkg> [outDir]
```

## 许可

本项目采用 **[GNU AGPL-3.0](LICENSE)** 许可。

- ✅ 可以自由使用、修改、分发
- ✅ 可以 fork、二次开发、发布自己的版本
- ⚠️ **衍生作品必须同样以 AGPL-3.0 开源**
- ⚠️ **如果把修改版做成网络服务（SaaS / 网页 / API）提供给他人使用，也必须公开源码**（AGPL 第 13 条）

简单说：**不禁止"用"，但禁止"拿着改一改就闭源商用"**。如需商业授权（豁免上述条款），请联系作者。

---

*本项目与 Gaijin Entertainment 无关。War Thunder 是 Gaijin Entertainment 的商标。*

---

<a id="english"></a>

# English

A military-style HUD overlay for **War Thunder**, driven entirely by the official local API on
`http://127.0.0.1:8111`.

**Read-only by design**: no injection, no memory reads, no file modification, no packet
interception, no automation. It never draws enemy positions (no ESP).

**Current stable** [![latest release](https://img.shields.io/github/v/release/A-common-Chinese/WarThunder-8111-HUD?label=release&color=green)](../../releases/latest) · [Releases](../../releases) · [Version history](CHANGELOG.md) · [Tutorial](使用教程.md) · [Formation cheat sheet](编队速查卡.md) · [AGPL-3.0](LICENSE)

> **The interface defaults to Chinese.** Press `F1` → `LANGUAGE` to switch the panel, the HUD and
> the alerts to English — step-by-step with a screenshot under
> [First run](#first-run-switch-the-interface-to-english).

## Download

Open the [Releases](../../releases) page:

| Version | Where | Who |
|---|---|---|
| Stable | The release marked `Latest` | Most users |
| Pre-release | A release marked `Pre-release` | Users who want to test and report bugs |

Do **not** download the `Source code` archives; they are source, not a runnable build.

Current status:

- Latest stable: see [Releases](../../releases/latest)
- Previous stable: `v0.6.1`

### Installer vs portable

| File | Installation | .NET required | Data location | Recommended for |
|---|---|---|---|---|
| `WtHud-<version>-setup.exe` | Per-user installer | No manual install; bundles .NET 8 Desktop Runtime 8.0.34 and installs it only if missing | `%LocalAppData%\WtHud` | Normal use |
| `WtHud-<version>-portable-win-x64.zip` | Extract and run | No, runtime included | `data\` beside the exe | Portable use and testing |

### Installer

1. Download `WtHud-<version>-setup.exe`
2. Run the installer (no manual .NET install needed: the official .NET 8 Desktop Runtime x64 8.0.34 is bundled; if 8.x is already present it is skipped, otherwise it is installed automatically with one UAC elevation prompt)
3. Program files go to `%LocalAppData%\Programs\WtHud` (per-user; the WtHud setup itself does not require admin)
4. User data goes to `%LocalAppData%\WtHud`
5. Start-menu and desktop shortcuts are created

### Portable

1. Download `WtHud-<version>-portable-win-x64.zip`
2. Extract into any writable directory
3. Run `WtHud.exe`
4. Configuration, logs and recordings stay in `data\`
5. To update, replace the program files and keep `data\`

### Flight-log tools (optional)

For the standalone log analyzer, download:

```text
WtHud-<version>-tools-win-x64.zip
```

Contents:

```text
FlightLog.exe      standalone log / replay analyzer
wrpl-acmi.exe      .wrpl replay converter
README-FlightLog.md
compliance/
```

Extract into any standalone directory and run `FlightLog.exe`. Reports are written to `reports/` beside the executable.

- The HUD does not require FlightLog
- FlightLog does not require the HUD to run
- Source and license notes are in `compliance/`

### Verify the download

Each release includes `SHA256.txt`:

```powershell
Get-FileHash .\WtHud-1.0.0-rc.4-setup.exe -Algorithm SHA256
```

The result should match the entry in `SHA256.txt`.

There is no code-signing certificate yet, so SmartScreen may show an unknown-publisher warning. Only continue if the download came from this repository's Releases page.

---

## Screenshots

| Third-person HUD | Close view |
|---|---|
| ![Third-person HUD](docs/screenshots/hud-01-third-person.jpg) | ![Close view](docs/screenshots/hud-02-close-view.jpg) |

![All elements](docs/screenshots/hud-all-elements.jpg)

## Flight-log analysis (FlightLog)

A standalone analyzer: reads HUD recordings (`recordings/*.jsonl`) or imports War Thunder `.wrpl`
replays, and renders paged HTML / PDF debrief reports. The same analysis is available inside the MFD.

| Overview | Speed |
|---|---|
| ![Overview](docs/screenshots/flightlog-overview.jpg) | ![Speed](docs/screenshots/flightlog-speed.jpg) |

| Specific energy (Es) | Attitude |
|---|---|
| ![Energy](docs/screenshots/flightlog-energy.jpg) | ![Attitude](docs/screenshots/flightlog-attitude.jpg) |

| Control surfaces / trim / command axes (new in 0.5.11) | 3:4 mobile layout (0.5.11) |
|---|---|
| ![Surface page](docs/screenshots/flightlog-surface.jpg) | ![Mobile layout](docs/screenshots/flightlog-mobile.jpg) |

| Time-range selection: charts and overview follow the range; pixel envelope keeps spikes | Save settings: desktop / mobile, high / standard clarity |
|---|---|
| ![Selection and envelope](docs/screenshots/flightlog-selection.jpg) | ![Save settings](docs/screenshots/flightlog-save.jpg) |

**PDF cover / PNG debrief card** (page 1 of the full PDF; 11 pages including cover, 10 without surface data):

![Debrief card cover](docs/screenshots/flightlog-debrief.jpg)

> Screenshots rendered by the current analyzer (0.5.11) on real recordings; the surface page is F-16C (450.3 s, 18,149 samples), the rest J-16 (3 flights, 983.6 s, 57,781 samples).

## Features

### MFD settings panel (F1)

- Bezel and 25 physical buttons rendered from a **Blender model**, mapped 1:1 to the ten screen
  rows: **side key = select, CONFIRM = apply**
- Three levels: main menu → module page (Display / Camera / Alerts / Keys / Panel / Language /
  Data link / Airframes / DIAG / Snapshots) → second-level page (numeric entry / key capture /
  text entry / confirmation)
- The main menu pages itself once there are more than ten modules: `1/2` in the header and
  `PAGE +/–` at the bottom (a single page shows no counter)
- Numbers can be typed directly; key bindings are captured **live while the combo is held**
  (hold `Ctrl` → `CTRL`, then press `Q` → `CTRL+Q`, release to freeze, press again to restart)
- Bezel text, screen text and HUD alerts each have their own Chinese/English setting;
  alert box widths are recomputed from the measured text width of the active language
- DIAG page shows live latency/validity of `/state`, `/indicators`, `/map_obj`, `/map_info`
  and can check the latest GitHub release
- F1 toggles the panel; it scales to the screen and the window region is clipped to the bezel
  silhouette (no black box)

### Attitude symbols

- Pitch ladder, horizon line and bank scale (ladder stays level in third-person view)
- Bank pointer showing the roll angle and `+` / `-` (belly down / up)
- Flight path marker (FPM) with adjustable trim

### Data tapes

| Position | Content |
|---|---|
| Left (speed) | IAS readout, Mach `M`, longitudinal `ACC` + trend bar |
| Right (altitude) | Barometric altitude `H`, `V/S` + trend bar |
| Top | Heading tape scrolling with the heading |

### Units (imperial display)

Two independent switches at the top of the DISPLAY page, matching how the game splits them:

| Switch | Options | Affects |
|---|---|---|
| Speed unit | `km/h` / `knots` | Speed tape and its ticks, target speed, accel/decel amount, closure rate |
| Altitude/distance unit | `m / km` / `ft / NM` | Altitude tape and ticks, `V/S`, formation ranges, nav line, radar altitude |

Display and input only. Internal state, thresholds, data-link packets and `hud-config.json` stay
metric (km/h, metres), so switching back never drifts a value and never desynchronises a wingman.
Tape ticks are 50 km/h / 100 m in metric and 25 kt / 250 ft in imperial; distances above 1 NM use
NM, below it feet. In guidance (formation) mode `V/S` and `ACC` carry their unit next to the number
(`V/S +2441 ft/min`, `ACC +2.4 m/s²`); in the normal HUD they stay bare. The 13 settings with a physical unit follow the switch, and typed values are
read in the displayed unit (typing `500` while in feet stores 152.4 m; clamping stays metric).

### Data block

| Row | Content |
|---|---|
| `G` | Normal load factor (colour coded) |
| `AOA` | Angle of attack |
| `FUEL` | Remaining endurance `mm:ss` |
| `ALT` | Barometric altitude |
| `GRID` | Map grid cell (e.g. `F2`) |

`FUEL` is "how long you can still fly at the current burn rate", estimated over a 12 s window and
scalable with a calibration factor.

### Configuration hints (gear / flaps / airbrake)

Motion states blink amber (`GEAR DOWN`, `FLAPS DOWN`, `AIRBRAKE OUT`) and settle to a steady
confirmation (`STB`, `FLAPS 30`, `AIRBRAKE`). The A-10 family uses deceleron brakes, so their
airbrake indication is driven by the key instead of the noisy telemetry value.

### Kill banner (SPLASH)

- When **you** shoot down a player, a solid green banner appears above screen centre:
  「击落」 when the alert language is Chinese, `SPLASH` when it is English; the victim's name is
  shown below in plain green text. **No animation** — appears instantly, disappears after 1.2 s
  (multiple kills queue up)
- Data comes from 8111 `/hudmsg` (4 Hz incremental polling, de-duplicated by id, silent on errors)
- **Only "shot down" (击落了) counts**: AI / ground "destroyed" messages, your own death and other
  players' kills are ignored
- Setup: `F1` → Display page 2 → `Player name` (must match the in-game name; type ASCII or paste
  with `Ctrl+V`) → enable `Splash alerts`

### Formation assist (two-ship)

- **Formation assist**: friendly bearings and ranges on the heading tape (metres under 1 km,
  kilometres above); contacts outside the tape collapse into an end arrow showing which way to
  turn. **Friendly aircraft only** — filtered by the colour whitelist from the 8111 feed
  (blue = friendly, red = hostile); the red family can never be drawn, and turning the switch off
  skips parsing entirely
- **Formation only**: hides the ladder, tapes, data block and navigation hints, leaving friendly
  bearings plus three readouts (speed / altitude / heading)
- **Direct guidance under the reticle**, three lines ordered direction → range → throttle:

  | Line | Content | Notes |
  |---|---|---|
  | large | `TURN R 12 ▶` | relative bearing; "ON" within ±3° |
  | medium | `820m → 400m` | current distance and the 400 m target |
  | medium | `SPEED UP +80 km/h` | only while needed; "HOLD" when settled |

- Distance is **closed to 400 m** with a cascaded PID (outer PI turns range error into a desired
  closure rate, inner P turns that into throttle): 1.6 km closure in ~40 s. Gains are scheduled by
  range (0.04 far out, 0.20 near the target) and the outer loop is clamped to −20…+30 m/s as a
  safety floor
- **Lead mode**: the leader never chases — it holds a heading (blank = latch the heading at entry)
  and a Mach (default 0.7). The main line only reads FORMATION / WINGMAN LATE / TOO CLOSE /
  NO CONTACT; the sub line only gives a direction (`TURN L/R`, `ADD POWER`), never a number
- **Turn lead**: while the leader turns, the wingman's steering points at where it *will* be
  instead of where it is (lead angle `asin(ω·R/V)`, about 25° at 400 m / 600 km/h / 10°/s), so the
  formation is not thrown to the outside of the turn. A small line above the main cue reads
  `LEAD TURN R 10°/s` so the larger number does not look wrong
- **Data link** (standalone module, both machines must enable it): shares barometric altitude and
  adds one guidance line — `↑ 120 m` / `↓ 85 m` / level. Each machine generates a 6-digit node id
  on first enable, no manual pairing; UDP 48017 broadcast, 4 Hz, about 50 B/s, **firewall must
  allow it on both ends**. Altitude only — the 8111 feed already reports friendly positions to
  1–2 m, altitude is the missing piece

### Per-airframe settings

- 15 parameters can be overridden per aircraft: pitch zero / pitch sign / bank trim / marker trim /
  stall AoA / AoA warning / fixed-floor IAS / fixed-floor Mach / lookahead t / IAS margin Δ /
  Mach margin Δ / sink rate / PULL UP lead time / radar altitude unit / AoA indexer unit
- Resolution order: **airframe override > airframe profile (`airframes.json`) > global config**
- The editor header shows the active **write layer**; the airframe detail page shows each value's
  **source** (airframe / profile / global)

### Navigation and alerts

- `GRID` cell, nearest friendly/enemy airfield bearing and distance (`AF ↗ 4.2km`)
- Blinking red `RETURN ↑` near the map edge; blinking `AF!` box inside the enemy-airfield radius
- Terrain alerts: `SINK RATE` (adjustable threshold per airframe / global), upgraded to `PULL UP`
  when the aircraft exposes radar altitude (`PULL UP lead` time is configurable, default 5 s)
- Terrain-impact warning (separate from PULL UP, layout1 first): OfflineMap extrapolates the current
  flight vector into a 20 s predicted-AGL curve (0.25 s steps); HUD alerts when TTI ≤ n (default 5 s,
  clearance Δ=50 m) via an official extras-only incremental HUD overlay — big red X Cross, no ring,
  centre screen, blinking faster as predicted TTI decreases and solid when TTI ≤ 2 s. The alert threshold scales with TAS: `lead_eff = n + 0.35×max(0, TAS−600)/100` (n=5: 900 km/h→6.05 s, 1200 km/h→7.1 s; ≤600 km/h no bonus). No avoidance direction. Settings live on the terrain
  MFD incremental page (`terrain_impact_enabled/lead_s/clearance_m`); `terrain_pool.py mfd --install`
  merges both the MFD increment and the overlay by ID. See [docs/terrain-impact-warning.md](docs/terrain-impact-warning.md)
- Overspeed: red speed readout plus blinking `REDUCE SPEED` boxes; **VNE/MNE predictive trigger**
  (`limit − accel×t − Δ`, t default 5 s) OR **absolute fixed-floor thresholds** (legacy
  `overspeedIas`/`overspeedMach`), whichever fires first; cockpit `vne` wins over the static VNE table
- Stall: blinking `STALL` (amber = pre-stall, red = stall), using a per-aircraft calibrated
  angle first, then the cockpit indexer (200 ms debounce + 0.85 hysteresis), then a generic threshold
- `AOA`, `BINGO`, `RETURN` alerts
- Only own aircraft and airfields are read; enemy units are never drawn

### Layout

- `Z` aiming layout: tapes move outboard, ladder drops, readouts sink, heading tape moves up,
  bank arc grows — 0.28 s smooth transition
- Cockpit view hides the HUD (nose view optional); view changes are counted with `V`
- HUD hides while the map or scoreboard is held
- Adjustable cursor hole (`Ctrl+Alt+H` cycles sizes) with a cursor watchdog
- **Background behaviour**: the overlay hides itself entirely while the game is not in the foreground,
  so it cannot block clicks on other windows; it stays visible while the F1 panel is open.
  The "hide in background" toggle was removed in v0.3.7 — hiding is unconditional
- **Single instance**: only one WtHud may run at a time; a second launch shows a message and exits
  (two instances fight over the hotkeys, make F10/F1 dead and stack two HUDs)
- **Click back**: if the overlay ever swallows the click that was meant to bring the game back to the
  foreground, that click is turned into "activate the game"

## Requirements

1. Windows 10/11 with a DX11 GPU
2. Game display mode must be **Fullscreen Window (borderless)** — exclusive fullscreen cannot be
   overlaid
3. The game must be running (the 8111 service starts with the game)
4. Custom battles / test flights need **"Allow web UI"** enabled in the custom settings

## Install and first run

See [Download](#download) above for the difference between the two packages.

### Installer

- Installs to `%LocalAppData%\Programs\WtHud`
- User data in `%LocalAppData%\WtHud`
- Bundles the official .NET 8 Desktop Runtime x64 installer (8.0.34); installed automatically only if missing (one UAC prompt), skipped when 8.x is already present
- Updating the installer keeps user configuration

### Portable

- Extract into any writable standalone directory
- User data in `data\` beside the executable
- No .NET installation required
- To update, replace the program files and keep `data\`

### First run

1. Start War Thunder with **Fullscreen Window (borderless)** mode
2. Start `WtHud.exe`
3. Press `F1` for settings
4. Press `F10` to show/hide the HUD
5. Use the tray icon to show/hide, check for updates, or exit
6. Press `F11` twice to exit the HUD

Use `WtHud.Editor.exe` to customize the layout (installed from the Start menu, or in the portable folder).

## Hotkeys

**Every binding is rebindable in the F1 panel** — keyboard combinations (`CTRL+N`, `SHIFT+TAB`, `ALT+F1`), mouse buttons and explicit clearing are supported. The old fixed `Ctrl+Alt+↑/↓` and `Ctrl+Alt+PgUp/PgDn` combos are now ordinary bindings; `Ctrl+Alt+R` was removed (set roll coupling in the panel value row).

### Key model (1.0.0)

- **Stateful actions** have two independent slots: **toggle key** (press to latch/switch) and **hold key** (active while held, release restores). They live in the Keys → "状态按键（开关 / 长按）" subpage:
  - Show HUD: toggle `F10` + hold `U` (hold-to-hide);
  - Aiming layout: toggle `Z` + hold `MOUSE2` (right mouse button);
  - Tactical map: toggle unbound + hold `M`;
  - Scoreboard: toggle `TAB` + hold unbound;
  - Body-fixed: toggle `F9` + hold unbound.
- **One-shot actions** keep a single key (save, exit, settings, cycle view, pitch zero, bank flip, state reset, AOA self-test, seeker/pod/third-person view, airbrake, formation, turn assist, layout/FOV steps, ...).
- **Mouse buttons**: `MOUSE1` left, `MOUSE2` right, `MOUSE3` middle, `MOUSE4` XButton1/back, `MOUSE5` XButton2/forward, with combos like `CTRL+MOUSE4`. In the capture page, **click a blank area of the screen** to record the mouse button; the action rows ("save as toggle key" / "keep as hold key" / "clear binding" / "cancel") still work with clicks, so binding left click works: click blank → `MOUSE1`, then click the save row. Left/right mouse are usually fire/aim in the game and will also trigger the bound action — prefer middle/side buttons.
- **Clear binding**: the capture page has "clear binding" between the save row and cancel. Clear writes an empty string = **explicitly unbound** (not reset to default) and only applies after confirm; cancel/back keeps the old binding. RESET on the list restores the factory default; RESET inside capture fills the default key (pending confirm).
- Empty slots never fall back to defaults and never participate in conflict checks; duplicate combos are still flagged (mouse aliases compare by virtual key).
- Actions that need a global `RegisterHotKey` (show HUD, exit, settings, pitch zero, bank flip, save, cursor hole, turn-assist, body-fixed toggle) keep the system-hotkey path for keyboard bindings; when bound to a mouse button they use **passive polling** instead (the game still receives the click; only while the game is foreground and the F1 panel is closed). All other bindings are passive polling and never swallow game input; busy system hotkeys are logged.
- **Offline-map hotkey** (default `Ctrl+Alt+M`): edit the `离线地图快捷键` row in the **incremental terrain MFD "地形地图" page** (writes `offline_map_hotkey` in `hud-variables.json`; clear = disabled; OfflineMap re-reads it live and rebuilds the watcher, no restart). `offline-map.json.hotkey` remains the fallback when the variable is absent.

| Function | Default |
|---|---|
| Show HUD · toggle / hold | `F10` / `U` |
| Aiming layout · toggle / hold | `Z` / `MOUSE2` (right mouse) |
| Tactical map · toggle / hold | unbound / `M` |
| Scoreboard · toggle / hold | `TAB` / unbound |
| Body-fixed · toggle / hold | `F9` / unbound |
| Exit (press twice) / Settings | `F11` / `F1` |
| Pitch zero / Bank flip | `F7` / `F8` |
| Save config / Cursor hole | `CTRL+F12` / `CTRL+ALT+H` |
| View / Seeker / Pod / Third-person | `V` / unbound / unbound / unbound |
| Airbrake / Formation / Turn assist | `H` / `CTRL+SHIFT+F` / `CTRL+SHIFT+T` |
| State reset | `F5` |
| Layout up / down 0.5° | `CTRL+ALT+Up` / `CTRL+ALT+Down` |
| FOV −1° (bigger) / +1° (smaller) | `CTRL+ALT+PgUp` / `CTRL+ALT+PgDn` |

> Keys → "键位工具" → **"Import WT .blk keys"** reads a War Thunder controls export into the new key system:
> - **Targets**: only game-action keys — airbrake main/heli, scoreboard toggle, seeker/pod/third-person views, man-loop main/heli. **HUD-only keys (show HUD, hold-aim, map, body-fixed, layout, FOV) are never imported** (`ID_HIDE_HUD` etc. are ignored and `ShowKey` keeps its value).
> - **Mouse buttons**: both `keyboardKey` and `mouseButton` are parsed: `0/1/2` → `MOUSE1/2/3`, `5/6` → `MOUSE4/5` (`3/4` are the wheel and cannot be polled → reported as wheel/HOTAS only); Ctrl/Alt/Shift modifiers are kept (`Ctrl+middle` → `CTRL+MOUSE3`, `Alt+left` → `ALT+MOUSE1`).
> - **Conflicts**: imported values use the full new `KeyConflicts` (including `AimHoldKey=MOUSE2`, `HoldHideKey=U`, ...); conflicting rows are skipped and listed in the summary; SAVE commits, CANCEL discards.
> - With `PCv5.blk`: `ID_AIR_BRAKE`→`B`, `ID_MPSTATSCREEN`→`CTRL+N`, `ID_CAMERA_SEEKER`→`CTRL+Q`, `ID_CAMERA_OPTICS/TPS`→`CTRL+V`, `ID_CAMERA_SHELL_FPV`→`CTRL+E`, `_HELICOPTER`→`U`; `ID_HIDE_HUD` (`HOME`) is ignored and `ShowKey` stays `F10`. With the default `HoldHideKey=U` unchanged, the heli man-loop `U` is skipped as a conflict and reported.

## Configuration (`hud-config.json`)

See the table in the Chinese section above for every field; the file is written next to the
executable and can also be edited from the MFD panel. Notables added in v0.3.x:

- `sinkRateMs` — sink-rate alert threshold (m/s, default 200)
- `pullUpTtiS` — PULL UP lead time in seconds (default 5.0)
- `splashEnabled` / `playerName` — kill banner toggle / your in-game name
- `formationAssist` / `formationOnly` — formation assist / formation-only display
- `leadMode` / `leadHeadingDeg` / `leadMach` — lead mode / target heading (-1 = latch on entry) /
  target Mach
- `formationKp` / `formationKpNear` / `formationBlendM` / `formationKi` / `formationKv` — formation
  guidance cascade (outer gains far/near, blend distance, integral, inner gain)
- `formationLeadFeed` / `formationLeadMinRate` / `formationLeadMaxDeg` — turn lead on/off, minimum
  turn rate to engage (°/s), lead angle cap (°)
- `dataLinkEnabled` / `dataLinkId` — data link toggle / node id (generated on first enable)
- `perVehicleOverrides` — per-airframe overrides (ten parameters; airframe > profile > global)
- `overspeedKmh` / `overspeedMach` — absolute fixed-floor thresholds (clamped to VNE/MNE)
- `overspeedLookaheadS` / `overspeedMarginKmh` / `overspeedMarginMach` — predictive lookahead / margins
- `airframes.json` `vneIas` / `vneMach` — manual per-aircraft limits; `aircraft-limits.json` — pulled VNE/MNE defaults
- `iasAccel` — workbench variable: IAS short-window acceleration (m/s²)

## Build from source

Requires the **.NET 8 SDK**:

```powershell
cd src/WarThunderHud
./build.ps1          # build
./run-hud.ps1        # run
./run-hud.ps1 -Demo  # preview the HUD without the game
```

Single-file publish:

```powershell
dotnet publish src/WarThunderHud/WarThunderHud.csproj -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true -o dist
```

Other CLI modes: `overlay`, `probe`, `selftest`, `fusiontest`, `preview out.png`,
`replay <file.jsonl>`, `dumpgeo`, plus `mfd` (standalone panel) and `mapprobe` (map diagnostics).

## Data sources and limitations

| Data | Source | Notes |
|---|---|---|
| Speed / altitude / Mach / G / AoA / AoS / V-S / fuel / flaps / gear / airbrake | `/state` | Available on all aircraft |
| Heading / native attitude / ammo | `/indicators` | Only on some aircraft |
| Map grid / friendly bearings and ranges / airfields | `/map_obj.json` | **Friendlies and your own aircraft only**; hostile contacts are colour-filtered out before parsing |
| Kill banner | `/hudmsg` | Only matches "you shot down a player" |
| Formation altitude difference | Data link (LAN UDP 48017) | Optional; needs WtHud running with the link enabled on both ends |

Known limitations:

- **Top-tier jets expose no native attitude**: pitch = flight-path angle + AoA; bank is a fusion of
  Wx roll-rate integration (fast) with gated heading-turn / Ny / level-recovery corrections
  (slow absolute reference, tau = 1.2 s), marked `AHRS EST`. Against a Su-30MKK native-attitude
  test flight (38,771 samples / 748 s of aggressive aerobatics): RMSE 21.1 deg / MAE 8.1 deg vs
  28.3 / 12.3 for the old turn-rate EST; level flight 2.9 / 0.9. Continuous loops, inverted flight
  and low-energy high-AoA manoeuvres still show errors (Wx alone cannot reconstruct bank rate
  there, and 8111 exposes no pitch/yaw rate or lateral acceleration).
- **Aircraft without heading (F-35/J-35, Rafale C, ...)**: keep the original Wx roll-rate
  integration + steady-turn Ny anchor + gentle level decay (about 4 s); navigation falls back to
  course over ground derived from map positions
- Native attitude is the cockpit gyro reading, passed through as-is on `AHRS GAME` aircraft
- The API updates at roughly 17–25 Hz; extrapolation hides part of the stepping but some lag
  remains
- Endurance, flap position and similar values are estimates and may differ from the in-game
  readouts (endurance has a calibration factor)

## Compliance (important)

- The tool **only reads** the game's own local HTTP API. It does not modify the client, inject
  into the process, read memory or alter rendering
- **No enemy positions, no ESP.** `/map_obj.json` is used for friendlies and your own aircraft
  only; hostile contacts are colour-filtered out before they are parsed
- **The data link is a plain LAN broadcast and never touches game traffic**: it sends one line of
  barometric altitude (optionally with heading and turn rate) to `255.255.255.255:48017` and
  receives the same kind of packet from a wingman also running WtHud. It does not sniff, parse or
  relay any game data, and with the switch off it neither sends nor receives
- Gaijin's forum position is that localhost-driven overlays are generally tolerated, but no
  third-party tool is officially supported — **use at your own risk**
- Follow the Gaijin Terms of Service and each server's rules; you are responsible for the
  consequences of using this tool

## License

**[GNU AGPL-3.0](LICENSE)**

- ✅ Free to use, modify and redistribute
- ✅ Forking and publishing your own version is allowed
- ⚠️ Derivative works must also be released under AGPL-3.0
- ⚠️ If you expose a modified version as a network service, you must publish the source (AGPL §13)

In short: **using it is fine; taking it, modifying it and shipping it closed-source is not.**
For commercial licensing (waiving the above), contact the author.

---

*Not affiliated with Gaijin Entertainment. War Thunder is a trademark of Gaijin Entertainment.*
