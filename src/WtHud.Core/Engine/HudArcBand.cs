// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Hud;

namespace WtHud.Engine;

/// <summary>
/// Thick arc band with progress fill and threshold marks (wp8f's AA arc band / ring gauges).
/// Unlike Arc (thin centre-line stroke) or Gauge (needle dial), this draws a filled radial
/// band: track → min→value fill → optional coloured zones → ticks / threshold lines → value
/// marker. Angles: 0° = +X, 90° = down (screen coordinates), same as Arc/ArcTape.
/// </summary>
public sealed class HudArcBandSpec
{
    public double CenterX { get; init; }
    public double CenterY { get; init; }
    public double RadiusPx { get; init; } = 100;
    /// <summary>Radial thickness of the band (full width, px).</summary>
    public double ThicknessPx { get; init; } = 12;
    public double StartDeg { get; init; } = -90;
    public double SweepDeg { get; init; } = 360;

    public double Value { get; init; }
    public double Min { get; init; }
    public double Max { get; init; } = 100;

    /// <summary>false = fill from start→value; true = fill from the sweep end backwards.</summary>
    public bool FillFromEnd { get; init; }
    public bool ShowFill { get; init; } = true;
    public bool ShowTrack { get; init; } = true;
    public double LineWidth { get; init; } = 1;
    public HudColor Color { get; init; } = new(255, 255, 255);
    public HudColor? TrackColor { get; init; }
    public double TrackAlpha { get; init; } = 0.22;
    public HudColor? FillColor { get; init; }
    public double FillAlpha { get; init; } = 1;

    public IReadOnlyList<HudBarThreshold> Thresholds { get; init; } = Array.Empty<HudBarThreshold>();
    public IReadOnlyList<HudBarZone> Zones { get; init; } = Array.Empty<HudBarZone>();
    public IReadOnlyList<HudBarTick> Ticks { get; init; } = Array.Empty<HudBarTick>();
    public double ZoneAlpha { get; init; } = 0.35;
    public double ThresholdOvershootPx { get; init; } = 2;
    public double ThresholdLineWidth { get; init; } = 1;
    public double ThresholdFontSize { get; init; } = 11;
    public double ThresholdLabelGapPx { get; init; } = 4;
    public HudColor? ThresholdColor { get; init; }

    public double TickLenPx { get; init; } = 5;
    public HudBarTickSide TickSide { get; init; } = HudBarTickSide.Outside;
    public double TickLineWidth { get; init; } = 1;
    public double TickFontSize { get; init; } = 9;
    public HudColor? TickColor { get; init; }

    public bool ShowValueMarker { get; init; } = true;
    public HudColor? ValueMarkerColor { get; init; }
    public double ValueMarkerWidth { get; init; } = 1.2;
    public double ValueMarkerOvershootPx { get; init; } = 2;

    public bool ShowValue { get; init; }
    public string ValueText { get; init; } = "";
    public string ValueFormat { get; init; } = "0";
    public string Unit { get; init; } = "";
    public double ValueFontSize { get; init; } = 16;
    public HudColor? ValueColor { get; init; }
    /// <summary>true = readout just outside the band at the value angle; false = centred at the arc centre.</summary>
    public bool ValueAtMarker { get; init; }
    public double ValueGapPx { get; init; } = 4;

    public string FontFamily { get; init; } = "";
    public string ModuleId { get; init; } = "";
    public string SlotId { get; init; } = "";
}

public static partial class HudDraw
{
    private static void ArcBandArc(ICollection<HudPrim> prims, HudArcBandSpec s,
        double startDeg, double sweepDeg, double radiusPx, double widthPx, HudColor color, string suffix)
    {
        if (radiusPx <= 0 || widthPx <= 0.01 || color.A == 0 || Math.Abs(sweepDeg) < 0.01) return;
        // Full circles need a tiny gap: Direct2D open paths with identical end points can drop.
        if (Math.Abs(sweepDeg) >= 359.99) sweepDeg = Math.Sign(sweepDeg) * 359.99;
        prims.Add(new HudPrim
        {
            ModuleId = s.ModuleId,
            SlotId = s.SlotId + suffix,
            Kind = HudPrimKind.Arc,
            Points = { (s.CenterX, s.CenterY) },
            Radius = radiusPx,
            StartDeg = startDeg,
            SweepDeg = sweepDeg,
            Width = widthPx,
            Color = color,
        });
    }

    private static void ArcBandLine(ICollection<HudPrim> prims, HudArcBandSpec s,
        double ax, double ay, double bx, double by, HudColor color, double width, string suffix)
    {
        if (width <= 0.01 || color.A == 0) return;
        if (Math.Abs(bx - ax) < 0.01 && Math.Abs(by - ay) < 0.01) return;
        prims.Add(new HudPrim
        {
            ModuleId = s.ModuleId,
            SlotId = s.SlotId + suffix,
            Kind = HudPrimKind.Line,
            Width = width,
            Color = color,
            Points = { (ax, ay), (bx, by) },
        });
    }

    private static void ArcBandText(ICollection<HudPrim> prims, HudArcBandSpec s, string text,
        double x, double y, double fontSize, HudColor color, HudAlign align, string suffix)
    {
        if (string.IsNullOrEmpty(text) || color.A == 0) return;
        prims.Add(new HudPrim
        {
            ModuleId = s.ModuleId,
            SlotId = s.SlotId + suffix,
            Kind = HudPrimKind.Text,
            Text = text,
            Points = { (x, y) },
            FontFamily = string.IsNullOrWhiteSpace(s.FontFamily) ? "Consolas" : s.FontFamily,
            FontSize = Math.Max(1, fontSize),
            Align = align,
            Color = color,
        });
    }

    private static HudAlign RadialLabelAlign(double angleRad)
    {
        var c = Math.Cos(angleRad);
        return c >= 0.35 ? HudAlign.Left : c <= -0.35 ? HudAlign.Right : HudAlign.Center;
    }

    public static void ArcBand(ICollection<HudPrim> prims, HudArcBandSpec s)
    {
        if (s.RadiusPx <= 0 || s.ThicknessPx <= 0.01 || Math.Abs(s.SweepDeg) < 0.01) return;
        var baseColor = s.Color;
        var halfT = s.ThicknessPx * 0.5;
        var rOuter = s.RadiusPx + halfT;
        var rInner = Math.Max(0, s.RadiusPx - halfT);
        var ratio = BarRatio(s.Value, s.Min, s.Max);
        double AngleAt(double r) => s.StartDeg + s.SweepDeg * Math.Clamp(r, 0, 1);

        // 1) Optional low-alpha track band.
        if (s.ShowTrack)
        {
            var trackColor = s.TrackColor ?? ScaleAlpha(baseColor, s.TrackAlpha);
            if (trackColor.A > 0)
                ArcBandArc(prims, s, s.StartDeg, s.SweepDeg, s.RadiusPx, s.ThicknessPx, trackColor, ".track");
        }

        // 2) Fill from min end (or from the sweep end backwards).
        if (s.ShowFill && ratio > 0.0001)
        {
            var fillColor = ScaleAlpha(s.FillColor ?? baseColor, s.FillAlpha);
            var fillSweep = s.SweepDeg * ratio;
            if (s.FillFromEnd)
                ArcBandArc(prims, s, AngleAt(1), -fillSweep, s.RadiusPx, s.ThicknessPx, fillColor, ".fill");
            else
                ArcBandArc(prims, s, s.StartDeg, fillSweep, s.RadiusPx, s.ThicknessPx, fillColor, ".fill");
        }

        // 3) Coloured value zones overlay the band.
        foreach (var zone in s.Zones)
        {
            var r0 = Math.Clamp(Math.Min(zone.FromRatio, zone.ToRatio), 0, 1);
            var r1 = Math.Clamp(Math.Max(zone.FromRatio, zone.ToRatio), 0, 1);
            if (r1 - r0 < 0.0001) continue;
            var zc = ScaleAlpha(zone.Color ?? baseColor, zone.Alpha ?? s.ZoneAlpha);
            ArcBandArc(prims, s, AngleAt(r0), (r1 - r0) * s.SweepDeg, s.RadiusPx, s.ThicknessPx, zc, ".zone");
        }

        // 4) Short radial ticks.
        var tickColor = s.TickColor ?? baseColor;
        foreach (var tick in s.Ticks)
        {
            if (tick.Ratio < -0.001 || tick.Ratio > 1.001) continue;
            var rad = AngleAt(tick.Ratio) * Math.PI / 180.0;
            var cos = Math.Cos(rad);
            var sin = Math.Sin(rad);
            var len = Math.Max(0, s.TickLenPx);
            void Radial(double r0, double r1, string suffix) =>
                ArcBandLine(prims, s, s.CenterX + cos * r0, s.CenterY + sin * r0,
                    s.CenterX + cos * r1, s.CenterY + sin * r1, tickColor, s.TickLineWidth, suffix);
            if (s.TickSide is HudBarTickSide.Both or HudBarTickSide.Outside) Radial(rOuter, rOuter + len, ".tick");
            if (s.TickSide is HudBarTickSide.Both or HudBarTickSide.Inside) Radial(Math.Max(0, rInner - len), rInner, ".tick");
            if (!string.IsNullOrEmpty(tick.Label))
            {
                var gap = 3 + (s.TickSide is HudBarTickSide.Both or HudBarTickSide.Outside ? len : 0);
                ArcBandText(prims, s, tick.Label, s.CenterX + cos * (rOuter + gap), s.CenterY + sin * (rOuter + gap),
                    s.TickFontSize, tickColor, RadialLabelAlign(rad), ".tickText");
            }
        }

        // 5) Threshold radial marks across the band + optional labels.
        var tOvershoot = Math.Max(0, s.ThresholdOvershootPx);
        foreach (var threshold in s.Thresholds)
        {
            if (threshold.Ratio < -0.001 || threshold.Ratio > 1.001) continue;
            var rad = AngleAt(threshold.Ratio) * Math.PI / 180.0;
            var cos = Math.Cos(rad);
            var sin = Math.Sin(rad);
            var tc = threshold.Color ?? s.ThresholdColor ?? baseColor;
            ArcBandLine(prims, s, s.CenterX + cos * Math.Max(0, rInner - tOvershoot), s.CenterY + sin * Math.Max(0, rInner - tOvershoot),
                s.CenterX + cos * (rOuter + tOvershoot), s.CenterY + sin * (rOuter + tOvershoot), tc, s.ThresholdLineWidth, ".threshold");
            if (!string.IsNullOrEmpty(threshold.Label))
            {
                var gap = tOvershoot + s.ThresholdLabelGapPx;
                ArcBandText(prims, s, threshold.Label, s.CenterX + cos * (rOuter + gap), s.CenterY + sin * (rOuter + gap),
                    s.ThresholdFontSize, tc, RadialLabelAlign(rad), ".thresholdText");
            }
        }

        // 6) Current-value radial marker.
        if (s.ShowValueMarker)
        {
            var rad = AngleAt(ratio) * Math.PI / 180.0;
            var cos = Math.Cos(rad);
            var sin = Math.Sin(rad);
            var mc = s.ValueMarkerColor ?? s.FillColor ?? baseColor;
            var overshoot = Math.Max(0, s.ValueMarkerOvershootPx);
            ArcBandLine(prims, s, s.CenterX + cos * Math.Max(0, rInner - overshoot), s.CenterY + sin * Math.Max(0, rInner - overshoot),
                s.CenterX + cos * (rOuter + overshoot), s.CenterY + sin * (rOuter + overshoot), mc, s.ValueMarkerWidth, ".valueMarker");
        }

        // 7) Optional readout: centred at the arc centre by default, or outside at the value angle.
        if (s.ShowValue || !string.IsNullOrEmpty(s.ValueText))
        {
            var text = BarValueText(s.Value, s.ValueFormat, s.Unit, s.ValueText);
            var vc = s.ValueColor ?? s.FillColor ?? baseColor;
            if (s.ValueAtMarker)
            {
                var rad = AngleAt(ratio) * Math.PI / 180.0;
                var cos = Math.Cos(rad);
                var sin = Math.Sin(rad);
                var gap = Math.Max(0, s.ValueGapPx) + (s.ShowValueMarker ? Math.Max(0, s.ValueMarkerOvershootPx) : 0);
                ArcBandText(prims, s, text, s.CenterX + cos * (rOuter + gap), s.CenterY + sin * (rOuter + gap),
                    s.ValueFontSize, vc, RadialLabelAlign(rad), ".value");
            }
            else
            {
                ArcBandText(prims, s, text, s.CenterX, s.CenterY, s.ValueFontSize, vc, HudAlign.Center, ".value");
            }
        }
    }
}
