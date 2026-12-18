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
    public int TickDirection { get; init; } = -1;
    public int LabelDirection { get; init; } = 1;
    public int ValueDirection { get; init; } = 1;
    public double LabelGapPx { get; init; } = 7;
    public double FontSize { get; init; } = 14;
    public string LabelFormat { get; init; } = "0";
    public HudAlign LabelAlign { get; init; } = HudAlign.Center;
    public double LineWidth { get; init; } = 1.6;
    public double TickLineWidth { get; init; } = 1.0;
    public HudColor Color { get; init; } = new(255, 255, 255);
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
        var valueDirection = spec.ValueDirection >= 0 ? 1 : -1;
        var items = new List<(double Depth, HudPrim Prim)>();

        double Norm(double a) => ((a % 360) + 360) % 360;
        bool Visible(double angle)
        {
            if (Math.Abs(sweep) >= 359.999) return true;
            var a = Norm(angle);
            if (sweep > 0) return Norm(a - Norm(start)) <= sweep + 1e-6;
            return Norm(Norm(start) - a) <= -sweep + 1e-6;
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
                    Color = Fade(spec.Color, Alpha(depth)),
                    Points = { (p0.X, p0.Y), (p1.X, p1.Y) },
                }));
            }
        }

        // --- ticks / labels ---
        var wrap = spec.Wrap > 1e-9 ? spec.Wrap : 0;
        var tickStep = spec.TickStep > 1e-9 ? spec.TickStep : 10;
        var curNorm = wrap > 0 ? ((spec.Value % wrap) + wrap) % wrap : spec.Value;
        var ticks = new List<(double Label, double Angle, bool Major)>();
        if (wrap > 0)
        {
            for (double t = 0; t < wrap - 1e-9 && ticks.Count < 720; t += tickStep)
            {
                if (Math.Abs(spec.AnglePerUnitDeg) < 1e-9 && t > 1e-9) break;
                var delta = ((t - curNorm + wrap * 0.5) % wrap + wrap) % wrap - wrap * 0.5;
                var angle = spec.CurrentAngleDeg + delta * anglePerUnit;
                if (!Visible(angle)) continue;
                var major = IsMultiple(t, spec.MajorTickStep > 0 ? spec.MajorTickStep : spec.LabelStep);
                ticks.Add((t, angle, major));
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
                if (!Visible(angle)) continue;
                var major = IsMultiple(t, spec.MajorTickStep > 0 ? spec.MajorTickStep : spec.LabelStep);
                ticks.Add((t, angle, major));
            }
        }
        foreach (var tick in ticks)
        {
            var p = Point(tick.Angle);
            var scale = SizeScale(p.Depth);
            var color = Fade(spec.Color, Alpha(p.Depth));
            if (spec.ShowTicks)
            {
                var len = (tick.Major ? spec.MajorTickLenPx : spec.TickLenPx) * scale;
                items.Add((p.Depth, new HudPrim
                {
                    ModuleId = spec.ModuleId,
                    SlotId = spec.SlotId + ".tick",
                    Kind = HudPrimKind.Line,
                    Width = Math.Max(0.5, spec.TickLineWidth * scale),
                    Color = color,
                    Points =
                    {
                        (p.X, p.Y),
                        (p.X + p.OutX * tickDirection * len, p.Y + p.OutY * tickDirection * len),
                    },
                }));
            }
            if (spec.ShowLabels && spec.LabelStep > 1e-9 && IsMultiple(tick.Label, spec.LabelStep))
            {
                var isCurrent = wrap > 0
                    ? Math.Abs(((tick.Label - curNorm + wrap * 0.5) % wrap + wrap) % wrap - wrap * 0.5) < 1e-6
                    : Math.Abs(tick.Label - spec.Value) < 1e-6;
                if (spec.HideCurrentLabel && isCurrent) continue;
                var labelOffset = (Math.Max(spec.MajorTickLenPx, spec.TickLenPx) + spec.LabelGapPx) * scale;
                items.Add((p.Depth, new HudPrim
                {
                    ModuleId = spec.ModuleId,
                    SlotId = spec.SlotId + ".label",
                    Kind = HudPrimKind.Text,
                    Text = tick.Label.ToString(spec.LabelFormat, CultureInfo.InvariantCulture),
                    Align = spec.LabelAlign,
                    FontSize = spec.FontSize * scale,
                    Color = color,
                    Points = { (p.X + p.OutX * labelDirection * labelOffset, p.Y + p.OutY * labelDirection * labelOffset) },
                }));
            }
        }

        // --- current value marker + box at CurrentAngleDeg ---
        if (spec.ShowValue && Visible(spec.CurrentAngleDeg))
        {
            var p = Point(spec.CurrentAngleDeg);
            var scale = SizeScale(p.Depth);
            var color = Fade(spec.Color, Alpha(p.Depth));
            var vx = p.X + p.OutX * valueDirection * spec.ValueGapPx * scale;
            var vy = p.Y + p.OutY * valueDirection * spec.ValueGapPx * scale;
            var fs = spec.ValueFontSize * scale;
            var text = spec.Value.ToString(spec.LabelFormat, CultureInfo.InvariantCulture);
            // small diamond marker on the ring point.
            var mr = Math.Max(2.5, spec.TickLineWidth * 2.0);
            items.Add((p.Depth, new HudPrim
            {
                ModuleId = spec.ModuleId, SlotId = spec.SlotId + ".marker", Kind = HudPrimKind.Polyline,
                Closed = true, Width = Math.Max(1.0, spec.LineWidth * 0.8), Color = color,
                Points = { (p.X, p.Y - mr), (p.X + mr, p.Y), (p.X, p.Y + mr), (p.X - mr, p.Y), (p.X, p.Y - mr) },
            }));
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
                    Closed = true, Width = spec.ValueBoxLineWidth * scale, Color = color,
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
