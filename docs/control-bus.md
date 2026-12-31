# 控制转接层（Control Bus）与 MFD ID 规范

> 1.0.0 起，HUD 开关 / MFD 设置 / 自定义 MFD 开关统一走这一层。HUD 只读总线快照；MFD 只改总线值。

## 1. 文件

| 文件 | 作用 |
|---|---|
| `hud-bus.json` | 唯一权威控制状态：`controls`（id/type/value/default/parent/scope/source/remark）+ `settings`（旧 HudConfig 全量投影，非标量字段保留） |
| `hud-bus-remarks.json` | 全局备注（用户覆盖）：`控件ID -> 备注`；加载时叠加到 `hud-bus.json` 的 `control.remark`，官方/默认备注只在无用户条目时播种；编辑备注会同步仍使用旧默认名的 MFD 行 `labelText`，已单独自定义的 `LabelText` 保持页面覆盖 |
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
- FFR-31MR/D 示例：`hud_master`（target `layout`）→ `show_fpm`→`sci.fpm`、`show_pitch_ladder`→`sci.pitch` + `unit:sci.horizon.`、`ffr_fuel_show`→`sci.fuel`、`ffr_heading_show`→`sci.heading`。MFD 页 `ffr-31mr` 提供 5 个开关（全部只读总线）；无布局时也能显示，开关存值但不影响 HUD。

## 6. 编辑器入口

`编辑器 → MFD 页面`：新增总线开关…、备注…、导出 MFD…、导入 MFD…、新建 MFD、恢复官方 MFD、备份/恢复…。标题状态栏显示 `ID ...`。导入冲突时弹出逐项二选一窗口。

备注保存路径：`备注…` 写入 `hud-bus-remarks.json`（同时更新 `hud-bus.json` 的 `remark`），并对 `ControlId` 行做默认标签同步；备注/标签属于展示信息，不升 MFD ID。直接编辑 `hud-bus-remarks.json` 也会在下次 `LoadOrCreate`（含缓存 stamp 校验）时生效。

自定义备注是**纯本机个人备注，不随包分发**：状态机输出（只读运行时变量）与数据变量（`hud-variables.json`）的自定义备注都只存于 `hud-bus-remarks.json`（由统一变量页保存，`SetVariableRemark`；不会创建 control、不写 `hud-bus.json`、不写 `hud-variables.json`，也不在项目导出 extras 里）。`RemarkFor` 可读取；`mfd-pages.json.remarks` 的既有地形说明仅作为数据变量初始显示值。

## 7. 代码位置

- `src/WtHud.Core/Control/DeviceId.cs`、`MfdId.cs`、`HudControlBus.cs`、`HudLayoutBus.cs`、`MfdDocumentPolicy.cs`
- `src/WtHud.Mfd/MfdDocumentService.cs`、`MfdBusControlFactory.cs`
- `src/WtHud.Editor/EditorWindow.MfdBus.cs`、`EditorWindow.MfdPages.cs`
- `src/WarThunderHud/Engine/HudProjectRenderer.cs`、`Program.cs`（总线变量/opt 同步）


## 8. 共享控制布局（三布局统一，最新）

> 自本次改动起，`layout.bus.controls / parents / remarks` 的旧写法仅保留向后兼容；三套官方布局全部只用 role 绑定。

### 8.1 唯一官方控制集：`configs/control/official-control-layout.json`

- `controls`：29 个共享控件（`show_hud` 总开关 + 元素开关），均由 `HudControlBus.ApplyOfficialLayout` 在 `LoadOrCreate` 时合并进 `hud-bus.json`（已有值保留，旧 feature 控件 `feature_heading` / `tapes` / `dataBlock` / `bankScale` / `navigation` / `formation` / `alerts` / `splash_enabled` 作为缺省播种）。
- `roles`：语义角色 → 控件（`master`→`show_hud`、`fpm`→`show_fpm`、`pitch_ladder`→`show_pitch_ladder`、`horizon`→`show_horizon`、`heading`→`show_heading`、`speed`、`alt`、`fuel`、`aoa`、`bank_scale`、`w`、`data_block`、`g`、`mach`、`tas`、`accel`、`vy`、`nose_ref`、`nav`、`edge`、`notice`、`splash`、`formation`、`custom`、`alert_overspeed`、`alert_aoa`、`alert_stall`、`alert_sinkrate`、`alert_pullup`、`alert_bingo`、`alert_status`）。
- 总开关 `show_hud`（官方 `showHud`，默认 true）：`Program` 实时循环/预览在 prims 生成后清空；所有子控件 `parent=show_hud`（`show_horizon` 的父是 `show_pitch_ladder`；`show_g/mach/tas/accel/vy` 的父是 `show_data_block`）。
- 未被某布局调用的开关只改 `hud-bus.json` 的值，不影响该布局显示（no-op）。

### 8.2 视图侧只写 role

`hud-layout.hudlayout` 的 `bus`：

```json
{ "schemaVersion": 1, "bindings": [
  { "role": "master", "target": "layout" },
  { "role": "fpm", "target": "module:sci.fpm" }
] }
```

- `HudLayoutBusBinding.Role` 经 `HudControlBus.ResolveBindingControl` 解析成官方控件；`HudControlBus.Validate` 拒绝未知 role；`HudProjectRenderer.BusHidden` 用生效值（父级 AND）隐藏命中 target 的模块/unit。
- 三视图映射：
  - **布局2**：feature `fpm/pitchLadder/heading/bankScale`；`target.speedTape`/`altTape`、`target.gauges.aoa/ias/fuel`、`target.w`、`dataTL/dataTR`、`accel`/`vy`、`nav`/`edge`/`notice`/`splash`、`alerts.*` 分项。
  - **FFR-31MR/D**：`sci.fpm/pitch/heading/speed/alt/fuel/reticle.w`；告警变色 `colorExpression` 与 `show_alert_*` 相与（关闭只停止变色）。
  - **布局1（1.0 重写）**：15 feature 模块；`master/fpm/pitch_ladder/horizon/heading/bank_scale/nose_ref/data_block/speed/alt/nav/edge` 绑定；classic `speedTape/altTape`、`navFriendly/navEnemy/navUnits/edgeReturn` 分组一次构建；告警由 `show_alert_*` 在 `BuildFeature` 内分项门控。
- 旧 FFR 自定义控件（`hud_master`、`ffr_fuel_show`、`ffr_heading_show`）与 `ffr-31mr` 页已移除；FFR 的 FPM/梯/航向/燃油/告警全由共享控件驱动。

### 8.3 官方 MFD「HUD 元素」页

- `MfdOfficialControls.EnsureOfficialControlsPage`（`MfdDocumentService.OfficialDocument`、`MfdPageRenderer.LoadDocument`）幂等补齐 `page.elements`，行 `ControlId` 指向共享控件，Label 用官方 remark；当前 31 行、4 页。
- 既有官方显示页的 `row.showHud`、`row.ladder`、`row.fpm`、`row.splashEnabled` 自动改绑 `show_hud`、`show_pitch_ladder`、`show_fpm`、`show_splash`（`ControlId`）。空 `controlId` → 官方控件的首次迁移不算非增量、不追加 MFD ID。
- 官方行与元素页行共用同一个 `hud-bus.json` 值；`MfdBusControlFactory` 读写总线；`SyncFromConfig` 不覆盖官方共享控件，`BuildConfig` 把 `show_hud/show_fpm/show_pitch_ladder/show_splash` 生效值投影回旧字段，避免 MFD SAVE 用 `_work` 旧值把总线改回去。
- 其余官方设置页（单位、FOV、隐藏、布局微调、面板、快照、数据链、引擎等）保持原状；全部设置均可在官方页面/元素页找到。

### 8.4 布局1 重写说明

- 新 `configs/styles/布局1/` 为 1.0 工程三件套 + `hud-features.json`（空）；15 个 feature 模块（与旧 0.7.4 布局模块同 ID / 位置 / 颜色默认绿）。旧 `hud-layout.json` + 三色旧版 + 旧预览曾归档 `archive/legacy/布局1-0.7.4/`（已随 v1.0.3 仓库瘦身清理，git 历史可查）。
- 旧版与新版的已知视觉差异：预览无运行时导航友军单位第二行 `AFI ↑`（`opt.NavUnit*` 由实时威胁扫描填充，实机才会出现）；旧版 bankScale 的指针/数值在 1.0 中按 `showPointer/showReadout=false` 关闭以对齐旧外观；其余 FPM/梯/地平线/鼻基准/速度带/高度带/数据块/导航/告警位置一致。
- 编辑器官方风格：`布局1` 单项（1.0 重写）；`布局1:绿色/紫色/黄色` 旧 spec 兼容映射到新布局（默认绿）。


## 9. MFD 1.0 页面结构（六页 + 二级入口 + 快捷页）

### 9.1 顶层页面（顺序固定）

| 顺序 | 页面 | 内容 |
|---|---|---|
| 1 | **快捷** `page.quick` | 玩家在编辑器标记的常用项；本机 `hud-quick.json` 引用行 `LabelKey`，不复制状态；空时显示引导行 |
| 2 | **显示** `page.display` | 10 个二级入口：显示开关 / 姿态元素 / 航向·速度·高度 / 燃油·AOA / 数据元素 / 导航与提示 / 告警显示 / 吊舱·导引头 / 显示效果 / 面板与语言（50 行） |
| 3 | **数值** `page.values` | 8 个二级入口：单位制 / 显示参数 / 告警阈值 / 姿态与校准 / 编队基础 / 编队翼机 / 编队长机与转向 / 经典校准（布局1 专属） |
| 4 | **功能** `page.functions` | 8 个二级入口：自动编队辅助 / 数据链 / 数据链状态 / 配置传递 / 配置收件箱（动态）/ 引擎 / 高级自定义（旧）/ 其他功能 |
| 5 | **记录** `page.records` | 4 个二级入口：快照（特殊页 `page.snapshots`）/ 飞行记录（`page.flightlog`）/ 机型（Builder `page.airframe`）/ 诊断（16 行含 source） |
| 6 | **键位** `page.keys` | 5 个二级入口：显示与界面按键 / 功能按键 / 姿态与转向按键 / 键位工具 / 面板按键 |

- 生成/迁移：`MfdOfficialLayout` 的声明式 `Tree`（`SubSpec.Rows` = 旧 `(pageId, labelKey)` 引用）；`Restructure(doc)` 从旧扁平文档复制行（保留 `ControlId` 覆盖/标签/动作/绑定），并把动态页 `page.snapshots/page.flightlog/page.airframe` 与配置收件箱 `datalink.conn.row.cfgMenu.6.sub.row.cfgInbox.1.sub` 重新挂到新父页；用户自建页追加保留。旧扁平文档迁移幂等、不追加 MFD ID。
- 二级入口行只有 `{Kind:"Submenu", LabelText, SubPageId}`；`MfdPageRenderer.ResolveItems` 对无 `BindingKey/ActionId` 的 Submenu 直接合成 `MfdItem` 并挂载 `SubPage`。
- `MfdPageDocumentAdapter.Export` 不再包含 `page.elements` 顶层页；29 个共享控件分布在显示页 7 个二级入口里（显示开关含 `show_hud`；姿态、航向速度高度、燃油AOA、数据元素、导航提示、告警显示）。`EnsureOfficialControlsPage` 对新树返回 false（幂等 no-op）。

### 9.2 快捷页 `hud-quick.json`

```json
{ "schemaVersion": 1, "items": [ { "key": "row.show_hud" }, { "key": "row.fov" }, { "key": "row.spdOffX" } ] }
```

- 存储：`<dataDir>\hud-quick.json`，本机用户偏好，不随官方风格/项目导出；损坏时回退空快捷页。
- 编辑器：MFD 页面工具栏「快捷页…」→ 列出全部官方二级页行（Toggle/Number/Enum/Text/ReadOnly/KeyBinding/Preset）；勾选、右侧排序（上移/下移/移除），保存即写文件；快捷页引用的是同一 `MfdItem`（来自解析后的页面行），切换/编辑作用于同一总线控件或同一设置。
- 解析：`MfdPageRenderer.BuildEffective` 解析完全部子页后，按 `hud-quick.json` 顺序从 `LabelKey → MfdItem` 取项；缺失引用跳过；无有效项显示 `row.quickEmpty` 引导。`GetStamp` 包含 `hud-quick.json` 与布局文件，改动后 MFD 刷新。
- 视图专属：行带 `views:["classic"]` 时在其他布局下 `WithDisabled("当前布局未使用")` 灰显（快捷页同样）；共享行（如 FOV/FPM）不受影响。

### 9.3 视图身份

- `hud-layout.hudlayout` 新增 `viewId`：布局1=`classic`、布局2=`target`、FFR-31MR/D=`ffr-31mr`（`OfficialStyleApplier.ImportFolder` 保留）。旧布局无 `viewId` 时 `MfdViewContext` 按模块名推断（`sci.*`→ffr、`target.*`→target、否则 classic）。
- `MfdViewContext.Resolve(dataDir)` 在 `BuildEffective` 调用；`HudPageItemRecord.views` 与当前 view 不匹配 → `MfdItem.WithDisabled` 禁用并显示原因。
- 当前视图专属行：`数值 → 经典校准（布局1）` 的 16 行（旧 `display.layout` 的速度/高度/航向/数据块/导航/构型/编队偏移与缩放——classic `BuildFeature` 仍读取）。其它两视图灰显；经典视图可用。


### 9.4 清理（当前最终形态）

- 共享控件/role：**29** 个（移除三视图都无消费者的 `show_formation`、`show_custom`）。
- 顶层 6 页，二级入口：显示 10 / 数值 7 / 功能 6 / 记录 4 / 键位 5；文档页 **38**。
- 数值页已撤掉「经典校准（布局1）」（原布局微调 16 行）；`cfg.Layout.*` 仍为旧配置兼容读取但不作为 MFD 设置。
- 功能页已撤掉「引擎」（旧 `row.engine*` 开关只影响旧非项目引擎，1.0 project 不读）和「高级自定义（旧）」（旧 0.6 自定义编辑器入口）；功能页最终入口：编队辅助（原“自动编队辅助”）、数据链、数据链状态、配置传递、配置收件箱、其他功能。
- 视图专属行：`row.tapeRadar`=classic+target（FFR 无雷达高度元素）、`row.radarAltUnit`=classic+target、`row.configDebug`=classic、`row.playerName`=target；其它布局灰显「当前布局未使用」（快捷页同样）。1.0.0 起长按瞄准改为可绑定键位 `row.keyAimHold`（全布局可用，不再用灰显的 `row.aimRmb` 开关）。
- `MfdOfficialLayout.UpgradeNewTree` 幂等升级旧六页树文档：删旧子页/菜单/共享控件行、改名、补 Views；不升 ID、无 backup-mfd。


## 10. 三布局 HUD 功能统一（校准 / 编队 / 单位）

- `HudProjectRenderer.WithFlightVariables` 注入共享变量：`roll_coupling`、`bank_coupled`、`fpm_trim`、`fpm_aos_sign`、`ladder_offset_ydg`、`speed_value`、`tas_value`、`speed_unit_label`、`alt_value`、`alt_unit_label`、`radio_alt_value`、`alt_tape_value`。
- FFR：`sci.pitch`/`sci.reticle` rotation `-bank_coupled`；`sci.fpm` 用 `fpm_aos_sign * aos` 与 `aoa - 1.8 + fpm_trim`（保留 -1.8 基线）；speed/alt RingTape 在 kt/ft 下由 `ApplyUnitDisplayAdaptation` 换算 anglePerUnitDeg/tick/label/max。
- target：speed/alt tape、gauges IAS、TAS/alt/radioAlt readout 用 display 变量；IAS dial max kt 调整；altTape 用 `alt_tape_value`（tapeRadar 可切雷达）。
- 经典：pitchLadder + ladderOffset；bottomAlerts 恢复 gear/flaps/airbrake/transit 状态；formation feature 接入三布局。
- `FormationOnly`：Render 循环中只保留 formation + 告警/状态（classic speedAlerts/bottomAlerts、target alerts/notice/edge）。
- `aimRmb`/`tapeRadar`/`radarAltUnit` 的 views 标记见 §9.4；预览同步读取这些配置。
