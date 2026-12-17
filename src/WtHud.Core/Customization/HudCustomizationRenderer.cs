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
    private static readonly Lazy<HudLayoutFile> StockLayout = new(() => HudDefaults.CreateLayout());

    public static List<HudPrim> Apply(List<HudPrim> prims, HudCustomizationSet? set,
                                      HudEvalContext context, double pixelsPerDegree,
                                      bool debugForceVisible = false, double aimBlend = 0.0)
    {
        if (set?.EffectiveLayout is null || prims.Count == 0) return prims;

        // 先处理文本/行级显隐：只覆盖「与默认配置不同」的槽位，默认表达式不会改现有排版。
        prims = ApplySlotOverrides(prims, set, context, debugForceVisible);
        prims = ApplyStyles(prims, set, set.EffectiveLayout);

        var transforms = HudLayoutResolver.Resolve(set.EffectiveLayout, context);
        transforms = ApplyModuleAim(transforms, set.EffectiveLayout, aimBlend);
        if (debugForceVisible)
            transforms = transforms.ToDictionary(p => p.Key, p => p.Value with { Visible = true },
                StringComparer.Ordinal);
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
        result = ApplyElementTransforms(result, set.EffectiveLayout, pixelsPerDegree, aimBlend);
        result = ApplySlotTransforms(result, set.EffectiveLayout, pixelsPerDegree, aimBlend);
        result = ApplyModuleAnimations(result, set.EffectiveLayout, context, pixelsPerDegree);
        return ApplySlotAnimations(result, set.EffectiveLayout, context, pixelsPerDegree);
    }

    /// <summary>把 Group / Region / Module 的 aim 覆盖叠加到模块变换上。</summary>
    /// <summary>
    /// Apply only module visibility rules to engine prims. Engine features already place
    /// themselves with layout offsets, so full transforms must not be applied twice.
    /// </summary>
    public static List<HudPrim> FilterVisible(List<HudPrim> prims, HudCustomizationSet? set,
        HudEvalContext context, bool debugForceVisible = false)
    {
        if (set?.EffectiveLayout is null || prims.Count == 0) return prims;
        var transforms = HudLayoutResolver.Resolve(set.EffectiveLayout, context);
        if (transforms.Count == 0) return prims;
        var result = new List<HudPrim>(prims.Count);
        foreach (var prim in prims)
        {
            if (string.IsNullOrEmpty(prim.ModuleId)
                || !transforms.TryGetValue(prim.ModuleId, out var transform)
                || debugForceVisible || transform.Visible)
                result.Add(prim);
        }
        return result;
    }

    private static List<HudPrim> ApplySlotAnimations(List<HudPrim> prims, HudLayoutFile layout,
        HudEvalContext context, double pixelsPerDegree)
    {
        var result = new List<HudPrim>(prims.Count);
        foreach (var prim in prims)
        {
            var animation = SlotAnimation(layout, prim.ModuleId, prim.SlotId);
            if (animation is null || prim.Points.Count == 0)
            {
                result.Add(prim); continue;
            }
            if (!string.IsNullOrWhiteSpace(animation.Condition)
                && !HudVisibilityResolver.Resolve(new HudVisibilitySpec { Expression = animation.Condition }, context))
            {
                result.Add(prim); continue;
            }
            EvaluateAnimation(animation, out var dx, out var dy, out var scale, out var opacity);
            if (Math.Abs(dx) < 1e-9 && Math.Abs(dy) < 1e-9
                && Math.Abs(scale - 1) < 1e-9 && opacity >= 0.999)
            {
                result.Add(prim); continue;
            }
            var copy = prim.Clone();
            if (Math.Abs(scale - 1) > 1e-9)
            {
                double cx = 0, cy = 0;
                foreach (var (x, y) in copy.Points) { cx += x; cy += y; }
                cx /= copy.Points.Count; cy /= copy.Points.Count;
                for (var i = 0; i < copy.Points.Count; i++)
                    copy.Points[i] = (cx + (copy.Points[i].X - cx) * scale,
                                      cy + (copy.Points[i].Y - cy) * scale);
                copy.Width *= scale;
                copy.Radius *= scale;
                if (copy.Kind == HudPrimKind.Text) copy.FontSize *= scale;
            }
            var ox = dx * pixelsPerDegree;
            var oy = dy * pixelsPerDegree;
            for (var i = 0; i < copy.Points.Count; i++)
                copy.Points[i] = (copy.Points[i].X + ox, copy.Points[i].Y + oy);
            var c = copy.Color;
            copy.Color = new HudColor(c.R, c.G, c.B, (byte)Math.Clamp(c.A * opacity, 0, 255));
            result.Add(copy);
        }
        return result;
    }

    private static HudAnimationSpec? SlotAnimation(HudLayoutFile layout, string moduleId, string slotId)
    {
        if (string.IsNullOrEmpty(moduleId) || string.IsNullOrEmpty(slotId)
            || !layout.Modules.TryGetValue(moduleId, out var module)) return null;
        var dot = slotId.IndexOf('.');
        if (dot > 0)
        {
            var elementId = slotId[..dot];
            var slotName = slotId[(dot + 1)..];
            return module.Elements.TryGetValue(elementId, out var element)
                   && element.Slots.TryGetValue(slotName, out var elementSlot)
                ? elementSlot.Animation : null;
        }
        return module.Slots.TryGetValue(slotId, out var slot) ? slot.Animation : null;
    }

    private static void EvaluateAnimation(HudAnimationSpec anim,
        out double dx, out double dy, out double scale, out double opacity)
    {
        dx = 0; dy = 0; scale = 1; opacity = 1;
        if (anim.Keyframes.Count > 0)
        {
            var frames = anim.Keyframes;
            var duration = frames.Max(f => f.Time);
            if (duration <= 0.001) return;
            var t = Environment.TickCount64 / 1000.0 % duration;
            var prev = frames[0];
            var next = frames[^1];
            foreach (var frame in frames)
            {
                if (frame.Time <= t) prev = frame;
                if (frame.Time >= t) { next = frame; break; }
            }
            var span = Math.Max(0.0001, next.Time - prev.Time);
            var k = Math.Clamp((t - prev.Time) / span, 0, 1);
            k = prev.Easing switch
            {
                "easeIn" => k * k,
                "easeOut" => 1 - (1 - k) * (1 - k),
                "easeInOut" => k * k * (3 - 2 * k),
                _ => k,
            };
            dx = prev.X + (next.X - prev.X) * k;
            dy = prev.Y + (next.Y - prev.Y) * k;
            scale = prev.Scale + (next.Scale - prev.Scale) * k;
            opacity = prev.Opacity + (next.Opacity - prev.Opacity) * k;
            return;
        }
        if (string.IsNullOrEmpty(anim.Mode) || anim.Mode.Equals("none", StringComparison.OrdinalIgnoreCase))
            return;
        var time = Environment.TickCount64 / 1000.0 * Math.Max(0.01, anim.Speed);
        var phase = anim.Mode.Equals("blink", StringComparison.OrdinalIgnoreCase)
            ? (time % 2.0 < 1.0 ? 1.0 : 0.0)
            : 0.5 + 0.5 * Math.Sin(time * Math.PI * 2.0);
        opacity = Math.Clamp(anim.Min + (anim.Max - anim.Min) * phase, 0, 1);
    }

    /// <summary>内置模块的预设动画：闪烁、脉冲、关键帧。自定义模块在几何层处理。</summary>
    private static List<HudPrim> ApplyModuleAnimations(List<HudPrim> prims, HudLayoutFile layout,
        HudEvalContext context, double pixelsPerDegree)
    {
        var modules = layout.Modules.Values
            .Where(m => m.Kind != HudModuleKind.Custom && m.Animation is not null)
            .ToDictionary(m => m.Id, StringComparer.Ordinal);
        if (modules.Count == 0) return prims;

        var bounds = new Dictionary<string, (double MinX, double MinY, double MaxX, double MaxY)>(StringComparer.Ordinal);
        foreach (var prim in prims)
        {
            if (string.IsNullOrEmpty(prim.ModuleId) || !modules.ContainsKey(prim.ModuleId) || prim.Points.Count == 0)
                continue;
            if (!bounds.TryGetValue(prim.ModuleId, out var b))
                b = (double.MaxValue, double.MaxValue, double.MinValue, double.MinValue);
            foreach (var (x, y) in prim.Points)
            {
                b.MinX = Math.Min(b.MinX, x); b.MinY = Math.Min(b.MinY, y);
                b.MaxX = Math.Max(b.MaxX, x); b.MaxY = Math.Max(b.MaxY, y);
            }
            bounds[prim.ModuleId] = b;
        }

        var result = new List<HudPrim>(prims.Count);
        foreach (var prim in prims)
        {
            if (string.IsNullOrEmpty(prim.ModuleId) || !modules.TryGetValue(prim.ModuleId, out var module)
                || module.Animation is not { } anim)
            {
                result.Add(prim); continue;
            }
            if (!string.IsNullOrWhiteSpace(anim.Condition)
                && !HudVisibilityResolver.Resolve(new HudVisibilitySpec { Expression = anim.Condition }, context))
            {
                result.Add(prim); continue;
            }

            double dx = 0, dy = 0, scale = 1, opacity = 1;
            if (anim.Keyframes.Count > 0)
            {
                var frames = anim.Keyframes;
                double duration = frames.Max(f => f.Time);
                if (duration > 0.001)
                {
                    var t = Environment.TickCount64 / 1000.0 % duration;
                    var prev = frames[0];
                    var next = frames[^1];
                    foreach (var frame in frames)
                    {
                        if (frame.Time <= t) prev = frame;
                        if (frame.Time >= t) { next = frame; break; }
                    }
                    var span = Math.Max(0.0001, next.Time - prev.Time);
                    var k = Math.Clamp((t - prev.Time) / span, 0, 1);
                    k = prev.Easing switch
                    {
                        "easeIn" => k * k,
                        "easeOut" => 1 - (1 - k) * (1 - k),
                        "easeInOut" => k * k * (3 - 2 * k),
                        _ => k,
                    };
                    dx = prev.X + (next.X - prev.X) * k;
                    dy = prev.Y + (next.Y - prev.Y) * k;
                    scale = prev.Scale + (next.Scale - prev.Scale) * k;
                    opacity = prev.Opacity + (next.Opacity - prev.Opacity) * k;
                }
            }
            else if (!string.IsNullOrEmpty(anim.Mode) && !anim.Mode.Equals("none", StringComparison.OrdinalIgnoreCase))
            {
                var t = Environment.TickCount64 / 1000.0 * Math.Max(0.01, anim.Speed);
                var phase = anim.Mode.Equals("blink", StringComparison.OrdinalIgnoreCase)
                    ? (t % 2.0 < 1.0 ? 1.0 : 0.0)
                    : 0.5 + 0.5 * Math.Sin(t * Math.PI * 2.0);
                opacity = Math.Clamp(anim.Min + (anim.Max - anim.Min) * phase, 0, 1);
            }

            if (Math.Abs(dx) < 1e-9 && Math.Abs(dy) < 1e-9
                && Math.Abs(scale - 1) < 1e-9 && opacity >= 0.999)
            {
                result.Add(prim); continue;
            }

            var copy = prim.Clone();
            if (Math.Abs(scale - 1) > 1e-9 && bounds.TryGetValue(prim.ModuleId, out var box))
            {
                var cx = (box.MinX + box.MaxX) / 2.0;
                var cy = (box.MinY + box.MaxY) / 2.0;
                for (var i = 0; i < copy.Points.Count; i++)
                    copy.Points[i] = (cx + (copy.Points[i].X - cx) * scale,
                                      cy + (copy.Points[i].Y - cy) * scale);
                copy.Width *= scale;
                copy.Radius *= scale;
                if (copy.Kind == HudPrimKind.Text) copy.FontSize *= scale;
            }
            var ox = dx * pixelsPerDegree;
            var oy = dy * pixelsPerDegree;
            for (var i = 0; i < copy.Points.Count; i++)
                copy.Points[i] = (copy.Points[i].X + ox, copy.Points[i].Y + oy);
            var c = copy.Color;
            copy.Color = new HudColor(c.R, c.G, c.B, (byte)Math.Clamp(c.A * opacity, 0, 255));
            result.Add(copy);
        }
        return result;
    }

    private static Dictionary<string, HudModuleTransform> ApplyModuleAim(
        Dictionary<string, HudModuleTransform> transforms, HudLayoutFile layout, double blend)
    {
        if (blend <= 0.0 || transforms.Count == 0) return transforms;
        var result = new Dictionary<string, HudModuleTransform>(transforms.Count, StringComparer.Ordinal);
        foreach (var (id, transform) in transforms)
        {
            if (!layout.Modules.TryGetValue(id, out var module))
            {
                result[id] = transform;
                continue;
            }

            double ax = 0, ay = 0, scale = 1;
            var hide = false;
            if (HudLayoutResolver.TrySplit(module.Group, out var gid, out var rid)
                && layout.Groups.TryGetValue(gid, out var group))
            {
                AccumulateAim(group.Aim, ref ax, ref ay, ref scale, ref hide);
                if (group.Regions.TryGetValue(rid, out var region))
                    AccumulateAim(region.Aim, ref ax, ref ay, ref scale, ref hide);
            }
            AccumulateAim(module.Aim, ref ax, ref ay, ref scale, ref hide);

            result[id] = transform with
            {
                OffsetXDeg = transform.OffsetXDeg + ax * blend,
                OffsetYDeg = transform.OffsetYDeg + ay * blend,
                Scale = transform.Scale * (1.0 + (scale - 1.0) * blend),
                Visible = transform.Visible && !(hide && blend > 0.5),
            };
        }
        return result;
    }

    private static void AccumulateAim(HudAimOverride? aim, ref double x, ref double y,
                                      ref double scale, ref bool hide)
    {
        if (aim is null) return;
        if (aim.Offset is not null)
        {
            x += aim.Offset.X;
            y += aim.Offset.Y;
        }
        if (aim.Scale is { } s) scale *= s;
        if (aim.Visible == false) hide = true;
    }

    /// <summary>元素级位置/缩放微调。用于把数据块的多行重新排成横排。</summary>
    private static List<HudPrim> ApplyElementTransforms(List<HudPrim> prims, HudLayoutFile layout,
                                                       double pixelsPerDegree, double aimBlend)
    {
        var bounds = new Dictionary<string, (double MinX, double MinY, double MaxX, double MaxY)>(StringComparer.Ordinal);
        foreach (var prim in prims)
        {
            if (string.IsNullOrEmpty(prim.ModuleId) || string.IsNullOrEmpty(prim.SlotId) || prim.Points.Count == 0)
                continue;
            var dot = prim.SlotId.IndexOf('.');
            if (dot <= 0) continue;
            var elementId = prim.SlotId[..dot];
            if (!layout.Modules.TryGetValue(prim.ModuleId, out var module)
                || !module.Elements.ContainsKey(elementId)) continue;
            var key = prim.ModuleId + "|" + elementId;
            if (!bounds.TryGetValue(key, out var b))
                b = (double.MaxValue, double.MaxValue, double.MinValue, double.MinValue);
            foreach (var (x, y) in prim.Points)
            {
                b.MinX = Math.Min(b.MinX, x); b.MinY = Math.Min(b.MinY, y);
                b.MaxX = Math.Max(b.MaxX, x); b.MaxY = Math.Max(b.MaxY, y);
            }
            bounds[key] = b;
        }

        var result = new List<HudPrim>(prims.Count);
        foreach (var prim in prims)
        {
            if (string.IsNullOrEmpty(prim.ModuleId) || string.IsNullOrEmpty(prim.SlotId)
                || !layout.Modules.TryGetValue(prim.ModuleId, out var module))
            {
                result.Add(prim);
                continue;
            }
            var dot = prim.SlotId.IndexOf('.');
            if (dot <= 0 || !module.Elements.TryGetValue(prim.SlotId[..dot], out var element))
            {
                result.Add(prim);
                continue;
            }
            if (element.Aim?.Visible == false && aimBlend > 0.5) continue;
            var aimOffset = element.Aim?.Offset;
            var dx = (element.Offset.X + (aimOffset?.X ?? 0) * aimBlend) * pixelsPerDegree;
            var dy = (element.Offset.Y + (aimOffset?.Y ?? 0) * aimBlend) * pixelsPerDegree;
            var scale = element.Scale * (1.0 + ((element.Aim?.Scale ?? 1.0) - 1.0) * aimBlend);
            var noMove = Math.Abs(dx) < Epsilon && Math.Abs(dy) < Epsilon;
            var noScale = Math.Abs(scale - 1.0) < Epsilon;
            if (noMove && noScale)
            {
                result.Add(prim);
                continue;
            }
            var copy = prim.Clone();
            var key = prim.ModuleId + "|" + prim.SlotId[..dot];
            if (!noScale && bounds.TryGetValue(key, out var b))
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

    /// <summary>槽位级位置/缩放微调。在模块变换之后应用，offset 单位为度。</summary>
    private static List<HudPrim> ApplySlotTransforms(List<HudPrim> prims, HudLayoutFile layout,
                                                     double pixelsPerDegree, double aimBlend)
    {
        var bounds = new Dictionary<string, (double MinX, double MinY, double MaxX, double MaxY)>(StringComparer.Ordinal);
        foreach (var prim in prims)
        {
            if (string.IsNullOrEmpty(prim.ModuleId) || string.IsNullOrEmpty(prim.SlotId) || prim.Points.Count == 0)
                continue;
            var key = prim.ModuleId + "|" + prim.SlotId;
            if (!bounds.TryGetValue(key, out var b))
                b = (double.MaxValue, double.MaxValue, double.MinValue, double.MinValue);
            foreach (var (x, y) in prim.Points)
            {
                b.MinX = Math.Min(b.MinX, x); b.MinY = Math.Min(b.MinY, y);
                b.MaxX = Math.Max(b.MaxX, x); b.MaxY = Math.Max(b.MaxY, y);
            }
            bounds[key] = b;
        }

        var result = new List<HudPrim>(prims.Count);
        foreach (var prim in prims)
        {
            if (string.IsNullOrEmpty(prim.ModuleId) || string.IsNullOrEmpty(prim.SlotId)
                || !layout.Modules.TryGetValue(prim.ModuleId, out var module)
                || !TryFindElement(module, prim.SlotId, out _, out var slot) || slot is null)
            {
                result.Add(prim);
                continue;
            }

            if (slot.Aim?.Visible == false && aimBlend > 0.5) continue;
            var aimOffset = slot.Aim?.Offset;
            var dx = (slot.Offset.X + (aimOffset?.X ?? 0) * aimBlend) * pixelsPerDegree;
            var dy = (slot.Offset.Y + (aimOffset?.Y ?? 0) * aimBlend) * pixelsPerDegree;
            var scale = slot.Scale * (1.0 + ((slot.Aim?.Scale ?? 1.0) - 1.0) * aimBlend);
            var noMove = Math.Abs(dx) < Epsilon && Math.Abs(dy) < Epsilon;
            var noScale = Math.Abs(scale - 1.0) < Epsilon;
            if (noMove && noScale)
            {
                result.Add(prim);
                continue;
            }

            var copy = prim.Clone();
            if (!noScale && bounds.TryGetValue(prim.ModuleId + "|" + prim.SlotId, out var b))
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

    /// <summary>
    /// 槽位级文本/显隐。只对「和默认 layout 不同」的槽位生效：
    /// 默认 layout 里的示例表达式（ny/ias/vy）不会把原有格式化文本改掉。
    /// </summary>
    private static List<HudPrim> ApplySlotOverrides(List<HudPrim> prims, HudCustomizationSet set,
                                                    HudEvalContext context, bool forceVisible)
    {
        var effective = set.EffectiveLayout;
        var stock = StockLayout.Value;
        List<HudPrim>? result = null;
        foreach (var prim in prims)
        {
            var visible = forceVisible || IsSlotVisible(prim, effective, context);
            var text = visible ? ResolveSlotText(prim, set, stock, context) : null;
            if (visible && text is null)
            {
                result?.Add(prim);
                continue;
            }

            result ??= new List<HudPrim>(prims.Count);
            if (result.Count == 0)
            {
                // 复制已经处理过的前缀（第一次遇到变化时，result 还是空的）。
                var index = prims.IndexOf(prim);
                for (var i = 0; i < index; i++) result.Add(prims[i]);
            }
            if (!visible) continue;
            var copy = prim.Clone();
            copy.Text = text!;
            result.Add(copy);
        }
        return result ?? prims;
    }

    private static bool IsSlotVisible(HudPrim prim, HudLayoutFile layout, HudEvalContext context)
    {
        if (string.IsNullOrEmpty(prim.ModuleId) || string.IsNullOrEmpty(prim.SlotId)) return true;
        if (!layout.Modules.TryGetValue(prim.ModuleId, out var module)) return true;
        if (TryFindElement(module, prim.SlotId, out var element, out var slot))
        {
            if (element is not null && !HudVisibilityResolver.Resolve(element.Visibility, context)) return false;
            if (slot is not null && !HudVisibilityResolver.Resolve(slot.Visibility, context)) return false;
        }
        return true;
    }

    private static string? ResolveSlotText(HudPrim prim, HudCustomizationSet set, HudLayoutFile stock,
                                           HudEvalContext context)
    {
        if (string.IsNullOrEmpty(prim.ModuleId) || string.IsNullOrEmpty(prim.SlotId)) return null;
        var effective = set.EffectiveLayout;
        if (!effective.Modules.TryGetValue(prim.ModuleId, out var module)) return null;
        stock.Modules.TryGetValue(prim.ModuleId, out var stockModule);

        // hud-text.json 对模块槽位/元素槽位也生效：key = 模块.元素.槽位 或 模块.槽位。
        var slotText = set.Text.Resolve(prim.ModuleId + "." + prim.SlotId, set.ActiveProfileId);
        if (slotText is not null) return slotText == prim.Text ? null : slotText;

        // 行 label：Element.Text 和默认不同才覆盖。
        if (prim.SlotId.EndsWith(".label", StringComparison.Ordinal))
        {
            var elementId = prim.SlotId[..^".label".Length];
            if (!module.Elements.TryGetValue(elementId, out var element)) return null;
            var fileText = set.Text.Resolve(prim.ModuleId + "." + prim.SlotId, set.ActiveProfileId);
            if (fileText is not null) return fileText == prim.Text ? null : fileText;
            HudElementDef? stockElement = null;
            if (stockModule is not null) stockModule.Elements.TryGetValue(elementId, out stockElement);
            if (element.Text is null || TextEquals(element.Text, stockElement?.Text)) return null;
            var text = HudTextResolver.Resolve(element.Text, context, prim.Text);
            return text == prim.Text ? null : text;
        }

        if (!TryFindElement(module, prim.SlotId, out _, out var slot) || slot is null) return null;
        TryFindElement(stockModule, prim.SlotId, out _, out var stockSlot);

        // 数值表达式优先；和默认不同才覆盖。
        if (!string.IsNullOrWhiteSpace(slot.Expression)
            && !string.Equals(slot.Expression, stockSlot?.Expression, StringComparison.Ordinal))
        {
            try
            {
                var value = HudExpression.CompileCached(slot.Expression, context.Variables?.Keys).Evaluate(context);
                var text = value.AsText();
                return text == prim.Text ? null : text;
            }
            catch (HudExpressionException)
            {
                return null;
            }
        }

        if (slot.Text is null || TextEquals(slot.Text, stockSlot?.Text)) return null;
        var resolved = HudTextResolver.Resolve(slot.Text, context, prim.Text);
        return resolved == prim.Text ? null : resolved;
    }

    private static bool TryFindElement(HudModuleDef? module, string slotId,
                                       out HudElementDef? element, out HudSlotDef? slot)
    {
        element = null;
        slot = null;
        if (module is null) return false;
        var dot = slotId.IndexOf('.');
        if (dot < 0) return module.Slots.TryGetValue(slotId, out slot);
        var elementId = slotId[..dot];
        var slotKey = slotId[(dot + 1)..];
        if (!module.Elements.TryGetValue(elementId, out element)) return false;
        return element.Slots.TryGetValue(slotKey, out slot);
    }

    private static bool TextEquals(HudTextSpec? a, HudTextSpec? b)
    {
        if (a is null || b is null) return a is null && b is null;
        return string.Equals(a.Literal, b.Literal, StringComparison.Ordinal)
               && string.Equals(a.Expression, b.Expression, StringComparison.Ordinal)
               && string.Equals(a.L10nKey, b.L10nKey, StringComparison.Ordinal);
    }

    private static List<HudPrim> ApplyStyles(List<HudPrim> prims, HudCustomizationSet set, HudLayoutFile layout)
    {
        if (prims.Count == 0) return prims;
        List<HudPrim>? result = null;
        foreach (var prim in prims)
        {
            if (string.IsNullOrEmpty(prim.ModuleId)
                || !layout.Modules.TryGetValue(prim.ModuleId, out var module))
            {
                result?.Add(prim);
                continue;
            }

            if (!HudLayoutResolver.TrySplit(module.Group, out var groupId, out var regionId)
                || !layout.Groups.TryGetValue(groupId, out var group))
            {
                result?.Add(prim);
                continue;
            }
            group.Regions.TryGetValue(regionId, out var region);
            HudStyleOverride? elementStyle = null;
            HudStyleOverride? slotStyle = null;
            if (!string.IsNullOrEmpty(prim.SlotId)
                && TryFindElement(module, prim.SlotId, out var element, out var slot))
            {
                elementStyle = element?.Style;
                slotStyle = slot?.Style;
            }

            var layers = new[] { group.Style, region?.Style, module.Style, elementStyle, slotStyle };
            var theme = set.ResolveTheme();
            var themeDiff = theme.FontFamily != "Consolas" || theme.FontSize != 16
                            || theme.FontWeight != "Normal" || theme.Italic;
            if (!layers.Any(HasStyleValue) && !themeDiff)
            {
                result?.Add(prim);
                continue;
            }

            var style = HudStyleResolver.Resolve(theme, layers);
            var copy = prim.Clone();
            // 字体族/字重/斜体是安全的全局默认；颜色只跟随显式 style，避免覆盖 danger/warn。
            if (layers.Any(l => l?.FontFamily is not null) || themeDiff) copy.FontFamily = style.FontFamily;
            if (layers.Any(l => l?.FontWeight is not null) || themeDiff) copy.FontWeight = style.FontWeight;
            if (layers.Any(l => l?.Italic is not null) || themeDiff) copy.Italic = style.Italic;
            if (layers.Any(l => l?.FontSize is not null)) copy.FontSize = style.FontSize;
            else if (Math.Abs(theme.FontSize - 16) > 1e-9) copy.FontSize *= theme.FontSize / 16.0;
            if (layers.Any(l => l?.Color is not null))
                copy.Color = new HudColor(style.Color.R, style.Color.G, style.Color.B, copy.Color.A);
            if (layers.Any(l => l?.Opacity is not null))
                copy.Color = new HudColor(copy.Color.R, copy.Color.G, copy.Color.B,
                    (byte)Math.Clamp((int)Math.Round(copy.Color.A * style.Opacity), 0, 255));

            result ??= new List<HudPrim>(prims.Count);
            if (result.Count == 0)
            {
                var index = prims.IndexOf(prim);
                for (var i = 0; i < index; i++) result.Add(prims[i]);
            }
            result.Add(copy);
        }
        return result ?? prims;
    }

    private static bool HasStyleValue(HudStyleOverride? style) =>
        style is not null
        && (style.FontFamily is not null || style.FontSize is not null || style.FontWeight is not null
            || style.Italic is not null || style.Color is not null || style.Opacity is not null);
}
