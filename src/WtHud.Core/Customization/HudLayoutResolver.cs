// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

namespace WtHud.Customization;

/// <summary>某个叶子模块最终生效的布局变换。</summary>
public readonly record struct HudModuleTransform(
    string GroupId,
    string RegionId,
    double OffsetXDeg,
    double OffsetYDeg,
    double Scale,
    bool Visible);

/// <summary>
/// 把 Group → Region → Module 的偏移/缩放叠成一个最终变换。
/// <para>偏移单位统一为 HUD 度数；默认全 0、缩放 1，所以默认配置不会移动 0.5.12 的原有绘 制。</para>
/// </summary>
public static class HudLayoutResolver
{
    public static Dictionary<string, HudModuleTransform> Resolve(HudLayoutFile layout, HudEvalContext context)
    {
        var result = new Dictionary<string, HudModuleTransform>(StringComparer.Ordinal);
        foreach (var (id, module) in layout.Modules)
            result[id] = ResolveModule(layout, module, context);
        return result;
    }

    public static HudModuleTransform ResolveModule(HudLayoutFile layout, HudModuleDef module, HudEvalContext context)
    {
        var groupId = "";
        var regionId = "";
        double x = 0, y = 0, scale = 1;
        var visible = true;

        if (string.Equals(module.Space, "screen", StringComparison.OrdinalIgnoreCase))
        {
            visible = module.Enabled && HudVisibilityResolver.Resolve(module.Visibility, context);
            return new HudModuleTransform("", "", 0, 0, 1, visible);
        }

        if (TrySplit(module.Group, out var gid, out var rid))
        {
            groupId = gid;
            regionId = rid;
            if (layout.Groups.TryGetValue(gid, out var group))
            {
                visible &= HudVisibilityResolver.Resolve(group.Visibility, context);
                x += group.Offset.X;
                y += group.Offset.Y;
                scale *= SafeScale(group.Scale);

                if (group.Regions.TryGetValue(rid, out var region))
                {
                    visible &= HudVisibilityResolver.Resolve(region.Visibility, context);
                    x += region.Offset.X * scale;
                    y += region.Offset.Y * scale;
                    scale *= SafeScale(region.Scale);
                }
            }
        }

        visible &= module.Enabled;
        visible &= HudVisibilityResolver.Resolve(module.Visibility, context);
        x += module.Offset.X * scale;
        y += module.Offset.Y * scale;
        scale *= SafeScale(module.Scale);

        return new HudModuleTransform(groupId, regionId, x, y, Math.Clamp(scale, 0.1, 10.0), visible);
    }

    public static bool TrySplit(string? path, out string group, out string region)
    {
        group = "";
        region = "";
        if (string.IsNullOrWhiteSpace(path)) return false;
        var parts = path.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 2) return false;
        group = parts[0];
        region = parts[1];
        return true;
    }

    private static double SafeScale(double scale) =>
        double.IsFinite(scale) && scale > 0.01 ? scale : 1.0;
}
