# WtHud 1.0.0-rc.4（Pre-release · 预发布）

> ⚠️ 这是 **1.0.0 的第四个预发布版（Pre-release，rc.4）**，汇总 rc.3 之后的全部改动：**POI 方向指示器**（布局1 / 布局2 / FFR-31MR/D）、**雪风 FFR-31MR/D 更名与样式调整**、**可选离线地形伴生程序 OfflineMap + TerrainKit 首次向导 + 增量 MFD「地形地图」菜单**、布局1 敌方机场/滚转/字体/RETURN 修复、`hudFps` 与视角开关、编辑器裸名显示。不是稳定版；不覆盖 stable 更新通道。反馈请附 `wthud-overlay.log`、布局名与复现步骤。
>
> GitHub 发布：tag **`v1.0.0-rc.4`**，设为 **Pre-release**。`v1.0.0-rc.3..v1.0.0-rc.4` 内包含下列全部改动；已有布局/样式不会自动改动。

![FFR-31MR/D × 雪风 封面](https://github.com/A-common-Chinese/WarThunder-8111-HUD/blob/engine/1.0/docs/covers/ffr-31mr-d-xuefeng-cover-1920.jpg?raw=true)

## 包内文件与校验

| 文件 | 大小 | SHA-256 |
|---|---|---|
| `WtHud-1.0.0-rc.4-portable-win-x64.zip`（免安装，推荐先试） | 174,824,072 B | `32C609D30D402A51192CB28FA4E87F83DA065B4AD7617DCB086692F0DFBED4F4` |
| `WtHud-1.0.0-rc.4-setup.exe`（安装器，可覆盖安装） | 29,147,717 B | `E6574E7198D1F62D18F963A9FE68E5DA3596AA0A14DD96727795791A6B8A01D5` |
| `WtHud-1.0.0-rc.4-terrain-kit-win-x64.zip`（**可选** TerrainKit：解析器/首次向导/增量 MFD 菜单；本体包不含地形） | 80,980,106 B | `B1FF531A135745596E1943850EB66B9B45CF4E56FDA7E0F315AD026EE1ACB4C6` |
| `wthud-dsh-mcp-1.0.0-rc.4.tgz`（DSH MCP 插件；**已发布 npm `@wthud/dsh-mcp@1.0.0-rc.4`**，`next` 标签；离线兜底 tgz） | 104,353 B | `99A15F08CEBD811F5E30C0990CF265E93B9447A3CC43B8AF083DA2D983D2DE43` |

校验：`Get-FileHash .\WtHud-1.0.0-rc.4-setup.exe -Algorithm SHA256`，或见 Release 附件 `SHA256.txt` / `dist/release-v1.0.0-rc.4/SHA256.txt`。

- 免安装：解压到独立目录 → 运行 `WtHud.exe`。首次运行生成 `data\`；可在编辑器/命令行切到 FFR-31MR/D。
- 安装器：默认装到 `%LocalAppData%\Programs\WtHud`；已有 `%LocalAppData%\WtHud` 的配置与布局保留。
- **只运行一个 WtHud 实例**；重复启动会导致日志占用与热键冲突。
- 便携版/安装器内均含：WtHud、WtHud.Editor、WtHud.Updater、`mcp\`（17 工具）、**`WtHud.OfflineMap.exe`**（可选离线条生程序，自包含单文件）、官方布局（`布局1` / `布局2` / `FFR-31MR/D` / `经典功能占位符`）、`configs\telemetry-fixtures\`、文档与预设。
- **主包不含地形数据**；`TerrainKit` 是单独的可选 zip（zip 约 77 MB / 解压后约 277 MB，含便携 Python 运行时与地图转换器，**不含 `.data`、`levels/*.bin` 或游戏 `.blkx` 配置**）。把 TerrainKit 解压到 `WtHud.exe` 所在目录（或其下任意一级文件夹）后双击 `first-run.cmd`；首次先转换地图，再进游戏。

## 1. 雪风 FFR-31MR/D：更名、POI 主题色、样式精修

- **更名**：经核实该 HUD 对应 **FFR-31MR/D**，`FFR-41MR` → **`FFR-31MR/D`**：
  - 风格目录 `configs/styles/FFR-41MR/` → `configs/styles/FFR-31MR-D/`；`hud-layout` 的 `name=FFR-31MR/D`、`viewId=ffr-31mr`。
  - 编辑器导入/新建项、`--apply-style FFR-31MR-D`、README/文档/封面同步；旧 `--apply-style FFR-41MR`、旧 `style:FFR-41MR`、旧项目 `viewId: ffr-41mr`、旧 MFD `views:["ffr-41mr"]` 都作为别名兼容。
  - 封面重新生成 `docs/covers/ffr-31mr-d-xuefeng-cover.png` / `-1920.jpg`（标题 FFR-31MR/D）。
- **显示名只显示裸名**（先去后缀）：编辑器导入/新建、`StyleTitle`、MFD 当前布局标签统一为 `FFR-31MR/D`、`布局2`、`布局1`、`经典功能占位符`；不再显示“雪风（科幻三环）”“目标（新布局）”“经典（1.0 重写）”等后缀。
- **POI**：新增 `poiIndicator`（`halfHeightDeg=4.6`、`maxOffsetDeg=35.0`、`lineWidth=1.25`、`group=middle`、`order=147`）；横向位置 = POI 相对机头方位，±35° 外贴边并在顶部显示箭头；无 POI 隐藏。
  - 颜色走雪风主题 token：`hud-color.hudcolor` 定义 **`poi: accent`**（`#8FC6E8` 青蓝）；`HudProjectRenderer` 解析 `poi`，主题未定义时回退 `warn`。布局1/2 仍为琥珀色。
- **IAS / ALT 值框去黑色底板**：移除 `sci.speed.fill` / `sci.alt.fill`（原 `#EE12161A` 的 Box 深色底板），只保留描边/数值/指针，值框透明透出场景。
- **Mach**：新增 `sci.speed.mach` → `M 0.87`（`"M " + fmt(mach, 2)`），放在 **IAS 内侧三角标右边紧邻**（`offset (-18.0°, -0.79°)`，与值框/指针同高）；`fontScale=0.95`、Bold、accent 青蓝，超速告警时变红。
- **RALT**：新增 `sci.alt.ralt` → `RALT 760` / 无雷达高度时 `RALT --`（`"RALT " + if(radio_alt_value, fmt(radio_alt_value, 0), "--")`），放在 **ALT 内侧三角标左边紧邻**（`offset (16.5°, -0.79°)`，同高）；`fontScale=0.95`、Bold、accent 青蓝，sinkrate 告警时变红。
- **HDG**：`sci.heading.caption` `offsetY -12.0° → -17.4°`，紧贴顶部半环航向的方向三角标正下方；`hasHeading` 显隐规则不变。
- **燃油环表对称**：`sci.fuel` 整体平移 Δx=-2.3625°、Δy=-0.9°（中心 `(25.8125°,16.5°)` → `(23.45°,15.6°)`）；1280×720 实测构型指示器 bbox 中心 `(266.5,585)`、燃油表 bbox 中心 `(1013.5,584.5)`，关于 x=640 对称（垂直差 0.5px）；内部布局不变。
- 计数：12 placements / 12 modules / **67 static units**；预览 `prims=893`（POI 12°、RALT=760）。

## 2. POI 方向指示器：布局1 / 布局2 / FFR-31MR/D

- 新 feature `EnginePoiIndicatorFeature`：POI 激活时在 HUD 上画竖线，横向 = POI 相对机头方位（`PoiRelativeBearingDeg`，由自机/POI 地图坐标 × MapSizeM + 航向计算）；居中 = 机头对准 POI；±35° 外贴边并画方向箭头；无 POI 隐藏。
- **布局1**：新增 `poiIndicator` 模块/placement（`halfHeightDeg=5.5`、`lineWidth=1.3`）→ 18/18；预览 `WT_PREVIEW_POI_BEARING=0/12/-18/50` 通过。
- **布局2**：同步同一 feature（33/33 模块，`uiScale 0.65` 等比）；默认参数与布局1相同。
- **FFR-31MR/D**：见 §1（颜色走 `poi → accent`）。
- 只读自机与 POI 坐标/航向；**不读取/不显示任何敌方单位位置**；不注入游戏。
- 同时暴露 POI 工作台字段：`poiX` / `poiY` / `poiValid`（来自 8111 `/map_obj.json point_of_interest`；`full.poi.json` fixture；`modern` 缺失为 Missing/false）。

## 3. 可选离线地形：OfflineMap + TerrainKit + 增量 MFD「地形地图」

### 3.1 OfflineMap（伴生程序，非本体必需）

- `WtHud.OfflineMap.exe`（自包含单文件，便携包/安装器已带）：只读本地 8111 与 `<data>\terrain` 缓存，写 `<data>\agl-feed.json`；不读内存、不注入、不改游戏文件、不联网。
- 本体 `AglFeedReader`（2s 新鲜度）→ `terrainElevation / terrainAgl / agl / aglSource`（字段目录 **210 字段 / 9 组**）；`EffectiveAglResolver` 每帧输出单一有效 AGL：**真实雷达换算后优先 → 消失后保持最后雷达值 400 ms → terrainAgl → Missing**；PULL UP / SINK RATE / 雷达高度带 / `radio_alt_value` / AOA 地面判断统一读取。
- 地图自动识别（**修复“晚一局”**）：`%TEMP%\__temp<aces pid>.wrpl` 头到对局结束才更新为刚打完的地图，旧实现每局都用上一张图；rc.4 改为 **`/map_info.json` + `/map_obj.json` 指纹学习**（bounds/grid/generation + 机场/轰炸点布局）→ `terrain\map-signatures.json`；temp replay 只在对局结束时给刚结束的局打标签并学习。
  - 首次遇到未知地图：指纹未学 → `valid:false`（HUD 保持真实雷达/Missing，**绝不用错图**）；可手动选图（MFD 菜单 / Ctrl+Alt+M / `offline-map.json` / `--map`）立即绑定；不手动则打完这一局后学会，下一局同图自动。
  - `terrain-status.json` 记录 `valid/mapId/source/learned/error`；`--list` 查看池与已学指纹。
- 手动选择：**增量 MFD「地形地图 → 选择地图」**（见 3.3）、`Ctrl+Alt+M`（同时同步 `offline-map.json` 与 `hud-variables.json` 的 `terrain_map`）、`offline-map.json` `map`、`--map`/`WTHUD_TERRAIN_MAP`（最高优先）。
- 精度/边界：目前仅 **air_afghan** 用真实 `radio_altitude` 校准（213 帧残差均值≈0 m、std≈1.8 m、max≈10–12 m）；其余图沿用同一坐标公式但未逐张校准；地形 AGL 是地表估算，不含树冠/建筑/桥梁，不要当无线电高度计；无地形数据时保持真实雷达/Missing。

### 3.2 TerrainKit（可选外挂包；首次在游戏外转换）

- 包内容：转换器（wrpl-acmi，AGPL-3.0）、pyooz、catalog/local-config、便携 Python 运行时（含 NumPy/Pillow/zstandard；不要求用户预装 Python）、`terrain_pool.py`、`first-run.cmd` / `status.cmd`、`mfd-terrain.json`、`fingerprint-pack.json`、说明；**不含 `.data` / `levels/*.bin`**。
- 首次启动：`first-run.cmd` 明确提醒并转换**全部缺失地图**（默认 70 张 `is_air && exists`、4096，约 2.2 GB）；交互按 Enter 或 `--yes` 开始；`--skip`/n 跳过并记录，下次仍提醒；可续跑；写入 `terrain\first-run.json`（`done|skipped|prompted|running|partial|failed`）。
- **不在对局中自动转换**：`offline-map.json` 的 `autoConvert` 默认 **false**，首次流程不会开启；对局中缺图只报 `not cached`（feed valid:false；HUD 用真实雷达/Missing）。
- 转换完成后自动：合并 `fingerprint-pack.json`（只增不覆盖本地学习；预置 4 张已学图指纹，不含地形）→ 生成 `mfd-terrain.json` 并调用 `WtHud.exe mfdimport` 增量安装 MFD 菜单 → 种子 `hud-variables.json` 的 `terrain_map=auto`（已有选择不覆盖）。
- 游戏路径自动探测（`WT_GAME` / Steam 注册表 / libraryfolders / 常见路径）；也可改 `terrain-pool.json` 或 `--game`。
- 实测首轮：**69 / 70 张（约 2.09 GiB）**；`arcade_phiphi_crater` 被转换器拒绝（`render_mesh fallback failed: LandMesh texIndicesOfs is 0, below 0x10`），其余 69 张继续完成；`first-run.json` 记 `status=partial, failedIds=["arcade_phiphi_crater"]`；菜单含 69 张图（7 页）。

### 3.3 增量 MFD「地形地图」选择菜单

- `mfd-terrain.json` 是标准 `HudPageDocument`（官方根 ID，只追加，不改官方页）：顶层「**地形地图**」→「**选择地图**」二级子页（`自动识别（按已学指纹）` + 每张已转换地图一行；超过 10 行自动分页，69 图 = 7 页）；另有只读「当前选择」与「恢复自动识别」。
- 选择动作写 `hud-variables.json` 的 `terrain_map`；OfflineMap 每 250ms 读取：变量存在时以它为准（显式地图 → `source=mfd-menu`，立即绑定指纹；`auto` → `learned-signature`）；`--map` 仍最高优先。
- 修复 `MfdDocumentService.BuildMerged` 原先只合并 `controls/pages/items`、**不合并 bindings/actions** 的问题（现追加合并 bindings/actions/remarks，不覆盖已有 key）；新增 CLI `WtHud.exe mfdimport <mfd.json> [dataDir]`（自动备份 `backup-mfd-*`）与 `mfdpreview terrain|terrainselect` QA 视图。
- 已有 data 没有该变量/菜单时，行为与之前一致；旧 MFD `views:["ffr-41mr"]` 兼容。

## 4. 布局1：敌方机场、滚转、RETURN、字体、视角/性能

- **敌方机场（navEnemy）修复**：`EngineNavigationFeature` 之前只留行占位、从未输出 `opt.NavEnemy`；现补 `EnemyText/EnemyAirfieldAlert/WarnColor`：普通为琥珀左对齐文字（friendly 下一行 +1.55°）；告警为琥珀闪烁框 + 居中文字；保留 navUnits 行距；`show_nav` 门控不变。
- **滚转刻度**：布局1 `bankScale.showPointer 0→1`（三角指针）与 `showReadout 0→1`（三角内 `|bank|` + 正负号）；预览 bank=24° 显示 `24` / `+`。
- **RETURN 文本居中**：`EngineNavigationFeature.Text()` 改用调用方 `align`（之前硬编码 left），edgeReturn 居中与框同中心。
- **经典字体基准**：布局1 字体按主题字号基准（旧经典 0.72/0.55 系数）再走 DPI 缩放，修复 PULL UP/SINK RATE/STALL/数据块/机场距离/带子数字等 1.39× 偏大；不改变 DPI 逻辑；瞄准态补齐带子/航向/俯仰梯/滚转/告警。
- **视角开关**：新增 `viewThirdEnabled` / `viewCockpitEnabled` / `viewNoseEnabled` + `hideInThird`（V 循环/直键/Normalize/HidesHud）；`RollCouplingFor` auto 按视角（座舱/机头 1，第三人称/吊舱/导引头 0），on/off 全开全关；MFD 显示页新增行，`mfd-catalog` 234 entries。
- **hudFps**：HUD 刷新率 10–60（默认 30；MFD 显示→显示参数→HUD 刷新率）；`HudFrameBudget`；瞄准过渡 90→60 Hz；实机 perf（4K layout1）build≈7.5 ms / draw≈0.65 ms / present≈0.1 ms / loop≈33 ms。

## 5. 编辑器 / MCP / 字段

- 编辑器导入/新建/`StyleTitle`/MFD 视图标签使用裸名（见 §1）；旧 `FFR-41MR` / `style:FFR-41MR` 仍兼容。
- **工作台字段**：rc.3 的 203 字段基础上，post-rc.3 增加 POI（`poiX/poiY/poiValid`）与离线地形/AGL（`terrainElevation/terrainAgl/agl/aglSource` 等）→ **210 字段 / 9 组**；`mcp-smoke` **41/41 PASS**。
- MCP 插件 `@wthud/dsh-mcp@1.0.0-rc.4`：17 工具（含 `eval_expression`、`render_preview(fixture)`、`get_guide` 203→210 字段）；**已发布到 npm**（`next` → `1.0.0-rc.4`，`latest` 仍为 `1.0.0-rc.2`）；registry tarball SHA-256 与本地/Release 附件 `99A15F08…3D2DE43` 一致；本 Release 仍附 tgz 作离线兜底。

## 6. 兼容性、已知限制

- **不迁移/不改写已有布局**：布局1/布局2/FFR 样式与旧表达式字段保持兼容；rc.3 的字段/工作台/fixture 为增量能力；旧 `FFR-41MR` 名称/`ffr-41mr` viewId/旧 MFD views 可继续工作（新保存为 `FFR-31MR/D` / `ffr-31mr`）。
- **TerrainKit 是可选外挂包**：主包不带地形/转换器/游戏资产；首次必须先在游戏外转换；`arcade_phiphi_crater` 当前转换器不支持（69/70）；地形池/树冠/建筑/桥梁不建模；仅 `air_afghan` 已用真实雷达校准；自动选图依赖指纹学习，未学过的图首局保持 Missing（不乱用图）。
- **`autoConvert` 默认 false**：不在对局中自动转换；如手动开启（高级/开发）缺图时会后台转换，期间 feed valid:false。
- **RALT**：无 `radio_alt_value` 时显示 `RALT --`；地形 AGL 不作为无线电高度计。
- **TerrainKit 转换器许可是 AGPL-3.0**（含 converter 源码/第三方声明/`LICENSE`/`NOTICE` 随包）；Python 运行时及各依赖许可随包；只用于自己拥有的游戏副本；不上传任何数据。
- 无代码签名证书，SmartScreen 可能提示未知发布者；仅从本仓库 Release 下载；当前为预发布版，更新通道不覆盖 stable。
- npm：`@wthud/dsh-mcp@1.0.0-rc.4` **已发布**（`next` 标签；`latest` 保持 rc.2，勿移动）；staged 发布在审批/传播期间可能短暂 E409，现已确认 registry `versions` 含 rc.4、dist-tag `next=1.0.0-rc.4`，下载 tarball SHA-256 与本地一致。

## 7. 验证

- `WtHud.exe selftest`：**922 PASS / 0 FAIL**（rc.3 为 896）。
- `python scripts/mcp-smoke.py`：**41/41 PASS**（17 工具、210 字段/9 组、eval/render/guide、既有回归）。
- 便携包实测：解压 `WtHud-1.0.0-rc.4-portable-win-x64.zip` 到独立目录 → `WtHud.exe selftest` 922 PASS；`WtHud.OfflineMap.exe --help` 正常；`configs\styles\FFR-31MR-D` 存在。
- 样式：`FFR-31MR/D` 预览 `prims=893`（12/12 模块；POI 12°、RALT=760）；`--apply-style FFR-31MR-D` 与旧别名 `FFR-41MR` 均通过；POI 颜色采样（accent 青蓝）与布局1 warn 琥珀对比通过；`ffr31-inline-*` 裁切确认 Mach/RALT 在三角标旁。
- OfflineMap：stub API 验证 `terrain_map=air_falklands` → `source=mfd-menu` valid、`auto` → `learned-signature` valid、缺图 → valid:false 不转换、热键双向同步；真实对局已学 5 张指纹（含 `air_afghan` / `air_vietnam` / `air_southeastern_cliffs` / `air_skyscraper_city` / `avg_karpaty_passage`）。
- TerrainKit：首次 `--yes` 全量转换 69/70（partial）；`--skip`/非交互提醒；带随包 Python 的 kit 独立跑通单图转换 + MFD 安装。
- 安装器、便携包由 `scripts/build-release.ps1 -Version 1.0.0-rc.4` 生成（`dist/release-v1.0.0-rc.4/build-1.0.0-rc.4.log`）；TerrainKit 由 `scripts/build-terrain-kit.ps1 -Version 1.0.0-rc.4` 生成；`SHA256.txt` 与上表一致。
- 发布构建源提交：`60e17d3`（二进制 `ProductVersion=1.0.0-rc.4+60e17d3`）。发布包内 `WtHud.exe` SHA-256 `4176FCAB…87B5B`、`WtHud.Editor.exe` `7066FC8E…901D1`、`mcp\WtHud.Mcp.exe` `AB0A47C8…688DA`、`WtHud.OfflineMap.exe` `FEEC23F5…2E320`。

## 8. 从 rc.3 升级

- 直接覆盖安装或替换便携目录；`data\` 与已有布局/配置保留；旧 `FFR-41MR` 工程/样式名通过别名继续可用，切到新风格后为 `FFR-31MR/D`。
- 如需地形 AGL：解压 `WtHud-1.0.0-rc.4-terrain-kit-win-x64.zip` 放到 `WtHud.exe` 所在目录 → 双击 `first-run.cmd` 完成全量转换（或 `--skip` 稍后）；启动 `WtHud.OfflineMap.exe` + `WtHud.exe`。未转换/未学指纹时 HUD 保持真实雷达或 Missing，不会用错图。
- 只想要原有 HUD：无需 TerrainKit/OfflineMap；主包保持全部原有功能。
