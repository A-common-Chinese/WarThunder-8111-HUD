// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using WtHud.Customization;
using Path = System.IO.Path;

namespace WtHud.UI.EditorWpf;

/// <summary>
/// Phase 3 layout canvas. When the runtime preview is available its sidecar boxes give real
/// module bounds (1280x720); otherwise it falls back to an anchor+offset schematic. Supports
/// multi-select, marquee selection, group drag, batch align/copy/visibility/reset/group move.
/// </summary>
public sealed partial class EditorWindow
{
    private const double CanvasW = 1280;
    private const double CanvasH = 720;
    private const double FallbackPxPerDeg = 10;

    private sealed class CanvasBox
    {
        public string Id { get; set; } = "";
        public double X { get; set; }
        public double Y { get; set; }
        public double W { get; set; }
        public double H { get; set; }
        public bool Visible { get; set; } = true;
    }

    private sealed class CanvasBoxFile
    {
        public double PixelsPerDegree { get; set; } = 10;
        public List<CanvasBox> Modules { get; set; } = new();
    }

    private readonly Dictionary<string, CanvasBox> _canvasBoxes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Border> _canvasMarkers = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Rect> _canvasMarkerRects = new(StringComparer.Ordinal);
    private readonly HashSet<string> _canvasSelection = new(StringComparer.Ordinal);
    private readonly List<HudModuleDef> _canvasDragModules = new();
    private readonly Dictionary<string, (double X, double Y)> _canvasDragStarts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Rect> _canvasDragStartRects = new(StringComparer.Ordinal);
    private string? _canvasSelectedModuleId;
    private double _canvasPpd = FallbackPxPerDeg;
    private bool _canvasRealBoxes;
    private bool _canvasLoading;
    private Point _canvasDragStartPoint;
    private Rectangle? _canvasMarquee;
    private Point _canvasMarqueeStart;
    private bool _canvasMarqueeAdd;
    private bool _canvasDragEnabled;
    private bool _canvasDragActive;

    private void RefreshCanvasData(bool useUnsaved)
    {
        if (CanvasHost is null) return;
        var exe = FindRuntimeExe();
        if (exe is null)
        {
            _canvasBoxes.Clear();
            _canvasRealBoxes = false;
            _canvasPpd = FallbackPxPerDeg;
            RefreshCanvas();
            return;
        }

        string? tempDataDir = null;
        var png = Path.Combine(Path.GetTempPath(), "wthud-canvas-" + Guid.NewGuid().ToString("N") + ".png");
        var boxesPath = Path.Combine(Path.GetTempPath(), "wthud-canvas-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var dataDir = WtHud.AppPaths.DataDirectory;
            if (useUnsaved)
            {
                tempDataDir = Path.Combine(Path.GetTempPath(), "wthud-canvas-data-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(tempDataDir);
                foreach (var file in Directory.GetFiles(dataDir, "*.json"))
                    File.Copy(file, Path.Combine(tempDataDir, Path.GetFileName(file)), overwrite: true);
                File.WriteAllText(Path.Combine(tempDataDir, HudCustomizationLoader.LayoutFileName),
                    JsonSerializer.Serialize(_set.Layout, HudCustomizationLoader.JsonOptions));
                File.WriteAllText(Path.Combine(tempDataDir, HudCustomizationLoader.TextFileName),
                    JsonSerializer.Serialize(_set.Text, HudCustomizationLoader.JsonOptions));
                File.WriteAllText(Path.Combine(tempDataDir, HudCustomizationLoader.ThemeFileName),
                    JsonSerializer.Serialize(_set.Theme, HudCustomizationLoader.JsonOptions));
                File.WriteAllText(Path.Combine(tempDataDir, HudCustomizationLoader.ColorFileName),
                    JsonSerializer.Serialize(_set.Color, HudCustomizationLoader.JsonOptions));
                dataDir = tempDataDir;
            }

            var psi = new ProcessStartInfo
            {
                FileName = exe,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(exe) ?? AppContext.BaseDirectory,
            };
            psi.ArgumentList.Add("preview");
            psi.ArgumentList.Add(png);
            psi.ArgumentList.Add("1280");
            psi.ArgumentList.Add("720");
            psi.ArgumentList.Add("est");
            psi.ArgumentList.Add(boxesPath);
            psi.Environment["WTHUD_DATA_DIR"] = dataDir;
            using var process = Process.Start(psi);
            if (process is null) throw new InvalidOperationException("无法启动 WtHud.exe");
            var stdout = process.StandardOutput.ReadToEnd();
            var stderr = process.StandardError.ReadToEnd();
            if (!process.WaitForExit(15000))
            {
                try { process.Kill(true); } catch { }
                throw new TimeoutException("WtHud.exe preview 超时");
            }
            if (process.ExitCode != 0 || !File.Exists(boxesPath))
                throw new InvalidOperationException(string.IsNullOrWhiteSpace(stderr) ? stdout.Trim() : stderr.Trim());

            var parsed = JsonSerializer.Deserialize<CanvasBoxFile>(File.ReadAllText(boxesPath),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            _canvasBoxes.Clear();
            if (parsed is not null)
            {
                _canvasPpd = Math.Max(1, parsed.PixelsPerDegree);
                foreach (var box in parsed.Modules)
                    _canvasBoxes[box.Id] = box;
            }
            _canvasRealBoxes = _canvasBoxes.Count > 0;
            RefreshCanvas();
            StatusText.Text = _canvasRealBoxes
                ? $"画布已同步：{_canvasBoxes.Count} 个模块真实包围盒（{_canvasPpd:0.##} px/°）"
                : "画布使用锚点示意：未取得模块包围盒";
        }
        catch (Exception ex)
        {
            _canvasBoxes.Clear();
            _canvasRealBoxes = false;
            _canvasPpd = FallbackPxPerDeg;
            RefreshCanvas();
            SetProblems(new[] { "画布真实位置不可用，已回退为锚点示意：" + ex.Message });
        }
        finally
        {
            try { if (File.Exists(png)) File.Delete(png); } catch { }
            try { if (File.Exists(boxesPath)) File.Delete(boxesPath); } catch { }
            if (tempDataDir is not null)
            {
                try { Directory.Delete(tempDataDir, recursive: true); } catch { }
            }
        }
    }

    private void RefreshCanvas()
    {
        if (CanvasHost is null) return;
        CanvasHost.Children.Clear();
        _canvasMarkers.Clear();
        _canvasMarkerRects.Clear();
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
            var selected = SelectedCanvasModules().LastOrDefault()?.Group;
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
            x += ((group?.Offset.X ?? 0) + (region?.Offset.X ?? 0)) * FallbackPxPerDeg;
            y += ((group?.Offset.Y ?? 0) + (region?.Offset.Y ?? 0)) * FallbackPxPerDeg;
        }
        return (anchor, x, y);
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

    /// <summary>Display-only fan-out for modules without a real preview box.</summary>
    private (double X, double Y) FallbackFan(HudModuleDef module, HudAnchor anchor)
    {
        var peers = _set.Layout.Modules.Values
            .Where(m => !_canvasBoxes.ContainsKey(m.Id) && EffectiveAnchor(m) == anchor)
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
        return ((col - (cols - 1) / 2.0) * 170, (row - (rows - 1) / 2.0) * 58);
    }

    private Rect ModuleCanvasRect(HudModuleDef module)
    {
        if (_canvasBoxes.TryGetValue(module.Id, out var box))
        {
            var w = Math.Max(box.W, 72);
            var h = Math.Max(box.H, 30);
            var x = box.W < 72 ? box.X + box.W / 2 - w / 2 : box.X;
            var y = box.H < 30 ? box.Y + box.H / 2 - h / 2 : box.Y;
            return new Rect(x, y, w, h);
        }
        var (anchor, baseX, baseY) = ModuleCanvasBase(module);
        var (fanX, fanY) = FallbackFan(module, anchor);
        var cx = baseX + fanX + module.Offset.X * FallbackPxPerDeg;
        var cy = baseY + fanY + module.Offset.Y * FallbackPxPerDeg;
        return new Rect(cx - 75, cy - 24, 150, 48);
    }

    private Border BuildCanvasMarker(HudModuleDef module)
    {
        var rect = ModuleCanvasRect(module);
        _canvasMarkerRects[module.Id] = rect;
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock
        {
            Text = ModuleName(module.Id),
            Foreground = EditorUi.Text,
            FontWeight = FontWeights.SemiBold,
            FontSize = 11,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        if (rect.Height >= 36)
            panel.Children.Add(new TextBlock
            {
                Text = $"{module.Group} · {module.Offset.X:0.#},{module.Offset.Y:0.#}°",
                Foreground = EditorUi.Muted,
                FontSize = 9,
                TextTrimming = TextTrimming.CharacterEllipsis,
            });

        var marker = new Border
        {
            Width = rect.Width,
            Height = rect.Height,
            Background = new SolidColorBrush(Color.FromArgb(0xD8, 0x0E, 0x1B, 0x12)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0xAA, 0x4A, 0x8A, 0x5A)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(5, 3, 5, 2),
            Tag = module,
            ToolTip = module.Id + " · 点击选中；开启「拖动位置」后可拖动/框选；Ctrl 点击多选",
            Opacity = module.Enabled ? 1.0 : 0.4,
            Child = panel,
            ClipToBounds = true,
        };
        marker.MouseLeftButtonDown += (_, e) => OnCanvasMarkerMouseDown(module, e);
        Canvas.SetLeft(marker, rect.X);
        Canvas.SetTop(marker, rect.Y);
        Panel.SetZIndex(marker, 10);
        return marker;
    }

    private List<HudModuleDef> SelectedCanvasModules() =>
        _canvasSelection
            .Select(id => _set.Layout.Modules.TryGetValue(id, out var m) ? m : null)
            .Where(m => m is not null)
            .Select(m => m!)
            .ToList();

    private void HighlightCanvasSelection()
    {
        foreach (var (id, marker) in _canvasMarkers)
        {
            var selected = _canvasSelection.Contains(id);
            var module = _set.Layout.Modules.TryGetValue(id, out var m) ? m : null;
            // Keep the border thickness fixed so selecting never reflows or shifts the
            // marker content (the old 1px -> 2px change made items look like they moved).
            marker.BorderThickness = new Thickness(1);
            marker.BorderBrush = selected
                ? new SolidColorBrush(Color.FromRgb(0xFF, 0xD1, 0x66))
                : new SolidColorBrush(Color.FromArgb(0xAA, 0x4A, 0x8A, 0x5A));
            marker.Background = selected
                ? new SolidColorBrush(Color.FromArgb(0xEC, 0x1A, 0x33, 0x20))
                : new SolidColorBrush(Color.FromArgb(0xD8, 0x0E, 0x1B, 0x12));
            marker.Opacity = module is { Enabled: false } ? 0.4 : 1.0;
            Panel.SetZIndex(marker, selected ? 20 : 10);
        }
    }

    private void OnCanvasDragToggleChanged(object sender, RoutedEventArgs e)
    {
        _canvasDragEnabled = CanvasDragToggle?.IsChecked == true;
        if (CanvasHost is not null)
            CanvasHost.Cursor = _canvasDragEnabled ? Cursors.SizeAll : Cursors.Arrow;
        if (!_canvasDragEnabled && (_canvasDragModules.Count > 0 || _canvasMarquee is not null))
            EndCanvasInteraction();
        StatusText.Text = _canvasDragEnabled
            ? "拖动位置：已开启（按住模块拖动 / 空白拖动框选；再次按下关闭）"
            : "拖动位置：已关闭（点击只选中，不会移动）";
    }

    private void OnCanvasMarkerMouseDown(HudModuleDef module, MouseButtonEventArgs e)
    {
        var ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
        if (ctrl)
        {
            if (_canvasSelection.Contains(module.Id))
            {
                _canvasSelection.Remove(module.Id);
                if (_canvasSelectedModuleId == module.Id)
                    _canvasSelectedModuleId = _canvasSelection.LastOrDefault();
                HighlightCanvasSelection();
                e.Handled = true;
                return;
            }
            _canvasSelection.Add(module.Id);
        }
        else if (!_canvasSelection.Contains(module.Id))
        {
            _canvasSelection.Clear();
            _canvasSelection.Add(module.Id);
        }
        _canvasSelectedModuleId = module.Id;
        // Preserve the other members when Ctrl-clicking / dragging a multi-selection.
        SelectCanvasModuleInInspector(module, preserveSelection: ctrl || _canvasSelection.Count > 1);
        HighlightCanvasSelection();

        _canvasDragModules.Clear();
        _canvasDragStarts.Clear();
        _canvasDragStartRects.Clear();
        _canvasDragActive = false;
        // Position dragging is opt-in: without the 「拖动位置」 toggle a click only selects.
        if (_canvasDragEnabled)
        {
            foreach (var selected in SelectedCanvasModules())
            {
                _canvasDragModules.Add(selected);
                _canvasDragStarts[selected.Id] = (selected.Offset.X, selected.Offset.Y);
                _canvasDragStartRects[selected.Id] = ModuleCanvasRect(selected);
            }
            _canvasDragStartPoint = e.GetPosition(CanvasHost);
            CanvasHost.CaptureMouse();
        }
        e.Handled = true;
    }

    private void OnCanvasBackgroundMouseDown(object sender, MouseButtonEventArgs e)
    {
        _canvasMarqueeAdd = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
        if (!_canvasDragEnabled)
        {
            // Without 「拖动位置」 a background click only clears the selection; it never starts
            // a marquee drag, so an accidental press cannot select/move anything.
            if (!_canvasMarqueeAdd)
            {
                _canvasSelection.Clear();
                _canvasSelectedModuleId = null;
                InspectorTitle.Text = "选择一个节点";
                InspectorBody.Children.Clear();
                UpdateSelectionBreadcrumb(null);
                HighlightCanvasSelection();
            }
            StatusText.Text = "点击只选中；要拖动/框选请先按下「拖动位置」";
            e.Handled = true;
            return;
        }
        if (!_canvasMarqueeAdd)
        {
            _canvasSelection.Clear();
            _canvasSelectedModuleId = null;
            InspectorTitle.Text = "选择一个节点";
            InspectorBody.Children.Clear();
            UpdateSelectionBreadcrumb(null);
            HighlightCanvasSelection();
        }
        _canvasMarqueeStart = e.GetPosition(CanvasHost);
        _canvasMarquee = new Rectangle
        {
            Stroke = new SolidColorBrush(Color.FromRgb(0xFF, 0xD1, 0x66)),
            StrokeThickness = 1,
            StrokeDashArray = new DoubleCollection { 4, 3 },
            Fill = new SolidColorBrush(Color.FromArgb(0x22, 0xFF, 0xD1, 0x66)),
            IsHitTestVisible = false,
        };
        Canvas.SetLeft(_canvasMarquee, _canvasMarqueeStart.X);
        Canvas.SetTop(_canvasMarquee, _canvasMarqueeStart.Y);
        CanvasHost.Children.Add(_canvasMarquee);
        Panel.SetZIndex(_canvasMarquee, 30);
        CanvasHost.CaptureMouse();
        e.Handled = true;
    }

    private void OnCanvasMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            EndCanvasInteraction();
            return;
        }
        var p = e.GetPosition(CanvasHost);
        if (_canvasDragModules.Count > 0)
        {
            if (!_canvasDragEnabled)
            {
                EndCanvasInteraction();
                return;
            }
            var dx = p.X - _canvasDragStartPoint.X;
            var dy = p.Y - _canvasDragStartPoint.Y;
            // Dead zone: a click (or a few pixels of jitter) must never nudge a module.
            if (!_canvasDragActive)
            {
                if (Math.Abs(dx) < 3 && Math.Abs(dy) < 3) return;
                _canvasDragActive = true;
            }
            foreach (var module in _canvasDragModules)
            {
                var start = _canvasDragStarts[module.Id];
                module.Offset.X = Math.Round(start.X + dx / _canvasPpd, 2);
                module.Offset.Y = Math.Round(start.Y + dy / _canvasPpd, 2);
                var startRect = _canvasDragStartRects[module.Id];
                MoveCanvasMarker(module, startRect.X + dx, startRect.Y + dy);
            }
            e.Handled = true;
            return;
        }
        if (_canvasMarquee is not null)
        {
            var x = Math.Min(_canvasMarqueeStart.X, p.X);
            var y = Math.Min(_canvasMarqueeStart.Y, p.Y);
            _canvasMarquee.Width = Math.Abs(p.X - _canvasMarqueeStart.X);
            _canvasMarquee.Height = Math.Abs(p.Y - _canvasMarqueeStart.Y);
            Canvas.SetLeft(_canvasMarquee, x);
            Canvas.SetTop(_canvasMarquee, y);
            e.Handled = true;
        }
    }

    private void MoveCanvasMarker(HudModuleDef module, double x, double y)
    {
        if (_canvasMarkers.TryGetValue(module.Id, out var marker))
        {
            Canvas.SetLeft(marker, x);
            Canvas.SetTop(marker, y);
        }
        _canvasMarkerRects[module.Id] = new Rect(x, y,
            _canvasMarkerRects.TryGetValue(module.Id, out var r) ? r.Width : 150,
            _canvasMarkerRects.TryGetValue(module.Id, out var rh) ? rh.Height : 48);
        if (_canvasBoxes.TryGetValue(module.Id, out var box))
        {
            box.X = x;
            box.Y = y;
        }
    }

    private void OnCanvasMouseUp(object sender, MouseEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Released)
            EndCanvasInteraction();
    }

    private void EndCanvasInteraction()
    {
        if (_canvasDragModules.Count > 0)
        {
            var modules = _canvasDragModules.ToList();
            var moved = _canvasDragActive && modules.Any(m =>
                Math.Abs(m.Offset.X - _canvasDragStarts[m.Id].X) > 0.001
                || Math.Abs(m.Offset.Y - _canvasDragStarts[m.Id].Y) > 0.001);
            _canvasDragModules.Clear();
            _canvasDragStarts.Clear();
            _canvasDragStartRects.Clear();
            _canvasDragActive = false;
            CanvasHost.ReleaseMouseCapture();
            // A plain selection click ends here: no canvas rebuild / re-selection, so the
            // markers cannot jump on mouse-up. Only a real move refreshes and marks dirty.
            if (!moved) return;
            RefreshCanvas();
            if (_canvasSelectedModuleId is not null
                && _set.Layout.Modules.TryGetValue(_canvasSelectedModuleId, out var last))
                SelectCanvasModuleInInspector(last, preserveSelection: _canvasSelection.Count > 1);
            MarkDirty();
            var one = modules.Count == 1 ? modules[0] : null;
            StatusText.Text = one is not null
                ? $"已移动模块：{ModuleName(one.Id)} ({one.Offset.X:0.##}, {one.Offset.Y:0.##})°"
                : $"已移动 {modules.Count} 个模块";
            return;
        }
        if (_canvasMarquee is not null)
        {
            var rect = new Rect(
                Canvas.GetLeft(_canvasMarquee), Canvas.GetTop(_canvasMarquee),
                _canvasMarquee.Width, _canvasMarquee.Height);
            CanvasHost.Children.Remove(_canvasMarquee);
            _canvasMarquee = null;
            CanvasHost.ReleaseMouseCapture();
            if (!_canvasMarqueeAdd) _canvasSelection.Clear();
            foreach (var (id, markerRect) in _canvasMarkerRects)
                if (rect.IntersectsWith(markerRect)) _canvasSelection.Add(id);
            _canvasSelectedModuleId = _canvasSelection.LastOrDefault();
            HighlightCanvasSelection();
            var last = SelectedCanvasModules().LastOrDefault();
            if (last is not null) SelectCanvasModuleInInspector(last, preserveSelection: _canvasSelection.Count > 1);
            StatusText.Text = _canvasSelection.Count == 0
                ? "框选：未选中模块"
                : $"框选：已选中 {_canvasSelection.Count} 个模块";
        }
    }

    private void SelectCanvasModuleInInspector(HudModuleDef module, bool preserveSelection = false)
    {
        var keep = preserveSelection ? _canvasSelection.ToList() : null;
        _canvasSelectedModuleId = module.Id;
        var item = SelectModule(module.Id);
        if (item is not null)
            OnTreeSelected(Tree, new RoutedPropertyChangedEventArgs<object>(item, item));
        if (keep is not null)
        {
            // OnTreeSelected narrows the canvas selection to the module; restore the rest.
            _canvasSelection.Clear();
            foreach (var id in keep) _canvasSelection.Add(id);
            _canvasSelection.Add(module.Id);
            _canvasSelectedModuleId = module.Id;
        }
        HighlightCanvasSelection();
    }

    private void OnCanvasAlign(object sender, RoutedEventArgs e)
    {
        var modules = SelectedCanvasModules();
        if (modules.Count == 0) return;
        var tag = (sender as FrameworkElement)?.Tag as string ?? "";
        var rects = modules.ToDictionary(m => m.Id, m => ModuleCanvasRect(m));
        var minLeft = rects.Values.Min(r => r.Left);
        var maxRight = rects.Values.Max(r => r.Right);
        var minTop = rects.Values.Min(r => r.Top);
        var maxBottom = rects.Values.Max(r => r.Bottom);
        foreach (var module in modules)
        {
            var r = rects[module.Id];
            double dx = 0, dy = 0;
            switch (tag)
            {
                case "left": dx = modules.Count == 1 ? 80 - r.Left : minLeft - r.Left; break;
                case "hcenter":
                    dx = modules.Count == 1 ? CanvasW / 2 - (r.Left + r.Width / 2)
                        : (minLeft + maxRight) / 2 - (r.Left + r.Width / 2);
                    break;
                case "right": dx = modules.Count == 1 ? CanvasW - 80 - r.Right : maxRight - r.Right; break;
                case "top": dy = modules.Count == 1 ? 70 - r.Top : minTop - r.Top; break;
                case "vcenter":
                    dy = modules.Count == 1 ? CanvasH / 2 - (r.Top + r.Height / 2)
                        : (minTop + maxBottom) / 2 - (r.Top + r.Height / 2);
                    break;
                case "bottom": dy = modules.Count == 1 ? CanvasH - 70 - r.Bottom : maxBottom - r.Bottom; break;
                default: return;
            }
            module.Offset.X = Math.Round(module.Offset.X + dx / _canvasPpd, 2);
            module.Offset.Y = Math.Round(module.Offset.Y + dy / _canvasPpd, 2);
            MoveCanvasMarker(module, r.X + dx, r.Y + dy);
        }
        RefreshCanvas();
        if (_canvasSelectedModuleId is not null
            && _set.Layout.Modules.TryGetValue(_canvasSelectedModuleId, out var last))
            SelectCanvasModuleInInspector(last);
        MarkDirty();
        StatusText.Text = $"已对齐 {modules.Count} 个模块：{tag}";
    }

    private void OnCanvasDuplicate(object sender, RoutedEventArgs e)
    {
        var modules = SelectedCanvasModules();
        if (modules.Count == 0) return;
        var created = new List<HudModuleDef>();
        foreach (var module in modules)
        {
            var baseId = module.Id + ".copy";
            var id = baseId;
            for (var n = 2; _set.Layout.Modules.ContainsKey(id); n++) id = baseId + n;
            var clone = JsonSerializer.Deserialize<HudModuleDef>(
                JsonSerializer.Serialize(module, HudCustomizationLoader.JsonOptions),
                HudCustomizationLoader.JsonOptions);
            if (clone is null) continue;
            clone.Id = id;
            clone.Order = module.Order + 1;
            clone.Offset = new HudOffset(module.Offset.X + 0.5, module.Offset.Y + 0.5);
            _set.Layout.Modules[id] = clone;
            created.Add(clone);
            if (_canvasBoxes.TryGetValue(module.Id, out var box))
                _canvasBoxes[id] = new CanvasBox { Id = id, X = box.X + 12, Y = box.Y + 12, W = box.W, H = box.H, Visible = box.Visible };
        }
        if (created.Count == 0) return;
        _canvasSelection.Clear();
        foreach (var clone in created) _canvasSelection.Add(clone.Id);
        _canvasSelectedModuleId = created[^1].Id;
        BuildTree();
        RefreshCanvas();
        SelectCanvasModuleInInspector(created[^1]);
        MarkDirty();
        StatusText.Text = $"已复制 {created.Count} 个模块";
    }

    private void OnCanvasToggleVisible(object sender, RoutedEventArgs e)
    {
        var modules = SelectedCanvasModules();
        if (modules.Count == 0) return;
        var enable = modules.Any(m => !m.Enabled);
        foreach (var module in modules)
        {
            module.Enabled = enable;
            if (_canvasBoxes.TryGetValue(module.Id, out var box)) box.Visible = enable;
        }
        BuildTree();
        RefreshCanvas();
        if (_canvasSelectedModuleId is not null
            && _set.Layout.Modules.TryGetValue(_canvasSelectedModuleId, out var last))
            SelectCanvasModuleInInspector(last);
        MarkDirty();
        StatusText.Text = $"{(enable ? "已显示" : "已隐藏")} {modules.Count} 个模块";
    }

    private void OnCanvasResetOffset(object sender, RoutedEventArgs e)
    {
        var modules = SelectedCanvasModules();
        if (modules.Count == 0) return;
        foreach (var module in modules)
        {
            if (_canvasBoxes.TryGetValue(module.Id, out var box))
            {
                box.X -= module.Offset.X * _canvasPpd;
                box.Y -= module.Offset.Y * _canvasPpd;
            }
            module.Offset = new HudOffset();
        }
        RefreshCanvas();
        if (_canvasSelectedModuleId is not null
            && _set.Layout.Modules.TryGetValue(_canvasSelectedModuleId, out var last))
            SelectCanvasModuleInInspector(last);
        MarkDirty();
        StatusText.Text = $"已重置 {modules.Count} 个模块的偏移";
    }

    private void OnCanvasGroupChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_canvasLoading || SelectedCanvasModules() is not { Count: > 0 } modules) return;
        if (CanvasGroupCombo.SelectedItem is not string group) return;
        var changed = modules.Where(m => m.Group != group).ToList();
        if (changed.Count == 0) return;
        foreach (var module in changed) module.Group = group;
        BuildTree();
        MarkDirty();
        _canvasBoxes.Clear();
        RefreshCanvasData(useUnsaved: true);
        if (_canvasSelectedModuleId is not null
            && _set.Layout.Modules.TryGetValue(_canvasSelectedModuleId, out var last))
            SelectCanvasModuleInInspector(last);
        StatusText.Text = $"已移动 {changed.Count} 个模块到分组：{group}";
    }
}
