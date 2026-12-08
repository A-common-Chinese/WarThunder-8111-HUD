// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WtHud.Customization;

namespace WtHud.UI.EditorWpf;

public partial class EditorWindow
{
    private HudModuleDef? _dragModule;
    private Point _dragStart;

    private void InitModuleDragDrop()
    {
        Tree.AllowDrop = true;
        Tree.PreviewMouseLeftButtonDown += OnTreeDragStart;
        Tree.MouseMove += OnTreeDragMove;
        Tree.DragOver += OnTreeDragOver;
        Tree.Drop += OnTreeDrop;
    }

    private void OnTreeDragStart(object sender, MouseButtonEventArgs e)
    {
        _dragModule = null;
        var item = FindTreeItem(e.OriginalSource as DependencyObject);
        if (item?.Tag is HudModuleDef module)
        {
            _dragModule = module;
            _dragStart = e.GetPosition(Tree);
        }
    }

    private void OnTreeDragMove(object sender, MouseEventArgs e)
    {
        if (_dragModule is null || e.LeftButton != MouseButtonState.Pressed) return;
        var p = e.GetPosition(Tree);
        if (Math.Abs(p.X - _dragStart.X) < 6 && Math.Abs(p.Y - _dragStart.Y) < 6) return;
        DragDrop.DoDragDrop(Tree, _dragModule.Id, DragDropEffects.Move);
    }

    private void OnTreeDragOver(object sender, DragEventArgs e)
    {
        e.Effects = _dragModule is null ? DragDropEffects.None : DragDropEffects.Move;
        e.Handled = true;
    }

    private void OnTreeDrop(object sender, DragEventArgs e)
    {
        var source = _dragModule;
        _dragModule = null;
        if (source is null) return;
        var targetItem = FindTreeItem(e.OriginalSource as DependencyObject);
        if (targetItem?.Tag is not HudModuleDef target || ReferenceEquals(source, target)) return;

        var ordered = _set.Layout.Modules.Values
            .Where(m => m.Kind == HudModuleKind.Custom
                        || HudAnimationModuleRegistry.DefaultDrawOrder.ContainsKey(m.Id))
            .OrderBy(EffectiveOrder)
            .ThenBy(m => m.Id, StringComparer.Ordinal)
            .ToList();
        ordered.Remove(source);
        var targetIndex = ordered.IndexOf(target);
        if (targetIndex < 0) return;

        var after = e.GetPosition(targetItem).Y > targetItem.ActualHeight / 2;
        source.Group = target.Group;
        ordered.Insert(targetIndex + (after ? 1 : 0), source);
        for (var i = 0; i < ordered.Count; i++) ordered[i].Order = (i + 1) * 10;

        BuildTree();
        SelectModule(source.Id);
        MarkDirty();
        StatusText.Text = $"已移动模块：{ModuleName(source.Id)} → {source.Group}";
        e.Handled = true;
    }

    private static TreeViewItem? FindTreeItem(DependencyObject? source)
    {
        while (source is not null and not TreeViewItem)
            source = VisualTreeHelper.GetParent(source);
        return source as TreeViewItem;
    }
}
