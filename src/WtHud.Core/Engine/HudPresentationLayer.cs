// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Customization;
using WtHud.Hud;

namespace WtHud.Engine;

public sealed class HudPresentationContext
{
    public double WidthPx { get; init; }
    public double HeightPx { get; init; }
    public double PxPerDeg { get; init; } = 1;
    public HudColor Color { get; init; } = new(255, 255, 255);
    public double LineWidth { get; init; } = 1;
    public double FontSize { get; init; } = 14;
    public bool AimMode { get; init; }
    public HudEvalContext? Eval { get; init; }
    public double? AnimationTimeSeconds { get; init; }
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
                    PresentUnit(child, context, output);
            PresentUnit(unit, context, output);
        }
    }

    private void PresentUnit(HudUnit unit, HudPresentationContext context, ICollection<HudPrim> output)
    {
        if (!unit.Visible) return;
        if (context.Eval is not null && unit.Data.TryGetValue("visibleExpression", out var visibleExpr)
            && !string.IsNullOrWhiteSpace(visibleExpr.AsText()))
        {
            try
            {
                if (!HudExpression.CompileCached(visibleExpr.AsText(), context.Eval.Variables?.Keys).Evaluate(context.Eval).AsBool())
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
            case HudUnitPrimitive.Polyline:
                AddPolyline(sink, renderUnit, context, x, y);
                break;
            case HudUnitPrimitive.Group:
                foreach (var child in unit.Children)
                    PresentUnit(child, context, output);
                break;
        }

        if (!isGroup && sink is List<HudPrim> local)
        {
            HudAnimate.Apply(local, unit, context);
            foreach (var prim in local) output.Add(prim);
        }
    }

    private static HudPrim TextPrim(HudUnit unit, HudPresentationContext context, double x, double y)
    {
        var text = unit.Text;
        if (context.Eval is not null && unit.Data.TryGetValue("textExpression", out var expr)
            && !string.IsNullOrWhiteSpace(expr.AsText()))
        {
            try
            {
                text = HudExpression.CompileCached(expr.AsText(), context.Eval.Variables?.Keys).Evaluate(context.Eval).AsText();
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
        HudDraw.Tape(output, new HudTapeSpec
        {
            Value = UnitValue(unit, "value", 0),
            Min = UnitValue(unit, "min", double.MinValue),
            Max = UnitValue(unit, "max", double.MaxValue),
            TickStep = Math.Max(0.001, UnitValue(unit, "tickStep", 10)),
            HalfTickCount = Math.Max(1, (int)Math.Round(UnitValue(unit, "halfTickCount", 5))),
            MajorEvery = Math.Max(1, (int)Math.Round(UnitValue(unit, "majorEvery", 5))),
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
            HalfLengthPx = Math.Max(1, halfLength),
            LineWidth = context.LineWidth,
            FontSize = context.FontSize,
            Color = EffectiveColor(unit, context),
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
        HudDraw.Gauge(output, new HudGaugeSpec
        {
            Value = UnitValue(unit, "value", 0),
            Min = UnitValue(unit, "min", 0),
            Max = UnitValue(unit, "max", 100),
            CenterX = x,
            CenterY = y,
            RadiusPx = Math.Max(2, radius),
            StartDeg = UnitValue(unit, "startAngle", -135),
            SweepDeg = UnitValue(unit, "sweepAngle", 270),
            TickCount = Math.Max(2, (int)Math.Round(UnitValue(unit, "ticks", 10))),
            LineWidth = context.LineWidth,
            FontSize = context.FontSize,
            Color = EffectiveColor(unit, context),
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

    private static void AddPolyline(ICollection<HudPrim> output, HudUnit unit,
                                    HudPresentationContext context, double x, double y)
    {
        if (!unit.Data.TryGetValue("points", out var pointsValue)) return;
        var text = pointsValue.AsText();
        if (string.IsNullOrWhiteSpace(text)) return;
        var prim = new HudPrim
        {
            ModuleId = unit.Source,
            SlotId = unit.Id,
            Kind = HudPrimKind.Polyline,
            Width = UnitValue(unit, "lineWidth", context.LineWidth),
            Filled = unit.Data.TryGetValue("filled", out var filled) && filled.AsBool(),
            Color = EffectiveColor(unit, context),
        };
        foreach (var pair in text.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split(',', StringSplitOptions.TrimEntries);
            if (parts.Length != 2) continue;
            if (!double.TryParse(parts[0], System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out var px) ||
                !double.TryParse(parts[1], System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out var py))
                continue;
            prim.Points.Add((x + px * context.PxPerDeg, y + py * context.PxPerDeg));
        }
        if (prim.Points.Count > 0) output.Add(prim);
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
                return HudExpression.CompileCached(value.AsText(), context.Eval.Variables?.Keys).Evaluate(context.Eval).AsNumber();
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
        if (unit.Color is { } fixedColor) return fixedColor;
        if (context.Eval is not null && unit.Data.TryGetValue("colorExpression", out var expr)
            && !string.IsNullOrWhiteSpace(expr.AsText()))
        {
            try
            {
                var text = HudExpression.CompileCached(expr.AsText(), context.Eval.Variables?.Keys).Evaluate(context.Eval).AsText();
                if (TryParseColor(text, out var color)) return color;
            }
            catch (HudExpressionException)
            {
                // Keep the context color.
            }
        }
        return context.Color;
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
