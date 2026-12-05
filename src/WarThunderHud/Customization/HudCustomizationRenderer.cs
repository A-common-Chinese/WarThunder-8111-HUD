// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Hud;

namespace WtHud.Customization;

/// <summary>
/// 在 HudGeometry 生成显示列表之后，按自定义配置做一层后处理：
/// 模块显示/隐藏、Group/Region/Module 偏移与缩放。
/// <para>几何模板仍由 HudGeometry 固定；这里只搬运已生成的 prim，不重新画模块。</para>
/// </summary>
public static class HudCustomizationRenderer
{
    private const double Epsilon = 1e-6;

    public static List<HudPrim> Apply(List<HudPrim> prims, HudCustomizationSet? set,
                                      HudEvalContext context, double pixelsPerDegree)
    {
        if (set?.EffectiveLayout is null || prims.Count == 0) return prims;
        var transforms = HudLayoutResolver.Resolve(set.EffectiveLayout, context);
        if (transforms.Count == 0) return prims;

        // 先求每个模块的包围盒：缩放围绕模块中心，不会把整个模块甩到屏幕角上。
        var bounds = new Dictionary<string, (double MinX, double MinY, double MaxX, double MaxY)>(StringComparer.Ordinal);
        foreach (var prim in prims)
        {
            if (string.IsNullOrEmpty(prim.ModuleId)) continue;
            if (!transforms.TryGetValue(prim.ModuleId, out var transform) || !transform.Visible) continue;
            if (prim.Points.Count == 0) continue;
            if (!bounds.TryGetValue(prim.ModuleId, out var b))
                b = (double.MaxValue, double.MaxValue, double.MinValue, double.MinValue);
            foreach (var (x, y) in prim.Points)
            {
                b.MinX = Math.Min(b.MinX, x);
                b.MinY = Math.Min(b.MinY, y);
                b.MaxX = Math.Max(b.MaxX, x);
                b.MaxY = Math.Max(b.MaxY, y);
            }
            bounds[prim.ModuleId] = b;
        }

        var result = new List<HudPrim>(prims.Count);
        foreach (var prim in prims)
        {
            if (string.IsNullOrEmpty(prim.ModuleId)
                || !transforms.TryGetValue(prim.ModuleId, out var transform))
            {
                result.Add(prim);
                continue;
            }
            if (!transform.Visible) continue;

            var dx = transform.OffsetXDeg * pixelsPerDegree;
            var dy = transform.OffsetYDeg * pixelsPerDegree;
            var scale = transform.Scale;
            var noMove = Math.Abs(dx) < Epsilon && Math.Abs(dy) < Epsilon;
            var noScale = Math.Abs(scale - 1.0) < Epsilon;
            if (noMove && noScale)
            {
                result.Add(prim);
                continue;
            }

            var copy = prim.Clone();
            if (!noScale && bounds.TryGetValue(prim.ModuleId, out var b))
            {
                var cx = (b.MinX + b.MaxX) / 2.0;
                var cy = (b.MinY + b.MaxY) / 2.0;
                for (var i = 0; i < copy.Points.Count; i++)
                    copy.Points[i] = (cx + (copy.Points[i].X - cx) * scale,
                                      cy + (copy.Points[i].Y - cy) * scale);
                copy.Width *= scale;
                copy.Radius *= scale;
                if (copy.Kind == HudPrimKind.Text) copy.FontSize *= scale;
            }
            if (!noMove)
            {
                for (var i = 0; i < copy.Points.Count; i++)
                    copy.Points[i] = (copy.Points[i].X + dx, copy.Points[i].Y + dy);
            }
            result.Add(copy);
        }
        return result;
    }
}
