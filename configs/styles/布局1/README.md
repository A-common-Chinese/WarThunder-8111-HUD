# 官方风格 · 布局1（经典风 · 1.0 重写）

原 0.7.4 经典布局已重写为 **1.0 工程格式**（`hud-layout.hudlayout` / `hud-modules.hudmodules` / `hud-color.hudcolor`），默认绿色主题（旧版绿色配色）。旧版文件与三色旧版预览归档在 `archive/legacy/布局1-0.7.4/`。

- 15 个元素均为 1.0 feature 模块：`altTape`、`bankScale`、`bottomAlerts`、`dataBlock`、`edgeReturn`、`fpm`、`heading`、`horizon`、`navEnemy`、`navFriendly`、`navUnits`、`noseRef`、`pitchLadder`、`speedAlerts`、`speedTape`。
- 共享控制：`bus.bindings` 使用官方 role（master/fpm/heading/pitch_ladder/horizon/bank_scale/nose_ref/data_block/speed/alt/nav/edge）映射到对应 feature 模块；告警类在渲染器内按 `show_alert_*` 生效值分项门控。
- 官方 MFD「HUD 元素」页（`page.elements`）集中提供全部共享开关；官方 MFD 显示/引擎/数据链/面板等页保留。
- 样式可通过编辑器 `--apply-style 布局1` 应用（1.0 直接生效，不再需要颜色后缀）。

预览：`preview.png`（1280×720，est）。
