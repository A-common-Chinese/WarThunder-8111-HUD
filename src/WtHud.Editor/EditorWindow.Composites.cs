// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;

namespace WtHud.UI.EditorWpf;

public sealed partial class EditorWindow
{
    private void ShowCompositeHub(Window owner, TreeView tree, TextBox details, List<HudUnit> units)
    {
        var dataDir = WtHud.AppPaths.DataDirectory;
        var window = new Window
        {
            Owner = owner, Title = "组合图元", Width = 680, Height = 640,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = EditorUi.Background,
        };
        var panel = new StackPanel { Margin = new Thickness(18) };
        panel.Children.Add(new TextBlock
        {
            Text = "组合图元 = 用基础图元拼出的可复用整体。实例保存为 Group + 展开的部件（运行时不需要定义文件）；" +
                   "用户定义存 hud-composites.json 并随 .wthudpkg 一起打包，官方定义内置在程序里。",
            TextWrapping = TextWrapping.Wrap, Foreground = EditorUi.Muted, FontSize = 12,
            Margin = new Thickness(0, 0, 0, 12),
        });

        var selected = (tree.SelectedItem as TreeViewItem)?.Tag as HudUnit;
        var selectedInfo = new TextBlock { Foreground = EditorUi.Text, Margin = new Thickness(0, 0, 0, 10) };
        var nestCheck = new CheckBox
        {
            Content = "插入为当前选中组合的子组合（嵌套）",
            Foreground = EditorUi.Text, Margin = new Thickness(0, 0, 0, 8),
            IsEnabled = false,
        };
        void UpdateSelectedInfo()
        {
            selected = (tree.SelectedItem as TreeViewItem)?.Tag as HudUnit;
            nestCheck.IsEnabled = selected is not null && HudCompositeStore.IsComposite(selected);
            if (!nestCheck.IsEnabled) nestCheck.IsChecked = false;
            if (selected is null) { selectedInfo.Text = "当前选中：未选中单元"; }
            else if (HudCompositeStore.IsComposite(selected))
                selectedInfo.Text = $"当前选中：{selected.Id}（组合：{selected.Data.GetValueOrDefault("compositeName")} · {selected.Children.Count} parts）";
            else selectedInfo.Text = $"当前选中：{selected.Id}（{selected.Role} / {selected.Primitive}）";
        }
        UpdateSelectedInfo();
        panel.Children.Add(selectedInfo);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
        var saveNew = new Button
        {
            Content = "保存选中为组合图元…", Padding = new Thickness(12, 5, 12, 5),
            Background = EditorUi.Accent, Foreground = EditorUi.Background,
            BorderBrush = EditorUi.Border, Margin = new Thickness(0, 0, 8, 0),
        };
        saveNew.Click += (_, _) =>
        {
            UpdateSelectedInfo();
            if (selected is null)
            {
                MessageBox.Show(window, "先在左侧选中一个单元或 Group。", "组合图元", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            window.Close();
            SaveSelectedAsComposite(owner, tree, details, units, selected);
        };
        var ungroup = new Button
        {
            Content = "取消组合（保留部件）", Padding = new Thickness(12, 5, 12, 5),
            Background = EditorUi.Panel, Foreground = EditorUi.Text, BorderBrush = EditorUi.Border,
        };
        ungroup.Click += (_, _) =>
        {
            UpdateSelectedInfo();
            if (selected is null || !HudCompositeStore.IsComposite(selected))
            {
                MessageBox.Show(window, "先选中一个组合图元实例。", "组合图元", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            foreach (var key in new[] { HudCompositeStore.IdKey, HudCompositeStore.VersionKey, HudCompositeStore.NameKey, HudCompositeStore.NamespaceKey })
                selected.Data.Remove(key);
            RebuildUnitTree(tree, units);
            SelectUnitNode(tree.Items, selected);
            details.Text = DescribeUnit(selected);
            UpdateSelectedInfo();
        };
        actions.Children.Add(saveNew);
        actions.Children.Add(ungroup);
        panel.Children.Add(actions);
        panel.Children.Add(nestCheck);

        panel.Children.Add(Label("组合图元库（官方 + 本机用户定义）"));
        var list = new ListBox
        {
            Height = 300, Background = EditorUi.Input, Foreground = EditorUi.Text, BorderBrush = EditorUi.Border,
            Margin = new Thickness(0, 0, 0, 8),
        };
        void ReloadList()
        {
            list.Items.Clear();
            foreach (var def in HudCompositeStore.All(dataDir))
            {
                var item = new ListBoxItem
                {
                    Tag = def, Foreground = EditorUi.Text, Background = EditorUi.Input,
                    Content = $"{def.Name}   [{(def.IsOfficial ? "官方" : "用户")}]   {def.Id}   · {(string.IsNullOrWhiteSpace(def.Generator) ? def.Parts.Count + " parts" : "生成器 " + def.Generator)} · v{def.Version}",
                    Padding = new Thickness(6, 5, 6, 5),
                };
                list.Items.Add(item);
            }
            if (list.Items.Count > 0) list.SelectedIndex = 0;
        }
        ReloadList();
        panel.Children.Add(list);

        var listInfo = new TextBlock { Foreground = EditorUi.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10), MinHeight = 40 };
        void UpdateListInfo()
        {
            if ((list.SelectedItem as ListBoxItem)?.Tag is HudCompositeDef d0)
                listInfo.Text = $"{d0.Id} · v{d0.Version} · {(string.IsNullOrWhiteSpace(d0.Generator) ? d0.Parts.Count + " parts" : "生成器 " + d0.Generator)}" +
                                (string.IsNullOrWhiteSpace(d0.Description) ? "" : "\n" + d0.Description);
            else listInfo.Text = "";
        }
        list.SelectionChanged += (_, _) => UpdateListInfo();
        panel.Children.Add(listInfo);
        void SelectDef(string id)
        {
            for (var i = 0; i < list.Items.Count; i++)
                if (list.Items[i] is ListBoxItem it && it.Tag is HudCompositeDef d && string.Equals(d.Id, id, StringComparison.OrdinalIgnoreCase))
                { list.SelectedIndex = i; break; }
            UpdateListInfo();
        }
        var libraryActions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        var copyBtn = new Button { Content = "复制为我的组合…", Padding = new Thickness(10, 5, 10, 5), Background = EditorUi.Panel, Foreground = EditorUi.Text, BorderBrush = EditorUi.Border, Margin = new Thickness(0, 0, 8, 0), ToolTip = "复制选中的官方/用户组合为新的用户定义，可改参数与说明" };
        copyBtn.Click += (_, _) =>
        {
            if ((list.SelectedItem as ListBoxItem)?.Tag is not HudCompositeDef src) return;
            var file = HudCompositeStore.Load(dataDir);
            var newId = HudCompositeStore.NewUserId(src.Name + " copy");
            var clone = HudCompositeStore.CloneDefinition(src, newId, src.Name + " 副本", HudCompositeStore.NamespaceUser);
            HudCompositeStore.MaterializeGenerator(clone);
            file.Composites.RemoveAll(x => string.Equals(x.Id, newId, StringComparison.OrdinalIgnoreCase));
            file.Composites.Add(clone);
            HudCompositeStore.Save(dataDir, file);
            ReloadList();
            SelectDef(newId);
        };
        libraryActions.Children.Add(copyBtn);
        var renameBtn = new Button { Content = "重命名/编辑…", Padding = new Thickness(10, 5, 10, 5), Background = EditorUi.Panel, Foreground = EditorUi.Text, BorderBrush = EditorUi.Border, Margin = new Thickness(0, 0, 8, 0) };
        renameBtn.Click += (_, _) =>
        {
            if ((list.SelectedItem as ListBoxItem)?.Tag is not HudCompositeDef src) return;
            if (src.IsOfficial) { MessageBox.Show(window, "官方组合不可改名；请先“复制为我的组合…”。", "组合图元", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            var edited = EditUserCompositeDialog(window, src);
            if (edited is null) return;
            var file = HudCompositeStore.Load(dataDir);
            var idx = file.Composites.FindIndex(x => string.Equals(x.Id, src.Id, StringComparison.OrdinalIgnoreCase));
            if (idx < 0) return;
            var beforeName = file.Composites[idx].Name;
            var beforeVersion = file.Composites[idx].Version;
            file.Composites[idx] = edited;
            HudCompositeStore.Save(dataDir, file);
            // Keep instance metadata in sync (name/version only; id/params unchanged).
            WalkUnits(units, u =>
            {
                if (!string.Equals(HudCompositeStore.GetCompositeId(u), src.Id, StringComparison.OrdinalIgnoreCase)) return;
                u.Data[HudCompositeStore.NameKey] = HudValue.FromText(edited.Name);
                u.Data[HudCompositeStore.VersionKey] = HudValue.FromText(edited.Version);
            });
            RebuildUnitTree(tree, units);
            details.Text = "";
            ReloadList();
            SelectDef(edited.Id);
        };
        libraryActions.Children.Add(renameBtn);
        var deleteBtn = new Button { Content = "删除用户组合", Padding = new Thickness(10, 5, 10, 5), Background = EditorUi.Panel, Foreground = EditorUi.Text, BorderBrush = EditorUi.Border };
        deleteBtn.Click += (_, _) =>
        {
            if ((list.SelectedItem as ListBoxItem)?.Tag is not HudCompositeDef src) return;
            if (src.IsOfficial) { MessageBox.Show(window, "官方组合不可删除。", "组合图元", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            var answer = MessageBox.Show(window,
                $"删除用户组合定义“{src.Name}” ({src.Id})？\n\n已插入到画布/tree 的实例仍保留展开的部件与当前参数（不会丢失画面），但之后无法再从定义更新参数/part；官方定义不受影响。",
                "删除用户组合", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (answer != MessageBoxResult.Yes) return;
            var file = HudCompositeStore.Load(dataDir);
            file.Composites.RemoveAll(x => string.Equals(x.Id, src.Id, StringComparison.OrdinalIgnoreCase));
            HudCompositeStore.Save(dataDir, file);
            ReloadList();
            UpdateListInfo();
            details.Text = "";
        };
        libraryActions.Children.Add(deleteBtn);
        var migrateBtn = new Button
        {
            Content = "迁移旧自定义模块…", Padding = new Thickness(10, 5, 10, 5),
            Background = EditorUi.Panel, Foreground = EditorUi.Text, BorderBrush = EditorUi.Border,
            Margin = new Thickness(8, 0, 0, 0),
            ToolTip = "把旧 hud-modules 的 Custom 模块（经 legacy 适配器转换出的单元/子元素）保存为用户组合图元定义",
        };
        migrateBtn.Click += (_, _) =>
        {
            var catalog = HudCompositeStore.All(dataDir);
            var file = HudCompositeStore.Load(dataDir);
            var targets = new List<HudUnit>();
            WalkUnits(units, u =>
            {
                if (HudCompositeStore.IsComposite(u)) return;
                var kind = u.Data.TryGetValue("kind", out var kv) ? kv.AsText() : "";
                if (!string.Equals(kind, "Custom", StringComparison.OrdinalIgnoreCase)) return;
                targets.Add(u);
            });
            var migrated = 0;
            var failed = new List<string>();
            foreach (var u in targets)
            {
                var moduleId = u.Data.TryGetValue("moduleId", out var mv) && !string.IsNullOrWhiteSpace(mv.AsText()) ? mv.AsText() : u.Id;
                var source = u;
                if (u.Primitive != HudUnitPrimitive.Group && u.Children.Count > 0)
                {
                    source = new HudUnit
                    {
                        Id = u.Id, Source = u.Source, Role = u.Role, Primitive = HudUnitPrimitive.Group,
                        Placement = u.Placement, Data = new Dictionary<string, HudValue>(u.Data, StringComparer.OrdinalIgnoreCase),
                        Children = u.Children,
                    };
                }
                var id = HudCompositeStore.NewUserId("legacy-" + moduleId);
                var def = HudCompositeStore.CaptureDefinition(source, id, "旧自定义 · " + moduleId, "1.0", "",
                    "由旧 hud-modules Custom 模块迁移（经 legacy 适配器；多元素位置/样式为尽力还原，请在树里微调）",
                    HudCompositeStore.NamespaceUser, catalog);
                var errors = HudCompositeStore.Validate(new HudCompositeFile { Composites = { def } }, allowOfficial: false, catalog: catalog);
                if (errors.Count > 0) { failed.Add(moduleId + ": " + errors[0]); continue; }
                file.Composites.Add(def);
                HudCompositeStore.ApplyDefinition(def, u, catalog: catalog);
                migrated++;
            }
            if (migrated == 0)
            {
                MessageBox.Show(window,
                    "没有找到可迁移的旧自定义模块（可能已迁移，或当前布局里没有 Custom 模块）。" +
                    (failed.Count > 0 ? "\n\n失败：" + string.Join("；", failed.Take(3)) : ""),
                    "迁移旧自定义模块", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            HudCompositeStore.Save(dataDir, file);
            RebuildUnitTree(tree, units);
            details.Text = "";
            ReloadList();
            UpdateListInfo();
            MessageBox.Show(window,
                $"已迁移 {migrated} 个旧自定义模块为新的用户组合图元（id: user.legacy-*），并转为组合实例。" +
                "\n它们可继续逐 part 编辑；由于旧模块是经 legacy 适配器转换的，多元素位置/样式与旧渲染可能有差异，请在树/预览中检查。" +
                (failed.Count > 0 ? "\n跳过：" + string.Join("；", failed.Take(3)) : ""),
                "迁移旧自定义模块", MessageBoxButton.OK, MessageBoxImage.Information);
        };
        libraryActions.Children.Add(migrateBtn);
        panel.Children.Add(libraryActions);

        var bottom = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var insert = new Button
        {
            Content = "插入选中组合", Padding = new Thickness(14, 6, 14, 6),
            Background = EditorUi.Accent, Foreground = EditorUi.Background, BorderBrush = EditorUi.Border,
            Margin = new Thickness(0, 0, 8, 0),
        };
        insert.Click += (_, _) =>
        {
            if ((list.SelectedItem as ListBoxItem)?.Tag is not HudCompositeDef def) return;
            UpdateSelectedInfo();
            var baseName = def.Id.Replace("official.", "").Replace("user.", "").Split('.')[0];
            var id = "comp." + (string.IsNullOrWhiteSpace(baseName) ? "composite" : baseName) + "." + Guid.NewGuid().ToString("N")[..6];
            var catalog = HudCompositeStore.All(dataDir);
            var group = HudCompositeStore.CreateInstance(def, id,
                new HudUnitPlacement { Anchor = HudAnchor.Center }, "editor", null, catalog);
            if (nestCheck.IsChecked == true && selected is not null && HudCompositeStore.IsComposite(selected))
            {
                group.Placement = new HudUnitPlacement { Anchor = HudAnchor.Center, OffsetXDeg = 0, OffsetYDeg = 0, Scale = 1 };
                selected.Children.Add(group);
            }
            else units.Add(group);
            RebuildUnitTree(tree, units);
            SelectUnitNode(tree.Items, group);
            details.Text = DescribeUnit(group);
            window.Close();
        };
        var close = new Button
        {
            Content = "关闭", Padding = new Thickness(14, 6, 14, 6),
            Background = EditorUi.Panel, Foreground = EditorUi.Text, BorderBrush = EditorUi.Border,
        };
        close.Click += (_, _) => window.Close();
        bottom.Children.Add(insert);
        bottom.Children.Add(close);
        panel.Children.Add(bottom);

        window.Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = panel };
        window.ShowDialog();
    }

    private void SaveSelectedAsComposite(Window owner, TreeView tree, TextBox details, List<HudUnit> units, HudUnit selected)
    {
        var dataDir = WtHud.AppPaths.DataDirectory;
        var existingId = HudCompositeStore.GetCompositeId(selected);
        var existing = existingId is null ? null : HudCompositeStore.Find(dataDir, existingId);
        if (selected.Primitive == HudUnitPrimitive.Group && selected.Children.Count == 0)
        {
            MessageBox.Show(owner, "这个 Group 还没有子单元；先用“添加子单元”拼出组合内容。", "组合图元",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var isOfficialExisting = existing?.IsOfficial == true;
        var window = new Window
        {
            Owner = owner,
            Title = existing is null ? "保存为组合图元" : isOfficialExisting ? "另存官方组合为用户组合" : "更新组合定义",
            Width = 560, Height = 600, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = EditorUi.Background,
        };
        var panel = new StackPanel { Margin = new Thickness(18) };
        panel.Children.Add(new TextBlock
        {
            Text = existing is null
                ? "把选中的单元（或 Group 的子单元）保存为可复用的组合图元定义；当前选中会立即变为该组合图元的一个实例。"
                : isOfficialExisting
                    ? "官方组合不可覆盖。将按当前实例内容另存为一个用户组合，并把当前实例切换到新组合。"
                    : "用当前选中实例的内容更新这个用户组合的定义；所有同 id 实例会按新定义重新展开（实例级改动会被覆盖）。",
            TextWrapping = TextWrapping.Wrap, Foreground = EditorUi.Muted, FontSize = 12, Margin = new Thickness(0, 0, 0, 12),
        });
        var name = MetaField(existing?.Name ?? (selected.Primitive == HudUnitPrimitive.Group ? selected.Id : "新组合图元"));
        var version = MetaField(existing?.Version ?? "1.0");
        var author = MetaField(existing?.Author ?? "");
        var description = MetaField(existing?.Description ?? "");
        var paramsBox = MetaField(FormatParams(existing?.Params));
        paramsBox.AcceptsReturn = true;
        paramsBox.TextWrapping = TextWrapping.Wrap;
        paramsBox.Height = 72;
        paramsBox.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        paramsBox.VerticalAlignment = VerticalAlignment.Top;
        panel.Children.Add(Label("名称"));
        panel.Children.Add(name);
        panel.Children.Add(Label("版本"));
        panel.Children.Add(version);
        panel.Children.Add(Label("作者（可空）"));
        panel.Children.Add(author);
        panel.Children.Add(Label("说明（可空）"));
        panel.Children.Add(description);
        panel.Children.Add(Label("参数（每行 key=默认值；可空。部件 Data/Text 里用 {{key}} 引用；颜色参数用 data 的 color/fillColor 等）"));
        panel.Children.Add(paramsBox);
        var idInfo = new TextBlock
        {
            Text = existing is null ? "新 id 将自动生成为 user.<名称>.<随机>" : isOfficialExisting ? "将生成新的 user id（不改官方定义）" : "用户组合 id：" + existing.Id,
            Foreground = EditorUi.Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10),
        };
        panel.Children.Add(idInfo);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var save = new Button
        {
            Content = existing is null ? "保存并转换" : isOfficialExisting ? "另存为用户组合" : "更新定义",
            Padding = new Thickness(14, 6, 14, 6), Background = EditorUi.Accent, Foreground = EditorUi.Background,
            BorderBrush = EditorUi.Border, Margin = new Thickness(0, 0, 8, 0),
        };
        save.Click += (_, _) =>
        {
            var displayName = name.Text.Trim();
            if (displayName.Length == 0)
            {
                MessageBox.Show(window, "请填写组合图元名称。", "组合图元", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            try
            {
                var file = HudCompositeStore.Load(dataDir);
                var catalog = HudCompositeStore.All(dataDir);
                var id = existing is not null && !isOfficialExisting ? existing.Id : HudCompositeStore.NewUserId(displayName);
                var def = HudCompositeStore.CaptureDefinition(selected, id, displayName,
                    version.Text.Trim(), author.Text.Trim(), description.Text.Trim(), HudCompositeStore.NamespaceUser, catalog);
                def.Params = ParseParams(paramsBox.Text, existing?.Params);
                var candidate = new HudCompositeFile { Composites = { def } };
                var errors = HudCompositeStore.Validate(candidate, allowOfficial: false, catalog: catalog);
                if (errors.Count > 0)
                {
                    MessageBox.Show(window, string.Join(Environment.NewLine, errors), "组合图元校验失败",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                // Preserve per-instance part edits (overrides) on the OTHER instances before the
                // definition refresh resets their children; the selected instance's edits become
                // the new definition.
                var preservedOverrides = new Dictionary<HudUnit, string?>();
                if (existing is not null && !isOfficialExisting)
                {
                    WalkUnits(units, u =>
                    {
                        if (ReferenceEquals(u, selected)) return;
                        if (string.Equals(HudCompositeStore.GetCompositeId(u), id, StringComparison.OrdinalIgnoreCase))
                            preservedOverrides[u] = HudCompositeStore.CaptureOverrides(existing, u, catalog);
                    });
                }
                file.Composites.RemoveAll(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
                file.Composites.Add(def);
                HudCompositeStore.Save(dataDir, file);
                if (existing is not null && !isOfficialExisting)
                {
                    WalkUnits(units, u =>
                    {
                        if (!string.Equals(HudCompositeStore.GetCompositeId(u), id, StringComparison.OrdinalIgnoreCase)) return;
                        HudCompositeStore.ApplyDefinition(def, u, catalog: catalog);
                        if (!ReferenceEquals(u, selected) && preservedOverrides.TryGetValue(u, out var ov))
                            HudCompositeStore.ApplyOverrides(u, ov, catalog);
                    });
                }
                else
                {
                    HudCompositeStore.ApplyDefinition(def, selected, catalog: catalog);
                }
                RebuildUnitTree(tree, units);
                SelectUnitNode(tree.Items, selected);
                details.Text = DescribeUnit(selected);
                window.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(window, "保存组合图元失败：" + Environment.NewLine + ex.Message, "组合图元",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        };
        var cancel = new Button
        {
            Content = "取消", Padding = new Thickness(14, 6, 14, 6),
            Background = EditorUi.Panel, Foreground = EditorUi.Text, BorderBrush = EditorUi.Border,
        };
        cancel.Click += (_, _) => window.Close();
        buttons.Children.Add(save);
        buttons.Children.Add(cancel);
        panel.Children.Add(buttons);
        window.Content = panel;
        window.ShowDialog();
    }

    private static string FormatParams(IReadOnlyList<HudCompositeParam>? parameters) =>
        parameters is null ? "" : string.Join(Environment.NewLine, parameters.Select(p => p.Key + "=" + p.Default));

    private static HudCompositeDef? EditUserCompositeDialog(Window owner, HudCompositeDef src)
    {
        var window = new Window
        {
            Owner = owner, Title = "编辑用户组合 · " + src.Name, Width = 520, Height = 430,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = EditorUi.Background,
        };
        var panel = new StackPanel { Margin = new Thickness(18) };
        panel.Children.Add(new TextBlock
        {
            Text = "改名称/版本/作者/说明；id 与部件/参数内容不变（改 part 请插入实例后在树里编辑并“更新定义”）。当前打开的实例元数据会同步名称与版本。",
            Foreground = EditorUi.Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12),
        });
        var name = MetaField(src.Name);
        var version = MetaField(src.Version);
        var author = MetaField(src.Author);
        var description = MetaField(src.Description);
        panel.Children.Add(Label("名称"));
        panel.Children.Add(name);
        panel.Children.Add(Label("版本"));
        panel.Children.Add(version);
        panel.Children.Add(Label("作者（可空）"));
        panel.Children.Add(author);
        panel.Children.Add(Label("说明（可空）"));
        panel.Children.Add(description);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        HudCompositeDef? result = null;
        var save = new Button
        {
            Content = "保存", Padding = new Thickness(14, 6, 14, 6), Background = EditorUi.Accent,
            Foreground = EditorUi.Background, BorderBrush = EditorUi.Border, Margin = new Thickness(0, 0, 8, 0),
        };
        save.Click += (_, _) =>
        {
            var newName = name.Text.Trim();
            if (newName.Length == 0)
            {
                MessageBox.Show(window, "请填写组合图元名称。", "组合图元", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var copy = HudCompositeStore.CloneDefinition(src, src.Id, newName, src.Namespace);
            copy.Version = string.IsNullOrWhiteSpace(version.Text) ? src.Version : version.Text.Trim();
            copy.Author = author.Text.Trim();
            copy.Description = description.Text.Trim();
            result = copy;
            window.Close();
        };
        var cancel = new Button { Content = "取消", Padding = new Thickness(14, 6, 14, 6), Background = EditorUi.Panel, Foreground = EditorUi.Text, BorderBrush = EditorUi.Border };
        cancel.Click += (_, _) => window.Close();
        buttons.Children.Add(save);
        buttons.Children.Add(cancel);
        panel.Children.Add(buttons);
        window.Content = panel;
        window.ShowDialog();
        return result;
    }

    private static List<HudCompositeParam> ParseParams(string? text, IReadOnlyList<HudCompositeParam>? existing)
    {
        var result = new List<HudCompositeParam>();
        var old = (existing ?? Array.Empty<HudCompositeParam>())
            .GroupBy(p => p.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in (text ?? "").Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            var eq = line.IndexOf('=');
            var key = (eq >= 0 ? line[..eq] : line).Trim();
            var value = eq >= 0 ? line[(eq + 1)..].Trim() : "";
            if (key.Length == 0 || !seen.Add(key)) continue;
            old.TryGetValue(key, out var prev);
            result.Add(new HudCompositeParam
            {
                Key = key,
                Label = prev?.Label ?? key,
                Type = prev?.Type ?? "text",
                Description = prev?.Description ?? "",
                Default = value,
            });
        }
        return result;
    }

    private static void WalkUnits(IEnumerable<HudUnit> units, Action<HudUnit> visit)
    {
        foreach (var unit in units)
        {
            visit(unit);
            if (unit.Children.Count > 0) WalkUnits(unit.Children, visit);
        }
    }

    private void RebuildUnitTree(TreeView tree, List<HudUnit> units)
    {
        tree.Items.Clear();
        foreach (var unit in units) AddUnitNode(tree.Items, unit);
    }

    private static void SelectUnitNode(ItemCollection items, HudUnit target)
    {
        foreach (var raw in items)
        {
            if (raw is not TreeViewItem node) continue;
            if (ReferenceEquals(node.Tag, target))
            {
                node.IsExpanded = true;
                node.IsSelected = true;
                node.BringIntoView();
                return;
            }
            SelectUnitNode(node.Items, target);
        }
    }
}
