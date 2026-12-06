// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WtHud.Customization;

namespace WtHud.UI.EditorWpf;

public sealed partial class EditorWindow
{
    private void RefreshPresets()
    {
        HudPresetStore.EnsureStock(_set.BaseDirectory);
        var items = HudPresetStore.List(_set.BaseDirectory);
        PresetCombo.ItemsSource = items;
        PresetCombo.DisplayMemberPath = nameof(HudPresetInfo.Name);
        if (items.Count > 0) PresetCombo.SelectedIndex = 0;
    }

    private void OnLoadApply(object sender, RoutedEventArgs e)
    {
        if (PresetCombo.SelectedItem is not HudPresetInfo info) return;
        try
        {
            var preset = HudPresetStore.Load(info.FilePath);
            HudPresetStore.Apply(preset, _set);
            var error = _set.SaveAll();
            if (error is not null)
            {
                MessageBox.Show(error, "应用预设失败", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            BuildTree();
            MarkDirty();
            StatusText.Text = "已应用：" + info.Name;
            WtHud.Customization.HudReloadSignal.Notify();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "应用预设失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OnSavePreset(object sender, RoutedEventArgs e)
    {
        var dialog = new NameWindow("保存为配置文件", "配置名称", "配置 " + DateTime.Now.ToString("MM-dd HH:mm")) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        try
        {
            HudPresetStore.Save(_set.BaseDirectory, dialog.Value, _set);
            RefreshPresets();
            StatusText.Text = "已保存配置文件：" + dialog.Value;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "保存配置文件失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}

public sealed class NameWindow : Window
{
    private readonly TextBox _box;
    public string Value => _box.Text.Trim();

    public NameWindow(string title, string label, string initial)
    {
        Title = title;
        Width = 430;
        Height = 150;
        Background = EditorUi.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        _box = new TextBox { Text = initial, Margin = new Thickness(12), Background = EditorUi.Input, Foreground = EditorUi.Text };
        var ok = new Button { Content = "确定", Width = 80, Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
        ok.Click += (_, _) => { DialogResult = true; };
        var cancel = new Button { Content = "取消", Width = 80, IsCancel = true };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(12) };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock { Text = label, Foreground = EditorUi.Muted, Margin = new Thickness(12, 12, 12, 0) });
        panel.Children.Add(_box);
        panel.Children.Add(buttons);
        Content = panel;
        Loaded += (_, _) => _box.Focus();
    }
}
