# 官方风格（1.0）

官方风格统一放在 `configs/styles/`，随发布包一起分发；三套均为 1.0 工程格式（`hud-layout.hudlayout` / `hud-modules.hudmodules` / `hud-color.hudcolor`）。**只发独立配置文件，不发 `.wthudpkg` 整包。**

| 风格 | 文件 | 预览 |
|---|---|---|
| 布局1 | `布局1/hud-layout.hudlayout`、`hud-modules.hudmodules`、`hud-color.hudcolor`、`hud-features.json` | `布局1/preview.png` |
| 布局2 | `布局2/hud-layout.hudlayout`、`hud-modules.hudmodules`、`hud-color.hudcolor` | `布局2/preview.png` |
| **FFR-31MR/D** | `FFR-31MR-D/hud-layout.hudlayout`、`hud-modules.hudmodules`、`hud-color.hudcolor`、`hud-features.json`、`hud-bus-remarks.json` | `FFR-31MR-D/preview.png` |

- **布局1**（原 0.7 布局的 1.0 重写，19 placements / 19 modules）：全部由 1.0 feature 模块驱动，保留原布局的绿色主题、两侧速度/高度带、左上数据块、姿态梯、构型提示、告警与击落播报。详见 `布局1/README.md`。
- **布局2**（33 placements / 33 modules / 51 units）：环形仪表 AOA / IAS / FUEL、击落播报、瞄准布局、俯仰梯裁剪、镜像条带、`uiScale 0.65`。详见 `布局2/README.md`。
- **FFR-31MR/D**（12 placements / 12 modules / 67 units）：顶部半环航向、左右纵向立体环（IAS/ALT，4.5°/45° 对称）、外置俯仰梯、只滚转地平线、FPM、右下燃油环表、POI 方向指示器（`poi → accent` 青蓝）、超速/AOA/失速/下降率告警变色；`hud-features.json` 只关闭旧引擎 `fpm`（由 `sci.fpm` 自定义 FPM 接管）。详见 `FFR-31MR-D/README.md`。
- 三套均为 1.0 数据目录，**不要与旧版 `hud-layout.json` 旧格式混放**；`hud-config.json`（按键/玩家名/击落播报开关）不属于风格文件，不会被覆盖。
- 编辑器统一用「导入布局」入口（顶部按钮 / `文件 → 导入布局…`）：官方布局和自定义布局是同一套配置；文件名不必是标准名（按后缀/内容识别）。可选官方「布局1」「布局2」「FFR-31MR/D」，也可选任意自定义布局文件夹；单文件（如 `.hudcolor`）只替换对应配置。导入前自动备份到 `data\backup-import-时间戳\`，`hud-config.json` 不改动。CLI：`WtHud.Editor.exe --import-layout <文件夹> --dir <数据目录>` / `--import-color <文件>` / `--apply-style 布局1|布局2|FFR-31MR-D`。
- 具体导入步骤见各风格目录的 `README.md`。
