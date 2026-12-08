// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

namespace WtHud.Customization;

public sealed record HudAnimationPreset(string Id, string Name, string Description, Func<HudAnimationSpec?> Create)
{
    public override string ToString() => Name;
}

/// <summary>常用动画预设；选择后写入模块的 animation 字段。</summary>
public static class HudAnimationPresets
{
    public static readonly IReadOnlyList<HudAnimationPreset> All =
    [
        new("none", "无", "关闭动画", static () => null),
        new("blink-slow", "慢闪", "每秒 0.8 次，适合提示", static () => new HudAnimationSpec
        {
            Mode = "blink", Speed = 0.8, Min = 0.15, Max = 1.0,
        }),
        new("blink-fast", "快闪", "每秒 2.5 次，适合告警", static () => new HudAnimationSpec
        {
            Mode = "blink", Speed = 2.5, Min = 0.05, Max = 1.0,
        }),
        new("warning-flash", "警告闪烁", "高对比闪烁，用于危险状态", static () => new HudAnimationSpec
        {
            Mode = "blink", Speed = 3.2, Min = 0.0, Max = 1.0,
        }),
        new("pulse-soft", "柔和呼吸", "轻微明暗变化，不刺眼", static () => new HudAnimationSpec
        {
            Mode = "pulse", Speed = 1.1, Min = 0.55, Max = 1.0,
        }),
        new("pulse-alert", "告警脉冲", "明显但连续的明暗脉冲", static () => new HudAnimationSpec
        {
            Mode = "pulse", Speed = 2.0, Min = 0.15, Max = 1.0,
        }),
        new("breathe", "呼吸关键帧", "关键帧实现的平滑呼吸", static () => new HudAnimationSpec
        {
            Mode = "none",
            Keyframes =
            [
                new HudKeyframe { Time = 0.0, Opacity = 0.55, Scale = 1.0, Easing = "easeInOut" },
                new HudKeyframe { Time = 1.0, Opacity = 1.0, Scale = 1.03, Easing = "easeInOut" },
                new HudKeyframe { Time = 2.0, Opacity = 0.55, Scale = 1.0, Easing = "easeInOut" },
            ],
        }),
        new("dial-pulse", "环形仪表脉冲", "环形仪表每秒一次的轻微呼吸", static () => new HudAnimationSpec
        {
            Mode = "pulse", Speed = 1.0, Min = 0.82, Max = 1.0,
        }),
        new("slide-in", "滑入循环", "从左侧滑入并淡出", static () => new HudAnimationSpec
        {
            Mode = "none",
            Keyframes =
            [
                new HudKeyframe { Time = 0.0, X = -3.0, Opacity = 0.0, Easing = "easeOut" },
                new HudKeyframe { Time = 0.35, X = 0.0, Opacity = 1.0, Easing = "easeOut" },
                new HudKeyframe { Time = 1.6, X = 0.0, Opacity = 1.0, Easing = "linear" },
                new HudKeyframe { Time = 2.0, X = 0.0, Opacity = 0.0, Easing = "easeIn" },
            ],
        }),
    ];

    private static readonly Dictionary<string, HudAnimationPreset> ById =
        All.ToDictionary(p => p.Id, StringComparer.OrdinalIgnoreCase);

    public static HudAnimationPreset? Find(string? id) =>
        id is not null && ById.TryGetValue(id, out var preset) ? preset : null;

    public static HudAnimationSpec? Create(string? id) => Find(id)?.Create();

    public static HudAnimationPreset? Match(HudAnimationSpec? spec)
    {
        if (spec is null) return Find("none");
        foreach (var preset in All)
        {
            if (preset.Id == "none") continue;
            var sample = preset.Create();
            if (sample is null) continue;
            if (Same(sample, spec)) return preset;
        }
        return null;
    }

    private static bool Same(HudAnimationSpec a, HudAnimationSpec b) =>
        string.Equals(a.Mode, b.Mode, StringComparison.OrdinalIgnoreCase)
        && Math.Abs(a.Speed - b.Speed) < 0.0001
        && Math.Abs(a.Min - b.Min) < 0.0001
        && Math.Abs(a.Max - b.Max) < 0.0001
        && a.Keyframes.Count == b.Keyframes.Count
        && a.Keyframes.Zip(b.Keyframes).All(p =>
            Math.Abs(p.First.Time - p.Second.Time) < 0.0001
            && Math.Abs(p.First.X - p.Second.X) < 0.0001
            && Math.Abs(p.First.Y - p.Second.Y) < 0.0001
            && Math.Abs(p.First.Scale - p.Second.Scale) < 0.0001
            && Math.Abs(p.First.Opacity - p.Second.Opacity) < 0.0001
            && string.Equals(p.First.Easing, p.Second.Easing, StringComparison.OrdinalIgnoreCase));
}
