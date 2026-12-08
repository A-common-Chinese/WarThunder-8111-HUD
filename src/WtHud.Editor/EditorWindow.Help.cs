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

        Section(panel, "一、快速开始",
            "1. 左侧树依次选择：区块 → 区域 → 模块，也可以继续展开元素和槽位。\n" +
            "2. 选中模块后，在右侧 Inspector 调整归属、偏移、缩放、参数、动画和瞄准覆盖。\n" +
            "3. 改完点右上角「保存至本机设置」，或使用「文件 → 保存布局 / 保存颜色 / 保存全部」。\n" +
            "4. 保存后 HUD 会收到重载信号，不需要重启游戏。");

        Section(panel, "二、布局层级",
            "WtHud 的布局结构是：区块（Block）→ 区域（Region）→ 模块（Module）→ 元素（Element）→ 槽位（Slot）。\n\n" +
            "内置区块：上方 top、中央 middle、下方 bottom。\n" +
            "自定义区块：可以自己创建，锚点、缩放和偏移都独立于内置区块。\n\n" +
            "模块可以拖到另一个模块上排序：落到上半部分插到前面，落到下半部分插到后面，同时会移动到目标模块所在区域。");

        Section(panel, "三、自定义区块与区域",
            "· 左侧「添加区块」可以创建自定义区块，默认有 left / center / right 三个区域。\n" +
            "· 选中自定义区块后可以重命名或删除；删除区块会同时删除其中的模块，颜色、字体和文本不受影响。\n" +
            "· 选中自定义区块下的区域可以「添加区域」「重命名区域」「删除区域」。\n" +
            "· 删除区域会删除该区域里的模块，且至少保留一个区域。\n" +
            "· 「恢复默认」只重建 top / middle / bottom 三个内置区块，并保留自定义区块及其模块。");

        Section(panel, "四、模块归属与锚点",
            "模块的「归属」决定它挂在哪个区块/区域下。\n\n" +
            "坐标系 parent：模块跟随父级区块和区域移动。\n" +
            "坐标系 screen：模块直接相对屏幕定位，父级偏移不再影响它。\n\n" +
            "屏幕锚点支持九宫格：左上、上中、右上、左中、中心、右中、左下、下中、右下。\n" +
            "偏移单位是度；缩放 1 = 原大小。\n\n" +
            "瞄准覆盖（Aim）只在瞄准模式生效，可以单独设置偏移、缩放和隐藏。");

        Section(panel, "五、自定义模块",
            "添加模块 → 自定义模块，可选模板：\n" +
            "· 空白\n" +
            "· 准星\n" +
            "· 目标框\n" +
            "· 刻度线\n" +
            "· 环形仪表\n\n" +
            "图元支持 text / line / circle / box / cross / ring。\n" +
            "一个模块可以包含多个元素，每个元素有独立偏移、缩放、参数、动画和显示条件。\n\n" +
            "文字可以使用固定文字或公式，例如：\n" +
            "ias、round(ny,1)、fmt(ias,0) + ' km/h'\n" +
            "clock / time / date 是当前时间变量。");

        Section(panel, "六、环形仪表",
            "模板「环形仪表」默认显示空速 ias，量程 0–1200。\n\n" +
            "可调参数：\n" +
            "· 表盘最小值 / 最大值\n" +
            "· 起始角度 / 扫过角度\n" +
            "· 刻度数\n" +
            "· 表盘半径（度）\n\n" +
            "把「显示公式」改成 alt、g、fuel、ny 等，就能显示其他数据。\n" +
            "环形仪表适合放在屏幕角落，也可以配合「环形仪表脉冲」动画。");

        Section(panel, "七、动画",
            "模块、元素部件和槽位都可以单独设置动画：\n\n" +
            "· 动画预设：慢闪、快闪、警告闪烁、柔和呼吸、告警脉冲、呼吸关键帧、环形仪表脉冲、滑入循环。\n" +
            "· 基础模式：blink / pulse。\n" +
            "· 关键帧：时间、X、Y、缩放、透明度、缓动。\n" +
            "· 条件：例如 inflight、ny > 6、ias > 300。\n" +
            "· 预览：动画设置里的「预览动画」可以直接查看效果。\n\n" +
            "选择预设会保留原有的条件表达式，不会把条件清掉。");

        Section(panel, "八、文字与颜色",
            "顶部标签页：\n" +
            "· 编辑：布局和模块\n" +
            "· 全部文本：HUD 文案\n" +
            "· 全局主题：颜色、字体、字号、字重\n\n" +
            "布局、颜色、文本分别保存为独立文件：\n" +
            "hud-layout.json、hud-color.json、hud-text.json。\n" +
            "保存布局不会覆盖颜色和文本，保存颜色也不会改布局。");

        Section(panel, "九、配置导入与导出",
            "「文件 → 导出配置」可以导出完整 bundle，也可以只导出布局、颜色或文本。\n\n" +
            "「文件 → 读取配置」支持单文件和 .wthud-config.json bundle。\n" +
            "导入前会弹出二级选择，可以只导入部分域；如果 bundle 缺少某个域，会提示并跳过缺失域，不会清空现有配置。\n\n" +
            "如果配置里使用本机没有的字体，导入时会提示并回退到 Microsoft YaHei UI。");

        Section(panel, "十、保存与恢复",
            "· 保存布局：只写 hud-layout.json\n" +
            "· 保存颜色：只写 hud-color.json\n" +
            "· 保存全部：布局、颜色、文本一起写\n\n" +
            "「恢复默认」只影响内置区块，自定义区块、颜色、字体和文本不会被清除。\n" +
            "重要配置建议先导出 bundle 备份。");

        Section(panel, "十一、更新",
            "「设置 → 启动时检查更新」控制启动检查。\n" +
            "有更新时托盘和右下角会提示，确认后由独立 WtHud.Updater.exe 下载、校验 SHA-256 并安装。\n" +
            "便携版只提示前往发布页下载新 zip，不会自动安装。");

        Section(panel, "十二、常见问题",
            "· 修改后 HUD 没变化：确认已保存，并检查 HUD 是否在运行。\n" +
            "· 文字看不到：检查显示条件、动画最暗值、字体是否安装，以及是否被其他模块遮挡。\n" +
            "· 自定义模块不显示：确认模块已启用，归属区域存在，偏移和缩放没有把内容移出屏幕。\n" +
            "· 更新检查失败：可能是网络或更新源不可用，不影响 HUD 正常使用。\n" +
            "· 想恢复内置布局：使用「恢复默认」，自定义内容会保留。");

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
