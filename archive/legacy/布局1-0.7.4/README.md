# 官方风格 · 布局1（经典风格 · 引擎迁移）

老 HUD（0.7.4 现役布局）通过引擎 `legacyEngine` 全量路径迁移的官方版本。与旧渲染器逐像素一致
（1280×720 对比 diff 0），保留旧版完整功能；按配置文件发放，不打整包。

![布局1-经典-绿色](布局1-绿色.png)

三套颜色仍**单独保存**（旧版三套默认配色）：

```text
configs/styles/布局1/
  hud-layout.json                 旧版布局（0.7.4 现役）
  hud-features.json               { "features": { "legacyEngine": true } }
  colors/布局1 绿色.wthud-color.json
  colors/布局1 紫色.wthud-color.json
  colors/布局1 黄色.wthud-color.json
  布局1-绿色.png / 布局1-紫色.png / 布局1-黄色.png
```

## 在编辑器里一键切换

编辑器统一「导入布局」入口（顶部按钮 / `文件 → 导入布局…`）→ 官方布局 → 选择本风格（布局1 可选绿/紫/黄）。
当前数据会先备份到 `data\backup-import-时间戳\`；`hud-config.json` 不改动。
CLI：`WtHud.Editor.exe --import-layout <本风格文件夹> --dir <数据目录>`。

## 使用

布局1 是**旧版数据目录**（不是 1.0 工程）：请勿与 `hud-layout.hudlayout` 等新三件套混放，
否则 HUD 会进入 1.0 工程模式而忽略这份旧布局。

1. 复制 `hud-layout.json`、`hud-features.json` 到数据目录；
2. 选一套颜色，复制为数据目录下的 `hud-color.json`（覆盖旧颜色）；
3. 重启 HUD（或 `F11` 退出后重新 `overlay`）。

编辑器方式：`文件 → 导入布局…` 选择本文件夹（整套）并选颜色；
再到 `引擎工作台 → 引擎功能` 勾选「旧 HUD 全量引擎路径（legacyEngine）」，或把
`hud-features.json` 放进数据目录。保存后重启 HUD。

- 引擎迁移：`legacyEngine` 打开全部旧模块的引擎路径（航向/速度/高度/数据块/告警/状态/导航/
  俯仰梯/坡度/FPM 等）；`examples/legacy-default` 是同一布局的 HudUnit 语义参考。
- 旧版内置导航（含旧内置敌方机场 `navEnemy`）随布局1保留，属于官方旧 HUD 原有功能；
  1.0 自定义引擎/布局2 不提供敌方位置。
- 验证：`legacyEngine` 与旧渲染器 1280×720 diff 0；绿/紫/黄三套颜色已分别出预览。
