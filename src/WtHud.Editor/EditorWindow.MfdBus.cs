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
        var remarkHint = new TextBlock
        {
            Text = "备注 = 总线变量的全局显示名/说明：保存后会同步到仍在使用旧默认名的 MFD 行；已单独填写 LabelText 的行保留页面覆盖，不随备注变化。",
            Foreground = EditorUi.Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8),
        };
        bar.Children.Add(cancel); bar.Children.Add(ok);
        DockPanel.SetDock(remarkHint, Dock.Top);
        DockPanel.SetDock(bar, Dock.Bottom);
        root.Children.Add(remarkHint);
        root.Children.Add(bar);
        root.Children.Add(scroll);
        win.Content = root;
        if (win.ShowDialog() != true) return;
        // Snapshot the pre-edit remarks so generated/official MFD row labels that still carry the
        // old default can follow the new remark; custom per-row labels remain untouched.
        var oldBusRemarks = boxes.Keys.ToDictionary(id => id,
            id => bus.Controls.TryGetValue(id, out var oldBus) ? oldBus.Remark : null, StringComparer.Ordinal);
        var oldMapRemarks = boxes.Keys.ToDictionary(id => id,
            id => map.TryGetValue(id, out var oldMap) ? oldMap : null, StringComparer.Ordinal);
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
        var relabeled = 0;
        foreach (var (id, tb) in boxes)
        {
            var newRemark = tb.Text.Trim();
            if (newRemark.Length == 0) continue;
            relabeled += MfdDocumentService.SyncRemarkToPageLabels(doc, id,
                new[] { oldBusRemarks[id], oldMapRemarks[id] }, newRemark);
        }
        if (relabeled > 0)
        {
            try { doc.Save(MfdDocumentService.PathFor(dir)); }
            catch (Exception ex) { status("备注已保存，但 MFD 行标签同步失败：" + ex.Message); return; }
        }
        status("已保存控件备注（hud-bus-remarks.json）" + (relabeled > 0 ? $"；同步 {relabeled} 个 MFD 行标签" : ""));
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

    /// <summary>Editor dialog: pick rows from the official MFD tree and order them on the quick page.
    /// Saved locally to hud-quick.json; the quick page is a reference view, values stay in the source row.</summary>
    private void EditQuickPage(Window owner, HudPageDocument doc, Action<string> status)
    {
        var dir = WtHud.AppPaths.DataDirectory;
        MfdOfficialLayout.Restructure(doc);
        var quick = MfdQuickOptions.Load(dir);
        var picked = quick.Items.Select(i => i.Key).Where(k => !string.IsNullOrWhiteSpace(k)).ToList();
        var rows = new List<(string Key, string Label, string Group, string? View)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var top in doc.Pages.Where(p => string.IsNullOrEmpty(p.ParentTitleKey) && p.Id != MfdOfficialLayout.QuickId))
        {
            var topTitle = top.TitleText ?? top.TitleKey;
            foreach (var sub in doc.Pages.Where(p => p.ParentTitleKey == top.Id))
            {
                var subTitle = sub.TitleText ?? sub.TitleKey;
                foreach (var row in sub.Items)
                {
                    if (row.Kind is "Submenu" or "Action" || string.IsNullOrWhiteSpace(row.LabelKey)) continue;
                    if (!seen.Add(row.LabelKey)) continue;
                    var label = string.IsNullOrWhiteSpace(row.LabelText) ? row.LabelKey : row.LabelText!;
                    rows.Add((row.LabelKey, label, topTitle + " › " + subTitle, row.Views?.FirstOrDefault()));
                }
            }
        }
        var byKey = rows.ToDictionary(r => r.Key, r => r, StringComparer.Ordinal);
        var win = new Window
        {
            Title = "快捷页选项（hud-quick.json · 本机）", Owner = owner, Width = 980, Height = 660,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = EditorUi.Background, Foreground = EditorUi.Text,
        };
        var root = new Grid { Margin = new Thickness(14) };
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(360) });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var left = new DockPanel { Margin = new Thickness(0, 0, 12, 0) };
        var hint = new TextBlock
        {
            Text = "勾选要在「快捷页」显示的项；快捷页按右侧顺序展示，可直接切换开关、编辑数值或查看只读项。\n视图专属项在其他布局下会灰显（当前布局未使用）。",
            Foreground = EditorUi.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8),
        };
        DockPanel.SetDock(hint, Dock.Top); left.Children.Add(hint);
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var listPanel = new StackPanel();
        var boxes = new Dictionary<string, CheckBox>(StringComparer.Ordinal);
        var rightList = new ListBox { Background = EditorUi.Input, Foreground = EditorUi.Text, BorderBrush = EditorUi.Border, Height = 430 };
        void RefreshPicked()
        {
            var sel = rightList.SelectedIndex;
            rightList.Items.Clear();
            foreach (var k in picked)
            {
                if (!byKey.TryGetValue(k, out var r)) { rightList.Items.Add("（已失效）" + k); continue; }
                rightList.Items.Add(r.Label + "   — " + r.Group + (r.View is null ? "" : "  [" + r.View + " 专属]"));
            }
            if (sel >= 0 && sel < rightList.Items.Count) rightList.SelectedIndex = sel;
        }
        void SetPicked(string key, bool on)
        {
            picked.Remove(key);
            if (on) picked.Add(key);
            RefreshPicked();
        }
        string? lastGroup = null;
        foreach (var r in rows)
        {
            if (r.Group != lastGroup)
            {
                lastGroup = r.Group;
                listPanel.Children.Add(new TextBlock { Text = r.Group, Foreground = EditorUi.Accent, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 2) });
            }
            var cb = new CheckBox { Content = r.Label + (r.View is null ? "" : "  [" + r.View + " 专属]"), IsChecked = picked.Contains(r.Key), Foreground = EditorUi.Text, Margin = new Thickness(0, 2, 0, 2) };
            cb.Checked += (_, _) => SetPicked(r.Key, true);
            cb.Unchecked += (_, _) => SetPicked(r.Key, false);
            boxes[r.Key] = cb;
            listPanel.Children.Add(cb);
        }
        scroll.Content = listPanel; left.Children.Add(scroll); Grid.SetColumn(left, 0); root.Children.Add(left);
        var right = new StackPanel { Margin = new Thickness(8, 0, 0, 0) };
        right.Children.Add(new TextBlock { Text = "快捷页顺序（首屏第一行是快捷页）", Foreground = EditorUi.Muted, Margin = new Thickness(0, 0, 0, 4) });
        right.Children.Add(rightList);
        var orderBar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        Button Small(string t) => new() { Content = t, Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 6, 0), Background = EditorUi.Input, Foreground = EditorUi.Text, BorderBrush = EditorUi.Border };
        var up = Small("上移"); var down = Small("下移"); var remove = Small("移除");
        void Move(int delta)
        {
            var i = rightList.SelectedIndex;
            if (i < 0 || i >= picked.Count) return;
            var j = i + delta;
            if (j < 0 || j >= picked.Count) return;
            (picked[i], picked[j]) = (picked[j], picked[i]);
            RefreshPicked(); rightList.SelectedIndex = j;
        }
        up.Click += (_, _) => Move(-1); down.Click += (_, _) => Move(1);
        remove.Click += (_, _) =>
        {
            var i = rightList.SelectedIndex;
            if (i < 0 || i >= picked.Count) return;
            var key = picked[i];
            picked.RemoveAt(i);
            if (boxes.TryGetValue(key, out var cb)) cb.IsChecked = false;
            RefreshPicked();
        };
        orderBar.Children.Add(up); orderBar.Children.Add(down); orderBar.Children.Add(remove);
        right.Children.Add(orderBar);
        right.Children.Add(new TextBlock { Text = "保存位置：data\\hud-quick.json；不随官方风格/项目导出。", Foreground = EditorUi.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) });
        Grid.SetColumn(right, 1); root.Children.Add(right);
        var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        var cancel = new Button { Content = "取消", Padding = new Thickness(14, 5, 14, 5), Margin = new Thickness(0, 0, 8, 0) };
        cancel.Click += (_, _) => win.DialogResult = false;
        var ok = new Button { Content = "保存快捷页", Padding = new Thickness(14, 5, 14, 5), Background = EditorUi.Accent, Foreground = EditorUi.Background };
        ok.Click += (_, _) => win.DialogResult = true;
        bar.Children.Add(cancel); bar.Children.Add(ok);
        Grid.SetRow(bar, 1); Grid.SetColumnSpan(bar, 2); root.Children.Add(bar);
        win.Content = root;
        RefreshPicked();
        if (win.ShowDialog() != true) return;
        var file = new MfdQuickFile { Items = picked.Select(k => new MfdQuickEntry { Key = k, Label = byKey.TryGetValue(k, out var r) ? r.Label : null }).ToList() };
        MfdQuickOptions.Save(dir, file);
        status($"已保存快捷页：{file.Items.Count} 项（hud-quick.json · 本机）");
    }
}
