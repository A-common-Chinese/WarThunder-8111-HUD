# WtHud 1.0.0 使用手册 · 第一个正式版（胶片风格）

> 定稿：2026-12-27。内容 = 用户最终修订的 Word 稿（16:46 保存版）；版式 = 原来的「纸质报告 × 微缩胶片」风格。

## 正式交付物

| 文件 | 说明 |
|---|---|
| `out/使用手册.pdf` | **正式版 PDF**：45 页（1 页原版封面 + 44 页内容）；胶片/纸质风格；封面沿用原 30 页设计版的封面（Code128 短链条码、适用/内容/边界、绿色印章）；内页为暖纸底 + 宋体 + 绿色章节头 + 绿栏提示框；章节开头的「本章目标 / 前置条件」为浅绿底面板（绿色小标题 + 深色正文，上下绿线）；15 章 + 附录 A–D；带 17 条书签、PDF 页面标签（封面 / 1–44）、TOC 页码自动对应 |
| `out/使用手册-可编辑稿.docx` | **内容源稿**（用户最终 Word 稿，Word 版式，52 页）；改内容就改它 |
| `out/使用说明.txt` | 随包快速上手说明（1.0.0） |

桌面 `C:\Users\noapi\Desktop\`、仓库根 `wt-hud\`、测试环境 `wt-hud-test\` 各有一份同名副本。

## 为什么不是 Word 排版了

上一轮错误地把 Word 稿直接导成了 PDF；原 30 页胶片版及排版源在清理时被误删。已从 WPS 缓存找回原 14:50 胶片版 PDF（作封面与风格参照），并从会话记录恢复旧排版源的大部；最终用「最终 Word 内容 + 原胶片视觉」重新排版：

- 封面：原设计版封面页（14:50 版，干净定稿封面）原样保留。
- 内页：从最终 Word 逐块读取（标题、段落、38 张表、20 张图、提示/代码块、状态机列表），用与旧版一致的纸张颗粒、宋体/绿色/胶片式页眉页脚重新流排（Paged.js）。
- 由于是重新流排，页数 **45 页**（旧版 30 页），部分分页与旧版不同；内容以最终 Word 为准（含布局1 默认预览、第 5 章布局1 超速告警示例、用户所有文字修订）。
- 旧版 30 页 PDF 只作封面与风格参照，不再作为交付物。

## 重新生成（改完 Word 后）

```powershell
cd wt-hud\docs\manual\themed
$py = "C:\Users\noapi\.dsh\dsh-runtimes\dsh-primary-runtime\dependencies\python\python.exe"
& $py -X utf8 build_themed.py          # Word -> manual-themed.html（内容页，不含封面）
# Chrome 渲染（约 43 页）
& "C:\Program Files\Google\Chrome\Application\chrome.exe" --headless=new --disable-gpu --no-sandbox `
  --user-data-dir="$env:TEMP\wthud-themed-final" --no-pdf-header-footer `
  --run-all-compositor-stages-before-draw --virtual-time-budget=25000 `
  --print-to-pdf="$PWD\manual-themed.pdf" "file:///$($PWD.Path -replace '\\','/')/manual-themed.html"
python -X utf8 assemble.py             # 加封面/书签/页面标签 -> 使用手册-胶片风格.pdf
```

然后把 `使用手册-胶片风格.pdf` 复制覆盖 `使用手册.pdf`（桌面、`wt-hud\`、`wt-hud-test\`、`out\`）。

- `themed/assets/`：`cover.pdf`（原版封面单页）、`cover-old.jpg`、`paper-grain.png`、`icon.png`、从 Word 提取的 16 张正文图（`docimg_*`）。
- `themed/paged.polyfill.js`：Paged.js 0.5.0 运行时（已固化，无需 node_modules）。
- 修改 Word 后需同步根目录 `wt-hud\使用手册-可编辑稿.docx`（`build_themed.py` 读取该文件）；Word 保持 Word 版式作为编辑源，PDF 由脚本按胶片风格生成。
- 如果只改少量文字并希望保持当前分页，可直接用 Word 导出（但版式是 Word 风格）。

## 当前目录

- `out/`：正式 PDF、Word 可编辑稿、使用说明（最终三件）
- `themed/`：胶片风格重排源（脚本 + 素材 + 生成结果）
- `README.md`：本说明

此前清理掉的旧样张、预览、旧基线 Word、旧 30 页设计版等临时文件不再保留；`wt-hud-test` 布局1 备份与项目源码未动。

## 2026-12-27 17:3x 修订：本章目标 / 前置条件面板

- 用户反馈“本章目标和前置条件的文本貌似没显示或者色号不明显”。旧版把它们渲染成了普通三列表格（首列仅 23% 宽、值被压成多行、与正文区分弱）。
- 现在 `build_themed.py` 识别 `本章目标 / 前置条件` 表格，改为专用 `.objbar` 面板：浅绿底 `#EDF1E5`、上下绿线；标签用深绿 `#1B5234` 加粗；值用 10pt 加粗深色 `#181D17`，左右两栏（1.4 : 1）；避免被误认为正文。
- 同时把正文行距/段距/表距略微收紧（10pt→9.9pt、1.72→1.66 等），消掉两处只剩一两行的近空白续页；页数 47 → 44（封面 + 43 页内容）；目录页码自动重算、书签同步。

## 2026-12-27 18:2x 修订：安装章节同步统一安装器

- 第 01 章：1.1 改为「便携版与统一安装器」；写入「可选附件」页两个勾选项（离线地图包 TerrainKit 250 MB / 飞行工具 FlightLog 80 MB，默认勾选可取消）；写清安装路径（terrain-kit\、FlightLog\、%LocalAppData%\WtHud\terrain）与开始菜单入口；便携版补充独立附件说明。
- 第 06 章：地形数据安装改为「统一安装器勾选离线地图包 → 开始菜单 WtHud 离线地图包（首次转换）→ 写入 %LocalAppData%\WtHud\terrain」；同步检查项。
- 第 12 章：FlightLog 来源改为统一安装器可选「飞行工具」/ 独立 tools 包；同步报告目录、前置条件、说明字样。
- 第 11、14、15 章与附录：同步离线地图包/飞行工具表述；附录文件表加入 terrain-kit\、FlightLog\ 行并更新 terrain\maps 行。
- 重新流排后 45 页（1 封面 + 44 内容），目录/书签自动同步。
