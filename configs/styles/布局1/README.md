# 官方风格 · 布局1

布局1 已基于原 0.7.4 布局重写为 **1.0 工程格式**（`hud-layout.hudlayout` / `hud-modules.hudmodules` / `hud-color.hudcolor`），默认绿色主题（旧版绿色配色）。旧版文件与三色旧版预览归档在仓库根 [archive/legacy/布局1-0.7.4/](../../../archive/legacy/布局1-0.7.4/)。

- 19 个模块均为 1.0 feature 模块：`altTape`、`bankScale`、`bottomAlerts`、`dataBlock`、`edgeReturn`、`fpm`、`heading`、`horizon`、`navEnemy`、`navFriendly`、`navUnits`、`noseRef`、`pitchLadder`、`poiIndicator`、`speedAlerts`、`speedTape`、`formation`、`classic.formation`、**`splash`**。
- **`splash`（击落播报/SPLASH，2026-12-26 补回 1.0 迁移遗漏）**：经典 `HudGeometry.AddSplash` 的 1.0 对应实现——`feature:"splash"` + `placement offset(0,-6)`（屏幕中心上方 6°，a=1 时与旧 `y=cy−6·pxDeg` 一致）、`fontScale=1`、`order=900`；实心绿底 + `SPLASH`/`击落`（两字固定字距）+ 被击落目标名；由 `cfg.SplashEnabled`/`hudMsgWatcher` 驱动（只认自己击落；`show_splash` 生效）。`bus.bindings` 增加 `role:"splash" → module:splash`。预览：`preview ... splash`（1280×720 实测 124 prims，含 18 条底色线 + SPLASH/目标名）。
- `poiIndicator`（POI 方向指示器）：激活 POI 时在 HUD 中心区域画一条竖线（默认 `halfHeightDeg=5.5`、`maxOffsetDeg=35`、`lineWidth=1.3`）；横向位置 = POI 相对机头的方位角（+右 / -左），竖线在正中间 = 机头对准 POI；超出 ±35° 贴边并显示小箭头。使用 `/map_obj.json` 的自机/POI 坐标 + 航向，不读敌方信息。预览可用 `WT_PREVIEW_POI_BEARING=0/12/-18` 注入样例。
- 共享控制：`bus.bindings` 使用官方 role（master/fpm/heading/pitch_ladder/horizon/bank_scale/nose_ref/data_block/speed/alt/nav/edge/splash）映射到对应 feature 模块；告警类在渲染器内按 `show_alert_*` 生效值分项门控。
- 官方 MFD「HUD 元素」页（`page.elements`）集中提供全部共享开关；官方 MFD 显示/引擎/数据链/面板等页保留。
- 样式可通过编辑器 `--apply-style 布局1` 应用（1.0 直接生效，不再需要颜色后缀）。

预览：`preview.png`（1280×720，est）。
