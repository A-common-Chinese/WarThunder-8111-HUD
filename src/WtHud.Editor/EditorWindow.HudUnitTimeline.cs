// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WtHud.Customization;
using WtHud.Engine;

namespace WtHud.UI.EditorWpf;

public sealed partial class EditorWindow
{
    private const string HudUnitTimelineFileName = "hud-units.json";
    private static readonly string[] LegacyHudUnitAnimationKeys =
    {
        "animationMode", "animationSpeed", "animationMin", "animationMax",
        "animationGate", "animationCondition", "animationSpeedExpression", "animationSteadyExpression",
    };

    /// <summary>
    /// HUD-unit timeline entry: pick a custom unit from hud-units.json, edit its inline animation clip in
    /// the embedded timeline; commits are written back to hud-units.json immediately so the real preview
    /// (which now loads custom HUD units) shows the edited animation.
    /// </summary>
    private void OpenHudUnitAnimationTimelinePicker()
    {
        if (_activeTimeline is not null) CloseActiveTimeline(restoreSelection: true);
        var path = Path.Combine(_set.BaseDirectory, HudUnitTimelineFileName);
        HudUnitDocument? document;
        try { document = HudUnitDocument.Load(path); }
        catch (Exception ex)
        {
            MessageBox.Show(this, "读取 hud-units.json 失败：" + ex.Message, "HUD 单元动画", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (document is null || document.Units.Count == 0)
        {
            MessageBox.Show(this,
                "当前工程没有自定义 HUD 单元（hud-units.json 为空或不存在）。\n\n"
                + "可先在「HUD 单元」页新建单元并点「安装为自定义功能」，或导入官方增量包（如 terrain-impact）后再回来编辑动画。",
                "HUD 单元动画", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var choices = FlattenHudUnitRecords(document.Units).ToList();
        var record = PickHudUnitForTimeline(choices);
        if (record is null) return;
        WorkspaceTabs.SelectedIndex = 0; // timeline dock lives in HUD 预览; preview now loads custom units
        _timelineReturnModuleId = null;
        var panel = new AnimationTimelinePanel(this, "HUD 单元 · " + record.Id,
            () => ReadHudUnitAnimationSpec(record),
            spec => WriteHudUnitAnimationSpec(document, path, record, spec),
            () => CloseActiveTimeline(restoreSelection: false),
            "拖菱形改时间/数值；双击空白加键；拖标尺移播放头；Ctrl+C/V 复制粘贴键，Ctrl+Z/Y 撤销重做。HUD 单元动画修改即时写入 hud-units.json；上方真实预览（已加载自定义 HUD 单元）按播放头/所选状态刷新（预览#N）；暂停/拖动取精确帧。");
        ShowTimeline(panel);
    }

    private HudUnitRecord? PickHudUnitForTimeline(List<(HudUnitRecord Record, string Label)> choices)
    {
        var dialog = new Window
        {
            Owner = this,
            Title = "HUD 单元动画时间轴",
            Width = 580,
            Height = 470,
            MinWidth = 480,
            MinHeight = 360,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = (Brush)FindResource("PanelBrush"),
            Foreground = (Brush)FindResource("TextBrush"),
            ShowInTaskbar = false,
        };
        var root = new DockPanel { Margin = new Thickness(16) };
        var hint = new TextBlock
        {
            Text = "选择要编辑动画的自定义 HUD 单元（来自本工程的 hud-units.json；由「HUD 单元 → 安装为自定义功能」或官方增量包写入）。"
                   + "编辑会即时写回 hud-units.json，并显示在上方主预览里。",
            TextWrapping = TextWrapping.Wrap,
            Foreground = (Brush)FindResource("TextMutedBrush"),
            Margin = new Thickness(0, 0, 0, 10),
        };
        DockPanel.SetDock(hint, Dock.Top);
        root.Children.Add(hint);

        var list = new ListBox
        {
            Background = (Brush)FindResource("InputBrush"),
            Foreground = (Brush)FindResource("TextBrush"),
            BorderBrush = (Brush)FindResource("BorderStrongBrush"),
            ItemsSource = choices.Select(c => c.Label).ToList(),
            SelectedIndex = 0,
        };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        var open = new Button
        {
            Content = "打开动画时间轴", Width = 130, Height = 30, Margin = new Thickness(0, 0, 8, 0),
            Background = (Brush)FindResource("AccentBrush"), Foreground = (Brush)FindResource("TitleBarBrush"),
            BorderBrush = (Brush)FindResource("BorderBrush"), BorderThickness = new Thickness(1),
        };
        var cancel = new Button
        {
            Content = "取消", Width = 80, Height = 30,
            Background = (Brush)FindResource("HeaderBrush"), Foreground = (Brush)FindResource("TextBrush"),
            BorderBrush = (Brush)FindResource("BorderBrush"), BorderThickness = new Thickness(1),
        };
        open.Click += (_, _) =>
        {
            if (list.SelectedIndex < 0) return;
            dialog.DialogResult = true;
        };
        cancel.Click += (_, _) => dialog.DialogResult = false;
        list.MouseDoubleClick += (_, _) =>
        {
            if (list.SelectedIndex >= 0) dialog.DialogResult = true;
        };
        buttons.Children.Add(open);
        buttons.Children.Add(cancel);
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);
        root.Children.Add(list);
        dialog.Content = root;
        dialog.Loaded += (_, _) => list.Focus();
        return dialog.ShowDialog() == true && list.SelectedIndex >= 0 ? choices[list.SelectedIndex].Record : null;
    }

    private static IEnumerable<(HudUnitRecord Record, string Label)> FlattenHudUnitRecords(IEnumerable<HudUnitRecord> units, int depth = 0)
    {
        foreach (var unit in units)
        {
            var text = string.IsNullOrWhiteSpace(unit.Text) ? "" : " · " + unit.Text.Replace("\n", " ");
            yield return (unit, new string(' ', depth * 2) + unit.Id + "  [" + unit.Primitive + text + "]");
            foreach (var child in FlattenHudUnitRecords(unit.Children, depth + 1)) yield return child;
        }
    }

    /// <summary>
    /// Editor-facing spec for a custom HUD unit. Inline Animation is used directly; legacy AnimationId /
    /// animationMode data is converted (once, on first save) into an equivalent inline clip so the same
    /// timeline model can edit Cross-style units too. Getter does not mutate the document.
    /// </summary>
    private static HudAnimationSpec? ReadHudUnitAnimationSpec(HudUnitRecord record)
    {
        if (record.Animation is not null) return record.Animation;
        string? mode = record.Data.TryGetValue("animationMode", out var modeText) ? modeText?.Trim() : null;
        bool hasMode = !string.IsNullOrWhiteSpace(mode) && !string.Equals(mode, "none", StringComparison.OrdinalIgnoreCase);
        HudAnimationSpec? legacy = null;
        bool fromPreset = false;
        double baseSpeed = 1.0;
        if (!string.IsNullOrWhiteSpace(record.AnimationId))
        {
            legacy = HudAnimationPresets.Create(record.AnimationId);
            if (legacy is not null)
            {
                fromPreset = true;
                baseSpeed = legacy.Speed > 0.01 ? legacy.Speed : 1.0;
            }
        }
        if (legacy is null && hasMode)
        {
            legacy = new HudAnimationSpec
            {
                Mode = mode!,
                Speed = DataNumber(record, "animationSpeed", 1.0),
                Min = DataNumber(record, "animationMin", 0.2),
                Max = DataNumber(record, "animationMax", 1.0),
                Condition = DataText(record, "animationCondition"),
            };
            baseSpeed = legacy.Speed > 0.01 ? legacy.Speed : 1.0;
        }
        if (legacy is null) return null;
        var clip = HudAnimationClip.FromSpec(legacy);
        if (clip.IsEmpty) return null;
        var spec = new HudAnimationSpec
        {
            Mode = "none",
            Keyframes = new List<HudKeyframe>(),
            Condition = fromPreset ? null : DataText(record, "animationCondition"),
            Tracks = clip.Tracks.Select(t => new HudAnimationTrack
            {
                Channel = t.Channel,
                Keys = t.Keys.Select(k => new HudAnimationKey { Time = k.Time, Value = k.Value, Easing = k.Easing }).ToList(),
            }).ToList(),
            Loop = "loop",
            Gate = DataText(record, "animationGate"),
            Freeze = DataText(record, "animationSteadyExpression"),
            SpeedExpression = clip.LegacyModeSpeedEligible && DataText(record, "animationSpeedExpression") is { } speedExpr
                ? $"({speedExpr}) / {baseSpeed.ToString("0.######", CultureInfo.InvariantCulture)}"
                : null,
        };
        return spec;
    }

    private void WriteHudUnitAnimationSpec(HudUnitDocument document, string path, HudUnitRecord record, HudAnimationSpec spec)
    {
        try
        {
            record.Animation = spec;
            record.AnimationId = "";
            foreach (var key in LegacyHudUnitAnimationKeys) record.Data.Remove(key);
            document.Save(path);
            StatusText.Text = "HUD 单元动画已写入 hud-units.json（" + record.Id + "）";
        }
        catch (Exception ex)
        {
            SetProblems(new[] { "HUD 单元动画保存失败：" + ex.Message });
            MessageBox.Show(this, "写入 hud-units.json 失败：\n" + ex.Message, "HUD 单元动画", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static string? DataText(HudUnitRecord record, string key) =>
        record.Data.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : null;

    private static double DataNumber(HudUnitRecord record, string key, double fallback) =>
        record.Data.TryGetValue(key, out var text)
        && double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out var value)
        && double.IsFinite(value) ? value : fallback;
}
