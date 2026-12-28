# terrain-pool / TerrainKit — 首次在地游戏外生成全部地图 + 增量 MFD 选择菜单

> 本工具只做“在本机把游戏地形转成 WtHud 栅格”的编排；**不含游戏数据、不随 WtHud 分发 `.data`**。
> 转换核心是 wrpl-acmi（AGPL-3.0）的 `converter/batch.py`；依赖 NumPy / Pillow / zstandard / pyooz（GPL-3.0-or-later）。
> 许可与第三方声明随转换器环境保留。

## 设计（2026-12-23 定稿）

- **首次启动只做地图转换**：在进入游戏之前由 TerrainKit 明确提醒用户，把**全部缺失地图**转换好。**1.0.2 起默认 `all`：全部 167 张**（空战 70 + 陆战/海战/街机/直升机等 97 张；约 4–5 GB；4096）——陆战/海战对局里也会有飞机，需要同一套地形底图。
  **不在对局中自动开始转换**（`offline-map.json autoConvert` 默认 `false`；首次流程不会开启它）。
- **指纹运行时学**：进入真实对局才记录 `/map_info`+`/map_obj` 指纹；对局结束自动绑定；未知指纹时 `valid:false`（HUD 用真实雷达/Missing，不用错图）。
- **手动一直保留**：Ctrl+Alt+M / `offline-map.json` / `--map`，以及随外挂包分发的**增量 MFD 布局**里的「地形地图」选择菜单。
- **外挂包（TerrainKit）**只带：解析器/转换器运行时、catalog、`terrain_pool.py`、`mfd-terrain.json`、可选 `fingerprint-pack.json`、启动脚本；不带 `.data` / `levels/*.bin`。

## 目录（TerrainKit 包）

```text
terrain-kit/
  first-run.cmd            首次运行：提醒 → 转换全部缺失地图 → 生成/安装 MFD 菜单
  status.cmd               查看已转换地图 / 指纹数 / 最近状态
  terrain_pool.py          转换编排 + 首次向导 + MFD 生成/安装
  terrain-pool.json        本机路径（相对 kit 目录解析；game/python 可改）
  converter/ pyooz/ catalog/   本机转换器/依赖/catalog（不含地形）
  python/                  随包 Python 运行时（约 270 MB；免用户安装 Python）
  mfd-terrain.json         增量 MFD 布局（安装后生成/合并）
  incremental/terrain-impact/  官方增量 HUD 布局（extras-only：地形撞击 Cross unit + 默认变量；按 ID 合并）
  fingerprint-pack.json    可选：随包预置的已学指纹（很小，不含地形；只增不覆盖本地）
  terrain-kit-README.txt   给用户的首次说明
```

本机测试包位于 `wt-hud-test\terrain-kit\`（约 277 MB，已含 Python 运行时）；仓库里 `kit/` 是启动脚本与说明模板。

> **启动 HUD 即自动提供 RA**：首次转换完成（`<data>\terrain\maps` 有完整地图）后，直接启动 `WtHud.exe` 即可；它会自动拉起 `WtHud.OfflineMap.exe` 提供 terrain AGL/RA，无需手动运行地图工具。详见 [OfflineMap 说明](../offline-map/README.md)。

## 首次启动（用户操作）

双击 `first-run.cmd`（等价的 CLI）：

```powershell
python tools\terrain-pool\terrain_pool.py first-run --data <WtHud data> [--config terrain-pool.json] [--yes|--skip] [--ids all|air|...]
```

- 会打印醒目的首次运行提醒：`已转换 X / N，缺 M 张`，说明**对局中不会自动转换**、缺图只提示。
- 游戏路径自动探测（`WT_GAME` / 注册表 Steam App 236390 / Steam libraryfolders / 常见路径）；也可编辑 `terrain-pool.json` 的 `game` 或 `--game`。
- 交互终端按 Enter（或 `--yes`）开始转换全部缺失地图；`--skip` / 输入 `n` 跳过，并在 `<pool>\first-run.json` 记 `skipped`，**下次启动仍会提醒**。
- 转换完成后自动：
  1. 把 `fingerprint-pack.json`（如果随包提供）**只增不覆盖**地合并进 `<terrain>\map-signatures.json`；
  2. 生成 `mfd-terrain.json` 并调用 `WtHud.exe mfdimport` **增量合并**「地形地图」页（自动备份 `backup-mfd-*`）；初始化 `hud-variables.json` 的 `terrain_map=auto`、`terrain_impact_*` 与 `offline_map_hotkey`（默认取当前 `offline-map.json.hotkey`，缺省 `Ctrl+Alt+M`；已有值不覆盖）。
- 转换可续跑：再双击 `first-run.cmd` 或 `--yes` 会跳过已完成的图。`first-run.json` 记录 `status=done|skipped|prompted|running|failed` 与计数。
- 若 `WtHud.exe` 不在数据目录旁，`mfd` 会提示手动导入：`WtHud.exe mfdimport <mfd-terrain.json> <data>`（或编辑器「导入 MFD…」）。

## 增量 MFD 菜单（随外挂包）

`mfd-terrain.json` 是标准 `HudPageDocument`（官方根 ID，只追加，不改官方页）：

- 顶层页「**地形地图**」：
  - **选择地图**（Submenu）→ 二级子页「**选择地图**」：`自动识别（按已学指纹）` + 每张已转换地图一行（按钮列表；超过 10 行自动分页）；
  - **当前选择**（只读）：显示 `terrain_map`（`auto` 或手选图）；
  - **恢复自动识别**（Action）。
  - **地形撞击告警**（Toggle，`terrain_impact_enabled`，默认开）；**预测提前量 n**（Number，`terrain_impact_lead_s`，默认 5 s，2–20；实际阈值按 TAS 动态加大：>600 km/h 每 100 km/h +0.35 s，n=5 时 900→6.05 s、1200→7.1 s）；**安全余量 Δ**（Number，`terrain_impact_clearance_m`，默认 50 m，0–300）。三行由 `MfdUserBindingFactory` 的 Toggle/Number 绑定直接写 `hud-variables.json`，HUD 与 OfflineMap 读取同一份变量；详见 `docs/terrain-impact-warning.md`。
- `mfd --install` / `first-run` 在 `mfdimport` 成功后**默认一并**执行 `WtHud.exe overlayimport incremental\terrain-impact <data>`：把官方增量 HUD 布局（大 Cross、X 形无圆环、屏幕正中、warning-flash 快速闪烁，仅 `alert_terrain_impact` 为真时显示；**独立于 PULL UP**）按 `units[].id` 合并进 `hud-units.json`，只补变量默认值，不动当前布局/模块。`--no-overlay` 可跳过；手工：`WtHud.exe overlayimport "<kit>\incremental\terrain-impact" "<data>"`。规则见 `configs/incremental/README.md`。
- **离线地图快捷键**（KeyBinding，`offline_map_hotkey`，默认 `Ctrl+Alt+M`）：新增在「地形地图」页末尾；点它进入捕获页，可按键盘/鼠标键、保存、清空（清空 = 禁用热键）或 RESET 回默认；写入 `hud-variables.json`。`OfflineMap` 每轮读取并在变化时重建监听（无需重启）；变量存在时优先于 `offline-map.json.hotkey`；变量为空/none/off = 禁用。
- 选择动作写 `hud-variables.json` 的 `terrain_map`（text）；`OfflineMap` 每 250ms 读取它：
  - `auto` → 按已学指纹自动识别；
  - 显式 id → 手动覆盖（`source=mfd-menu`），并立即把当前指纹记住；缺图只报 `not cached`（**不会**在游戏里自动转换）；
  - `--map` / `WTHUD_TERRAIN_MAP` 仍固定当前进程，优先于一切。
- Ctrl+Alt+M 热键会同时写 `offline-map.json` 与 `hud-variables.json`，MFD 菜单与热键保持同步。
- 安装/刷新菜单：

```powershell
python tools\terrain-pool\terrain_pool.py mfd --data <data> --pool <terrain> --install
# 或分步：先写 mfd-terrain.json，再 WtHud.exe mfdimport mfd-terrain.json <data>
```

  转换完成/新增地图后重新执行 `mfd --install` 即可刷新 choices（备份由 WtHud 自动做）。

**实现备注**：MFD 增量合并原先只合并 `controls/pages/items`；本次已扩展 `MfdDocumentService.BuildMerged` 追加合并 `bindings/actions/remarks`（不覆盖当前已有 key），因此菜单的 Action/ReadOnly 行才能生效。该文档不依赖新 bus 控件。

## 转换环境准备（开发/打包）

1. 取 wrpl-acmi `tools/terrain/converter/` + `catalog.json` + `local-config/`；
2. Python 3.12+ 装 NumPy、Pillow、zstandard；pyooz（GPL）放单独目录；
3. 路径写进 `terrain-pool.json`（相对路径按该 config 所在目录解析，也可命令行 `--game --python --converter-dir --catalog --local-config --pyooz`）；`terrain-pool.example.json` 是模板。

`terrain_pool.py` 会从本机 `aces.vromfs.bin` 提取 `levels/<id>.blkx`、把 catalog 源路径改成本机路径、调 `batch.py --output <pool> --ids ... --resolution 4096 --resume`，最后写 `<pool>\pool.json` 索引。

## 命令

```powershell
python terrain_pool.py first-run --data <data> --config terrain-pool.json   # 首次向导/全量转换/装 MFD
python terrain_pool.py first-run --skip                                     # 跳过但记录，下次仍提醒
python terrain_pool.py mfd --data <data> --pool <terrain> [--install]       # 按当前池生成/安装菜单
python terrain_pool.py status --data <data> --pool <terrain> [--write-index]
python terrain_pool.py detect                       # 仅核对 temp replay 头（=刚结束的上一局，不是实时；学习用）
python terrain_pool.py convert --ids all|air|id1,id2 --data <data>
```

`--ids` 接受 `all`（全部 167 张，含陆战/海战/街机/直升机）/ `air`（仅 70 张空战族）或逗号/空格分隔的 id；`--resolution 2048` 可把单图 32 MiB 降到 8 MiB（精度下降）。
`first-run` 默认 `all`；超过 128 张时 level-config 提取会自动分块（1.0.2 修复）。
**不要把 `terrain\maps\*.data` 或 `levels/*.bin` 提交进仓库或发给别人。**

## 指纹与精度

- 指纹 = `/map_info`（bounds/grid/grid_zero/steps/map_generation/hud_type）+ `/map_obj`（机场跑道 + 轰炸点布局）→ `terrain\map-signatures.json`。
- 自动选图**不再使用** `%TEMP%\__temp<aces pid>.wrpl` 当头（它到对局结束才变成刚打完的地图，旧实现导致每局错用上一张图）；它现在只在对局结束时给刚结束的局打标签用。
- 首次遇到新图：缺失 → `valid:false`（不冒错图）；**在 MFD 菜单/热键手选当前图**立刻生效并记住；或不手动，打完这一局结束后自动学会，下一局同图自动。
- 目前只有 `air_afghan` 用 213 帧真实 `radio_altitude` 验证过（残差均值≈0 m、std≈1.8 m）；其余图沿用同一坐标公式，尚未逐张校准；建议先用带雷达高度的机型核对再依赖低空告警。地形 AGL 不含树冠/建筑/桥梁。
- `fingerprint-pack.json` 只含 4 张已学图的指纹（air_afghan / air_vietnam / air_southeastern_cliffs / air_skyscraper_city），不含地形/原始游戏资产；只增不覆盖本地学习。

## 当前测试机

- **1.0.2 全量转换实测**：catalog `exists` **167 张** → 成功 **165 张**（4096，池 **4.73 GiB**）；失败 2 张：`arcade_phiphi_crater`（旧已知 `render_mesh fallback failed: LandMesh texIndicesOfs is 0`）与 `water`（测试图，同 render_mesh fallback）。`first-run` 对部分失败仍会安装 MFD 菜单（165 个地图选项）并列出失败 id；`avg_northern_india`（陆战/海战图）实测 17.9s/32 MiB 成功，`avn_africa_gulf` 0.4s/8 MiB 成功。本机 MFD「地形地图」页已重建为 165 张。 `status=partial, failedIds=["arcade_phiphi_crater"]`，菜单含 69 张图（7 页）。
- `wt-hud-test\terrain-kit\` 是 Assembly 出来的本机外挂包：转换器 + pyooz + catalog + 自带 Python 运行时 + 启动脚本 + `mfd-terrain.json` + `fingerprint-pack.json`（不含 `.data`）。
