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
    /// <summary>
    /// Classic aim-layout drop (aimDropDeg * blend), degrees down. Applies to the ladder rungs,
    /// the horizon bars and the two nose-ref bars together so the whole attitude picture moves
    /// down as one block in aim mode (2026-12-26: nose-ref used to stay behind).
    /// </summary>
    public double LadderAimOffsetYDeg { get; set; }
    public HudColor Color { get; set; } = new(255, 255, 255);

    public string Id => "attitude";

    private const double WideHalfDeg = 5.4;
    private const double NarrowHalfDeg = 3.2;
    private const double LadderGapDeg = 1.8;
    private const double LabelGapDeg = 0.40;
    private const double HookDeg = 0.55;
    private const double HorizonGapDeg = 2.4;
    /// <summary>Nose-reference bar span in degrees (before GeometryScale). Defaults match the old ladder.</summary>
    public double NoseRefInnerDeg { get; set; } = 7.4;
    public double NoseRefOuterDeg { get; set; } = 8.8;
    /// <summary>Optional vertical clip band (degrees relative to screen centre, pre-uiScale) for the target ladder.</summary>
    public double ClipTopYDeg { get; set; } = double.NaN;
    public double ClipBottomYDeg { get; set; } = double.NaN;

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
        var presentationFont = PresentationFontSize > 0 ? PresentationFontSize : 0.72 * context.PxPerDeg;
        var labelFontScale = font / Math.Max(1.0, presentationFont);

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
                    font, "left", cos, sin, Fade(Color, AttAlpha * 0.95), labelFontScale);
                RotatedText(output, "ladder.label.r." + label, -(half + LabelGapDeg), dy, label,
                    font, "right", cos, sin, Fade(Color, AttAlpha * 0.95), labelFontScale);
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
    /// Target-layout pitch ladder. Geometry is rotated and scaled around the fixed nose datum
    /// (BaseCenterYDeg) and then shifted by the module placement offset. The old legacy transform
    /// scaled around the *visible* bbox, so rungs entering/leaving the clip window or bank changes
    /// shifted the whole ladder and dragged the nose-ref bars around; pivoting on the fixed nose
    /// datum keeps the ladder stable (no position jump).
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

        var rungs = new List<(double P, double Y, double Half, bool Dashed)>();
        for (var p = -90.0; p <= 90.0; p += step)
        {
            if (Math.Abs(p) < 1e-9) continue;
            if (Math.Abs(p) > MaxRungDeg + 0.001) continue;
            var dy = PitchDeg - p;
            if (Math.Abs(dy) > RungClipDeg + 0.001) continue;
            var half = Math.Abs(p) <= 10 ? baseHalfWide : baseHalfNarrow;
            rungs.Add((p, dy, half, p < 0));
        }
        // Fixed pivot at the nose datum: X uses CentOffsetX; Y is anchored at BaseCenterYDeg.
        // Nose-ref bars stay at the datum and do not rotate; rungs rotate/translate around it.
        (double X, double Y) Final(double x, double y) =>
            (CenterOffsetXDeg + x * scale,
             BaseCenterYDeg + (y - BaseCenterYDeg) * scale + CenterOffsetYDeg);
        (double X, double Y) FinalRot(double bx, double by)
        {
            var (rx, ry) = RotBase(bx, by);
            return Final(rx, ry);
        }

        var clipTop = ClipTopYDeg;
        var clipBottom = ClipBottomYDeg;
        var clipped = double.IsFinite(clipTop) && double.IsFinite(clipBottom) && clipBottom > clipTop;
        void EmitClipped(string id, (double X, double Y) a, (double X, double Y) b, bool dashed)
        {
            var x1 = a.X; var y1 = a.Y; var x2 = b.X; var y2 = b.Y;
            if (clipped && !ClipSegmentY(ref x1, ref y1, ref x2, ref y2, clipTop, clipBottom)) return;
            TargetSegment(output, id, x1, y1, x2, y2, line, col, dashed, px);
        }
        // Labels are hidden near the clip boundary so their glyph box does not cross the red lines.
        var labelHalf = 0.62 * font / Math.Max(1e-6, px);
        bool LabelVisible(double y) => !clipped || (y >= clipTop + labelHalf && y <= clipBottom - labelHalf);

        foreach (var (p, dy, half, dashed) in rungs)
        {
            var hookDir = p > 0 ? 1 : -1;
            if (clipped)
            {
                var centerY = FinalRot(0, dy).Y;
                // A rung whose main line is outside the band is dropped entirely, so its hooks
                // cannot peek in as stray fragments at the clip boundary.
                if (centerY < clipTop || centerY > clipBottom) continue;
            }
            EmitClipped($"engine.attitude.ladder.{p:0.#}.0", FinalRot(-half, dy), FinalRot(-baseGap, dy), dashed);
            EmitClipped($"engine.attitude.ladder.{p:0.#}.1", FinalRot(baseGap, dy), FinalRot(half, dy), dashed);
            EmitClipped($"engine.attitude.ladder.{p:0.#}.2", FinalRot(half, dy), FinalRot(half, dy + hookDir * baseHook), false);
            EmitClipped($"engine.attitude.ladder.{p:0.#}.3", FinalRot(-half, dy), FinalRot(-half, dy + hookDir * baseHook), false);

            var label = p.ToString("0.#", CultureInfo.InvariantCulture);
            var lx = half + baseLabelGap;
            var lp = FinalRot(lx, dy);
            if (LabelVisible(lp.Y))
                output.Add(TextUnit("engine.attitude.ladder.label.l." + label, lp.X, lp.Y,
                    label, "left", labelFontScale, Fade(Color, AttAlpha * 0.95)));
            var rp = FinalRot(-lx, dy);
            if (LabelVisible(rp.Y))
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
            if (!clipped || (lo.Y >= clipTop && lo.Y <= clipBottom))
            {
                output.Add(LineUnit("engine.attitude.noseRef.l", lo.X, lo.Y, li.X - lo.X, li.Y - lo.Y, refW, refCol));
                output.Add(LineUnit("engine.attitude.noseRef.r", ri.X, ri.Y, ro.X - ri.X, ro.Y - ri.Y, refW, refCol));
            }
        }
    }

    private static bool ClipSegmentY(ref double x1, ref double y1, ref double x2, ref double y2,
        double top, double bottom)
    {
        var dx = x2 - x1;
        var dy = y2 - y1;
        if (Math.Abs(dy) < 1e-12) return y1 >= top && y1 <= bottom;
        var a = (top - y1) / dy;
        var b = (bottom - y1) / dy;
        if (a > b) (a, b) = (b, a);
        var t0 = Math.Max(0.0, a);
        var t1 = Math.Min(1.0, b);
        if (t0 > t1) return false;
        var ox = x1;
        var oy = y1;
        x1 = ox + dx * t0; y1 = oy + dy * t0;
        x2 = ox + dx * t1; y2 = oy + dy * t1;
        return true;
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
            Placement = Place(CenterOffsetXDeg + a.X,
                CenterOffsetYDeg + a.Y + (kind is "ladder" or "horizon" or "noseRef" ? LadderAimOffsetYDeg : 0.0)),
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
            Placement = Place(CenterOffsetXDeg + point.X, CenterOffsetYDeg + point.Y + LadderAimOffsetYDeg),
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
