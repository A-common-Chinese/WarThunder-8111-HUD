// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using WtHud.Hud;

namespace WtHud.Engine;

public enum HudTapeOrientation
{
    Vertical,
    Horizontal,
}

/// <summary>
/// A value tape: the same geometry for speed, altitude, heading or (later) a horizontal
/// bank tape. This is intentionally a drawing primitive, not a feature system.
/// </summary>
public sealed class HudTapeSpec
{
    public required double Value { get; init; }
    public double Min { get; init; } = double.MinValue;
    public double Max { get; init; } = double.MaxValue;
    /// <summary>If &gt; 0, tick labels wrap modulo this value (e.g. 360 for heading).</summary>
    public double Wrap { get; init; }
    public double TickStep { get; init; } = 10;
    public int HalfTickCount { get; init; } = 5;
    public int MajorEvery { get; init; } = 5;
    /// <summary>Target-style tape: ticks anchored at absolute multiples of TickStep.</summary>
    public bool Anchored { get; init; }
    public double LabelStep { get; init; }
    public double PixelsPerUnit { get; init; }
    public int TickDirection { get; init; }
    public double TickLenPx { get; init; }
    /// <summary>Major/labeled tick length; 0 = legacy auto (2× minor, or 1.6× in anchored mode).</summary>
    public double MajorTickLenPx { get; init; }
    public double LabelGapPx { get; init; } = 4;
    public string LabelFormat { get; init; } = "0";
    public HudTapeOrientation Orientation { get; init; } = HudTapeOrientation.Vertical;
    public double CenterX { get; init; }
    public double CenterY { get; init; }
    public double HalfLengthPx { get; init; } = 100;
    public double LineWidth { get; init; } = 1;
    public double FontSize { get; init; } = 12;
    public HudColor Color { get; init; } = new(255, 255, 255);
    public HudColor? AxisColor { get; init; }
    public HudColor? TickColor { get; init; }
    public HudColor? LabelColor { get; init; }
    public HudColor? ValueColor { get; init; }
    public HudColor? ValueBoxColor { get; init; }
    public HudColor? TrendColor { get; init; }
    public HudColor? PointerColor { get; init; }
    public bool ShowAxis { get; init; } = true;
    public bool ShowLabels { get; init; } = true;
    public bool ShowPointer { get; init; } = true;
    public bool ShowValueBox { get; init; }
    public string ValueText { get; init; } = "";
    public double ValueBoxSide { get; init; } = 1;
    public bool ShowTrend { get; init; }
    public double TrendValue { get; init; }
    public double TrendPxPerUnit { get; init; } = 1;
    public double TrendMaxPx { get; init; } = 80;
    public string ModuleId { get; init; } = "";
    public string SlotId { get; init; } = "";
}

public static partial class HudDraw
{
    /// <summary>
    /// Draws a tape centred on the current value. Values increase upward for a vertical
    /// tape and to the right for a horizontal tape.
    /// </summary>
    public static void Tape(ICollection<HudPrim> prims, HudTapeSpec spec)
    {
        if (spec.HalfTickCount <= 0 || spec.TickStep <= 0 || spec.HalfLengthPx <= 0)
            return;

        var vertical = spec.Orientation == HudTapeOrientation.Vertical;
        var axisStart = vertical
            ? (X: spec.CenterX, Y: spec.CenterY - spec.HalfLengthPx)
            : (X: spec.CenterX - spec.HalfLengthPx, Y: spec.CenterY);
        var axisEnd = vertical
            ? (X: spec.CenterX, Y: spec.CenterY + spec.HalfLengthPx)
            : (X: spec.CenterX + spec.HalfLengthPx, Y: spec.CenterY);

        if (spec.ShowAxis)
        {
            prims.Add(new HudPrim
            {
                ModuleId = spec.ModuleId,
                SlotId = spec.SlotId,
                Kind = HudPrimKind.Line,
                Width = spec.LineWidth,
                Color = spec.AxisColor ?? spec.Color,
                Points = { axisStart, axisEnd },
            });
        }

        if (spec.Anchored)
        {
            DrawAnchoredTape(prims, spec);
            return;
        }
        var halfRange = spec.TickStep * spec.HalfTickCount;
        for (var i = -spec.HalfTickCount; i <= spec.HalfTickCount; i++)
        {
            var tickValue = spec.Value + i * spec.TickStep;
            double labelValue;
            if (spec.Wrap > 0)
            {
                labelValue = ((tickValue % spec.Wrap) + spec.Wrap) % spec.Wrap;
            }
            else
            {
                if (tickValue < spec.Min || tickValue > spec.Max) continue;
                labelValue = tickValue;
            }

            var offset = halfRange <= 0 ? 0 : (tickValue - spec.Value) / halfRange * spec.HalfLengthPx;
            var major = i == 0 || Math.Abs(i) % Math.Max(1, spec.MajorEvery) == 0;
            var legacyMinor = 4.0 * spec.LineWidth;
            var minorLen = spec.TickLenPx > 0 ? spec.TickLenPx : legacyMinor;
            var majorLen = spec.MajorTickLenPx > 0 ? spec.MajorTickLenPx
                : (spec.TickLenPx > 0 ? spec.TickLenPx * 2.0 : 8.0 * spec.LineWidth);
            var tickLength = major ? majorLen : minorLen;

            if (vertical)
            {
                var y = spec.CenterY - offset;
                prims.Add(new HudPrim
                {
                    ModuleId = spec.ModuleId,
                    SlotId = spec.SlotId,
                    Kind = HudPrimKind.Line,
                    Width = spec.LineWidth,
                    Color = spec.TickColor ?? spec.Color,
                    Points =
                    {
                        (spec.CenterX - tickLength, y),
                        (spec.CenterX + tickLength, y),
                    },
                });
                AddLabel(prims, spec, labelValue, spec.CenterX + tickLength + 4, y, major, HudAlign.Left);
            }
            else
            {
                var x = spec.CenterX + offset;
                prims.Add(new HudPrim
                {
                    ModuleId = spec.ModuleId,
                    SlotId = spec.SlotId,
                    Kind = HudPrimKind.Line,
                    Width = spec.LineWidth,
                    Color = spec.TickColor ?? spec.Color,
                    Points =
                    {
                        (x, spec.CenterY - tickLength),
                        (x, spec.CenterY + tickLength),
                    },
                });
                AddLabel(prims, spec, labelValue, x, spec.CenterY + tickLength + 3, major, HudAlign.Center);
            }
        }

        if (spec.ShowValueBox)
        {
            var text = string.IsNullOrWhiteSpace(spec.ValueText)
                ? spec.Value.ToString("0", CultureInfo.InvariantCulture)
                : spec.ValueText;
            var boxW = Math.Max(24, text.Length * spec.FontSize * 0.62 + 10);
            var boxH = spec.FontSize * 1.45;
            var side = spec.ValueBoxSide >= 0 ? 1 : -1;
            var cx = vertical
                ? spec.CenterX + side * (boxW * 0.5 + 10)
                : spec.CenterX;
            var cy = vertical ? spec.CenterY : spec.CenterY + boxH * 0.5 + 10;
            prims.Add(new HudPrim
            {
                ModuleId = spec.ModuleId,
                SlotId = spec.SlotId,
                Kind = HudPrimKind.Polyline,
                Width = spec.LineWidth,
                Color = spec.ValueBoxColor ?? spec.Color,
                Points =
                {
                    (cx - boxW / 2, cy - boxH / 2), (cx + boxW / 2, cy - boxH / 2),
                    (cx + boxW / 2, cy + boxH / 2), (cx - boxW / 2, cy + boxH / 2),
                    (cx - boxW / 2, cy - boxH / 2),
                },
            });
            prims.Add(new HudPrim
            {
                ModuleId = spec.ModuleId,
                SlotId = spec.SlotId,
                Kind = HudPrimKind.Text,
                Text = text,
                Align = HudAlign.Center,
                FontSize = spec.FontSize,
                Color = spec.ValueColor ?? spec.Color,
                Points = { (cx, cy) },
            });
        }

        if (spec.ShowTrend && Math.Abs(spec.TrendValue) > 1e-9)
        {
            var trend = Math.Clamp(spec.TrendValue * spec.TrendPxPerUnit,
                -spec.TrendMaxPx, spec.TrendMaxPx);
            if (vertical)
            {
                var tx = spec.CenterX - 8;
                prims.Add(new HudPrim
                {
                    ModuleId = spec.ModuleId, SlotId = spec.SlotId,
                    Kind = HudPrimKind.Line, Width = spec.LineWidth,
                    Color = spec.TrendColor ?? spec.Color,
                    Points = { (tx, spec.CenterY), (tx, spec.CenterY - trend) },
                });
            }
            else
            {
                var ty = spec.CenterY + 8;
                prims.Add(new HudPrim
                {
                    ModuleId = spec.ModuleId, SlotId = spec.SlotId,
                    Kind = HudPrimKind.Line, Width = spec.LineWidth,
                    Color = spec.TrendColor ?? spec.Color,
                    Points = { (spec.CenterX, ty), (spec.CenterX + trend, ty) },
                });
            }
        }

        if (!spec.ShowPointer) return;

        // Fixed centre pointer: the tape moves under it.
        var triangle = new HudPrim
        {
            ModuleId = spec.ModuleId,
            SlotId = spec.SlotId,
            Kind = HudPrimKind.Polyline,
            Width = spec.LineWidth,
            Color = spec.PointerColor ?? spec.Color,
            Filled = true,
        };
        if (vertical)
        {
            triangle.Points.Add((spec.CenterX - 5, spec.CenterY));
            triangle.Points.Add((spec.CenterX, spec.CenterY - 4));
            triangle.Points.Add((spec.CenterX + 5, spec.CenterY));
        }
        else
        {
            triangle.Points.Add((spec.CenterX, spec.CenterY - 5));
            triangle.Points.Add((spec.CenterX + 4, spec.CenterY));
            triangle.Points.Add((spec.CenterX, spec.CenterY + 5));
        }
        prims.Add(triangle);
    }

    /// <summary>
    /// Target-style vertical tape: ticks are anchored at absolute multiples of TickStep (so 05.0 /
    /// 05.5 stay on their values while the current value sits between them), drawn on one side
    /// with labels beyond the tick. Matches the legacy custom tape geometry.
    /// </summary>
    private static void DrawAnchoredTape(ICollection<HudPrim> prims, HudTapeSpec spec)
    {
        var pxPerUnit = spec.PixelsPerUnit > 0
            ? spec.PixelsPerUnit
            : spec.HalfLengthPx / Math.Max(1e-6, spec.TickStep * spec.HalfTickCount);
        var halfRange = spec.HalfLengthPx / pxPerUnit;
        var first = Math.Ceiling((spec.Value - halfRange) / spec.TickStep) * spec.TickStep;
        var labelStep = spec.LabelStep > 0 ? spec.LabelStep : spec.TickStep * Math.Max(1, spec.MajorEvery);
        for (var t = first; t <= spec.Value + halfRange + 1e-9; t += spec.TickStep)
        {
            if (t < spec.Min - 1e-9 || t > spec.Max + 1e-9) continue;
            var y = spec.CenterY + (spec.Value - t) * pxPerUnit;
            if (y < spec.CenterY - spec.HalfLengthPx - 0.5 || y > spec.CenterY + spec.HalfLengthPx + 0.5)
                continue;
            var labeled = Math.Abs(t / labelStep - Math.Round(t / labelStep)) < 0.01;
            var majorLen = spec.MajorTickLenPx > 0 ? spec.MajorTickLenPx : spec.TickLenPx * 1.6;
            var len = labeled ? majorLen : spec.TickLenPx;
            var dir = spec.TickDirection >= 0 ? 1 : -1;
            var x2 = spec.CenterX + dir * len;
            prims.Add(new HudPrim
            {
                ModuleId = spec.ModuleId,
                SlotId = spec.SlotId,
                Kind = HudPrimKind.Line,
                Width = spec.LineWidth,
                Color = spec.TickColor ?? spec.Color,
                Points = { (spec.CenterX, y), (x2, y) },
            });
            if (!labeled) continue;
            var labelX = x2 + dir * spec.LabelGapPx;
            AddLabel(prims, spec, t, labelX, y, true,
                dir < 0 ? HudAlign.Right : HudAlign.Left);
        }
    }

    private static void AddLabel(ICollection<HudPrim> prims, HudTapeSpec spec, double value,
                                 double x, double y, bool major, HudAlign align)
    {
        if (!spec.ShowLabels || !major) return;
        prims.Add(new HudPrim
        {
            ModuleId = spec.ModuleId,
            SlotId = spec.SlotId,
            Kind = HudPrimKind.Text,
            Text = value.ToString(spec.LabelFormat, CultureInfo.InvariantCulture),
            Align = align,
            FontSize = spec.FontSize,
            Color = spec.LabelColor ?? spec.Color,
            Points = { (x, y) },
        });
    }
}
