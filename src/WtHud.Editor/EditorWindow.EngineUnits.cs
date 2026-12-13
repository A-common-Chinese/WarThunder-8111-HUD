// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Windows;
using System.Windows.Controls;
using WtHud.Engine;

namespace WtHud.UI.EditorWpf;

public sealed partial class EditorWindow
{
    private void OnEngineUnits(object sender, RoutedEventArgs e)
    {
        var window = new Window
        {
            Owner = this,
            Title = "引擎单元 · HudUnit 树",
            Width = 760,
            Height = 680,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = EditorUi.Background,
        };

        var tree = new TreeView
        {
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            Margin = new Thickness(12),
        };

        foreach (var unit in HudLegacyModuleAdapter.AdaptAll(_set.Layout))
            AddUnitNode(tree.Items, unit);

        var hint = new TextBlock
        {
            Text = "旧布局模块已转换为 HudUnit；这里是 1.0 编辑器功能树的只读预览。",
            Foreground = EditorUi.Muted,
            Margin = new Thickness(12, 12, 12, 0),
        };
        var root = new DockPanel();
        DockPanel.SetDock(hint, Dock.Top);
        root.Children.Add(hint);
        root.Children.Add(tree);
        window.Content = root;
        window.ShowDialog();
    }

    private static void AddUnitNode(ItemCollection items, HudUnit unit)
    {
        var node = new TreeViewItem
        {
            Header = $"{unit.Id}   [{unit.Role} / {unit.Primitive}]",
            IsExpanded = true,
        };
        foreach (var child in unit.Children) AddUnitNode(node.Items, child);
        items.Add(node);
    }
}
