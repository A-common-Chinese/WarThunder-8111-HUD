# WtHud 1.0.0-rc.2（Pre-release · 预发布）

> ⚠️ 这是 **1.0.0 的第二个预发布版（Pre-release，rc.2）**，用于验证 1.0 新引擎、三套官方布局（布局1 / 布局2 / FFR-41MR）、1.0 MFD、统一校准/编队辅助，以及 FFR 专属的瞄准、机场方向指示与 EDGE 告警。不是稳定版；反馈请附 `wthud-overlay.log` 与布局名。
>
> 本版是当前 `engine/1.0` 的完整 RC.2 包；此前本地 18:00 生成的 rc.2 草稿未发布，已归档，请以本 Release 的附件为准。
> GitHub 发布：tag **`v1.0.0-rc.2`**，已设 **Pre-release**；不覆盖 stable 更新通道。

## 包内文件与校验

| 文件 | 大小 | SHA-256 |
|---|---|---|
| `WtHud-1.0.0-rc.2-portable-win-x64.zip`（免安装，推荐先试） | 145,081,067 B | `4D682A5946FC9F09C3C9E1B708D7CFC33E9E319D182E2683483EDBB7375955C6` |
| `WtHud-1.0.0-rc.2-setup.exe`（安装器，可覆盖安装） | 7,103,763 B | `E35B1AC68F4E6BEBD1636FF84E54DD5757FA22FF947C790FDB2AE6DD23B07F98` |
| `wthud-dsh-mcp-1.0.0-rc.2.tgz`（DSH MCP 插件，npm 离线兜底） | 104,197 B | `A98D1D0C5ECC48A9334B02A7403A969F2556BA23BF0154F6238762DA983313EC` |

校验：`Get-FileHash .\WtHud-1.0.0-rc.2-setup.exe -Algorithm SHA256`，或见 `SHA256.txt`。

- 免安装：解压到独立目录 → 运行 `WtHud.exe`。首次运行生成 `data\`；默认经典布局，可在编辑器/命令行切到 FFR-41MR。
- 安装器：默认装到 `%LocalAppData%\Programs\WtHud`；已有 `%LocalAppData%\WtHud` 的配置与布局保留。
- **只运行一个 WtHud 实例**；重复启动会导致日志占用与热键冲突。
- 便携版内含：WtHud、WtHud.Editor、WtHud.Updater、`mcp\`（MCP 1.0 服务）、三套官方布局、文档与预设。

## 1. 1.0 引擎与三布局

- 官方布局：**布局1（经典，1.0 重写）**、**布局2（目标风格）**、**FFR-41MR（雪风，科幻三环）**。
- 布局与控件解耦：`configs/control/official-control-layout.json` 定义 29 个共享控件与语义 role；三布局 `layout.bus.bindings` 只写 role，不再各自维护控件。
- 共享校准管线：`HudProjectRenderer.WithFlightVariables` 统一注入
  - `roll_coupling` / `bank_coupled`、`fpm_trim` / `fpm_aos_sign`、`ladder_offset_ydg`、`layout_offset_ydg`；
  - `speed_value` / `tas_value` / `speed_unit_label`、`alt_value` / `alt_unit_label`、`radio_alt_value` / `alt_tape_value`；
  - `formation_*`、`aim_blend`、`airfield_*`、`edge_*`。
- 三布局统一生效/修复：
  - **滚转耦合**：FFR 俯仰梯/地平线改用 `-bank_coupled`，`rollCoupleMode/rollCoupling` 三布局生效；
  - **FPM 校准**：`fpmTrim` 三布局生效（FFR 保留 `-1.8` 基线）、`fpmAosSign` 对 FFR 生效；
  - **俯仰方向反转**：融合层 `ForcedPitchSign` 统一作用于三布局 `pitch`（新增融合回归测试）；
  - **俯仰梯偏移** `ladderOffset` 三布局接线；**布局纵向偏移** `yoff` 对 units/splash/target pitchLadder 补齐；
  - **单位制**：target 与 FFR 支持 knots/imperial（速度/高度读数、带/环与 IAS 表盘按物理刻度换算；燃油仍 kg）；
  - **雷达高度**：target 高度带可切雷达高度，`radarAltUnit` 生效；FFR 无雷达高度元素（对应行灰显）；
  - **瞄准**：`aimRmb` 在布局2 + FFR 生效（布局1 无 aim offsets，灰显）。
- 布局1 重写回归修复：恢复 GEAR/FLAPS/AIRBRAKE 状态块与配置调试块；编队引导接入 1.0。

## 2. 1.0 MFD（F1 面板）

- 六页结构：**快捷 / 显示 / 数值 / 功能 / 记录 / 键位**，全部二级入口。
- **显示**（13 入口）：显示开关、姿态元素、航向·速度·高度、燃油·AOA、数据元素、导航与提示、告警显示、吊舱/导引头、单位制、姿态与校准、显示参数、显示效果、面板与语言。
- **数值**：告警阈值、续航（`续航系数`）。
- **功能**：编队辅助（**全部编队系统设置**，旧编队页式三级分组：队形 / 僚机参数 / 长机参数 / 转向辅助）、数据链（含长机节点 ID/当前长机）、数据链状态、配置传递、配置收件箱。数据链保持独立。
- **记录**：快照、飞行记录、机型、记录设置（记录开关/保留条数）、诊断。
- **键位**：显示与界面 / 功能 / 姿态与转向 / 键位工具 / 面板按键。
- 快捷页：`hud-quick.json` 本机引用，按 `LabelKey` 解析；可引用任意子页行（如 FOV、高度带雷达、失速迎角）。
- 视图专属行灰显：`tapeRadar` / `radarAltUnit`（classic+target）、`configDebug`（classic）、`playerName`（target）、`aimRmb`（target+FFR）。
- **自动迁移**：旧六页文档启动时一次性重排（移动行并保留 BindingKey/ControlId/LabelText/Views、动态页、快捷页、自定义页）；幂等；旧版备份保留。旧扁平文档仍直接生成新树。

## 3. 编队辅助：共享核心 + 布局原生 cues

- 不再用同一块旧 overlay 覆盖所有布局：`formation` 只画共享核心（L/R 转向、ACCEL/DECEL/HOLD、距离、过 G/长机转向率、notice/hint/link、转向圆圈），**无 Guide 时仍显示 hint/link，不再空白**。
- 各布局 profile（`hud-layout.formation.only.keep`）决定「只显示编队」保留的普通模块；FFR 保留航向/速度/高度/俯仰梯/reticle/FPM + cues，不再全空。
- 各布局原生 cues：`classic.formation` / `target.formation` / `sci.formation` 用表达式显示 `HDG 287°`、`TGT 550 KM/H`（随单位制）、`TGT BNK R/L 38°`、LEAD/WING 行。
- 编队基础/翼机/长机与转向数值全部归入 功能 → 编队辅助；数据链状态保留在数据链。

## 4. FFR-41MR（雪风）专属

### 4.1 瞄准布局
- 右键瞄准 / Z：`aim_blend` 0→1。
- **W + 滚转指示器下移 7.5°**；**俯仰梯左右半环分别外移 4.0°**（左 −4.0 / 右 +4.0），边缘抵到左右环带；其余模块不动。
- 修正 FFR 的 `yoff` 继承：俯仰梯与 FPM 的 Y 表达式纳入 `layout_offset_ydg`，与 W/环统一随 `yoff` 移动。

### 4.2 新预设图元：3D 平面箭头 `PlaneArrow`
- 平面固定 HUD、不随机体姿态旋转；原点 = unit placement；`tiltXDeg / tiltYDeg / tiltZDeg` 绕 HUD X / Y / Z（X→Y→Z）。
- `directionExpression` = 平面内角度 θ（0° 右、90° 上）；位置 = 原点 + `distanceDeg`·(cosθ, sinθ)；`inward` 决定指向原点或向外。
- 光标/飞镖形：`lengthDeg` / `widthDeg` / `notch`；`filled`、`lineWidth`、`glow*`、颜色/表达式、`visibleExpression`。
- **`tiltRollMultiplier`（倾斜角乘数 0..4，默认 1.0）**：按屏幕投影压扁度 + 有效倾斜角，在箭头快被压成线时绕其**朝向轴**滚转补正，使侧向箭头重新张开；`0` 关闭补偿。
- 尾部文字：`labelExpression` / `labelText`、`labelFontScale`、`labelBackDeg`、`labelGapDeg`；支持自定义表达式。
- 编辑器预设「3D 平面箭头（光标形）」+ 1.0 图元枚举；legacy converter/bridge/validator/DraftStore/数据校验均已接入；可导出/导入。

### 4.3 机场方向指示 + 地图边缘 EDGE 告警（`sci.airfield`）
- 同一倾斜平面：原点 `(0°, +5.6°)`，`tiltX = -70°`，`tiltY = tiltZ = 0`，`tiltRollMultiplier = 1.2`（防扁兜底），`distanceDeg = 13°`。
- **友军航站黄色 `#FFFFD24A`、敌军红色 `#FFFF3B3B`**，无 SPAA 指示；`show_nav` 门控；指针方向=机场相对方位（正前=上），尾部整数距离（`4km` / `10km`；`<1000m` 显示 `850m`；英制 NM 取整）。
- **敌军告警高频率闪烁**：进入 `EnemyAirfieldAlertKm` 阈值 → 红色箭头以 **5Hz** 通断闪烁（`animationMode=blink`、`animationSpeed=5`、`animationGate=airfield_enemy_alert`）；未告警常亮。
- **EDGE 边缘告警**：同环同平面**白色**箭头，方向指向地图中心；仅在 `EdgeWarning`（`EdgeMarginFraction`）且有航向时出现；`labelText=EDGE`（字母、无数字）；**低频 1Hz 闪烁**；`show_edge` 门控。
- 新增 `opt.AirfieldFriendly/EnemyDistM/RelDeg`、`opt.EdgeRelativeDeg` 与运行时变量 `airfield_*`、`edge_ok`、`edge_dir`、`aim_blend`。
- **AHRS 源标识**（`AHRS GAME` / `AHRS EST`）移至**左下角**（布局级 `sourceLabel: { offsetX: -37.5, offsetY: 20.5 }`）；其它布局默认位置不变。
- FFR 视觉元素：三环（航向半环/速度环/高度环）、外置俯仰梯、固定 W+地平线、自定义 FPM、右下燃油环表；四类告警变色。

## 5. DSH MCP 插件：`@wthud/dsh-mcp@1.0.0-rc.2`（npm，随本 Release 同批）

DSH（DeepSeek Harness）侧的 MCP 接入整理为独立 npm bundle，**名称 `@wthud/dsh-mcp`**，版本与 WtHud 同批：`1.0.0-rc.2`；要求 DSH `^0.3.0-rc.4`（`engines.dsh` 已声明，实测 DSH 0.3.0-rc.4）。

- 包内容（`npm pack` 7 文件，约 104 KB）：`cordis.patch.yml`、`package.json`、`README.md`、`locale/en.json`、`locale/zh.json`、`docs/DETAIL.md`、`icon.png`；**不内嵌** WtHud 运行时（启动 WtHud 安装包里的 `mcp\WtHud.Mcp.exe`，16 个 `mcp__wthud__*` 工具）。
- 动态路径解析：`cordis.patch.yml` 用 Loader `!!js` 在加载时定位 WtHud 根目录：`%WTHUD_HOME%` → `%USERPROFILE%\.wthud\home.txt` → `%LocalAppData%\Programs\WtHud`（安装器默认）→ `%ProgramFiles%\WtHud`；按便携版（`data\` / `portable.flag`）或安装器版自动生成 `--data/--drafts/--styles/--runtime/--workspace`。便携版用户设 `WTHUD_HOME`（或写覆盖文件）后重启 DSH。
- 安装（npm）：`plugin_manager { action: "install_bundle", target: "@wthud/dsh-mcp@1.0.0-rc.2" }`，或 DSH **Plugins → Add plugin** 输入 `@wthud/dsh-mcp@1.0.0-rc.2`（预发布走 `next` 标签，请固定版本）。
- 离线：下载本 Release 的 `wthud-dsh-mcp-1.0.0-rc.2.tgz`，Plugins → Add plugin 选 tarball，或 `install_bundle` target 指向该 `.tgz` 绝对路径。**本机已用 tgz 安装并验证** `mcp__wthud__list_styles` 正常（`@wthud/dsh-mcp@1.0.0-rc.2`，DSH profile 从旧 `@local/wthud-mcp` 迁移）。
- npm 已发布：**`@wthud/dsh-mcp@1.0.0-rc.2`** → https://www.npmjs.com/package/@wthud/dsh-mcp （发布账号 `acc2007`，为 `@wthud` npm org owner；`next` 与 `latest` 当前都指向 `1.0.0-rc.2`，安装请固定版本 `@wthud/dsh-mcp@1.0.0-rc.2` 或 `@next`；如需 `latest` 保持稳定，可在 npm 删除 `latest` dist-tag）。注册表 tarball SHA-256 = `A98D1D0C5ECC48A9334B02A7403A969F2556BA23BF0154F6238762DA983313EC`，与 Release 附件 tgz 完全一致。
- 安全边界与工具列表见包内 README / DETAIL；草稿写入 `mcp-drafts`，`apply_draft(confirm:true)` 先备份。

## 6. 其它修复与规则

- 航向：无罗盘时用地图航迹角（course over ground）兜底；真罗盘优先；无航向时 FFR 航向环/标记隐藏。
- 1.0 MFD 自动迁移与旧文档兼容；旧 `.hud-layout.json` 自动/编辑器转为 1.0 项目。
- 玩家/机体/布局数据不再写入布局自带控件；设备 ID 在启动生成。
- 键位/面板/语言/主题等共享项保留。

## 7. 已知限制

- FFR 的 EDGE 告警需要有效航向（无 compass 且无航迹时不给方向箭头）；机场方向指示同样依赖航向。
- 3D 平面箭头在 tilt 接近 ±90° 时平面投影本身会接近一条线；`tiltRollMultiplier` 只能救箭头形状，不能改变平面轨迹坍缩。
- 自定义编辑器内 3D 平面箭头新增字段通过 `Data` 网格编辑；官方预设与 FFR 参数已内置。
- 1.0 自定义模块/图元布局需按新 `HudUnit` 语义校准；AI 生成的草稿不是一键完美复刻，请在编辑器/预览中人工校准。
- 无代码签名证书，SmartScreen 可能提示未知发布者；仅从本仓库 Release 下载。
- 当前为预发布版；更新通道不覆盖 stable。

## 8. 验证

- `selftest` **887/887 PASS**（含 3D 平面箭头投影/倾斜/向内/标签/倾斜角乘数、编辑预设转换与桥往返、编队共享变量、airfield/EDGE 变量、animationGate 高低频闪烁、MFD IA 迁移等）。
- `mcp-smoke` PASS。
- 便携包内 `WtHud.exe selftest` **887/887 PASS**；便携包与安装器由 `scripts/build-release.ps1 -Version 1.0.0-rc.2` 生成。
- 构建日志：`build-1.0.0-rc.2.log`（随 Release 附件归档）。
- 预览：`FFR-41MR-preview.png`（本 Release 附件；已含 −70° 机场环、EDGE 样式、左下 AHRS 标识与当前状态）。
- DSH MCP 插件：`@wthud/dsh-mcp@1.0.0-rc.2` 已发布到 npm（`npm view @wthud/dsh-mcp@1.0.0-rc.2` 正常；注册表 tarball SHA-256 与 Release 附件 `wthud-dsh-mcp-1.0.0-rc.2.tgz` 一致），并在本机 DSH 0.3.0-rc.4 从 tgz 实际安装验证通过（`list_styles` 返回正常）。

## 9. 从 rc.1 / 0.7.4 升级

- 直接覆盖安装或替换便携目录即可；首次启动 1.0 项目会自动迁移旧 MFD 页面文档（备份旧 `mfd-pages.json`）。
- 旧布局1/2/FFR 的样式文件已更新为共享控件 role 绑定；不要混用旧版 `hud-layout.json` 与新 `configs/control` 配置。
- 旧 rc.1 的问题（无原生姿态机型俯仰梯冻结等）在本版已修复；请不要再发 rc.1。
