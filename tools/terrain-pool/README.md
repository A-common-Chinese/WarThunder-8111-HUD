# terrain-pool — 本地地形池管理 / 按需转换（OfflineMap 可选辅助）

> 本工具只做“在本机把游戏地形转成 WtHud 栅格”的编排；**不含游戏数据、不随 WtHud 分发 `.data`**。
> 转换核心是 wrpl-acmi（AGPL-3.0）的 `converter/batch.py`（及其 `game_configs.py`、`catalog.py`、`catalog.json`）；
> 依赖 NumPy / Pillow / zstandard 与 pyooz（GPL-3.0-or-later）。许可与第三方声明随转换器环境保留。

## 用途

`WtHud.OfflineMap` 现在支持**多图池**：

```
<WtHud data>\terrain\maps\<mapId>\<mapId>.data + metadata.json
```

本脚本负责：

- `status`：列出池内地图、分辨率、体积、高程范围、当前 8111/对局检测到的地图；
- `convert --ids ...`：从**本机** War Thunder + wrpl-acmi 转换器，按 id 转换（`--resume` 可续跑）；
  也可被 `OfflineMap` 在自动识别到未缓存地图时作为 **B 按需转换** 命令调用；
- `detect`：读取 `%TEMP%\__temp<aces pid>.wrpl` 头的 `levels/<id>.bin`。**注意：这是上一局打完后的地图（对局结束才更新），不是当前对局**；只用于核对/学习，OfflineMap 现在用 `/map_info`+`/map_obj` 指纹自动识别（见 offline-map README）。

## 一次性准备转换环境（仅本机）

1. 取 wrpl-acmi 的 `tools/terrain/converter/`（含 `batch.py`、`game_configs.py`、`catalog.py`）与
   `AtlasReferences.json` / 生成的 `catalog.json`、`local-config/`（首次由脚本从本机 `aces.vromfs.bin` 提取）；
2. Python 3.12+ 环境装 NumPy、Pillow、zstandard；pyooz（GPL）可放在单独目录（本机示例：`pyooz/`）；
3. 把路径写进 `<WtHud data>\terrain-pool.json`（参考 `terrain-pool.example.json`），或命令行传
   `--converter-dir --catalog --local-config --pyooz --python --game`。

脚本会：
- 用 `game_configs.extract_level_configs` 从本机 `aces.vromfs.bin` 提取所请求地图的 `levels/<id>.blkx`
  （已有 config 保留；`local_config` 里若有别的图也会保留）；
- 把 catalog 的 `source_path`/`config_path` 改写成当前机器路径，生成 `<pool>\.terrain-pool-catalog.json` 工作副本；
- 调 `batch.py --output <pool> --catalog <workcat> --ids ... --resolution 4096 --resume`；
- 结束后写 `<pool>\pool.json` 索引（不参与采样，仅状态/核对）。

**不要把 `terrain\maps\*.data` 或 `levels/*.bin` 提交进仓库或发给别人。**

## 用法

```powershell
# 列表（默认 data 目录来自 WTHUD_DATA_DIR / %LocalAppData%\WtHud）
python tools\terrain-pool\terrain_pool.py status --data D:\...\wt-hud-test\data --write-index

# 转换 20 张现代空战图（air_*）；脚本会筛选 catalog 中 is_air && exists
python tools\terrain-pool\terrain_pool.py convert --ids air --data D:\...\wt-hud-test\data

# 转换全部 70 张空中图（约 2.2 GB，耗时更长）
python tools\terrain-pool\terrain_pool.py convert --ids all --data D:\...\wt-hud-test\data

# 只转一张（缺图/新图时；也可由 OfflineMap 自动调用）
python tools\terrain-pool\terrain_pool.py convert --ids air_ladoga --data D:\...\wt-hud-test\data

# 单独确认当前战斗地图
python tools\terrain-pool\terrain_pool.py detect
```

`--ids` 接受 `all` / `air`（20 张 `air_*`）或逗号/空格分隔的 id。`--resolution 2048` 可以把单图
从 32 MiB 降到 8 MiB（精度下降，低空告警需重新评估）。

## B 按需转换怎么接

在 `<WtHud data>\offline-map.json` 写（本机数据目录的配置示例）：

```json
{
  "map": "auto",
  "autoConvert": true,
  "converter": "C:\\Users\\you\\AppData\\Local\\Programs\\Python\\Python313\\python.exe",
  "converterArgs": "\"D:\\...\\wt-hud\\tools\\terrain-pool\\terrain_pool.py\" convert --ids {map} --pool \"{pool}\" --data \"{data}\"",
  "converterTimeoutSec": 300,
  "hotkey": "Ctrl+Alt+M"
}
```

`OfflineMap` 通过已学习的指纹识别到当前地图（如 `air_ladoga`）但池里没有时，会在后台运行该命令，期间
`agl-feed.json` 写 `valid:false`（WtHud 退回真实雷达或 Missing，不会拿错图）；转换完成后自动
加载新图并恢复 `valid:true`。脚本里的 `--data` 用来找 `terrain-pool.json`；不配转换器则只报
“not cached”，需要手动 `convert`。

## D 手动兜底

- `offline-map.json` 的 `"map"` 改成 `"auto"` 或某个已缓存 id；运行中改文件即时生效（不用重启）。
- 游戏内按 **Ctrl+Alt+M**：`auto → 缓存地图（按 id 排序）→ auto` 循环，并把选择写回 `offline-map.json`。
- 命令行 `--map <id|auto>` 或环境变量 `WTHUD_TERRAIN_MAP` 会**固定**该进程的地图（忽略配置/热键）。

## 精度与验证

- 目前 **air_afghan** 已用 213 帧 `H − radio_altitude` 对比验证（残差均值≈0 m、std≈1.8 m、max≈10–12 m）；
- 其余地图目前只验证“转换/加载/采样正常”；**尚未逐张用真实雷达高度校准基准/翻转**（之前的 6 局曾因
  temp replay 晚一局导致用错地图，已改为 `/map_info`+`/map_obj` 指纹学习；首次新图需手动选一次或打完一局自动学）；
  建议先用有 `radio_altitude` 的机型飞一张图跑对比，再依赖地形 AGL 的告警；
- 地形 AGL 是地形表面估算，不含树冠/建筑/桥梁；不要当无线电高度计。

## 当前测试机池（2026-12-22）

20 张 `air_*` 已转换（air_afghan / air_africa_desert / air_archipelago / air_denmark /
air_equatorial_island / air_falklands / air_grand_canyon / air_israel / air_kamchatka / air_ladoga /
air_mysterious_valley / air_normandy / air_northern_islands / air_pyrenees / air_race_phiphi_islands /
air_skyscraper_city / air_smolensk / air_south_eastern_city / air_southeastern_cliffs / air_vietnam）
+ `arcade_alps`，共 21 张、约 648 MiB；其余地图（`arcade_*` / 历史图）走 B 按需转换。
