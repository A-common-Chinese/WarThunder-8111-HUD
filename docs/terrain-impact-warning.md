# 地形撞击告警（Terrain Impact）

2026-12-26 新增。**独立于 PULL UP / SINK RATE**，不给规避方向，只回答：沿**当前飞行矢量**直线外推，预测 AGL 是否会在用户设置的 `n` 秒内触及安全余量 Δ / 撞地。第一版只给**布局1**（`viewId = classic` 或旧转换布局名含「布局1/经典」），布局2 / FFR 暂不启用。

## 1. 架构

```text
WtHud.OfflineMap（地形伴侣进程）
  已有：TerrainStore.Sample(x,y) 双线性、map_obj 自机 x/y、/state H/TAS/Vy、/indicators compass、maps/<id>/metadata.json
  新增：ImpactPredictor.Build(...) → 预测 AGL 曲线 → agl-feed.json 的 "impact" 字段（0.25 s × 20 s）
        ↓（250 ms 轮询写 feed；HUD AglFeedReader 2 s 新鲜度）
WtHud 主程序
  AglFeedReader.ParseImpact → TerrainImpactProfile
  TerrainImpactSettings.Load(dataDir)  ← hud-variables.json（MFD 增量页写入）
  TerrainImpactMonitor.Update(profile, settings, dt, mapId)  → opt.TerrainImpactAlert
  BuildRuntimeState → HudRuntimeState.TerrainImpact → HudRuntimeVariables: alert_terrain_impact
        ↓
官方增量 HUD 布局（extras-only overlay，按 ID 合并）
  hud-units.json: official.terrain-impact.cross（Cross 图元，X 形，showRing=false，屏幕正中 y≈296，10.5° 半长，随 TTI 越近闪越快、≤2 s 常亮）
  仅当 alert_terrain_impact 为真时显示；与 alert_pullup 无关
```

### 为什么用 TAS/Vy/compass 而不是 FPM 屏幕符号

- 现有 FPM 符号是座舱显示量：`fx = Aos×sign + trim`、`fy = AoA + trim`，不是世界速度矢量；
- 预测用真实物理量：`FlightPathAngle` 的 `Vy/TAS` + 航向 `compass`：
  - `v_h = sqrt(max(0, (TAS/3.6)^2 − Vy^2))`
  - `x(t) = x0 + sin(ψ)·v_h·t / spanX`，`y(t) = y0 − cos(ψ)·v_h·t / spanY`（x 东、y 南；`map_coord0/1` 来自 metadata）
  - `H(t) = H0 + Vy·t`（严格当前矢量线性外推；不假设拉杆/重力改出）
  - `E(t) = TerrainStore.Sample(x(t), y(t))`，`AGL(t) = H(t) − E(t)`
- `t` 取样 0.25 s、0–20 s（81 点）；航向/速度/ Vy 缺失或越界 → `impact.valid=false`，绝不造轨迹。

### 预测输入数据（`tools/offline-map/ImpactPrediction.cs`）

- `metadata.json` 的 `catalog.map_coord0/map_coord1` → 世界米制范围（air_afghan 4096×4096，cell 32 m，±65536 m）；缺失 → `impact.valid=false`。
- 自机 `map_obj x/y`、`/state TAS/IAS, km/h`、`/state Vy, m/s`、`/indicators compass`。
- 任一未来采样：位置出界 → truncate（保留已采样的曲线，`truncated=true`）；地形超出栅格 `min_m/max_m ± 250 m` 或非有限 → invalid（防错图）。
- 与当前 AGL 一样不含树冠/建筑/桥梁；仅地形表面。其它地图的垂直基准仍需逐图用无线电高度校准（air_afghan 已验证：均值≈0 m、σ≈1.8 m、max≈10–12 m）。
- 自检：`WtHud.OfflineMap.exe --impact-selftest`（平地下沉 TTI=5 s、爬升远离、前方山脊、东西航向、缺输入、越界截断、JSON 契约）。

### `agl-feed.json` 扩展

```json
"impact": {
  "valid": true,
  "method": "straight-vector",
  "dtS": 0.25,
  "horizonS": 20.0,
  "trackDeg": 275.0,
  "groundSpeedMs": 271.1,
  "truncated": false,
  "aglM": [1462.1, 1455.4, "...81 个"],
  "error": null
}
```

旧 feed 没有 `impact` → `Impact=null`，不影响原有 AGL 逻辑。预测无效时 `{"valid":false,"error":"..."}`；HUD 不告警。

## 2. 判定（`src/WtHud.Mfd/TerrainImpactWarning.cs`）

用户设置（`hud-variables.json`，由地形 MFD 增量页写入；缺省值 = 开 / 8 s / 50 m）：

| 变量 | 类型 | 默认 | 说明 |
|---|---|---:|---|
| `terrain_impact_enabled` | bool | `true` | 开关；关闭立即清 Cross |
| `terrain_impact_lead_s` | number | `8` | 基础提前量 n（秒，**5–20**；与 PULL UP lead 独立）；实际阈值 `lead_eff = max(5, n + 速度补偿)`（§2.1）；**最低有效阈值 5 s** |
| `terrain_impact_clearance_m` | number | `50` | 安全余量 Δ（米，0–300） |

```text
threshold = (AGL(0) > Δ) ? Δ : 0
  - 正常高度：预测 AGL 先触及 Δ → 提前预警
  - 已经低于 Δ（低空飞行）：改用真实地形接触 AGL<=0，避免低空平飞永久报警
baseLead = clamp(n, 5, 20)（用户基础提前量，默认 8 s；低于 5 按 5）
TAS_kmh  = impact.tasKmh（旧 feed 无此字段回退 groundSpeedMs*3.6；都无 → 0）
speedBonus = 0.35 * max(0, TAS_kmh − 600) / 100       # 秒
lead_eff = max(5, baseLead + speedBonus)       # 最低有效阈值 5 s
TTI = 第一个 t 使 AGL(t) <= threshold（0.25 s 采样间线性插值；搜索窗 lead_eff + 1.25 s 供滞回）
告警 = 数据有效 && TTI <= lead_eff
```

- 爬升远离 / 高平原飞 / 低空平飞 → 无穿越，不报警；低空下降或地形抬升 → 穿越并提前报警。
- `TerrainImpactMonitor`：raw 持续 **0.15 s** 才亮；释放有 **+1 s** 提前量滞回 + **0.35 s** off-delay；换地图/关闭开关重置。
- 只当 `liveProject` 视图为布局1（`classic` / 名称含 布局1/经典）且 `snap.InFlight` 时计算；其它布局 `opt.TerrainImpactAlert=false`。
- 与 PULL UP 完全独立：`PullUpShouldAlert` / `opt.PullUpAlert` / `alert_pullup` 原样保留；新状态是 `opt.TerrainImpactAlert` / `HudRuntimeState.TerrainImpact` / `alert_terrain_impact`。日志独立：`地形撞击告警` / `地形撞击告警解除`（含 tti/lead/clearance/agl0/map/rule），`PULL UP` 仍用原日志。
- 回放没有实时 impact feed → 不触发（`BuildReplayRuntimeState` 默认 false）。

### 2.1 速度相关动态阈值（TAS 越快 → 提前量越大）

2026-12-26 新增。飞机越快，滚转/拉杆改出所需时间越长；TTI 阈值按 **TAS（`impact.tasKmh`）** 动态加大：

- 常量（`TerrainImpactWarning`）：`SpeedRefKmh = 600.0`、`SpeedGainSPer100Kmh = 0.35`。
- `speedBonus = 0.35 × max(0, TAS_kmh − 600) / 100`（秒）；`lead_eff = max(5, n + speedBonus)`；`TTI <= lead_eff` 才告警。**n 限制 5–20 s；有效阈值最低 5 s**（写 `n<5` 会被 clamp 到 5；最低有效阈值不会低于 5 s）。
- TAS ≤ 600 km/h：不补偿，`lead_eff = n`（基础值不变；n 最小 5 s）。
- 默认 n=8 s、无速度补偿（TAS≤600 km/h）示例：

| TAS | speedBonus | lead_eff | 说明 |
|---:|---:|---:|---|
| ≤600 km/h | 0.0 s | 8.0 s | 基础阈值 |
| 700 km/h | 0.35 s | 8.35 s | 微调 |
| 900 km/h | 1.05 s | 9.05 s | 稍提前 |
| 1200 km/h | 2.1 s | 10.1 s | 高速稍多提前 |
| 1500 km/h | 3.15 s | 11.15 s | 更快 |
| 1800 km/h | 4.2 s | 12.2 s | 极高速 |

> 首次实机（0.8 s/100 km/h、参考 450）整体过于严格（TAS 1000 km/h 时 lead≈12.4–12.9 s、TTI 10.6 s 就告警），2026-12-26 重新校准为 **0.35 s/100 km/h、参考 600 km/h**：同样 TAS≈1000 km/h 时 lead≈9.4–9.5 s（仅比基础提前约 1.4–1.5 s）；≤600 km/h 完全沿用基础 n。

- **为什么用 TAS 而不是水平地速**：俯冲时水平分量下降，但飞机能量/机动所需时间由真实空速决定；`tasKmh` 由 OfflineMap 从 `/state` 的 `TAS, km/h` 写入 `impact`。旧 feed 没有 `tasKmh` → 回退 `groundSpeedMs*3.6`；两者都没有 → 只按基础 n，不加成。
- 影响范围：告警触发、+1 s 释放滞回、闪烁加速区间的“起始 lead”全部用 `lead_eff`（`TerrainImpactDecision.LeadS`）；用户基础 `n` 不变（MFD 仍调 n/Δ；n 范围 5–20，最低有效阈值 5 s）；`TTI≤2 s` 常亮不变。预测曲线仅 20 s：默认 8+2.1=10.1 s 在范围内；若 `n` 调得很大导致 `lead_eff>20`，只能看到 20 s 内的穿越。
- 日志：`lead` = 有效阈值，另带 `baseLead / tas / speedBonus`；`WTHUD_DEBUG_TERRAIN_IMPACT=1` 的每 0.5 s 诊断同样输出。
- 验证：新增断言 `impact-speed: TAS 900 raises effective lead 8→9.05 s, so TTI 8.8 s alerts (450 km/h stays clear)`、`impact-speed: gentler bonus 0.35 s / 100 km/h above 600 (900→+1.05, 1200→+2.1, 1500→+3.15); ground-speed fallback`；live（重新校准后）：`03:20:15.574 tti=4.5 lead=9.4 baseLead=8.0 tas=998 speedBonus=1.4 clearance=50 agl0=438 ... 地形撞击告警`；debug `lead=9.53 baseLead=8.00 tas=1036 speedBonus=1.53 tti=7.17 blinkSpeed=5.950 steady=False`、`lead=9.50 baseLead=8.00 tas=1028 speedBonus=1.50 tti=5.66 blinkSpeed=7.708`。

## 2.5 动态闪烁（TTI 越近越快，≤2 s 常亮）

2026-12-26 新增。告警激活时 Cross 的闪烁速度随预测撞击时间 TTI 变化：

- 常量（`TerrainImpactWarning`）：`SteadyTtiS = 2.0`、`BlinkSpeedAtLead = 3.2`、`BlinkSpeedMax = 12.0`。
- `closeness = clamp((lead_eff − TTI) / (lead_eff − 2.0), 0, 1)`；`Speed = 3.2 + (12.0 − 3.2)·closeness`；`TTI ≤ 2.0 s` → **常亮**（`steady=true`，不再闪烁）。`lead_eff` 是含速度补偿的有效阈值（§2.1）；TAS 越高，刚触发时的“起始 lead”越晚、能闪的区间越长。
- HudAnimate 的 Speed 单位：一次完整闪周期 = `2 / Speed` 秒。`Speed 3.2` = 0.625 s/周期（1.6 次/秒，与 `warning-flash` 原速相同）；`Speed 12` = 0.167 s/周期（6 次/秒）。
- 默认 n=8 s、无速度补偿（TAS≤600 km/h）示例：

| TTI | Speed | 完整周期 | 行为 |
|---:|---:|---:|---|
| 8.0 s（刚触发） | 3.20 | 0.625 s（1.6 次/秒） | 慢闪 |
| 5.0 s | 7.60 | 0.263 s（3.8 次/秒） | 加快 |
| 3.0 s | 10.53 | 0.190 s（5.3 次/秒） | 很快 |
| 2.6 s | 11.19 | 0.179 s（5.6 次/秒） | 很快 |
| ≤ 2.0 s | 12.0（未用） | — | **常亮**（不闪） |

- 实现：`HudRuntimeState` 新增 `TerrainImpactTtiS / TerrainImpactBlinkSpeed / TerrainImpactSteady`；`BuildRuntimeState(opt)` 由 `opt.TerrainImpactTtiS`、`opt.TerrainImpactLeadS` 计算；运行时变量 `terrain_impact_tti`（-1=无）、`terrain_impact_blink_speed`、`terrain_impact_steady`（均受 `alert_terrain_impact` 门控；非告警时 -1 / 3.2 / false）。
- `HudAnimate.Apply` 新增数据键 `animationSpeedExpression`（数值，覆盖 `HudAnimationSpec.Speed`，clamp 0.01–60）与 `animationSteadyExpression`（布尔为真 → 直接返回，保持全亮不闪）；表达式失败时回退到预设 `warning-flash` 的 3.2。`HudUnitDocument.Validate` 校验这两个键。
- 官方 Cross unit 数据：`"animationSpeedExpression": "terrain_impact_blink_speed"`、`"animationSteadyExpression": "terrain_impact_steady"`；`animationId` 仍为 `warning-flash`（提供 blink 模式与 Min 0 / Max 1；Speed 被表达式覆盖）。
- 边界：**n 最小 5 s / 有效阈值最低 5 s**；`n=5 s` 时只在 5→2 s 快速闪，然后常亮；若 hud-variables 里写 `n<5`（如 2）会被 clamp 到 5；用户 n 越大加速区间越长。TTI 取自 `TerrainImpactMonitor.Last.TtiS`（含 +1 s 滞回期间可 > n，此时 closeness=0 → 3.2 慢闪）。`FrameKey` 在 `TerrainImpactAlert` 为真时按 32 ms tick 重绘，足够承载 6 次/秒（周期 0.167 s）的闪烁。

## 3. 官方增量 HUD 布局（extras-only overlay）

目录：`configs/incremental/terrain-impact/`（随 TerrainKit 打到 `incremental/terrain-impact/`）。**不带 layout/modules**，不替换当前布局。

- `hud-units.json`：`official.terrain-impact.cross`
  - `primitive: "Cross"`，`style: "x"`，`sizeDeg: 10.5`（半长 10.5°，整 X 约 21°；1280×720 约 336 px）
  - **`showRing: "false"`**（不要那个圈），`gapDeg: 1.2`，`lineWidth: 5.5`，`color: "#70FF88"`，`anchor: Center`
  - `animationId: "warning-flash"`（提供 blink 模式；Speed 由 `animationSpeedExpression` 动态覆盖——见 §2.5）；`visibleExpression: "alert_terrain_impact"`；`animationSpeedExpression: "terrain_impact_blink_speed"`；`animationSteadyExpression: "terrain_impact_steady"`
  - **高度对齐游戏自带瞄准圈（鼠标准星）**：用户截图 2730×1536 中，游戏准星中心≈(1358, 631.5) → 1280×720 等效 y≈296.0；Cross `offsetYDeg: -4.0`（向上 4° = 64 px @16 px/deg）→ 中心 y=296.0，水平仍居中 x=640。`aimOffsetYDeg: 0.0` → aim/缩放时保持同一高度（游戏准星在屏幕上的鼠标位置；不是固定贴 noseRef：noseRef est y=331.2 / aim y=411.2，仅作参考）。`BuildEngineCustomPrims` 仍传 `AimMode = opt.ZoomBlend > 0.5`，故 aim 时 `aimOffset` 生效（当前为 0）。
  - 无文字、无方向箭头、不做规避建议
- `hud-features.json`：`{"custom": true}`；`hud-variables.json`：seed 上述三个默认值。
- `WtHud.exe overlayimport <overlay 文件夹> [dataDir]`：
  - 拒绝带 `*.hudlayout` / `*.hudmodules` 的文件夹（必须 extras-only）；
  - `hud-units.json` 按 `units[].id` 合并：包内同 ID 覆盖，本地独有 unit 保留；重复导入幂等；
  - `hud-variables.json` **local-first**：只补缺失，不覆盖用户已改的 n/Δ/开关；
  - `hud-features.json` 合并并强制 `features.custom=true`（1.0 同步进 `hud-bus.json`）；
  - 导入前备份到 `data\backup-overlay-YYYYMMDD-HHMMSS\`；
  - 不碰 `hud-layout.hudlayout` / `hud-modules.hudmodules`。
- 安装：`terrain_pool.py mfd --install`（以及 `first-run`）在 MFD `mfdimport` 成功后**默认一并** `overlayimport` 官方增量；`--no-overlay` 可跳过；若手工安装：`WtHud.exe overlayimport "<kit>\incremental\terrain-impact" "<data>"`。

## 4. 地形 MFD 增量页（`terrain_pool.py` 生成，随 TerrainKit）

`build_mfd_document` 在「地形地图」页追加：

- `地形撞击告警`（Toggle → `terrain_impact_enabled`）
- `预测提前量 n`（Number，**5–20**，步长 1，单位 s → `terrain_impact_lead_s`；最低有效阈值 5 s）
- `安全余量 Δ`（Number，0–300，步长 5，单位 m → `terrain_impact_clearance_m`）

`_ensure_terrain_map_var` 同时 seed `terrain_map=auto` 与 `terrain_impact_*` 默认值（不覆盖已有值）。MFD 用户 binding 用已有 `Toggle` / `Number` 工厂写 `hud-variables.json`；`mfdpreview ... terrain` 可看到三行。

## 5. 验证记录（2026-12-26）

- `WtHud.OfflineMap.exe --impact-selftest`：10/10 PASS（含 TTI、山脊、东西航向、缺输入、截断、JSON）。
- 真实 `air_afghan` 栅格 + stub 8111（H=3000 m、TAS=980 km/h、Vy=-25 m/s、compass=275°、x=0.466594、y=0.753252）：`--once` 输出 `impact.valid=true`，81 点，dt=0.25，horizon=20，track=275，gs=271.1 m/s；AGL 由 1462.1 → 983.8 m。
- `WtHud.exe selftest`：**1036 PASS / 0 FAIL**；新增 impact-feed 解析、settings 默认/覆盖/clamp、纯决策（TTI=5/lead、低空平飞/下降、爬升、禁用、无效）、monitor（0.15/+1/0.35 s、关闭立即清）、runtime 变量独立、官方 Cross 单元（4 条 X 臂、无 Circle、居中、>280 px、warning-flash on/off、仅 alert_terrain_impact 显示）、overlay 合并幂等/本地保留/不动布局。
- `terrain_pool.py mfd --install` 临时数据 + 实际 `wt-hud-test/data`：MFD rows/bindings 合并成功，vars seed，overlay 合并 1 unit，`custom=true`，`backup-mfd-*` / `backup-overlay-*` 生成。
- `mfdpreview`：「地形地图」页可见 地形撞击告警 开 / 预测提前量 n 8 s / 安全余量 Δ 50 m。
- `enginepreview` 官方 overlay：`WT_PREVIEW_TERRAIN_IMPACT=1`、`WT_PREVIEW_ANIM_TIME=0.1` → 4 prims（绿色大 X、无圈、居中）；`0.4` → 0 prims（闪烁灭）；alert=false → 0 prims。截图：`docs/screenshots/terrain-impact-cross-on.png`、`mfd-terrain-impact-settings.png`。
- **自定义 unit 校验允许运行时变量**：`HudUnitDocument.Validate` 自动把 `HudRuntimeVariables.Names`（含 `alert_terrain_impact`）与时钟变量加入允许字段，`HudCustomFeatureLoader` 加载 `hud-units.json` 不再报「未知字段: alert_terrain_impact」；编辑器/engineinstall/overlayimport 同样受益。
- **实机 live overlay 冒烟**（临时 data，stub 8111，`WTHUD_DATA_DIR` 指向临时 data，持续刷新 `agl-feed.json`：H=2800 m、AGL 100→0 m/10 s、lead 8 s、Δ 50 m）：`classic=True inflight=True feedValid=True impact=valid enabled=True` → 0.15 s 后 `alert=True`；`wthud-overlay.log` 出现独立日志 `tti=5.0 lead=8.0 clearance=50 agl0=100 map=air_afghan rule=predicted-impact 地形撞击告警`，无 custom feature 加载错误、无 PULL UP 混淆。可选诊断 `WTHUD_DEBUG_TERRAIN_IMPACT=1` 在 stderr 每 0.5 s 打印地形撞击判定；当 AGL 曲线不穿越阈值（如 300→250 m 只到 250 m）时 `raw=False`，不告警——符合数学预期。
- 说明：`WtHud.OfflineMap.exe` 已重新单文件发布（64.5 MB）并部署 `wt-hud-test`；`wt-hud-test/terrain-kit/` 已同步地形 MFD 脚本、overlay、新的 mfd-terrain.json。
- **最低有效阈值验证**：`impact-settings: n floor 5 s (raw n=2 → 5)`、`impact-floor: effective lead minimum 5 s (n=2 clamped to 5; TTI 4.5 alerts; LeadS=BaseLeadS=5)`、`impact-math: TTI 6 > lead 5 => no alert`、monitor 滞回改用 lead 5（TTI 6.5 才解除）等断言；MFD 的 n 范围改为 5–20。
- **动态阈值验证**：**重新校准后** live：`tti=4.5 lead=9.4 baseLead=8.0 tas=998 speedBonus=1.4`（TAS≈1000 只比基础 8 s 提前 1.4 s）；`tti=8.5` 时 lead 9.5 → 告警；debug `blinkSpeed=4.369`（TTI 8.5 / lead 9.5）；feed `tasKmh=1022`。`OfflineMap --impact-selftest` 10/10（JSON 契约含 `tasKmh`）。
- **动态闪烁验证**：新增 `impact-blink: steady only within 2 s; speed ramps 3.2@lead → 12@2s`、`impact-blink: Cross blinks faster as TTI decreases`、`impact-blink: very close (TTI≤2 s) Cross stays solid at all phases`、`runtime wiring: BuildRuntimeState TTI 5→speed 7.6 blink; TTI 1.5→speed 12.0 steady`、`runtime: terrain_impact_tti / _blink_speed / _steady exposed` 等断言；live debug（重启后）：`TTI 8.0→Speed 3.200`、`3.8→9.400`、`3.0→10.510`、`2.6→11.185`、`1.8→12.000 steady=True`、`1.0→12.000 steady=True`、`0.8→12.000 steady=True`；`overlay prims added` 在常亮阶段连续为 `4`。
- **live 修复记录**：1.0 项目（布局1）实际走 `HudProjectRenderer.Render`，它替换 engine prims；原实现只在 engine prims 里追加 custom overlay，导致日志有「地形撞击告警」但画面没有 Cross。现于 `liveProject` 渲染之后按 `classicLayout` 追加 `BuildEngineCustomPrims`；`WTHUD_DEBUG_TERRAIN_IMPACT=1` 下可见 `overlay prims added after project render: 4 (alert=true)`（亮）并在临时 live 冒烟中验证。已重启 `wt-hud-test` HUD/OfflineMap（PIDs 29956/11536）确认 `classic=True feedValid=True impact=valid`；`WtHud.exe selftest` 仍 1026 PASS。
- **最低有效阈值 live 验证**：临时把 `terrain_impact_lead_s` 写为 `2` → debug `baseLead=5.00 lead=7.89 tas=1425 speedBonus=2.89`（5+2.89，n 被 clamp 到 5；TTI 1.5 时 `steady=True`）；恢复 `8` 后 `baseLead=8.00 lead=10.78 tas=1395 speedBonus=2.78`。MFD `mfd-terrain.json` 的 lead row/binding `min=5`。
