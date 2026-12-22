# WtHud.OfflineMap — 可选“离线地图模块”（地形 AGL 供給）

> **可选模块，不是 WtHud 本体的一部分**：本目录不在 `WtHud.sln` 内，不随 WtHud 主包构建/发布；单独打包分发（类似 tools 包）。  
> 本体不读游戏地形文件、不带转换器、不带地形数据；没有本模块时 WtHud 行为与之前完全一致。

## 作用

很多机型在 8111 `/indicators` 里没有 `radio_altitude`（例如 F-16C）。本模块独立运行：

1. 读取本机 8111（`/state`、`/indicators`、`/map_obj.json`）拿到自机 `x/y`、`H`、机型；
2. 用本地转换好的地形高程栅格做双线性采样，算 `terrainElevation`、`terrainAgl = H − terrainElevation`；
3. 每 250 ms 原子写入 `<WtHud data>\agl-feed.json`（camelCase，带 `updatedUtc` 时间戳）；
4. WtHud 主程序（`AglFeedReader`，2 秒新鲜度）读取 feed；主程序每帧由 `EffectiveAglResolver` 解析单一 `EffectiveAglM` + `AglSource`：真实雷达（换算为米）优先 → 消失后保持最后雷达值 **400 ms** → 地形 AGL → Missing。告警（PULL UP / SINK RATE）、雷达高度带、`radio_alt_value`、AOA 地面判断都读这一个变量。

**只补 AGL 数值**：不修改任何布局；不自动操纵飞机；不是地形跟踪自驾仪。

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
- 或只在开发机单图转换（本次 spike 做法）：用 fork `converter` 的 `extract_level_configs` / `build_catalog` + `batch.py --ids air_afghan`，本机 `levels/air_afghan.bin` + `aces.vromfs.bin`；Python 依赖 NumPy/Pillow/zstandard 及 `pyooz`（GPL-3.0-or-later）。转换 air_afghan 约 0.9 秒。
- 把转换输出放到 **`<WtHud data>\terrain\`**（结构 `terrain/maps/<id>/<id>.data`、`metadata.json`），或 `--terrain` / `WTHUD_TERRAIN_DIR` 指向它。
- 转换器/依赖许可：wrpl-acmi 为 AGPL-3.0；pyooz 为 GPL-3.0-or-later；NumPy BSD-3、zstandard BSD-3、Pillow HPND。分发模块时请附对应声明；**不要把 `.data` 或游戏 `levels/*.bin` 打进发布包**。

## 运行

```powershell
# 独立运行（自动探测 WtHud data 目录；缓存里只有一张图时自动选图）
.\WtHud.OfflineMap.exe --data "D:\...\wt-hud-test\data" --terrain "D:\...\wt-hud-test\data\terrain" --map air_afghan --verbose

# 单次探测/诊断（写一次 feed，打印 sample；不在对局返回 exit 2）
.\WtHud.OfflineMap.exe --once

# 其它参数
# --feed <agl-feed.json>   输出 feed（默认 <data>\agl-feed.json；env WTHUD_AGL_FEED）
# --api http://127.0.0.1:8111
# --interval 250           轮询毫秒
# --log <file>             追加日志
# 配置 data\offline-map.json: {"map":"air_afghan"}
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
