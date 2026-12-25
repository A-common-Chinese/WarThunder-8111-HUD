// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Hud;

namespace WtHud.Engine;

public enum HudBarTickSide
{
    Both,
    Outside,
    Inside,
}

/// <summary>A line across the bar at Ratio (0..1); optional colour and label.</summary>
public sealed record HudBarThreshold(double Ratio, HudColor? Color, string Label);

/// <summary>A coloured band between two ratios (0..1) inside the bar.</summary>
public sealed record HudBarZone(double FromRatio, double ToRatio, HudColor? Color, double? Alpha);

/// <summary>A short tick at Ratio (0..1); optional label.</summary>
public sealed record HudBarTick(double Ratio, string Label);

/// <summary>
/// Threshold bar (VoidMei MarkedGauge / wp8f miniHUD bars): a hollow vertical or horizontal
/// track filled from min→value, with optional threshold lines, coloured zones, ticks, a value
/// marker and readout.  Drawn with existing HudPrim kinds (Polyline/Line/Text) so preview,
/// overlay, glow and animation work unchanged.
/// </summary>
public sealed class HudBarSpec
{
    public bool Vertical { get; init; } = true;
    public double CenterX { get; init; }
    public double CenterY { get; init; }
    public double LengthPx { get; init; } = 100;
    public double ThicknessPx { get; init; } = 10;

    public double Value { get; init; }
    public double Min { get; init; }
    public double Max { get; init; } = 100;

    /// <summary>false = fill upward for vertical (left→right for horizontal); true = from the other end.</summary>
    public bool FillFromEnd { get; init; }
    public bool ShowFill { get; init; } = true;
    public bool ShowTrack { get; init; } = true;
    public double LineWidth { get; init; } = 1;
    public HudColor Color { get; init; } = new(255, 255, 255);
    public HudColor? TrackColor { get; init; }
    public double TrackAlpha { get; init; }
    public HudColor? BorderColor { get; init; }
    public HudColor? FillColor { get; init; }
    public double FillAlpha { get; init; } = 1;

    public IReadOnlyList<HudBarThreshold> Thresholds { get; init; } = Array.Empty<HudBarThreshold>();
    public IReadOnlyList<HudBarZone> Zones { get; init; } = Array.Empty<HudBarZone>();
    public IReadOnlyList<HudBarTick> Ticks { get; init; } = Array.Empty<HudBarTick>();
    public double ThresholdOvershootPx { get; init; } = 2;
    public double ThresholdLineWidth { get; init; } = 1;
    public double ThresholdFontSize { get; init; } = 11;
    public double ThresholdLabelGapPx { get; init; } = 4;
    public HudColor? ThresholdColor { get; init; }

    public double TickLenPx { get; init; } = 5;
    public HudBarTickSide TickSide { get; init; } = HudBarTickSide.Both;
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
    public double ValueFontSize { get; init; } = 14;
    public HudColor? ValueColor { get; init; }
    public double ValueGapPx { get; init; } = 4;
    /// <summary>true = readout at the fill edge (VoidMei); false = at the max end (fixed).</summary>
    public bool ValueAtMarker { get; init; } = true;

    public string FontFamily { get; init; } = "";
    public string ModuleId { get; init; } = "";
    public string SlotId { get; init; } = "";
}

public static partial class HudDraw
{
    private static HudColor ScaleAlpha(HudColor c, double alpha) =>
        new(c.R, c.G, c.B, (byte)Math.Clamp((int)Math.Round(c.A * Math.Clamp(alpha, 0, 1)), 0, 255));

    private static double BarRatio(double value, double min, double max)
    {
        if (double.IsNaN(value) || double.IsInfinity(value)) return 0;
        if (max <= min) return value >= max ? 1 : 0;
        return Math.Clamp((value - min) / (max - min), 0, 1);
    }

    private static void BarRect(ICollection<HudPrim> prims, HudBarSpec s, double x0, double y0,
        double x1, double y1, HudColor color, bool filled, double width, string suffix)
    {
        if (x1 - x0 <= 0.01 || y1 - y0 <= 0.01 || color.A == 0) return;
        prims.Add(new HudPrim
        {
            ModuleId = s.ModuleId,
            SlotId = s.SlotId + suffix,
            Kind = HudPrimKind.Polyline,
            Width = width,
            Color = color,
            Filled = filled,
            Closed = true,
            Points =
            {
                (x0, y0), (x1, y0), (x1, y1), (x0, y1),
            },
        });
    }

    private static void BarLine(ICollection<HudPrim> prims, HudBarSpec s, double x0, double y0,
        double x1, double y1, HudColor color, double width, string suffix)
    {
        if (NumberIsTiny(width) || color.A == 0) return;
        if (Math.Abs(x1 - x0) < 0.01 && Math.Abs(y1 - y0) < 0.01) return;
        prims.Add(new HudPrim
        {
            ModuleId = s.ModuleId,
            SlotId = s.SlotId + suffix,
            Kind = HudPrimKind.Line,
            Width = width,
            Color = color,
            Points = { (x0, y0), (x1, y1) },
        });
    }

    private static bool NumberIsTiny(double value) => Math.Abs(value) < 0.001;

    private static string BarValueText(double value, string format, string unit, string custom)
    {
        if (!string.IsNullOrEmpty(custom)) return custom;
        var text = value.ToString(string.IsNullOrWhiteSpace(format) ? "0" : format,
            System.Globalization.CultureInfo.InvariantCulture);
        if (string.IsNullOrWhiteSpace(unit)) return text;
        // Percent/degree readouts look wrong as "25 %" / "12 °"; other units get a space ("450 KM/H").
        var tight = unit.StartsWith('%') || unit.StartsWith('°') || unit.StartsWith("°");
        return text + (tight ? "" : " ") + unit;
    }

    private static void BarText(ICollection<HudPrim> prims, HudBarSpec s, string text, double x, double y,
        double fontSize, HudColor color, HudAlign align, string suffix)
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

    /// <summary>
    /// Draws a threshold bar centred at spec.CenterX/CenterY. Vertical bars fill bottom→top
    /// (or top→bottom when FillFromEnd); horizontal bars fill left→right (or right→left).
    /// Everything outside the fill stays hollow unless TrackColor/TrackAlpha is set.
    /// </summary>
    public static void Bar(ICollection<HudPrim> prims, HudBarSpec s)
    {
        if (s.LengthPx <= 0.01 || s.ThicknessPx <= 0.01) return;
        var vertical = s.Vertical;
        var halfL = s.LengthPx * 0.5;
        var halfT = s.ThicknessPx * 0.5;
        var x0 = s.CenterX - (vertical ? halfT : halfL);
        var x1 = s.CenterX + (vertical ? halfT : halfL);
        var y0 = s.CenterY - (vertical ? halfL : halfT);
        var y1 = s.CenterY + (vertical ? halfL : halfT);
        var baseColor = s.Color;
        var ratio = BarRatio(s.Value, s.Min, s.Max);

        // Coordinate along the value axis (0 = min end, 1 = max end).
        double AxisAt(double r) => vertical ? y1 - s.LengthPx * r : x0 + s.LengthPx * r;
        var valueAxis = AxisAt(ratio);

        // 1) Optional track fill (hollow by default) + outline.
        if (s.ShowTrack)
        {
            if (s.TrackColor is { } trackColor)
                BarRect(prims, s, x0, y0, x1, y1, trackColor, filled: true, 0, ".track");
            else if (s.TrackAlpha > 0)
                BarRect(prims, s, x0, y0, x1, y1, ScaleAlpha(baseColor, s.TrackAlpha), filled: true, 0, ".track");
            var borderColor = s.BorderColor ?? baseColor;
            if (s.LineWidth > 0.01 && borderColor.A > 0)
                BarRect(prims, s, x0, y0, x1, y1, borderColor, filled: false, s.LineWidth, ".track");
        }

        // 2) Filled part: value reaches ratio → fill that fraction of the interior.
        if (s.ShowFill && ratio > 0.0001)
        {
            var fillColor = ScaleAlpha(s.FillColor ?? baseColor, s.FillAlpha);
            var fillLen = s.LengthPx * ratio;
            if (vertical)
            {
                var fy0 = s.FillFromEnd ? y0 : y1 - fillLen;
                var fy1 = s.FillFromEnd ? y0 + fillLen : y1;
                BarRect(prims, s, x0, fy0, x1, fy1, fillColor, filled: true, 0, ".fill");
            }
            else
            {
                var fx0 = s.FillFromEnd ? x1 - fillLen : x0;
                var fx1 = s.FillFromEnd ? x1 : x0 + fillLen;
                BarRect(prims, s, fx0, y0, fx1, y1, fillColor, filled: true, 0, ".fill");
            }
        }

        // 3) Coloured zones overlay the interior (alpha lets the hollow/fill remain legible).
        foreach (var zone in s.Zones)
        {
            var r0 = Math.Clamp(Math.Min(zone.FromRatio, zone.ToRatio), 0, 1);
            var r1 = Math.Clamp(Math.Max(zone.FromRatio, zone.ToRatio), 0, 1);
            if (r1 - r0 < 0.0001) continue;
            var zc = ScaleAlpha(zone.Color ?? baseColor, zone.Alpha ?? 0.22);
            if (vertical)
            {
                var zy0 = AxisAt(r1);
                var zy1 = AxisAt(r0);
                BarRect(prims, s, x0, zy0, x1, zy1, zc, filled: true, 0, ".zone");
            }
            else
            {
                var zx0 = AxisAt(r0);
                var zx1 = AxisAt(r1);
                BarRect(prims, s, zx0, y0, zx1, y1, zc, filled: true, 0, ".zone");
            }
        }

        // 4) Short ticks on the selected side(s).
        var tickColor = s.TickColor ?? baseColor;
        foreach (var tick in s.Ticks)
        {
            if (tick.Ratio < -0.001 || tick.Ratio > 1.001) continue;
            var at = AxisAt(Math.Clamp(tick.Ratio, 0, 1));
            var len = Math.Max(0, s.TickLenPx);
            var side = s.TickSide;
            if (vertical)
            {
                if (side is HudBarTickSide.Both or HudBarTickSide.Outside)
                {
                    BarLine(prims, s, x0 - len, at, x0, at, tickColor, s.TickLineWidth, ".tick");
                    BarLine(prims, s, x1, at, x1 + len, at, tickColor, s.TickLineWidth, ".tick");
                }
                if (side is HudBarTickSide.Both or HudBarTickSide.Inside)
                {
                    BarLine(prims, s, x0, at, x0 + len, at, tickColor, s.TickLineWidth, ".tick");
                    BarLine(prims, s, x1 - len, at, x1, at, tickColor, s.TickLineWidth, ".tick");
                }
                if (!string.IsNullOrEmpty(tick.Label))
                    BarText(prims, s, tick.Label, x1 + len + 3, at, s.TickFontSize, tickColor, HudAlign.Left, ".tickText");
            }
            else
            {
                if (side is HudBarTickSide.Both or HudBarTickSide.Outside)
                {
                    BarLine(prims, s, at, y0 - len, at, y0, tickColor, s.TickLineWidth, ".tick");
                    BarLine(prims, s, at, y1, at, y1 + len, tickColor, s.TickLineWidth, ".tick");
                }
                if (side is HudBarTickSide.Both or HudBarTickSide.Inside)
                {
                    BarLine(prims, s, at, y0, at, y0 + len, tickColor, s.TickLineWidth, ".tick");
                    BarLine(prims, s, at, y1 - len, at, y1, tickColor, s.TickLineWidth, ".tick");
                }
                if (!string.IsNullOrEmpty(tick.Label))
                    BarText(prims, s, tick.Label, at, y0 - len - 3, s.TickFontSize, tickColor, HudAlign.Center, ".tickText");
            }
        }

        // 5) Threshold lines across the bar (with a small overshoot) + optional labels.
        var thresholdOvershoot = Math.Max(0, s.ThresholdOvershootPx);
        foreach (var threshold in s.Thresholds)
        {
            if (threshold.Ratio < -0.001 || threshold.Ratio > 1.001) continue;
            var at = AxisAt(Math.Clamp(threshold.Ratio, 0, 1));
            var tc = threshold.Color ?? s.ThresholdColor ?? baseColor;
            if (vertical)
            {
                BarLine(prims, s, x0 - thresholdOvershoot, at, x1 + thresholdOvershoot, at, tc, s.ThresholdLineWidth, ".threshold");
                if (!string.IsNullOrEmpty(threshold.Label))
                    BarText(prims, s, threshold.Label, x1 + thresholdOvershoot + s.ThresholdLabelGapPx, at,
                        s.ThresholdFontSize, tc, HudAlign.Left, ".thresholdText");
            }
            else
            {
                BarLine(prims, s, at, y0 - thresholdOvershoot, at, y1 + thresholdOvershoot, tc, s.ThresholdLineWidth, ".threshold");
                if (!string.IsNullOrEmpty(threshold.Label))
                    BarText(prims, s, threshold.Label, at, y0 - thresholdOvershoot - s.ThresholdLabelGapPx,
                        s.ThresholdFontSize, tc, HudAlign.Center, ".thresholdText");
            }
        }

        // 6) Current value marker (a separator line at the fill edge, like VoidMei's gauge).
        if (s.ShowValueMarker)
        {
            var markerColor = s.ValueMarkerColor ?? s.FillColor ?? baseColor;
            var overshoot = Math.Max(0, s.ValueMarkerOvershootPx);
            if (vertical)
                BarLine(prims, s, x0 - overshoot, valueAxis, x1 + overshoot, valueAxis, markerColor, s.ValueMarkerWidth, ".valueMarker");
            else
                BarLine(prims, s, valueAxis, y0 - overshoot, valueAxis, y1 + overshoot, markerColor, s.ValueMarkerWidth, ".valueMarker");
        }

        // 7) Optional readout.
        if (s.ShowValue || !string.IsNullOrEmpty(s.ValueText))
        {
            var text = BarValueText(s.Value, s.ValueFormat, s.Unit, s.ValueText);
            var vc = s.ValueColor ?? s.FillColor ?? baseColor;
            var gap = Math.Max(0, s.ValueGapPx) + (s.ShowValueMarker ? Math.Max(0, s.ValueMarkerOvershootPx) : 0);
            if (vertical)
            {
                var ty = s.ValueAtMarker ? valueAxis : y0;
                BarText(prims, s, text, x1 + gap, ty, s.ValueFontSize, vc, HudAlign.Left, ".value");
            }
            else
            {
                if (s.ValueAtMarker)
                    BarText(prims, s, text, valueAxis, y0 - gap, s.ValueFontSize, vc, HudAlign.Center, ".value");
                else
                    BarText(prims, s, text, x1 + gap, s.CenterY, s.ValueFontSize, vc, HudAlign.Left, ".value");
            }
        }
    }
}
