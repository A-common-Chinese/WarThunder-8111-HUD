// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using WtHud.Customization;

namespace WtHud.UI.EditorWpf;

/// <summary>
/// Phase 3 layout canvas: a 1280x720 schematic where each HUD module is a draggable marker
/// placed from its effective anchor plus group/region/module offsets. Dragging edits the
/// module offset (degrees); align/copy/visibility/group actions go through the same model
/// and MarkDirty path as the Inspector, so undo, live preview and save stay in sync.
/// </summary>
public sealed partial class EditorWindow
{
    private const double CanvasW = 1280;
    private const double CanvasH = 720;
    private const double CanvasPxPerDeg = 10;
    private const double CanvasMarkerW = 150;
    private const double CanvasMarkerH = 48;

    private readonly Dictionary<string, Border> _canvasMarkers = new(StringComparer.Ordinal);
    private string? _canvasSelectedModuleId;
    private HudModuleDef? _canvasDragModule;
    private Point _canvasDragStartPoint;
    private HudOffset? _canvasDragStartOffset;
    private bool _canvasLoading;

    private void RefreshCanvas()
    {
        if (CanvasHost is null) return;
        CanvasHost.Children.Clear();
        _canvasMarkers.Clear();
        AddCanvasGuides();

        foreach (var module in _set.Layout.Modules.Values
                     .OrderBy(m => EffectiveOrder(m))
                     .ThenBy(m => m.Id, StringComparer.Ordinal))
        {
            var marker = BuildCanvasMarker(module);
            _canvasMarkers[module.Id] = marker;
            CanvasHost.Children.Add(marker);
        }

        if (CanvasGroupCombo is not null)
        {
            _canvasLoading = true;
            var selected = SelectedCanvasModule()?.Group;
            CanvasGroupCombo.Items.Clear();
            foreach (var (groupId, group) in _set.Layout.Groups)
                foreach (var region in group.Regions.Keys)
                    CanvasGroupCombo.Items.Add(groupId + "." + region);
            CanvasGroupCombo.SelectedItem = selected is not null && CanvasGroupCombo.Items.Contains(selected)
                ? selected
                : CanvasGroupCombo.Items.Count > 0 ? CanvasGroupCombo.Items[0] : null;
            _canvasLoading = false;
        }
        HighlightCanvasSelection();
    }

    private void AddCanvasGuides()
    {
        var frame = new Rectangle
        {
            Width = CanvasW,
            Height = CanvasH,
            Stroke = new SolidColorBrush(Color.FromRgb(0x2A, 0x4A, 0x33)),
            StrokeThickness = 2,
            IsHitTestVisible = false,
        };
        Canvas.SetLeft(frame, 1);
        Canvas.SetTop(frame, 1);
        CanvasHost.Children.Add(frame);

        void Line(double x1, double y1, double x2, double y2)
        {
            var line = new Line
            {
                X1 = x1, Y1 = y1, X2 = x2, Y2 = y2,
                Stroke = new SolidColorBrush(Color.FromArgb(0x55, 0x4A, 0x7A, 0x55)),
                StrokeThickness = 1,
                IsHitTestVisible = false,
            };
            CanvasHost.Children.Add(line);
        }
        Line(CanvasW / 2, 0, CanvasW / 2, CanvasH);
        Line(0, CanvasH / 2, CanvasW, CanvasH / 2);
        Line(80, 0, 80, CanvasH);
        Line(CanvasW - 80, 0, CanvasW - 80, CanvasH);
        Line(0, 70, CanvasW, 70);
        Line(0, CanvasH - 70, CanvasW, CanvasH - 70);

        foreach (var (anchor, point) in CanvasAnchorPoints())
        {
            var dot = new Ellipse
            {
                Width = 6, Height = 6,
                Fill = new SolidColorBrush(Color.FromArgb(0x99, 0x7C, 0xE3, 0x8B)),
                IsHitTestVisible = false,
                ToolTip = anchor.ToString(),
            };
            Canvas.SetLeft(dot, point.X - 3);
            Canvas.SetTop(dot, point.Y - 3);
            CanvasHost.Children.Add(dot);
        }
    }

    private static IReadOnlyList<(HudAnchor Anchor, Point Point)> CanvasAnchorPoints() => new[]
    {
        (HudAnchor.TopLeft, new Point(80, 70)),
        (HudAnchor.TopCenter, new Point(CanvasW / 2, 70)),
        (HudAnchor.TopRight, new Point(CanvasW - 80, 70)),
        (HudAnchor.MiddleLeft, new Point(80, CanvasH / 2)),
        (HudAnchor.Center, new Point(CanvasW / 2, CanvasH / 2)),
        (HudAnchor.MiddleRight, new Point(CanvasW - 80, CanvasH / 2)),
        (HudAnchor.BottomLeft, new Point(80, CanvasH - 70)),
        (HudAnchor.BottomCenter, new Point(CanvasW / 2, CanvasH - 70)),
        (HudAnchor.BottomRight, new Point(CanvasW - 80, CanvasH - 70)),
    };

    private Border BuildCanvasMarker(HudModuleDef module)
    {
        var (x, y) = ModuleCanvasPosition(module);
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock
        {
            Text = ModuleName(module.Id),
            Foreground = EditorUi.Text,
            FontWeight = FontWeights.SemiBold,
            FontSize = 12,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        panel.Children.Add(new TextBlock
        {
            Text = $"{module.Group} · {module.Offset.X:0.#},{module.Offset.Y:0.#}°",
            Foreground = EditorUi.Muted,
            FontSize = 10,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });

        var marker = new Border
        {
            Width = CanvasMarkerW,
            Height = CanvasMarkerH,
            Background = new SolidColorBrush(Color.FromArgb(0xD8, 0x0E, 0x1B, 0x12)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0xAA, 0x4A, 0x8A, 0x5A)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 5, 8, 4),
            Tag = module,
            ToolTip = module.Id + " · 拖动修改偏移；点击选中",
            Opacity = module.Enabled ? 1.0 : 0.4,
            Child = panel,
        };
        marker.MouseLeftButtonDown += (_, e) => OnCanvasMarkerMouseDown(module, e);
        Canvas.SetLeft(marker, x - CanvasMarkerW / 2);
        Canvas.SetTop(marker, y - CanvasMarkerH / 2);
        Panel.SetZIndex(marker, 10);
        return marker;
    }

    private (HudAnchor Anchor, double BaseX, double BaseY) ModuleCanvasBase(HudModuleDef module)
    {
        var groupId = module.Group.Split('.')[0];
        var regionId = module.Group.Contains('.') ? module.Group.Split('.')[1] : "";
        _set.Layout.Groups.TryGetValue(groupId, out var group);
        HudRegionDef? region = null;
        group?.Regions.TryGetValue(regionId, out region);

        var screenSpace = string.Equals(module.Space, "screen", StringComparison.OrdinalIgnoreCase);
        var anchor = module.Anchor
            ?? (screenSpace ? HudAnchor.Center : (region?.Anchor ?? group?.Anchor ?? HudAnchor.Center));
        var basePoint = CanvasAnchorPoints().First(p => p.Anchor == anchor).Point;
        var x = basePoint.X;
        var y = basePoint.Y;
        if (!screenSpace)
        {
            x += ((group?.Offset.X ?? 0) + (region?.Offset.X ?? 0)) * CanvasPxPerDeg;
            y += ((group?.Offset.Y ?? 0) + (region?.Offset.Y ?? 0)) * CanvasPxPerDeg;
        }
        var (fanX, fanY) = CanvasFan(module, anchor);
        return (anchor, x + fanX, y + fanY);
    }

    /// <summary>
    /// Several HUD modules share the same anchor; spread them into a small grid around the
    /// anchor so the schematic stays readable. This fan is display-only and never written
    /// to hud-layout.json; the model offset is still the drag delta in degrees.
    /// </summary>
    private (double X, double Y) CanvasFan(HudModuleDef module, HudAnchor anchor)
    {
        var peers = _set.Layout.Modules.Values
            .Where(m => EffectiveAnchor(m) == anchor)
            .OrderBy(m => EffectiveOrder(m))
            .ThenBy(m => m.Id, StringComparer.Ordinal)
            .ToList();
        var index = peers.FindIndex(m => ReferenceEquals(m, module) || m.Id == module.Id);
        if (index < 0) index = 0;
        var total = Math.Max(1, peers.Count);
        var cols = Math.Min(3, total);
        var rows = (total + cols - 1) / cols;
        var col = index % cols;
        var row = index / cols;
        var fanX = (col - (cols - 1) / 2.0) * 180;
        var fanY = (row - (rows - 1) / 2.0) * 62;
        return (fanX, fanY);
    }

    private HudAnchor EffectiveAnchor(HudModuleDef module)
    {
        var groupId = module.Group.Split('.')[0];
        var regionId = module.Group.Contains('.') ? module.Group.Split('.')[1] : "";
        _set.Layout.Groups.TryGetValue(groupId, out var group);
        HudRegionDef? region = null;
        group?.Regions.TryGetValue(regionId, out region);
        var screenSpace = string.Equals(module.Space, "screen", StringComparison.OrdinalIgnoreCase);
        return module.Anchor
            ?? (screenSpace ? HudAnchor.Center : (region?.Anchor ?? group?.Anchor ?? HudAnchor.Center));
    }

    private (double X, double Y) ModuleCanvasPosition(HudModuleDef module)
    {
        var (_, baseX, baseY) = ModuleCanvasBase(module);
        return (baseX + module.Offset.X * CanvasPxPerDeg,
                baseY + module.Offset.Y * CanvasPxPerDeg);
    }

    private HudModuleDef? SelectedCanvasModule()
    {
        if (_canvasSelectedModuleId is null) return null;
        return _set.Layout.Modules.TryGetValue(_canvasSelectedModuleId, out var module) ? module : null;
    }

    private void HighlightCanvasSelection()
    {
        foreach (var (id, marker) in _canvasMarkers)
        {
            var selected = id == _canvasSelectedModuleId;
            var module = _set.Layout.Modules.TryGetValue(id, out var m) ? m : null;
            marker.BorderBrush = selected
                ? new SolidColorBrush(Color.FromRgb(0xFF, 0xD1, 0x66))
                : new SolidColorBrush(Color.FromArgb(0xAA, 0x4A, 0x8A, 0x5A));
            marker.BorderThickness = new Thickness(selected ? 2 : 1);
            marker.Opacity = module is { Enabled: false } ? 0.4 : 1.0;
            Panel.SetZIndex(marker, selected ? 20 : 10);
        }
    }

    private void OnCanvasMarkerMouseDown(HudModuleDef module, MouseButtonEventArgs e)
    {
        _canvasSelectedModuleId = module.Id;
        var item = SelectModule(module.Id);
        if (item is not null)
            OnTreeSelected(Tree, new RoutedPropertyChangedEventArgs<object>(item, item));
        HighlightCanvasSelection();
        _canvasDragModule = module;
        _canvasDragStartPoint = e.GetPosition(CanvasHost);
        _canvasDragStartOffset = new HudOffset(module.Offset.X, module.Offset.Y);
        CanvasHost.CaptureMouse();
        e.Handled = true;
    }

    private void OnCanvasMouseMove(object sender, MouseEventArgs e)
    {
        if (_canvasDragModule is null || _canvasDragStartOffset is null) return;
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            EndCanvasDrag();
            return;
        }
        var p = e.GetPosition(CanvasHost);
        var module = _canvasDragModule;
        module.Offset.X = Math.Round(_canvasDragStartOffset.X + (p.X - _canvasDragStartPoint.X) / CanvasPxPerDeg, 2);
        module.Offset.Y = Math.Round(_canvasDragStartOffset.Y + (p.Y - _canvasDragStartPoint.Y) / CanvasPxPerDeg, 2);
        if (_canvasMarkers.TryGetValue(module.Id, out var marker))
        {
            var (x, y) = ModuleCanvasPosition(module);
            Canvas.SetLeft(marker, x - CanvasMarkerW / 2);
            Canvas.SetTop(marker, y - CanvasMarkerH / 2);
        }
        e.Handled = true;
    }

    private void OnCanvasMouseUp(object sender, MouseEventArgs e)
    {
        if (_canvasDragModule is not null && e.LeftButton == MouseButtonState.Released)
            EndCanvasDrag();
    }

    private void EndCanvasDrag()
    {
        if (_canvasDragModule is null) return;
        var module = _canvasDragModule;
        var start = _canvasDragStartOffset;
        _canvasDragModule = null;
        _canvasDragStartOffset = null;
        CanvasHost.ReleaseMouseCapture();
        var moved = start is not null
            && (Math.Abs(module.Offset.X - start.X) > 0.001 || Math.Abs(module.Offset.Y - start.Y) > 0.001);
        RefreshCanvas();
        SelectModuleAndInspector(module);
        if (!moved) return;
        MarkDirty();
        StatusText.Text = $"已移动模块：{ModuleName(module.Id)} ({module.Offset.X:0.##}, {module.Offset.Y:0.##})°";
    }

    private void SelectModuleAndInspector(HudModuleDef module)
    {
        _canvasSelectedModuleId = module.Id;
        var item = SelectModule(module.Id);
        if (item is not null)
            OnTreeSelected(Tree, new RoutedPropertyChangedEventArgs<object>(item, item));
        HighlightCanvasSelection();
    }

    private void OnCanvasAlign(object sender, RoutedEventArgs e)
    {
        if (SelectedCanvasModule() is not { } module) return;
        var tag = (sender as FrameworkElement)?.Tag as string ?? "";
        var (_, baseX, baseY) = ModuleCanvasBase(module);
        switch (tag)
        {
            case "left": module.Offset.X = Math.Round((160 - baseX) / CanvasPxPerDeg, 2); break;
            case "hcenter": module.Offset.X = Math.Round((CanvasW / 2 - baseX) / CanvasPxPerDeg, 2); break;
            case "right": module.Offset.X = Math.Round((CanvasW - 160 - baseX) / CanvasPxPerDeg, 2); break;
            case "top": module.Offset.Y = Math.Round((90 - baseY) / CanvasPxPerDeg, 2); break;
            case "vcenter": module.Offset.Y = Math.Round((CanvasH / 2 - baseY) / CanvasPxPerDeg, 2); break;
            case "bottom": module.Offset.Y = Math.Round((CanvasH - 90 - baseY) / CanvasPxPerDeg, 2); break;
            default: return;
        }
        MarkDirty();
        RefreshCanvas();
        SelectModuleAndInspector(module);
        StatusText.Text = $"已对齐模块：{ModuleName(module.Id)}";
    }

    private void OnCanvasDuplicate(object sender, RoutedEventArgs e)
    {
        if (SelectedCanvasModule() is not { } module) return;
        var baseId = module.Id + ".copy";
        var id = baseId;
        for (var n = 2; _set.Layout.Modules.ContainsKey(id); n++) id = baseId + n;
        var clone = JsonSerializer.Deserialize<HudModuleDef>(
            JsonSerializer.Serialize(module, HudCustomizationLoader.JsonOptions),
            HudCustomizationLoader.JsonOptions);
        if (clone is null) return;
        clone.Id = id;
        clone.Order = module.Order + 1;
        clone.Offset = new HudOffset(module.Offset.X + 0.5, module.Offset.Y + 0.5);
        _set.Layout.Modules[id] = clone;
        BuildTree();
        MarkDirty();
        RefreshCanvas();
        SelectModuleAndInspector(clone);
        StatusText.Text = $"已复制模块：{ModuleName(module.Id)} → {ModuleName(id)}";
    }

    private void OnCanvasToggleVisible(object sender, RoutedEventArgs e)
    {
        if (SelectedCanvasModule() is not { } module) return;
        module.Enabled = !module.Enabled;
        BuildTree();
        MarkDirty();
        RefreshCanvas();
        SelectModuleAndInspector(module);
        StatusText.Text = $"{(module.Enabled ? "已显示" : "已隐藏")}模块：{ModuleName(module.Id)}";
    }

    private void OnCanvasResetOffset(object sender, RoutedEventArgs e)
    {
        if (SelectedCanvasModule() is not { } module) return;
        module.Offset = new HudOffset();
        MarkDirty();
        RefreshCanvas();
        SelectModuleAndInspector(module);
        StatusText.Text = $"已重置偏移：{ModuleName(module.Id)}";
    }

    private void OnCanvasGroupChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_canvasLoading || SelectedCanvasModule() is not { } module) return;
        if (CanvasGroupCombo.SelectedItem is not string group || group == module.Group) return;
        module.Group = group;
        BuildTree();
        MarkDirty();
        RefreshCanvas();
        SelectModuleAndInspector(module);
        StatusText.Text = $"已移动模块到分组：{ModuleName(module.Id)} → {group}";
    }
}
