# WtHud.OfflineMap — 可选“离线地图模块”（地形 AGL 供給）

> **1.0.2 性能优化**：HUD 懒启动（首次拿到对局自身位置时才拉起本程序，大厅/机库不常驻）；`--idle-interval`（默认 1000ms）在 `/state.valid=false` 时只请求 `/state` 并保留战后签名学习，跳过 `/indicators`、`/map_obj`、`/map_info`；对局内仍按 `--interval`（默认 250ms）提供 AGL/impact；`TerrainPool.Refresh()` 改为 5 秒一次（转换完成立即刷新）。

> **可选模块**：本目录不在 `WtHud.sln` 内；`WtHud.OfflineMap.exe` 可执行文件自 rc.4 起随主包内置，但地形数据/TerrainKit 仍单独分发。
> 本体不读游戏地形文件、不带转换器、不带地形数据；没有缓存地形时 WtHud 行为与之前完全一致。
>
> **自动启动（post-rc.4，已实装）**：只要 `<data>\terrain\maps\<id>\` 里至少有一张完整地图（`metadata.json` + 栅格 `.data`），启动 `WtHud.exe` 会自动拉起同目录的 `WtHud.OfflineMap.exe`（`--data <data> --log <data>\offline-map.log --parent-pid <HUD pid>`），无需手动启动；日志里会写 `offline-map auto-start: launched companion ...` 与 `(auto-started by WtHud pid N)`。
> - 没有缓存地图：不启动（日志 `no cached terrain maps`）；找不到 companion exe：只写 WARN。
> - 已有手动运行的 companion：复用、不重复启动；HUD 退出时只停 **自己拉起** 的子进程，手动实例保持不动；`--parent-pid` 还会在 HUD 异常退出后让子进程自停。
> - 调试开关：`WtHud.exe overlay ... --no-offlinemap` 或 `WTHUD_NO_OFFLINEMAP=1` 关闭自动启动；`WTHUD_OFFLINEMAP_EXE` 可指定 exe 路径；`WTHUD_OFFLINEMAP_FORCE=1` 跳过“已有实例”检查（仅诊断/多数据目录测试）。
> - `--parent-pid <pid>` 是 OfflineMap 的新参数（手动运行通常不需要）。

## 作用

很多机型在 8111 `/indicators` 里没有 `radio_altitude`（例如 F-16C）。本模块独立运行：

1. 读取本机 8111（`/state`、`/indicators`、`/map_obj.json`）拿到自机 `x/y`、`H`、机型；
2. 用本地转换好的地形高程栅格做双线性采样，算 `terrainElevation`、`terrainAgl = H − terrainElevation`；
3. 每 250 ms 原子写入 `<WtHud data>\agl-feed.json`（camelCase，带 `updatedUtc` 时间戳）；
4. WtHud 主程序（`AglFeedReader`，2 秒新鲜度）读取 feed；主程序每帧由 `EffectiveAglResolver` 解析单一 `EffectiveAglM` + `AglSource`：真实雷达（换算为米）优先 → 消失后保持最后雷达值 **400 ms** → 地形 AGL → Missing。告警（PULL UP / SINK RATE）、雷达高度带、`radio_alt_value`、AOA 地面判断都读这一个变量。

**只补 AGL 数值**：不修改任何布局；不自动操纵飞机；不是地形跟踪自驾仪。

## 地形撞击预测（`impact`，2026-12-26）

同一伴侣进程还负责**沿当前飞行矢量**做地形撞击预测（不提供规避方向）：

- 输入：`/state` 的 `H`、`TAS`（缺失回退 IAS）、`Vy`，`/indicators` 的 `compass`，`/map_obj.json` 自机 `x/y`；地形栅格与 `metadata.json` 的 `catalog.map_coord0/map_coord1` 世界范围。
- `v_h = sqrt(max(0,(TAS/3.6)^2 − Vy^2))`；航向 0=北、90=东 → `x += sin(ψ)·v_h·t/spanX`、`y −= cos(ψ)·v_h·t/spanY`；`H(t)=H+Vy·t`；每 0.25 s 采一次 `TerrainStore.Sample`，最多 20 s → 预测 AGL 曲线 `aglM[81]`。
- 写进 `agl-feed.json` 的 `impact: {valid, method:"straight-vector", dtS:0.25, horizonS, trackDeg, groundSpeedMs, tasKmh, truncated, aglM:[...], error}`（`tasKmh` 供 HUD 做速度动态提前量：>600 km/h 每 100 km/h +0.35 s）；仅当地图识别/采样合法时 `valid:true`，出界截断、地形越界/输入缺失 → invalid，HUD 不告警。
- 主 HUD 用 `hud-variables.json` 的 `terrain_impact_enabled / terrain_impact_lead_s（默认 5 s，2–20）/ terrain_impact_clearance_m（默认 50 m）` 判 TTI 并驱动布局1 的官方增量大 Cross 告警；详见 `docs/terrain-impact-warning.md`。
- 自检：`WtHud.OfflineMap.exe --impact-selftest`（合成平地/山脊/爬升/航向/缺输入/截断/JSON；不读真实地图）。
- 限制：严格直线外推当前矢量（转弯/拉杆不预测）；仅地形表面（不含树冠/建筑/桥梁）；栅格约 32 m/格；垂直基准目前只 `air_afghan` 经无线电高度验证，其余图需逐图校准；不替代 PULL UP/SINK RATE（HUD 独立告警）。

## 地图池（A）+ 自动选图 + 按需转换（B）+ 手动兜底（D）

`<terrain>\maps\<id>\<id>.data + metadata.json` 可以放任意多张图（4096 单图 32 MiB，2048 8 MiB）。

- **自动选图（2026-12-22 修正）**：**不能**从 `%TEMP%\__temp<aces pid>.wrpl` 选当前图！实测该文件虽在开局创建，
  但头部 `levels/<map>.bin` 到**对局结束**才变成刚打完那张图的 id；直接使用会让**每一个对局都错用上一局的地图**
  （表现为所有图雷达高度都不对）。现在自动选图用**学习到的 `/map_info.json` + `/map_obj.json` 指纹**
  （地图 bounds/grid/grid_zero/steps/map_generation/hud_type + 机场跑道/轰炸点布局，存
  `<terrain>\map-signatures.json`）；临时回放**只**用于在对局结束时给刚打完的对局打标签并学习指纹。
  换图时自动重新加载栅格；未知指纹时 feed 写 `valid:false`（不会拿上一张图乱算）。
- **多套指纹 / 多模式布局（2026-12-25 v2）**：`map-signatures.json` 升级为 `version:2` 的 `entries` 列表：**每个条目 = 一组（info + 机场/轰炸点布局 + 跑道布局）→ mapId**；**同一 mapId 可有多条**（不同模式/任务的机场布局、轰炸点、甚至 map_info 都可能不同；当前 `air_vietnam`、`air_south_eastern_city` 等已存在多布局）。旧 v1 扁平表自动迁移为单字段条目；`signatures/airfields/runways/ambiguous` 仍由 entries 派生写出，兼容旧读取者。
- **查找规则（严格）**：① 完整机场+轰炸点布局 → 命中条目（多图同布局时用 info 消歧；仍多图→null）；② 跑道-only 布局（任务间轰炸点变化）→ 同上；③ **map_obj 完全没有任何机场/轰炸点布局时**才用 info（仅当不 ambiguous 且所有相关条目指向同一张图）；④ **只要有布局但没见过这个布局 → 直接 unknown**（绝不因 info 相同去猜别的图/别的模式）。实测当前对局出现 `air_south_eastern_city` 的新模式布局（6 个跑道位置偏移）：旧逻辑 info=gen14 会错选 `air_southeastern_cliffs` → AGL −210 m；现在 unknown，等本局结束按回放标签学习新条目，下一局同模式自动命中；不会给负值。共享 `131144.1`（spain/air_afghan/air_vietnam）由跑道布局决定，不再被 info 误导。
- **对局结束学习**：`Bind(info, af, mapId)`：同组合已存在→同图则 hits+1 / 异图则纠正；同图旧单字段条目→升级为完整 pair；否则**追加新条目**（同图多模式）；`Invalidate` 只删当前指纹对应那一/几条，同图其他模式指纹保留；`--list` 的 learned 统计的是不同地图数（`entries` 才是指纹套数）。
- **非法数值自动重新判定（2026-12-25）**：采样必须通过：x/y 在 [0,1]±0.02、高度/地形有限且在合理范围、地形在栅格 `minimum_m..maximum_m` ±250 m、**`terrainAgl >= 0`**、AGL ≤ 50000 m。违规时 feed 写 `valid:false`（绝不把负 AGL 给 HUD / 不触发 PULL UP），自动清除该指纹指向的嫌疑地图绑定，下一轮从实时指纹重新判定（可能尝试其它候选；仍未知则等对局结束回放重新学习或手动选图）；手动选图违规只报 invalid、不自动改选。HUD 端 `AglFeedReader` 拒收负/越界 AGL；`EffectiveAglResolver` 拒收负/越界 radio/terrain；`EffectiveRadioAltM` / `PullUpShouldAlert` 同样不放行负值。
- **首次遇到一张新图**：指纹还没学过 → feed `valid:false`（HUD 用真实雷达或 Missing，不给错值）；
  - 想立刻有地形 AGL：用随外挂包分发的 **增量 MFD「地形地图 → 选择地图」** 选当前图，或 **Ctrl+Alt+M** 循环到当前图（或改 `offline-map.json` 的 `map`）；选择会立即绑定到当前指纹并写盘；
  - 不手动也可以：打完这一局后，临时回放头变成刚结束的真实地图 id，自动把该指纹绑定到它；**下一局同一张图就自动识别**。
  - `terrain-status.json` 记录 `source=unknown / manual / learned-signature`、`infoSignature`、当前 `mapId`，`--list` 可查看已学指纹数。
- **A 本地池**：用 `tools/terrain-pool/terrain_pool.py` 批量转换并放进 `<data>\terrain\maps`；
  20 张 `air_*` 约 640 MiB（4096；`air_africa_desert` 原生 2048）。`--list` 可查池与当前识别图。
- **首次转换（不是游戏内按需）**：TerrainKit 的 `first-run.cmd` 在**进入游戏之前**提醒并转换全部缺失地图（默认全部 70 张 `is_air && exists`，4096，约 2.2 GB），并生成/安装增量 MFD 菜单。
  `offline-map.json` 的 `autoConvert` 默认 **false**，首次流程不会开启；对局中缺图只报 `not cached`（HUD 用真实雷达/Missing），**不会在游戏里自动开始转换**。
  （`autoConvert/converter/converterArgs` 字段仍保留给高级/开发用途；正式流程不使用。）转换器与 `.data` **不随本体分发**。
- **D 手动兜底**：
  - **增量 MFD「地形地图 → 选择地图」**：`自动识别（按已学指纹）` + 已转换地图列表；选择写入 `hud-variables.json` 的 `terrain_map`；`OfflineMap` 在变量存在时以它为准（`source=mfd-menu`）。恢复自动识别 = `auto`。
  - `data\offline-map.json` 的 `"map"`：`"auto"` 或显式 id；仅在 MFD `terrain_map` 变量不存在时作为兜底；运行中改文件即时生效；
  - 游戏内 **Ctrl+Alt+M**（可在增量 MFD「地形地图 → 离线地图快捷键」改键/清空，默认 `Ctrl+Alt+M`）：`auto → 缓存图（按 id 排序）→ auto` 循环，同时写 `offline-map.json` 与 `hud-variables.json`，与 MFD 菜单同步；有效热键优先级：MFD 变量 `offline_map_hotkey`（存在即权威；空/`none`/`off` = 禁用）→ `offline-map.json.hotkey`（变量不存在时兜底）；每轮重新读取，热键变化会实时重建 `HotkeyWatcher`；
  - `--map <id|auto>` / 环境变量 `WTHUD_TERRAIN_MAP` 固定本进程地图（最高优先级，忽略菜单/配置/热键）；
  - 选中的显式图会**记住**为该指纹的映射；切回 `auto` 会清除当前指纹的手动弹绑定（重新学习）。
- 换图/未缓存/转换中/8111 不在对局时，`agl-feed.json` 都是 `valid:false` → WtHud 的 `AglFeedReader`
  忽略它，`EffectiveAglM` 退回真实 `radioAlt` 或 Missing；不会产生基于错图的告警。

`data\offline-map.json` 完整字段：

```json
{
  "map": "auto",
  "autoConvert": false,
  "converter": "C:\\...\\python.exe",
  "converterArgs": "\"D:\\...\\wt-hud\\tools\\terrain-pool\\terrain_pool.py\" convert --ids {map} --pool \"{pool}\" --data \"{data}\"",
  "converterTimeoutSec": 300,
  "hotkey": "Ctrl+Alt+M"
}
```

`{map} {pool} {terrain} {data} {game}` 会被替换；`hotkey` 支持 Ctrl/Alt/Shift/Win + A-Z/0-9/F1-F12、方向键、PgUp/PgDn、Space/Tab/Enter/Esc、OEM 符号、NUM0-9 与 MOUSE1-5（鼠标键与 HUD 捕获页一致）；空/`none`/`off` 关闭。MFD 写入的 `offline_map_hotkey` 变量存在时优先于本字段。
`--no-convert` / `--no-hotkey` 可临时关闭。旧配置只有 `{"map":"air_afghan"}` 仍兼容（=手动固定）。
**当前验证水平**：指纹学习/首次未知→invalid、手动选图绑定→valid、`auto` 走 learned-signature、模拟对局结束学指纹均已在
隔离 stub API + 临时地形池上实测；**真实对局的每张图仍需你首次跑一遍以学习指纹**（之前 6 张图的旧指纹数据库
没有记录，需重新学）。精度仍只有 `air_afghan` 用真实 `radio_altitude` 验证过；其余图沿用同一坐标公式
（等指纹修正后请再用真实对局/带雷达高度机型核对）。

## 已验证（air_afghan，2026-12-22）

- 栅格：air_afghan 4096×4096 int16 米，32 MB；`sample_bounds=[-65536,-65536,65504,65504]`；高程 1378–5364 m，`water_level=1505`；
- 映射：`col = x·W − 0.5`，`row = y·H − 0.5`，无翻转；**高度基准偏移为 0**；
- `mig_23ml`（有真实 `radio_altitude`）213 帧（含俯冲到 ~667 m AGL）对比：`H − radio_altitude` 与双线性地形高程差 **均值 ≈ 0 m（+0.21 / −0.15 m），标准差 ≈ 1.8 m，最大 ~10–12 m**；
- `f_16c_block_52_aesa`（无 `radio_altitude`）：模块实时给出 `terrainAgl`（实测 2–12 m 低空/着陆段），WtHud `AglFeedReader` 读取最新 feed 正常。

> 精度是在 air_afghan 的实测路径上的统计；其他地图需按同一方法校准坐标/基准。地形 AGL 只含地形表面，**不含树冠、建筑、桥梁等**，是估算而非雷达高度计。

## 地形缓存从哪来（不随模块/本体分发）

地形数据来自本机游戏文件，**不可随 WtHud 或本模块分发**。使用 wrpl-acmi（AGPL-3.0）的地形转换器在本机转换：

- 上游 fork：`https://github.com/A-common-Chinese/wrpl-acmi`（`dev`，`tools/terrain/converter/`）；
- 直接用其 `wrpl-terrain-installer.exe -game <War Thunder> -convert-only -cache <dir>`（会转换 71 张图，耗时/占空间）；
- 或只在开发机单图/子集转换（本次 spike 做法）：用 fork `converter` 的 `extract_level_configs` / `build_catalog` + `batch.py --ids air_afghan`，本机 `levels/air_afghan.bin` + `aces.vromfs.bin`；Python 依赖 NumPy/Pillow/zstandard 及 `pyooz`（GPL-3.0-or-later）。转换 air_afghan 约 0.9 秒。
- **推荐用 `tools/terrain-pool/terrain_pool.py`**（见其 README）：`convert --ids air` 把 20 张 `air_*` 批量转进 `<data>\terrain`；缺图时 OfflineMap 可按需调用同命令。转换环境/依赖仍只在本机，不进发布包。
- 把转换输出放到 **`<WtHud data>\terrain\`**（结构 `terrain/maps/<id>/<id>.data`、`metadata.json`），或 `--terrain` / `WTHUD_TERRAIN_DIR` 指向它。
- 转换器/依赖许可：wrpl-acmi 为 AGPL-3.0；pyooz 为 GPL-3.0-or-later；NumPy BSD-3、zstandard BSD-3、Pillow HPND。分发模块时请附对应声明；**不要把 `.data` 或游戏 `levels/*.bin` 打进发布包**。

## 运行

```powershell
# 独立运行（默认 auto：按学习到的 /map_info+/map_obj 指纹识别；未知时按 Ctrl+Alt+M 选图并记住）
.\WtHud.OfflineMap.exe --data "D:\...\wt-hud-test\data" --terrain "D:\...\wt-hud-test\data\terrain" --verbose

# 查看地图池 + 已学指纹数 + 上一局结束地图/最近 status（不需要 8111）
.\WtHud.OfflineMap.exe --data "D:\...\wt-hud-test\data" --list

# 手动固定地图（D；也可 --map auto 强制自动）
.\WtHud.OfflineMap.exe --data "D:\...\wt-hud-test\data" --map air_ladoga

# 关闭按需转换 / 关闭 Ctrl+Alt+M 热键
.\WtHud.OfflineMap.exe --data "D:\...\wt-hud-test\data" --no-convert --no-hotkey

# 单次探测/诊断（写一次 feed，打印 sample；不在对局返回 exit 2）
.\WtHud.OfflineMap.exe --once

# 其它参数
# --feed <agl-feed.json>   输出 feed（默认 <data>\agl-feed.json；env WTHUD_AGL_FEED）
# --api http://127.0.0.1:8111
# --interval 250           轮询毫秒
# --log <file>             追加日志
# 配置 data\offline-map.json: {"map":"auto"} + autoConvert/converter/converterArgs/hotkey（见上）
```

WtHud 端（主程序）会自动读取 `<data>\agl-feed.json`（或 `WTHUD_AGL_FEED`）；无需参数。未运行模块 / feed 超过 2 秒未更新 / `valid:false` → 所有地形字段 Missing，`agl` 退回真实 `radioAlt` 或 Missing。

## Feed 格式（`agl-feed.json`）

```json
{"schema":1,"valid":true,"updatedUtc":"2026-12-22T12:00:17.0182777Z","mapId":"air_afghan","aircraft":"f_16c_block_52_aesa","source":"terrain","x":0.466594,"y":0.753252,"heightM":1540,"terrainElevationM":1537.9,"terrainAglM":2.1,"radioAltM":null,"error":null}
```

无效/等待对局时写 `valid:false`。使用原子替换（`.tmp` → rename）。

## WtHud 本体侧的字段/行为

- 字段（工作台“地图、POI 与地形”组）：`terrainElevation`、`terrainAgl`、`agl`、`aglSource`（`radio`/`terrain`）；
- **单一生效变量**：`TelemetrySnapshot.EffectiveAglM` + `AglSource`，由 `EffectiveAglResolver` 每帧解析（`raw radio` → 400 ms hold → `terrainAgl` → Missing）；换机型/无效帧重置 hold；
- PULL UP 读取 `EffectiveAglM`，真实雷达与地形 AGL **同阈值**（`<1500 m`、`Vy < -10`、TTI 判定不变）；
- SINK RATE 改为**下降率超过阈值即告警**（不再要求 `AltM < 500`），不依赖 AGL，机型覆盖仍生效；
- 雷达高度带（`TapeRadarAltitude`）、`radio_alt_value`、AOA 地面判断、记录 `Ralt` 统一读有效 AGL；
- `radioAlt`/`radioAltM`/`radio_altitude` 原始值保持原义，不冒充雷达值；`agl` 已是米（真实雷达按 `radarAltUnit` 换算）；
- 没有 feed、也没有真实雷达时 `agl` Missing，告警按无数据走；有真实雷达时与改动前一致。

## 构建（可选模块单独发布）

```powershell
dotnet publish tools\offline-map\WtHud.OfflineMap.csproj -c Release -r win-x64 --self-contained true -o dist\offline-map\WtHud.OfflineMap
```

本目录不是 `WtHud.sln` 的成员；`scripts\build-release.ps1` 不会自动打包它（由下一版的可选模块发布步骤单独 zip，与本体包并列）。
- **离线地图快捷键进增量 MFD（1.0.0）**：地形 MFD「地形地图」页 `离线地图快捷键` 行（KeyBinding，写 `hud-variables.json.offline_map_hotkey`）；默认 `Ctrl+Alt+M`；清空=禁用；运行中改键实时生效（日志 `manual map override hotkey: ... from hud-variables.json offline_map_hotkey`）。`--no-hotkey` / `--map` 仍最高优先级。
- **手动选择保护（2026-12-26）**：若当前 live 布局已属于另一张已学地图，手动 `terrain_map` / `offline-map.json map` 选择**不会被记住**（日志 `manual map 'X' NOT remembered: current layout matches learned map 'Y'`），避免旧手动覆盖留在另一张图时把新图指纹污染到旧 map（曾导致切图后 auto 误选 air_afghan）；请选 `air_grand_canyon` 或恢复自动识别。布局未知时仍允许手动教学新图/新模式。
- **低空噪声保护（2026-12-26）**：`ValidateSample` 对 `-30 m` 以内的负 AGL 容差（仅明显错图才拒绝），写入 feed 时 AGL clamp 到 ≥0；自动重评只在同一 map **连续 3 次 INVALID 且 ≥0.5 s** 时才清除绑定（单次只记 `suspect sample n/3`），避免跑道/低空 -0.1 m 的栅格噪声误删合法指纹。
