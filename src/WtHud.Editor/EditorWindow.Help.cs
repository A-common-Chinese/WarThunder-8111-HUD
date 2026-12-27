// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WtHud.UI.EditorWpf;

public sealed partial class EditorWindow
{
    private void OnHelp(object sender, RoutedEventArgs e) => ShowHelp();

    private void ShowHelp()
    {
        var window = new Window
        {
            Title = "WtHud 使用帮助",
            Owner = this,
            Width = 920,
            Height = 720,
            MinWidth = 640,
            MinHeight = 480,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = (Brush)FindResource("PanelBrush"),
            Foreground = (Brush)FindResource("TextBrush"),
            FontFamily = (FontFamily)FindResource("UiFontFamily"),
        };

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var header = new Border
        {
            Background = (Brush)FindResource("HeaderBrush"),
            BorderBrush = (Brush)FindResource("DividerBrush"),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(24, 16, 24, 14),
        };
        var headerPanel = new StackPanel();
        headerPanel.Children.Add(new TextBlock
        {
            Text = "WtHud 使用帮助",
            FontSize = 24,
            FontWeight = FontWeights.SemiBold,
        });
        headerPanel.Children.Add(new TextBlock
        {
            Text = "0.7.1 · 自定义 HUD 编辑器",
            Margin = new Thickness(0, 4, 0, 0),
            Foreground = (Brush)FindResource("TextSecondaryBrush"),
        });
        header.Child = headerPanel;
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        var body = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Padding = new Thickness(24, 16, 24, 24),
        };
        var panel = new StackPanel();
        body.Content = panel;
        Grid.SetRow(body, 1);
        root.Children.Add(body);

        Section(panel, "一、快速开始", "1. 选择对象     在左侧结构树依次选择：区块 → 区域 → 模块，继续展开则为元素和槽位；右侧顶部面包屑会显示当前层级路径。\n2. 更改属性     选中对象后，在右侧 Inspector 调整归属、偏移、缩放、参数、动画和瞄准覆盖。\n3. 保存           更改完成后，点击右上角「保存至本机设置」应用至本机，或使用「文件 → 保存布局 / 保存颜色 / 保存全部」导出配置文件。\n4. 保存后 HUD 会收到重载信号；1.0 项目布局若未自动热替换，按 F11 退出后重新启动 HUD 即可。\n5. HUD 画布     默认点击只选中，不会移动任何东西；要拖动模块或空白拖动框选，先按下画布工具栏右侧的「拖动位置」开关。\n6. 导入布局     顶部「导入布局」/ 文件 → 导入布局…：官方布局与自定义布局是同一套配置；可整套导入文件夹，也可只选单个 .hudlayout / .hudmodules / .hudcolor（只替换对应配置）。导入前自动备份，hud-config.json 不改动。");
        Section(panel, "二、布局层级", "WtHud 的布局结构是：区块（Block）→ 区域（Region）→ 模块（Module）→ 元素（Element）→ 槽位（Slot）。\n\n内置区块：上方 （top）、中央 （middle）、下方 （bottom）。\n自定义区块：可以自己创建。注意：1.0 工程里区块 / 区域只用于组织结构与拖拽归属，画面定位按「模块」自己的偏移 / 缩放计算，区块 / 区域的锚点、缩放、偏移不参与渲染（经典旧布局模式才使用父级坐标）。\n\n模块可以手动拖拽更改父级节点");
        Section(panel, "三、自定义区块与区域", "· 左侧「添加区块」可以创建自定义区块，默认有 left / center / right 三个区域。\n· 选中自定义区块后可以重命名或删除；删除区块会同时删除其中的模块，颜色、字体和文本不受影响。\n· 选中自定义区块下的区域可以「添加区域」「重命名区域」「删除区域」。\n· 删除区域会删除该区域里的模块。编辑器会强制保留至少一个区域。\n· 「恢复默认」只重建 top / middle / bottom 三个内置区块，自定义区块及其模块不受影响。\n· 1.0 工程选中区块 / 区域时只显示说明，不再提供无效的缩放 / 偏移输入框；要移动或缩放画面内容，请展开后选到具体的「模块」（或元素 / 槽位）调整。");
        Section(panel, "四、模块归属与锚点", "模块的「归属」决定它挂在哪个区块/区域下（用于组织结构与拖拽）。\n\n1.0 工程统一按模块自己的偏移 / 缩放定位：区块 / 区域不会叠加偏移或缩放（即使模块的坐标是 parent）。经典旧布局模式下才使用父级区块 / 区域的坐标。\n\n屏幕锚点支持九宫格：左上、上中、右上、左中、中心、右中、左下、下中、右下。\n偏移单位是度；缩放为百分比制， 1 = 原大小。\n\n瞄准覆盖（Aim）只在瞄准模式生效，可以单独设置偏移、缩放和隐藏。");
        Section(panel, "五、自定义模块", "添加模块 → 自定义模块，可选模板：\n· 空白\n· 准星\n· 目标框\n· 刻度线\n· 刻度带\n· 折线\n· 纵向立体圆环（立式环带，伪 3D）\n· 纵向圆环俯仰梯（左右镜像双半环复合预设）\n\n图元支持 text / line / circle / box / cross / ring / polyline / tape / ringTape。\n“纵向立体圆环”参数：视觉半圈显示范围（起点/终点，0=正前、90=顶、180=正后、270=底；起点>终点画背后长弧）、圆环半径（度）、圆环偏转（像素，+右/-左，0=正立侧视）、当前值固定角度（默认 30°）。\n“纵向圆环俯仰梯”：选中模块根节点可编辑共享参数（俯仰表达式 pitch、显示半角 ±25°、方向、半径/偏转、三级刻度步长/长度/线宽、±20 强调簇、标签）；左右半环自动镜像（0°/180°、±1）。条带刻度长度：Tape/ArcTape/RingTape 都可设 tickLenDeg / majorTickLenDeg（RingTape 另有 emphasisTickLenDeg）。\n一个模块可以包含多个元素，每个元素有独立偏移、缩放、参数、动画和显示条件。\n\n文字可以使用固定文字或公式，例如：\nias、round(ny,1)、fmt(ias,0) + ' km/h'\nclock / time / date 是当前时间变量。");
        Section(panel, "六、动画", "模块、元素部件和槽位都可以单独设置动画：\n\n· 动画预设：慢闪、快闪、警告闪烁、柔和呼吸、告警脉冲、呼吸关键帧、环形仪表脉冲、滑入循环。\n· 基础模式：blink / pulse。\n· 关键帧：时间、X、Y、缩放、透明度、缓动。\n· 条件：例如 inflight、ny > 6、ias > 300。\n· 预览：动画设置里的「预览动画」可以直接查看效果。\n\n选择预设会保留原有的条件表达式，不会清除条件。");
        Section(panel, "七、文字与颜色", "顶部标签页：\n· 编辑：布局和模块\n· 全部文本：HUD 文案\n· 全局主题：颜色、字体、字号、字重\n\n布局、模块、颜色分别保存为独立文件：\nhud-layout.hudlayout、hud-modules.hudmodules、hud-color.hudcolor。\n文本覆盖保存在模块文件内，颜色文件只负责颜色。\n保存布局不会覆盖颜色和文本，保存颜色也不会改布局。\n\n改颜色 / 字体后会立即标记为已修改并进入预览（不用先点「保存主题」）；「保存主题」或「保存至本机设置」会落盘。若运行中的 HUD 没变化，重启 WtHud.exe。");
        Section(panel, "八、配置导入与导出", "「文件 → 导出配置」可以导出完整 bundle，也可以只导出布局、颜色或文本。\n\n「文件 → 读取配置」支持单文件和 .wthud-config.json bundle。\n导入前会弹出二级选择，可以只导入部分域；如果 bundle 缺少某个域，会提示并跳过缺失域，不会清空现有配置。\n\n如果配置里使用本机没有的字体，导入时会提示并回退到 Microsoft YaHei UI。");
        Section(panel, "九、保存与恢复", "· 保存布局：只写 hud-layout.hudlayout\n· 保存颜色：只写 hud-color.hudcolor\n· 保存全部：写 layout / modules（含文本）/ color 三件套\n· HUD 单元 →「编辑选中…」：布局里已有的模块只写回偏移 / 缩放 / 主色 / 启用（应用后自动进入预览，再保存生效）；新增单元点「安装为自定义功能」写入 hud-units.json，重启 HUD 后生效。已有模块内的子元素请在左侧结构树选对应「模块 → 元素」编辑。\n· 导出单文件包：生成 .wthudpkg\n\n「恢复默认」只影响内置区块，自定义区块、颜色、字体和文本不会被清除。\n重要配置建议先导出 bundle 进行备份。");
        Section(panel, "十、更新", "「设置 → 启动时检查更新」控制启动检查。\n有更新时托盘和右下角会进行提示，确认后由独立 WtHud.Updater.exe 下载、校验 SHA-256 并安装。\n便携版需前往发布页下载最新 zip，不会自动安装。");
        Section(panel, "十一、常见问题", "· 修改后 HUD 没变化：确认已保存（全局主题改完也建议点一次「保存主题」/「保存至本机设置」），并检查 HUD 是否在运行；若仍未变化，重启 WtHud.exe。\n· HUD 单元里改了偏移 / 缩放 / 颜色没反应：不要在「区块 / 区域」上调（1.0 不参与渲染）；已有模块请选左侧具体「模块」，或在「HUD 单元 → 编辑选中…」改已有模块的偏移 / 缩放 / 主色（1.0.0 修复）。\n· 文字看不到：检查显示条件、动画最暗值、字体是否安装，以及是否被其他模块遮挡。\n· 自定义模块不显示：确认模块已启用，归属区域存在，偏移和缩放没有把内容移出屏幕。\n· 更新检查失败：可能是网络或更新源不可用，不影响 HUD 正常使用。\n· 想恢复内置布局：使用「恢复默认」，自定义内容会保留。");

        var footer = new Border
        {
            Background = (Brush)FindResource("TitleBarBrush"),
            BorderBrush = (Brush)FindResource("DividerBrush"),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(24, 8, 24, 8),
        };
        footer.Child = new TextBlock
        {
            Text = "WtHud 0.7.1 · 帮助内容会随版本更新",
            Foreground = (Brush)FindResource("TextMutedBrush"),
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);

        window.Content = root;
        window.ShowDialog();
    }

    private static void Section(Panel panel, string title, string body)
    {
        panel.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 17,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 18, 0, 6),
        });
        panel.Children.Add(new TextBlock
        {
            Text = body,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 23,
            Foreground = (Brush)(panel.TryFindResource("TextSecondaryBrush") ?? Brushes.LightBlue),
        });
    }
}
