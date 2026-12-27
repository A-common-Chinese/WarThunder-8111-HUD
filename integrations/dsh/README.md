# WtHud × DeepSeek Harness（`@wthud/dsh-mcp`）

本目录是 WtHud 的 **DSH MCP 接入**，现已整理为可发布的 npm bundle：**`@wthud/dsh-mcp@1.0.0`**（与 WtHud `1.0.0` 正式版同批发布；**已发布到 npm：`latest` → 1.0.0**（`next` 仍为历史预发布标签 `1.0.0-rc.4`；建议在交互终端执行 `npm dist-tag add @wthud/dsh-mcp@1.0.0 next` 迁移；`latest` / 显式 `@1.0.0` 已可用）；registry tarball 与 Release 附件 `wthud-dsh-mcp-1.0.0.tgz` SHA-256 一致）。

## 目录

- `wthud-mcp/`：可发布的本地 DSH bundle 源码
  - `package.json`：name `@wthud/dsh-mcp`、`engines.dsh: ^0.3.0-rc.4`、`dsh.bundle.patch`、exports/files/README/license 等
  - `cordis.patch.yml`：插入 `@deepseek-ai/dsh-mcp-client`，`serverName=wthud`；用 Loader `!!js` **自动解析 WtHud 安装根目录**与各参数（不再写死本机路径）
  - `locale/zh.json`、`locale/en.json`、`docs/DETAIL.md`、`icon.png`、`README.md`
  - `wthud-dsh-mcp-1.0.0.tgz`：`npm pack` 产物（供离线安装/Release 附件；可重新生成）
- 详细功能/安全/限制：`../docs/mcp.md`；打包与安装：`wthud-mcp/README.md`

## 分发方式

正式：**npm**。维护者首次发布前需：

1. 在 npm 创建/加入 `@wthud` scope（npm org），本机 `npm login`；
2. 在 `integrations/dsh/wthud-mcp/` 运行：
   ```powershell
   npm publish --access public --tag latest
   npm dist-tag add @wthud/dsh-mcp@1.0.0 next
   ```
   （稳定版发布到 `latest`；`next` 也指向 1.0.0。用户使用 `@wthud/dsh-mcp@1.0.0` 或 `@latest` 安装）
3. 将 `npm pack` 生成的 `wthud-dsh-mcp-1.0.0.tgz` 附到对应 GitHub Release 作离线兜底。

用户安装：

- DSH **Plugins → Add plugin** 选包名/tarball；或 `plugin_manager { action: "install_bundle", target: "@wthud/dsh-mcp@1.0.0" }`；
- 离线：`target: "C:\\path\\to\\wthud-dsh-mcp-1.0.0.tgz"`；
- 开发：`target: "<本目录>/wthud-mcp"`（Junction 链接；发布前用 `npm pack` 验证真实包）。

## WtHud 路径解析（`!!js`，加载时）

1. `%WTHUD_HOME%`（WtHud 根目录：含 `WtHud.exe` 与 `mcp\WtHud.Mcp.exe`）
2. `%USERPROFILE%\.wthud\home.txt`（一行绝对路径，本机覆盖）
3. `%LocalAppData%\Programs\WtHud`（安装器默认）
4. `%ProgramFiles%\WtHud`

- 便携版（根目录有 `portable.flag` 或 `data\`）：`--data <root>\data`、`--drafts <root>\mcp-drafts`、`--styles <data>\configs\styles`（回退 `<root>\configs\styles`）、`--runtime <root>\WtHud.exe`、`--workspace <root>`。
- 安装器版：data/drafts/workspace 在 `%LocalAppData%\WtHud`；runtime/样式按安装根解析。
- 本机开发在 `%USERPROFILE%\.wthud\home.txt` 写了 `D:\Documents\deepseek-harness\default-workspace\wt-hud-test`，所以当前 desktop profile 照常连到 `wt-hud-test`；已从旧 `@local/wthud-mcp`（Junction）迁移为 `@wthud/dsh-mcp@1.0.0`（从 tgz 安装，已验证 `list_styles` 正常返回）。
- 便携版用户：设置 `WTHUD_HOME` 环境变量后重启 DSH，或创建上述覆盖文件。

## 更新 / 回滚

- 改 `cordis.patch.yml` 或源码后：重新 `npm pack`，`plugin_manager` 重新安装 tgz（或重载 `wthud-mcp` 行）；当前 dev 配置可用 `%USERPROFILE%\.wthud\home.txt` 指向任意 WtHud 目录。
- 回滚：`plugin_manager remove_bundle target="@wthud/dsh-mcp"`；旧 `@local/wthud-mcp` 已移除（源码仍在 `integrations/dsh/wthud-mcp`）。安装插件不会动 WtHud 的 `data`；只有 `apply_draft(confirm:true)` 会写活跃数据（先备份 `data/backup-mcp-*`）。
- 分发时不要提交 `node_modules`/tgz 之外的临时文件；tgz 可放 Release 附件或保留在目录中。
