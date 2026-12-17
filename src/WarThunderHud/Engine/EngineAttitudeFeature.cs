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
    public bool ShowNoseRef { get; set; } = true;
    public double LadderStepDeg { get; set; } = 5.0;
    /// <summary>Target-layout ladder mode (scaled brackets/labels, no horizon, fixed centre).</summary>
    public bool TargetStyle { get; set; }
    public double GeometryScale { get; set; } = 1.0;
    public double BracketScale { get; set; } = 1.0;
    public double GapScale { get; set; } = 1.0;
    public double LabelGapScale { get; set; } = 1.0;
    public double HookScale { get; set; } = 1.0;
    public double LabelFontScale { get; set; } = 1.0;
    public double MaxRungDeg { get; set; } = 90.0;
    public double RungClipDeg { get; set; } = 7.0;
    public double TargetLineWidth { get; set; } = 3.6;
    public double BaseCenterYDeg { get; set; }
    public double PresentationFontSize { get; set; }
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
        if (TargetStyle)
        {
            CollectTarget(context, output);
            return;
        }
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

            if (ShowNoseRef)
            {
                var refW = line * 1.7;
                var refCol = Fade(Color, AttAlpha * 0.95);
                Segment(output, "noseRef", 0, 0, -NoseRefOuterDeg, 0, -NoseRefInnerDeg, 0,
                    1, 0, refW, refCol, false, context.PxPerDeg);
                Segment(output, "noseRef", 0, 1, NoseRefInnerDeg, 0, NoseRefOuterDeg, 0,
                    1, 0, refW, refCol, false, context.PxPerDeg);
            }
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

    /// <summary>
    /// Target-layout pitch ladder. Mirrors the legacy module transform:
    /// base geometry is rotated around the base screen centre, its visible bbox (rungs, hooks,
    /// labels, nose-ref) is measured, scaled around that bbox centre, then shifted by the module
    /// placement offset. Keeps the ladder aligned for every pitch/bank.
    /// </summary>
    private void CollectTarget(HudFeatureContext context, ICollection<HudUnit> output)
    {
        var px = context.PxPerDeg;
        var theta = -BankDeg * RollCoupling * Math.PI / 180.0;
        var cos = Math.Cos(theta);
        var sin = Math.Sin(theta);
        var scale = Math.Max(0.05, GeometryScale);
        var line = Math.Max(1.0, TargetLineWidth);
        var font = 0.72 * px * scale * LabelFontScale;
        var presentationFont = PresentationFontSize > 0 ? PresentationFontSize : 0.72 * px * scale;
        var labelFontScale = font / Math.Max(1.0, presentationFont);
        var baseHalfWide = WideHalfDeg * Math.Max(0.05, BracketScale);
        var baseHalfNarrow = NarrowHalfDeg * Math.Max(0.05, BracketScale);
        var baseGap = LadderGapDeg * Math.Max(0.05, GapScale);
        var baseHook = 0.55 * Math.Max(0.05, HookScale);
        var baseLabelGap = LabelGapDeg * Math.Max(0.05, LabelGapScale);
        var col = Fade(Color, AttAlpha);
        var step = Math.Max(1.0, LadderStepDeg);

        (double X, double Y) RotBase(double x, double yRel) =>
            (x * cos - yRel * sin, BaseCenterYDeg + x * sin + yRel * cos);

        double minX = double.MaxValue, minY = double.MaxValue;
        double maxX = double.MinValue, maxY = double.MinValue;
        void Grow(double x, double y)
        {
            minX = Math.Min(minX, x);
            minY = Math.Min(minY, y);
            maxX = Math.Max(maxX, x);
            maxY = Math.Max(maxY, y);
        }

        // Nose-ref is not rotated around the base centre in the legacy ladder (drawn at cy);
        // include its endpoints so the bbox matches the legacy module transform.
        Grow(-NoseRefOuterDeg, BaseCenterYDeg);
        Grow(NoseRefOuterDeg, BaseCenterYDeg);

        var rungs = new List<(double P, double Y, double Half, bool Dashed)>();
        for (var p = -90.0; p <= 90.0; p += step)
        {
            if (Math.Abs(p) < 1e-9) continue;
            if (Math.Abs(p) > MaxRungDeg + 0.001) continue;
            var dy = PitchDeg - p;
            if (Math.Abs(dy) > RungClipDeg + 0.001) continue;
            var half = Math.Abs(p) <= 10 ? baseHalfWide : baseHalfNarrow;
            rungs.Add((p, dy, half, p < 0));
            var hookDir = p > 0 ? 1 : -1;
            foreach (var (bx, by) in new[]
                     {
                         (-half, dy), (half, dy), (-baseGap, dy), (baseGap, dy),
                         (half, dy + hookDir * baseHook), (-half, dy + hookDir * baseHook),
                     })
            {
                var (rx, ry) = RotBase(bx, by);
                Grow(rx, ry);
            }
            var lx = half + baseLabelGap;
            foreach (var bx in new[] { lx, -lx })
            {
                var (rx, ry) = RotBase(bx, dy);
                Grow(rx, ry);
            }
        }
        var bboxCx = (minX + maxX) * 0.5;
        var bboxCy = (minY + maxY) * 0.5;
        (double X, double Y) Final(double x, double y) =>
            (bboxCx + (x - bboxCx) * scale + CenterOffsetXDeg,
             bboxCy + (y - bboxCy) * scale + CenterOffsetYDeg);
        (double X, double Y) FinalRot(double bx, double by)
        {
            var (rx, ry) = RotBase(bx, by);
            return Final(rx, ry);
        }

        foreach (var (p, dy, half, dashed) in rungs)
        {
            var hookDir = p > 0 ? 1 : -1;
            var a = FinalRot(-half, dy);
            var b = FinalRot(-baseGap, dy);
            TargetSegment(output, $"engine.attitude.ladder.{p:0.#}.0", a.X, a.Y, b.X, b.Y, line, col, dashed, px);
            a = FinalRot(baseGap, dy);
            b = FinalRot(half, dy);
            TargetSegment(output, $"engine.attitude.ladder.{p:0.#}.1", a.X, a.Y, b.X, b.Y, line, col, dashed, px);
            a = FinalRot(half, dy);
            b = FinalRot(half, dy + hookDir * baseHook);
            TargetSegment(output, $"engine.attitude.ladder.{p:0.#}.2", a.X, a.Y, b.X, b.Y, line, col, dashed, px);
            a = FinalRot(-half, dy);
            b = FinalRot(-half, dy + hookDir * baseHook);
            TargetSegment(output, $"engine.attitude.ladder.{p:0.#}.3", a.X, a.Y, b.X, b.Y, line, col, dashed, px);

            var label = p.ToString("0.#", CultureInfo.InvariantCulture);
            var lx = half + baseLabelGap;
            var lp = FinalRot(lx, dy);
            output.Add(TextUnit("engine.attitude.ladder.label.l." + label, lp.X, lp.Y,
                label, "left", labelFontScale, Fade(Color, AttAlpha * 0.95)));
            var rp = FinalRot(-lx, dy);
            output.Add(TextUnit("engine.attitude.ladder.label.r." + label, rp.X, rp.Y,
                label, "right", labelFontScale, Fade(Color, AttAlpha * 0.95)));
        }

        if (ShowNoseRef)
        {
            var refW = line * 1.7;
            var refCol = Fade(Color, AttAlpha * 0.95);
            var lo = Final(-NoseRefOuterDeg, BaseCenterYDeg);
            var li = Final(-NoseRefInnerDeg, BaseCenterYDeg);
            var ri = Final(NoseRefInnerDeg, BaseCenterYDeg);
            var ro = Final(NoseRefOuterDeg, BaseCenterYDeg);
            output.Add(LineUnit("engine.attitude.noseRef.l", lo.X, lo.Y, li.X - lo.X, li.Y - lo.Y, refW, refCol));
            output.Add(LineUnit("engine.attitude.noseRef.r", ri.X, ri.Y, ro.X - ri.X, ro.Y - ri.Y, refW, refCol));
        }
    }

    private static void TargetSegment(ICollection<HudUnit> output, string id, double x1, double y1,
        double x2, double y2, double width, HudColor color, bool dashed, double pxPerDeg)
    {
        void Add(string suffix, double ax, double ay, double bx, double by) =>
            output.Add(new HudUnit
            {
                Id = id + suffix,
                Source = "attitude",
                Role = HudUnitRole.Decoration,
                Primitive = HudUnitPrimitive.Line,
                Placement = Place(ax, ay),
                Color = color,
                Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
                {
                    ["dxDeg"] = HudValue.FromNumber(bx - ax),
                    ["dyDeg"] = HudValue.FromNumber(by - ay),
                    ["lineWidth"] = HudValue.FromNumber(width),
                },
            });
        if (!dashed)
        {
            Add("", x1, y1, x2, y2);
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
            Add("." + i, x1 + dx * t0, y1 + dy * t0, x1 + dx * t1, y1 + dy * t1);
        }
    }

    private HudUnit LineUnit(string id, double x, double y, double dx, double dy,
        double width, HudColor color) => new()
    {
        Id = id,
        Source = Id,
        Role = HudUnitRole.Decoration,
        Primitive = HudUnitPrimitive.Line,
        Placement = Place(x, y),
        Color = color,
        Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
        {
            ["dxDeg"] = HudValue.FromNumber(dx),
            ["dyDeg"] = HudValue.FromNumber(dy),
            ["lineWidth"] = HudValue.FromNumber(width),
        },
    };

    private HudUnit TextUnit(string id, double x, double y, string text, string align,
        double fontScale, HudColor color) => new()
    {
        Id = id,
        Source = Id,
        Role = HudUnitRole.Readout,
        Primitive = HudUnitPrimitive.Text,
        Text = text,
        Placement = Place(x, y),
        Color = color,
        Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
        {
            ["align"] = HudValue.FromText(align),
            ["fontScale"] = HudValue.FromNumber(fontScale),
        },
    };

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
        string text, double font, string align, double cos, double sin, HudColor color,
        double fontScale = 1.0)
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
                ["fontScale"] = HudValue.FromNumber(fontScale),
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
