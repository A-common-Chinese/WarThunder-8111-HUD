// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WtHud.Engine;

namespace WtHud.UI.EditorWpf;

public sealed partial class EditorWindow
{
    private sealed class VariableRow
    {
        public string Name { get; set; } = "";
        public string Type { get; set; } = "number";
        public string Value { get; set; } = "0";
    }

    private void OnEngineVariables(object sender, RoutedEventArgs e)
    {
        VariablesHost.Content = BuildVariablesView();
        WorkspaceTabs.SelectedIndex = 5;
    }

    private FrameworkElement BuildVariablesView()
    {
        var dataDir = WtHud.AppPaths.DataDirectory;
        var store = HudVariableStore.Load(dataDir);
        var rows = new ObservableCollection<VariableRow>(
            store.Variables.Select(p => new VariableRow
            {
                Name = p.Key,
                Type = p.Value.Type,
                Value = p.Value.Value,
            }));
        var owner = Window.GetWindow(this) ?? this;

        var grid = new DataGrid
        {
            ItemsSource = rows,
            AutoGenerateColumns = false,
            CanUserAddRows = false,
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            RowBackground = EditorUi.Input,
            AlternatingRowBackground = EditorUi.Panel,
            BorderBrush = EditorUi.Border,
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
        };
        grid.Columns.Add(new DataGridTextColumn
        {
            Header = "Name",
            Binding = new System.Windows.Data.Binding(nameof(VariableRow.Name))
                { UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged },
            Width = new DataGridLength(1, DataGridLengthUnitType.Star),
        });
        grid.Columns.Add(new DataGridTextColumn
        {
            Header = "Type (number/bool/text/color)",
            Binding = new System.Windows.Data.Binding(nameof(VariableRow.Type))
                { UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged },
            Width = new DataGridLength(150),
        });
        grid.Columns.Add(new DataGridTextColumn
        {
            Header = "Value",
            Binding = new System.Windows.Data.Binding(nameof(VariableRow.Value))
                { UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged },
            Width = new DataGridLength(1, DataGridLengthUnitType.Star),
        });

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 0, 0, 8),
        };
        Button Btn(string text, bool accent = false) => new()
        {
            Content = text,
            Padding = new Thickness(10, 4, 10, 4),
            Background = accent ? EditorUi.Accent : EditorUi.Panel,
            Foreground = accent ? EditorUi.Background : EditorUi.Text,
            BorderBrush = EditorUi.Border,
            Margin = new Thickness(0, 0, 6, 0),
        };
        var add = Btn("添加变量");
        var remove = Btn("删除变量");
        var save = Btn("保存", accent: true);
        var status = new TextBlock
        {
            Foreground = EditorUi.Muted,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
        };
        buttons.Children.Add(add);
        buttons.Children.Add(remove);
        buttons.Children.Add(save);
        buttons.Children.Add(status);

        var usageTitle = new TextBlock
        {
            Text = "使用位置",
            Foreground = EditorUi.Accent,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 8),
            TextWrapping = TextWrapping.Wrap,
        };
        var usageList = new ListBox
        {
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var usageDetail = new TextBlock
        {
            Foreground = EditorUi.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var jump = new Button
        {
            Content = "跳转到使用位置",
            Padding = new Thickness(12, 5, 12, 5),
            Background = EditorUi.Panel,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            HorizontalAlignment = HorizontalAlignment.Left,
            IsEnabled = false,
        };
        var usagePanel = new DockPanel();
        DockPanel.SetDock(usageTitle, Dock.Top);
        DockPanel.SetDock(jump, Dock.Bottom);
        usagePanel.Children.Add(usageTitle);
        usagePanel.Children.Add(jump);
        usagePanel.Children.Add(usageList);

        List<VariableUsage> usageItems = new();
        void RefreshUsages()
        {
            var name = (grid.SelectedItem as VariableRow)?.Name.Trim() ?? "";
            _selectedVariable = name.Length == 0 ? null : name;
            usageItems = name.Length == 0 ? new List<VariableUsage>() : CollectVariableUsages(name);
            usageList.ItemsSource = usageItems.Select(u => $"{u.Source} · {u.Location}").ToList();
            usageTitle.Text = name.Length == 0
                ? "使用位置（选择一个变量）"
                : $"使用位置：{name}（{usageItems.Count}）";
            usageDetail.Text = name.Length == 0
                ? "在左侧选择变量，查看它在 MFD 页面、布局、HUD 单元与功能包中的引用。"
                : usageItems.Count == 0
                    ? "未在 MFD 页面 / 布局 / HUD 单元 / 功能包中找到引用。"
                    : "双击条目或点“跳转到使用位置”切换到对应面板。";
            jump.IsEnabled = usageItems.Count > 0;
            if (usageItems.Count > 0) usageList.SelectedIndex = 0;
        }
        void JumpSelected()
        {
            if (usageList.SelectedIndex < 0 || usageList.SelectedIndex >= usageItems.Count) return;
            NavigateToVariableUsage(usageItems[usageList.SelectedIndex]);
        }
        _variableUsageRefresh = RefreshUsages;

        grid.SelectionChanged += (_, _) => RefreshUsages();
        usageList.SelectionChanged += (_, _) =>
        {
            if (usageList.SelectedIndex >= 0 && usageList.SelectedIndex < usageItems.Count)
                usageDetail.Text = usageItems[usageList.SelectedIndex].Detail;
        };
        usageList.MouseDoubleClick += (_, _) => JumpSelected();
        jump.Click += (_, _) => JumpSelected();

        add.Click += (_, _) =>
        {
            var row = new VariableRow { Name = "myVar" + (rows.Count + 1), Type = "number", Value = "0" };
            rows.Add(row);
            grid.SelectedItem = row;
            RefreshUsages();
        };
        remove.Click += (_, _) =>
        {
            if (grid.SelectedItem is VariableRow row) rows.Remove(row);
            RefreshUsages();
        };
        save.Click += (_, _) =>
        {
            var next = new HudVariableStore();
            foreach (var row in rows)
            {
                var name = row.Name.Trim();
                if (name.Length == 0) continue;
                next.Variables[name] = new HudVariableRecord
                {
                    Type = row.Type.Trim().ToLowerInvariant(),
                    Value = row.Value,
                };
            }
            var errors = next.Validate();
            SetProblems(errors);
            if (errors.Count > 0)
            {
                status.Foreground = EditorUi.Warning;
                status.Text = "校验失败：" + errors.Count + " 项";
                return;
            }
            next.Save(dataDir);
            status.Foreground = EditorUi.Muted;
            status.Text = "已保存：" + Path.Combine(dataDir, HudVariableStore.FileName);
            RefreshUsages();
        };

        var left = new DockPanel();
        DockPanel.SetDock(buttons, Dock.Top);
        left.Children.Add(buttons);
        left.Children.Add(grid);

        var right = new Border
        {
            Background = EditorUi.Panel,
            BorderBrush = EditorUi.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10),
            Margin = new Thickness(12, 0, 0, 0),
            Child = usagePanel,
        };
        var root = new Grid();
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(320) });
        Grid.SetColumn(left, 0);
        Grid.SetColumn(right, 1);
        root.Children.Add(left);
        root.Children.Add(right);
        if (rows.Count > 0)
        {
            var preferred = _project?.SelectedVariable;
            var match = preferred is null ? null : rows.FirstOrDefault(r => r.Name == preferred);
            grid.SelectedItem = match ?? rows[0];
        }
        RefreshUsages();
        return root;
    }
}