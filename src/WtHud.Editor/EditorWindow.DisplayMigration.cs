// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WtHud.Customization;

namespace WtHud.UI.EditorWpf;

public sealed partial class EditorWindow
{
    private sealed record AimPendingItem(string Kind, object Owner, string Label, string OldExpression, string NewExpression);

    private void OnDisplayMigrationPrecheck(object sender, RoutedEventArgs e) => ShowDisplayMigrationPrecheck();

    /// <summary>One merged expression per legacy Aim.Visible=false owner (module or element).</summary>
    private static string MergeAimHide(string? oldExpression)
    {
        var old = oldExpression?.Trim() ?? "";
        return string.IsNullOrWhiteSpace(old) ? "aim_blend <= 0.5" : $"({old}) && (aim_blend <= 0.5)";
    }

    private List<AimPendingItem> CollectPendingAimItems()
    {
        var items = new List<AimPendingItem>();
        foreach (var module in _set.Layout.Modules.Values.OrderBy(m => m.Id, StringComparer.Ordinal))
        {
            if (module.Aim?.Visible == false)
            {
                var old = module.Visibility?.Expression?.Trim() ?? "";
                items.Add(new AimPendingItem("模块", module,
                    $"模块 · {ModuleName(module.Id)}  ({module.Id})", old, MergeAimHide(old)));
            }
            foreach (var element in module.Elements.Values.OrderBy(el => el.Id, StringComparer.Ordinal))
            {
                if (element.Aim?.Visible != false) continue;
                var old = element.Visibility?.Expression?.Trim() ?? "";
                items.Add(new AimPendingItem("元素", element,
                    $"元素 · {ElementName(element.Id)}  ({module.Id} / {element.Id})", old, MergeAimHide(old)));
            }
        }
        return items;
    }

    /// <summary>
    /// Display-model migration precheck: lists every module/element still using the legacy Aim.Visible=false
    /// switch with the merged display condition each one would get, then migrates all in one action.
    /// Groups/regions/slots have no Visibility field and are intentionally out of scope (still honoured at runtime).
    /// </summary>
    private void ShowDisplayMigrationPrecheck()
    {
        var pending = CollectPendingAimItems();
        if (pending.Count == 0)
        {
            MessageBox.Show(this,
                "没有发现使用旧「瞄准时隐藏」（Aim.Visible=false）的模块或元素，无需迁移。\n\n"
                + "说明：区域/分组/槽位的旧瞄准隐藏没有显示条件字段，不在批量迁移范围内（运行时仍生效）。",
                "显示模型迁移预检", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialog = new Window
        {
            Owner = this,
            Title = "显示模型迁移预检",
            Width = 880,
            Height = 560,
            MinWidth = 720,
            MinHeight = 420,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
            Background = Pal.Background,
            Foreground = Pal.Text,
            FontFamily = new FontFamily("Microsoft YaHei UI"),
            FontSize = 12.5,
        };
        var itemStyle = new Style(typeof(ListBoxItem));
        itemStyle.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        itemStyle.Setters.Add(new Setter(Control.ForegroundProperty, Pal.Text));
        itemStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8, 5, 8, 5)));
        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Control.BackgroundProperty, Pal.Raised));
        itemStyle.Triggers.Add(hover);
        var selected = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
        selected.Setters.Add(new Setter(Control.BackgroundProperty, Pal.Selection));
        selected.Setters.Add(new Setter(Control.ForegroundProperty, Pal.Text));
        itemStyle.Triggers.Add(selected);
        dialog.Resources[typeof(ListBoxItem)] = itemStyle;

        var root = new DockPanel();
        var header = new Border
        {
            Background = Pal.Header, BorderBrush = Pal.Divider, BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(16, 10, 16, 10),
            Child = new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = "显示模型迁移预检", FontWeight = FontWeights.SemiBold, FontSize = 15, Foreground = Pal.Text },
                    new TextBlock
                    {
                        Text = $"发现 {pending.Count} 项仍使用旧「瞄准时隐藏」（Aim.Visible=false）。迁移只改显示条件，不改变可见结果，保留 Aim 偏移/缩放/缩放覆盖。",
                        Foreground = Pal.Muted, Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap,
                    },
                },
            },
        };
        root.Children.Add(header);
        DockPanel.SetDock(header, Dock.Top);

        var footerPanel = new DockPanel();
        var migrateAll = new Button
        {
            Content = $"全部迁移（{pending.Count} 项）", Width = 150, Height = 32,
            Style = (Style)FindResource("PrimaryButton"),
        };
        var cancel = new Button
        {
            Content = "取消", Width = 76, Height = 32, Margin = new Thickness(8, 0, 0, 0),
            Style = (Style)FindResource("SecondaryButton"),
        };
        cancel.Click += (_, _) => dialog.DialogResult = false;
        DockPanel.SetDock(migrateAll, Dock.Right);
        DockPanel.SetDock(cancel, Dock.Right);
        footerPanel.Children.Add(migrateAll);
        footerPanel.Children.Add(cancel);
        footerPanel.Children.Add(new TextBlock
        {
            Text = "迁移后可 Ctrl+Z 撤销；保存仍需「保存至本机设置」。旧 Aim.Visible=false 运行时继续兼容。\n"
                   + "不在范围：区域/分组/槽位（没有 Visibility 字段）、旧动画字段。",
            Foreground = Pal.Muted, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 2, 12, 2), FontSize = 11.5,
        });
        var footer = new Border
        {
            Background = Pal.TitleBar, BorderBrush = Pal.Divider, BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(14, 8, 14, 8), Child = footerPanel,
        };
        root.Children.Add(footer);
        DockPanel.SetDock(footer, Dock.Bottom);

        var body = new DockPanel { Margin = new Thickness(14, 10, 14, 10) };
        var hint = new TextBlock
        {
            Text = "将写入的显示条件（左侧为模块/元素，右侧为合并结果）：",
            Foreground = Pal.Muted, Margin = new Thickness(0, 0, 0, 6),
        };
        DockPanel.SetDock(hint, Dock.Top);
        body.Children.Add(hint);
        var list = new ListBox
        {
            ItemsSource = pending.Select(p => p.Label
                + "   " + (p.OldExpression.Length == 0 ? "（无显示条件）" : "旧条件：" + OneLine(p.OldExpression))
                + "   ⇒   " + p.NewExpression).ToList(),
            Background = Pal.Input, Foreground = Pal.Text, BorderBrush = Pal.Border,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 12,
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Auto);
        body.Children.Add(list);
        root.Children.Add(body);

        var previous = (Tree.SelectedItem as TreeViewItem)?.Tag;
        migrateAll.Click += (_, _) =>
        {
            foreach (var item in pending)
            {
                if (item.Owner is HudModuleDef module)
                {
                    module.Visibility ??= new HudVisibilitySpec { Default = true };
                    module.Visibility.Expression = item.NewExpression;
                    if (module.Aim is not null) module.Aim.Visible = true;
                }
                else if (item.Owner is HudElementDef element)
                {
                    element.Visibility ??= new HudVisibilitySpec { Default = true };
                    element.Visibility.Expression = item.NewExpression;
                    if (element.Aim is not null) element.Aim.Visible = true;
                }
            }
            MarkDirty();
            BuildTree();
            if (previous is HudModuleDef pm) SelectModule(pm.Id);
            else if (previous is HudElementDef pe)
            {
                var parent = ModuleOfElement(pe);
                if (parent is not null) SelectModule(parent.Id);
            }
            StatusText.Text = $"显示模型迁移：已把 {pending.Count} 项旧 Aim.Visible 并入显示条件（尚未保存，Ctrl+Z 可撤销）";
            dialog.DialogResult = true;
        };
        dialog.Content = root;
        if (dialog.ShowDialog() == true)
        {
            MessageBox.Show(this,
                $"已迁移 {pending.Count} 项：显示条件已按 (旧条件) && (aim_blend <= 0.5) 合并，Aim.Visible 设回 true，Aim 偏移/缩放保持不变。\n\n"
                + "状态为「已修改」；请点「保存至本机设置」写入磁盘。Ctrl+Z 可整体撤销本次迁移。",
                "显示模型迁移预检", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private static string OneLine(string text) =>
        text.Length <= 64 ? text : text[..63] + "…";
}
