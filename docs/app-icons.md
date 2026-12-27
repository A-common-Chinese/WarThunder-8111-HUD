# 应用图标（工作台 / FlightLog）

| 应用 | 图 | 源文件 | 产物 |
|---|---|---|---|
| 工作台 `WtHud.Editor.exe` | 图1：头盔 + 大扳手 | `assets/icon-sources/workbench-source.jpg` | `src/WtHud.Editor/Resources/workbench.ico`（16–256 多尺寸） |
| 飞行日志 `FlightLog.exe` / 报告 favicon | 图2：头盔 + 记录板 | `assets/icon-sources/flightlog-source.jpg` | `tools/flightlog/assets/flightlog.ico`、`flightlog.png`、`flightlog-favicon.png` |

预览：`docs/screenshots/icon-workbench.png`、`icon-flightlog.png`、`icons-small-sizes.png`；从 exe 提取的 32px 图标：`icon-workbench-exe-extracted.png`、`icon-flightlog-exe-extracted.png`。

## 图标处理

源图是白底 2048×2048，右下角带“豆包 AI 生成”水印。`scripts/build-icons.py`（bundled Python + Pillow + numpy）：

1. 抹掉右下角灰色水印（只处理灰色中间调，不动深色描边、白色记录板/工具）。
2. 从四边做白底漫水填充 → 透明抠图（保留头盔/面罩内部白色高光）；裁到内容包围盒。
3. 合成到深蓝蓝图格纹圆角底板（工作台 `#0D3A79→#082958`，FlightLog `#0C3D6E→#082A50`，圆角 22%）+ 轻柔投影 + 亮青内描边，和编辑器蓝图主题成一家。
4. 输出 9 个尺寸的 `.ico`（16/20/24/32/40/48/64/128/256）以及 512px 预览。小尺寸在深色任务栏可辨认（见 `icons-small-sizes.png`）。

重新生成：`python scripts/build-icons.py`（源码里改了图后可重跑）。

## 接线

### 工作台（WtHud.Editor）

- `WtHud.Editor.csproj`：`<ApplicationIcon>Resources\workbench.ico</ApplicationIcon>` + `<Resource Include="Resources\workbench.ico" />`（嵌入 exe 与 WPF 资源）。
- `EditorWindow.xaml`：`Icon="Resources/workbench.ico"`（窗口标题栏 / 任务栏图标）。
- 安装器的“WtHud 自定义编辑器”快捷方式直接指向 `WtHud.Editor.exe`，自动使用新图标。
- 任务栏/资源管理器：`ExtractAssociatedIcon(WtHud.Editor.exe)` 已确认是头盔+扳手图标。

### 飞行日志（FlightLog）

- `tools/flightlog/assets/`：图标资源随源码提交；`flightlog-favicon.png` 是 64px 版本用于报告内联 favicon。
- `tools/flightlog/build_exe.bat` 与 `scripts/build-tools.ps1`：PyInstaller 增加
  `--icon <abs>\flightlog.ico` 与 `--add-data "<abs>\assets;flightlog\assets"`（`--specpath` 在 `build_tmp`，源路径必须绝对，否则 PyInstaller 会按 spec 目录找）。
- `tools/flightlog/appicon.py`：`apply(root)` 在 `launch.py` 的 3 个 Tk 窗口与 `picker.py` 的玩家选择窗口设置 `iconbitmap`（当前窗口 + default）；onefile 下从 `sys._MEIPASS/flightlog/assets` 找，源码运行从 `tools/flightlog/assets` 找；代码里也保留 `iconphoto` PNG 兜底。
- `tools/flightlog/report.py`：`inject_favicon` 把 `flightlog-favicon.png` 作为 `data:image/png;base64,…` 内联进报告 `<head>`，浏览器标签页显示记录板图标；报告仍完全自包含（`selftest.py` 的自包含检查改为只放行 `<link rel="icon">` 的 data URI）。
- 已用 PyInstaller 重新构建 `tools/flightlog/dist/FlightLog.exe`（30.1MB，2026-12-25 23:40）并复制到 `wt-hud-test/FlightLog.exe`；`ExtractAssociatedIcon` 确认是头盔+记录板图标；`archive_viewer` 确认包内含 `flightlog/assets/flightlog.ico|png|-favicon.png` 与 `appicon` 模块。

## 验证

- `python scripts/build-icons.py`：生成 4 个 ico/png + 3 个预览；水印已去除；背景透明（圆角外）。
- `WtHud.Editor.exe` 重建并部署：启动正常、标题栏新图标可见；`selftest` 962 PASS / 0 FAIL；`WtHud.sln` 0 error。
- `FlightLog.exe` 重建：PyInstaller 成功；`FlightLog selftest 1327/1327 PASS`（含更新后的自包含检查）；`inject_favicon` 输出 11.9KB 带 `rel="icon"` 的 head；Tk `iconbitmap` 调用无异常。
- `wt-hud-test/SHA256.txt` 已加入 `FlightLog.exe` 哈希；Editor 哈希 `11BC7289…41A8`，FlightLog `1DBCB558…D8E4`。
- 未改：`WtHud.exe` 主 HUD 图标仍为原 `wthud.ico`；`wrpl-acmi.exe`、安装器 setup 图标未改（如需要可另换）。
