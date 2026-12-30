// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using WtHud.Customization;
using WtHud.Hud;

namespace WtHud.Engine;

/// <summary>
/// Bridge between the three-part 1.0 project and the editor's legacy in-memory model.
/// The editor keeps its existing module/element UI; loading a project converts new -> legacy
/// for editing, and saving converts legacy -> new and writes only the three new files. Old
/// packages are auto-converted on load (backed up under legacy-v1/).
/// </summary>
public static class HudProjectBridge
{
    public static HudCustomizationSet LoadEditorSet(string dataDir, HudConfig? cfg = null)
    {
        var warnings = new List<string>();
        // Opening the editor must not rewrite an old-format data directory: conversion happens
        // only when the user actually saves from the editor (Save() backs up legacy files first).
        var project = HudProjectStore.Load(dataDir, persistConverted: false);
        var set = ToLegacySet(project, dataDir, warnings);
        set.Warnings.AddRange(project.Warnings);
        set.Warnings.AddRange(warnings);
        set.BuildEffectiveLayout(null);
        return set;
    }

    /// <summary>Build a full 1.0 project (layout + modules incl. texts + color) from the editor set.</summary>
    public static HudProject ProjectFromSet(HudCustomizationSet set)
    {
        var legacy = new HudLayoutFile
        {
            SchemaVersion = 1,
            Groups = set.Layout.Groups,
            Profiles = set.Layout.Profiles,
            Modules = set.Layout.Modules,
        };
        var project = HudLegacyProjectConverter.Convert(legacy, set.Theme, set.Text, set.Color);
        project.Layout.UiScale = set.UiScale > 0 ? set.UiScale : 1.0;
        project.Layout.Name = set.LayoutName ?? "";
        project.Layout.Description = set.LayoutDescription ?? "";
        return project;
    }

    public static string? SaveFromSet(HudCustomizationSet set)
    {
        try
        {
            var dir = string.IsNullOrWhiteSpace(set.ProjectDirectory) ? set.BaseDirectory : set.ProjectDirectory!;
            var legacy = new HudLayoutFile
            {
                SchemaVersion = 1,
                Groups = set.Layout.Groups,
                Profiles = set.Layout.Profiles,
                Modules = set.Layout.Modules,
            };
            var project = HudLegacyProjectConverter.Convert(legacy, set.Theme, set.Text, set.Color);
            project.Layout.UiScale = set.UiScale > 0 ? set.UiScale : 1.0;
            project.Layout.Name = set.LayoutName ?? "";
            project.Layout.Description = set.LayoutDescription ?? "";
            HudProjectStore.Save(project, dir);
            foreach (var old in new[]
                     {
                         "hud-theme.json", "hud-text.json", "hud-layout.json", "hud-modules.json", "hud-color.json",
                     })
            {
                var path = Path.Combine(dir, old);
                if (File.Exists(path)) File.Delete(path);
            }
            HudExpression.ClearCache();
            return null;
        }
        catch (Exception ex)
        {
            return "保存新格式工程失败: " + ex.Message;
        }
    }

    public static HudCustomizationSet ToLegacySet(HudProject project, string dataDir, List<string>? warnings = null)
    {
        var w = warnings ?? new List<string>();
        var layout = new HudLayoutFile { SchemaVersion = 1, Groups = project.Layout.Groups, Profiles = project.Layout.Profiles };
        var baseFont = project.ResolveTheme().FontSize > 0 ? project.ResolveTheme().FontSize : 16;
        foreach (var placement in project.Layout.Placements)
        {
            if (string.IsNullOrWhiteSpace(placement.Module)) continue;
            if (!project.Modules.Modules.TryGetValue(placement.Module, out var module))
            {
                w.Add($"编辑器加载：布局项 {placement.Id} 引用的模块 {placement.Module} 缺失，已忽略");
                continue;
            }
            var old = new HudModuleDef
            {
                Id = string.IsNullOrWhiteSpace(placement.Id) ? placement.Module : placement.Id,
                Group = placement.Group,
                Space = placement.Space,
                Anchor = module.Kind == HudModuleKinds.Feature ? null : placement.Anchor,
                Offset = new HudOffset(placement.Offset.X, placement.Offset.Y),
                Scale = placement.Scale,
                Order = placement.Order,
                Enabled = placement.Enabled,
                Aim = placement.Aim,
                Animation = module.Animation,
            };
            if (module.Kind == HudModuleKinds.Feature)
            {
                old.Kind = KindOfFeature(module.Feature);
                old.Parameters = new Dictionary<string, double>(module.Parameters);
                old.Visibility = module.Visibility;
                old.Style = module.Style;
                old.Animation = module.Animation;
            }
            else
            {
                old.Kind = HudModuleKind.Custom;
                ReverseUnits(module, placement, baseFont, old);
            }
            layout.Modules[old.Id] = old;
        }
        // Modules present in the modules file but not placed in the layout (e.g. importing a
        // standalone .hudmodules file) still need to reach the editor model.
        foreach (var (id, module) in project.Modules.Modules)
        {
            if (layout.Modules.ContainsKey(id)) continue;
            var synthetic = new HudPlacementDef
            {
                Id = id,
                Module = id,
                Group = "middle.center",
                Space = "screen",
                Anchor = HudAnchor.Center,
                Scale = 1,
                Order = 900,
                Enabled = true,
            };
            var old = new HudModuleDef
            {
                Id = id,
                Group = synthetic.Group,
                Space = synthetic.Space,
                Anchor = module.Kind == HudModuleKinds.Feature ? null : HudAnchor.Center,
                Offset = new HudOffset(0, 0),
                Scale = 1,
                Order = synthetic.Order,
                Enabled = true,
            };
            if (module.Kind == HudModuleKinds.Feature)
            {
                old.Kind = KindOfFeature(module.Feature);
                old.Parameters = new Dictionary<string, double>(module.Parameters);
                old.Visibility = module.Visibility;
                old.Style = module.Style;
                old.Animation = module.Animation;
            }
            else
            {
                old.Kind = HudModuleKind.Custom;
                ReverseUnits(module, synthetic, baseFont, old);
            }
            layout.Modules[old.Id] = old;
        }
        var color = new HudColorFile
        {
            SchemaVersion = project.Color.SchemaVersion,
            Themes = new Dictionary<string, HudThemeTokens>(project.Color.Themes),
            Overrides = new Dictionary<string, HudStyleOverride>(project.Color.Overrides),
        };
        var theme = new HudThemeFile
        {
            SchemaVersion = project.Color.SchemaVersion,
            Themes = new Dictionary<string, HudThemeTokens>(project.Color.Themes),
        };
        var text = new HudTextFile
        {
            SchemaVersion = 1,
            Texts = new Dictionary<string, string>(project.Modules.Texts),
            Overrides = new Dictionary<string, Dictionary<string, string>>(project.Modules.TextOverrides),
        };
        NormalizeLegacyGroups(layout);
        return new HudCustomizationSet
        {
            Layout = layout,
            Text = text,
            Theme = theme,
            Color = color,
            BaseDirectory = dataDir,
            ProjectMode = true,
            ProjectDirectory = dataDir,
            UiScale = project.Layout.UiScale > 0 ? project.Layout.UiScale : 1.0,
            LayoutName = project.Layout.Name ?? "",
            LayoutDescription = project.Layout.Description ?? "",
        };
    }

    /// <summary>
    /// The editor tree is group.region based, while some projects (notably the official flat
    /// FFR-31MR/D layout) use bare/unknown placement groups and groups without regions. The
    /// renderer only uses placement offsets, so normalise these paths for editing: give each
    /// referenced group a "center" region, create missing groups, and move orphan modules to
    /// "&lt;group&gt;.center". Otherwise those modules never appear in the left tree and their
    /// offsets cannot be edited (1.0.0 feedback: FFR has only three non-expandable blocks).
    /// </summary>
    private static void NormalizeLegacyGroups(HudLayoutFile layout)
    {
        foreach (var group in layout.Groups.Values)
            if (group.Regions.Count == 0)
                group.Regions["center"] = new HudRegionDef();

        foreach (var module in layout.Modules.Values)
        {
            var path = module.Group ?? "";
            var dot = path.IndexOf('.');
            var groupId = dot > 0 ? path[..dot] : path;
            var regionId = dot > 0 ? path[(dot + 1)..] : "";
            if (!string.IsNullOrEmpty(groupId) && layout.Groups.TryGetValue(groupId, out var existing)
                && !string.IsNullOrEmpty(regionId) && existing.Regions.ContainsKey(regionId))
                continue;

            if (string.IsNullOrWhiteSpace(groupId)) groupId = "middle";
            if (!layout.Groups.TryGetValue(groupId, out var group))
            {
                group = new HudGroupDef { Anchor = HudAnchor.Center };
                layout.Groups[groupId] = group;
            }
            if (!group.Regions.ContainsKey("center"))
                group.Regions["center"] = new HudRegionDef();
            module.Group = groupId + ".center";
        }
    }

    private static HudModuleKind KindOfFeature(string feature) => feature switch
    {
        "heading" => HudModuleKind.ScaleTape,
        "speedTape" or "altTape" => HudModuleKind.ScaleTape,
        "pitchLadder" or "horizon" or "noseRef" or "fpm" or "bankScale" => HudModuleKind.AttitudeReference,
        "dataBlock" => HudModuleKind.DataTable,
        "bottomAlerts" or "speedAlerts" => HudModuleKind.StatusAlert,
        "edgeReturn" => HudModuleKind.TextNotice,
        "navFriendly" or "navEnemy" or "navUnits" => HudModuleKind.NavReadout,
        _ => HudModuleKind.PrimaryReadout,
    };

    private static void ReverseUnits(HudModuleDefinition module, HudPlacementDef placement,
        double baseFont, HudModuleDef old)
    {
        var units = module.Units;
        bool root = units.Count == 1
                    && units[0].Id.EndsWith(".root", StringComparison.Ordinal);
        if (root)
        {
            ReverseRoot(units[0], module, placement, baseFont, old);
            return;
        }
        // Module parameters: offsets live on elements (legacy applies element offsets twice, so
        // unit-relative offsets are halved); width/height keep the placement anchor box.
        old.Parameters["xDeg"] = 0;
        old.Parameters["yDeg"] = 0;
        old.Parameters["widthDeg"] = placement.WidthDeg;
        old.Parameters["heightDeg"] = placement.HeightDeg;
        old.Parameters["fontSize"] = baseFont;
        old.Parameters["lineWidth"] = 2;
        // Multi-unit custom modules: the legacy module-level display condition was previously only
        // written onto each element by the forward converter and then dropped here; restore it so
        // module-level Visibility (e.g. the Aim.Visible -> aim_blend <= 0.5 migration) round-trips.
        old.Visibility = module.Visibility;
        var used = new HashSet<string>(StringComparer.Ordinal);
        var index = 0;
        foreach (var unit in units)
        {
            var eid = unit.Id.StartsWith(old.Id + ".", StringComparison.Ordinal)
                ? unit.Id[(old.Id.Length + 1)..]
                : "e" + index;
            if (!used.Add(eid)) eid = eid + "_" + index;
            index++;
            var element = new HudElementDef
            {
                Id = eid,
                Offset = new HudOffset(unit.Placement.OffsetXDeg * 0.5, unit.Placement.OffsetYDeg * 0.5),
                Scale = 1.0,
                Parameters = new Dictionary<string, double>(),
            };
            FillElement(unit, module, placement, baseFont, element);
            if (module.Visibility is not null && element.Visibility is { } unitVisibility
                && string.Equals(unitVisibility.Expression ?? "", module.Visibility.Expression ?? "", StringComparison.Ordinal)
                && unitVisibility.Default == module.Visibility.Default)
                element.Visibility = null; // identical to module-level condition; avoid duplicate editors
            if (element.Slots.TryGetValue("shape", out var sh) && sh.Text?.Literal == "line")
            {
                // Legacy line parts are anchored to the module's outer edge; solve the element
                // offset so the line centre lands on the unit's centre.
                var width = NumValue(unit, "dxDeg", 0);
                var dir = placement.Anchor switch
                {
                    HudAnchor.TopLeft or HudAnchor.MiddleLeft or HudAnchor.BottomLeft => -1,
                    HudAnchor.TopRight or HudAnchor.MiddleRight or HudAnchor.BottomRight => 1,
                    _ => 0,
                };
                var centerRel = unit.Placement.OffsetXDeg + width * 0.5;
                var elemX = (centerRel - dir * (placement.WidthDeg - width) * 0.5) * 0.5;
                element.Offset = new HudOffset(elemX, unit.Placement.OffsetYDeg * 0.5);
            }
            old.Elements[eid] = element;
        }
    }

    private static void ReverseRoot(HudUnitRecord unit, HudModuleDefinition module,
        HudPlacementDef placement, double baseFont, HudModuleDef old)
    {
        old.Anchor = placement.Anchor;
        old.Parameters["xDeg"] = unit.Placement.OffsetXDeg;
        old.Parameters["yDeg"] = unit.Placement.OffsetYDeg;
        old.Parameters["widthDeg"] = placement.WidthDeg;
        old.Parameters["heightDeg"] = placement.HeightDeg;
        old.Parameters["fontSize"] = UnitFontSize(unit, baseFont);
        old.Parameters["lineWidth"] = NumValue(unit, "lineWidth", 2);
        old.Visibility = UnitVisibility(unit);
        old.Style = UnitStyle(unit);
                old.Animation = UnitAnimation(unit) ?? module.Animation;
        switch (unit.Primitive)
        {
            case HudUnitPrimitive.Text:
                old.Slots["shape"] = ShapeSlot("text");
                old.Slots["value"] = ValueSlot(unit);
                break;
            case HudUnitPrimitive.Polyline:
                old.Slots["shape"] = ShapeSlot("polyline");
                old.Slots["points"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Literal = Str(unit, "points", "") } };
                if (!string.IsNullOrWhiteSpace(Str(unit, "rotationExpression", "")))
                    old.Slots["rotation"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Expression = Str(unit, "rotationExpression", "") } };
                old.Parameters["closed"] = Bool(unit, "closed") ? 1 : 0;
                old.Parameters["dashDeg"] = NumValue(unit, "dashDeg", 0);
                old.Parameters["gapDeg"] = NumValue(unit, "gapDeg", 0);
                break;
            case HudUnitPrimitive.Gauge:
                old.Slots["shape"] = ShapeSlot("ring");
                old.Slots["value"] = GaugeValueSlot(unit);
                FillGaugeParameters(unit, old.Parameters);
                break;
            case HudUnitPrimitive.Tape:
                old.Slots["shape"] = ShapeSlot("tape");
                old.Slots["value"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Expression = Str(unit, "valueExpression", "") } };
                old.Slots["labelFormat"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Literal = Str(unit, "labelFormat", "0") } };
                old.Parameters["tickStep"] = NumValue(unit, "tickStep", 1);
                old.Parameters["labelStep"] = NumValue(unit, "labelStep", 5);
                old.Parameters["pixelsPerUnit"] = NumValue(unit, "pixelsPerUnit", 30);
                old.Parameters["heightDeg"] = NumValue(unit, "heightDeg", placement.HeightDeg > 0 ? placement.HeightDeg : 26);
                old.Parameters["tickLenDeg"] = NumValue(unit, "tickLenDeg", 0.9);
                old.Parameters["majorTickLenDeg"] = NumValue(unit, "majorTickLenDeg", 0);
                old.Parameters["labelGapDeg"] = NumValue(unit, "labelGapDeg", 0.35);
                old.Parameters["tickDir"] = NumValue(unit, "tickDir", -1);
                old.Parameters["min"] = NumValue(unit, "min", 0);
                old.Parameters["max"] = NumValue(unit, "max", 1000);
                old.Parameters["showCurrent"] = Bool(unit, "showCurrent") ? 1 : 0;
                old.Parameters["showUnit"] = Bool(unit, "showUnit") ? 1 : 0;
                old.Parameters["showSecondary"] = Bool(unit, "showSecondary") ? 1 : 0;
                break;
            default:
                old.Slots["shape"] = ShapeSlot("text");
                old.Slots["value"] = ValueSlot(unit);
                break;
        }
    }

    private static void FillElement(HudUnitRecord unit, HudModuleDefinition module,
        HudPlacementDef placement, double baseFont, HudElementDef element)
    {
        element.Parameters["fontSize"] = UnitFontSize(unit, baseFont);
        element.Parameters["lineWidth"] = NumValue(unit, "lineWidth", 2);
        element.Visibility = UnitVisibility(unit);
        element.Style = UnitStyle(unit);
        element.Animation = UnitAnimation(unit);
        switch (unit.Primitive)
        {
            case HudUnitPrimitive.Text:
                element.Slots["shape"] = ShapeSlot("text");
                element.Slots["value"] = ValueSlot(unit);
                break;
            case HudUnitPrimitive.Line:
                element.Slots["shape"] = ShapeSlot("line");
                element.Parameters["widthDeg"] = NumValue(unit, "dxDeg", 0);
                break;
            case HudUnitPrimitive.Polyline:
                element.Slots["shape"] = ShapeSlot("polyline");
                element.Slots["points"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Literal = Str(unit, "points", "") } };
                if (!string.IsNullOrWhiteSpace(Str(unit, "rotationExpression", "")))
                    element.Slots["rotation"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Expression = Str(unit, "rotationExpression", "") } };
                element.Parameters["closed"] = Bool(unit, "closed") ? 1 : 0;
                break;
            case HudUnitPrimitive.Gauge:
                element.Slots["shape"] = ShapeSlot("ring");
                element.Slots["value"] = GaugeValueSlot(unit);
                FillGaugeParameters(unit, element.Parameters);
                break;
            case HudUnitPrimitive.Tape:
                element.Slots["shape"] = ShapeSlot("tape");
                element.Slots["value"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Expression = Str(unit, "valueExpression", "") } };
                element.Slots["labelFormat"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Literal = Str(unit, "labelFormat", "0") } };
                foreach (var key in new[]
                         {
                             "tickStep", "labelStep", "pixelsPerUnit", "heightDeg", "tickLenDeg", "majorTickLenDeg", "labelGapDeg",
                             "tickDir", "min", "max", "showCurrent", "showUnit", "showSecondary",
                         })
                    element.Parameters[key] = NumValue(unit, key, 0);
                break;
            case HudUnitPrimitive.RingTape:
            {
                element.Slots["shape"] = ShapeSlot("ringTape");
                var valueExpr = Str(unit, "valueExpression", "");
                var valueLiteral = Str(unit, "value", "");
                element.Slots["value"] = new HudSlotDef
                {
                    Type = HudSlotType.Text,
                    Text = new HudTextSpec
                    {
                        Expression = string.IsNullOrWhiteSpace(valueExpr) ? null : valueExpr,
                        Literal = string.IsNullOrWhiteSpace(valueExpr) ? valueLiteral : "",
                    },
                };
                element.Slots["labelFormat"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Literal = Str(unit, "labelFormat", "0") } };
                element.Slots["labelAlign"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Literal = Str(unit, "labelAlign", "center") } };
                bool Flag(string key) => !unit.Data.ContainsKey(key) || Bool(unit, key);
                void P(string key, double fallback) => element.Parameters[key] = NumValue(unit, key, fallback);
                P("radiusDeg", 12); P("deflectionPx", 64);
                P("visibleStartDeg", 0); P("visibleEndDeg", 360); P("currentAngleDeg", 30);
                P("valueAngleDeg", NumValue(unit, "currentAngleDeg", 30));
                P("valueOffsetX", 0); P("valueOffsetY", 0);
                P("anglePerUnitDeg", 1.0); P("wrap", 360); P("min", 0); P("max", 360);
                P("tickStep", 15); P("labelStep", 45); P("majorTickStep", 45);
                P("tickLenDeg", 0.55); P("majorTickLenDeg", 0.95);
                P("emphasisTickLenDeg", 0); P("majorTickLineWidth", 0);
                P("emphasisTickLineWidth", 0); P("emphasisTickStep", 0);
                P("emphasisCount", 4); P("emphasisGapDeg", 2.0);
                element.Parameters["tickHorizontal"] = Flag("tickHorizontal") ? 1 : 0;
                var tickOrientation = Str(unit, "tickOrientation", "");
                if (!string.IsNullOrWhiteSpace(tickOrientation))
                    element.Slots["tickOrientation"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Literal = tickOrientation } };
                P("tickAngleDeg", 0);
                P("tickDirection", 1); P("labelDirection", 1); P("valueDirection", 1);
                P("labelGapDeg", 0.45); P("labelOffsetDeg", 0); P("fontScale", 1.0);
                P("tickLineWidth", NumValue(unit, "lineWidth", 1.6) * 0.7);
                P("valueGapDeg", 1.8); P("valueFontScale", 1.25);
                P("valueBoxLineWidth", NumValue(unit, "lineWidth", 1.6) * 1.15);
                P("perspective", 0.25); P("farFade", 0.45);
                element.Parameters["showSpine"] = Flag("showSpine") ? 1 : 0;
                element.Parameters["showTicks"] = Flag("showTicks") ? 1 : 0;
                element.Parameters["showLabels"] = Flag("showLabels") ? 1 : 0;
                element.Parameters["showValue"] = Flag("showValue") ? 1 : 0;
                element.Parameters["valueBox"] = Flag("valueBox") ? 1 : 0;
                element.Parameters["hideCurrentLabel"] = Flag("hideCurrentLabel") ? 1 : 0;
                element.Parameters["glow"] = Bool(unit, "glow") ? 1 : 0;
                P("glowWidth", 4.2); P("glowAlpha", 0.16); P("glowLayers", 2);
                break;
            }
            case HudUnitPrimitive.PlaneArrow:
            {
                element.Slots["shape"] = ShapeSlot("planeArrow");
                var dir = Str(unit, "directionExpression", "");
                if (string.IsNullOrWhiteSpace(dir)) dir = Str(unit, "directionDeg", "0");
                element.Slots["value"] = new HudSlotDef
                {
                    Type = HudSlotType.Text, Text = new HudTextSpec { Expression = dir },
                };
                var label = Str(unit, "labelExpression", "");
                if (!string.IsNullOrWhiteSpace(label))
                {
                    element.Slots["secondary"] = new HudSlotDef
                    {
                        Type = HudSlotType.Text, Text = new HudTextSpec { Expression = label },
                    };
                }
                void P(string key, double fallback) => element.Parameters[key] = NumValue(unit, key, fallback);
                P("tiltXDeg", 0); P("tiltYDeg", 0); P("tiltZDeg", 0);
                P("tiltRollMultiplier", 1.0);
                P("distanceDeg", 4); P("lengthDeg", 3.4); P("widthDeg", 1.0);
                P("notch", 0.28); P("perspectiveDeg", 60);
                element.Parameters["inward"] = Bool(unit, "inward") ? 1 : 0;
                element.Parameters["filled"] = Bool(unit, "filled") ? 1 : 0;
                P("labelFontScale", 0.85); P("labelGapDeg", 0.4);
                P("labelBackDeg", 0.35);
                P("lineWidth", 1.6);
                element.Parameters["glow"] = Bool(unit, "glow") ? 1 : 0;
                P("glowWidth", 3.6); P("glowAlpha", 0.22); P("glowLayers", 2);
                break;
            }
            default:
                element.Slots["shape"] = ShapeSlot("text");
                element.Slots["value"] = ValueSlot(unit);
                break;
        }
    }

    private static HudSlotDef GaugeValueSlot(HudUnitRecord unit)
    {
        var expr = Str(unit, "valueExpression", "");
        return !string.IsNullOrWhiteSpace(expr)
            ? new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Expression = expr } }
            : new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Literal = "" } };
    }

    private static void FillGaugeParameters(HudUnitRecord unit, Dictionary<string, double> target)
    {
        target["min"] = NumValue(unit, "min", 0);
        target["max"] = NumValue(unit, "max", 100);
        target["startAngle"] = NumValue(unit, "startAngle", -135);
        target["sweepAngle"] = NumValue(unit, "sweepAngle", 270);
        target["ticks"] = NumValue(unit, "ticks", 12);
        target["radiusDeg"] = NumValue(unit, "radiusDeg", 3.2);
        target["showNeedle"] = GaugeBool(unit, "showNeedle", true) ? 1 : 0;
        target["showValue"] = GaugeBool(unit, "showValue", true) ? 1 : 0;
    }

    private static bool GaugeBool(HudUnitRecord unit, string key, bool fallback) =>
        unit.Data.TryGetValue(key, out var value)
            ? string.Equals(value, "true", StringComparison.OrdinalIgnoreCase) || value == "1"
            : fallback;

    private static HudSlotDef ShapeSlot(string shape) => new()
    {
        Type = HudSlotType.Text,
        Text = new HudTextSpec { Literal = shape },
    };

    private static HudSlotDef ValueSlot(HudUnitRecord unit)
    {
        var expr = Str(unit, "textExpression", "");
        return new HudSlotDef
        {
            Type = HudSlotType.Text,
            Text = string.IsNullOrWhiteSpace(expr)
                ? new HudTextSpec { Literal = unit.Text ?? "" }
                : new HudTextSpec { Expression = expr },
        };
    }

    private static double UnitFontSize(HudUnitRecord unit, double baseFont) =>
        NumValue(unit, "fontScale", 1.0) * baseFont;

    private static HudVisibilitySpec? UnitVisibility(HudUnitRecord unit)
    {
        var expr = Str(unit, "visibleExpression", "");
        if (!string.IsNullOrWhiteSpace(expr)) return new HudVisibilitySpec { Default = false, Expression = expr };
        return unit.Visible ? null : new HudVisibilitySpec { Default = false };
    }

    private static HudStyleOverride? UnitStyle(HudUnitRecord unit)
    {
        var style = new HudStyleOverride
        {
            Color = StrOrNull(unit, "color"),
            FontFamily = StrOrNull(unit, "fontFamily"),
            FontWeight = StrOrNull(unit, "fontWeight"),
            Opacity = unit.Data.ContainsKey("opacity") ? NumValue(unit, "opacity", 1) : null,
        };
        return style.Color is null && style.FontFamily is null && style.FontWeight is null && style.Opacity is null
            ? null : style;
    }

    private static HudAnimationSpec? UnitAnimation(HudUnitRecord unit)
    {
        if (unit.Animation is not null) return unit.Animation;
        var mode = Str(unit, "animationMode", "");
        if (string.IsNullOrWhiteSpace(mode)) return null;
        return new HudAnimationSpec
        {
            Mode = mode,
            Speed = NumValue(unit, "animationSpeed", 1.0),
            Min = NumValue(unit, "animationMin", 0.2),
            Max = NumValue(unit, "animationMax", 1.0),
            Condition = StrOrNull(unit, "animationCondition"),
        };
    }

    private static string Str(HudUnitRecord unit, string key, string fallback) =>
        unit.Data.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : fallback;

    private static string? StrOrNull(HudUnitRecord unit, string key) =>
        unit.Data.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;

    private static double NumValue(HudUnitRecord unit, string key, double fallback) =>
        unit.Data.TryGetValue(key, out var value)
        && double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed)
            ? parsed : fallback;

    private static bool Bool(HudUnitRecord unit, string key) =>
        unit.Data.TryGetValue(key, out var value)
        && (string.Equals(value, "true", StringComparison.OrdinalIgnoreCase) || value == "1");

    private static string Num(double value) => value.ToString("0.######", CultureInfo.InvariantCulture);
}
