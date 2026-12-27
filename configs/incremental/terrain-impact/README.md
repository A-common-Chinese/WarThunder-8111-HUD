# 官方增量 · 地形撞击告警（布局1）

**extras-only overlay**：只含 `hud-units.json` / `hud-features.json` / `hud-variables.json`，不含布局/模块；`WtHud.exe overlayimport` 按 `units[].id` 合并进当前布局1，不替换布局。

## 内容

- `official.terrain-impact.cross`（`hud-units.json`）
  - `Cross` 图元，`style: x`（X 形），`showRing: false`（**不要圆环**）
  - `sizeDeg: 10.5`（半长 10.5°，整 X 约 21°；1280×720 约 336 px，很大）
  - `gapDeg: 1.2`、`lineWidth: 5.5`、颜色 `#70FF88`、`anchor: Center`（屏幕正中）
  - 高度对齐用户截图中**游戏自带瞄准圈（鼠标准星）**：`offsetYDeg: -4.0` → 中心 y=296.0 @1280×720（截图 2730×1536 中瞄准圈中心 ≈(1358, 631.5) → 720p y≈296；向上共 4° = 64 px），水平仍 `offsetXDeg: 0`（x=640）。`aimOffsetYDeg: 0.0`：瞄准时保持同一高度（游戏准星在屏幕上的鼠标位置；`noseRef` 两横杠 est 331.2 / aim 411.2 不再作为对齐基准）。
  - **动态闪烁**：`animationSpeedExpression: terrain_impact_blink_speed` + `animationSteadyExpression: terrain_impact_steady`（`animationId: warning-flash` 提供 blink 模式）。TTI 从 lead_eff 到 2 s：Speed 3.2→12.0（完整周期 0.625 s→0.167 s ≈ 1.6→6 次/秒，越近越快）；**TTI ≤ 2 s 时常亮**（不闪）；灭时整组清空
  - **速度动态阈值**：实际告警阈值 `lead_eff = n + 0.35×max(0, TAS−600)/100`（TAS 来自 `impact.tasKmh`）；默认 n=5 时 900 km/h→6.05 s、1200 km/h→7.1 s、≤600 km/h 不加成；告警/滞回/闪烁区间都用 `lead_eff`；TTI≤2 s 仍直接常亮。
  - `visibleExpression: alert_terrain_impact`（**仅**地形撞击告警为真时显示；与 `alert_pullup` 无关）
  - 无文字、无方向箭头、无规避建议
- `hud-variables.json`：`terrain_impact_enabled=true`、`terrain_impact_lead_s=5`（默认 5 s）、`terrain_impact_clearance_m=50`（local-first：不覆盖用户已改值）；n 有效范围 **2–20 s（默认 5，无强制下限）**
- `hud-features.json`：`custom=true`（加载 `hud-units.json`；1.0 下同步 `hud-bus.json`）

## 运行条件

- 布局1（`viewId=classic`，或旧转换布局名含「布局1/经典」）；布局2/FFR 暂不启用；
- `WtHud.OfflineMap.exe` 正在运行且有有效 `impact` 预测（地图已识别/已缓存、air_afghan 等逐图标定）；`impact.valid=false` 时不告警；
- 主 HUD 写入运行时变量 `alert_terrain_impact`（`HudRuntimeState.TerrainImpact` ← `opt.TerrainImpactAlert`），本 unit 仅消费它；PULL UP 仍是 `alert_pullup`。

## 安装

- 推荐：`terrain_pool.py mfd --install` / `first-run` 默认与地形 MFD 页一起合并（`--no-overlay` 跳过）；
- 手工：`WtHud.exe overlayimport "<kit>\incremental\terrain-impact" "<data>"`；
- 合并规则与幂等/备份说明见 `configs/incremental/README.md`；原理/验证见 `docs/terrain-impact-warning.md`。
