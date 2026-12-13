// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using WtHud.Customization;
using WtHud.Engine;

namespace WtHud.UI.EditorWpf;

public sealed partial class EditorWindow
{
    private void EditSelectedUnit(Window owner, TreeView tree, TextBox details)
    {
        if ((tree.SelectedItem as TreeViewItem)?.Tag is not HudUnit unit)
        {
            MessageBox.Show(owner, "先在左侧选中一个单元。", "编辑 HudUnit",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var window = new Window
        {
            Owner = owner,
            Title = "编辑 HudUnit · " + unit.Id,
            Width = 460,
            Height = 430,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = EditorUi.Background,
        };
        var panel = new StackPanel { Margin = new Thickness(18) };
        panel.Children.Add(new TextBlock
        {
            Text = unit.Id,
            Foreground = EditorUi.Accent,
            Margin = new Thickness(0, 0, 0, 10),
        });

        var anchor = new ComboBox
        {
            ItemsSource = Enum.GetValues<HudAnchor>(),
            SelectedItem = unit.Placement.Anchor,
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var offsetX = Field(unit.Placement.OffsetXDeg);
        var offsetY = Field(unit.Placement.OffsetYDeg);
        var scale = Field(unit.Placement.Scale);
        var text = new TextBox
        {
            Text = unit.Text,
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var visible = new CheckBox
        {
            Content = "显示",
            IsChecked = unit.Visible,
            Foreground = EditorUi.Text,
            Margin = new Thickness(0, 0, 0, 12),
        };

        panel.Children.Add(Label("锚点"));
        panel.Children.Add(anchor);
        panel.Children.Add(Label("水平偏移（度）"));
        panel.Children.Add(offsetX);
        panel.Children.Add(Label("垂直偏移（度）"));
        panel.Children.Add(offsetY);
        panel.Children.Add(Label("缩放"));
        panel.Children.Add(scale);
        panel.Children.Add(Label("文字"));
        panel.Children.Add(text);
        panel.Children.Add(visible);

        var save = new Button
        {
            Content = "应用",
            Padding = new Thickness(14, 6, 14, 6),
            HorizontalAlignment = HorizontalAlignment.Right,
            Background = EditorUi.Accent,
            Foreground = EditorUi.Background,
            BorderBrush = EditorUi.Border,
        };
        save.Click += (_, _) =>
        {
            if (!TryParse(offsetX.Text, out var ox) || !TryParse(offsetY.Text, out var oy)
                || !TryParse(scale.Text, out var sc) || sc <= 0)
            {
                MessageBox.Show(window, "偏移或缩放不是有效数字。", "编辑 HudUnit",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            unit.Placement = new HudUnitPlacement
            {
                Anchor = anchor.SelectedItem is HudAnchor a ? a : HudAnchor.Center,
                OffsetXDeg = ox,
                OffsetYDeg = oy,
                Scale = sc,
                WidthDeg = unit.Placement.WidthDeg,
                HeightDeg = unit.Placement.HeightDeg,
                VisibleInAim = unit.Placement.VisibleInAim,
                AimOffsetXDeg = unit.Placement.AimOffsetXDeg,
                AimOffsetYDeg = unit.Placement.AimOffsetYDeg,
                AimScale = unit.Placement.AimScale,
            };
            unit.Text = text.Text;
            unit.Visible = visible.IsChecked == true;
            if (tree.SelectedItem is TreeViewItem node)
                node.Header = $"{unit.Id}   [{unit.Role} / {unit.Primitive}]";
            details.Text = DescribeUnit(unit);
            window.Close();
        };
        panel.Children.Add(save);
        window.Content = panel;
        window.ShowDialog();
    }

    private static TextBlock Label(string text) => new()
    {
        Text = text,
        Foreground = EditorUi.Muted,
        FontSize = 12,
        Margin = new Thickness(0, 0, 0, 2),
    };

    private static TextBox Field(double value) => new()
    {
        Text = value.ToString("0.###", CultureInfo.InvariantCulture),
        Background = EditorUi.Input,
        Foreground = EditorUi.Text,
        Margin = new Thickness(0, 0, 0, 8),
    };

    private static bool TryParse(string text, out double value) =>
        double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out value);

    private static string DescribeUnit(HudUnit unit)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Id: " + unit.Id);
        sb.AppendLine("Source: " + unit.Source);
        sb.AppendLine("Role: " + unit.Role);
        sb.AppendLine("Primitive: " + unit.Primitive);
        sb.AppendLine("Anchor: " + unit.Placement.Anchor);
        sb.AppendLine("Offset: " + unit.Placement.OffsetXDeg + ", " + unit.Placement.OffsetYDeg);
        sb.AppendLine("Scale: " + unit.Placement.Scale);
        sb.AppendLine("Visible: " + unit.Visible);
        sb.AppendLine("Style: " + unit.StyleId);
        sb.AppendLine("Animation: " + unit.AnimationId);
        if (unit.Data.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Data:");
            foreach (var pair in unit.Data)
                sb.AppendLine("  " + pair.Key + " = " + pair.Value.AsText());
        }
        return sb.ToString();
    }
}
