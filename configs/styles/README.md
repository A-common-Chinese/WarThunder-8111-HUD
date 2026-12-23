# 官方风格（1.0）

自本次起，官方风格统一放在 `configs/styles/`，随发布包一起分发。**只发独立配置文件，不发
`.wthudpkg` 整包**；布局1的三套颜色仍单独保存。过时的俄式风格预览已移除。

| 风格 | 形态 | 文件 | 预览 |
|---|---|---|---|
| 布局1（经典风格 · 引擎迁移） | 旧版布局 + `legacyEngine` 全量引擎路径 | `布局1/hud-layout.json`、`hud-features.json`、`colors/布局1 {绿色,紫色,黄色}.wthud-color.json` | `布局1/布局1-{绿色,紫色,黄色}.png` |
| 布局2（目标风格） | 1.0 工程三件套（新引擎） | `布局2/hud-layout.hudlayout`、`hud-modules.hudmodules`、`hud-color.hudcolor` | `布局2/preview.png` |
| **FFR-31MR/D（新官方 · 科幻三环）** | 1.0 工程三件套 + `hud-features.json`（关闭旧引擎 FPM） | `FFR-31MR-D/hud-layout.hudlayout`、`hud-modules.hudmodules`、`hud-color.hudcolor`、`hud-features.json` | `FFR-31MR/D/preview.png` |

- 布局1：老 HUD 现役布局，走 `legacyEngine`；与旧渲染器 diff 0；保留旧版完整功能与旧三套颜色。
- 布局2：新三件套，含三环、击落播报、瞄准布局、俯仰梯裁剪、镜像条带；`uiScale 0.65`。
- FFR-31MR/D：参考科幻三环 HUD 的定制官方布局——顶部半环航向、左右纵向立体环（IAS/ALT，4.5°/45° 对称）、外置俯仰梯、只滚转地平线、FPM、右下燃油环表、POI 方向指示器（`poi → accent` 青蓝）、超速/AOA/失速/下降率告警变色；12 placements / 12 modules / 67 static units（含 poiIndicator POI 方向指示器；POI 颜色走主题 `poi → accent`；IAS/ALT 值框已去黑色底板、透明底；IAS/ALT 内侧三角标旁分别有 Mach / RALT 读数）。详见 `FFR-31MR-D/README.md`。
- 形态不同，**不要混放**：布局1 是旧版数据目录；布局2 / FFR-31MR/D 是 1.0 数据目录。
- `hud-config.json`（按键/玩家名/击落播报开关）不属于风格文件，不会被覆盖。
- 编辑器统一用「导入布局」入口（顶部按钮 / `文件 → 导入布局…`）：官方布局和自定义布局是同一套配置；
  文件名不必是标准名（按后缀/内容识别）；想基于官方另做自己的 HUD，用 `文件 → 新建 HUD 项目…`；
  可选官方「布局2」「布局1 绿/紫/黄」，也可选任意自定义布局文件夹；单文件（如 `.hudcolor`）只替换对应配置。
  导入前自动备份到 `data\backup-import-时间戳\`，`hud-config.json` 不改动。CLI：
  `WtHud.Editor.exe --import-layout <文件夹> --dir <数据目录>` / `--import-color <文件>`。
- 具体导入步骤见各风格目录的 `README.md`。
