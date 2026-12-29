# 超速告警：VNE/MNE 预测 + 固定兜底 + iasAccel

2026-12-26 起，WtHud 的超速告警从「IAS/Mach 固定阈值」改为 **VNE/MNE 结构限速预测 + 固定兜底**。旧的 `overspeedIas/overspeedMach` 不再充当 VNE/MNE。**1.0.2 起**：有真实 VNE/MNE（座舱或拉取表）时，**全局默认固定兜底（1400/1.80）只作缺数据兜底，不再参与 `min` 压低结构限速**；只有该机型**显式**设置了 `airframes.overspeedIas/Mach` 或 `row.overspeedIas/Mach` 覆盖时，才与 VNE/MNE 取先触发者。F-15EX 之前因全局兜底在 Mach 1.80 就告警，现已改为按表值 `1629 km/h / 2.55` 预测告警（稳态动态阈值约 1614 km/h / 2.53）。

## 1. 数据：VNE/MNE 机型默认值

- 文件：`src/WtHud.Mfd/Resources/aircraft-limits.json`（嵌入 `WtHud.Mfd.dll`；同时复制到 `WtHud.exe` 旁；加载顺序：`<data>\aircraft-limits.json` 覆盖 → exe 旁 → 嵌入资源）。
- 生成脚本：`scripts/build-aircraft-limits.py`
  - 输入快照：WTSpeeder 公开 FM 数据 `fm-20261223-225601-c135d6f7-automatic`（`FM/fm_data_db.csv` + `fm_names_db.csv`）
  - 上游：`gszabi99/War-Thunder-Datamine @ c135d6f76ceb3439433a040c92b723aa2003fd52`
  - 字段：`Aerodynamics.WingPlane.Strength.VNE`（缺失回退 `VneControl`）→ `CritAirSpd`（km/h）；`Aerodynamics.WingPlane.Strength.MNE` → `CritAirSpdMach`（Mach）
  - 产物：1422 个原始键（归一后 1387；`-`/`_` 拼写归一，35 组碰撞值全部一致），其中 VNE 1422 条、MNE 1192 条；mapping 来自 Datamine 单位文件 `fmFile` → FM 名；`aliases`: `a_10a` / `a-10a` → `a_10a_early`
  - 这是**结构限速**（VNE 指示空速 / MNE 马赫数），不是平飞最大速度
- 运行时解析顺序（`EffectiveSettings.VneIasKmh/VneMach`）：
  - VNE IAS：**座舱 8111 `/indicators vne`（m/s 换算 → km/h，>`10 m/s` 时最高优先级，压过手填与拉取表）** → `airframes.json[vehicle].vneIas` 手动 → `aircraft-limits.json`
  - MNE：**独立解析，绝不从 VNE / 当地声速反推**：`airframes.json[vehicle].vneMach` 手动 → `aircraft-limits.json`（8111 不提供 MNE）。没有 MNE 数据时 Mach 路只保留绝对固定兜底、不启用动态预测；只有 MNE 没有 VNE 时同样不反推 VNE。
  - 旧 `airframes.json` 的 `overspeedIas/overspeedMach` 仍保留在 `AirframeProfile`，语义 = 固定兜底阈值（绝对 km/h / Mach）
  - 缺 VNE 时该路只走固定兜底；缺 MNE 时 Mach 路只走固定兜底；两路都无数据则不报警（不会拿全局值冒充限速，也不会把 VNE 乘/除声速换算成 MNE）
- 刷新数据：在仓库根运行 `python scripts/build-aircraft-limits.py --fm-data <csv> --fm-names <csv>`（不传则从 WTSpeeder jsDelivr 拉取当前 main），然后重新构建、复制 `aircraft-limits.json` 到 `WtHud.exe` 同目录 / 便携 `data\` / FlightLog 同目录。

## 2. 配置字段（`hud-config.json`）

| 字段 | 默认 | 说明 |
|---|---:|---|
| `overspeedLookaheadS` | `5.0` | 预测提前量 t（秒，0..10） |
| `overspeedMarginKmh` | `15.0` | IAS 安全余量 Δ（km/h，0..500） |
| `overspeedMarginMach` | `0.02` | Mach 安全余量 Δ（0..1） |
| `overspeedKmh` | `1400` | IAS **固定兜底**阈值（绝对 km/h），不是 VNE；仅当 VNE 缺失时参与告警 |
| `overspeedMach` | `1.80` | Mach **固定兜底**阈值（绝对 Mach），不是 MNE；仅当 MNE 缺失时参与告警 |

- 以上都可按机型覆盖：`perVehicleOverrides[vehicle]["row.overspeedLookahead"]`、`row.overspeedMarginIas`、`row.overspeedMarginMach`、`row.overspeedIas`、`row.overspeedMach`。
- `airframes.json` 的 `overspeedIas` / `overspeedMach` 是旧值，直接作为**该机型的固定兜底**；`airframes.json` 新增 `vneIas` / `vneMach` 可选字段用于**手动覆盖 VNE/MNE**（0/缺省 = 用拉取表）。
- MFD「数值 → 告警阈值」页新增：预测提前 t (s)、IAS 安全余量 Δ、Mach 安全余量 Δ；旧 `row.overspeedIas/Mach` 标签改为「固定兜底 IAS / 固定兜底 Mach」。已有 `mfd-pages.json` 通过 `MfdOfficialLayout.MigratedNewRows` 自动补入新行（自动 .bak 备份）。
- 机型详情页显示：VNE IAS / MNE（来源：档案手动 / 数据表）、固定兜底 IAS / 固定兜底 Mach。

## 3. 告警公式（`src/WtHud.Mfd/OverspeedWarning.cs`）

输入：IAS、Mach、IAS 加速度 `a_ias`（km/h/s）、Mach 加速度 `a_m`（1/s）、VNE、MNE、固定阈值、t、Δ。

```text
a_ias = clamp(max(0, a_ias), 0, 60)        // 减速不抬高阈值；上限防瞬时尖峰
a_m   = clamp(max(0, a_m), 0, 0.10)

IAS 路：
  fixed_ias = VNE 存在 ? min(固定兜底, VNE) : 固定兜底（没有固定兜底则 = VNE）
  dyn_ias   = VNE - Δv - a_ias * t           // VNE 缺失时无动态路
  eff_ias   = min(fixed_ias, dyn_ias)
  IAS 触发  = IAS >= eff_ias（等价于 dyn_ias 或 fixed_ias 任一先到）

Mach 路：
  fixed_m = MNE 存在 ? min(固定兜底 Mach, MNE) : 固定兜底 Mach（没有则 = MNE）
  dyn_m   = MNE - Δm - a_m * t
  eff_m   = min(fixed_m, dyn_m)
  Mach 触发 = Mach >= eff_m

告警 = IAS 触发 OR Mach 触发
```

- 有 VNE/MNE 时默认只走预测路（`ias-dyn` / `mach-dyn`）；缺 VNE/MNE 时走固定兜底（`ias-fixed` / `mach-fixed`）。
- 机型**显式**的固定兜底（airframes 的 `overspeedIas/overspeedMach` 或 per-vehicle `row.overspeedIas/Mach`）仍与动态路取先触发者，并钳到 VNE/MNE 以内。日志 `rules` 记录 `ias-dyn` / `ias-fixed` / `mach-dyn` / `mach-fixed`。
- t=0 时 `dyn = VNE − Δv`；仍与固定兜底取先触发者。
- 示例（F-16：VNE 1555、MNE 2.2、固定兜底 1400/1.8、t=5、Δv=15、Δm=0.02）：
  - IAS 加速度 40 km/h/s → `dyn_ias = 1555−15−200 = 1340`，固定 1400 → 1340 先触发（`ias-dyn`）
  - IAS 加速度 5 km/h/s → `dyn_ias = 1515`，固定 1400 → 1400 先触发（`ias-fixed`）
  - Mach 加速度 0.05/s → `dyn_m = 1.93`（固定 1.8 先触发为 1.8；若固定 2.0 则 1.93 先触发）
- 去抖/滞回（`OverspeedMonitor`）：raw 告警持续 **0.12 s** 才点亮；解除需 IAS 低于生效阈值 −10 km/h 且 Mach 低于生效阈值 −0.01 持续 **0.30 s**；换机型重置状态。
- 回放（`BuildReplayRuntimeState`）没有加速度历史：a=0，等效 `VNE−Δv` / `MNE−Δm` + 固定兜底；不伪装动态预测。

## 4. 加速度与 `iasAccel` 工作台变量

- 每帧在 `Program.cs` 计算：
  - `iasAccelKmhS`：IAS 的 **1.2 s 滑动窗口最小二乘斜率**（至少 6 个样本、跨度 ≥0.4 s，EMA 0.5，限幅 ±200 km/h/s）；告警用 km/h/s
  - `machAccelPerS`：Mach 的 1.2 s 同法斜率（限幅 ±2.0/s）
  - 既有 `accel`（TAS 3 s 窗口，m/s²，趋势条用）保持不变
- 暴露：`TelemetrySnapshot.IasAccelMs2`（= iasAccelKmhS / 3.6）→ `HudFields["iasAccel"]` → `HudFieldCatalog` Derived 分组 → 编辑器「遥测字段」可见（211 个变量 / 9 组），表达式可直接写 `iasAccel`（m/s²；正 = 加速，运行中派生，预览默认 0）。**不是**旧 `accel`（TAS）。
- 换机型时清空 TAS/IAS/Mach 三个窗口与 monitor 状态。

## 5. FlightLog 对齐

`tools/flightlog/report.py` 的「限速预警」批注不再把旧 `overspeedIas` / `overspeedKmh` 当 VNE：

1. `airframes.json[机型].vneIas` 手动值优先；
2. 否则 `aircraft-limits.json` 的 `limits[机型].vneIasKmh`（含 aliases、`-`/`_` 归一）；
3. 读不到 → 跳过该批注（仍可用 `--vne-kmh` 手动指定）。
- `--hud-dir` / 自动发现：portable 布局（存在 `portable.flag`）优先读 `<exe>\data`；否则 exe 同目录；源码运行回退到工具目录/父目录。
- 报告内嵌 favicon 的自包含检查同时放行 `rel="icon"` 的 data URI。

## 6. 修改文件

- 数据：`src/WtHud.Mfd/Resources/aircraft-limits.json`、`scripts/build-aircraft-limits.py`
- 逻辑：`src/WtHud.Mfd/AircraftLimitDb.cs`、`OverspeedWarning.cs`、`AirframeDb.cs`（vneIas/vneMach）、`SettingScopes.cs`、`MfdPages.cs`、`MfdOfficialLayout.cs`
- 运行时：`src/WarThunderHud/Program.cs`（加速度窗口、VNE/MNE 解析、monitor、日志、回放）、`Hud/EffectiveSettings.cs`、`UI/Mfd/Pages/DetailPage.cs`、`UI/Mfd/MfdFrameForm.cs`、`Resources/help-desc-default.json`
- 字段：`src/WtHud.Core/Telemetry/TelemetrySnapshot.cs`、`Customization/HudFields.cs`、`HudFieldCatalog.cs`、`UI/L10n.cs`、`Hud/HudConfig.cs`
- 文档/MCP：`docs/expression-catalog.json`、`expression-reference.md`、`telemetry-fields.md`、`mcp.md`、`src/WtHud.Mcp/guide.md`、`WtHudTools.cs`、`scripts/mcp-smoke.py`
- FlightLog：`tools/flightlog/report.py`、`__main__.py`、`selftest.py`、`README.md`
- 测试：`src/WarThunderHud/Program.SelfTest.cs` 新增 35 条（数据表、解析优先级、纯公式、monitor、iasAccel）

## 7. 验证记录（2026-12-26）

- `dotnet build WtHud.sln -c Release`：0 error
- `WtHud.exe selftest`：**1002 PASS / 0 FAIL**（含 VNE 最高优先级 / MNE 不反推 5 条）
- 编辑器「遥测字段」页：显示 **211 / 211 个变量 · 9 个分组**；搜索 `iasAccel` 可见「聚合与派生 → iasAccel」；截图 `docs/screenshots/overspeed-iasaccel-workbench.png`
- `WtHud.exe mfdpageexport`：alerts 页包含 `row.overspeedLookahead/MarginIas/MarginMach/overspeedIas/overspeedMach`；`wt-hud-test/data/mfd-pages.json` 已自动迁移（保留 `.bak`）
- `FlightLog selftest`：**1333 / 1333 PASS**（VNE 读取测试重写为新语义）
- `mcp-smoke.py`：通过（`get_catalog` 211 字段 / 9 组）
- 已部署：`wt-hud-test`（WtHud.exe/dll、Mfd/Core、Editor、MCP、FlightLog.exe）与 `wt-hud-test/data/aircraft-limits.json`、`wt-hud-test/aircraft-limits.json`、`dist-wthud/aircraft-limits.json`；`dist-wthud\WtHud.exe` 是 11-27 单文件发布产物，未在本次重打（如需使用请用 `wt-hud-test` 或重新 publish）。
