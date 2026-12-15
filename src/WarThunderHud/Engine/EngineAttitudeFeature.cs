// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;

namespace WtHud;

/// <summary>Pitch ladder, horizon and nose-reference migration to HudUnits.</summary>
internal sealed class EngineAttitudeFeature : IHudFeature
{
    public double PitchDeg { get; set; }
    public double BankDeg { get; set; }
    public double AttAlpha { get; set; } = 1;
    public double RollCoupling { get; set; }
    public double CenterOffsetXDeg { get; set; }
    public double CenterOffsetYDeg { get; set; }
    public bool ShowLadder { get; set; } = true;
    public bool ShowHorizon { get; set; } = true;
    public double LadderStepDeg { get; set; } = 5.0;
    public HudColor Color { get; set; } = new(255, 255, 255);

    public string Id => "attitude";

    private const double WideHalfDeg = 5.4;
    private const double NarrowHalfDeg = 3.2;
    private const double LadderGapDeg = 1.8;
    private const double LabelGapDeg = 0.40;
    private const double HookDeg = 0.55;
    private const double HorizonGapDeg = 2.4;
    private const double NoseRefInnerDeg = 7.4;
    private const double NoseRefOuterDeg = 8.8;

    public void Collect(HudFeatureContext context, ICollection<HudUnit> output)
    {
        if (AttAlpha <= 0.05) return;
        var theta = -BankDeg * RollCoupling * Math.PI / 180.0;
        var cos = Math.Cos(theta);
        var sin = Math.Sin(theta);
        var line = Math.Max(1.0, 0.05 * context.PxPerDeg);
        var font = 0.72 * context.PxPerDeg;

        if (ShowLadder)
        {
            for (var p = -90.0; p <= 90.0; p += LadderStepDeg)
            {
                if (Math.Abs(p) < 1e-9) continue;
                var dy = PitchDeg - p;
                if (Math.Abs(dy) > 7.0) continue;
                var half = (Math.Abs(p) <= 10 ? WideHalfDeg : NarrowHalfDeg);
                var dashed = p < 0;
                Segment(output, "ladder", p, 0, -half, dy, -LadderGapDeg, dy, cos, sin, line,
                    Fade(Color, AttAlpha), dashed, context.PxPerDeg);
                Segment(output, "ladder", p, 1, LadderGapDeg, dy, half, dy, cos, sin, line,
                    Fade(Color, AttAlpha), dashed, context.PxPerDeg);
                var tickDir = p > 0 ? 1 : -1;
                Segment(output, "ladder", p, 2, half, dy, half, dy + tickDir * HookDeg, cos, sin, line,
                    Fade(Color, AttAlpha), dashed, context.PxPerDeg);
                Segment(output, "ladder", p, 3, -half, dy, -half, dy + tickDir * HookDeg, cos, sin, line,
                    Fade(Color, AttAlpha), dashed, context.PxPerDeg);
                var label = p.ToString("0.#", CultureInfo.InvariantCulture);
                RotatedText(output, "ladder.label.l." + label, half + LabelGapDeg, dy, label,
                    font, "left", cos, sin, Fade(Color, AttAlpha * 0.95));
                RotatedText(output, "ladder.label.r." + label, -(half + LabelGapDeg), dy, label,
                    font, "right", cos, sin, Fade(Color, AttAlpha * 0.95));
            }

            var refW = line * 1.7;
            var refCol = Fade(Color, AttAlpha * 0.95);
            Segment(output, "noseRef", 0, 0, -NoseRefOuterDeg, 0, -NoseRefInnerDeg, 0,
                1, 0, refW, refCol, false, context.PxPerDeg);
            Segment(output, "noseRef", 0, 1, NoseRefInnerDeg, 0, NoseRefOuterDeg, 0,
                1, 0, refW, refCol, false, context.PxPerDeg);
        }

        if (ShowHorizon)
        {
            var dy = PitchDeg;
            var wide = line * 2.0;
            var col = Fade(Color, AttAlpha);
            Segment(output, "horizon", 0, 0, -NoseRefInnerDeg, dy, -HorizonGapDeg, dy,
                cos, sin, wide, col, false, context.PxPerDeg);
            Segment(output, "horizon", 0, 1, HorizonGapDeg, dy, NoseRefInnerDeg, dy,
                cos, sin, wide, col, false, context.PxPerDeg);
        }
    }

    private void Segment(ICollection<HudUnit> output, string kind, double p, int index,
        double x1, double y1, double x2, double y2, double cos, double sin,
        double width, HudColor color, bool dashed, double pxPerDeg)
    {
        if (!dashed)
        {
            var a = Rot(x1, y1, cos, sin);
            var b = Rot(x2, y2, cos, sin);
            EmitLine(output, kind, p, index, 0, a, b, width, color);
            return;
        }
        var dx = x2 - x1;
        var dy = y2 - y1;
        var lenPx = Math.Sqrt(dx * dx + dy * dy) * pxPerDeg;
        if (lenPx < 1) return;
        const int dashes = 7;
        for (var i = 0; i < dashes; i++)
        {
            var t0 = (double)i / dashes;
            var t1 = t0 + 0.55 / dashes;
            var a = Rot(x1 + dx * t0, y1 + dy * t0, cos, sin);
            var b = Rot(x1 + dx * t1, y1 + dy * t1, cos, sin);
            EmitLine(output, kind, p, index, i, a, b, width, color);
        }
    }

    private void EmitLine(ICollection<HudUnit> output, string kind, double p, int index, int dash,
                          (double X, double Y) a, (double X, double Y) b, double width, HudColor color)
    {
        output.Add(new HudUnit
        {
            Id = $"engine.attitude.{kind}.{p:0.#}.{index}.{dash}",
            Source = Id,
            Role = HudUnitRole.Decoration,
            Primitive = HudUnitPrimitive.Line,
            Placement = Place(CenterOffsetXDeg + a.X, CenterOffsetYDeg + a.Y),
            Color = color,
            Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["dxDeg"] = HudValue.FromNumber(b.X - a.X),
                ["dyDeg"] = HudValue.FromNumber(b.Y - a.Y),
                ["lineWidth"] = HudValue.FromNumber(width),
            },
        });
    }

    private void RotatedText(ICollection<HudUnit> output, string id, double x, double y,
        string text, double font, string align, double cos, double sin, HudColor color)
    {
        var point = Rot(x, y, cos, sin);
        output.Add(new HudUnit
        {
            Id = "engine.attitude." + id,
            Source = Id,
            Role = HudUnitRole.Readout,
            Primitive = HudUnitPrimitive.Text,
            Text = text,
            Placement = Place(CenterOffsetXDeg + point.X, CenterOffsetYDeg + point.Y),
            Color = color,
            Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["align"] = HudValue.FromText(align),
                ["fontScale"] = HudValue.FromNumber(1.0),
            },
        });
    }

    private static (double X, double Y) Rot(double x, double y, double cos, double sin) =>
        (x * cos - y * sin, x * sin + y * cos);

    private static HudUnitPlacement Place(double x, double y) => new()
    {
        Anchor = HudAnchor.Center,
        OffsetXDeg = x,
        OffsetYDeg = y,
    };

    private static HudColor Fade(HudColor color, double alpha) =>
        new(color.R, color.G, color.B,
            (byte)Math.Clamp((int)(color.A * Math.Clamp(alpha, 0, 1)), 0, 255));
}
