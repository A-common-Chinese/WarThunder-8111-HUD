// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

namespace WtHud.Customization;

/// <summary>保存前的布局一致性检查，避免把坏数据写进 hud-layout.json。</summary>
public static class HudLayoutValidator
{
    private static readonly HashSet<string> CustomShapes =
        new(StringComparer.Ordinal) { "text", "line", "circle", "box", "cross", "ring", "polyline", "tape", "ringTape", "planeArrow" };
    private static readonly HashSet<string> AnimationModes =
        new(StringComparer.OrdinalIgnoreCase) { "none", "blink", "pulse" };
    private static readonly HashSet<string> Easings =
        new(StringComparer.OrdinalIgnoreCase) { "linear", "easeIn", "easeOut", "easeInOut" };

    public static List<string> Validate(HudLayoutFile layout)
    {
        var errors = new List<string>();
        foreach (var (key, module) in layout.Modules)
        {
            if (string.IsNullOrWhiteSpace(module.Id)) errors.Add($"模块 {key}: id 为空");
            else if (!string.Equals(key, module.Id, StringComparison.Ordinal))
                errors.Add($"模块键 {key} 与 id {module.Id} 不一致");
            if (!double.IsFinite(module.Offset.X) || !double.IsFinite(module.Offset.Y))
                errors.Add($"模块 {key}: 偏移不是有限数值");
            if (!double.IsFinite(module.Scale) || module.Scale <= 0)
                errors.Add($"模块 {key}: 缩放必须大于 0");
            foreach (var (pk, pv) in module.Parameters)
                if (!double.IsFinite(pv)) errors.Add($"模块 {key}: 参数 {pk} 不是有限数值");
            if (module.Aim is { } aim)
            {
                if (aim.Offset is { } a && (!double.IsFinite(a.X) || !double.IsFinite(a.Y)))
                    errors.Add($"模块 {key}: 瞄准偏移不是有限数值");
                if (aim.Scale is { } s && (!double.IsFinite(s) || s <= 0))
                    errors.Add($"模块 {key}: 瞄准缩放必须大于 0");
            }
            ValidateAnimation(module.Animation, $"模块 {key}", errors);
            foreach (var (elementId, element) in module.Elements)
            {
                ValidateAnimation(element.Animation, $"模块 {key}.{elementId}", errors);
                if (!double.IsFinite(element.Offset.X) || !double.IsFinite(element.Offset.Y))
                    errors.Add($"模块 {key}.{elementId}: 偏移不是有限数值");
                if (!double.IsFinite(element.Scale) || element.Scale <= 0)
                    errors.Add($"模块 {key}.{elementId}: 缩放必须大于 0");
                foreach (var (slotId, slot) in element.Slots)
                    ValidateAnimation(slot.Animation, $"模块 {key}.{elementId}.{slotId}", errors);
            }
            foreach (var (slotId, slot) in module.Slots)
                ValidateAnimation(slot.Animation, $"模块 {key}.{slotId}", errors);
            if (module.Kind == HudModuleKind.Custom
                && module.Slots.TryGetValue("shape", out var shape)
                && shape.Text?.Literal is { Length: > 0 } literal
                && !CustomShapes.Contains(literal))
                errors.Add($"模块 {key}: 未知图元 {literal}");
        }

        foreach (var (groupKey, group) in layout.Groups)
        {
            if (!double.IsFinite(group.Offset.X) || !double.IsFinite(group.Offset.Y))
                errors.Add($"区块 {groupKey}: 偏移不是有限数值");
            if (!double.IsFinite(group.Scale) || group.Scale <= 0)
                errors.Add($"区块 {groupKey}: 缩放必须大于 0");
        }
        return errors;
    }

    private static void ValidateAnimation(HudAnimationSpec? animation, string owner, List<string> errors)
    {
        if (animation is null) return;
        if (!AnimationModes.Contains(animation.Mode))
            errors.Add($"{owner}: 未知动画模式 {animation.Mode}");
        if (!double.IsFinite(animation.Speed) || animation.Speed <= 0)
            errors.Add($"{owner}: 动画速度必须大于 0");
        if (!double.IsFinite(animation.Min) || animation.Min is < 0 or > 1)
            errors.Add($"{owner}: 动画最暗必须在 0..1");
        if (!double.IsFinite(animation.Max) || animation.Max is < 0 or > 1)
            errors.Add($"{owner}: 动画最亮必须在 0..1");
        double last = double.NegativeInfinity;
        for (var i = 0; i < animation.Keyframes.Count; i++)
        {
            var frame = animation.Keyframes[i];
            if (!double.IsFinite(frame.Time) || frame.Time < 0)
                errors.Add($"{owner}: 关键帧 {i} 时间必须非负");
            else if (frame.Time < last)
                errors.Add($"{owner}: 关键帧 {i} 时间必须递增");
            last = frame.Time;
            if (!double.IsFinite(frame.Scale) || frame.Scale <= 0)
                errors.Add($"{owner}: 关键帧 {i} 缩放必须大于 0");
            if (!double.IsFinite(frame.Opacity) || frame.Opacity is < 0 or > 1)
                errors.Add($"{owner}: 关键帧 {i} 透明度必须在 0..1");
            if (!Easings.Contains(frame.Easing))
                errors.Add($"{owner}: 关键帧 {i} 未知缓动 {frame.Easing}");
        }
    }
}
