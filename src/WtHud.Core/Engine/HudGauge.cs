// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using WtHud.Hud;

namespace WtHud.Engine;

public sealed class HudGaugeSpec
{
    public required double Value { get; init; }
    public double Min { get; init; }
    public double Max { get; init; } = 100;
    public double CenterX { get; init; }
    public double CenterY { get; init; }
    public double RadiusPx { get; init; } = 48;
    public double StartDeg { get; init; } = -135;
    public double SweepDeg { get; init; } = 270;
    public int TickCount { get; init; } = 10;
    public double LineWidth { get; init; } = 1.2;
    public double FontSize { get; init; } = 12;
    public HudColor Color { get; init; } = new(255, 255, 255);
    public HudColor? ArcColor { get; init; }
    public HudColor? TickColor { get; init; }
    public HudColor? NeedleColor { get; init; }
    public HudColor? ValueColor { get; init; }
    public bool ShowNeedle { get; init; } = true;
    public bool ShowValue { get; init; } = true;
    public string ModuleId { get; init; } = "";
    public string SlotId { get; init; } = "";
}

public static partial class HudDraw
{
    /// <summary>Simple circular gauge: arc, ticks, needle and centre value.</summary>
    public static void Gauge(ICollection<HudPrim> prims, HudGaugeSpec spec)
    {
        if (spec.RadiusPx <= 0 || spec.Max <= spec.Min) return;
        prims.Add(new HudPrim
        {
            ModuleId = spec.ModuleId,
            SlotId = spec.SlotId,
            Kind = HudPrimKind.Arc,
            StartDeg = spec.StartDeg,
            SweepDeg = spec.SweepDeg,
            Radius = spec.RadiusPx,
            Width = spec.LineWidth,
            Color = spec.ArcColor ?? spec.Color,
            Points = { (spec.CenterX, spec.CenterY) },
        });

        var ticks = Math.Max(2, spec.TickCount);
        for (var i = 0; i <= ticks; i++)
        {
            var fraction = i / (double)ticks;
            var angle = (spec.StartDeg + spec.SweepDeg * fraction) * Math.PI / 180.0;
            var inner = spec.RadiusPx * (i % (ticks / 2 == 0 ? 1 : 2) == 0 ? 0.82 : 0.9);
            prims.Add(new HudPrim
            {
                ModuleId = spec.ModuleId,
                SlotId = spec.SlotId,
                Kind = HudPrimKind.Line,
                Width = spec.LineWidth,
                Color = spec.TickColor ?? spec.Color,
                Points =
                {
                    (spec.CenterX + Math.Cos(angle) * inner, spec.CenterY + Math.Sin(angle) * inner),
                    (spec.CenterX + Math.Cos(angle) * spec.RadiusPx * 0.98,
                        spec.CenterY + Math.Sin(angle) * spec.RadiusPx * 0.98),
                },
            });
        }

        var value = Math.Clamp(spec.Value, spec.Min, spec.Max);
        var fractionValue = (value - spec.Min) / (spec.Max - spec.Min);
        var needleAngle = (spec.StartDeg + spec.SweepDeg * fractionValue) * Math.PI / 180.0;
        if (spec.ShowNeedle)
        {
            prims.Add(new HudPrim
            {
                ModuleId = spec.ModuleId,
                SlotId = spec.SlotId,
                Kind = HudPrimKind.Line,
                Width = spec.LineWidth * 1.2,
                Color = spec.NeedleColor ?? spec.Color,
                Points =
                {
                    (spec.CenterX, spec.CenterY),
                    (spec.CenterX + Math.Cos(needleAngle) * spec.RadiusPx * 0.78,
                        spec.CenterY + Math.Sin(needleAngle) * spec.RadiusPx * 0.78),
                },
            });
        }
        if (spec.ShowValue)
        {
            prims.Add(new HudPrim
            {
                ModuleId = spec.ModuleId,
                SlotId = spec.SlotId,
                Kind = HudPrimKind.Text,
                Text = value.ToString("0", CultureInfo.InvariantCulture),
                Align = HudAlign.Center,
                FontSize = spec.FontSize,
                Color = spec.ValueColor ?? spec.Color,
                Points = { (spec.CenterX, spec.CenterY + spec.FontSize * 0.4) },
            });
        }
    }
}
