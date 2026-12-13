// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Windows;
using System.Windows.Controls;
using WtHud.Engine;

namespace WtHud.UI.EditorWpf;

public sealed partial class EditorWindow
{
    private void OnMfdPages(object sender, RoutedEventArgs e)
    {
        var path = System.IO.Path.Combine(WtHud.AppPaths.DataDirectory, "mfd-pages.json");
        if (!System.IO.File.Exists(path))
        {
            var open = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "MFD 页面 (*.json)|*.json",
                Title = "选择 mfd-pages.json",
            };
            if (open.ShowDialog() != true)
            {
                MessageBox.Show(this,
                    "还没有 mfd-pages.json。\n\n先运行：\nWtHud.exe mfdpageexport mfd-pages.json",
                    "MFD 页面", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            path = open.FileName;
        }

        var window = new Window
        {
            Owner = this,
            Title = "MFD 页面 · " + path,
            Width = 900,
            Height = 720,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = EditorUi.Background,
        };
        var panel = new DockPanel { Margin = new Thickness(16) };
        var toolbar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var status = new TextBlock
        {
            Foreground = EditorUi.Muted,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
        };
        var editor = new TextBox
        {
            AcceptsReturn = true,
            AcceptsTab = true,
            FontFamily = new System.Windows.Media.FontFamily("Consolas"),
            FontSize = 12,
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            TextWrapping = TextWrapping.NoWrap,
        };
        try
        {
            editor.Text = System.IO.File.ReadAllText(path);
            var document = HudPageDocument.FromJson(editor.Text);
            status.Text = document is null ? "JSON 无效" :
                $"{document.Pages.Count} 页面 / {document.Pages.Sum(p => p.Items.Count)} 行";
        }
        catch (Exception ex)
        {
            status.Text = "读取失败：" + ex.Message;
        }

        var format = new Button
        {
            Content = "格式化",
            Padding = new Thickness(10, 4, 10, 4),
            Background = EditorUi.Panel,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
        };
        format.Click += (_, _) =>
        {
            var document = HudPageDocument.FromJson(editor.Text);
            if (document is null) { status.Text = "JSON 无效"; return; }
            editor.Text = document.ToJson();
            status.Text = $"{document.Pages.Count} 页面 / {document.Pages.Sum(p => p.Items.Count)} 行";
        };
        var save = new Button
        {
            Content = "保存",
            Padding = new Thickness(10, 4, 10, 4),
            Background = EditorUi.Accent,
            Foreground = EditorUi.Background,
            BorderBrush = EditorUi.Border,
            Margin = new Thickness(6, 0, 0, 0),
        };
        save.Click += (_, _) =>
        {
            var document = HudPageDocument.FromJson(editor.Text);
            if (document is null)
            {
                MessageBox.Show(window, "JSON 不能解析。", "MFD 页面", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var errors = document.Validate();
            if (errors.Count > 0)
            {
                MessageBox.Show(window, string.Join(Environment.NewLine, errors), "MFD 页面校验失败",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            document.Save(path);
            editor.Text = document.ToJson();
            status.Text = "已保存：" + path;
        };
        toolbar.Children.Add(format);
        toolbar.Children.Add(save);
        toolbar.Children.Add(status);
        DockPanel.SetDock(toolbar, Dock.Top);
        panel.Children.Add(toolbar);
        panel.Children.Add(editor);
        window.Content = panel;
        window.ShowDialog();
    }
}
