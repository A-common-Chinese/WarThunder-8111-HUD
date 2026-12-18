// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using WtHud.Customization;

namespace WtHud.Engine;

/// <summary>
/// One-way converter from the legacy 0.7 layout package (hud-layout.json + hud-theme.json +
/// hud-text.json / hud-color.json) to the engine-native three-file project. Built-in modules
/// become feature modules (parameters kept); custom modules become engine HudUnit lists.
/// </summary>
public static class HudLegacyProjectConverter
{
    public static HudProject Convert(HudLayoutFile oldLayout, HudThemeFile? oldTheme,
        HudTextFile? oldText, HudColorFile? oldColor, List<string>? warnings = null)
    {
        var warn = warnings ?? new List<string>();
        var modules = new HudModulesFile();
        var placements = new List<HudPlacementDef>();
        double baseFont = ThemeFontSize(oldTheme, oldColor);

        foreach (var module in oldLayout.Modules.Values.OrderBy(m => m.Order).ThenBy(m => m.Id, StringComparer.Ordinal))
        {
            placements.Add(new HudPlacementDef
            {
                Id = module.Id,
                Module = module.Id,
                Group = module.Group,
                Space = module.Space,
                Anchor = module.Anchor ?? HudAnchor.Center,
                WidthDeg = module.Parameters.GetValueOrDefault("widthDeg", 0),
                HeightDeg = module.Parameters.GetValueOrDefault("heightDeg", 0),
                Offset = new HudOffset(module.Offset.X, module.Offset.Y),
                Scale = module.Scale,
                Order = module.Order,
                Enabled = module.Enabled,
                Aim = module.Aim,
            });

            if (module.Kind == HudModuleKind.Custom)
            {
                var units = ConvertCustom(module, baseFont, warn);
                modules.Modules[module.Id] = new HudModuleDefinition
                {
                    Id = module.Id,
                    Name = module.Id,
                    Kind = HudModuleKinds.Units,
                    Visibility = module.Visibility,
                    Style = module.Style,
                    Animation = module.Animation,
                    Units = units,
                };
            }
            else
            {
                modules.Modules[module.Id] = new HudModuleDefinition
                {
                    Id = module.Id,
                    Name = module.Id,
                    Kind = HudModuleKinds.Feature,
                    Feature = module.Id.ToString(),
                    Parameters = new Dictionary<string, double>(module.Parameters),
                    Visibility = module.Visibility,
                    Style = module.Style,
                    Animation = module.Animation,
                };
            }
        }

        var layout = new HudProjectLayoutFile
        {
            Name = "",
            Groups = oldLayout.Groups,
            Profiles = oldLayout.Profiles,
            Placements = placements,
        };
        if (oldText is not null)
        {
            modules.Texts = new Dictionary<string, string>(oldText.Texts);
            modules.TextOverrides = new Dictionary<string, Dictionary<string, string>>(oldText.Overrides);
        }
        return new HudProject
        {
            Layout = layout,
            Modules = modules,
            Color = ConvertColor(oldLayout, oldTheme, oldColor),
            Warnings = warn,
        };
    }

    private static double ThemeFontSize(HudThemeFile? theme, HudColorFile? color)
    {
        var themes = color?.Themes ?? theme?.Themes;
        if (themes is not null && themes.TryGetValue("default", out var t) && t.FontSize > 0) return t.FontSize;
        return 16;
    }

    private static HudColorProject ConvertColor(HudLayoutFile oldLayout, HudThemeFile? theme,
        HudColorFile? color)
    {
        var result = new HudColorProject
        {
            Themes = color?.Themes ?? theme?.Themes ?? new Dictionary<string, HudThemeTokens>(),
            Overrides = color?.Overrides ?? new Dictionary<string, HudStyleOverride>(),
        };
        if (color is null && result.Overrides.Count == 0)
        {
            try
            {
                foreach (var (path, style) in HudColorOverrides.Extract(oldLayout))
                    result.Overrides[path] = style;
            }
            catch { /* optional migration */ }
        }
        return result;
    }

    private static List<HudUnitRecord> ConvertCustom(HudModuleDef module, double baseFont, List<string> warnings)
    {
        var units = new List<HudUnitRecord>();
        if (module.Elements.Count > 0)
        {
            foreach (var element in module.Elements.Values)
            {
                var unit = ConvertUnit(module, element, baseFont, warnings);
                if (unit is not null) units.Add(unit);
            }
        }
        else
        {
            var unit = ConvertUnit(module, null, baseFont, warnings);
            if (unit is not null) units.Add(unit);
        }
        return units;
    }

    private static HudUnitRecord? ConvertUnit(HudModuleDef module, HudElementDef? element,
        double baseFont, List<string> warnings)
    {
        double Param(string key, double fallback)
        {
            if (element is not null && element.Parameters.TryGetValue(key, out var local)) return local;
            return module.Parameters.GetValueOrDefault(key, fallback);
        }

        var shape = ShapeOf(module, element);
        var id = element is null ? module.Id + ".root" : module.Id + "." + element.Id;
        double x = Param("xDeg", 0);
        double y = Param("yDeg", 0);
        if (element is not null)
        {
            x += 2 * element.Offset.X;
            y += 2 * element.Offset.Y;
        }

        var record = new HudUnitRecord
        {
            Id = id,
            Source = module.Id,
            Role = HudUnitRole.Readout,
            Placement = new HudUnitPlacementRecord
            {
                Anchor = HudAnchor.Center,
                OffsetXDeg = x,
                OffsetYDeg = y,
                Scale = 1.0,
            },
        };

        var visibility = element?.Visibility ?? module.Visibility;
        var style = MergeStyle(module.Style, element?.Style);
        var animation = element?.Animation ?? module.Animation;
        if (visibility is not null)
        {
            if (!string.IsNullOrWhiteSpace(visibility.Expression))
                record.Data["visibleExpression"] = visibility.Expression!;
            else if (!visibility.Default)
                record.Visible = false;
        }
        if (!string.IsNullOrWhiteSpace(style?.Color)) record.Data["color"] = style!.Color!;
        if (style?.Opacity is { } opacity) record.Data["opacity"] = Num(opacity);
        if (!string.IsNullOrWhiteSpace(style?.FontWeight)) record.Data["fontWeight"] = style!.FontWeight!;
        if (!string.IsNullOrWhiteSpace(style?.FontFamily)) record.Data["fontFamily"] = style!.FontFamily!;
        if (animation is not null && !string.IsNullOrWhiteSpace(animation.Mode)
            && !animation.Mode.Equals("none", StringComparison.OrdinalIgnoreCase))
        {
            record.Data["animationMode"] = animation.Mode;
            record.Data["animationSpeed"] = Num(animation.Speed);
            record.Data["animationMin"] = Num(animation.Min);
            record.Data["animationMax"] = Num(animation.Max);
            if (!string.IsNullOrWhiteSpace(animation.Condition))
                record.Data["animationCondition"] = animation.Condition!;
        }

        double width = Param("widthDeg", 10);
        double height = Param("heightDeg", 2);
        double fontSize = Param("fontSize", 16);
        double lineWidth = Param("lineWidth", 2);

        switch (shape)
        {
            case "text":
            {
                record.Primitive = HudUnitPrimitive.Text;
                record.Role = module.Id.Contains("alert", StringComparison.OrdinalIgnoreCase)
                    ? HudUnitRole.Alert : HudUnitRole.Readout;
                var text = ValueTextSpec(module, element);
                if (text?.Expression is not null) record.Data["textExpression"] = text.Expression!;
                else if (text?.Literal is not null) record.Text = text.Literal!;
                record.Data["fontScale"] = Num(fontSize / Math.Max(1.0, baseFont));
                record.Data["align"] = "center";
                break;
            }
            case "line":
            {
                // Legacy custom line parts are anchored to the module's outer edge: with a
                // left-anchored module the underline sits at the module edge, right-anchored
                // at the right edge. Reproduce the measured offset so target accel/vy lines
                // land where the legacy renderer drew them.
                record.Primitive = HudUnitPrimitive.Line;
                double moduleWidth = module.Parameters.GetValueOrDefault("widthDeg", 0);
                double dir = module.Anchor switch
                {
                    HudAnchor.TopLeft or HudAnchor.MiddleLeft or HudAnchor.BottomLeft => -1,
                    HudAnchor.TopRight or HudAnchor.MiddleRight or HudAnchor.BottomRight => 1,
                    _ => 0,
                };
                double centerX = x + dir * (moduleWidth - width) * 0.5;
                record.Placement.OffsetXDeg = centerX - width * 0.5;
                record.Data["dxDeg"] = Num(width);
                record.Data["dyDeg"] = "0";
                record.Data["lineWidth"] = Num(lineWidth);
                break;
            }
            case "polyline":
            {
                record.Primitive = HudUnitPrimitive.Polyline;
                record.Role = HudUnitRole.Decoration;
                var points = SlotText(module, element, "points") ?? "";
                record.Data["points"] = points;
                var rotation = SlotExpression(module, element, "rotation");
                if (!string.IsNullOrWhiteSpace(rotation)) record.Data["rotationExpression"] = rotation!;
                record.Data["closed"] = Param("closed", 0) > 0.5 ? "true" : "false";
                record.Data["lineWidth"] = Num(lineWidth);
                if (Param("dashDeg", 0) > 0.01) record.Data["dashDeg"] = Num(Param("dashDeg", 0));
                if (Param("gapDeg", 0) > 0.01) record.Data["gapDeg"] = Num(Param("gapDeg", 0));
                break;
            }
            case "ring":
            {
                record.Primitive = HudUnitPrimitive.Gauge;
                record.Role = HudUnitRole.Readout;
                var value = ValueTextSpec(module, element);
                if (value?.Expression is not null) record.Data["valueExpression"] = value.Expression!;
                else if (value?.Literal is not null && double.TryParse(value.Literal, NumberStyles.Any,
                             CultureInfo.InvariantCulture, out var staticValue))
                    record.Data["value"] = Num(staticValue);
                record.Data["min"] = Num(Param("min", 0));
                record.Data["max"] = Num(Param("max", 100));
                record.Data["startAngle"] = Num(Param("startAngle", -135));
                record.Data["sweepAngle"] = Num(Param("sweepAngle", 270));
                record.Data["ticks"] = Num(Param("ticks", 12));
                record.Data["radiusDeg"] = Num(Param("radiusDeg", 3.2));
                record.Data["lineWidth"] = Num(lineWidth);
                record.Data["fontScale"] = Num(fontSize / Math.Max(1.0, baseFont));
                record.Data["showNeedle"] = Param("showNeedle", 1) > 0.5 ? "true" : "false";
                record.Data["showValue"] = Param("showValue", 1) > 0.5 ? "true" : "false";
                break;
            }
            case "tape":
            {
                record.Primitive = HudUnitPrimitive.Tape;
                record.Role = HudUnitRole.Readout;
                record.Data["orientation"] = "vertical";
                var value = ValueTextSpec(module, element);
                if (value?.Expression is not null) record.Data["valueExpression"] = value.Expression!;
                record.Data["tickStep"] = Num(Param("tickStep", 1));
                record.Data["labelStep"] = Num(Param("labelStep", 5));
                record.Data["pixelsPerUnit"] = Num(Param("pixelsPerUnit", 30));
                record.Data["heightDeg"] = Num(Param("heightDeg", 25));
                record.Data["tickLenDeg"] = Num(Param("tickLenDeg", 0.9));
                record.Data["majorTickLenDeg"] = Num(Param("majorTickLenDeg", Param("tickLenDeg", 0.9) * 1.6));
                record.Data["labelGapDeg"] = Num(Param("labelGapDeg", 0.35));
                record.Data["tickDir"] = Num(Param("tickDir", -1));
                record.Data["min"] = Num(Param("min", -1e9));
                record.Data["max"] = Num(Param("max", 1e9));
                record.Data["labelFormat"] = SlotText(module, element, "labelFormat") ?? "0.##";
                var unitText = SlotText(module, element, "unit");
                if (!string.IsNullOrWhiteSpace(unitText)) record.Data["unitText"] = unitText!;
                var secondary = SlotText(module, element, "secondary");
                if (!string.IsNullOrWhiteSpace(secondary)) record.Data["secondaryText"] = secondary!;
                record.Data["showCurrent"] = Param("showCurrent", 0) > 0.5 ? "true" : "false";
                record.Data["showUnit"] = Param("showUnit", 0) > 0.5 ? "true" : "false";
                record.Data["showSecondary"] = Param("showSecondary", 0) > 0.5 ? "true" : "false";
                record.Data["fontScale"] = Num(fontSize / Math.Max(1.0, baseFont));
                record.Data["lineWidth"] = Num(lineWidth);
                break;
            }
            case "ringTape":
            {
                record.Primitive = HudUnitPrimitive.RingTape;
                record.Role = HudUnitRole.Readout;
                var valueSpec = ValueTextSpec(module, element);
                record.Data["valueExpression"] = valueSpec?.Expression ?? "";
                if (string.IsNullOrWhiteSpace(valueSpec?.Expression)
                    && double.TryParse(valueSpec?.Literal, NumberStyles.Any, CultureInfo.InvariantCulture, out var ringLiteral))
                    record.Data["value"] = Num(ringLiteral);
                record.Data["radiusDeg"] = Num(Param("radiusDeg", 12));
                record.Data["deflectionPx"] = Num(Param("deflectionPx", 64));
                record.Data["visibleStartDeg"] = Num(Param("visibleStartDeg", 0));
                record.Data["visibleEndDeg"] = Num(Param("visibleEndDeg", 360));
                record.Data["currentAngleDeg"] = Num(Param("currentAngleDeg", 30));
                record.Data["valueAngleDeg"] = Num(Param("valueAngleDeg", Param("currentAngleDeg", 30)));
                record.Data["valueOffsetX"] = Num(Param("valueOffsetX", 0));
                record.Data["valueOffsetY"] = Num(Param("valueOffsetY", 0));
                record.Data["anglePerUnitDeg"] = Num(Param("anglePerUnitDeg", 1.0));
                record.Data["wrap"] = Num(Param("wrap", 360));
                record.Data["min"] = Num(Param("min", 0));
                record.Data["max"] = Num(Param("max", 360));
                record.Data["tickStep"] = Num(Param("tickStep", 15));
                record.Data["labelStep"] = Num(Param("labelStep", 45));
                record.Data["majorTickStep"] = Num(Param("majorTickStep", Param("labelStep", 45)));
                record.Data["tickLenDeg"] = Num(Param("tickLenDeg", 0.55));
                record.Data["majorTickLenDeg"] = Num(Param("majorTickLenDeg", 0.95));
                record.Data["emphasisTickLenDeg"] = Num(Param("emphasisTickLenDeg", 0));
                record.Data["majorTickLineWidth"] = Num(Param("majorTickLineWidth", 0));
                record.Data["emphasisTickLineWidth"] = Num(Param("emphasisTickLineWidth", 0));
                record.Data["emphasisTickStep"] = Num(Param("emphasisTickStep", 0));
                record.Data["emphasisCount"] = Num(Param("emphasisCount", 4));
                record.Data["emphasisGapDeg"] = Num(Param("emphasisGapDeg", 2.0));
                record.Data["tickHorizontal"] = Param("tickHorizontal", 1) > 0.5 ? "true" : "false";
                var tickOrientation = SlotText(module, element, "tickOrientation");
                if (!string.IsNullOrWhiteSpace(tickOrientation)) record.Data["tickOrientation"] = tickOrientation!;
                record.Data["tickAngleDeg"] = Num(Param("tickAngleDeg", 0));
                record.Data["tickDirection"] = Num(Param("tickDirection", 1));
                record.Data["labelDirection"] = Num(Param("labelDirection", 1));
                record.Data["valueDirection"] = Num(Param("valueDirection", 1));
                record.Data["labelGapDeg"] = Num(Param("labelGapDeg", 0.45));
                record.Data["labelOffsetDeg"] = Num(Param("labelOffsetDeg", 0));
                record.Data["fontScale"] = Num(fontSize / Math.Max(1.0, baseFont));
                record.Data["labelFormat"] = SlotText(module, element, "labelFormat") ?? "0";
                record.Data["labelAlign"] = SlotText(module, element, "labelAlign") ?? "center";
                record.Data["lineWidth"] = Num(lineWidth);
                record.Data["tickLineWidth"] = Num(Param("tickLineWidth", lineWidth * 0.7));
                record.Data["showSpine"] = Param("showSpine", 1) > 0.5 ? "true" : "false";
                record.Data["showTicks"] = Param("showTicks", 1) > 0.5 ? "true" : "false";
                record.Data["showLabels"] = Param("showLabels", 1) > 0.5 ? "true" : "false";
                record.Data["showValue"] = Param("showValue", 1) > 0.5 ? "true" : "false";
                record.Data["valueBox"] = Param("valueBox", 1) > 0.5 ? "true" : "false";
                record.Data["hideCurrentLabel"] = Param("hideCurrentLabel", 1) > 0.5 ? "true" : "false";
                record.Data["valueGapDeg"] = Num(Param("valueGapDeg", 1.8));
                record.Data["valueFontScale"] = Num(Param("valueFontScale", 1.25));
                record.Data["valueBoxLineWidth"] = Num(Param("valueBoxLineWidth", lineWidth * 1.15));
                record.Data["perspective"] = Num(Param("perspective", 0.25));
                record.Data["farFade"] = Num(Param("farFade", 0.45));
                if (Param("glow", 1) > 0.5)
                {
                    record.Data["glow"] = "true";
                    record.Data["glowWidth"] = Num(Param("glowWidth", 4.2));
                    record.Data["glowAlpha"] = Num(Param("glowAlpha", 0.16));
                    record.Data["glowLayers"] = Num(Param("glowLayers", 2));
                }
                break;
            }
            case "planeArrow":
            {
                record.Primitive = HudUnitPrimitive.PlaneArrow;
                record.Role = HudUnitRole.Guidance;
                var direction = ValueTextSpec(module, element);
                var directionText = !string.IsNullOrWhiteSpace(direction?.Expression)
                    ? direction!.Expression! : (direction?.Literal ?? "0");
                record.Data["directionExpression"] = directionText;
                var label = SlotExpression(module, element, "secondary");
                if (!string.IsNullOrWhiteSpace(label)) record.Data["labelExpression"] = label!;
                record.Data["tiltXDeg"] = Num(Param("tiltXDeg", 0));
                record.Data["tiltYDeg"] = Num(Param("tiltYDeg", 0));
                record.Data["tiltZDeg"] = Num(Param("tiltZDeg", 0));
                record.Data["tiltRollMultiplier"] = Num(Param("tiltRollMultiplier", 1.0));
                record.Data["distanceDeg"] = Num(Param("distanceDeg", 4));
                record.Data["lengthDeg"] = Num(Param("lengthDeg", 3.4));
                record.Data["widthDeg"] = Num(Param("widthDeg", 1.0));
                record.Data["notch"] = Num(Param("notch", 0.28));
                record.Data["perspectiveDeg"] = Num(Param("perspectiveDeg", 60));
                record.Data["inward"] = Param("inward", 0) > 0.5 ? "true" : "false";
                record.Data["filled"] = Param("filled", 0) > 0.5 ? "true" : "false";
                record.Data["labelFontScale"] = Num(Param("labelFontScale", 0.85));
                record.Data["labelGapDeg"] = Num(Param("labelGapDeg", 0.15));
                record.Data["labelBackDeg"] = Num(Param("labelBackDeg", 0.35));
                record.Data["lineWidth"] = Num(lineWidth);
                if (Param("glow", 0) > 0.5)
                {
                    record.Data["glow"] = "true";
                    record.Data["glowWidth"] = Num(Param("glowWidth", 3.6));
                    record.Data["glowAlpha"] = Num(Param("glowAlpha", 0.22));
                    record.Data["glowLayers"] = Num(Param("glowLayers", 2));
                }
                break;
            }
            default:
                warnings.Add($"模块 {module.Id}: 自定义图元 '{shape}' 尚未映射到新引擎，已跳过");
                return null;
        }
        return record;
    }

    private static HudStyleOverride? MergeStyle(HudStyleOverride? moduleStyle, HudStyleOverride? elementStyle)
    {
        if (moduleStyle is null) return elementStyle;
        if (elementStyle is null) return moduleStyle;
        return new HudStyleOverride
        {
            FontFamily = elementStyle.FontFamily ?? moduleStyle.FontFamily,
            FontSize = elementStyle.FontSize ?? moduleStyle.FontSize,
            FontWeight = elementStyle.FontWeight ?? moduleStyle.FontWeight,
            Italic = elementStyle.Italic ?? moduleStyle.Italic,
            Color = elementStyle.Color ?? moduleStyle.Color,
            Opacity = elementStyle.Opacity ?? moduleStyle.Opacity,
        };
    }

    private static string ShapeOf(HudModuleDef module, HudElementDef? element)
    {
        if (element is not null && element.Slots.TryGetValue("shape", out var es))
            return es.Text?.Literal ?? "text";
        if (module.Slots.TryGetValue("shape", out var ms)) return ms.Text?.Literal ?? "text";
        return "text";
    }

    private static HudTextSpec? ValueTextSpec(HudModuleDef module, HudElementDef? element)
    {
        if (element is not null)
        {
            if (element.Slots.TryGetValue("value", out var es)) return es.Text;
            if (element.Text is not null) return element.Text;
        }
        if (module.Slots.TryGetValue("value", out var ms)) return ms.Text;
        return null;
    }

    private static string? SlotExpression(HudModuleDef module, HudElementDef? element, string key)
    {
        if (element is not null && element.Slots.TryGetValue(key, out var es)) return es.Text?.Expression;
        if (module.Slots.TryGetValue(key, out var ms)) return ms.Text?.Expression;
        return null;
    }

    private static string? SlotText(HudModuleDef module, HudElementDef? element, string key)
    {
        if (element is not null && element.Slots.TryGetValue(key, out var es)) return es.Text?.Literal;
        if (module.Slots.TryGetValue(key, out var ms)) return ms.Text?.Literal;
        return null;
    }

    private static string Num(double value) => value.ToString("0.######", CultureInfo.InvariantCulture);
}
