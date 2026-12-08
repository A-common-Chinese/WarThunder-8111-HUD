// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

namespace WtHud.Customization;

/// <summary>保存前的布局一致性检查，避免把坏数据写进 hud-layout.json。</summary>
public static class HudLayoutValidator
{
    private static readonly HashSet<string> CustomShapes =
        new(StringComparer.Ordinal) { "text", "line", "circle", "box", "cross" };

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
}
