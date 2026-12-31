// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WtHud.UI.EditorWpf;

/// <summary>
/// Timeline preview-only variable overrides (WT_PREVIEW_VAR_OVERRIDES). Lets state-machine
/// conditions be exercised in the editor without a live alert: e.g. alert_terrain_impact=true +
/// terrain_impact_tti / steady for the Cross blink/speed states. Never written to project data.
/// </summary>
internal sealed class PreviewVariablesDialog : Window
{
    private static readonly (string Name, string Label, string Hint)[] BoolFields =
    {
        ("inflight", "空中（inflight）", "true=飞行中；地面显示条件用 false"),
        ("alert_terrain_impact", "地形撞击告警（alert_terrain_impact）", "Cross 的 visibleExpression 与告警状态条件"),
        ("terrain_impact_steady", "近距常亮（terrain_impact_steady）", "Cross 的 freeze：true=停止闪烁、保持全亮"),
        ("alert_stall", "失速告警（alert_stall）", "失速状态机输出；配合告警场景/自定状态"),
    };
    private static readonly (string Name, string Label, string Hint)[] NumberFields =
    {
        ("terrain_impact_tti", "预计撞击时间 TTI（秒，可选）", "越小越接近撞击；<=2s 时 Cross 应常亮"),
        ("terrain_impact_blink_speed", "闪烁速度（3.2–12，可选）", "旧单位：周期=2/速度；不填=按运行时默认/原表达式"),
        ("aim_blend", "瞄准混合 aim_blend（0–1，可选）", "覆盖时自动同步 aim_active；不填=按当前场景"),
    };

    private readonly Dictionary<string, ComboBox> _bools = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, TextBox> _numbers = new(StringComparer.OrdinalIgnoreCase);
    public string? Overrides { get; private set; }

    public PreviewVariablesDialog(string? current)
    {
        var values = Parse(current);
        Title = "时间轴预览变量覆盖";
        Width = 620;
        Height = 610;
        MinWidth = 540;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        Background = Pal.Background;
        Foreground = Pal.Text;
        FontFamily = new FontFamily("Microsoft YaHei UI");
        FontSize = 12.5;

        var root = new DockPanel();
        var header = new Border
        {
            Background = Pal.Header, BorderBrush = Pal.Divider, BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(16, 10, 16, 10),
            Child = new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = "时间轴预览变量覆盖", FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Pal.Text },
                    new TextBlock
                    {
                        Text = "只影响时间轴里的预览（WT_PREVIEW_VAR_OVERRIDES），不改数据、不影响实机。配合「按条件自动选状态」可预览 Cross 慢闪/快闪/常亮等状态机条件。",
                        Foreground = Pal.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0),
                    },
                },
            },
        };
        root.Children.Add(header);
        DockPanel.SetDock(header, Dock.Top);

        var body = new StackPanel { Margin = new Thickness(16, 12, 16, 8) };
        body.Children.Add(Caption("布尔变量（继承 = 不覆盖；使用当前场景/运行时的值）"));
        foreach (var (name, label, hint) in BoolFields)
        {
            var combo = new ComboBox
            {
                Width = 150, Background = Pal.Input, Foreground = Pal.Text, BorderBrush = Pal.Border,
                HorizontalAlignment = HorizontalAlignment.Left,
            };
            combo.Items.Add("继承（不覆盖）");
            combo.Items.Add("true");
            combo.Items.Add("false");
            combo.SelectedIndex = values.TryGetValue(name, out var v)
                ? (string.Equals(v, "true", StringComparison.OrdinalIgnoreCase) ? 1 : string.Equals(v, "false", StringComparison.OrdinalIgnoreCase) ? 2 : 0)
                : 0;
            _bools[name] = combo;
            body.Children.Add(FieldRow(label, hint, combo));
        }
        body.Children.Add(Caption("数值变量（留空 = 不覆盖）"));
        foreach (var (name, label, hint) in NumberFields)
        {
            var box = new TextBox
            {
                Text = values.TryGetValue(name, out var v) ? v : "", Width = 150,
                HorizontalAlignment = HorizontalAlignment.Left,
                Background = Pal.Input, Foreground = Pal.Text, BorderBrush = Pal.Border,
                FontFamily = new FontFamily("Consolas"), Padding = new Thickness(6, 4, 6, 4),
            };
            _numbers[name] = box;
            body.Children.Add(FieldRow(label, hint, box));
        }
        body.Children.Add(new TextBlock
        {
            Text = "提示：Cross 告警需要同时覆盖 alert_terrain_impact=true（否则 visibleExpression 为 false）；"
                   + "想验证「常亮」可设 terrain_impact_steady=true；想验证「加速」可设 terrain_impact_blink_speed=7.6/12.0。",
            Foreground = Pal.Muted, TextWrapping = TextWrapping.Wrap, FontSize = 11.5, Margin = new Thickness(0, 4, 0, 0),
        });
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = body };
        root.Children.Add(scroll);

        var footerPanel = new DockPanel { Margin = new Thickness(16, 8, 16, 10) };
        var mainWindow = Application.Current?.MainWindow as FrameworkElement;
        var primaryStyle = mainWindow?.TryFindResource("PrimaryButton") as Style;
        var secondaryStyle = mainWindow?.TryFindResource("SecondaryButton") as Style;
        var apply = new Button { Content = "应用并刷新预览", Width = 140, Height = 32 };
        var clear = new Button { Content = "清空覆盖", Width = 90, Height = 32, Margin = new Thickness(8, 0, 0, 0) };
        var cancel = new Button { Content = "取消", Width = 76, Height = 32, Margin = new Thickness(8, 0, 0, 0) };
        if (primaryStyle is not null) apply.Style = primaryStyle;
        if (secondaryStyle is not null) { clear.Style = secondaryStyle; cancel.Style = secondaryStyle; }
        cancel.Click += (_, _) => DialogResult = false;
        clear.Click += (_, _) => { foreach (var c in _bools.Values) c.SelectedIndex = 0; foreach (var t in _numbers.Values) t.Text = ""; };
        apply.Click += (_, _) =>
        {
            var parts = new List<string>();
            foreach (var (name, combo) in _bools)
            {
                if (combo.SelectedIndex == 1) parts.Add(name + "=true");
                else if (combo.SelectedIndex == 2) parts.Add(name + "=false");
            }
            foreach (var (name, box) in _numbers)
            {
                var text = box.Text.Trim();
                if (text.Length == 0) continue;
                if (!double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out var n) || !double.IsFinite(n))
                {
                    MessageBox.Show(this, $"{name} 不是有效数字：{text}", "预览变量", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                parts.Add(name + "=" + n.ToString("0.######", CultureInfo.InvariantCulture));
            }
            Overrides = parts.Count == 0 ? null : string.Join(";", parts);
            DialogResult = true;
        };
        DockPanel.SetDock(apply, Dock.Right);
        DockPanel.SetDock(cancel, Dock.Right);
        DockPanel.SetDock(clear, Dock.Right);
        footerPanel.Children.Add(apply);
        footerPanel.Children.Add(cancel);
        footerPanel.Children.Add(clear);
        var footer = new Border
        {
            Background = Pal.TitleBar, BorderBrush = Pal.Divider, BorderThickness = new Thickness(0, 1, 0, 0),
            Child = footerPanel,
        };
        root.Children.Add(footer);
        DockPanel.SetDock(footer, Dock.Bottom);
        Content = root;
    }

    private static TextBlock Caption(string text) => new()
    {
        Text = text, Foreground = Pal.Accent, FontWeight = FontWeights.SemiBold,
        Margin = new Thickness(0, 8, 0, 6), TextWrapping = TextWrapping.Wrap,
    };

    private static FrameworkElement FieldRow(string label, string hint, FrameworkElement input)
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var text = new StackPanel { Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = label, Foreground = Pal.Text, TextWrapping = TextWrapping.Wrap });
        text.Children.Add(new TextBlock { Text = hint, Foreground = Pal.Muted, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
        Grid.SetColumn(text, 0);
        Grid.SetColumn(input, 1);
        grid.Children.Add(text);
        grid.Children.Add(input);
        return grid;
    }

    private static Dictionary<string, string> Parse(string? raw)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(raw)) return result;
        foreach (var item in raw.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var eq = item.IndexOf('=');
            if (eq > 0) result[item[..eq].Trim()] = item[(eq + 1)..].Trim();
        }
        return result;
    }
}
