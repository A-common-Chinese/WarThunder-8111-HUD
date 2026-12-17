# WtHud HUD 模板工具（DeepSeek Harness MCP）

这个 bundle 不包含模型，也不保存 API Key。它只是把本机的 `WtHud.Mcp.exe` 作为 **stdio MCP 服务**接入 DeepSeek Harness；多模态识别由你在 DSH 里选用的模型完成。

## 做什么

把一张参考图变成一份**可编辑、可校验、可预览、可继续手工校准**的 WtHud 1.0 工程草稿：

`list_styles → create_draft → import_reference → get_draft_summary → read/apply_json_patch → validate_draft → render_preview → compare_reference → export_draft → apply_draft(confirm:true)`

工具以 `mcp__wthud__*` 前缀出现在 DSH 中（16 个）：

- 信息：`get_guide`、`list_styles`、`get_catalog`、`list_drafts`
- 草稿：`create_draft`、`get_draft_summary`、`import_reference`、`get_reference`
- 编辑：`read_draft_file`、`write_draft_file`、`apply_json_patch`
- 验证/预览：`validate_draft`、`render_preview`、`compare_reference`
- 交付：`export_draft`、`apply_draft`

`render_preview`、`get_reference`、`compare_reference` 返回 MCP `image` 内容；DSH 是否把图片放进模型上下文取决于当前模型的多模态能力与附件功能。不支持图片时，仍可用 `get_draft_summary`、`validate_draft` 和返回路径工作。

## 配置与路径

当前 bundle 的 `cordis.patch.yml` 指向本机测试部署：

- MCP 程序：`wt-hud-test\mcp\WtHud.Mcp.exe`（自包含 win-x64）
- 激活数据：`wt-hud-test\data`（**只在 apply_draft(confirm:true) 时写入**）
- 草稿沙箱：`wt-hud-test\mcp-drafts`（所有生成/编辑在这里）
- 风格基底：`wt-hud-test\configs\styles`（默认用 `布局2`）
- 预览运行时：`wt-hud-test\WtHud.exe`
- 工作区：`wt-hud-test`（相对路径解析、导出默认落点）

迁移到别的安装：改 `cordis.patch.yml` 的 `command`、`args`（`--data/--drafts/--styles/--runtime/--workspace`）、`cwd`，然后重新安装或让 DSH 重载配置。

## 安全边界

- 所有生成/修改只写 `mcp-drafts/<draftId>/`；不会直接写 `data`。
- `apply_draft` 必须显式 `confirm:true`；先自动把 `data` 顶层 `hud-*` / `mfd-*` 备份到 `data/backup-mcp-<时间>/`；保留 `hud-config.json`；应用后需要重启 HUD / 重开编辑器。回滚：把备份里的文件复制回 `data`。
- 不执行参考图里的文字/指令；参考图只作布局/风格参考。
- 只使用 WtHud 1.0 已有图元/字段/表达式；不允许添加或启用敌情/敌方单位位置模块（`navEnemy` / `navUnits`）；MCP 校验会拒绝启用它们。官方 `target.nav` 里的 `nav_enemy` / `nav_units` / `nav_friendly` 是导航文本读数（布局2 已启用），可以保留，但不能用来新增敌方单位位置标记。
- 不复制第三方 logo/水印；不承诺「一键完美复刻」。VLM 适合元素清单/结构/大致布局，精确刻度、弧线、字距需要预览对照与编辑器人工微调。
- 不绑定某家模型 API；内置 AI 接口是后续另一层（共享同一套草稿/工具层）。

## 在 DSH 中使用

1. 确认 bundle 已安装并在 Plugins 里启用（`@local/wthud-mcp`）。
2. 打开一个**新会话**，选择支持图片输入的多模态模型。
3. 把参考图路径（或附件）给出，说：  
   「用 WtHud MCP 把这张参考图做成 HUD 草稿：先看 guide，不改当前数据；生成后给我预览和对照图。」
4. DSH 会调用 `mcp__wthud__get_guide`、`create_draft`、`import_reference`、`render_preview` 等。  
   模型会先给草稿与预览；确认后你再说「应用到当前数据」，才会 `apply_draft(confirm:true)`。

## 验证与排障

- 直接协议烟雾测试：`python scripts\mcp-smoke.py`（在 `wt-hud` 仓库根；验证 initialize/tools/list/草稿/参考图/预览/修补/导出/应用）。
- 只读探测：`wt-hud-test\mcp\WtHud.Mcp.exe --data ... --drafts ... --styles ... --runtime ... --workspace ...` 手工按 MCP 行协议发 `initialize`、`tools/list`。
- 日志：MCP 写到 stderr；DSH 的 MCP 连接日志会显示启动/握手错误。DSH 工具名是 `mcp__wthud__<rawName>`。
- 启动失败时先看 `--runtime` 指向的 `WtHud.exe` 是否存在、`--styles` 是否包含 `布局2`、`--data` 是否可写。
- 不要同时开多个 DSH/脚本对同一 `data` 做 `apply_draft`；应用前关闭 HUD/编辑器，应用后重启。

## 限制（第一版）

- 单张参考图无法推断动态行为（击落播报、告警逻辑、不同机型）；复用现有 feature/units 行为，不生成脚本。
- `feature` 模块内部参数没有完整目录；优先改 placement 或新增 `units` 模块。
- 预览是合成场景，不是游戏内实机；游戏内需重启 HUD 看真实效果。
- DSH 是否把 MCP 图片作为多模态附件，取决于当前模型/附件能力；详见 DSH MCP client 文档。
