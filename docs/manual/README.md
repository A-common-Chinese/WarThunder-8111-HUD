# WtHud 使用手册 · 胶片风格（当前 1.0.2；1.0.3 文档待重编）

> 仓库瘦身（v1.0.3-rc.1 后）：`out/使用手册.pdf`、`themed/使用手册-胶片风格.pdf`、`out/使用手册-1.0.2.docx`（与可编辑稿相同）、`backup/使用手册-可编辑稿-v1.0.0.docx` 与旧封面素材已清理；正式 PDF/Word 只保留仓库根 `使用手册.pdf` / `使用手册-可编辑稿.docx`，`out/` 保留可编辑稿与使用说明，胶片 PDF 由下方脚本重新生成到 `themed/`（历史段落中的旧路径仅作记录）。

> 定稿：2026-12-27。内容 = 用户最终修订的 Word 稿（16:46 保存版）；版式 = 原来的「纸质报告 × 微缩胶片」风格。

## 正式交付物

| 文件 | 说明 |
|---|---|
| `使用手册.pdf`（仓库根；`out/` 旧副本已清理） | **正式版 PDF**：45 页（1 页原版封面 + 44 页内容）；胶片/纸质风格；封面沿用原 30 页设计版的封面（Code128 短链条码、适用/内容/边界、绿色印章）；内页为暖纸底 + 宋体 + 绿色章节头 + 绿栏提示框；章节开头的「本章目标 / 前置条件」为浅绿底面板（绿色小标题 + 深色正文，上下绿线）；15 章 + 附录 A–D；带 17 条书签、PDF 页面标签（封面 / 1–44）、TOC 页码自动对应 |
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

- `themed/assets/`：`cover.pdf`（新版封面单页，脚本使用）、`paper-grain.png`、`icon.png`、从 Word 提取的 16 张正文图（`docimg_*`）。旧封面 `cover-1.0.0.pdf`/`cover-old.jpg`/`cover-1.0.2.png` 已随 v1.0.3 仓库瘦身清理。
- `themed/paged.polyfill.js`：Paged.js 0.5.0 运行时（已固化，无需 node_modules）。
- 修改 Word 后需同步根目录 `wt-hud\使用手册-可编辑稿.docx`（`build_themed.py` 读取该文件）；Word 保持 Word 版式作为编辑源，PDF 由脚本按胶片风格生成。
- 如果只改少量文字并希望保持当前分页，可直接用 Word 导出（但版式是 Word 风格）。

## 当前目录

- `out/`：Word 可编辑稿、使用说明（正式 PDF 只保留仓库根 `使用手册.pdf`）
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

## 2026-12-29 1.0.2 审阅稿（DOCX；PDF 待用户改文后再生成）

- 用户反馈原手册「不够看完就能独立用编辑器和 MFD」，且用户要求**先输出可编辑 DOCX、由用户改过文本后再排版 PDF**；本轮**未**重新生成 PDF。
- 已重写两章：
  - 第 08 章「MFD 设置面板」：25 个实体键/手势、6 个官方顶层页 + 可选地形地图、13 个显示子页、按控件类型改值、全局 vs 按机型（SU-33 AOA 指示器实例）、SAVE/CANCEL/RESET 真实语义与生效时机表、12 组高频任务、改乱/没生效排障。
  - 第 10 章「自定义工作台」：8 个标签 + Inspector 3 页签、项目/数据目录关系、HUD 预览（场景/分辨率/数据样本）、HUD 画布（拖动/对齐/多选/限制）、结构树与 Inspector、HUD 单元安装规则与组合图元、全部文本（IAS→SPD）、全局主题、MFD 页面（页/行/绑定/保存校验/动态页）、运行时设置、变量、引擎功能/遥测字段、3 个完整实战、保存范围总表、常见问题。
- Word 源：`wt-hud\使用手册-可编辑稿.docx`（当前 72 页 Word 渲染：第 08 章 11 页、第 10 章 16 页）；已同步 `docs/manual/out/使用手册-可编辑稿.docx` 与 `docs/manual/out/使用手册-1.0.2.docx`。旧稿备份在 `docs/manual/backup/使用手册-可编辑稿-v1.0.0.docx`；旧 PDF/封面尚未重排（仍为 1.0.0，等用户审稿后统一处理）。
- 新增截图：MFD 快捷页/显示页/Help（1.0.2 渲染）、编辑器工作台总览、HUD 单元页、组合图元库。
- 重排 PDF 时需同步：`build_themed.py` 的 1.0.0/日期文案、`assemble.py` 的 metadata/TITLES（若章标题改动）、静态 `assets/cover.pdf`（仍写 1.0.0，需改版或换封面）。
- 同时修正 `help-desc-default.json` v72：`row.hudFps` 默认 30（原误写 60）；手册与 MFD HELP 一致。

## 2026-12-29 1.0.2 定稿 PDF（60 页；用户审阅修订已并入）

- 用户已审阅并修改 `使用手册-可编辑稿.docx`（第 03 章改为「官方布局」、第 09 章改为「变量：用状态机输出驱动 HUD 单元」、MFD 章 F12/HELP 等表述修正、安装章节去掉手册在线入口并改「官方布局」等）；按其修改稿重排。
- 成品：`out/使用手册.pdf`、仓库根 `使用手册.pdf`、`themed/使用手册-胶片风格.pdf`、桌面与 `wt-hud-test` 副本同步；**60 页 = 1 页封面 + 59 页内容**；已更新目录/书签/页面标签/元数据（WtHud 1.0.2，2026-12-29）；SHA-256：`224293807933439F71B1E676C723D4B0EB8F39CB0DD43BF6EBCF1E6883C24E3A`。
- 封面：在 200 DPI 封面上把 `1.0.0→1.0.2`、`官方风格→官方布局` 逐处修补，保留原胶片封面设计；旧封面备份 `themed/assets/cover-1.0.0.pdf`，新封面图 `cover-1.0.2.png`，`cover.pdf` 为新版。
- `build_themed.py`：版本/日期 1.0.2、2026-12-29；目录导语提到第 08/10 章按 1.0.2 编写；页眉用 `NN · 标题` 避免 `08MFD` 粘连；表头跨页重复。
- `assemble.py`：第 03/09 章书签标题与修改稿一致；元数据 1.0.2。
- 注意：封面为 200 DPI 修补栅格（原封面为矢量）；其余内页与素材沿用胶片排版流程。

## 2026-12-29 定稿源码清理

- 仓库内最终 Word 源 `使用手册-可编辑稿.docx` 去掉前置页的「本次审阅稿」说明（该说明只存在于 Word 前置页，不进入胶片 PDF），并把前置页「三套官方风格预览」改为「三套官方布局预览」；正文/PDF 内容与版面不变（PDF 仍为 `22429380…C24E3A`，60 页）。
- `docs/manual/out/` 同步为最终源码：`使用手册-可编辑稿.docx`、`使用手册-1.0.2.docx`（原 `使用手册-1.0.2-审阅稿.docx` 更名）、`使用手册.pdf`；`wt-hud-test\使用手册-可编辑稿.docx` 同步更新（此前仍是 1.0.0 旧稿）。

## 2026-12-30 快捷方式改名同步

- 开始菜单/桌面 FlightLog 快捷方式统一改为 `WtHud FlightLog`；同步最终 Word 源与 `docs/manual/out` 两个 DOCX、重新排版胶片 PDF（60 页，SHA-256 `67D7715F6B7EB59EB146C0FB5033C67105B2B8DACE5AB915D85E56B7922AB246`），并覆盖根目录、`docs/manual/out`、`docs/manual/themed/使用手册-胶片风格.pdf`、桌面与 `wt-hud-test`。

## 2026-12-30 默认渲染挡位改为自动

- 默认 `overlayRenderScale` 由 1.0 改为 0.0（AUTO）；手册 P288、显示子页表、实时生效表与帮助 v73 同步「默认自动」；重排 PDF（60 页，SHA-256 `67D7715F6B7EB59EB146C0FB5033C67105B2B8DACE5AB915D85E56B7922AB246`）并同步各处副本。
