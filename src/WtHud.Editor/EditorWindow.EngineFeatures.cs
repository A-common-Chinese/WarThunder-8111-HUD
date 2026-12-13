// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Windows;
using System.Windows.Controls;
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
            Title = "引擎功能开关 · hud-features.json",
            Width = 560,
            Height = 340,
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
            Content = "编队：FormationUnitFeature",
            IsChecked = file.IsEnabled("formation"),
            Foreground = EditorUi.Text,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var tapes = new CheckBox
        {
            Content = "速度/高度带：EngineTapeFeature",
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
            Content = "用户单元：hud-units.json",
            IsChecked = file.IsEnabled("custom"),
            Foreground = EditorUi.Text,
            Margin = new Thickness(0, 0, 0, 16),
        };
        panel.Children.Add(formation);
        panel.Children.Add(tapes);
        panel.Children.Add(dataBlock);
        panel.Children.Add(navigation);
        panel.Children.Add(alerts);
        panel.Children.Add(custom);

        var save = new Button
        {
            Content = "保存",
            Padding = new Thickness(14, 6, 14, 6),
            HorizontalAlignment = HorizontalAlignment.Right,
            Background = EditorUi.Accent,
            Foreground = EditorUi.Background,
            BorderBrush = EditorUi.Border,
        };
        save.Click += (_, _) =>
        {
            file.Set("formation", formation.IsChecked == true);
            file.Set("tapes", tapes.IsChecked == true);
            file.Set("dataBlock", dataBlock.IsChecked == true);
            file.Set("navigation", navigation.IsChecked == true);
            file.Set("alerts", alerts.IsChecked == true);
            file.Set("custom", custom.IsChecked == true);
            try
            {
                file.Save(dataDir);
                MessageBox.Show(window, "已保存到：\n" + System.IO.Path.Combine(dataDir, HudFeatureFile.FileName),
                    "引擎功能", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(window, "保存失败：" + ex.Message, "引擎功能",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        };
        panel.Children.Add(save);
        window.Content = panel;
        window.ShowDialog();
    }
}
