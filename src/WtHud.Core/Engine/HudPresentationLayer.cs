// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using WtHud.Customization;
using WtHud.Hud;

namespace WtHud.Engine;

public sealed class HudPresentationContext
{
    public double WidthPx { get; init; }
    public double HeightPx { get; init; }
    public double PxPerDeg { get; init; } = 1;
    /// <summary>Px-per-degree of the 1280x720 design canvas (720 / VerticalFovDeg, normally 16).
    /// Pixel-valued fields such as RingTape.deflectionPx are authored in design pixels and scaled
    /// by PxPerDeg / ReferencePxPerDeg so ring proportion is identical at every resolution.</summary>
    public double ReferencePxPerDeg { get; init; } = 16;
    public HudColor Color { get; init; } = new(255, 255, 255);
    public double LineWidth { get; init; } = 1;
    public double FontSize { get; init; } = 14;
    public bool AimMode { get; init; }
    public HudEvalContext? Eval { get; init; }
    public double? AnimationTimeSeconds { get; init; }
    /// <summary>Timeline preview: force a specific animation state ("@default" or state id) at the playhead.</summary>
    public string? PreviewAnimationState { get; init; }
    /// <summary>Optional deterministic wall-clock override for live trigger/state evaluation (tests / replay).</summary>
    public double? AnimationWallTimeSeconds { get; init; }
    /// <summary>Isolation scope for trigger/state playback state (data directory in live overlay).</summary>
    public string AnimationScopeKey { get; init; } = "";
    public HudThemeTokens? Theme { get; init; }
    public string FontFamily { get; init; } = "";
    /// <summary>Literal text overrides keyed by unit id (hud-modules.hudmodules texts; used by the editor's 全部文本).</summary>
    public IReadOnlyDictionary<string, string>? TextOverrides { get; init; }
}

/// <summary>
/// Resolves semantic units to screen primitives. Features never write pixels directly.
/// The layer starts with the primitives needed by the formation vertical slice and grows
/// as built-in features migrate.
/// </summary>
public sealed class HudPresentationLayer
{
    public void Present(IEnumerable<HudUnit> units, HudPresentationContext context,
                        ICollection<HudPrim> output)
    {
        foreach (var unit in units)
        {
            if (!unit.Visible) continue;
            if (unit.Primitive != HudUnitPrimitive.Group)
                foreach (var child in unit.Children)
                    PresentMeasured(child, context, output);
            PresentMeasured(unit, context, output);
        }
    }

    private void PresentMeasured(HudUnit unit, HudPresentationContext context, ICollection<HudPrim> output)
    {
        if (!HudBuildProfile.Enabled) { PresentUnit(unit, context, output); return; }
        long t0 = HudBuildProfile.Now();
        PresentUnit(unit, context, output);
        HudBuildProfile.AddPrim(unit.Primitive.ToString(), HudBuildProfile.MsSince(t0));
    }

    private void PresentUnit(HudUnit unit, HudPresentationContext context, ICollection<HudPrim> output)
    {
        if (!unit.Visible) return;
        if (context.Eval is not null && unit.Data.TryGetValue("visibleExpression", out var visibleExpr)
            && !string.IsNullOrWhiteSpace(visibleExpr.AsText()))
        {
            try
            {
                if (!HudExpression.CompileCached(visibleExpr.AsText(), context.Eval.Variables).Evaluate(context.Eval).AsBool())
                    return;
            }
            catch (HudExpressionException)
            {
                // Invalid visibility expression keeps the unit visible.
            }
        }

        var placement = EffectivePlacement(unit, context);
        if (context.AimMode && !placement.VisibleInAim) return;
        var renderUnit = ReferenceEquals(placement, unit.Placement)
            ? unit
            : CloneWithPlacement(unit, placement);
        var (x, y) = ResolveAnchor(placement, context);
        var isGroup = unit.Primitive == HudUnitPrimitive.Group;
        ICollection<HudPrim> sink = isGroup ? output : new List<HudPrim>();

        switch (unit.Primitive)
        {
            case HudUnitPrimitive.Text:
                sink.Add(TextPrim(renderUnit, context, x, y));
                break;
            case HudUnitPrimitive.Bracket:
                AddBracket(sink, renderUnit, context, x, y);
                break;
            case HudUnitPrimitive.Marker:
                AddMarker(sink, renderUnit, context, x, y);
                break;
            case HudUnitPrimitive.Box:
                AddBox(sink, renderUnit, context, x, y);
                break;
            case HudUnitPrimitive.Line:
                AddLine(sink, renderUnit, context, x, y);
                break;
            case HudUnitPrimitive.Tape:
                AddTape(sink, renderUnit, context, x, y);
                break;
            case HudUnitPrimitive.Gauge:
                AddGauge(sink, renderUnit, context, x, y);
                break;
            case HudUnitPrimitive.Circle:
                AddCircle(sink, renderUnit, context, x, y);
                break;
            case HudUnitPrimitive.Arc:
                AddArc(sink, renderUnit, context, x, y);
                break;
            case HudUnitPrimitive.ArcTape:
                AddArcTape(sink, renderUnit, context, x, y);
                break;
            case HudUnitPrimitive.RingTape:
                AddRingTape(sink, renderUnit, context, x, y);
                break;
            case HudUnitPrimitive.PlaneArrow:
                AddPlaneArrow(sink, renderUnit, context, x, y);
                break;
            case HudUnitPrimitive.Bar:
                AddBar(sink, renderUnit, context, x, y);
                break;
            case HudUnitPrimitive.ArcBand:
                AddArcBand(sink, renderUnit, context, x, y);
                break;
            case HudUnitPrimitive.Cross:
                AddCross(sink, renderUnit, context, x, y);
                break;
            case HudUnitPrimitive.Polyline:
                AddPolyline(sink, renderUnit, context, x, y);
                break;
            case HudUnitPrimitive.Group:
                if (HudCompositeStore.IsComposite(unit))
                    PresentCompositeGroup(unit, context, x, y, EffectiveScale(placement, context), output);
                else
                    foreach (var child in unit.Children)
                        PresentUnit(child, context, output);
                break;
        }

        if (!isGroup && sink is List<HudPrim> local)
        {
            HudAnimate.Apply(local, unit, context);
            AddWithGlow(output, local, unit);
        }
    }

    /// <summary>
    /// Composite instance: children store local offsets relative to the composite origin
    /// (Anchor=Center). Apply the Group's screen position/aim offset and scale to every part.
    /// Non-composite Groups keep their historical behavior (children use their own anchors).
    /// </summary>
    private void PresentCompositeGroup(HudUnit unit, HudPresentationContext context,
                                       double x, double y, double groupScale, ICollection<HudPrim> output)
    {
        if (Math.Abs(groupScale) < 1e-6) return;
        var baseX = (x - context.WidthPx * 0.5) / context.PxPerDeg;
        var baseY = (y - context.HeightPx * 0.5) / context.PxPerDeg;
        var parameters = HudCompositeStore.ReadEffectiveParams(unit);
        foreach (var child in unit.Children)
        {
            if (!child.Visible) continue;
            var rc = HudCompositeStore.ResolveChild(child, parameters);
            var cp = rc.Placement;
            // The composite transform owns offset/scale; child-level offset expressions are not
            // re-applied on top of local part offsets (part data remains editable for all else).
            var data = new Dictionary<string, HudValue>(rc.Data, StringComparer.OrdinalIgnoreCase);
            data.Remove("offsetXExpression");
            data.Remove("offsetYExpression");
            data.Remove("scaleExpression");
            var clone = new HudUnit
            {
                Id = rc.Id,
                Source = rc.Source,
                Role = rc.Role,
                Primitive = rc.Primitive,
                Placement = new HudUnitPlacement
                {
                    Anchor = HudAnchor.Center,
                    OffsetXDeg = baseX + cp.OffsetXDeg * groupScale,
                    OffsetYDeg = baseY + cp.OffsetYDeg * groupScale,
                    Scale = (cp.Scale <= 0 ? 1.0 : cp.Scale) * groupScale,
                    WidthDeg = cp.WidthDeg,
                    HeightDeg = cp.HeightDeg,
                    VisibleInAim = cp.VisibleInAim && unit.Placement.VisibleInAim,
                    AimOffsetXDeg = 0,
                    AimOffsetYDeg = 0,
                    AimScale = 1.0,
                },
                Text = rc.Text,
                StyleId = rc.StyleId,
                AnimationId = rc.AnimationId,
                Visible = true,
                Color = rc.Color,
                Data = data,
                Children = rc.Children,
            };
            PresentUnit(clone, context, output);
        }
    }

    private static HudPrim TextPrim(HudUnit unit, HudPresentationContext context, double x, double y)
    {
        var text = unit.Text;
        if (context.TextOverrides is not null && context.TextOverrides.TryGetValue(unit.Id, out var overrideText))
        {
            // User literal override from 全部文本 (target unit labels/values); takes precedence over textExpression.
            text = overrideText;
        }
        else if (context.Eval is not null && unit.Data.TryGetValue("textExpression", out var expr)
            && !string.IsNullOrWhiteSpace(expr.AsText()))
        {
            try
            {
                text = HudExpression.CompileCached(expr.AsText(), context.Eval.Variables).Evaluate(context.Eval).AsText();
            }
            catch (HudExpressionException)
            {
                // Keep the static fallback text.
            }
        }
        return new HudPrim
        {
            ModuleId = unit.Source,
            SlotId = unit.Id,
            Kind = HudPrimKind.Text,
            Text = text,
            Align = UnitText(unit, "align", "center") switch
            {
                "left" => HudAlign.Left,
                "right" => HudAlign.Right,
                _ => HudAlign.Center,
            },
            Points = { (x, y) },
            FontFamily = UnitText(unit, "fontFamily", context.FontFamily),
            FontWeight = UnitText(unit, "fontWeight", "Normal"),
            Italic = string.Equals(UnitText(unit, "italic", "false"), "true", StringComparison.OrdinalIgnoreCase),
            FontSize = context.FontSize * EffectiveScale(unit.Placement, context)
                       * UnitValue(unit, "fontScale", 1.0),
            Color = EffectiveColor(unit, context),
        };
    }

    private static void AddBracket(ICollection<HudPrim> output, HudUnit unit,
                                   HudPresentationContext context, double x, double y)
    {
        var halfW = UnitValue(unit, "halfWidthDeg", unit.Placement.WidthDeg * 0.5) * context.PxPerDeg * EffectiveScale(unit.Placement, context);
        var halfH = UnitValue(unit, "halfHeightDeg", unit.Placement.HeightDeg * 0.5) * context.PxPerDeg * EffectiveScale(unit.Placement, context);
        var corner = Math.Min(8, Math.Min(halfW, halfH) * 0.35);
        foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
        {
            var cx = x + sx * halfW;
            var cy = y + sy * halfH;
            output.Add(new HudPrim
            {
                ModuleId = unit.Source,
                SlotId = unit.Id,
                Kind = HudPrimKind.Polyline,
                Width = context.LineWidth,
                Color = EffectiveColor(unit, context),
                Points =
                {
                    (cx, cy), (cx - sx * corner, cy),
                },
            });
            output.Add(new HudPrim
            {
                ModuleId = unit.Source,
                SlotId = unit.Id,
                Kind = HudPrimKind.Polyline,
                Width = context.LineWidth,
                Color = EffectiveColor(unit, context),
                Points =
                {
                    (cx, cy), (cx, cy - sy * corner),
                },
            });
        }
    }

    private static void AddMarker(ICollection<HudPrim> output, HudUnit unit,
                                 HudPresentationContext context, double x, double y)
    {
        var px = context.PxPerDeg;
        var onTape = !unit.Data.TryGetValue("onTape", out var onTapeValue) || onTapeValue.AsBool();
        var direction = UnitValue(unit, "direction", 1);
        var marker = new HudPrim
        {
            ModuleId = unit.Source,
            SlotId = unit.Id,
            Kind = HudPrimKind.Polyline,
            Width = context.LineWidth,
            Color = EffectiveColor(unit, context),
        };
        if (onTape)
        {
            marker.Points.Add((x, y - 1.0 * px));
            marker.Points.Add((x - 0.55 * px, y - 1.65 * px));
            marker.Points.Add((x + 0.55 * px, y - 1.65 * px));
            marker.Points.Add((x, y - 1.0 * px));
        }
        else
        {
            var dir = direction >= 0 ? 1 : -1;
            marker.Points.Add((x - dir * 0.5 * px, y - 1.6 * px));
            marker.Points.Add((x, y - 1.05 * px));
            marker.Points.Add((x - dir * 0.5 * px, y - 0.5 * px));
        }
        output.Add(marker);
    }

    private static void AddBox(ICollection<HudPrim> output, HudUnit unit,
                               HudPresentationContext context, double x, double y)
    {
        var halfW = UnitValue(unit, "halfWidthDeg", unit.Placement.WidthDeg * 0.5) * context.PxPerDeg * EffectiveScale(unit.Placement, context);
        var halfH = UnitValue(unit, "halfHeightDeg", unit.Placement.HeightDeg * 0.5) * context.PxPerDeg * EffectiveScale(unit.Placement, context);
        output.Add(new HudPrim
        {
            ModuleId = unit.Source,
            SlotId = unit.Id,
            Kind = HudPrimKind.Polyline,
            Width = UnitValue(unit, "lineWidth", context.LineWidth),
            Filled = unit.Data.TryGetValue("filled", out var filled) && filled.AsBool(),
            Closed = true,
            Color = EffectiveColor(unit, context),
            Points =
            {
                (x - halfW, y - halfH), (x + halfW, y - halfH),
                (x + halfW, y + halfH), (x - halfW, y + halfH),
                (x - halfW, y - halfH),
            },
        });
    }

    private static void AddTape(ICollection<HudPrim> output, HudUnit unit,
                                HudPresentationContext context, double x, double y)
    {
        var horizontal = string.Equals(
            UnitText(unit, "orientation", "vertical"), "horizontal",
            StringComparison.OrdinalIgnoreCase);
        var halfLength = UnitValue(unit, "halfLengthPx",
            (horizontal ? unit.Placement.WidthDeg : unit.Placement.HeightDeg) * 0.5 * context.PxPerDeg);
        var value = UnitValue(unit, "value", 0);
        if (unit.Data.TryGetValue("valueExpression", out var valueExpr) && context.Eval is not null
            && !string.IsNullOrWhiteSpace(valueExpr.AsText()))
        {
            try
            {
                value = HudExpression.CompileCached(valueExpr.AsText(), context.Eval.Variables)
                    .Evaluate(context.Eval).AsNumber();
            }
            catch (HudExpressionException) { }
        }
        var anchored = unit.Data.TryGetValue("tickStep", out _)
                       && unit.Data.TryGetValue("labelStep", out _)
                       && unit.Data.TryGetValue("pixelsPerUnit", out _);
        var heightDeg = UnitValue(unit, "heightDeg", 0);
        var tickLenDeg = UnitValue(unit, "tickLenDeg", 0.9);
        var explicitTickLen = unit.Data.ContainsKey("tickLenDeg");
        var explicitMajorTickLen = unit.Data.ContainsKey("majorTickLenDeg");
        var labelGapDeg = UnitValue(unit, "labelGapDeg", 0.35);
        var tickDir = (int)Math.Round(UnitValue(unit, "tickDir", 0));
        var fontScale = UnitValue(unit, "fontScale", 1.0);
        HudDraw.Tape(output, new HudTapeSpec
        {
            Value = value,
            Min = UnitValue(unit, "min", double.MinValue),
            Max = UnitValue(unit, "max", double.MaxValue),
            TickStep = Math.Max(0.001, UnitValue(unit, "tickStep", 10)),
            HalfTickCount = Math.Max(1, (int)Math.Round(UnitValue(unit, "halfTickCount", 5))),
            MajorEvery = Math.Max(1, (int)Math.Round(UnitValue(unit, "majorEvery", 5))),
            LabelStep = Math.Max(0.0001, UnitValue(unit, "labelStep", 0)),
            Anchored = anchored,
            PixelsPerUnit = UnitValue(unit, "pixelsPerUnit", 0),
            TickDirection = tickDir,
            // Preserve the historical auto lengths for data that never set tickLenDeg.
            // Explicit tickLenDeg / majorTickLenDeg now drive both anchored and scrolling tapes.
            TickLenPx = explicitTickLen ? tickLenDeg * context.PxPerDeg : (anchored ? 0.9 * context.PxPerDeg : 0),
            MajorTickLenPx = explicitMajorTickLen ? UnitValue(unit, "majorTickLenDeg", 0) * context.PxPerDeg : 0,
            LabelGapPx = labelGapDeg * context.PxPerDeg,
            LabelFormat = UnitText(unit, "labelFormat", "0"),
            ShowValueBox = unit.Data.TryGetValue("showValueBox", out var showBox) && showBox.AsBool(),
            ValueText = UnitText(unit, "valueText", ""),
            ValueBoxSide = UnitValue(unit, "valueBoxSide", 1),
            ShowTrend = unit.Data.TryGetValue("trendValue", out var trend),
            TrendValue = UnitValue(unit, "trendValue", 0),
            TrendPxPerUnit = UnitValue(unit, "trendPxPerUnit", 1),
            TrendMaxPx = UnitValue(unit, "trendMaxPx", 80),
            Orientation = horizontal ? HudTapeOrientation.Horizontal : HudTapeOrientation.Vertical,
            CenterX = x,
            CenterY = y,
            HalfLengthPx = Math.Max(1, anchored && heightDeg > 0
                ? heightDeg * 0.5 * context.PxPerDeg * EffectiveScale(unit.Placement, context)
                : halfLength),
            LineWidth = UnitValue(unit, "lineWidth", context.LineWidth),
            FontSize = context.FontSize * fontScale,
            Color = EffectiveColor(unit, context),
            AxisColor = OptionalColor(unit, "axisColor"),
            TickColor = OptionalColor(unit, "tickColor"),
            LabelColor = OptionalColor(unit, "labelColor"),
            ValueColor = OptionalColor(unit, "valueColor"),
            ValueBoxColor = OptionalColor(unit, "valueBoxColor"),
            TrendColor = OptionalColor(unit, "trendColor"),
            PointerColor = OptionalColor(unit, "pointerColor"),
            ModuleId = unit.Source,
            SlotId = unit.Id,
        });
        if (unit.Data.TryGetValue("altIsRadar", out var radar) && radar.AsBool())
        {
            output.Add(new HudPrim
            {
                ModuleId = unit.Source,
                SlotId = unit.Id + ".ra",
                Kind = HudPrimKind.Text,
                Text = "RA",
                Points = { (x + 8, y - halfLength - 10) },
                FontSize = context.FontSize * 0.85,
                Color = EffectiveColor(unit, context),
            });
        }
    }

    private static void AddGauge(ICollection<HudPrim> output, HudUnit unit,
                                 HudPresentationContext context, double x, double y)
    {
        var radius = UnitValue(unit, "radiusDeg", unit.Placement.WidthDeg * 0.5) * context.PxPerDeg;
        var value = UnitValue(unit, "value", 0);
        if (unit.Data.TryGetValue("valueExpression", out var valueExpr) && context.Eval is not null
            && !string.IsNullOrWhiteSpace(valueExpr.AsText()))
        {
            try
            {
                value = HudExpression.CompileCached(valueExpr.AsText(), context.Eval.Variables)
                    .Evaluate(context.Eval).AsNumber();
            }
            catch (HudExpressionException) { }
        }
        var showNeedle = !unit.Data.TryGetValue("showNeedle", out var needleValue) || needleValue.AsBool();
        var showValue = !unit.Data.TryGetValue("showValue", out var valueFlag) || valueFlag.AsBool();
        HudDraw.Gauge(output, new HudGaugeSpec
        {
            Value = value,
            Min = UnitValue(unit, "min", 0),
            Max = UnitValue(unit, "max", 100),
            CenterX = x,
            CenterY = y,
            RadiusPx = Math.Max(2, radius),
            StartDeg = UnitValue(unit, "startAngle", -135),
            SweepDeg = UnitValue(unit, "sweepAngle", 270),
            TickCount = Math.Max(2, (int)Math.Round(UnitValue(unit, "ticks", 10))),
            LineWidth = UnitValue(unit, "lineWidth", context.LineWidth),
            FontSize = context.FontSize * UnitValue(unit, "fontScale", 1.0),
            Color = EffectiveColor(unit, context),
            ArcColor = OptionalColor(unit, "arcColor"),
            TickColor = OptionalColor(unit, "tickColor"),
            NeedleColor = OptionalColor(unit, "needleColor"),
            ValueColor = OptionalColor(unit, "valueColor"),
            ShowNeedle = showNeedle,
            ShowValue = showValue,
            ModuleId = unit.Source,
            SlotId = unit.Id,
        });
    }

    private static void AddCircle(ICollection<HudPrim> output, HudUnit unit,
                                  HudPresentationContext context, double x, double y)
    {
        var radius = UnitValue(unit, "radiusDeg", unit.Placement.WidthDeg * 0.5)
                     * context.PxPerDeg * EffectiveScale(unit.Placement, context);
        if (radius <= 0) return;
        output.Add(new HudPrim
        {
            ModuleId = unit.Source,
            SlotId = unit.Id,
            Kind = HudPrimKind.Circle,
            Radius = radius,
            Width = UnitValue(unit, "lineWidth", context.LineWidth),
            Filled = unit.Data.TryGetValue("filled", out var filled) && filled.AsBool(),
            Color = EffectiveColor(unit, context),
            Points = { (x, y) },
        });
    }

    private static void AddArc(ICollection<HudPrim> output, HudUnit unit,
                               HudPresentationContext context, double x, double y)
    {
        var radius = UnitValue(unit, "radiusDeg", unit.Placement.WidthDeg * 0.5)
                     * context.PxPerDeg * EffectiveScale(unit.Placement, context);
        if (radius <= 0) return;
        HudDraw.Arc(output, new HudArcSpec
        {
            CenterX = x,
            CenterY = y,
            RadiusPx = radius,
            StartDeg = UnitValue(unit, "startAngle", -90),
            SweepDeg = UnitValue(unit, "sweepAngle", 90),
            LineWidth = UnitValue(unit, "lineWidth", context.LineWidth),
            Color = EffectiveColor(unit, context),
            ModuleId = unit.Source,
            SlotId = unit.Id,
        });
    }

    private static void AddArcTape(ICollection<HudPrim> output, HudUnit unit,
                                   HudPresentationContext context, double x, double y)
    {
        var px = context.PxPerDeg;
        var radius = UnitValue(unit, "radiusDeg", unit.Placement.WidthDeg * 0.5)
                     * px * EffectiveScale(unit.Placement, context);
        if (radius <= 0) return;
        var value = UnitValue(unit, "value", 0);
        if (unit.Data.TryGetValue("valueExpression", out var valueExpr) && context.Eval is not null
            && !string.IsNullOrWhiteSpace(valueExpr.AsText()))
        {
            try
            {
                value = HudExpression.CompileCached(valueExpr.AsText(), context.Eval.Variables)
                    .Evaluate(context.Eval).AsNumber();
            }
            catch (HudExpressionException) { }
        }
        var labelStep = UnitValue(unit, "labelStep", 3);
        var majorStep = UnitValue(unit, "majorTickStep", labelStep);
        var labelAlign = UnitText(unit, "labelAlign", "center").ToLowerInvariant() switch
        {
            "left" => HudAlign.Left,
            "right" => HudAlign.Right,
            _ => HudAlign.Center,
        };
        var tickDirection = UnitValue(unit, "tickDirection", 1) >= 0 ? 1 : -1;
        var lineWidth = UnitValue(unit, "lineWidth", context.LineWidth);
        HudDraw.ArcTape(output, new HudArcTapeSpec
        {
            Value = value,
            Min = UnitValue(unit, "min", double.MinValue),
            Max = UnitValue(unit, "max", double.MaxValue),
            Wrap = UnitValue(unit, "wrap", 0),
            CenterX = x,
            CenterY = y,
            RadiusPx = radius,
            CenterAngleDeg = UnitValue(unit, "centerAngleDeg", -90),
            SweepAngleDeg = UnitValue(unit, "sweepAngleDeg", 120),
            AnglePerUnitDeg = UnitValue(unit, "anglePerUnitDeg", 4),
            AnglePower = UnitValue(unit, "anglePower", 1.0),
            TickStep = UnitValue(unit, "tickStep", 1),
            LabelStep = labelStep,
            MajorTickStep = majorStep,
            TickLenPx = UnitValue(unit, "tickLenDeg", 0.6) * px,
            MajorTickLenPx = UnitValue(unit, "majorTickLenDeg", 1.2) * px,
            TickDirection = tickDirection,
            LabelDirection = (int)Math.Round(UnitValue(unit, "labelDirection", 0)),
            ValueDirection = (int)Math.Round(UnitValue(unit, "valueDirection", 0)),
            CenterMarkerDirection = (int)Math.Round(UnitValue(unit, "centerMarkerDirection", 0)),
            FadeEnds = UnitValue(unit, "fadeEnds", 0),
            LabelGapPx = UnitValue(unit, "labelGapDeg", 0.65) * px,
            FontSize = context.FontSize * UnitValue(unit, "fontScale", 1.0),
            LabelFormat = UnitText(unit, "labelFormat", "0"),
            LabelAlign = labelAlign,
            LineWidth = lineWidth,
            TickLineWidth = UnitValue(unit, "tickLineWidth", lineWidth * 0.85),
            Color = EffectiveColor(unit, context),
            ArcColor = OptionalColor(unit, "arcColor"),
            TickColor = OptionalColor(unit, "tickColor"),
            MajorTickColor = OptionalColor(unit, "majorTickColor"),
            LabelColor = OptionalColor(unit, "labelColor"),
            ValueColor = OptionalColor(unit, "valueColor"),
            ValueBoxColor = OptionalColor(unit, "valueBoxColor"),
            CenterMarkerColor = OptionalColor(unit, "centerMarkerColor"),
            ModuleId = unit.Source,
            SlotId = unit.Id,
            ShowArc = !unit.Data.TryGetValue("showArc", out var showArc) || showArc.AsBool(),
            ShowTicks = !unit.Data.TryGetValue("showTicks", out var showTicks) || showTicks.AsBool(),
            ShowLabels = !unit.Data.TryGetValue("showLabels", out var showLabels) || showLabels.AsBool(),
            ShowValue = !unit.Data.TryGetValue("showValue", out var showValue) || showValue.AsBool(),
            ValueBox = !unit.Data.TryGetValue("valueBox", out var valueBox) || valueBox.AsBool(),
            HideCenterLabels = !unit.Data.TryGetValue("hideCenterLabels", out var hideCenter) || hideCenter.AsBool(),
            ValueText = UnitText(unit, "valueText", ""),
            ValueGapPx = UnitValue(unit, "valueGapDeg", 4.0) * px,
            ValueFontSize = context.FontSize * UnitValue(unit, "valueFontScale", 1.3),
            ValueBoxLineWidth = UnitValue(unit, "valueBoxLineWidth", lineWidth * 1.15),
            ShowCenterMarker = unit.Data.TryGetValue("showCenterMarker", out var marker) && marker.AsBool(),
            CenterMarkerSizePx = UnitValue(unit, "centerMarkerSizeDeg", 0.7) * px,
            CenterMarkerGapPx = UnitValue(unit, "centerMarkerGapDeg", 0.5) * px,
        });
    }

    /// <summary>
    /// 3D planar arrow: a flat cursor-dart lying on a HUD-fixed plane through the unit origin.
    /// The plane is tilted by tiltX/Y/Z (degrees, applied in X → Y → Z order around the HUD axes);
    /// the arrow sits at origin + distance·(cos θ, sin θ) in plane space and points along θ
    /// (or θ+180 when inward). Vertices are perspective-projected with the HUD FOV. Optional
    /// labelExpression is drawn just below the projected arrow base.
    /// </summary>
    private static void AddPlaneArrow(ICollection<HudPrim> output, HudUnit unit,
                                      HudPresentationContext context, double x, double y)
    {
        var px = context.PxPerDeg;
        var scale = EffectiveScale(unit.Placement, context);
        var ox = (x - context.WidthPx * 0.5) / px;
        var oy = (context.HeightPx * 0.5 - y) / px;
        double Num(string key, double fallback)
        {
            if (!unit.Data.TryGetValue(key, out var value)) return fallback;
            var text = value.AsText().Trim();
            return double.TryParse(text, System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out var parsed) ? parsed : fallback;
        }
        double Eval(string key, double fallback)
        {
            if (context.Eval is null || !unit.Data.TryGetValue(key, out var expr)
                || string.IsNullOrWhiteSpace(expr.AsText())) return fallback;
            try
            {
                return HudExpression.CompileCached(expr.AsText(), context.Eval.Variables)
                    .Evaluate(context.Eval).AsNumber();
            }
            catch (HudExpressionException) { return fallback; }
        }
        var theta = Eval("directionExpression", Num("directionDeg", 0)) * Math.PI / 180.0;
        var tx = Num("tiltXDeg", 0) * Math.PI / 180.0;
        var ty = Num("tiltYDeg", 0) * Math.PI / 180.0;
        var tz = Num("tiltZDeg", 0) * Math.PI / 180.0;
        var distance = Math.Max(0.0, Num("distanceDeg", 8.0)) * scale;
        var length = Math.Max(0.01, Num("lengthDeg", 3.0)) * scale;
        var width = Math.Max(0.01, Num("widthDeg", 1.0)) * scale;
        var notch = Math.Clamp(Num("notch", 0.28), 0.0, 0.95);
        var cameraDeg = Math.Max(8.0, Num("perspectiveDeg", 60.0));
        var inward = unit.Data.TryGetValue("inward", out var inwardValue) && inwardValue.AsBool();

        // Plane-local (x right, y up, z toward viewer) → HUD axes, rotation order X → Y → Z.
        (double X, double Y, double Z) Rotate3(double u, double v, double w)
        {
            var cx = Math.Cos(tx); var sx = Math.Sin(tx);
            var y1 = v * cx - w * sx; var z1 = v * sx + w * cx;
            var cy = Math.Cos(ty); var sy = Math.Sin(ty);
            var x2 = u * cy + z1 * sy; var z2 = -u * sy + z1 * cy;
            var cz = Math.Cos(tz); var sz = Math.Sin(tz);
            return (x2 * cz - y1 * sz, x2 * sz + y1 * cz, z2);
        }
        (double X, double Y) Project3(double u, double v, double w)
        {
            var p = Rotate3(u, v, w);
            var depth = Math.Max(1.0, cameraDeg - p.Z);
            var sxDeg = (ox + p.X) * cameraDeg / depth;
            var syDeg = (oy + p.Y) * cameraDeg / depth;
            return (context.WidthPx * 0.5 + sxDeg * px, context.HeightPx * 0.5 - syDeg * px);
        }

        // Arrow centre on the plane: origin + distance·(cos θ, sin θ).
        var pu = distance * Math.Cos(theta);
        var pv = distance * Math.Sin(theta);
        var phi = theta + (inward ? Math.PI : 0.0);
        var fx = Math.Cos(phi); var fy = Math.Sin(phi);
        var rx = fy; var ry = -fx; // right of the arrow's forward direction
        // Tilt-angle multiplier: when the arrow points sideways (its width axis is nearly
        // edge-on to the camera), roll the dart about its forward heading axis so the width
        // opens back toward the screen. Multiplier scales how much tilt is allowed to roll it.
        var rollMultiplier = Math.Clamp(Num("tiltRollMultiplier", 1.0), 0.0, 4.0);
        var roll = 0.0;
        if (Math.Abs(tx) > 1e-9 || Math.Abs(ty) > 1e-9 || Math.Abs(tz) > 1e-9)
        {
            var fw = Rotate3(fx, fy, 0);
            var rw = Rotate3(rx, ry, 0);
            var nw = Rotate3(0, 0, 1);
            var bx = fw.Y * rw.Z - fw.Z * rw.Y;
            var by = fw.Z * rw.X - fw.X * rw.Z;
            // Screen-space shape flattening: 2D cross of forward/width projections
            // (1 = full face-on dart, 0 = collapsed to a line). Choose the roll direction that
            // grows |area| without flipping the arrow's width through zero.
            var area = fw.X * rw.Y - fw.Y * rw.X;
            var areaGain = fw.X * by - fw.Y * bx;
            var signA = area >= 0 ? 1.0 : -1.0;
            var psiOpt = Math.Atan2(signA * areaGain, Math.Abs(area));
            var tiltEffective = Math.Acos(Math.Clamp(Math.Abs(nw.Z), 0.0, 1.0));
            var compression = Math.Clamp(1.0 - Math.Abs(area), 0.0, 1.0);
            var rollLimit = tiltEffective * rollMultiplier * compression;
            roll = Math.Clamp(psiOpt, -rollLimit, rollLimit);
        }
        var rollCos = Math.Cos(roll); var rollSin = Math.Sin(roll);
        (double X, double Y) ArrowPoint(double s, double t) =>
            Project3(pu + fx * s + rx * t * rollCos, pv + fy * s + ry * t * rollCos, -t * rollSin);
        var halfLen = length * 0.5;
        var halfWid = width * 0.5;
        var baseCenter = (U: pu - fx * halfLen, V: pv - fy * halfLen);
        var polygon = new[]
        {
            ArrowPoint(halfLen, 0),
            ArrowPoint(-halfLen, halfWid),
            ArrowPoint(-halfLen + notch * length, 0),
            ArrowPoint(-halfLen, -halfWid),
        };
        var filled = unit.Data.TryGetValue("filled", out var filledValue) && filledValue.AsBool();
        var arrow = new HudPrim
        {
            ModuleId = unit.Source,
            SlotId = unit.Id,
            Kind = HudPrimKind.Polyline,
            Closed = true,
            Filled = filled,
            Width = UnitValue(unit, "lineWidth", context.LineWidth),
            Color = OptionalColor(unit, "arrowColor") ?? EffectiveColor(unit, context),
        };
        foreach (var point in polygon) arrow.Points.Add(point);
        output.Add(arrow);

        // Optional small label (e.g. distance) under the projected arrow base.
        var labelExpression = unit.Data.TryGetValue("labelExpression", out var labelExpr) ? labelExpr.AsText() : "";
        var labelLiteral = unit.Data.TryGetValue("labelText", out var labelText) ? labelText.AsText() : "";
        if (string.IsNullOrWhiteSpace(labelExpression) && string.IsNullOrWhiteSpace(labelLiteral)) return;
        // Keep the label beyond the arrow tail (in plane space, away from the tip) so it never
        // sits on the arrow body when the arrow points down/sideways; small screen-space nudge down.
        var labelBack = Num("labelBackDeg", 0.35) * scale;
        var (labelX, labelY) = Project3(baseCenter.U - fx * labelBack, baseCenter.V - fy * labelBack, 0);
        var labelGap = Num("labelGapDeg", 0.15) * px * scale;
        var labelUnit = new HudUnit
        {
            Id = unit.Id + ".label",
            Source = unit.Source,
            Role = unit.Role,
            Primitive = HudUnitPrimitive.Text,
            Placement = new HudUnitPlacement { Anchor = HudAnchor.Center, Scale = 1.0 },
            Color = OptionalColor(unit, "labelColor") ?? EffectiveColor(unit, context),
            Text = labelLiteral,
            Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["fontScale"] = HudValue.FromNumber(Num("labelFontScale", 0.85)),
                ["align"] = HudValue.FromText("center"),
                ["fontWeight"] = HudValue.FromText("SemiBold"),
            },
        };
        if (!string.IsNullOrWhiteSpace(labelExpression))
            labelUnit.Data["textExpression"] = HudValue.FromText(labelExpression);
        output.Add(TextPrim(labelUnit, context, labelX, labelY + labelGap));
    }

    private static void AddRingTape(ICollection<HudPrim> output, HudUnit unit,
                                    HudPresentationContext context, double x, double y)
    {
        var px = context.PxPerDeg;
        var designScale = px / Math.Max(1e-6, context.ReferencePxPerDeg);
        var placementScale = EffectiveScale(unit.Placement, context);
        var radius = UnitValue(unit, "radiusDeg", 12) * px * placementScale;
        if (radius <= 0) return;
        var value = UnitValue(unit, "value", 0);
        if (unit.Data.TryGetValue("valueExpression", out var valueExpr) && context.Eval is not null
            && !string.IsNullOrWhiteSpace(valueExpr.AsText()))
        {
            try
            {
                value = HudExpression.CompileCached(valueExpr.AsText(), context.Eval.Variables)
                    .Evaluate(context.Eval).AsNumber();
            }
            catch (HudExpressionException) { }
        }
        var labelStep = UnitValue(unit, "labelStep", 45);
        var labelAlign = UnitText(unit, "labelAlign", "center").ToLowerInvariant() switch
        {
            "left" => HudAlign.Left,
            "right" => HudAlign.Right,
            _ => HudAlign.Center,
        };
        var lineWidth = UnitValue(unit, "lineWidth", context.LineWidth / designScale) * designScale;
        var currentAngle = UnitValue(unit, "currentAngleDeg", 30);
        var rotationDeg = UnitValue(unit, "rotationDeg", 0);
        if (unit.Data.TryGetValue("rotationExpression", out var rotationExpr) && context.Eval is not null
            && !string.IsNullOrWhiteSpace(rotationExpr.AsText()))
        {
            try
            {
                rotationDeg = HudExpression.CompileCached(rotationExpr.AsText(), context.Eval.Variables)
                    .Evaluate(context.Eval).AsNumber();
            }
            catch (HudExpressionException) { }
        }
        var localRing = new List<HudPrim>();
        HudDraw.RingTape(localRing, new HudRingTapeSpec
        {
            Value = value,
            Min = UnitValue(unit, "min", 0),
            Max = UnitValue(unit, "max", 360),
            Wrap = UnitValue(unit, "wrap", 360),
            CenterX = x,
            CenterY = y,
            RadiusPx = radius,
            DeflectionPx = UnitValue(unit, "deflectionPx", 64) * designScale * placementScale,
            VisibleStartDeg = UnitValue(unit, "visibleStartDeg", 0),
            VisibleEndDeg = UnitValue(unit, "visibleEndDeg", 360),
            CurrentAngleDeg = currentAngle,
            AnglePerUnitDeg = UnitValue(unit, "anglePerUnitDeg", 1.0),
            TickStep = UnitValue(unit, "tickStep", 15),
            LabelStep = labelStep,
            MajorTickStep = UnitValue(unit, "majorTickStep", labelStep),
            TickLenPx = UnitValue(unit, "tickLenDeg", 0.55) * px * placementScale,
            MajorTickLenPx = UnitValue(unit, "majorTickLenDeg", 0.95) * px * placementScale,
            EmphasisTickLenPx = UnitValue(unit, "emphasisTickLenDeg", 0) * px * placementScale,
            MajorTickLineWidth = UnitValue(unit, "majorTickLineWidth", 0) * designScale,
            EmphasisTickLineWidth = UnitValue(unit, "emphasisTickLineWidth", 0) * designScale,
            EmphasisTickStep = UnitValue(unit, "emphasisTickStep", 0),
            EmphasisCount = (int)Math.Round(UnitValue(unit, "emphasisCount", 4)),
            EmphasisGapDeg = UnitValue(unit, "emphasisGapDeg", 2.0),
            TickHorizontal = !unit.Data.TryGetValue("tickHorizontal", out var tickHorizontal) || tickHorizontal.AsBool(),
            TickOrientation = UnitText(unit, "tickOrientation", ""),
            TickAngleDeg = UnitValue(unit, "tickAngleDeg", 0),
            TickDirection = (int)Math.Round(UnitValue(unit, "tickDirection", 1)),
            LabelDirection = (int)Math.Round(UnitValue(unit, "labelDirection", 1)),
            ValueDirection = (int)Math.Round(UnitValue(unit, "valueDirection", 1)),
            ValueAngleDeg = unit.Data.ContainsKey("valueAngleDeg") ? UnitValue(unit, "valueAngleDeg", currentAngle) : double.NaN,
            ValueOffsetXPx = UnitValue(unit, "valueOffsetX", 0) * designScale * placementScale,
            ValueOffsetYPx = UnitValue(unit, "valueOffsetY", 0) * designScale * placementScale,
            LabelGapPx = UnitValue(unit, "labelGapDeg", 0.45) * px * placementScale,
            LabelOffsetPx = UnitValue(unit, "labelOffsetDeg", 0) * px * placementScale,
            FontSize = context.FontSize * UnitValue(unit, "fontScale", 0.95),
            LabelFormat = UnitText(unit, "labelFormat", "0"),
            LabelAlign = labelAlign,
            LineWidth = lineWidth,
            TickLineWidth = UnitValue(unit, "tickLineWidth", lineWidth * 0.7 / designScale) * designScale,
            Color = EffectiveColor(unit, context),
            SpineColor = OptionalColor(unit, "spineColor"),
            TickColor = OptionalColor(unit, "tickColor"),
            MajorTickColor = OptionalColor(unit, "majorTickColor"),
            EmphasisTickColor = OptionalColor(unit, "emphasisTickColor"),
            LabelColor = OptionalColor(unit, "labelColor"),
            MarkerColor = OptionalColor(unit, "markerColor"),
            ValueColor = OptionalColor(unit, "valueColor"),
            ValueBoxColor = OptionalColor(unit, "valueBoxColor"),
            ModuleId = unit.Source,
            SlotId = unit.Id,
            ShowSpine = !unit.Data.TryGetValue("showSpine", out var showSpine) || showSpine.AsBool(),
            ShowTicks = !unit.Data.TryGetValue("showTicks", out var showTicks) || showTicks.AsBool(),
            ShowLabels = !unit.Data.TryGetValue("showLabels", out var showLabels) || showLabels.AsBool(),
            ShowValue = !unit.Data.TryGetValue("showValue", out var showValue) || showValue.AsBool(),
            ValueBox = !unit.Data.TryGetValue("valueBox", out var valueBox) || valueBox.AsBool(),
            HideCurrentLabel = !unit.Data.TryGetValue("hideCurrentLabel", out var hideCurrent) || hideCurrent.AsBool(),
            ValueGapPx = UnitValue(unit, "valueGapDeg", 1.8) * px * placementScale,
            ValueFontSize = context.FontSize * UnitValue(unit, "valueFontScale", 1.15),
            ValueBoxLineWidth = UnitValue(unit, "valueBoxLineWidth", lineWidth * 1.15 / designScale) * designScale,
            Perspective = UnitValue(unit, "perspective", 0.25),
            FarFade = UnitValue(unit, "farFade", 0.45),
            Glow = unit.Data.TryGetValue("glow", out var glow) && glow.AsBool(),
            // glowWidth is a WIDTH MULTIPLIER, not a pixel size: the glow stroke already
            // scales with the (design-scaled) base line width. Scaling the multiplier by
            // designScale too made glow 3× too wide at 1440p/4K (huge blocky halos).
            GlowWidth = UnitValue(unit, "glowWidth", 4.2),
            GlowAlpha = UnitValue(unit, "glowAlpha", 0.16),
            GlowLayers = (int)Math.Round(UnitValue(unit, "glowLayers", 2)),
        });
        if (Math.Abs(rotationDeg) > 1e-9)
        {
            // Roll the whole ladder around the ring centre (like the built-in attitude ladder):
            // positions rotate; text stays upright, matching EngineAttitudeFeature.RotatedText.
            var rad = rotationDeg * Math.PI / 180.0;
            var cos = Math.Cos(rad);
            var sin = Math.Sin(rad);
            foreach (var prim in localRing)
            {
                for (var pi = 0; pi < prim.Points.Count; pi++)
                {
                    var dx = prim.Points[pi].X - x;
                    var dy = prim.Points[pi].Y - y;
                    prim.Points[pi] = (x + dx * cos - dy * sin, y + dx * sin + dy * cos);
                }
            }
        }
        foreach (var prim in localRing) output.Add(prim);
    }

    /// <summary>Cheap faux glow: wider translucent copies behind line-like primitives when data.glow=true.</summary>
    private static void AddWithGlow(ICollection<HudPrim> output, List<HudPrim> local, HudUnit unit)
    {
        // RingTape builds its own depth-aware glow inside HudDraw.RingTape.
        if (unit.Primitive == HudUnitPrimitive.RingTape)
        {
            foreach (var prim in local) output.Add(prim);
            return;
        }
        var glow = unit.Data.TryGetValue("glow", out var glowValue) && glowValue.AsBool();
        if (!glow)
        {
            foreach (var prim in local) output.Add(prim);
            return;
        }
        var widthMult = Math.Clamp(UnitValue(unit, "glowWidth", 4.2), 1.2, 12.0);
        var glowAlpha = Math.Clamp(UnitValue(unit, "glowAlpha", 0.16), 0.01, 0.8);
        var layers = Math.Clamp((int)Math.Round(UnitValue(unit, "glowLayers", 2)), 1, 4);
        for (var layer = layers; layer >= 1; layer--)
        {
            var t = layer / (double)layers;
            var factor = 1.0 + (widthMult - 1.0) * t;
            foreach (var prim in local)
            {
                if (prim.Kind is HudPrimKind.Text || prim.Filled) continue;
                var g = prim.Clone();
                g.Width = Math.Max(0.5, prim.Width * factor);
                var pc = prim.Color;
                g.Color = new HudColor(pc.R, pc.G, pc.B,
                    (byte)Math.Clamp(pc.A * glowAlpha * (layer == layers ? 0.55 : 1.0), 0, 255));
                output.Add(g);
            }
        }
        foreach (var prim in local) output.Add(prim);
    }

    // ---- Threshold bar / arc band / cross ------------------------------------------------
    private static double ResolveValue(HudUnit unit, HudPresentationContext context, double fallback)
    {
        var value = UnitValue(unit, "value", fallback);
        if (unit.Data.TryGetValue("valueExpression", out var valueExpr) && context.Eval is not null
            && !string.IsNullOrWhiteSpace(valueExpr.AsText()))
        {
            try
            {
                value = HudExpression.CompileCached(valueExpr.AsText(), context.Eval.Variables)
                    .Evaluate(context.Eval).AsNumber();
            }
            catch (HudExpressionException) { }
        }
        return value;
    }

    private static bool UnitFlag(HudUnit unit, string key, bool fallback) =>
        unit.Data.TryGetValue(key, out var value) ? value.AsBool() : fallback;

    private static HudColor? OptionalColor(HudUnit unit, string key)
    {
        if (!unit.Data.TryGetValue(key, out var value)) return null;
        var text = value.AsText();
        if (string.IsNullOrWhiteSpace(text) || text.Equals("none", StringComparison.OrdinalIgnoreCase)
            || text.Equals("transparent", StringComparison.OrdinalIgnoreCase)) return null;
        return TryParseColor(text, out var color) ? color : null;
    }

    private static double UnitRatio(double value, double min, double max) =>
        max <= min ? (value >= max ? 1 : 0) : Math.Clamp((value - min) / (max - min), 0, 1);

    private static double ParseNumber(string text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : double.NaN;

    private static List<HudBarThreshold> ParseThresholds(string? text, double min, double max)
    {
        var list = new List<HudBarThreshold>();
        if (string.IsNullOrWhiteSpace(text)) return list;
        foreach (var raw in text.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = raw.Split(':', StringSplitOptions.TrimEntries);
            var value = ParseNumber(parts[0]);
            if (double.IsNaN(value)) continue;
            HudColor? color = parts.Length > 1 && TryParseColor(parts[1], out var parsed) ? parsed : null;
            var label = parts.Length > 2 ? string.Join(":", parts.Skip(2)).Trim() : "";
            list.Add(new HudBarThreshold(UnitRatio(value, min, max), color, label));
        }
        return list;
    }

    private static List<HudBarZone> ParseZones(string? text, double min, double max)
    {
        var list = new List<HudBarZone>();
        if (string.IsNullOrWhiteSpace(text)) return list;
        foreach (var raw in text.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = raw.Split(':', StringSplitOptions.TrimEntries);
            if (parts.Length < 2) continue;
            var from = ParseNumber(parts[0]);
            var to = ParseNumber(parts[1]);
            if (double.IsNaN(from) || double.IsNaN(to)) continue;
            HudColor? color = parts.Length > 2 && TryParseColor(parts[2], out var parsed) ? parsed : null;
            double? alpha = null;
            if (parts.Length > 3 && double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var a))
                alpha = Math.Clamp(a, 0, 1);
            list.Add(new HudBarZone(UnitRatio(from, min, max), UnitRatio(to, min, max), color, alpha));
        }
        return list;
    }

    private static List<HudBarTick> ParseTicks(string? text, double min, double max)
    {
        var list = new List<HudBarTick>();
        if (string.IsNullOrWhiteSpace(text)) return list;
        foreach (var raw in text.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = raw.Split(':', 2, StringSplitOptions.TrimEntries);
            var value = ParseNumber(parts[0]);
            if (double.IsNaN(value)) continue;
            var label = parts.Length > 1 ? parts[1].Trim() : "";
            list.Add(new HudBarTick(UnitRatio(value, min, max), label));
        }
        return list;
    }

    private static HudBarTickSide ParseTickSide(string? text, HudBarTickSide fallback) =>
        (text ?? "").Trim().ToLowerInvariant() switch
        {
            "inside" => HudBarTickSide.Inside,
            "outside" => HudBarTickSide.Outside,
            "both" => HudBarTickSide.Both,
            _ => fallback,
        };

    private static bool FillFromEnd(string text) =>
        text.Trim().ToLowerInvariant() is "end" or "top" or "right" or "reverse" or "true" or "1";

    private static bool ValueAtMarker(string text) =>
        !(text.Trim().ToLowerInvariant() is "end" or "fixed" or "max");

    private static void AddBar(ICollection<HudPrim> output, HudUnit unit,
                               HudPresentationContext context, double x, double y)
    {
        var px = context.PxPerDeg;
        var scale = EffectiveScale(unit.Placement, context);
        var vertical = !string.Equals(UnitText(unit, "orientation", "vertical"), "horizontal",
            StringComparison.OrdinalIgnoreCase);
        var lengthDeg = UnitValue(unit, "lengthDeg", vertical ? unit.Placement.HeightDeg : unit.Placement.WidthDeg);
        if (lengthDeg <= 0) lengthDeg = 20;
        var thicknessDeg = UnitValue(unit, "thicknessDeg", vertical ? unit.Placement.WidthDeg : unit.Placement.HeightDeg);
        if (thicknessDeg <= 0) thicknessDeg = 1.6;
        var min = UnitValue(unit, "min", 0);
        var max = UnitValue(unit, "max", 100);
        var lineWidth = UnitValue(unit, "lineWidth", context.LineWidth);
        var fontScale = UnitValue(unit, "fontScale", 1.0) * scale;
        var fillFromEnd = FillFromEnd(UnitText(unit, "fillFrom", "start"));

        HudDraw.Bar(output, new HudBarSpec
        {
            Vertical = vertical,
            CenterX = x,
            CenterY = y,
            LengthPx = Math.Max(0.1, lengthDeg * px * scale),
            ThicknessPx = Math.Max(0.1, thicknessDeg * px * scale),
            Value = ResolveValue(unit, context, 0),
            Min = min,
            Max = max,
            FillFromEnd = fillFromEnd,
            ShowFill = UnitFlag(unit, "showFill", true),
            ShowTrack = UnitFlag(unit, "showTrack", true),
            LineWidth = lineWidth,
            Color = EffectiveColor(unit, context),
            TrackColor = OptionalColor(unit, "trackColor"),
            TrackAlpha = UnitValue(unit, "trackAlpha", 0),
            BorderColor = OptionalColor(unit, "borderColor"),
            FillColor = OptionalColor(unit, "fillColor"),
            FillAlpha = UnitValue(unit, "fillAlpha", 1),
            Thresholds = ParseThresholds(UnitText(unit, "thresholds", ""), min, max),
            Zones = ParseZones(UnitText(unit, "zones", ""), min, max),
            Ticks = ParseTicks(UnitText(unit, "ticks", ""), min, max),
            ThresholdOvershootPx = UnitValue(unit, "thresholdOvershootDeg", 0.12) * px * scale,
            ThresholdLineWidth = UnitValue(unit, "thresholdLineWidth", lineWidth * 1.15),
            ThresholdFontSize = context.FontSize * fontScale * UnitValue(unit, "thresholdFontScale", 0.8),
            ThresholdLabelGapPx = UnitValue(unit, "thresholdLabelGapDeg", 0.25) * px,
            ThresholdColor = OptionalColor(unit, "thresholdColor"),
            TickLenPx = UnitValue(unit, "tickLenDeg", 0.25) * px * scale,
            TickSide = ParseTickSide(UnitText(unit, "tickSide", "both"), HudBarTickSide.Both),
            TickLineWidth = UnitValue(unit, "tickLineWidth", lineWidth * 0.9),
            TickFontSize = context.FontSize * fontScale * UnitValue(unit, "tickFontScale", 0.72),
            TickColor = OptionalColor(unit, "tickColor"),
            ShowValueMarker = UnitFlag(unit, "showValueMarker", true),
            ValueMarkerColor = OptionalColor(unit, "valueMarkerColor"),
            ValueMarkerWidth = UnitValue(unit, "valueMarkerWidth", lineWidth * 1.35),
            ValueMarkerOvershootPx = UnitValue(unit, "valueMarkerOvershootDeg", 0.12) * px * scale,
            ShowValue = UnitFlag(unit, "showValue", false),
            ValueText = UnitText(unit, "valueText", ""),
            ValueFormat = UnitText(unit, "valueFormat", "0"),
            Unit = UnitText(unit, "unit", ""),
            ValueFontSize = context.FontSize * fontScale * UnitValue(unit, "valueFontScale", 1.0),
            ValueColor = OptionalColor(unit, "valueColor"),
            ValueGapPx = UnitValue(unit, "valueGapDeg", 0.3) * px,
            ValueAtMarker = ValueAtMarker(UnitText(unit, "valueAt", "marker")),
            FontFamily = context.FontFamily,
            ModuleId = unit.Source,
            SlotId = unit.Id,
        });
    }

    private static void AddArcBand(ICollection<HudPrim> output, HudUnit unit,
                                   HudPresentationContext context, double x, double y)
    {
        var px = context.PxPerDeg;
        var scale = EffectiveScale(unit.Placement, context);
        var radiusDeg = UnitValue(unit, "radiusDeg", unit.Placement.WidthDeg > 0 ? unit.Placement.WidthDeg * 0.5 : 10);
        var thicknessDeg = UnitValue(unit, "thicknessDeg", 1.2);
        if (radiusDeg <= 0 || thicknessDeg <= 0) return;
        var min = UnitValue(unit, "min", 0);
        var max = UnitValue(unit, "max", 100);
        var lineWidth = UnitValue(unit, "lineWidth", context.LineWidth);
        var fontScale = UnitValue(unit, "fontScale", 1.0) * scale;

        HudDraw.ArcBand(output, new HudArcBandSpec
        {
            CenterX = x,
            CenterY = y,
            RadiusPx = radiusDeg * px * scale,
            ThicknessPx = Math.Max(0.5, thicknessDeg * px * scale),
            StartDeg = UnitValue(unit, "startAngle", -90),
            SweepDeg = UnitValue(unit, "sweepAngle", 360),
            Value = ResolveValue(unit, context, 0),
            Min = min,
            Max = max,
            FillFromEnd = FillFromEnd(UnitText(unit, "fillFrom", "start")),
            ShowFill = UnitFlag(unit, "showFill", true),
            ShowTrack = UnitFlag(unit, "showTrack", true),
            LineWidth = lineWidth,
            Color = EffectiveColor(unit, context),
            TrackColor = OptionalColor(unit, "trackColor"),
            TrackAlpha = UnitValue(unit, "trackAlpha", 0.22),
            FillColor = OptionalColor(unit, "fillColor"),
            FillAlpha = UnitValue(unit, "fillAlpha", 1),
            Thresholds = ParseThresholds(UnitText(unit, "thresholds", ""), min, max),
            Zones = ParseZones(UnitText(unit, "zones", ""), min, max),
            Ticks = ParseTicks(UnitText(unit, "ticks", ""), min, max),
            ZoneAlpha = UnitValue(unit, "zoneAlpha", 0.35),
            ThresholdOvershootPx = UnitValue(unit, "thresholdOvershootDeg", 0.12) * px * scale,
            ThresholdLineWidth = UnitValue(unit, "thresholdLineWidth", lineWidth * 1.15),
            ThresholdFontSize = context.FontSize * fontScale * UnitValue(unit, "thresholdFontScale", 0.8),
            ThresholdLabelGapPx = UnitValue(unit, "thresholdLabelGapDeg", 0.25) * px,
            ThresholdColor = OptionalColor(unit, "thresholdColor"),
            TickLenPx = UnitValue(unit, "tickLenDeg", 0.25) * px * scale,
            TickSide = ParseTickSide(UnitText(unit, "tickSide", "outside"), HudBarTickSide.Outside),
            TickLineWidth = UnitValue(unit, "tickLineWidth", lineWidth * 0.9),
            TickFontSize = context.FontSize * fontScale * UnitValue(unit, "tickFontScale", 0.72),
            TickColor = OptionalColor(unit, "tickColor"),
            ShowValueMarker = UnitFlag(unit, "showValueMarker", true),
            ValueMarkerColor = OptionalColor(unit, "valueMarkerColor"),
            ValueMarkerWidth = UnitValue(unit, "valueMarkerWidth", lineWidth * 1.35),
            ValueMarkerOvershootPx = UnitValue(unit, "valueMarkerOvershootDeg", 0.12) * px * scale,
            ShowValue = UnitFlag(unit, "showValue", false),
            ValueText = UnitText(unit, "valueText", ""),
            ValueFormat = UnitText(unit, "valueFormat", "0"),
            Unit = UnitText(unit, "unit", ""),
            ValueFontSize = context.FontSize * fontScale * UnitValue(unit, "valueFontScale", 1.0),
            ValueColor = OptionalColor(unit, "valueColor"),
            ValueAtMarker = string.Equals(UnitText(unit, "valueAt", "center"), "marker", StringComparison.OrdinalIgnoreCase),
            ValueGapPx = UnitValue(unit, "valueGapDeg", 0.3) * px,
            FontFamily = context.FontFamily,
            ModuleId = unit.Source,
            SlotId = unit.Id,
        });
    }

    private static void AddCross(ICollection<HudPrim> output, HudUnit unit,
                                 HudPresentationContext context, double x, double y)
    {
        var px = context.PxPerDeg;
        var scale = EffectiveScale(unit.Placement, context);
        var sizeDeg = UnitValue(unit, "sizeDeg", unit.Placement.WidthDeg > 0 ? unit.Placement.WidthDeg * 0.5 : 1.2);
        if (sizeDeg <= 0) sizeDeg = 1.2;
        var style = UnitText(unit, "style", "x").Trim().ToLowerInvariant();
        var rotation = UnitValue(unit, "rotationDeg", 0);
        if (unit.Data.TryGetValue("rotationExpression", out var rotExpr) && context.Eval is not null
            && !string.IsNullOrWhiteSpace(rotExpr.AsText()))
        {
            try
            {
                rotation = HudExpression.CompileCached(rotExpr.AsText(), context.Eval.Variables)
                    .Evaluate(context.Eval).AsNumber();
            }
            catch (HudExpressionException) { }
        }
        var lineWidth = UnitValue(unit, "lineWidth", context.LineWidth * 1.2);
        var ring = UnitFlag(unit, "showRing", UnitFlag(unit, "ring", false));
        var ringRadius = UnitValue(unit, "ringRadiusDeg", sizeDeg * 1.65);
        HudDraw.Cross(output, new HudCrossSpec
        {
            CenterX = x,
            CenterY = y,
            HalfSizePx = sizeDeg * px * scale,
            Plus = style is "plus" or "+" or "cross",
            GapPx = UnitValue(unit, "gapDeg", 0) * px * scale,
            RotationDeg = rotation,
            LineWidth = lineWidth,
            Color = EffectiveColor(unit, context),
            ShowRing = ring,
            RingRadiusPx = ringRadius * px * scale,
            RingLineWidth = UnitValue(unit, "ringLineWidth", lineWidth * 0.85),
            RingColor = OptionalColor(unit, "ringColor"),
            ModuleId = unit.Source,
            SlotId = unit.Id,
        });
    }

    private static void AddPolyline(ICollection<HudPrim> output, HudUnit unit,
                                    HudPresentationContext context, double x, double y)
    {
        if (!unit.Data.TryGetValue("points", out var pointsValue)) return;
        var text = pointsValue.AsText();
        if (string.IsNullOrWhiteSpace(text)) return;
        double rotationDeg = UnitValue(unit, "rotationDeg", 0);
        if (unit.Data.TryGetValue("rotationExpression", out var rotationExpr) && context.Eval is not null
            && !string.IsNullOrWhiteSpace(rotationExpr.AsText()))
        {
            try
            {
                rotationDeg = HudExpression.CompileCached(rotationExpr.AsText(), context.Eval.Variables)
                    .Evaluate(context.Eval).AsNumber();
            }
            catch (HudExpressionException) { }
        }
        var rotation = rotationDeg * Math.PI / 180.0;
        var cos = Math.Cos(rotation);
        var sin = Math.Sin(rotation);
        // Legacy HudPrim polylines default to closed; only an explicit closed=false opens them.
        var closed = !unit.Data.TryGetValue("closed", out var closedValue) || closedValue.AsBool();
        var dashDeg = UnitValue(unit, "dashDeg", 0);
        var gapDeg = UnitValue(unit, "gapDeg", 0);
        var points = new List<(double X, double Y)>();
        foreach (var pair in text.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split(',', StringSplitOptions.TrimEntries);
            if (parts.Length != 2) continue;
            if (!double.TryParse(parts[0], System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out var px) ||
                !double.TryParse(parts[1], System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out var py))
                continue;
            var rx = px * context.PxPerDeg;
            var ry = py * context.PxPerDeg;
            points.Add((x + rx * cos - ry * sin, y + rx * sin + ry * cos));
        }
        if (points.Count == 0) return;
        var width = UnitValue(unit, "lineWidth", context.LineWidth);
        var color = EffectiveColor(unit, context);
        if (dashDeg > 0.01 && gapDeg > 0.01)
        {
            var dashPx = dashDeg * context.PxPerDeg;
            var gapPx = gapDeg * context.PxPerDeg;
            var count = closed ? points.Count : points.Count - 1;
            for (var i = 0; i < count; i++)
            {
                var a = points[i];
                var b = points[(i + 1) % points.Count];
                var dx = b.X - a.X;
                var dy = b.Y - a.Y;
                var length = Math.Sqrt(dx * dx + dy * dy);
                if (length <= 0.001) continue;
                var ux = dx / length;
                var uy = dy / length;
                for (var at = 0.0; at < length; at += dashPx + gapPx)
                {
                    var end = Math.Min(length, at + dashPx);
                    output.Add(new HudPrim
                    {
                        ModuleId = unit.Source,
                        SlotId = unit.Id,
                        Kind = HudPrimKind.Line,
                        Width = width,
                        Color = color,
                        Points = { (a.X + ux * at, a.Y + uy * at), (a.X + ux * end, a.Y + uy * end) },
                    });
                }
            }
            return;
        }
        var prim = new HudPrim
        {
            ModuleId = unit.Source,
            SlotId = unit.Id,
            Kind = HudPrimKind.Polyline,
            Width = width,
            Filled = closed && unit.Data.TryGetValue("filled", out var filled) && filled.AsBool(),
            Closed = closed,
            Color = color,
        };
        foreach (var point in points) prim.Points.Add(point);
        output.Add(prim);
    }

    private static void AddLine(ICollection<HudPrim> output, HudUnit unit,
                                HudPresentationContext context, double x, double y)
    {
        var dx = UnitValue(unit, "dxDeg", 0) * context.PxPerDeg;
        var dy = UnitValue(unit, "dyDeg", 0) * context.PxPerDeg;
        output.Add(new HudPrim
        {
            ModuleId = unit.Source,
            SlotId = unit.Id,
            Kind = HudPrimKind.Line,
            Width = UnitValue(unit, "lineWidth", context.LineWidth),
            Color = EffectiveColor(unit, context),
            Points = { (x, y), (x + dx, y + dy) },
        });
    }

    private static (double X, double Y) ResolveAnchor(HudUnitPlacement placement,
                                                       HudPresentationContext context)
    {
        var x = placement.Anchor switch
        {
            HudAnchor.TopLeft or HudAnchor.MiddleLeft or HudAnchor.BottomLeft => 0,
            HudAnchor.TopRight or HudAnchor.MiddleRight or HudAnchor.BottomRight => context.WidthPx,
            _ => context.WidthPx * 0.5,
        };
        var y = placement.Anchor switch
        {
            HudAnchor.TopLeft or HudAnchor.TopCenter or HudAnchor.TopRight => 0,
            HudAnchor.BottomLeft or HudAnchor.BottomCenter or HudAnchor.BottomRight => context.HeightPx,
            _ => context.HeightPx * 0.5,
        };
        var offsetX = placement.OffsetXDeg + (context.AimMode ? placement.AimOffsetXDeg : 0);
        var offsetY = placement.OffsetYDeg + (context.AimMode ? placement.AimOffsetYDeg : 0);
        return (x + offsetX * context.PxPerDeg,
                y + offsetY * context.PxPerDeg);
    }

    private static HudUnitPlacement EffectivePlacement(HudUnit unit, HudPresentationContext context)
    {
        if (context.Eval is null) return unit.Placement;
        var p = unit.Placement;
        var x = Expr(p.OffsetXDeg, "offsetXExpression");
        var y = Expr(p.OffsetYDeg, "offsetYExpression");
        var scale = Expr(p.Scale, "scaleExpression");
        if (Math.Abs(x - p.OffsetXDeg) < 1e-9 && Math.Abs(y - p.OffsetYDeg) < 1e-9
            && Math.Abs(scale - p.Scale) < 1e-9)
            return p;
        return new HudUnitPlacement
        {
            Anchor = p.Anchor,
            OffsetXDeg = x,
            OffsetYDeg = y,
            Scale = scale,
            WidthDeg = p.WidthDeg,
            HeightDeg = p.HeightDeg,
            VisibleInAim = p.VisibleInAim,
            AimOffsetXDeg = p.AimOffsetXDeg,
            AimOffsetYDeg = p.AimOffsetYDeg,
            AimScale = p.AimScale,
        };

        double Expr(double fallback, string key)
        {
            if (!unit.Data.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value.AsText()))
                return fallback;
            try
            {
                return HudExpression.CompileCached(value.AsText(), context.Eval.Variables).Evaluate(context.Eval).AsNumber();
            }
            catch (HudExpressionException)
            {
                return fallback;
            }
        }
    }

    private static HudUnit CloneWithPlacement(HudUnit unit, HudUnitPlacement placement) => new()
    {
        Id = unit.Id,
        Source = unit.Source,
        Role = unit.Role,
        Primitive = unit.Primitive,
        Placement = placement,
        Text = unit.Text,
        StyleId = unit.StyleId,
        AnimationId = unit.AnimationId,
        Visible = unit.Visible,
        Color = unit.Color,
        Data = unit.Data,
        Children = unit.Children,
    };

    private static HudColor EffectiveColor(HudUnit unit, HudPresentationContext context)
    {
        HudColor color;
        if (unit.Color is { } fixedColor)
        {
            color = fixedColor;
        }
        else if (unit.Data.TryGetValue("color", out var token) && !string.IsNullOrWhiteSpace(token.AsText()))
        {
            color = HudStyleResolver.ResolveColor(token.AsText(), context.Theme ?? new HudThemeTokens());
        }
        else if (context.Eval is not null && unit.Data.TryGetValue("colorExpression", out var expr)
            && !string.IsNullOrWhiteSpace(expr.AsText()))
        {
            color = context.Color;
            try
            {
                var text = HudExpression.CompileCached(expr.AsText(), context.Eval.Variables).Evaluate(context.Eval).AsText();
                if (TryParseColor(text, out var parsed)) color = parsed;
            }
            catch (HudExpressionException)
            {
                // Keep the context color.
            }
        }
        else
        {
            color = context.Color;
        }
        if (unit.Data.TryGetValue("opacity", out var opacityValue))
        {
            var opacity = Math.Clamp(opacityValue.AsNumber(), 0, 1);
            color = new HudColor(color.R, color.G, color.B, (byte)Math.Clamp((int)(color.A * opacity), 0, 255));
        }
        return color;
    }

    private static bool TryParseColor(string text, out HudColor color)
    {
        color = default;
        text = text.Trim();
        if (text.StartsWith('#')) text = text[1..];
        if (text.Length is not (6 or 8)) return false;
        if (!uint.TryParse(text, System.Globalization.NumberStyles.HexNumber, null, out var value))
            return false;
        if (text.Length == 6)
        {
            color = new HudColor((byte)(value >> 16), (byte)(value >> 8), (byte)value);
            return true;
        }
        color = new HudColor((byte)(value >> 16), (byte)(value >> 8), (byte)value, (byte)(value >> 24));
        return true;
    }

    private static double EffectiveScale(HudUnitPlacement placement, HudPresentationContext context) =>
        placement.Scale * (context.AimMode ? placement.AimScale : 1.0);

    private static string UnitText(HudUnit unit, string key, string fallback) =>
        unit.Data.TryGetValue(key, out var value) ? value.AsText() : fallback;

    private static double UnitValue(HudUnit unit, string key, double fallback) =>
        unit.Data.TryGetValue(key, out var value) ? value.AsNumber() : fallback;
}
