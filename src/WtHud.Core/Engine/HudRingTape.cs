// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using WtHud.Hud;

namespace WtHud.Engine;

/// <summary>
/// Upright pseudo-3D ring tape ("纵向立体圆环"). A circular tape standing in the YZ plane
/// (normal horizontal), with a depth→X projection controlled by <see cref="DeflectionPx"/>.
/// Visual angle convention: 0 = front centre (near), 90 = top, 180 = back centre (far),
/// 270 = bottom. Visible range is start→end in the signed direction: start &lt; end goes
/// forward (e.g. 0→180 = through top); start &gt; end goes the long/back way (e.g. 270→90
/// = bottom→back→top); a ±360 difference is a full ring.
/// </summary>
public sealed class HudRingTapeSpec
{
    public double Value { get; init; }
    public double Min { get; init; } = 0;
    public double Max { get; init; } = 360;
    public double Wrap { get; init; } = 360;
    public double CenterX { get; init; }
    public double CenterY { get; init; }
    public double RadiusPx { get; init; } = 192;
    /// <summary>Total horizontal span in pixels (+ right / - left; 0 = upright edge-on).</summary>
    public double DeflectionPx { get; init; } = 64;
    public double VisibleStartDeg { get; init; }
    public double VisibleEndDeg { get; init; } = 360;
    public double CurrentAngleDeg { get; init; } = 30;
    public double AnglePerUnitDeg { get; init; } = 1.0;
    public double TickStep { get; init; } = 15;
    public double LabelStep { get; init; } = 45;
    public double MajorTickStep { get; init; } = 45;
    public double TickLenPx { get; init; } = 9;
    public double MajorTickLenPx { get; init; } = 15;
    /// <summary>Emphasis (e.g. ±20° pitch) rung length; 0 = same as MajorTickLenPx.</summary>
    public double EmphasisTickLenPx { get; init; }
    public double MajorTickLineWidth { get; init; }
    public double EmphasisTickLineWidth { get; init; }
    /// <summary>Every abs multiple of this value is drawn as an emphasis rung; 0 = off.</summary>
    public double EmphasisTickStep { get; init; }
    /// <summary>Total strokes in an emphasis group (e.g. 4 at ±20°); 1 = single rung.</summary>
    public int EmphasisCount { get; init; } = 4;
    /// <summary>Angular spacing between strokes of one emphasis group (ring degrees).</summary>
    public double EmphasisGapDeg { get; init; } = 2.0;
    /// <summary>true: ticks are always horizontal (not rotated with the ring); false: radial ticks.</summary>
    public bool TickHorizontal { get; init; } = true;
    /// <summary>
    /// Tick orientation: "" = legacy TickHorizontal mode; "horizontal" | "radial" | "tangent" |
    /// "angle" (fixed screen angle <see cref="TickAngleDeg"/>; 0=right, 90=down). Overrides TickHorizontal.
    /// </summary>
    public string TickOrientation { get; init; } = "";
    /// <summary>Fixed tick line direction in screen degrees for TickOrientation="angle".</summary>
    public double TickAngleDeg { get; init; }
    /// <summary>radial: +1 outward / -1 inward; horizontal: +1 away from the vertical centreline / -1 toward it.</summary>
    public int TickDirection { get; init; } = 1;
    public int LabelDirection { get; init; } = 1;
    public int ValueDirection { get; init; } = 1;
    /// <summary>Angle where the fixed value box is anchored (NaN = CurrentAngleDeg). 180 = leftmost for +deflection.</summary>
    public double ValueAngleDeg { get; init; } = double.NaN;
    /// <summary>Extra screen-pixel nudge for the fixed value box after its angle/gap placement.</summary>
    public double ValueOffsetXPx { get; init; }
    public double ValueOffsetYPx { get; init; }
    public double LabelGapPx { get; init; } = 7;
    /// <summary>Optional explicit label distance from the ring point (px). &gt;0 overrides
    /// maxTickLen + LabelGapPx, so long emphasis rungs can keep labels closer to the ring.</summary>
    public double LabelOffsetPx { get; init; }
    public double FontSize { get; init; } = 14;
    public string LabelFormat { get; init; } = "0";
    public HudAlign LabelAlign { get; init; } = HudAlign.Center;
    public double LineWidth { get; init; } = 1.6;
    public double TickLineWidth { get; init; } = 1.0;
    public HudColor Color { get; init; } = new(255, 255, 255);
    public HudColor? SpineColor { get; init; }
    public HudColor? TickColor { get; init; }
    public HudColor? MajorTickColor { get; init; }
    public HudColor? EmphasisTickColor { get; init; }
    public HudColor? LabelColor { get; init; }
    public HudColor? MarkerColor { get; init; }
    public HudColor? ValueColor { get; init; }
    public HudColor? ValueBoxColor { get; init; }
    public string ModuleId { get; init; } = "";
    public string SlotId { get; init; } = "";
    public bool ShowSpine { get; init; } = true;
    public bool ShowTicks { get; init; } = true;
    public bool ShowLabels { get; init; } = true;
    public bool ShowValue { get; init; } = true;
    public bool ValueBox { get; init; } = true;
    public bool HideCurrentLabel { get; init; } = true;
    public double ValueGapPx { get; init; } = 28;
    public double ValueFontSize { get; init; } = 16;
    public double ValueBoxLineWidth { get; init; } = 1.4;
    /// <summary>0..0.6: near ticks/labels/line get larger, far ones smaller (ring X span stays DeflectionPx).</summary>
    public double Perspective { get; init; } = 0.25;
    /// <summary>0..1: far side alpha fades toward 1-FarFade.</summary>
    public double FarFade { get; init; } = 0.45;
    public bool Glow { get; init; }
    public double GlowWidth { get; init; } = 4.2;
    public double GlowAlpha { get; init; } = 0.16;
    public int GlowLayers { get; init; } = 2;
}

public static partial class HudDraw
{
    public static void RingTape(ICollection<HudPrim> prims, HudRingTapeSpec spec)
    {
        var radius = spec.RadiusPx;
        var deflection = spec.DeflectionPx;
        if (radius <= 0) return;
        var sweep = Math.Clamp(spec.VisibleEndDeg - spec.VisibleStartDeg, -360.0, 360.0);
        if (Math.Abs(sweep) < 0.01) return;
        var start = spec.VisibleStartDeg;
        var perspective = Math.Clamp(spec.Perspective, 0, 0.6);
        var farFade = Math.Clamp(spec.FarFade, 0, 1);
        var anglePerUnit = Math.Abs(spec.AnglePerUnitDeg) < 1e-9 ? 1.0 : spec.AnglePerUnitDeg;
        var tickDirection = spec.TickDirection >= 0 ? 1 : -1;
        var labelDirection = spec.LabelDirection >= 0 ? 1 : -1;
        var tickOrientation = (spec.TickOrientation ?? "").Trim().ToLowerInvariant();
        if (tickOrientation.Length == 0) tickOrientation = spec.TickHorizontal ? "horizontal" : "radial";
        var fixedAngleRad = spec.TickAngleDeg * Math.PI / 180.0;
        // Returns tick direction and label direction (unit vectors) for a point with the given
        // outward radial vector and depth, under the selected tick orientation.
        (double Dx, double Dy, double Lx, double Ly, HudAlign Align) TickVectors(
            double outX, double outY, double depth)
        {
            switch (tickOrientation)
            {
                case "horizontal":
                {
                    var hs = (depth >= 0 ? 1 : -1) * tickDirection;
                    var ls = (depth >= 0 ? 1 : -1) * labelDirection;
                    return (hs, 0, ls, 0, ls < 0 ? HudAlign.Right : HudAlign.Left);
                }
                case "tangent":
                    return (-outY * tickDirection, outX * tickDirection,
                        -outY * labelDirection, outX * labelDirection, spec.LabelAlign);
                case "angle":
                {
                    var cx = Math.Cos(fixedAngleRad);
                    var sy = Math.Sin(fixedAngleRad);
                    var lx = cx * labelDirection;
                    var ly = sy * labelDirection;
                    var al = Math.Abs(lx) < 0.2 ? HudAlign.Center : lx < 0 ? HudAlign.Right : HudAlign.Left;
                    return (cx * tickDirection, sy * tickDirection, lx, ly, al);
                }
                default: // radial
                    return (outX * tickDirection, outY * tickDirection,
                        outX * labelDirection, outY * labelDirection, spec.LabelAlign);
            }
        }
        var valueDirection = spec.ValueDirection >= 0 ? 1 : -1;
        var valueAngle = double.IsNaN(spec.ValueAngleDeg) ? spec.CurrentAngleDeg : spec.ValueAngleDeg;
        var emphasisLen = spec.EmphasisTickLenPx > 0 ? spec.EmphasisTickLenPx : spec.MajorTickLenPx;
        var maxTickLen = Math.Max(spec.TickLenPx, Math.Max(spec.MajorTickLenPx, emphasisLen));
        var majorLineWidth = spec.MajorTickLineWidth > 0 ? spec.MajorTickLineWidth : spec.TickLineWidth;
        var emphasisLineWidth = spec.EmphasisTickLineWidth > 0 ? spec.EmphasisTickLineWidth : spec.TickLineWidth * 1.6;
        var items = new List<(double Depth, HudPrim Prim)>();

        double Norm(double a) => ((a % 360) + 360) % 360;
        bool Visible(double angle)
        {
            if (Math.Abs(sweep) >= 359.999) return true;
            var a = Norm(angle);
            if (sweep > 0) return Norm(a - Norm(start)) <= sweep + 1e-6;
            return Norm(Norm(start) - a) <= -sweep + 1e-6;
        }
        // For a non-wrapping tape (wrap=0) the value→angle map is used without
        // modulo: a tick may only appear in the single visible angle window.
        // Using the modular check here would alias every 360°/anglePerUnit values
        // (e.g. speed ticks 0, 450, 900, 1350, 1800 all landing on the left arc).
        bool VisibleRaw(double angle)
        {
            if (Math.Abs(sweep) >= 359.999) return true;
            if (sweep > 0) return angle >= start - 1e-6 && angle <= start + sweep + 1e-6;
            return angle <= start + 1e-6 && angle >= start + sweep - 1e-6;
        }
        (double X, double Y, double Depth, double OutX, double OutY) Point(double angle)
        {
            var r = angle * Math.PI / 180.0;
            var x = spec.CenterX + deflection * 0.5 * Math.Cos(r);
            var y = spec.CenterY - radius * Math.Sin(r);
            var dx = x - spec.CenterX;
            var dy = y - spec.CenterY;
            var len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 1e-6)
            {
                dx = Math.Cos(r);
                dy = -Math.Sin(r);
                len = 1;
            }
            return (x, y, Math.Cos(r), dx / len, dy / len);
        }
        double SizeScale(double depth) => Math.Clamp(1 + perspective * depth, 0.25, 2.0);
        double Alpha(double depth) => 1.0 - farFade * ((1.0 - depth) * 0.5);
        HudColor Fade(HudColor c, double factor) =>
            new(c.R, c.G, c.B, (byte)Math.Clamp(c.A * Math.Clamp(factor, 0, 1), 0, 255));

        // --- spine (segmented so near side can be thicker/brighter than far) ---
        if (spec.ShowSpine)
        {
            var n = Math.Max(12, (int)Math.Ceiling(Math.Abs(sweep) / 2.0));
            for (var i = 0; i < n; i++)
            {
                var a0 = start + sweep * i / n;
                var a1 = start + sweep * (i + 1) / n;
                var p0 = Point(a0);
                var p1 = Point(a1);
                var depth = Math.Cos((a0 + a1) * 0.5 * Math.PI / 180.0);
                var scale = SizeScale(depth);
                items.Add((depth, new HudPrim
                {
                    ModuleId = spec.ModuleId,
                    SlotId = spec.SlotId + ".spine",
                    Kind = HudPrimKind.Line,
                    Width = Math.Max(0.5, spec.LineWidth * scale),
                    Color = Fade(spec.SpineColor ?? spec.Color, Alpha(depth)),
                    Points = { (p0.X, p0.Y), (p1.X, p1.Y) },
                }));
            }
        }

        // --- ticks / labels ---
        var wrap = spec.Wrap > 1e-9 ? spec.Wrap : 0;
        var tickStep = spec.TickStep > 1e-9 ? spec.TickStep : 10;
        var curNorm = wrap > 0 ? ((spec.Value % wrap) + wrap) % wrap : spec.Value;
        bool IsEmphasis(double v) => spec.EmphasisTickStep > 1e-9 && Math.Abs(v) > 1e-6
                                      && IsMultiple(v, spec.EmphasisTickStep);
        int KindOf(double v) => IsEmphasis(v) ? 2
            : IsMultiple(v, spec.MajorTickStep > 0 ? spec.MajorTickStep : spec.LabelStep) ? 1 : 0;
        var ticks = new List<(double Label, double Angle, int Kind)>();
        if (wrap > 0)
        {
            for (double t = 0; t < wrap - 1e-9 && ticks.Count < 720; t += tickStep)
            {
                if (Math.Abs(spec.AnglePerUnitDeg) < 1e-9 && t > 1e-9) break;
                var delta = ((t - curNorm + wrap * 0.5) % wrap + wrap) % wrap - wrap * 0.5;
                var angle = spec.CurrentAngleDeg + delta * anglePerUnit;
                if (!Visible(angle)) continue;
                ticks.Add((t, angle, KindOf(t)));
            }
        }
        else
        {
            var span = 360.0 / Math.Max(1e-6, Math.Abs(anglePerUnit));
            var lo = double.IsFinite(spec.Min) ? spec.Min : spec.Value - span;
            var hi = double.IsFinite(spec.Max) ? spec.Max : spec.Value + span;
            var first = Math.Ceiling(lo / tickStep - 1e-9) * tickStep;
            for (double t = first; t <= hi + tickStep * 0.25 + 1e-9 && ticks.Count < 720; t += tickStep)
            {
                if (t < spec.Min - 1e-6 || t > spec.Max + 1e-6) continue;
                var angle = spec.CurrentAngleDeg + (t - spec.Value) * anglePerUnit;
                if (!VisibleRaw(angle)) continue;
                ticks.Add((t, angle, KindOf(t)));
            }
        }
        // Horizontal ticks on a tall narrow ring bunch up near the top/bottom apex:
        // consecutive values can be only ~1px apart in Y there, so their strokes overlap
        // even when they point outward. Thin minor ticks automatically: keep every
        // major/labelled tick, and drop a minor tick only if the same side already has an
        // accepted tick within 3px vertically. Dense scales stay dense everywhere else.
        if (tickOrientation == "horizontal" && ticks.Count > 2)
        {
            var kept = new List<(double Label, double Angle, int Kind)>();
            var accepted = new List<(double Angle, bool Right)>();
            foreach (var tick in ticks.OrderBy(t => Norm(t.Angle)))
            {
                var important = tick.Kind > 0
                    || (spec.ShowLabels && spec.LabelStep > 1e-9 && IsMultiple(tick.Label, spec.LabelStep));
                var probe = Point(tick.Angle);
                var right = probe.Depth >= 0;
                if (!important && accepted.Any(a =>
                        a.Right == right
                        && Math.Abs(Point(a.Angle).Y - probe.Y) < 3.0))
                    continue;
                kept.Add(tick);
                accepted.Add((tick.Angle, right));
            }
            ticks = kept;
        }
        foreach (var tick in ticks)
        {
            var p = Point(tick.Angle);
            var scale = SizeScale(p.Depth);
            var color = Fade(spec.LabelColor ?? spec.Color, Alpha(p.Depth));
            if (spec.ShowTicks)
            {
                void EmitTick(double angle, int kind)
                {
                    var q = Point(angle);
                    var qs = SizeScale(q.Depth);
                    var len = (kind == 2 ? emphasisLen : kind == 1 ? spec.MajorTickLenPx : spec.TickLenPx) * qs;
                    var width = (kind == 2 ? emphasisLineWidth : kind == 1 ? majorLineWidth : spec.TickLineWidth) * qs;
                    var dir = TickVectors(q.OutX, q.OutY, q.Depth);
                    items.Add((q.Depth, new HudPrim
                    {
                        ModuleId = spec.ModuleId,
                        SlotId = spec.SlotId + (kind == 2 ? ".emphasis" : ".tick"),
                        Kind = HudPrimKind.Line,
                        Width = Math.Max(0.5, width),
                        Color = Fade(kind == 2 ? (spec.EmphasisTickColor ?? spec.Color)
                            : kind == 1 ? (spec.MajorTickColor ?? spec.TickColor ?? spec.Color)
                            : (spec.TickColor ?? spec.Color), Alpha(q.Depth)),
                        Points =
                        {
                            (q.X, q.Y),
                            (q.X + dir.Dx * len, q.Y + dir.Dy * len),
                        },
                    }));
                }
                if (tick.Kind == 2 && spec.EmphasisCount > 1)
                {
                    // A stylised cluster of parallel radial rungs around an emphasis value
                    // (e.g. the 4 strokes around ±20 in the reference pitch ladder).
                    var count = Math.Clamp(spec.EmphasisCount, 1, 9);
                    var gap = spec.EmphasisGapDeg;
                    for (var ci = 0; ci < count; ci++)
                    {
                        var a = tick.Angle + (ci - (count - 1) * 0.5) * gap;
                        if (Visible(a)) EmitTick(a, 2);
                    }
                }
                else
                {
                    EmitTick(tick.Angle, tick.Kind);
                }
            }
            if (spec.ShowLabels && spec.LabelStep > 1e-9 && IsMultiple(tick.Label, spec.LabelStep))
            {
                static double AngleDiff(double a, double b) => ((a - b + 540) % 360 + 360) % 360 - 180;
                var nearCurrent = Math.Abs(AngleDiff(tick.Angle, spec.CurrentAngleDeg)) < 2.0;
                var nearValueBox = Math.Abs(AngleDiff(tick.Angle, valueAngle)) < 2.0;
                if (spec.HideCurrentLabel && (nearCurrent || nearValueBox)) continue;
                var labelOffset = (spec.LabelOffsetPx > 1e-6 ? spec.LabelOffsetPx : maxTickLen + spec.LabelGapPx) * scale;
                var labelDir = TickVectors(p.OutX, p.OutY, p.Depth);
                var labelX = p.X + labelDir.Lx * labelOffset;
                var labelY = p.Y + labelDir.Ly * labelOffset;
                var labelAlign = labelDir.Align;
                items.Add((p.Depth, new HudPrim
                {
                    ModuleId = spec.ModuleId,
                    SlotId = spec.SlotId + ".label",
                    Kind = HudPrimKind.Text,
                    Text = tick.Label.ToString(spec.LabelFormat, CultureInfo.InvariantCulture),
                    Align = labelAlign,
                    FontSize = spec.FontSize * scale,
                    Color = color,
                    Points = { (labelX, labelY) },
                }));
            }
        }

        // --- current value marker on the ring (CurrentAngleDeg) and fixed readout box
        // (ValueAngleDeg; default = CurrentAngleDeg; preset uses 180° = leftmost) ---
        if (spec.ShowValue)
        {
            if (Visible(spec.CurrentAngleDeg))
            {
                var mp = Point(spec.CurrentAngleDeg);
                var mr = Math.Max(2.5, spec.TickLineWidth * 2.0);
                items.Add((mp.Depth, new HudPrim
                {
                    ModuleId = spec.ModuleId, SlotId = spec.SlotId + ".marker", Kind = HudPrimKind.Polyline,
                    Closed = true, Width = Math.Max(1.0, spec.LineWidth * 0.8),
                    Color = Fade(spec.MarkerColor ?? spec.Color, Alpha(mp.Depth)),
                    Points = { (mp.X, mp.Y - mr), (mp.X + mr, mp.Y), (mp.X, mp.Y + mr), (mp.X - mr, mp.Y), (mp.X, mp.Y - mr) },
                }));
            }
            // The fixed readout is deliberately NOT depth-scaled / depth-faded: at 180° it
            // sits at the far-left of the ring and must stay readable.
            var p = Point(valueAngle);
            var color = Fade(spec.ValueColor ?? spec.Color, 1.0);
            var boxColor = Fade(spec.ValueBoxColor ?? spec.Color, 1.0);
            var vx = p.X + p.OutX * valueDirection * spec.ValueGapPx + spec.ValueOffsetXPx;
            var vy = p.Y + p.OutY * valueDirection * spec.ValueGapPx + spec.ValueOffsetYPx;
            var fs = spec.ValueFontSize;
            var text = spec.Value.ToString(spec.LabelFormat, CultureInfo.InvariantCulture);
            items.Add((p.Depth, new HudPrim
            {
                ModuleId = spec.ModuleId, SlotId = spec.SlotId + ".value", Kind = HudPrimKind.Text,
                Text = text, Align = HudAlign.Center, FontSize = fs, FontWeight = "Bold", Color = color,
                Points = { (vx, vy) },
            }));
            if (spec.ValueBox)
            {
                var halfW = Math.Max(fs * 0.62 * text.Length, fs * 2.0) * 0.5 + fs * 0.55;
                var halfH = fs * 0.82 + fs * 0.25;
                var cut = Math.Min(fs * 0.34, Math.Min(halfW, halfH) * 0.5);
                items.Add((p.Depth, new HudPrim
                {
                    ModuleId = spec.ModuleId, SlotId = spec.SlotId + ".valuebox", Kind = HudPrimKind.Polyline,
                    Closed = true, Width = spec.ValueBoxLineWidth, Color = boxColor,
                    Points =
                    {
                        (vx - halfW + cut, vy - halfH), (vx + halfW - cut, vy - halfH),
                        (vx + halfW, vy - halfH + cut), (vx + halfW, vy + halfH - cut),
                        (vx + halfW - cut, vy + halfH), (vx - halfW + cut, vy + halfH),
                        (vx - halfW, vy + halfH - cut), (vx - halfW, vy - halfH + cut),
                        (vx - halfW + cut, vy - halfH),
                    },
                }));
            }
        }

        items.Sort((a, b) => a.Depth.CompareTo(b.Depth));
        if (spec.Glow)
        {
            var layers = Math.Clamp(spec.GlowLayers, 1, 4);
            var widthMult = Math.Clamp(spec.GlowWidth, 1.2, 12.0);
            var glowAlpha = Math.Clamp(spec.GlowAlpha, 0.01, 0.8);
            for (var layer = layers; layer >= 1; layer--)
            {
                var t = layer / (double)layers;
                var factor = 1.0 + (widthMult - 1.0) * t;
                foreach (var (_, prim) in items)
                {
                    if (prim.Kind == HudPrimKind.Text || prim.Filled) continue;
                    var g = prim.Clone();
                    g.Width = Math.Max(0.5, prim.Width * factor);
                    g.Color = Fade(prim.Color, glowAlpha * (layer == layers ? 0.55 : 1.0));
                    prims.Add(g);
                }
            }
        }
        foreach (var (_, prim) in items) prims.Add(prim);
    }
}
