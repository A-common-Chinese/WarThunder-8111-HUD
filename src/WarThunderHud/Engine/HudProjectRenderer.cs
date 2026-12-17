// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;
using WtHud.Telemetry;

namespace WtHud;

/// <summary>
/// Renders a three-part 1.0 project (layout/modules/color) through the engine presentation layer.
/// Feature modules use the engine feature classes (heading/attitude/bank/fpm) and unit modules
/// use HudUnit primitives. Placement anchors/offsets live in the layout; missing modules are
/// skipped with a warning by the loader before this point.
/// </summary>
internal static class HudProjectRenderer
{
    public static List<HudPrim> Render(HudProject project, HudOptions opt, TelemetrySnapshot snap,
        AttitudeSolution att, HudCalibration cal, HudConfig cfg, HudEvalContext? eval,
        int w, int h, string? profileId = null)
    {
        var theme = project.ResolveTheme(profileId);
        var hudColor = HudStyleResolver.ResolveColor("hud", theme);
        var warnColor = HudStyleResolver.ResolveColor("warn", theme);
        var dangerColor = HudStyleResolver.ResolveColor("danger", theme);
        var px = cal.EffectivePxPerDeg(h);
        // 1.0 projects are designed against a 1280x720 reference. Scale all pixel-valued
        // content (unit fonts, tape spacing, line widths) with the screen height so custom
        // units follow the feature modules instead of staying at 720p pixel sizes.
        // Reference is the 1280x720 design canvas; derive it from the FOV directly because
        // live overlay calibration carries PxReferenceHeight = screen height.
        var referencePx = Math.Max(1e-6, 720.0 / Math.Max(5.0, cal.VerticalFovDeg));
        var resolutionScale = px / referencePx;
        var lineScale = Math.Max(1.0, 0.05 * px);
        var uiScale = project.Layout.UiScale > 0 ? project.Layout.UiScale : 1.0;
        var fontSize = (theme.FontSize > 0 ? theme.FontSize : 16) * resolutionScale;
        var context = new HudPresentationContext
        {
            WidthPx = w,
            HeightPx = h,
            PxPerDeg = px,
            Color = hudColor,
            LineWidth = lineScale,
            FontSize = fontSize,
            FontFamily = theme.FontFamily,
            Theme = theme,
            Eval = eval,
        };

        var units = new List<HudUnit>();
        var ordered = project.Layout.Placements
            .Select((placement, index) => (placement, index))
            .Where(x => x.placement.Enabled)
            .OrderBy(x => x.placement.Order)
            .ThenBy(x => x.index)
            .ToList();
        foreach (var (placement, _) in ordered)
        {
            if (string.IsNullOrWhiteSpace(placement.Module)) continue;
            if (!project.Modules.Modules.TryGetValue(placement.Module, out var module)) continue;
            if (!ModuleVisible(module, eval)) continue;
            var origin = OriginDeg(placement, w, h, px);
            if (module.Kind == HudModuleKinds.Feature)
            {
                BuildFeature(module, placement, origin, opt, snap, att, cal, cfg, eval, px, fontSize,
                    hudColor, warnColor, units);
            }
            else
            {
                foreach (var record in module.Units)
                {
                    var unit = record.ToUnit();
                    units.Add(ApplyPlacement(unit, placement, origin, module, resolutionScale, lineScale));
                }
            }
        }

        var prims = new List<HudPrim>();
        new HudPresentationLayer().Present(units, context, prims);
        if (opt.ShowSourceLabel)
        {
            var sourceText = att.Source switch
            {
                AttitudeSource.Game => "AHRS GAME",
                AttitudeSource.Estimated => "AHRS EST",
                _ => "AHRS N/A",
            };
            var sourceColor = att.Source == AttitudeSource.Estimated
                ? warnColor
                : new HudColor(hudColor.R, hudColor.G, hudColor.B, (byte)(hudColor.A * 0.55));
            prims.Add(new HudPrim
            {
                ModuleId = "sourceLabel",
                Kind = HudPrimKind.Text,
                Text = sourceText,
                Align = HudAlign.Left,
                FontSize = 0.72 * px,
                FontFamily = theme.FontFamily,
                Color = sourceColor,
                Points = { (w * 0.5 + 9.0 * px, h * 0.5 - cal.LayoutOffsetYDeg * px + 7.8 * px) },
            });
        }
        if (Math.Abs(uiScale - 1.0) > 1e-9)
        {
            // Uniform global HUD scale around the screen centre: keeps the target composition
            // (including mixed edge-anchored modules) intact while making the HUD usable at 4K.
            foreach (var prim in prims)
            {
                for (var i = 0; i < prim.Points.Count; i++)
                    prim.Points[i] = (w * 0.5 + (prim.Points[i].X - w * 0.5) * uiScale,
                                      h * 0.5 + (prim.Points[i].Y - h * 0.5) * uiScale);
                prim.FontSize *= uiScale;
                prim.Width *= uiScale;
                prim.Radius *= uiScale;
            }
        }
        return prims;
    }

    private static bool ModuleVisible(HudModuleDefinition module, HudEvalContext? eval)
    {
        if (module.Visibility is null) return true;
        if (string.IsNullOrWhiteSpace(module.Visibility.Expression)) return module.Visibility.Default;
        if (eval is null) return module.Visibility.Default;
        return HudVisibilityResolver.Resolve(module.Visibility, eval);
    }

    private static (double X, double Y) OriginDeg(HudPlacementDef placement, int w, int h, double px)
    {
        var wp = placement.WidthDeg * px;
        var hp = placement.HeightDeg * px;
        var ax = placement.Anchor switch
        {
            HudAnchor.TopLeft or HudAnchor.MiddleLeft or HudAnchor.BottomLeft => wp * 0.5,
            HudAnchor.TopRight or HudAnchor.MiddleRight or HudAnchor.BottomRight => w - wp * 0.5,
            _ => w * 0.5,
        };
        var ay = placement.Anchor switch
        {
            HudAnchor.TopLeft or HudAnchor.TopCenter or HudAnchor.TopRight => hp * 0.5,
            HudAnchor.BottomLeft or HudAnchor.BottomCenter or HudAnchor.BottomRight => h - hp * 0.5,
            _ => h * 0.5,
        };
        return ((ax + placement.Offset.X * px - w * 0.5) / px,
                (ay + placement.Offset.Y * px - h * 0.5) / px);
    }

    private static HudUnit ApplyPlacement(HudUnit unit, HudPlacementDef placement,
        (double X, double Y) origin, HudModuleDefinition module, double resolutionScale, double lineScale)
    {
        var data = new Dictionary<string, HudValue>(unit.Data, StringComparer.OrdinalIgnoreCase);
        // Module-level style / animation are inherited when the unit has no own value.
        if (module.Style is { } style)
        {
            if (!data.ContainsKey("color") && !string.IsNullOrWhiteSpace(style.Color))
                data["color"] = HudValue.FromText(style.Color!);
            if (!data.ContainsKey("opacity") && style.Opacity is { } opacity)
                data["opacity"] = HudValue.FromNumber(opacity);
            if (!data.ContainsKey("fontWeight") && !string.IsNullOrWhiteSpace(style.FontWeight))
                data["fontWeight"] = HudValue.FromText(style.FontWeight!);
        }
        if (!data.ContainsKey("animationMode") && module.Animation is { } anim
            && !string.IsNullOrWhiteSpace(anim.Mode)
            && !anim.Mode.Equals("none", StringComparison.OrdinalIgnoreCase))
        {
            data["animationMode"] = HudValue.FromText(anim.Mode);
            data["animationSpeed"] = HudValue.FromNumber(anim.Speed);
            data["animationMin"] = HudValue.FromNumber(anim.Min);
            data["animationMax"] = HudValue.FromNumber(anim.Max);
            if (!string.IsNullOrWhiteSpace(anim.Condition))
                data["animationCondition"] = HudValue.FromText(anim.Condition!);
        }
        // Pixel-valued unit data must follow the screen resolution; degree-valued data is
        // already multiplied by PxPerDeg in the presentation layer.
        MultiplyData(data, "lineWidth", lineScale);
        MultiplyData(data, "pixelsPerUnit", resolutionScale);
        MultiplyData(data, "halfLengthPx", resolutionScale);
        MultiplyData(data, "trendPxPerUnit", resolutionScale);
        MultiplyData(data, "trendMaxPx", resolutionScale);
        var placementScale = Math.Max(0.05, placement.Scale);
        var children = new List<HudUnit>();
        foreach (var child in unit.Children)
        {
            var cloned = ApplyPlacement(child, placement, origin, module, resolutionScale, lineScale);
            children.Add(cloned);
        }
        return new HudUnit
        {
            Id = unit.Id,
            Source = unit.Source,
            Role = unit.Role,
            Primitive = unit.Primitive,
            Placement = new HudUnitPlacement
            {
                Anchor = HudAnchor.Center,
                OffsetXDeg = origin.X + unit.Placement.OffsetXDeg * placementScale,
                OffsetYDeg = origin.Y + unit.Placement.OffsetYDeg * placementScale,
                Scale = unit.Placement.Scale * placementScale,
                WidthDeg = unit.Placement.WidthDeg * placementScale,
                HeightDeg = unit.Placement.HeightDeg * placementScale,
                VisibleInAim = unit.Placement.VisibleInAim,
                AimOffsetXDeg = unit.Placement.AimOffsetXDeg,
                AimOffsetYDeg = unit.Placement.AimOffsetYDeg,
                AimScale = unit.Placement.AimScale,
            },
            Text = unit.Text,
            StyleId = unit.StyleId,
            AnimationId = unit.AnimationId,
            Visible = unit.Visible,
            Color = unit.Color,
            Data = data,
            Children = children,
        };
    }

    private static void MultiplyData(Dictionary<string, HudValue> data, string key, double factor)
    {
        if (Math.Abs(factor - 1.0) < 1e-9) return;
        if (data.TryGetValue(key, out var value))
            data[key] = HudValue.FromNumber(value.AsNumber() * factor);
    }

    private static void BuildFeature(HudModuleDefinition module, HudPlacementDef placement,
        (double X, double Y) origin, HudOptions opt, TelemetrySnapshot snap, AttitudeSolution att,
        HudCalibration cal, HudConfig cfg, HudEvalContext? eval, double px, double fontSize,
        HudColor hudColor, HudColor warnColor, List<HudUnit> units)
    {
        double P(string key, double fallback) =>
            module.Parameters.TryGetValue(key, out var value) ? value : fallback;
        var feature = module.Feature;
        if (string.Equals(feature, "heading", StringComparison.OrdinalIgnoreCase))
        {
            new EngineHeadingFeature
            {
                HeadingDeg = snap.HeadingDeg,
                TargetHeadingDeg = opt.TargetHeadingDeg,
                CenterOffsetXDeg = origin.X,
                CenterOffsetYDeg = origin.Y - 12.5 - cal.LayoutOffsetYDeg,
                HeadingScale = placement.Scale,
                HeadingHalfSpanDeg = P("spanDeg", 6.0),
                PixelsPer10Deg = P("pixelsPer10Deg", 2.4),
                LabelEveryDeg = P("labelEveryDeg", 30.0),
                TickEveryDeg = P("tickEveryDeg", 10.0),
                ShowValue = P("showValue", 1.0) > 0.5,
                ValueTens = P("valueTens", 0.0) > 0.5,
                ShowCurrentMark = P("showCurrentMark", 1.0) > 0.5,
                LabelFontScale = P("labelFontScale", 1.0),
                TickLenScale = P("tickLenScale", 1.0),
                PresentationFontSize = fontSize,
                Color = hudColor,
                WarnColor = warnColor,
            }.Collect(new HudFeatureContext
            {
                Snapshot = snap, Config = cfg, Eval = eval,
                WidthPx = 0, HeightPx = 0, PxPerDeg = px,
            }, units);
            return;
        }
        if (string.Equals(feature, "pitchLadder", StringComparison.OrdinalIgnoreCase))
        {
            var alpha = att.Source == AttitudeSource.Unavailable ? 0.0 : Math.Clamp(att.Confidence, 0, 1);
            new EngineAttitudeFeature
            {
                PitchDeg = att.PitchDeg,
                BankDeg = att.BankDeg,
                AttAlpha = alpha,
                RollCoupling = cal.RollCoupling,
                CenterOffsetXDeg = origin.X,
                CenterOffsetYDeg = origin.Y,
                // Nose datum offset (deg from screen centre). Default keeps the old formula
                // origin.Y - LayoutOffset; the target layout stores 1.235 deg, which is the
                // reference nose-ref position with a stable pivot instead of the bbox shift.
                BaseCenterYDeg = P("noseOffsetDeg", origin.Y - cal.LayoutOffsetYDeg) - origin.Y,
                TargetStyle = true,
                GeometryScale = placement.Scale,
                BracketScale = P("bracketScale", 1.0),
                GapScale = P("gapScale", 1.0),
                LabelGapScale = P("labelGapScale", 1.0),
                HookScale = P("hookScale", 1.0),
                LabelFontScale = P("labelFontScale", 1.0),
                MaxRungDeg = P("maxRungDeg", 90.0),
                RungClipDeg = P("rungClipDeg", 7.0),
                TargetLineWidth = 3.6 * Math.Max(1.0, 0.05 * px),
                ShowHorizon = false,
                ShowNoseRef = true,
                LadderStepDeg = P("rungStepDeg", 5.0),
                PresentationFontSize = fontSize,
                Color = hudColor,
            }.Collect(new HudFeatureContext
            {
                Snapshot = snap, Config = cfg, Eval = eval,
                WidthPx = 0, HeightPx = 0, PxPerDeg = px,
            }, units);
            return;
        }
        if (string.Equals(feature, "bankScale", StringComparison.OrdinalIgnoreCase))
        {
            var alpha = att.Source == AttitudeSource.Unavailable ? 0.0 : Math.Clamp(att.Confidence, 0, 1);
            new EngineBankScaleFeature
            {
                BankDeg = att.BankDeg,
                AttAlpha = alpha,
                CenterOffsetXDeg = origin.X,
                CenterOffsetYDeg = origin.Y - cal.LayoutOffsetYDeg,
                TargetStyle = true,
                Linear = P("linear", 0.0) > 0.5,
                TickSpanDeg = P("tickSpanDeg", 60.0),
                TickEveryDeg = P("tickEveryDeg", 10.0),
                LabelEveryDeg = P("labelEveryDeg", 30.0),
                TickLenScale = P("tickLenScale", 1.0),
                LabelFontScale = P("labelFontScale", 1.0),
                HorizontalScale = P("horizontalScale", 1.0),
                RotateWithBank = P("rotateWithBank", 0.0) > 0.5,
                ShowPointer = P("showPointer", 1.0) > 0.5,
                ShowReadout = P("showReadout", 1.0) > 0.5,
                TargetLineWidth = 1.0 * Math.Max(1.0, 0.05 * px),
                PresentationFontSize = fontSize,
                Color = hudColor,
                WarnColor = warnColor,
            }.Collect(new HudFeatureContext
            {
                Snapshot = snap, Config = cfg, Eval = eval,
                WidthPx = 0, HeightPx = 0, PxPerDeg = px,
            }, units);
            return;
        }
        if (string.Equals(feature, "fpm", StringComparison.OrdinalIgnoreCase))
        {
            new EngineFpmFeature
            {
                AoaDeg = snap.AoaDeg,
                AosDeg = snap.AosDeg,
                AosSign = opt.FpmAosSign,
                TrimDeg = opt.FpmTrimDeg,
                CenterOffsetXDeg = origin.X,
                CenterOffsetYDeg = origin.Y - cal.LayoutOffsetYDeg,
            }.Collect(new HudFeatureContext
            {
                Snapshot = snap, Config = cfg, Eval = eval,
                WidthPx = 0, HeightPx = 0, PxPerDeg = px,
            }, units);
            return;
        }
        // Other legacy feature modules are disabled in the target project; if a converted
        // project enables one, it is skipped rather than drawing something wrong.
    }
}
