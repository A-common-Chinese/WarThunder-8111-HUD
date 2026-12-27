// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Customization;
using WtHud.Hud;

namespace WtHud.Engine;

public readonly record struct HudAnimationTransform(
    double OffsetXDeg, double OffsetYDeg, double Scale, double Opacity)
{
    public static readonly HudAnimationTransform Identity = new(0, 0, 1, 1);
}

/// <summary>
/// Resolves HudUnit.AnimationId against the shared animation presets (blink/pulse/keyframes)
/// and applies the result to the primitives produced for that unit.
/// </summary>
public static class HudAnimate
{
    public static HudAnimationTransform Evaluate(string? animationId, HudPresentationContext context) =>
        EvaluateSpec(HudAnimationPresets.Create(animationId), context);

    private static HudAnimationTransform EvaluateSpec(HudAnimationSpec? spec, HudPresentationContext context)
    {
        if (spec is null) return HudAnimationTransform.Identity;
        if (!string.IsNullOrWhiteSpace(spec.Condition))
        {
            if (context.Eval is null) return new HudAnimationTransform(0, 0, 1, 0);
            try
            {
                var enabled = HudExpression.CompileCached(spec.Condition, context.Eval.Variables?.Keys)
                    .Evaluate(context.Eval).AsBool();
                if (!enabled) return new HudAnimationTransform(0, 0, 1, 0);
            }
            catch (HudExpressionException)
            {
                return new HudAnimationTransform(0, 0, 1, 0);
            }
        }

        var time = context.AnimationTimeSeconds ?? Environment.TickCount64 / 1000.0;
        if (spec.Keyframes.Count > 0)
        {
            var frames = spec.Keyframes;
            var duration = frames.Max(f => f.Time);
            if (duration <= 0.001) return HudAnimationTransform.Identity;
            var t = time % duration;
            var prev = frames[0];
            var next = frames[^1];
            foreach (var frame in frames)
            {
                if (frame.Time <= t) prev = frame;
                if (frame.Time >= t) { next = frame; break; }
            }
            var span = Math.Max(0.0001, next.Time - prev.Time);
            var k = Math.Clamp((t - prev.Time) / span, 0, 1);
            return new HudAnimationTransform(
                prev.X + (next.X - prev.X) * k,
                prev.Y + (next.Y - prev.Y) * k,
                prev.Scale + (next.Scale - prev.Scale) * k,
                prev.Opacity + (next.Opacity - prev.Opacity) * k);
        }

        if (string.IsNullOrEmpty(spec.Mode) || spec.Mode.Equals("none", StringComparison.OrdinalIgnoreCase))
            return HudAnimationTransform.Identity;
        var phaseTime = time * Math.Max(0.01, spec.Speed);
        var phase = spec.Mode.Equals("blink", StringComparison.OrdinalIgnoreCase)
            ? (phaseTime % 2.0 < 1.0 ? 1.0 : 0.0)
            : 0.5 + 0.5 * Math.Sin(phaseTime * Math.PI * 2.0);
        var opacity = Math.Clamp(spec.Min + (spec.Max - spec.Min) * phase, 0, 1);
        return new HudAnimationTransform(0, 0, 1, opacity);
    }

    public static void Apply(List<HudPrim> prims, HudUnit unit, HudPresentationContext context)
    {
        if (prims.Count == 0) return;
        // Optional gate: only animate while the expression is true; when false the unit stays
        // steady (visible as-is). Unlike animationCondition (which hides the unit), this is for
        // "blink only when an alert is active" behaviour.
        if (unit.Data.TryGetValue("animationGate", out var gate) && !string.IsNullOrWhiteSpace(gate.AsText()))
        {
            if (context.Eval is null) return;
            try
            {
                if (!HudExpression.CompileCached(gate.AsText(), context.Eval.Variables?.Keys)
                        .Evaluate(context.Eval).AsBool()) return;
            }
            catch (HudExpressionException) { return; }
        }
        HudAnimationSpec? spec;
        if (!string.IsNullOrWhiteSpace(unit.AnimationId))
            spec = HudAnimationPresets.Create(unit.AnimationId);
        else
            spec = CustomSpec(unit);
        if (spec is null) return;
        // Dynamic overlay animation (e.g. terrain-impact Cross): optional data expressions driven
        // by live runtime variables.  animationSteadyExpression=true keeps the unit fully lit
        // (no blink); animationSpeedExpression overrides the blink speed (HudAnimate Speed units:
        // one blink cycle = 2 / Speed seconds).
        if (unit.Data.TryGetValue("animationSteadyExpression", out var steadyExpr)
            && !string.IsNullOrWhiteSpace(steadyExpr.AsText()) && context.Eval is not null)
        {
            try
            {
                if (HudExpression.CompileCached(steadyExpr.AsText(), context.Eval.Variables?.Keys)
                        .Evaluate(context.Eval).AsBool()) return;
            }
            catch (HudExpressionException) { }
        }
        if (unit.Data.TryGetValue("animationSpeedExpression", out var speedExpr)
            && !string.IsNullOrWhiteSpace(speedExpr.AsText()) && context.Eval is not null)
        {
            try
            {
                double dynamicSpeed = HudExpression.CompileCached(speedExpr.AsText(), context.Eval.Variables?.Keys)
                    .Evaluate(context.Eval).AsNumber();
                if (double.IsFinite(dynamicSpeed) && dynamicSpeed > 0)
                    spec.Speed = Math.Clamp(dynamicSpeed, 0.01, 60.0);
            }
            catch (HudExpressionException) { }
        }
        var transform = EvaluateSpec(spec, context);
        if (transform.Opacity <= 0)
        {
            prims.Clear();
            return;
        }
        if (Math.Abs(transform.OffsetXDeg) < 1e-9 && Math.Abs(transform.OffsetYDeg) < 1e-9
            && Math.Abs(transform.Scale - 1) < 1e-9 && transform.Opacity >= 0.999)
            return;
        var dx = transform.OffsetXDeg * context.PxPerDeg;
        var dy = transform.OffsetYDeg * context.PxPerDeg;
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (var prim in prims)
            foreach (var (px, py) in prim.Points)
            {
                minX = Math.Min(minX, px); minY = Math.Min(minY, py);
                maxX = Math.Max(maxX, px); maxY = Math.Max(maxY, py);
            }
        var hasBounds = minX <= maxX;
        var cx = hasBounds ? (minX + maxX) * 0.5 : 0;
        var cy = hasBounds ? (minY + maxY) * 0.5 : 0;
        foreach (var prim in prims)
        {
            for (var i = 0; i < prim.Points.Count; i++)
            {
                var (px, py) = prim.Points[i];
                prim.Points[i] = (cx + (px - cx) * transform.Scale + dx,
                    cy + (py - cy) * transform.Scale + dy);
            }
            prim.Radius *= transform.Scale;
            prim.Width *= transform.Scale;
            prim.FontSize *= transform.Scale;
            var c = prim.Color;
            prim.Color = new HudColor(c.R, c.G, c.B,
                (byte)Math.Clamp((int)(c.A * transform.Opacity), 0, 255));
        }
    }

    private static HudAnimationSpec? CustomSpec(HudUnit unit)
    {
        if (!unit.Data.TryGetValue("animationMode", out var mode) || string.IsNullOrWhiteSpace(mode.AsText()))
            return null;
        var spec = new HudAnimationSpec
        {
            Mode = mode.AsText(),
            Speed = unit.Data.TryGetValue("animationSpeed", out var speed) ? speed.AsNumber() : 1.0,
            Min = unit.Data.TryGetValue("animationMin", out var min) ? min.AsNumber() : 0.2,
            Max = unit.Data.TryGetValue("animationMax", out var max) ? max.AsNumber() : 1.0,
            Condition = unit.Data.TryGetValue("animationCondition", out var cond) ? cond.AsText() : null,
        };
        return spec.Mode.Equals("none", StringComparison.OrdinalIgnoreCase) ? null : spec;
    }
}
