// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WtHud.Customization;
using WtHud.Engine;

namespace WtHud.UI.EditorWpf;

public sealed partial class EditorWindow
{
    private void OnStyleMenuClick(object sender, RoutedEventArgs e)
    {
        var dialog = new Window
        {
            Title = "官方风格",
            Owner = this,
            Width = 380,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = EditorUi.Background,
            Foreground = EditorUi.Text,
        };
        var panel = new StackPanel { Margin = new Thickness(18) };
        panel.Children.Add(new TextBlock
        {
            Text = "选择要切换的官方风格",
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 4),
        });
        panel.Children.Add(new TextBlock
        {
            Text = "先备份当前布局/模块/颜色；hud-config.json 不改动。\n布局2 是 1.0 目标新布局；布局1 是老布局引擎迁移（三套颜色分开选）。",
            Foreground = EditorUi.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 12),
        });
        string? picked = null;
        void Choice(string label, string tag, string hint)
        {
            var button = new Button
            {
                Content = label,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(12, 7, 12, 7),
                Margin = new Thickness(0, 0, 0, 8),
                Background = EditorUi.Input,
                Foreground = EditorUi.Text,
                BorderBrush = EditorUi.Border,
                ToolTip = hint,
            };
            button.Click += (_, _) =>
            {
                picked = tag;
                dialog.DialogResult = true;
            };
            panel.Children.Add(button);
        }
        Choice("布局2 · 目标（新布局）", "布局2", "1.0 工程：三环 / 击落播报 / 瞄准 / 俯仰梯裁剪 / 镜像条带");
        Choice("布局1 · 经典 · 绿色", "布局1:绿色", "老布局 + legacyEngine 引擎迁移 + 绿色配色");
        Choice("布局1 · 经典 · 紫色", "布局1:紫色", "老布局 + legacyEngine 引擎迁移 + 紫色配色");
        Choice("布局1 · 经典 · 黄色", "布局1:黄色", "老布局 + legacyEngine 引擎迁移 + 黄色配色");
        var cancel = new Button
        {
            Content = "取消",
            HorizontalAlignment = HorizontalAlignment.Right,
            Padding = new Thickness(14, 5, 14, 5),
        };
        cancel.Click += (_, _) => dialog.DialogResult = false;
        panel.Children.Add(cancel);
        dialog.Content = panel;
        if (dialog.ShowDialog() == true && picked is not null)
            ApplyOfficialStyle(picked);
    }

    private void OnApplyOfficialStyle(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { Tag: string tag }) return;
        ApplyOfficialStyle(tag);
    }

    private void ApplyOfficialStyle(string tag)
    {
        var dataDir = WtHud.AppPaths.DataDirectory;
        var isNewLayout = tag == "布局2";
        var color = tag.StartsWith("布局1:", StringComparison.Ordinal) ? tag["布局1:".Length..] : "绿色";
        var title = isNewLayout ? "布局2 · 目标（新布局）" : "布局1 · 经典（引擎迁移）· " + color;
        var confirm = MessageBox.Show(this,
            "将当前数据切换为官方风格「" + title + "」。\n\n" +
            "· 当前布局/模块/颜色会先备份到 data\\backup-style-时间戳\\；\n" +
            "· hud-config.json（键位/告警/玩家名）不会改动；\n" +
            "· 切换后请重启 HUD（编辑器预览会立即刷新）。\n" +
            (_dirty ? "\n注意：编辑器里有未保存修改，将按磁盘当前内容备份并放弃这些修改。\n" : "") +
            "\n继续？",
            "切换官方风格", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes) return;

        var result = OfficialStyleApplier.Apply(tag, dataDir);
        if (!result.Ok)
        {
            SetProblems(new[] { result.Message });
            MessageBox.Show(this, result.Message, "官方风格", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        ReloadEditorSetFromDisk(dataDir);
        RefreshAfterStyleChange();
        MessageBox.Show(this,
            result.Message + "。\n当前数据：\n" + dataDir +
            "\n旧数据备份：" + result.BackupDirectory +
            "\n\nhud-config.json 未改动；重启 HUD 后生效。",
            "官方风格", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void ReloadEditorSetFromDisk(string dataDir)
    {
        var loaded = HudProjectBridge.LoadEditorSet(dataDir);
        _set.Layout = loaded.Layout;
        _set.Text = loaded.Text;
        _set.Theme = loaded.Theme;
        _set.Color = loaded.Color;
        _set.UiScale = loaded.UiScale;
        _set.ProjectMode = loaded.ProjectMode;
        _set.ProjectDirectory = loaded.ProjectDirectory;
        _set.Warnings.Clear();
        _set.Warnings.AddRange(loaded.Warnings);
        _set.EffectiveLayout = _set.BuildEffectiveLayout(null);
    }

    private void RefreshAfterStyleChange()
    {
        _canvasBoxes.Clear();
        _canvasSelection.Clear();
        _canvasSelectedModuleId = null;
        BuildTree();
        InitInlineTabs();
        InspectorBody.Children.Clear();
        InspectorTitle.Text = "选择一个节点";
        UpdateSelectionBreadcrumb(null);
        if (WorkspaceTabs.SelectedIndex == 1) RefreshCanvasData(useUnsaved: false);
        else RefreshCanvas();
        _dirty = false;
        DirtyText.Text = "● 已保存";
        DirtyText.Foreground = (Brush)FindResource("SuccessBrush");
        UpdateProjectLabel();
        SaveProjectState(force: true);
        SetProblems(Array.Empty<string>());
        RefreshPreview();
        HudReloadSignal.Notify();
        StatusText.Text = "已切换官方风格（" + (_set.ProjectMode ? "1.0 工程" : "经典旧布局") + "）";
    }
}
