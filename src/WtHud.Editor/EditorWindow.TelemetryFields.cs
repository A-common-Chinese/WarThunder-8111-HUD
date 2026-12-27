// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using WtHud.Customization;

namespace WtHud.UI.EditorWpf;

/// <summary>
/// Workbench telemetry-field browser.  The main variable list is grouped and searchable and
/// shows only variable names; raw 8111 output names, units, groups and descriptions live in a
/// separate non-modal reference window which can be opened from an item's info button or the
/// "字段对照表" toolbar button.
/// </summary>
public sealed partial class EditorWindow
{
    private TextBox? _telemetrySearchBox;
    private ComboBox? _telemetryGroupBox;
    private ComboBox? _telemetrySourceBox;
    private TreeView? _telemetryTree;
    private TextBlock? _telemetryStatus;

    private Window? _fieldRefWindow;
    private TextBox? _fieldRefSearch;
    private ComboBox? _fieldRefSource;
    private ComboBox? _fieldRefGroup;
    private DataGrid? _fieldRefGrid;
    private TextBlock? _fieldRefStatus;
    private ObservableCollection<FieldRefRow>? _fieldRefRows;

    private sealed class FieldRefRow
    {
        public string Name { get; init; } = "";
        public string Raw { get; init; } = "";
        public string Unit { get; init; } = "";
        public string GroupLabel { get; init; } = "";
        public string Description { get; init; } = "";
        public string Source { get; init; } = "";
        public string Group { get; init; } = "";
    }

    private void OnEngineFields(object sender, RoutedEventArgs e)
    {
        FieldsHost.Content ??= BuildTelemetryFieldsView();
        WorkspaceTabs.SelectedIndex = 7;
    }

    private void OnFieldReference(object sender, RoutedEventArgs e) => OpenFieldReference(null, null);

    private static string FieldSource(HudFieldInfo f)
    {
        if (f.Raw.StartsWith("/state", StringComparison.Ordinal)) return "state";
        if (f.Raw.StartsWith("/indicators", StringComparison.Ordinal)) return "indicators";
        return "derived";
    }

    private static bool FieldMatches(HudFieldInfo f, string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return true;
        return f.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
               || f.Label.Contains(query, StringComparison.OrdinalIgnoreCase)
               || f.Raw.Contains(query, StringComparison.OrdinalIgnoreCase)
               || f.Unit.Contains(query, StringComparison.OrdinalIgnoreCase)
               || f.Description.Contains(query, StringComparison.OrdinalIgnoreCase)
               || HudFieldCatalog.GroupLabel(f.Group).Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    private FrameworkElement BuildTelemetryFieldsView()
    {
        var root = new Grid { Margin = new Thickness(0) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var bar = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        Button MakeButton(string text, Action click, bool accent = false, string? tip = null)
        {
            var b = new Button
            {
                Content = text,
                Padding = new Thickness(10, 4, 10, 4),
                Margin = new Thickness(6, 0, 0, 0),
                Background = accent ? EditorUi.Accent : EditorUi.Panel,
                Foreground = accent ? EditorUi.Background : EditorUi.Text,
                BorderBrush = EditorUi.Border,
                ToolTip = tip,
            };
            b.Click += (_, _) => click();
            return b;
        }
        buttons.Children.Add(MakeButton("字段对照表…", () => OpenFieldReference(null, null), accent: true,
            tip: "弹出对照表：变量名 ↔ 原始输出（/state M 等）↔ 单位，可搜索"));
        buttons.Children.Add(MakeButton("查所选字段", () => OpenFieldReferenceForSelection(),
            tip: "打开对照表并定位到当前选中的变量"));
        buttons.Children.Add(MakeButton("复制变量名", CopySelectedTelemetryField));
        DockPanel.SetDock(buttons, Dock.Right);
        bar.Children.Add(buttons);

        var filters = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        filters.Children.Add(new TextBlock
        {
            Text = "搜索", Foreground = EditorUi.Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0),
        });
        _telemetrySearchBox = new TextBox
        {
            Width = 230, Height = 26, Background = EditorUi.Input, Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border, VerticalContentAlignment = VerticalAlignment.Center,
            ToolTip = "搜索变量名 / 中文名 / 说明 / 原始字段 / 单位",
        };
        _telemetrySearchBox.TextChanged += (_, _) => RebuildTelemetryFieldTree();
        filters.Children.Add(_telemetrySearchBox);
        filters.Children.Add(new TextBlock
        {
            Text = "分组", Foreground = EditorUi.Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 4, 0),
        });
        _telemetryGroupBox = new ComboBox { Width = 150, Height = 26, Background = EditorUi.Input, Foreground = EditorUi.Text };
        _telemetryGroupBox.Items.Add(new PreviewOption("", "全部分组"));
        foreach (var g in HudFieldCatalog.Groups) _telemetryGroupBox.Items.Add(new PreviewOption(g.Key, g.Label));
        _telemetryGroupBox.SelectedIndex = 0;
        filters.Children.Add(_telemetryGroupBox);
        filters.Children.Add(new TextBlock
        {
            Text = "来源", Foreground = EditorUi.Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 4, 0),
        });
        _telemetrySourceBox = new ComboBox { Width = 128, Height = 26, Background = EditorUi.Input, Foreground = EditorUi.Text };
        _telemetrySourceBox.Items.Add(new PreviewOption("", "全部来源"));
        _telemetrySourceBox.Items.Add(new PreviewOption("state", "/state"));
        _telemetrySourceBox.Items.Add(new PreviewOption("indicators", "/indicators"));
        _telemetrySourceBox.Items.Add(new PreviewOption("derived", "派生 / 聚合"));
        _telemetrySourceBox.SelectedIndex = 0;
        filters.Children.Add(_telemetrySourceBox);
        bar.Children.Add(filters);
        root.Children.Add(bar);
        Grid.SetRow(bar, 0);

        _telemetryGroupBox.SelectionChanged += (_, _) => RebuildTelemetryFieldTree();
        _telemetrySourceBox.SelectionChanged += (_, _) => RebuildTelemetryFieldTree();

        var hint = new TextBlock
        {
            Foreground = EditorUi.Muted,
            FontSize = 12,
            Margin = new Thickness(0, 0, 0, 8),
            TextWrapping = TextWrapping.Wrap,
            Text = "主列表只显示变量名（按分组折叠、可搜索）。原始输出（/state M 等）和单位请点每项右侧的 ⓘ，或点“字段对照表…”。双击条目复制变量名。",
        };
        root.Children.Add(hint);
        Grid.SetRow(hint, 1);

        _telemetryTree = new TreeView
        {
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(4),
        };
        _telemetryTree.SelectedItemChanged += (_, args) =>
        {
            if ((args.NewValue as TreeViewItem)?.Tag is HudFieldInfo info && _telemetryStatus is not null)
                _telemetryStatus.Text = "已选：" + info.Name + "　（按“查所选字段”查看原始输出与单位）";
        };
        _telemetryTree.MouseDoubleClick += (_, _) =>
        {
            if ((_telemetryTree?.SelectedItem as TreeViewItem)?.Tag is HudFieldInfo info) CopyTelemetryFieldName(info.Name);
        };
        root.Children.Add(_telemetryTree);
        Grid.SetRow(_telemetryTree, 2);

        _telemetryStatus = new TextBlock
        {
            Foreground = EditorUi.Muted, FontSize = 12, Margin = new Thickness(0, 8, 0, 0),
        };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.Children.Add(_telemetryStatus);
        Grid.SetRow(_telemetryStatus, 3);

        RebuildTelemetryFieldTree();
        return root;
    }

    private string TelemetryFilterKey(ComboBox? box) => (box?.SelectedItem as PreviewOption)?.Key ?? "";

    private void RebuildTelemetryFieldTree()
    {
        if (_telemetryTree is null) return;
        var query = _telemetrySearchBox?.Text?.Trim() ?? "";
        var groupKey = TelemetryFilterKey(_telemetryGroupBox);
        var sourceKey = TelemetryFilterKey(_telemetrySourceBox);
        var matches = HudFieldCatalog.Fields.Where(f =>
            (groupKey.Length == 0 || f.Group == groupKey)
            && (sourceKey.Length == 0 || FieldSource(f) == sourceKey)
            && FieldMatches(f, query)).ToList();
        _telemetryTree.Items.Clear();
        foreach (var g in HudFieldCatalog.Groups)
        {
            var fields = matches.Where(f => f.Group == g.Key).OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase).ToList();
            if (fields.Count == 0) continue;
            var groupNode = new TreeViewItem
            {
                Header = g.Label + "  (" + fields.Count + ")",
                Foreground = EditorUi.Accent,
                FontWeight = FontWeights.SemiBold,
                IsExpanded = true,
            };
            foreach (var f in fields) groupNode.Items.Add(BuildTelemetryFieldNode(f));
            _telemetryTree.Items.Add(groupNode);
        }
        if (_telemetryStatus is not null)
            _telemetryStatus.Text = "显示 " + matches.Count + " / " + HudFieldCatalog.Fields.Count +
                                    " 个变量 · " + HudFieldCatalog.Groups.Count + " 个分组 · 双击复制变量名";
    }

    private TreeViewItem BuildTelemetryFieldNode(HudFieldInfo info)
    {
        var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 0, 1) };
        header.Children.Add(new TextBlock
        {
            Text = info.Name, Foreground = EditorUi.Text, VerticalAlignment = VerticalAlignment.Center,
        });
        var infoButton = new Button
        {
            Content = "ⓘ", Tag = info.Name, Padding = new Thickness(4, 0, 4, 0), Margin = new Thickness(6, 0, 0, 0),
            Background = Brushes.Transparent, Foreground = EditorUi.Muted, BorderThickness = new Thickness(0),
            FontSize = 12, Cursor = Cursors.Hand,
            ToolTip = "查看原始输出（" + info.Raw + "）与单位（" + info.Unit + "）",
        };
        infoButton.Click += (_, args) =>
        {
            args.Handled = true;
            OpenFieldReference(info.Name, info.Name);
        };
        header.Children.Add(infoButton);
        var node = new TreeViewItem { Header = header, Tag = info };
        var menu = new ContextMenu();
        var lookup = new MenuItem { Header = "查看原始字段 / 单位" };
        lookup.Click += (_, _) => OpenFieldReference(info.Name, info.Name);
        var copy = new MenuItem { Header = "复制变量名" };
        copy.Click += (_, _) => CopyTelemetryFieldName(info.Name);
        menu.Items.Add(lookup);
        menu.Items.Add(copy);
        node.ContextMenu = menu;
        return node;
    }

    private void CopySelectedTelemetryField()
    {
        if ((_telemetryTree?.SelectedItem as TreeViewItem)?.Tag is HudFieldInfo info) CopyTelemetryFieldName(info.Name);
        else if (_telemetryStatus is not null) _telemetryStatus.Text = "先在列表里选中一个变量。";
    }

    private void CopyTelemetryFieldName(string name)
    {
        try
        {
            Clipboard.SetText(name);
            if (_telemetryStatus is not null) _telemetryStatus.Text = "已复制变量名：" + name;
        }
        catch (Exception ex)
        {
            if (_telemetryStatus is not null) _telemetryStatus.Text = "复制失败：" + ex.Message;
        }
    }

    private void OpenFieldReferenceForSelection()
    {
        if ((_telemetryTree?.SelectedItem as TreeViewItem)?.Tag is HudFieldInfo info) OpenFieldReference(info.Name, info.Name);
        else OpenFieldReference(null, null);
    }

    private void OpenFieldReference(string? search, string? focusName)
    {
        if (_fieldRefWindow is { IsLoaded: true })
        {
            if (search is not null && _fieldRefSearch is not null) _fieldRefSearch.Text = search;
            ApplyFieldRefFilter(focusName);
            _fieldRefWindow.Activate();
            return;
        }

        var owner = Window.GetWindow(this) ?? this;
        var window = new Window
        {
            Owner = owner,
            Title = "字段对照表 · 变量名 ↔ 原始输出 ↔ 单位",
            Width = 1080,
            Height = 640,
            MinWidth = 820,
            MinHeight = 460,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
            Background = EditorUi.Background,
        };
        _fieldRefWindow = window;

        var root = new Grid { Margin = new Thickness(16) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var title = new TextBlock
        {
            Text = "字段对照表", Foreground = EditorUi.Text, FontSize = 18, FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 2),
        };
        root.Children.Add(title);
        Grid.SetRow(title, 0);

        var filters = new DockPanel { Margin = new Thickness(0, 10, 0, 10) };
        _fieldRefStatus = new TextBlock
        {
            Foreground = EditorUi.Muted, VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(10, 0, 0, 0),
        };
        DockPanel.SetDock(_fieldRefStatus, Dock.Right);
        filters.Children.Add(_fieldRefStatus);
        var searchPanel = new StackPanel { Orientation = Orientation.Horizontal };
        searchPanel.Children.Add(new TextBlock { Text = "搜索", Foreground = EditorUi.Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
        _fieldRefSearch = new TextBox
        {
            Width = 300, Height = 26, Background = EditorUi.Input, Foreground = EditorUi.Text, BorderBrush = EditorUi.Border,
            VerticalContentAlignment = VerticalAlignment.Center,
            ToolTip = "按变量名、原始输出（/state M）、单位或说明搜索",
        };
        _fieldRefSearch.Text = search ?? "";
        _fieldRefSearch.TextChanged += (_, _) => ApplyFieldRefFilter(null);
        searchPanel.Children.Add(_fieldRefSearch);
        searchPanel.Children.Add(new TextBlock { Text = "来源", Foreground = EditorUi.Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 4, 0) });
        _fieldRefSource = new ComboBox { Width = 118, Height = 26, Background = EditorUi.Input, Foreground = EditorUi.Text };
        _fieldRefSource.Items.Add(new PreviewOption("", "全部来源"));
        _fieldRefSource.Items.Add(new PreviewOption("state", "/state"));
        _fieldRefSource.Items.Add(new PreviewOption("indicators", "/indicators"));
        _fieldRefSource.Items.Add(new PreviewOption("derived", "派生 / 聚合"));
        _fieldRefSource.SelectedIndex = 0;
        searchPanel.Children.Add(_fieldRefSource);
        searchPanel.Children.Add(new TextBlock { Text = "分组", Foreground = EditorUi.Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 4, 0) });
        _fieldRefGroup = new ComboBox { Width = 140, Height = 26, Background = EditorUi.Input, Foreground = EditorUi.Text };
        _fieldRefGroup.Items.Add(new PreviewOption("", "全部分组"));
        foreach (var g in HudFieldCatalog.Groups) _fieldRefGroup.Items.Add(new PreviewOption(g.Key, g.Label));
        _fieldRefGroup.SelectedIndex = 0;
        searchPanel.Children.Add(_fieldRefGroup);
        filters.Children.Add(searchPanel);
        root.Children.Add(filters);
        Grid.SetRow(filters, 1);

        var rows = new ObservableCollection<FieldRefRow>(HudFieldCatalog.Fields.Select(ToFieldRefRow));
        _fieldRefRows = rows;
        var grid = new DataGrid
        {
            ItemsSource = rows,
            AutoGenerateColumns = false,
            IsReadOnly = true,
            CanUserAddRows = false,
            CanUserDeleteRows = false,
            SelectionMode = DataGridSelectionMode.Single,
            SelectionUnit = DataGridSelectionUnit.FullRow,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            RowBackground = EditorUi.Input,
            AlternatingRowBackground = EditorUi.Panel,
            BorderBrush = EditorUi.Border,
            HorizontalGridLinesBrush = EditorUi.Border,
            EnableRowVirtualization = true,
            CanUserSortColumns = true,
        };
        grid.Columns.Add(new DataGridTextColumn { Header = "变量名", Binding = new Binding(nameof(FieldRefRow.Name)), Width = new DataGridLength(190) });
        grid.Columns.Add(new DataGridTextColumn { Header = "原始输出", Binding = new Binding(nameof(FieldRefRow.Raw)), Width = new DataGridLength(260) });
        grid.Columns.Add(new DataGridTextColumn { Header = "单位", Binding = new Binding(nameof(FieldRefRow.Unit)), Width = new DataGridLength(110) });
        grid.Columns.Add(new DataGridTextColumn { Header = "分组", Binding = new Binding(nameof(FieldRefRow.GroupLabel)), Width = new DataGridLength(112) });
        grid.Columns.Add(new DataGridTextColumn { Header = "说明", Binding = new Binding(nameof(FieldRefRow.Description)), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        grid.MouseDoubleClick += (_, _) =>
        {
            if (grid.SelectedItem is FieldRefRow row) CopyFromFieldReference(row.Name);
        };
        _fieldRefGrid = grid;
        root.Children.Add(grid);
        Grid.SetRow(grid, 2);

        var footer = new TextBlock
        {
            Foreground = EditorUi.Muted, FontSize = 12, Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap,
            Text = "“原始输出”给出 8111 的端点与字段名；派生量写公式。“单位”为表达式返回值的规范单位，原始 0..1 指示量已换算为 %、m/s 空速已换算为 km/h（说明列注明）。缺失=机型不提供，运行时为 Missing。双击行复制变量名。",
        };
        root.Children.Add(footer);
        Grid.SetRow(footer, 3);
        window.Content = root;

        _fieldRefSource.SelectionChanged += (_, _) => ApplyFieldRefFilter(null);
        _fieldRefGroup.SelectionChanged += (_, _) => ApplyFieldRefFilter(null);

        window.Closed += (_, _) =>
        {
            _fieldRefWindow = null;
            _fieldRefSearch = null;
            _fieldRefSource = null;
            _fieldRefGroup = null;
            _fieldRefGrid = null;
            _fieldRefRows = null;
            _fieldRefStatus = null;
        };
        window.Show();
        ApplyFieldRefFilter(focusName);
    }

    private FieldRefRow ToFieldRefRow(HudFieldInfo f) => new()
    {
        Name = f.Name,
        Raw = f.Raw,
        Unit = f.Unit,
        Group = f.Group,
        GroupLabel = HudFieldCatalog.GroupLabel(f.Group),
        Description = f.Description,
        Source = FieldSource(f),
    };

    private void ApplyFieldRefFilter(string? focusName)
    {
        if (_fieldRefRows is null || _fieldRefGrid is null || _fieldRefStatus is null) return;
        var query = _fieldRefSearch?.Text?.Trim() ?? "";
        var source = TelemetryFilterKey(_fieldRefSource);
        var group = TelemetryFilterKey(_fieldRefGroup);
        var matches = HudFieldCatalog.Fields.Where(f =>
            (source.Length == 0 || FieldSource(f) == source)
            && (group.Length == 0 || f.Group == group)
            && FieldMatches(f, query)).ToList();
        _fieldRefRows.Clear();
        FieldRefRow? focus = null;
        foreach (var f in matches)
        {
            var row = ToFieldRefRow(f);
            _fieldRefRows.Add(row);
            if (focusName is not null && string.Equals(f.Name, focusName, StringComparison.OrdinalIgnoreCase))
                focus = row;
        }
        _fieldRefStatus.Text = "显示 " + matches.Count + " / " + HudFieldCatalog.Fields.Count + " 个字段";
        if (focus is not null)
        {
            _fieldRefGrid.SelectedItem = focus;
            _fieldRefGrid.ScrollIntoView(focus);
        }
        else if (focusName is not null && matches.Count > 0)
        {
            var first = _fieldRefRows[0];
            _fieldRefGrid.SelectedItem = first;
            _fieldRefGrid.ScrollIntoView(first);
        }
    }

    private void CopyFromFieldReference(string name)
    {
        try
        {
            Clipboard.SetText(name);
            if (_fieldRefStatus is not null) _fieldRefStatus.Text = "已复制变量名：" + name;
        }
        catch (Exception ex)
        {
            if (_fieldRefStatus is not null) _fieldRefStatus.Text = "复制失败：" + ex.Message;
        }
    }
}
