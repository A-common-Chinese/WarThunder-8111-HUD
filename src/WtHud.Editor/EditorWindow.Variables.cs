// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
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
        var dataDir = WtHud.AppPaths.DataDirectory;
        var store = HudVariableStore.Load(dataDir);
        var rows = new ObservableCollection<VariableRow>(
            store.Variables.Select(p => new VariableRow
            {
                Name = p.Key,
                Type = p.Value.Type,
                Value = p.Value.Value,
            }));

        var window = new Window
        {
            Owner = this,
            Title = "用户变量 · " + HudVariableStore.FileName,
            Width = 620,
            Height = 520,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = EditorUi.Background,
        };
        var panel = new DockPanel { Margin = new Thickness(16) };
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
            Width = new DataGridLength(160),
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
        add.Click += (_, _) => rows.Add(new VariableRow { Name = "myVar" + (rows.Count + 1), Type = "number", Value = "0" });
        remove.Click += (_, _) => { if (grid.SelectedItem is VariableRow row) rows.Remove(row); };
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
            if (errors.Count > 0)
            {
                MessageBox.Show(window, string.Join(Environment.NewLine, errors), "变量校验失败",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            next.Save(dataDir);
            status.Text = "已保存：" + System.IO.Path.Combine(dataDir, HudVariableStore.FileName);
        };
        buttons.Children.Add(add);
        buttons.Children.Add(remove);
        buttons.Children.Add(save);
        buttons.Children.Add(status);
        DockPanel.SetDock(buttons, Dock.Top);
        panel.Children.Add(buttons);
        panel.Children.Add(grid);
        window.Content = panel;
        window.ShowDialog();
    }
}
