// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Windows;
using System.Windows.Controls;
using WtHud.Customization;
using WtHud.Engine;

namespace WtHud.UI.EditorWpf;

public sealed partial class EditorWindow
{
    // Working draft of the HUD unit tree. New/edited units live here until "安装为自定义功能"
    // writes hud-units.json (or "导出 JSON…" saves a copy), so they survive view rebuilds.
    private List<HudUnit>? _engineUnitsDraft;
    private HudLayoutFile? _engineUnitsLayout;
    private HashSet<string> _engineUnitsBaseIds = new(StringComparer.Ordinal);
    private string _engineUnitPackageName = "My HUD Units";
    private string _engineUnitPackageAuthor = "";
    private string _engineUnitPackageVersion = "1.0";
    private string _engineUnitPackageDescription = "";

    private void OnEngineUnits(object sender, RoutedEventArgs e)
    {
        EngineUnitsHost.Content = BuildEngineUnitsView();
        WorkspaceTabs.SelectedIndex = 3;
    }

    private FrameworkElement BuildEngineUnitsView()
    {
        var window = Window.GetWindow(this) ?? this;

        // The draft belongs to the layout it was adapted from: re-adapt when the layout is
        // reloaded/imported, otherwise keep unsaved new/edited units across view rebuilds.
        if (!ReferenceEquals(_engineUnitsLayout, _set.Layout))
        {
            _engineUnitsLayout = _set.Layout;
            _engineUnitsDraft = null;
            _engineUnitsBaseIds = HudLegacyModuleAdapter.AdaptAll(_set.Layout).Select(u => u.Id)
                .ToHashSet(StringComparer.Ordinal);
        }

        var tree = new TreeView
        {
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            Margin = new Thickness(12),
        };

        var units = _engineUnitsDraft ??= HudLegacyModuleAdapter.AdaptAll(_set.Layout).ToList();
        var packageName = _engineUnitPackageName;
        var packageAuthor = _engineUnitPackageAuthor;
        var packageVersion = _engineUnitPackageVersion;
        var packageDescription = _engineUnitPackageDescription;
        HudUnitDocument BuildDocument()
        {
            var document = HudUnitDocument.FromUnits(units);
            document.Name = packageName;
            document.Author = packageAuthor;
            document.Version = packageVersion;
            document.Description = packageDescription;
            return document;
        }
        foreach (var unit in units)
            AddUnitNode(tree.Items, unit);

        var details = new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            Background = EditorUi.Panel,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            Margin = new Thickness(0, 12, 12, 12),
            Padding = new Thickness(10),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        tree.SelectedItemChanged += (_, args) =>
        {
            if ((args.NewValue as TreeViewItem)?.Tag is not HudUnit unit) return;
            details.Text = DescribeUnit(unit);
        };

        var hint = new TextBlock
        {
            Text = "旧布局模块已转换为 HudUnit；新建/编辑先保存在编辑草稿中，点击“安装为自定义功能”后写入 hud-units.json。组合图元定义存 hud-composites.json 并随包分享。",
            Foreground = EditorUi.Muted,
            Margin = new Thickness(12, 12, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var composite = new Button
        {
            Content = "组合图元…",
            Padding = new Thickness(10, 4, 10, 4),
            Background = EditorUi.Panel,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(8, 12, 0, 0),
            ToolTip = "保存选中为组合图元、插入组合图元、取消组合",
        };
        composite.Click += (_, _) => ShowCompositeHub(window, tree, details, units);
        var addChild = new Button
        {
            Content = "添加子单元",
            Padding = new Thickness(10, 4, 10, 4),
            Background = EditorUi.Panel,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(8, 12, 0, 0),
        };
        addChild.Click += (_, _) =>
        {
            if ((tree.SelectedItem as TreeViewItem)?.Tag is not HudUnit parent) return;
            var child = new HudUnit
            {
                Id = parent.Id + ".child." + Guid.NewGuid().ToString("N")[..6],
                Source = "editor",
                Role = HudUnitRole.Decoration,
                Primitive = HudUnitPrimitive.Text,
                Text = "TEXT",
                Placement = new HudUnitPlacement { Anchor = HudAnchor.Center },
            };
            parent.Children.Add(child);
            AddUnitNode(((TreeViewItem)tree.SelectedItem).Items, child);
            ((TreeViewItem)tree.SelectedItem).IsExpanded = true;
            details.Text = DescribeUnit(child);
        };
        var mfdNav = new Button
        {
            Content = "MFD 自定义页面…",
            Padding = new Thickness(10, 4, 10, 4),
            Background = EditorUi.Panel,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(8, 12, 0, 0),
        };
        mfdNav.Click += (_, _) => OnMfdPages(this, new RoutedEventArgs());
        var hudUnitTimeline = new Button
        {
            Content = "HUD 单元动画时间轴…",
            Padding = new Thickness(10, 4, 10, 4),
            Background = EditorUi.Panel,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(8, 12, 0, 0),
            ToolTip = "编辑 hud-units.json 自定义 HUD 单元（含官方增量 Cross 等）的动画；主预览会加载它们",
        };
        hudUnitTimeline.Click += (_, _) => OpenHudUnitAnimationTimelinePicker();
        var create = new Button
        {
            Content = "新建单元",
            Padding = new Thickness(10, 4, 10, 4),
            Background = EditorUi.Panel,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(8, 12, 0, 0),
        };
        create.Click += (_, _) =>
        {
            var unit = new HudUnit
            {
                Id = "custom." + Guid.NewGuid().ToString("N")[..8],
                Source = "editor",
                Role = HudUnitRole.Decoration,
                Primitive = HudUnitPrimitive.Text,
                Text = "TEXT",
                Placement = new HudUnitPlacement { Anchor = HudAnchor.Center },
            };
            units.Add(unit);
            AddUnitNode(tree.Items, unit);
            details.Text = DescribeUnit(unit);
        };
        var remove = new Button
        {
            Content = "删除选中",
            Padding = new Thickness(10, 4, 10, 4),
            Background = EditorUi.Panel,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(8, 12, 0, 0),
        };
        remove.Click += (_, _) =>
        {
            if ((tree.SelectedItem as TreeViewItem)?.Tag is not HudUnit target) return;
            if (!RemoveUnit(units, target)) return;
            tree.Items.Clear();
            foreach (var unit in units) AddUnitNode(tree.Items, unit);
            details.Text = "";
        };
        var metadata = new Button
        {
            Content = "功能包信息…",
            Padding = new Thickness(10, 4, 10, 4),
            Background = EditorUi.Panel,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(8, 12, 0, 0),
        };
        metadata.Click += (_, _) =>
        {
            var dialog = new Window
            {
                Owner = window,
                Title = "功能包信息",
                Width = 480,
                Height = 380,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = EditorUi.Background,
            };
            var panel = new StackPanel { Margin = new Thickness(18) };
            var name = MetaField(packageName);
            var author = MetaField(packageAuthor);
            var version = MetaField(packageVersion);
            var description = MetaField(packageDescription);
            panel.Children.Add(Label("名称"));
            panel.Children.Add(name);
            panel.Children.Add(Label("作者"));
            panel.Children.Add(author);
            panel.Children.Add(Label("版本"));
            panel.Children.Add(version);
            panel.Children.Add(Label("说明"));
            panel.Children.Add(description);
            var save = new Button
            {
                Content = "确定",
                Padding = new Thickness(12, 5, 12, 5),
                HorizontalAlignment = HorizontalAlignment.Right,
                Background = EditorUi.Accent,
                Foreground = EditorUi.Background,
                BorderBrush = EditorUi.Border,
            };
            save.Click += (_, _) =>
            {
                _engineUnitPackageName = packageName = name.Text.Trim();
                _engineUnitPackageAuthor = packageAuthor = author.Text.Trim();
                _engineUnitPackageVersion = packageVersion = version.Text.Trim();
                _engineUnitPackageDescription = packageDescription = description.Text.Trim();
                dialog.Close();
            };
            panel.Children.Add(save);
            dialog.Content = panel;
            dialog.ShowDialog();
        };
        var install = new Button
        {
            Content = "安装为自定义功能",
            Padding = new Thickness(10, 4, 10, 4),
            Background = EditorUi.Panel,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(8, 12, 0, 0),
        };
        install.Click += (_, _) =>
        {
            var dataDir = WtHud.AppPaths.DataDirectory;
            // Only install units added beyond the layout: layout units are already rendered by the
            // layout; installing them too would draw duplicates on top of the project.
            var added = units.Where(u => !_engineUnitsBaseIds.Contains(u.Id)).ToList();
            if (added.Count == 0)
            {
                MessageBox.Show(window,
                    "当前没有新增单元可安装。\n\n布局里已有的单元请直接在布局/模块里修改；\n" +
                    "“新建单元”产生的单元才会写入 hud-units.json，避免与布局重复绘制。",
                    "自定义功能", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            var document = HudUnitDocument.FromUnits(added);
            document.Name = packageName;
            document.Author = packageAuthor;
            document.Version = packageVersion;
            document.Description = packageDescription;
            var validationErrors = document.Validate(
                HudVariableStore.Load(dataDir).ToVariables().Keys.ToList());
            if (validationErrors.Count > 0)
            {
                MessageBox.Show(window, string.Join(Environment.NewLine, validationErrors),
                    "自定义功能校验失败", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var unitPath = System.IO.Path.Combine(dataDir, "hud-units.json");
            try
            {
                System.IO.Directory.CreateDirectory(dataDir);
                document.Save(unitPath);
                var featureFile = HudFeatureFile.Load(dataDir);
                featureFile.Set("custom", true);
                featureFile.CustomUnitFile = "hud-units.json";
                featureFile.Save(dataDir);
            }
            catch (Exception ex)
            {
                MessageBox.Show(window, "安装失败：" + Environment.NewLine + ex.Message,
                    "自定义功能", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            MessageBox.Show(window,
                "已安装 " + added.Count + " 个新增单元到：" + Environment.NewLine + unitPath +
                Environment.NewLine + Environment.NewLine + "布局内已有单元不会重复写入；重新启动 WtHud 后生效。",
                "自定义功能", MessageBoxButton.OK, MessageBoxImage.Information);
        };
        var edit = new Button
        {
            Content = "编辑选中…",
            Padding = new Thickness(10, 4, 10, 4),
            Background = EditorUi.Panel,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(8, 12, 0, 0),
        };
        edit.Click += (_, _) => EditSelectedUnit(window, tree, details);
        var import = new Button
        {
            Content = "导入 JSON…",
            Padding = new Thickness(10, 4, 10, 4),
            Background = EditorUi.Panel,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(8, 12, 0, 0),
        };
        import.Click += (_, _) =>
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "HudUnit JSON (*.json)|*.json",
                Title = "导入 HudUnit 文档",
            };
            if (dialog.ShowDialog() != true) return;
            var document = HudUnitDocument.Load(dialog.FileName);
            if (document is null)
            {
                MessageBox.Show(window, "无法读取该 HudUnit 文档。", "导入 HudUnit",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            units.Clear();
            units.AddRange(document.ToUnits());
            tree.Items.Clear();
            foreach (var unit in units) AddUnitNode(tree.Items, unit);
            details.Text = "";
            MessageBox.Show(window, "已导入 " + units.Count + " 个单元。", "导入 HudUnit",
                MessageBoxButton.OK, MessageBoxImage.Information);
        };
        var export = new Button
        {
            Content = "导出 JSON…",
            Padding = new Thickness(10, 4, 10, 4),
            Background = EditorUi.Panel,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(8, 12, 12, 0),
        };
        export.Click += (_, _) =>
        {
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "HudUnit JSON (*.json)|*.json",
                FileName = "hud-units.json",
                Title = "导出 HudUnit 文档",
            };
            if (dialog.ShowDialog() != true) return;
            var document = BuildDocument();
            try
            {
                document.Save(dialog.FileName);
            }
            catch (Exception ex)
            {
                MessageBox.Show(window, "导出失败：" + Environment.NewLine + ex.Message,
                    "导出 HudUnit", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            MessageBox.Show(window, "已导出 " + document.Units.Count + " 个单元。", "导出 HudUnit",
                MessageBoxButton.OK, MessageBoxImage.Information);
        };
        // Two-row toolbar: wrapped hint above a wrapping button row. The old single DockPanel row
        // clipped most buttons (新建/删除/安装/编辑/导入/导出…) once the hint + 10 buttons exceeded
        // the available width. Buttons now use the window's workbench SecondaryButton/PrimaryButton
        // styles instead of local graphite colors, so they match the blueprint theme.
        var toolbar = new StackPanel { Margin = new Thickness(12, 12, 12, 0) };
        hint.TextWrapping = TextWrapping.Wrap;
        hint.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
        hint.Margin = new Thickness(0, 0, 0, 8);
        toolbar.Children.Add(hint);
        var btnRow = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var b in new[] { addChild, composite, edit, install, create, remove, import, export, metadata, mfdNav, hudUnitTimeline })
        {
            b.Margin = new Thickness(0, 0, 8, 6);
            b.HorizontalAlignment = HorizontalAlignment.Left;
            b.Padding = new Thickness(11, 6, 11, 6);
            b.ClearValue(Control.BackgroundProperty);
            b.ClearValue(Control.ForegroundProperty);
            b.ClearValue(Control.BorderBrushProperty);
            btnRow.Children.Add(b);
        }
        install.Style = (Style)FindResource("PrimaryButton");
        install.Padding = new Thickness(13, 6, 13, 6);
        toolbar.Children.Add(btnRow);
        var split = new Grid { Margin = new Thickness(12) };
        split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(tree, 0);
        Grid.SetColumn(details, 1);
        tree.Margin = new Thickness(0);
        split.Children.Add(tree);
        split.Children.Add(details);

        var root = new DockPanel();
        DockPanel.SetDock(toolbar, Dock.Top);
        root.Children.Add(toolbar);
        root.Children.Add(split);
        return root;
    }

    private static TextBox MetaField(string value) => new()
    {
        Text = value,
        Background = EditorUi.Input,
        Foreground = EditorUi.Text,
        Margin = new Thickness(0, 0, 0, 8),
    };

    private static bool RemoveUnit(List<HudUnit> units, HudUnit target)
    {
        if (units.Remove(target)) return true;
        foreach (var unit in units)
            if (RemoveUnit(unit.Children, target)) return true;
        return false;
    }

    private static void AddUnitNode(ItemCollection items, HudUnit unit)
    {
        var node = new TreeViewItem
        {
            Header = HudCompositeStore.IsComposite(unit)
                ? $"{unit.Id}   [组合 · {unit.Data.GetValueOrDefault("compositeName")} / {unit.Role}]"
                : $"{unit.Id}   [{unit.Role} / {unit.Primitive}]",
            IsExpanded = true,
            Tag = unit,
        };
        foreach (var child in unit.Children) AddUnitNode(node.Items, child);
        items.Add(node);
    }
}
