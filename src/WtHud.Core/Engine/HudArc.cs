// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using WtHud.Hud;

namespace WtHud.Engine;

public sealed class HudArcSpec
{
    public double CenterX { get; init; }
    public double CenterY { get; init; }
    public double RadiusPx { get; init; } = 48;
    public double StartDeg { get; init; } = -90;
    public double SweepDeg { get; init; } = 90;
    public double LineWidth { get; init; } = 1.2;
    public HudColor Color { get; init; } = new(255, 255, 255);
    public string ModuleId { get; init; } = "";
    public string SlotId { get; init; } = "";
}

/// <summary>
/// Curved tape: an arc with radial ticks, optional numeric labels, optional current-value box
/// and a centre caret. The current value sits at <see cref="CenterAngleDeg"/>; ticks scroll along
/// the arc. Positive AnglePerUnitDeg moves increasing values clockwise on screen, negative moves
/// them counter-clockwise (use negative for left/right tapes that should grow upward).
/// </summary>
public sealed class HudArcTapeSpec
{
    public double Value { get; init; }
    public double Min { get; init; } = double.MinValue;
    public double Max { get; init; } = double.MaxValue;
    /// <summary>Wrap period (e.g. 360 for heading degrees, 36 for heading/10); 0 = no wrap.</summary>
    public double Wrap { get; init; }
    public double CenterX { get; init; }
    public double CenterY { get; init; }
    public double RadiusPx { get; init; } = 200;
    public double CenterAngleDeg { get; init; } = -90;
    public double SweepAngleDeg { get; init; } = 120;
    public double AnglePerUnitDeg { get; init; } = 4;
    /// <summary>Non-linear value→angle mapping: 1 = linear; &lt;1 widens spacing near the centre and compresses the ends.</summary>
    public double AnglePower { get; init; } = 1.0;
    public double TickStep { get; init; } = 1;
    public double LabelStep { get; init; } = 3;
    public double MajorTickStep { get; init; } = 3;
    public double TickLenPx { get; init; } = 8;
    public double MajorTickLenPx { get; init; } = 14;
    public double TickDirection { get; init; } = 1;
    /// <summary>Direction for labels (defaults to TickDirection when 0). +1 outward, -1 inward.</summary>
    public int LabelDirection { get; init; }
    /// <summary>Direction for the current value readout (defaults to TickDirection when 0).</summary>
    public int ValueDirection { get; init; }
    /// <summary>Direction for the centre caret (defaults to TickDirection when 0).</summary>
    public int CenterMarkerDirection { get; init; }
    /// <summary>0..1: fade ticks/labels toward both arc ends (1 = fully transparent at ends).</summary>
    public double FadeEnds { get; init; }
    public double LabelGapPx { get; init; } = 8;
    public double FontSize { get; init; } = 14;
    public string LabelFormat { get; init; } = "0";
    public HudAlign LabelAlign { get; init; } = HudAlign.Center;
    public double LineWidth { get; init; } = 1.2;
    public double TickLineWidth { get; init; } = 1.0;
    public HudColor Color { get; init; } = new(255, 255, 255);
    public HudColor? ArcColor { get; init; }
    public HudColor? TickColor { get; init; }
    public HudColor? MajorTickColor { get; init; }
    public HudColor? LabelColor { get; init; }
    public HudColor? ValueColor { get; init; }
    public HudColor? ValueBoxColor { get; init; }
    public HudColor? CenterMarkerColor { get; init; }
    public string ModuleId { get; init; } = "";
    public string SlotId { get; init; } = "";
    public bool ShowArc { get; init; } = true;
    public bool ShowTicks { get; init; } = true;
    public bool ShowLabels { get; init; } = true;
    public bool ShowValue { get; init; } = true;
    public bool ValueBox { get; init; } = true;
    /// <summary>Skip numeric labels that would sit under the current-value box (default true).</summary>
    public bool HideCenterLabels { get; init; } = true;
    public string ValueText { get; init; } = "";
    public double ValueGapPx { get; init; } = 24;
    public double ValueFontSize { get; init; } = 18;
    public double ValueBoxLineWidth { get; init; } = 1.4;
    public bool ShowCenterMarker { get; init; }
    public double CenterMarkerSizePx { get; init; } = 10;
    public double CenterMarkerGapPx { get; init; } = 6;
}

public static partial class HudDraw
{
    public static void Arc(ICollection<HudPrim> prims, HudArcSpec spec)
    {
        if (spec.RadiusPx <= 0 || Math.Abs(spec.SweepDeg) < 0.01) return;
        prims.Add(new HudPrim
        {
            ModuleId = spec.ModuleId,
            SlotId = spec.SlotId,
            Kind = HudPrimKind.Arc,
            StartDeg = spec.StartDeg,
            SweepDeg = spec.SweepDeg,
            Radius = spec.RadiusPx,
            Width = spec.LineWidth,
            Color = spec.Color,
            Points = { (spec.CenterX, spec.CenterY) },
        });
    }

    public static void ArcTape(ICollection<HudPrim> prims, HudArcTapeSpec spec)
    {
        if (spec.RadiusPx <= 0 || Math.Abs(spec.SweepAngleDeg) < 0.01) return;
        var sweep = Math.Clamp(spec.SweepAngleDeg, -720, 720);
        var start = spec.CenterAngleDeg - sweep * 0.5;
        if (spec.ShowArc)
        {
            Arc(prims, new HudArcSpec
            {
                CenterX = spec.CenterX, CenterY = spec.CenterY, RadiusPx = spec.RadiusPx,
                StartDeg = start, SweepDeg = sweep, LineWidth = spec.LineWidth, Color = spec.ArcColor ?? spec.Color,
                ModuleId = spec.ModuleId, SlotId = spec.SlotId,
            });
        }
        var anglePerUnit = spec.AnglePerUnitDeg;
        if (Math.Abs(anglePerUnit) < 1e-9) anglePerUnit = 1;
        var anglePower = Math.Clamp(spec.AnglePower, 0.2, 4.0);
        var perUnitDirection = anglePerUnit >= 0 ? 1.0 : -1.0;
        var tickDirection = spec.TickDirection >= 0 ? 1 : -1;
        var labelDirection = spec.LabelDirection == 0 ? tickDirection : (spec.LabelDirection >= 0 ? 1 : -1);
        var valueDirection = spec.ValueDirection == 0 ? tickDirection : (spec.ValueDirection >= 0 ? 1 : -1);
        var markerDirection = spec.CenterMarkerDirection == 0 ? tickDirection : (spec.CenterMarkerDirection >= 0 ? 1 : -1);
        var fadeEnds = Math.Clamp(spec.FadeEnds, 0, 1);
        var halfSweep = Math.Abs(sweep) * 0.5;
        var wrap = spec.Wrap > 0 ? spec.Wrap : 0;
        var halfSpanValue = Math.Abs(sweep) * 0.5 / Math.Abs(anglePerUnit);
        var lo = spec.Value - halfSpanValue;
        var hi = spec.Value + halfSpanValue;
        if (wrap <= 0)
        {
            if (double.IsFinite(spec.Min)) lo = Math.Max(lo, spec.Min);
            if (double.IsFinite(spec.Max)) hi = Math.Min(hi, spec.Max);
        }
        var tickStep = spec.TickStep > 1e-9 ? spec.TickStep : 1;
        var first = Math.Floor((lo - 1e-9) / tickStep) * tickStep;
        var guard = 0;
        for (var raw = first; raw <= hi + tickStep * 0.25 + 1e-9 && guard < 600; raw += tickStep, guard++)
        {
            if (raw < lo - tickStep * 0.05) continue;
            double delta = raw - spec.Value;
            double labelValue = raw;
            if (wrap > 0)
            {
                while (delta > wrap * 0.5) delta -= wrap;
                while (delta < -wrap * 0.5) delta += wrap;
                labelValue = ((raw % wrap) + wrap) % wrap;
            }
            else if (raw < spec.Min - 1e-6 || raw > spec.Max + 1e-6)
            {
                continue;
            }
            if (Math.Abs(delta) > halfSpanValue + 1e-9) continue;
            var u = halfSpanValue > 1e-9 ? Math.Clamp(delta / halfSpanValue, -1, 1) : 0;
            var signedAngle = Math.Sign(sweep == 0 ? 1 : sweep) * perUnitDirection * halfSweep
                              * Math.Sign(u) * Math.Pow(Math.Abs(u), anglePower);
            var angleDeg = spec.CenterAngleDeg + signedAngle;
            if (Math.Abs(angleDeg - spec.CenterAngleDeg) > halfSweep + 0.001) continue;
            var angle = angleDeg * Math.PI / 180.0;
            var cos = Math.Cos(angle);
            var sin = Math.Sin(angle);
            var fade = 1.0 - fadeEnds * u * u;
            var isMajor = IsMultiple(labelValue, spec.MajorTickStep > 0 ? spec.MajorTickStep : spec.LabelStep);
            var tickColor = Fade(isMajor ? (spec.MajorTickColor ?? spec.TickColor ?? spec.Color) : (spec.TickColor ?? spec.Color), fade);
            var labelColor = Fade(spec.LabelColor ?? spec.Color, fade);
            var tickLen = isMajor ? spec.MajorTickLenPx : spec.TickLenPx;
            if (spec.ShowTicks)
            {
                var inner = spec.RadiusPx;
                var outer = spec.RadiusPx + tickDirection * tickLen;
                prims.Add(new HudPrim
                {
                    ModuleId = spec.ModuleId,
                    SlotId = spec.SlotId + ".tick",
                    Kind = HudPrimKind.Line,
                    Width = spec.TickLineWidth,
                    Color = tickColor,
                    Points =
                    {
                        (spec.CenterX + cos * inner, spec.CenterY + sin * inner),
                        (spec.CenterX + cos * outer, spec.CenterY + sin * outer),
                    },
                });
            }
            if (spec.ShowLabels && spec.LabelStep > 1e-9 && IsMultiple(labelValue, spec.LabelStep))
            {
                if (spec.ShowValue && spec.HideCenterLabels
                    && Math.Abs(signedAngle) * Math.PI / 180.0 < Math.Atan2(spec.ValueFontSize * 1.15, spec.RadiusPx))
                    continue;
                var labelRadius = spec.RadiusPx + labelDirection * (Math.Max(spec.MajorTickLenPx, spec.TickLenPx) + spec.LabelGapPx);
                var text = labelValue.ToString(spec.LabelFormat, CultureInfo.InvariantCulture);
                prims.Add(new HudPrim
                {
                    ModuleId = spec.ModuleId,
                    SlotId = spec.SlotId + ".label",
                    Kind = HudPrimKind.Text,
                    Text = text,
                    Align = spec.LabelAlign,
                    FontSize = spec.FontSize,
                    Color = labelColor,
                    Points = { (spec.CenterX + cos * labelRadius, spec.CenterY + sin * labelRadius) },
                });
            }
        }

        if (spec.ShowValue)
        {
            var valueText = !string.IsNullOrWhiteSpace(spec.ValueText)
                ? spec.ValueText
                : spec.Value.ToString(spec.LabelFormat, CultureInfo.InvariantCulture);
            if (!string.IsNullOrWhiteSpace(valueText))
            {
                var ca = spec.CenterAngleDeg * Math.PI / 180.0;
                var vx = spec.CenterX + Math.Cos(ca) * (spec.RadiusPx + valueDirection * spec.ValueGapPx);
                var vy = spec.CenterY + Math.Sin(ca) * (spec.RadiusPx + valueDirection * spec.ValueGapPx);
                prims.Add(new HudPrim
                {
                    ModuleId = spec.ModuleId,
                    SlotId = spec.SlotId + ".value",
                    Kind = HudPrimKind.Text,
                    Text = valueText,
                    Align = HudAlign.Center,
                    FontSize = spec.ValueFontSize,
                    FontWeight = "Bold",
                    Color = spec.ValueColor ?? spec.Color,
                    Points = { (vx, vy) },
                });
                if (spec.ValueBox)
                {
                    var fs = spec.ValueFontSize;
                    var halfW = Math.Max(fs * 0.62 * valueText.Length, fs * 2.0) * 0.5 + fs * 0.55;
                    var halfH = fs * 0.82 + fs * 0.25;
                    var cut = Math.Min(fs * 0.34, Math.Min(halfW, halfH) * 0.5);
                    prims.Add(new HudPrim
                    {
                        ModuleId = spec.ModuleId,
                        SlotId = spec.SlotId + ".valuebox",
                        Kind = HudPrimKind.Polyline,
                        Closed = true,
                        Width = spec.ValueBoxLineWidth,
                        Color = spec.ValueBoxColor ?? spec.Color,
                        Points =
                        {
                            (vx - halfW + cut, vy - halfH), (vx + halfW - cut, vy - halfH),
                            (vx + halfW, vy - halfH + cut), (vx + halfW, vy + halfH - cut),
                            (vx + halfW - cut, vy + halfH), (vx - halfW + cut, vy + halfH),
                            (vx - halfW, vy + halfH - cut), (vx - halfW, vy - halfH + cut),
                            (vx - halfW + cut, vy - halfH),
                        },
                    });
                }
            }
        }

        if (spec.ShowCenterMarker)
        {
            var baseR = spec.RadiusPx + markerDirection * (Math.Max(spec.MajorTickLenPx, spec.TickLenPx) + spec.CenterMarkerGapPx);
            var ca = spec.CenterAngleDeg * Math.PI / 180.0;
            var px = spec.CenterX + Math.Cos(ca) * baseR;
            var py = spec.CenterY + Math.Sin(ca) * baseR;
            var size = spec.CenterMarkerSizePx;
            // local caret points up; rotate so "up" points radially outward at centerAngle.
            var rot = ca + Math.PI / 2.0;
            var cosR = Math.Cos(rot);
            var sinR = Math.Sin(rot);
            (double X, double Y) Rot(double lx, double ly) => (px + lx * cosR - ly * sinR, py + lx * sinR + ly * cosR);
            var a = Rot(-size, 0);
            var b = Rot(0, -size * 0.95);
            var c = Rot(size, 0);
            prims.Add(new HudPrim
            {
                ModuleId = spec.ModuleId,
                SlotId = spec.SlotId + ".marker",
                Kind = HudPrimKind.Polyline,
                Closed = false,
                Width = spec.LineWidth * 1.15,
                Color = spec.CenterMarkerColor ?? spec.Color,
                Points = { a, b, c },
            });
        }
    }

    private static bool IsMultiple(double value, double step)
    {
        if (step <= 1e-9) return false;
        var q = value / step;
        return Math.Abs(q - Math.Round(q)) < 1e-5;
    }

    private static HudColor Fade(HudColor color, double factor) =>
        new(color.R, color.G, color.B, (byte)Math.Clamp(color.A * Math.Clamp(factor, 0, 1), 0, 255));
}
