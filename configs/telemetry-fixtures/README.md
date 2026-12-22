# 遥测 / 地图样本 fixtures

`WtHud.exe preview`（编辑器工作台“数据样本” / MCP `render_preview(fixture=...)` / MCP `eval_expression`）读取这些原始 8111 JSON 样本；不是预烘焙快照。

| 文件 | 来源 / 用途 |
|---|---|
| `full.state.json`, `full.indicators.json` | 双发喷气；`/state` 42 键 + `/indicators` 97 键；覆盖发动机、G 表、灯位、时钟、弹量、`ammo_counter4=-1`、字符串后掠翼等 |
| `full.poi.json` | `/map_obj.json` 的 `point_of_interest` 原始对象（2026-12-22 19:20 实机捕获：当前 POI 指向第一个路径点，`x=0.540877, y=0.5965`）；供 `poiX` / `poiY` / `poiValid` 有样例值 |
| `full.terrain.json` | 可选离线地图模块字段的样例（`mapId=air_afghan`, `terrainElevationM=1606.7`, `terrainAglM=3153.3`；来自 2026-12-22 实机校准点，非实时数据）；`full` 带 `radio_altitude` 所以 `agl` 取 radio、`aglSource=radio`，`terrainAgl` 为样例值 |
| `modern.state.json`, `modern.indicators.json` | 仅 `/state` 发动机族 + 稀疏 `/indicators`（27 键）；验证 Missing/不可用；**无 `.poi.json` → POI 三个字段为 Missing/false** |
| `modern.poi.json`（不存在） | 不提供 POI；如需现代喷气 POI 样例可复制 `full.poi.json` 改名 |
| `modern.terrain.json`（不存在） | 不提供地形样例 → `terrainElevation/terrainAgl/agl` Missing、`aglSource` Missing |
| 默认（`default`） | 不用 fixture，保留旧预览数值；新字段（含 POI）Missing |

坐标说明：POI 的 `x`/`y` 为 `/map_obj.json` 同一套 0..1 归一化地图坐标（`x` 向东、`y` 向南；`mapYFlip` 默认 true）；8111 不提供 POI 高度，也只列出当前 POI（激活多个路径点时只跟当前/已关联 POI 的一个对象；切换 POI 到某路径点后坐标会变）。对象的 `color` 是红色（与敌机/bombing_point 同系），只能用 `type == point_of_interest` 判定。

如何加样本：把 `point_of_interest` 原始 JSON 存为 `<fixture>.poi.json`；`WtHud.exe` / MCP 会用 `PoiMarkers.TryParseObject` 解析并附加到快照。
