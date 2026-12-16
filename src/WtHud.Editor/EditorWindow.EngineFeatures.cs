// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using WtHud.Engine;

namespace WtHud.UI.EditorWpf;

public sealed partial class EditorWindow
{
    private void OnEngineFeatures(object sender, RoutedEventArgs e)
    {
        var dataDir = WtHud.AppPaths.DataDirectory;
        var file = HudFeatureFile.Load(dataDir);
        var window = new Window
        {
            Owner = this,
            Title = "引擎功能与功能包 · hud-features.json",
            Width = 860,
            Height = 780,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = EditorUi.Background,
        };

        var panel = new StackPanel { Margin = new Thickness(20) };
        panel.Children.Add(new TextBlock
        {
            Text = "这些开关决定实时 HUD 是否走 1.0 引擎路径。默认全部关闭，保持 0.7.4 行为。\n环境变量 WTHUD_ENGINE_* 具有更高优先级。",
            Foreground = EditorUi.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 16),
        });

        var formation = new CheckBox
        {
            Content = "编队标记/引导：LegacyFormationFeature",
            IsChecked = file.IsEnabled("formation"),
            Foreground = EditorUi.Text,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var tapes = new CheckBox
        {
            Content = "速度/高度带：EngineLegacyTapeFeature",
            IsChecked = file.IsEnabled("tapes"),
            Foreground = EditorUi.Text,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var dataBlock = new CheckBox
        {
            Content = "数据块：EngineDataBlockFeature",
            IsChecked = file.IsEnabled("dataBlock"),
            Foreground = EditorUi.Text,
            Margin = new Thickness(0, 0, 0, 16),
        };
        var legacyEngine = new CheckBox
        {
            Content = "旧 HUD 全量引擎路径（legacyEngine）",
            IsChecked = file.IsEnabled("legacyEngine"),
            Foreground = EditorUi.Text,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var status = new CheckBox
        {
            Content = "底部状态：EngineStatusFeature",
            IsChecked = file.IsEnabled("status"),
            Foreground = EditorUi.Text,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var attitude = new CheckBox
        {
            Content = "姿态梯/地平线：EngineAttitudeFeature",
            IsChecked = file.IsEnabled("attitude"),
            Foreground = EditorUi.Text,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var bankScale = new CheckBox
        {
            Content = "坡度盘：EngineBankScaleFeature",
            IsChecked = file.IsEnabled("bankScale"),
            Foreground = EditorUi.Text,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var fpm = new CheckBox
        {
            Content = "FPM：EngineFpmFeature",
            IsChecked = file.IsEnabled("fpm"),
            Foreground = EditorUi.Text,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var heading = new CheckBox
        {
            Content = "航向带：EngineHeadingFeature",
            IsChecked = file.IsEnabled("heading"),
            Foreground = EditorUi.Text,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var navigation = new CheckBox
        {
            Content = "导航：EngineNavigationFeature",
            IsChecked = file.IsEnabled("navigation"),
            Foreground = EditorUi.Text,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var alerts = new CheckBox
        {
            Content = "告警：EngineAlertFeature",
            IsChecked = file.IsEnabled("alerts"),
            Foreground = EditorUi.Text,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var custom = new CheckBox
        {
            Content = "用户单元：hud-units.json（自定义 feature 包见下方）",
            IsChecked = file.IsEnabled("custom"),
            Foreground = EditorUi.Text,
            Margin = new Thickness(0, 0, 0, 16),
        };
        panel.Children.Add(formation);
        panel.Children.Add(tapes);
        panel.Children.Add(dataBlock);
        panel.Children.Add(legacyEngine);
        panel.Children.Add(status);
        panel.Children.Add(attitude);
        panel.Children.Add(bankScale);
        panel.Children.Add(fpm);
        panel.Children.Add(heading);
        panel.Children.Add(navigation);
        panel.Children.Add(alerts);
        panel.Children.Add(custom);

        var featureRows = new ObservableCollection<CustomFeatureRow>(
            file.CustomFeatures.Select(f => new CustomFeatureRow
            {
                Id = f.Id, Name = f.Name, File = f.File, Enabled = f.Enabled ? "true" : "false",
            }));
        var grid = new DataGrid
        {
            ItemsSource = featureRows,
            AutoGenerateColumns = false,
            CanUserAddRows = false,
            Height = 190,
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            RowBackground = EditorUi.Input,
            AlternatingRowBackground = EditorUi.Panel,
            BorderBrush = EditorUi.Border,
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            Margin = new Thickness(0, 6, 0, 6),
        };
        var headerStyle = new Style(typeof(DataGridColumnHeader));
        headerStyle.Setters.Add(new Setter(Control.BackgroundProperty, EditorUi.Panel));
        headerStyle.Setters.Add(new Setter(Control.ForegroundProperty, EditorUi.Text));
        headerStyle.Setters.Add(new Setter(Control.BorderBrushProperty, EditorUi.Border));
        headerStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0, 0, 1, 1)));
        headerStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(6, 4, 6, 4)));
        headerStyle.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
        headerStyle.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Left));
        grid.ColumnHeaderStyle = headerStyle;
        void AddCol(string header, string path, double width = 0) => grid.Columns.Add(new DataGridTextColumn
        {
            Header = header,
            Binding = new System.Windows.Data.Binding(path)
                { UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged },
            Width = width > 0 ? new DataGridLength(width) : new DataGridLength(1, DataGridLengthUnitType.Star),
        });
        AddCol("Id", nameof(CustomFeatureRow.Id), 90);
        AddCol("Name", nameof(CustomFeatureRow.Name), 150);
        AddCol("File", nameof(CustomFeatureRow.File));
        AddCol("Enabled", nameof(CustomFeatureRow.Enabled), 70);
        panel.Children.Add(Label("自定义功能包（多个 HudUnit 文档，路径相对数据目录）"));
        panel.Children.Add(grid);
        var packageButtons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
        Button PkgBtn(string text, bool accent = false) => new()
        {
            Content = text, Padding = new Thickness(10, 4, 10, 4),
            Background = accent ? EditorUi.Accent : EditorUi.Panel,
            Foreground = accent ? EditorUi.Background : EditorUi.Text,
            BorderBrush = EditorUi.Border, Margin = new Thickness(0, 0, 6, 0),
        };
        var addPkg = PkgBtn("添加功能包");
        var delPkg = PkgBtn("删除功能包");
        addPkg.Click += (_, _) => featureRows.Add(new CustomFeatureRow
        {
            Id = "pkg" + (featureRows.Count + 1), Name = "新功能包", File = "features/pkg" + (featureRows.Count + 1) + ".json", Enabled = "true",
        });
        delPkg.Click += (_, _) => { if (grid.SelectedItem is CustomFeatureRow row) featureRows.Remove(row); };
        packageButtons.Children.Add(addPkg);
        packageButtons.Children.Add(delPkg);
        panel.Children.Add(packageButtons);

        var save = new Button
        {
            Content = "保存",
            Padding = new Thickness(14, 6, 14, 6),
            Background = EditorUi.Accent,
            Foreground = EditorUi.Background,
            BorderBrush = EditorUi.Border,
        };
        var saveStatus = new TextBlock
        {
            Foreground = EditorUi.Muted,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0),
            TextWrapping = TextWrapping.Wrap,
        };
        save.Click += (_, _) =>
        {
            file.Set("formation", formation.IsChecked == true);
            file.Set("tapes", tapes.IsChecked == true);
            file.Set("dataBlock", dataBlock.IsChecked == true);
            file.Set("legacyEngine", legacyEngine.IsChecked == true);
            file.Set("status", status.IsChecked == true);
            file.Set("attitude", attitude.IsChecked == true);
            file.Set("bankScale", bankScale.IsChecked == true);
            file.Set("fpm", fpm.IsChecked == true);
            file.Set("heading", heading.IsChecked == true);
            file.Set("navigation", navigation.IsChecked == true);
            file.Set("alerts", alerts.IsChecked == true);
            file.Set("custom", custom.IsChecked == true);
            file.CustomFeatures = featureRows
                .Where(r => !string.IsNullOrWhiteSpace(r.File))
                .Select(r => new HudCustomFeatureRecord
                {
                    Id = r.Id.Trim(), Name = r.Name.Trim(), File = r.File.Trim(),
                    Enabled = r.Enabled.Equals("true", StringComparison.OrdinalIgnoreCase),
                })
                .ToList();
            try
            {
                file.Save(dataDir);
                saveStatus.Foreground = EditorUi.Muted;
                saveStatus.Text = "已保存到 " + System.IO.Path.Combine(dataDir, HudFeatureFile.FileName);
            }
            catch (Exception ex)
            {
                saveStatus.Foreground = EditorUi.Warning;
                saveStatus.Text = "保存失败：" + ex.Message;
            }
        };
        var footer = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
        DockPanel.SetDock(save, Dock.Right);
        footer.Children.Add(save);
        footer.Children.Add(saveStatus);
        panel.Children.Add(footer);
        window.Content = new ScrollViewer
        {
            Content = panel,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
        window.ShowDialog();
    }
}

public sealed class CustomFeatureRow
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string File { get; set; } = "";
    public string Enabled { get; set; } = "true";
}
