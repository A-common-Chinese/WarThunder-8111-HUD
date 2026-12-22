# 官方风格 · 布局2（目标风格）

目标参考风格（1.0 工程三件套）。以 `examples/target-hud-approx` 为源，按配置文件发放，不打整包。

![布局2-目标风格](preview.png)

包含：

- `uiScale: 0.65`，1280×720 设计基准，4K 等比放大；
- 三环仪表：AOA（-10..30°）/ IAS（0..1600 km/h）/ FUEL（剩余油量比例 + `hh:mm` 油量时间）；
- 击落播报 `target.splash`（SPLASH / 击落）；
- **POI 方向指示器** `poiIndicator`（与布局1同一个 feature/参数）：激活 POI 时中心区域显示竖线，横向=POI 相对机头方位，居中=机头对准；±35° 外贴边+箭头；无 POI 时隐藏；

- 瞄准模式（`Z` / 按住右键）：航向/坡度/W 上移 7°，俯仰梯下移 5°，左右条带与数据块外移 7°，
  三环下移 4°，击落播报上移 7°；
- 俯仰梯裁剪带（720p y≈195..551，对应参考图红线）、±90° 范围、机头基准线在 A/H 内侧；
- 左右条带与数据块镜像、A/H 短线居中；
- 不含敌方位置/目标锁定等 8111 无法提供的数据。

## 文件（均为独立配置，不含 `.wthudpkg`）

```text
configs/styles/布局2/
  hud-layout.hudlayout      布局（含 uiScale、aim、落位）
  hud-modules.hudmodules    模块/单位/文本/参数
  hud-color.hudcolor        颜色主题
```

`hud-config.json`（按键、击落播报开关、玩家名等）属于本机设置，**不随风格发放**；需要击落播报时
在设置里启用并填写玩家名即可，不会覆盖你的按键。

## 共享控制（官方 HUD 元素页 / 角色绑定）

- 不自带控件/总开关；全部元素开关来自共享 `configs/control/official-control-layout.json`，官方 MFD 为 1.0 六页结构（快捷/显示/数值/功能/记录/键位），共享开关在 显示 的二级页里（29 个控件）。
- `bus.bindings` 用 role 映射：`master`→`layout`；`fpm`→`fpm`；`pitch_ladder`→`pitchLadder`；`horizon`→`horizon`；`heading`→`heading`；`bank_scale`→`bankScale`；`speed`→`target.speedTape` + `target.gauges.ias.`；`alt`→`target.altTape`；`fuel`→`target.gauges.fuel.`；`aoa`→`target.gauges.aoa.`；`w`→`target.w`；`data_block`→`target.dataTL/dataTR/accel/vy/is/b`；`g/mach/tas`→`target.dataTL.g/m/ts`；`accel`→`target.accel`；`vy`→`target.vy`；`nav`→`target.nav`；`edge`→`target.edge`；`notice`→`target.notice`；`splash`→`target.splash`；`alert_*`→`target.alerts.*` 对应单位。
- 本布局没有的元素（如 FFR 专属/旧引擎 `speedAlerts`/`bottomAlerts` 等）的共享开关只改总线值、不影响显示；`显示 → 显示开关 / 姿态元素 / 导航与提示` 里的 FPM/俯仰梯/总开关/击落播报改绑同一总线控件；`playerName` 为布局2 专属 `views:["target"]`（其它布局灰显）。
- 告警分项：`show_alert_overspeed`/`show_alert_aoa`/`show_alert_stall`/`show_alert_sinkrate`/`show_alert_pullup`/`show_alert_bingo`/`show_alert_status` 分别控制对应 `target.alerts` 单位；关一个不影响其他。

## 在编辑器里一键切换

编辑器统一「导入布局」入口（顶部按钮 / `文件 → 导入布局…`）→ 官方布局 → 选择本风格（布局1 已于 1.0 重写，默认经典绿；旧三色归档在 `archive/legacy/布局1-0.7.4/`）。
当前数据会先备份到 `data\backup-import-时间戳\`；`hud-config.json` 不改动。
CLI：`WtHud.Editor.exe --import-layout <本风格文件夹> --dir <数据目录>`。

## 使用

1. 全新 1.0 数据目录：把三个文件复制进去（文件名保持 `hud-layout.hudlayout` /
   `hud-modules.hudmodules` / `hud-color.hudcolor`），启动 HUD；
2. 或编辑器：`文件 → 导入布局…` 选择本文件夹整套导入（或分别选择单文件）；
3. 不要与旧版 `hud-layout.json` 混放；1.0 目录里有 `.hudlayout` 时以工程模式为准。

来源：`examples/target-hud-approx`；布局2加入 POI 方向指示器后为 `placements=33 modules=33`（同一 feature `poiIndicator` 与布局1共享）。
