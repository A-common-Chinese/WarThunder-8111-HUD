// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3.0 or later.

using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WtHud.Bus;
using WtHud.Engine;
using WtHud.UI.Mfd;

namespace WtHud.UI.EditorWpf;

public sealed partial class EditorWindow
{
    private static string MfdShortId(HudPageDocument d) => MfdId.Short(d.Id) + "  [" + d.Id + "]";

    private void ExportMfdDocument(Window owner, HudPageDocument doc, Action<string> status)
    {
        var copy = HudPageDocument.FromJson(doc.ToJson()) ?? doc;
        var remarks = HudControlBus.LoadRemarks(WtHud.AppPaths.DataDirectory, persist: false);
        foreach (var c in copy.Controls)
            if (!string.IsNullOrWhiteSpace(c.Remark)) remarks[c.Id] = c.Remark!;
        foreach (var id in copy.Pages.SelectMany(p => p.Items).Select(i => i.ControlId).Where(i => !string.IsNullOrWhiteSpace(i)).Distinct())
            if (remarks.TryGetValue(id!, out var rm)) copy.Remarks[id!] = rm;
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "导出 MFD 文档（单一格式，按 ID 决定合并/替换）",
            Filter = "MFD 文档 (*.mfd.json)|*.mfd.json|所有文件|*.*",
            FileName = "mfd-" + MfdId.Short(copy.Id).Replace("…", "").Replace("-", "_") + ".mfd.json",
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            copy.SaveRaw(dlg.FileName);
            status($"已导出 MFD：{System.IO.Path.GetFileName(dlg.FileName)}，ID {MfdId.Short(copy.Id)}（{(MfdId.IsModified(copy.Id) || !MfdId.IsOfficialRoot(copy.Id) ? "带后缀＝修改版" : "官方根/纯增量")}）");
        }
        catch (Exception ex)
        {
            MessageBox.Show(owner, "导出失败：" + ex.Message, "MFD 导出", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private bool ImportMfdDocument(Window owner, HudPageDocument current, Action<string> status)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "导入 MFD 文档（按 ID 自动判定 合并 / 替换）",
            Filter = "MFD 文档 (*.json)|*.json|所有文件|*.*",
        };
        if (dlg.ShowDialog() != true) return false;
        HudPageDocument? incoming;
        try { incoming = HudPageDocument.Load(dlg.FileName); }
        catch (Exception ex) { MessageBox.Show(owner, "读取失败：" + ex.Message, "MFD 导入", MessageBoxButton.OK, MessageBoxImage.Error); return false; }
        if (incoming is null) { MessageBox.Show(owner, "无法解析该 MFD 文档。", "MFD 导入", MessageBoxButton.OK, MessageBoxImage.Warning); return false; }
        var errs = incoming.Validate();
        if (errs.Count > 0)
        {
            MessageBox.Show(owner, "导入文件校验失败：\n" + string.Join("\n", errs.Take(8)), "MFD 导入", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        var plan = MfdDocumentService.Analyze(current, incoming);
        Dictionary<string, bool>? choices = null;
        if (!plan.CanMerge)
        {
            var m = MessageBox.Show(owner,
                $"导入 ID：{MfdId.Short(incoming.Id)}\n当前 ID：{MfdId.Short(current.Id)}\n\n{plan.Summary}\n\n将整体替换当前 MFD（先自动备份到 backup-mfd-*）。继续？",
                "MFD 导入 · 只能替换", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (m != MessageBoxResult.Yes) return false;
        }
        else if (plan.Conflicts.Count > 0)
        {
            choices = AskMfdConflicts(owner, plan);
            if (choices is null) return false;
        }
        var result = MfdDocumentService.Import(WtHud.AppPaths.DataDirectory, incoming, choices);
        if (!result.Ok)
        {
            MessageBox.Show(owner, result.Message, "MFD 导入", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        status(result.Message);
        MessageBox.Show(owner, result.Message, "MFD 导入", MessageBoxButton.OK, MessageBoxImage.Information);
        return true;
    }

    private static Dictionary<string, bool>? AskMfdConflicts(Window owner, MfdImportPlan plan)
    {
        var win = new Window
        {
            Title = "MFD 合并冲突 — 每个冲突只能保留一种", Owner = owner, Width = 760, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = EditorUi.Background, Foreground = EditorUi.Text,
        };
        var root = new StackPanel { Margin = new Thickness(16) };
        root.Children.Add(new TextBlock
        {
            Text = $"检测到 {plan.Conflicts.Count} 个开关/绑定冲突。每个冲突只能保留一方；未选中的开关项不会进入合并结果。" +
                   "\n同一控件 ID 定义完全相同会自动去重；取消则不做任何修改。",
            TextWrapping = TextWrapping.Wrap, Foreground = EditorUi.Muted, Margin = new Thickness(0, 0, 0, 10),
        });
        var picks = new Dictionary<string, string>();
        var rows = new List<(string Key, RadioButton Current, RadioButton Incoming)>();
        foreach (var c in plan.Conflicts)
        {
            var box = new Border { BorderBrush = EditorUi.Border, BorderThickness = new Thickness(1), Padding = new Thickness(8), Margin = new Thickness(0, 0, 0, 6) };
            var p = new StackPanel();
            p.Children.Add(new TextBlock { Text = $"[{(c.Kind == "control" ? "控制键" : "开关项")}] {c.Label}  ({c.Id}) — {c.Reason}", FontWeight = FontWeights.SemiBold });
            var rbA = new RadioButton { Content = "保留当前：" + c.Current, GroupName = c.Key, IsChecked = true, Margin = new Thickness(0, 4, 0, 0), Foreground = EditorUi.Text };
            var rbB = new RadioButton { Content = "采用导入：" + c.Incoming, GroupName = c.Key, Margin = new Thickness(0, 2, 0, 0), Foreground = EditorUi.Text };
            p.Children.Add(rbA); p.Children.Add(rbB);
            box.Child = p; root.Children.Add(box);
            rows.Add((c.Key, rbA, rbB));
        }
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        var cancel = new Button { Content = "取消", Padding = new Thickness(14, 5, 14, 5), Margin = new Thickness(0, 0, 8, 0) };
        cancel.Click += (_, _) => win.DialogResult = false;
        var ok = new Button { Content = "按选择合并", Padding = new Thickness(14, 5, 14, 5), Background = EditorUi.Accent, Foreground = EditorUi.Background };
        ok.Click += (_, _) => win.DialogResult = true;
        buttons.Children.Add(cancel); buttons.Children.Add(ok);
        root.Children.Add(buttons);
        win.Content = root;
        if (win.ShowDialog() != true) return null;
        var result = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (var (key, rbA, rbB) in rows) result[key] = rbB.IsChecked == true && rbA.IsChecked != true;
        return result;
    }

    private void EditBusRemarks(Window owner, HudPageDocument doc, Action<string> status)
    {
        var dir = WtHud.AppPaths.DataDirectory;
        var bus = HudControlBus.LoadOrCreate(dir);
        var map = HudControlBus.LoadRemarks(dir, persist: false);
        foreach (var c in doc.Controls) if (!string.IsNullOrWhiteSpace(c.Remark)) map[c.Id] = c.Remark!;
        var ids = doc.Controls.Select(c => c.Id)
            .Concat(doc.Pages.SelectMany(p => p.Items).Select(i => i.ControlId).Where(i => !string.IsNullOrWhiteSpace(i)).Select(i => i!))
            .Concat(new[] { "show_fpm", "show_pitch_ladder", "show_horizon", "hud_master" })
            .Distinct(StringComparer.Ordinal).ToList();
        var win = new Window
        {
            Title = "控件备注（hud-bus-remarks.json · 全局）", Owner = owner, Width = 620, Height = 560,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = EditorUi.Background, Foreground = EditorUi.Text,
        };
        var root = new DockPanel { Margin = new Thickness(14) };
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var panel = new StackPanel();
        var boxes = new Dictionary<string, TextBox>(StringComparer.Ordinal);
        foreach (var id in ids)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 5) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var lbl = new TextBlock { Text = id, VerticalAlignment = VerticalAlignment.Center, Foreground = EditorUi.Muted };
            var tb = new TextBox { Text = map.TryGetValue(id, out var r) ? r : "", Background = EditorUi.Input, Foreground = EditorUi.Text, BorderBrush = EditorUi.Border, Margin = new Thickness(6, 0, 0, 0) };
            Grid.SetColumn(tb, 1); row.Children.Add(lbl); row.Children.Add(tb); panel.Children.Add(row); boxes[id] = tb;
        }
        scroll.Content = panel;
        var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        var cancel = new Button { Content = "取消", Padding = new Thickness(14, 5, 14, 5), Margin = new Thickness(0, 0, 8, 0) };
        cancel.Click += (_, _) => win.DialogResult = false;
        var ok = new Button { Content = "保存备注", Padding = new Thickness(14, 5, 14, 5), Background = EditorUi.Accent, Foreground = EditorUi.Background };
        ok.Click += (_, _) => win.DialogResult = true;
        bar.Children.Add(cancel); bar.Children.Add(ok); DockPanel.SetDock(bar, Dock.Bottom); root.Children.Add(bar); root.Children.Add(scroll); win.Content = root;
        if (win.ShowDialog() != true) return;
        foreach (var (id, tb) in boxes)
        {
            var v = tb.Text.Trim();
            if (v.Length == 0) map.Remove(id); else map[id] = v;
        }
        HudControlBus.SaveRemarks(map, dir);
        // also persist into busy control remarks for immediate display
        foreach (var (id, tb) in boxes)
            if (bus.Controls.TryGetValue(id, out var c)) c.Remark = string.IsNullOrWhiteSpace(tb.Text) ? null : tb.Text.Trim();
        HudControlBus.Save(bus, dir);
        status("已保存控件备注（hud-bus-remarks.json）");
    }

    private bool AddBusControlRow(Window owner, HudPageDocument doc, string pageId, Action<string> status)
    {
        var dir = WtHud.AppPaths.DataDirectory;
        var bus = HudControlBus.LoadOrCreate(dir);
        var page = doc.FindPage(pageId);
        if (page is null) { MessageBox.Show(owner, "先选择一个页面。", "新增总线开关", MessageBoxButton.OK, MessageBoxImage.Information); return false; }
        var ids = bus.Controls.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
        var win = new Window
        {
            Title = "新增总线开关", Owner = owner, Width = 540, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = EditorUi.Background, Foreground = EditorUi.Text,
        };
        var root = new StackPanel { Margin = new Thickness(16) };
        TextBox Fld(string t = "") => new() { Text = t, Background = EditorUi.Input, Foreground = EditorUi.Text, BorderBrush = EditorUi.Border, Margin = new Thickness(0, 0, 0, 8), Height = 28 };
        void Lab(string t) => root.Children.Add(new TextBlock { Text = t, Foreground = EditorUi.Muted, Margin = new Thickness(0, 0, 0, 3) });
        Lab("已有控件（选择后直接添加；不选则新建）");
        var existing = new ComboBox { ItemsSource = new[] { "（新建控件…）" }.Concat(ids).ToList(), SelectedIndex = 0, Background = EditorUi.Input, Foreground = EditorUi.Text, Margin = new Thickness(0, 0, 0, 8), Height = 28 };
        root.Children.Add(existing);
        Lab("控件 ID（扁平变量名，如 ffr_fuel_show；只允许字母数字下划线，禁止占用只读遥测字段）");
        var idBox = Fld(""); root.Children.Add(idBox);
        Lab("备注（全局 hud-bus-remarks.json）"); var remarkBox = Fld(""); root.Children.Add(remarkBox);
        Lab("类型"); var typeBox = new ComboBox { ItemsSource = new[] { "toggle", "number", "text", "enum" }, SelectedIndex = 0, Background = EditorUi.Input, Foreground = EditorUi.Text, Margin = new Thickness(0, 0, 0, 8), Height = 28 }; root.Children.Add(typeBox);
        Lab("默认值（toggle: true/false；number: 数值；text/enum: 文本）"); var valBox = Fld("true"); root.Children.Add(valBox);
        Lab("父级开关（可选，父关时该开关失效；子级不会改父级）"); var parentBox = new ComboBox { ItemsSource = new[] { "（无父级）" }.Concat(ids).ToList(), SelectedIndex = 0, Background = EditorUi.Input, Foreground = EditorUi.Text, Margin = new Thickness(0, 0, 0, 8), Height = 28 }; root.Children.Add(parentBox);
        var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { Content = "取消", Padding = new Thickness(14, 5, 14, 5), Margin = new Thickness(0, 0, 8, 0) }; cancel.Click += (_, _) => win.DialogResult = false;
        var ok = new Button { Content = "添加到页面", Padding = new Thickness(14, 5, 14, 5), Background = EditorUi.Accent, Foreground = EditorUi.Background }; ok.Click += (_, _) => win.DialogResult = true;
        bar.Children.Add(cancel); bar.Children.Add(ok); root.Children.Add(bar); win.Content = root;
        if (win.ShowDialog() != true) return false;
        var existingPick = existing.SelectedIndex > 0 ? existing.SelectedItem as string : null;
        var id = existingPick ?? idBox.Text.Trim();
        if (!HudControlBus.IsValidControlId(id))
        {
            MessageBox.Show(owner, "控件 ID 不合法（或与只读遥测字段冲突）。", "新增总线开关", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        var type = typeBox.SelectedItem as string ?? "toggle";
        JsonNode? defNode;
        var defText = valBox.Text.Trim();
        if (type == "toggle")
        {
            if (!bool.TryParse(defText, out var b)) { MessageBox.Show(owner, "toggle 默认值必须是 true/false。", "新增总线开关", MessageBoxButton.OK, MessageBoxImage.Warning); return false; }
            defNode = JsonValue.Create(b);
        }
        else if (type == "number")
        {
            if (!double.TryParse(defText, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var num)) { MessageBox.Show(owner, "number 默认值必须是数值。", "新增总线开关", MessageBoxButton.OK, MessageBoxImage.Warning); return false; }
            defNode = JsonValue.Create(num);
        }
        else defNode = JsonValue.Create(defText);
        var parent = parentBox.SelectedIndex > 0 ? parentBox.SelectedItem as string : null;
        var remark = string.IsNullOrWhiteSpace(remarkBox.Text) ? HudControlBus.RemarkFor(id, dir) : remarkBox.Text.Trim();
        if (existingPick is null)
        {
            var cdef = doc.Controls.FirstOrDefault(c => c.Id == id);
            if (cdef is null) { cdef = new HudMfdControlRecord { Id = id }; doc.Controls.Add(cdef); }
            cdef.Type = type; cdef.Default = defNode?.DeepClone(); cdef.Parent = parent; cdef.Scope = "project"; cdef.Remark = remark;
            if (!bus.Controls.ContainsKey(id))
                bus.Controls[id] = new HudControlDef { Id = id, Type = type, Value = defNode?.DeepClone(), Default = defNode?.DeepClone(), Parent = parent, Scope = "project", Source = "mfd", Remark = remark };
            HudControlBus.Save(bus, dir);
        }
        HudControlBus.MergeRemarks(new[] { new KeyValuePair<string, string>(id, remark) }, dir);
        var kind = type switch { "number" => "Number", "text" => "Text", "enum" => "Enum", _ => "Toggle" };
        var row = new HudPageItemRecord
        {
            Id = page.Id + ".bus." + id + "." + Guid.NewGuid().ToString("N")[..6],
            LabelKey = "row." + id, LabelText = remark, Kind = kind, ControlId = id,
            BindingKey = null, Step = 1, Min = -1e9, Max = 1e9,
        };
        page.Items.Add(row);
        status($"已添加总线开关 {id}（{remark}）到 {page.TitleText ?? page.Id}；保存后生效");
        return true;
    }

    private bool SelectBackupAndRestore(Window owner, Action<string> status)
    {
        var dir = WtHud.AppPaths.DataDirectory;
        var backups = MfdDocumentService.ListBackups(dir);
        if (backups.Count == 0) { MessageBox.Show(owner, "没有 backup-mfd-* 备份。", "MFD 备份", MessageBoxButton.OK, MessageBoxImage.Information); return false; }
        var win = new Window { Title = "恢复 MFD 备份", Owner = owner, Width = 560, Height = 360, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = EditorUi.Background, Foreground = EditorUi.Text };
        var root = new DockPanel { Margin = new Thickness(14) };
        var list = new ListBox { Background = EditorUi.Input, Foreground = EditorUi.Text, BorderBrush = EditorUi.Border };
        foreach (var b in backups) list.Items.Add(System.IO.Path.GetFileName(b));
        list.SelectedIndex = 0;
        var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        var cancel = new Button { Content = "取消", Padding = new Thickness(14, 5, 14, 5), Margin = new Thickness(0, 0, 8, 0) }; cancel.Click += (_, _) => win.DialogResult = false;
        var ok = new Button { Content = "恢复此备份", Padding = new Thickness(14, 5, 14, 5), Background = EditorUi.Accent, Foreground = EditorUi.Background }; ok.Click += (_, _) => win.DialogResult = true;
        bar.Children.Add(cancel); bar.Children.Add(ok); DockPanel.SetDock(bar, Dock.Bottom); root.Children.Add(bar); root.Children.Add(list); win.Content = root;
        if (win.ShowDialog() != true || list.SelectedIndex < 0) return false;
        var res = MfdDocumentService.RestoreBackup(dir, backups[list.SelectedIndex]);
        if (!res.Ok) { MessageBox.Show(owner, res.Message, "恢复备份", MessageBoxButton.OK, MessageBoxImage.Warning); return false; }
        status(res.Message); return true;
    }
}
