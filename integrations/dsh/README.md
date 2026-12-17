# WtHud × DeepSeek Harness

这个目录包含 WtHud 的 **DSH MCP 接入**。当前已在本机 `desktop` profile 安装 `wthud-mcp` bundle，`serverName=wthud`，模型可见工具为 `mcp__wthud__*`。

## 文件

- `wthud-mcp/`：可直接作为本地 DSH bundle 安装的包（`@local/wthud-mcp`）
  - `package.json`：`dsh.bundle.patch` 指向 `cordis.patch.yml`，导出 locale/icon
  - `cordis.patch.yml`：插入 `@deepseek-ai/dsh-mcp-client`，stdio 启动 `WtHud.Mcp.exe`
  - `locale/en.json`、`locale/zh.json`：DSH 插件显示标题/描述/详情路径
  - `icon.png`：256×256，从 WtHud 原图标缩小（<256KB）
  - `docs/DETAIL.md`：DSH 插件页详情
- 详细功能/安全/限制文档：`../../docs/mcp.md`

## 安装 / 重载

DSH 安装本地 bundle 的入口：**Plugins → Add plugin → 本地目录**，或 `plugin_manager install_bundle`（target 为 `integrations/dsh/wthud-mcp` 的绝对路径）。

安装后：

- 当前 profile 的 `cordis.patch.yml` 会多出 `wthud-mcp` 行（配置型 bundle 插入的 `include:wthud-mcp`）。
- DSH 的 `@deepseek-ai/dsh-mcp-client` 用 stdio 启动 `WtHud.Mcp.exe`，工具注册为 `mcp__wthud__<rawName>`（16 个）。
- 当前会话即可看到工具；**新会话**会在首轮前完成工具同步。若没有出现，检查 Plugins 里这一行是否启用，以及 DSH 日志里的 MCP 启动错误。

### 更新 MCP 程序后重载连接

`WtHud.Mcp.exe` 运行时会被 DSH 占用；重新发布前先让 DSH 停掉子进程，或写到一个新目录后更新 `cordis.patch.yml`。本次使用的流程：

1. 在 DSH 里把 `include:wthud-mcp` 禁用（`plugin_manager set_plugin ... enabled:false`）。
2. 重新发布 `wt-hud-test\mcp` 并确认没有残留 `WtHud.Mcp` 进程。
3. 再启用 `include:wthud-mcp`；工具重新注册。

改 `cordis.patch.yml` 的路径后同样需要重载该行（DSH 会重连）。

### 卸载 / 回滚

- 在 Plugins 里停用 `WtHud HUD 模板工具`（或 `plugin_manager set_plugin include:wthud-mcp enabled:false`）即可断开 MCP；不影响 WtHud 本体。
- 卸载 bundle：Plugins 里移除 `@local/wthud-mcp`（或 `plugin_manager remove_bundle`）。
- 安装插件不会动 WtHud 的 `data`；**只有 `apply_draft(confirm:true)` 会写活跃数据**，且先备份到 `data/backup-mcp-*`。回滚见 `docs/mcp.md` §5。

## 路径（当前机器）

`cordis.patch.yml` 是**机器相关**的，当前指向：

- command：`D:\Documents\deepseek-harness\default-workspace\wt-hud-test\mcp\WtHud.Mcp.exe`
- `--data`：`...\wt-hud-test\data`
- `--drafts`：`...\wt-hud-test\mcp-drafts`
- `--styles`：`...\wt-hud-test\configs\styles`
- `--runtime`：`...\wt-hud-test\WtHud.exe`
- `--workspace` / cwd：`...\wt-hud-test`

迁移到别的安装：改这些路径和 `command`/`cwd`；`--data` 指向你希望 `apply_draft` 能写入的数据目录（始终会先备份）。

## 已验证

- DSH `0.3.0-rc.4`、`desktop` profile：bundle 安装结果 `application: applied`；`Config.listConfigs` 中可见 `include:wthud-mcp`。
- 当前会话实际调用：`mcp__wthud__list_styles`、`create_draft`、`import_reference`（图片在对话中显示）、`render_preview`（图片显示）、`compare_reference`（并排图显示）均成功。
- `python scripts\mcp-smoke.py`：30/30 PASS（临时 data，不碰活跃数据）。

## 已知边界

- 第一版只适配 **stdio**，没有 streamable-http / 远程认证；不要直接把 `--data` 指向共享/生产目录给不可信 Agent。
- DSH 是否把 MCP 图片作为多模态附件取决于当前模型与附件能力；文本工具链仍可用。
- 内置 AI 接口（OpenAI-compatible）与共享服务层 UI 尚未实现；本版只做 MCP。
- 插件页图标/详情的浏览器级视觉验收没有做；文件已安装且 DSH 接受。
