WtHud TerrainKit —— 首次使用说明（离线地形 + 增量 MFD 地形地图菜单）
====================================================================

这个外挂包只带“解析器/转换器 + 地图目录 + 增量 MFD 菜单 + 官方增量 HUD 布局”，不带任何地形数据。
地形必须在你自己的电脑上、进入游戏之前转换完成（读取本机 War Thunder 安装）。
包内 `python\` 是随包附带的 Python 运行时（含 NumPy/Pillow/zstandard 等依赖），
不需要你系统里预先安装 Python；`first-run.cmd` / `status.cmd` 会自动使用它。

一、首次启动（必须先做）
  双击 first-run.cmd。
  游戏安装目录会自动探测（Steam 注册表/库/常见路径；也可编辑 terrain-pool.json 的 game 或传 --game）。
  它会明确提醒你当前已转换/缺失多少张图；按 Enter 开始把全部缺失地图转换好
  （70 张，约 2.2 GB；4096）。转换可续跑（重新双击即可跳过已完成的图）。
  输入 n 可以暂时跳过，但每次启动都会再次提醒；跳过后游戏内不会自动转换。
  转换完成后会自动：
    * 生成/合并增量 MFD 页面「地形地图」到 WtHud 数据（保留 backup-mfd-* 备份）；
    * 初始化 hud-variables.json 的 terrain_map=auto 与地形撞击告警默认值（已存在则保留你的选择）；
    * 合并官方增量 HUD 布局 incremental\terrain-impact（extras-only：布局1 的地形撞击大 Cross；
      按 units[].id 合并进 hud-units.json，不动现有布局；可用 --no-overlay 跳过）。

二、游戏内选择地图
  打开 MFD → 主菜单翻到「地形地图」：
    - 选择地图 → 二级页面：自动识别（按已学指纹） / 各张已转换地图
    - 当前选择：auto 或你手选的图
    - 恢复自动识别
    - 地形撞击告警（开/关，默认开）；预测提前量 n（默认 5 s）；安全余量 Δ（默认 50 m）
  选中某张图会写入 terrain_map（手动覆盖并记住该图指纹）；选「自动识别」回到指纹学习。
  Ctrl+Alt+M 仍然可以循环 auto/缓存地图（会同步 terrain_map）。
「地形地图」页新增「离线地图快捷键」行：进入捕获页可改键（键盘或鼠标键）、清空=禁用、RESET 回默认；结果写入 hud-variables.json 的 offline_map_hotkey，运行中的 OfflineMap 实时生效。
  地形撞击告警独立于 PULL UP：地形伴侣按当前飞行矢量预测未来 AGL，n 秒内会撞即让屏幕正中
  的绿色大 X 按撞击倒计时闪烁（越近越快，≤2 s 常亮；X 形、无圆环、不给规避方向；阈值随 TAS 加大：>600 km/h 每 100 km/h +0.35 s（n=5 时 900→6.05 s、1200→7.1 s））；只在布局1 生效，地图未识别/未缓存时不报警。

三、指纹说明
  * 首次进一张图的真实对局：指纹还没学过 → 雷达高度/地形 AGL 先显示 Missing（不会用错图）。
  * 想立刻有地形 AGL：用 MFD「地形地图 → 选择地图」或 Ctrl+Alt+M 选当前图。
  * 不手动也可以：打完这一局，对局结束回放头变成真实地图 id 后会自动把该图指纹记下来；
    下一局同图自动识别。
  * 随包可能附带 fingerprint-pack.json（小 JSON，不含地形）；首次转换后合并进本地指纹库，
    不会覆盖你本地已学到的指纹。

四、其它
  * status.cmd 查看已转换地图、指纹数、最近状态（terrain-status.json）。
  * 转换器是 wrpl-acmi（AGPL-3.0）与 pyooz（GPL-3.0-or-later）等开源组件；源码/许可随包附上。
  * 本包不含 .data 地形、不含 levels/*.bin、不上传任何数据。请只用于自己拥有的游戏副本。
  * 个别地图可能被当前转换器版本拒绝（例如 arcade_phiphi_crater 的 render_mesh
    format 错误）；首次运行会列出 FAILED 的图并继续安装其余地图的菜单，不会让整个设置失败。
