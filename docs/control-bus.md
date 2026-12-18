# 控制转接层（Control Bus）与 MFD ID 规范

> 1.0.0 起，HUD 开关 / MFD 设置 / 自定义 MFD 开关统一走这一层。HUD 只读总线快照；MFD 只改总线值。

## 1. 文件

| 文件 | 作用 |
|---|---|
| `hud-bus.json` | 唯一权威控制状态：`controls`（id/type/value/default/parent/scope/source/remark）+ `settings`（旧 HudConfig 全量投影，非标量字段保留） |
| `hud-bus-remarks.json` | 全局备注：`控件ID -> 备注`；页面 item 的 `labelText` 可临时覆盖 |
| `hud-layout.hudlayout` 的 `bus` | 布局域配置：`controls`（本地声明的控件）、`bindings`（control→target）、`parents`、`remarks`、`mfdPages`；随项目导出 |
| `mfd-pages.json` | 唯一 MFD 文档格式：`id`、`controls`、`remarks`、`pages/items`（item 可带 `controlId` 绑定总线控件） |
| `backup-migrate-*` | 旧 `hud-config.json` / `hud-features.json` 迁移前备份 |
| `backup-mfd-*` | 非增量保存/导入替换/恢复官方前的归档（含 mfd-pages.json、mfd-id.txt、hud-bus.json、hud-bus-remarks.json） |

旧文件迁移后新版本**不再读写** `hud-config.json` / `hud-features.json`（1.0.0 不做双写/向下兼容）。`HudConfig.Load/Save`、`HudFeatureFile.Load/Save` 内部已改走总线。

## 2. 设备号

- 8 位纯数字（允许前导 0，`00000000` 保留），存 `%LocalAppData%\WtHud\device.id`（可用 `WTHUD_DEVICE_ID_FILE` 仅测试覆盖）。
- 安装/首次运行分发；存在且有效即复用；缺失或无效才重发；应用不提供修改入口；不出现在项目、数据导出、备份、总线里。

## 3. MFD ID

- 每段：`<12位随机数字>.<8位设备号>`；官方根段 `000000000000.00000000`（保留，不随机）。
- 路径用 `-` 连接：`000000000000.00000000-482917305612.04271835-...`。
- 只有**已有控制键行为改变**（`controls` 定义的 type/default/parent/scope 修改或删除、已有 item 的 `controlId`/binding 改绑）才追加段；新增页面/项/控件、标签/备注/顺序、纯展示性隐藏/覆盖不升 ID；布局 `bus` 绑定与 MFD ID 无关。
- 新追加段的随机数与本机已知 ID（活动文档、backup-mfd-*）查重；跨设备因设备号不同不会相同。
- 非增量保存导致 ID 变化：旧文档自动归档 `backup-mfd-*`，活动文档只保留新 ID。
- 从 0 新建：新随机根 `<12位>.<8位设备号>`。
- 合并：`Relate(incoming,current)`：相等 → 增量合并；导入更短且是前缀 → 按通用合并（只并入新增/无冲突内容）；更长、同段数不同分支、不同根 → 只能替换。

## 4. 合并 / 冲突

- 合并前 `Analyze`：同名控制键定义不同 → 冲突；已有 item 绑定不同 controlId → 冲突。导入无选择时返回 `NeedsChoices`，不落盘。
- 冲突逐项二选一（保留当前 / 采用导入）；失败方新增行不并入；先归档再原子写入。
- 纯展示性差异（标签/顺序/标题）保留当前；同 ID/短 ID 合并不会把当前隐藏/删除的官方项复活。
- 替换：先归档当前，再写入导入文档并同步 `controls` 到总线、合并备注。
- 恢复官方：归档当前（含自定义页、增量、覆盖、相关总线/备注），`mfd-pages.json` 回到纯官方根 ID；`ListBackups/RestoreBackup` 可取回备份。
- 自定义页面行绑定总线控件（`MfdBusControlFactory`）：MCU 读写 `hud-bus.json`；父级关闭时行禁用（仍保留子级本地值）。

## 5. 布局 bus 与运行时

- 绑定目标：`layout`/`*`（全部模块）、`module:<moduleId>`、`unit:<unitId前缀>`、`opt:<field>`/`feature:<id>`（预留）。
- `EffectiveBool`：`effective(child) = effective(parent) AND local(child)`；父关→子失效但保留子本地值；子改不改父。
- 同一 target 多个控件必须位于同一祖先链，否则校验报 `target conflict`。
- `HudProjectRenderer.Render`：加载/合并 layout bus → 把全部控件值作为表达式变量（toggle 取生效值）→ 应用绑定显隐。`Program` 每帧将 `show_fpm/show_pitch_ladder/show_horizon` 的生效值同步到 legacy `opt`。
- FFR-41MR 示例：`hud_master`（target `layout`）→ `show_fpm`→`sci.fpm`、`show_pitch_ladder`→`sci.pitch` + `unit:sci.horizon.`、`ffr_fuel_show`→`sci.fuel`、`ffr_heading_show`→`sci.heading`。MFD 页 `ffr-41mr` 提供 5 个开关（全部只读总线）；无布局时也能显示，开关存值但不影响 HUD。

## 6. 编辑器入口

`编辑器 → MFD 页面`：新增总线开关…、备注…、导出 MFD…、导入 MFD…、新建 MFD、恢复官方 MFD、备份/恢复…。标题状态栏显示 `ID ...`。导入冲突时弹出逐项二选一窗口。

## 7. 代码位置

- `src/WtHud.Core/Control/DeviceId.cs`、`MfdId.cs`、`HudControlBus.cs`、`HudLayoutBus.cs`、`MfdDocumentPolicy.cs`
- `src/WtHud.Mfd/MfdDocumentService.cs`、`MfdBusControlFactory.cs`
- `src/WtHud.Editor/EditorWindow.MfdBus.cs`、`EditorWindow.MfdPages.cs`
- `src/WarThunderHud/Engine/HudProjectRenderer.cs`、`Program.cs`（总线变量/opt 同步）
