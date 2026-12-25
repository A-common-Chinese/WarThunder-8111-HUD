// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Text.Json;
using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;
using WtHud.Telemetry;

namespace WtHud;

/// <summary>
/// Built-in example HUD documents. They give users editable starting points and keep the
/// legacy layout mapped into the engine's HudUnit model.
/// </summary>
internal static class EngineExamples
{
    public sealed record Example(string Name, string FileName, HudUnitDocument Document);

    public static IReadOnlyList<Example> Build(HudConfig cfg, HudCustomizationSet custom,
                                               int width = 1920, int height = 1080)
    {
        var result = new List<Example>();
        result.Add(Legacy(custom));
        result.Add(Formation(cfg, width, height));
        result.Add(Tapes(cfg, width, height));
        result.Add(Showcase(cfg, width, height));
        result.Add(ThresholdBars(cfg, width, height));
        return result;
    }

    public static void Write(string directory, HudConfig cfg, HudCustomizationSet custom)
    {
        Directory.CreateDirectory(directory);
        foreach (var example in Build(cfg, custom))
        {
            var dir = Path.Combine(directory, example.Name);
            Directory.CreateDirectory(dir);
            example.Document.Save(Path.Combine(dir, example.FileName));
        }
        var legacyLayout = custom.EffectiveLayout ?? new HudLayoutFile();
        File.WriteAllText(Path.Combine(directory, "legacy-default", "hud-layout.json"),
            JsonSerializer.Serialize(legacyLayout, HudCustomizationLoader.JsonOptions));
        File.WriteAllText(Path.Combine(directory, "README.md"),
            """
            # WtHud Engine Examples

            These documents are editable starting points for custom HUD features. Open any
            `hud-units.json` with `WtHud.exe enginepreview out.png 1280 720 <file>` or through
            the editor (`引擎 → HUD 单元… → 打开 / 导入 JSON…`).

            - `legacy-default`: the active HUD layout mapped to HudUnits (semantic reference and
              migration example for the old HUD).
            - `formation`: formation marker/readout units from the built-in feature.
            - `tapes`: speed/altitude tape units from the generic tape feature.
            - `showcase`: a complete sample using text, tapes, gauge, box, bracket, line,
              marker, group, expressions, user variables and animation.
            - `threshold-bars`: the threshold primitives: hollow Bar (vertical + horizontal),
              ArcBand gauge and a Cross warning marker.

            Enable one as a custom feature with `hud-features.json.customFeatures`, or copy
            and edit it in the editor. To run the whole old HUD through the engine feature layer,
            set `"legacyEngine": true` in `hud-features.json` or `WTHUD_ENGINE_HUD=1`.
            Enemy position/target data is never part of any sample; `navEnemy` stays on the
            official built-in path.
            """);
        File.WriteAllText(Path.Combine(directory, "showcase", "hud-variables.json"),
            """
            {
              "schemaVersion": 1,
              "variables": {
                "showExtra": { "type": "bool", "value": "true" },
                "demoGain": { "type": "number", "value": "2.5" }
              }
            }
            """);
    }

    private static Example Legacy(HudCustomizationSet custom)
    {
        var layout = custom.EffectiveLayout ?? new HudLayoutFile();
        var doc = HudUnitDocument.FromUnits(HudLegacyModuleAdapter.AdaptAll(layout));
        doc.Id = "example.legacy-default";
        doc.Name = "Legacy HUD (active layout)";
        doc.Description = "Semantic mapping of the active legacy layout modules; use as a reference when building a full HUD.";
        return new Example("legacy-default", "hud-units.json", doc);
    }

    private static Example Formation(HudConfig cfg, int width, int height)
    {
        var units = new List<HudUnit>();
        new FormationUnitFeature
        {
            Contacts = new[]
            {
                new FriendlyContact(-18, 820, "wing"),
                new FriendlyContact(-4, 1650, "wing"),
                new FriendlyContact(12, 2400, "wing"),
            },
        }.Collect(new HudFeatureContext
        {
            Snapshot = new TelemetrySnapshot { Valid = true },
            Config = cfg,
            WidthPx = width,
            HeightPx = height,
            PxPerDeg = height / 45.0,
        }, units);
        var doc = HudUnitDocument.FromUnits(units);
        doc.Id = "example.formation";
        doc.Name = "Formation example";
        doc.Description = "Built-in formation feature units; copy to customize markers, guidance and readouts.";
        return new Example("formation", "hud-units.json", doc);
    }

    private static Example Tapes(HudConfig cfg, int width, int height)
    {
        var units = new List<HudUnit>();
        new EngineTapeFeature
        {
            SpeedTrendMs2 = 2.0,
            VerticalSpeedMs = 8.0,
        }.Collect(new HudFeatureContext
        {
            Snapshot = new TelemetrySnapshot
            {
                Valid = true, IasKmh = 450, AltM = 1200, VyMs = 8.0,
            },
            Config = cfg,
            WidthPx = width,
            HeightPx = height,
            PxPerDeg = height / 45.0,
        }, units);
        var doc = HudUnitDocument.FromUnits(units);
        doc.Id = "example.tapes";
        doc.Name = "Tapes example";
        doc.Description = "Speed/altitude tape units; change placement, ticks, trend bars or value boxes.";
        return new Example("tapes", "hud-units.json", doc);
    }

    private static Example Showcase(HudConfig cfg, int width, int height)
    {
        var units = new List<HudUnit>
        {
            Text("showcase.title", "ENGINE SHOWCASE", HudAnchor.TopCenter, 0, 4, 1.6,
                animationId: "pulse-soft"),
            Text("showcase.ias.label", "IAS", HudAnchor.TopLeft, 4, 6, 1.0),
            Text("showcase.ias.value", "", HudAnchor.TopLeft, 4, 8, 1.3,
                expression: "ias"),
            Text("showcase.alt.label", "ALT", HudAnchor.TopLeft, 4, 10, 1.0),
            Text("showcase.alt.value", "", HudAnchor.TopLeft, 4, 12, 1.3,
                expression: "alt"),
            Text("showcase.extra", "", HudAnchor.TopLeft, 4, 14, 1.0,
                expression: "showExtra ? \"EXTRA ON\" : \"EXTRA OFF\""),
            Text("showcase.gain", "", HudAnchor.TopLeft, 4, 16, 1.0,
                expression: "\"GAIN \" + demoGain"),
            Text("showcase.footer", "Edit this document to build your own HUD", HudAnchor.BottomCenter, 0, -4, 0.9),
            new HudUnit
            {
                Id = "showcase.heading", Source = "showcase", Role = HudUnitRole.Readout,
                Primitive = HudUnitPrimitive.Tape,
                Placement = new HudUnitPlacement { Anchor = HudAnchor.TopCenter, OffsetYDeg = 9, WidthDeg = 20 },
                Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
                {
                    ["value"] = HudValue.FromNumber(275),
                    ["min"] = HudValue.FromNumber(0),
                    ["max"] = HudValue.FromNumber(360),
                    ["wrap"] = HudValue.FromNumber(360),
                    ["tickStep"] = HudValue.FromNumber(5),
                    ["halfTickCount"] = HudValue.FromNumber(6),
                    ["majorEvery"] = HudValue.FromNumber(2),
                    ["orientation"] = HudValue.FromText("horizontal"),
                    ["showValueBox"] = HudValue.FromBool(true),
                    ["valueText"] = HudValue.FromText("275"),
                },
            },
            new HudUnit
            {
                Id = "showcase.gauge", Source = "showcase", Role = HudUnitRole.Readout,
                Primitive = HudUnitPrimitive.Gauge,
                Placement = new HudUnitPlacement
                {
                    Anchor = HudAnchor.BottomRight, OffsetXDeg = -12, OffsetYDeg = -10,
                    WidthDeg = 8, HeightDeg = 8,
                },
                Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
                {
                    ["value"] = HudValue.FromNumber(7),
                    ["min"] = HudValue.FromNumber(0),
                    ["max"] = HudValue.FromNumber(12),
                    ["startAngle"] = HudValue.FromNumber(-135),
                    ["sweepAngle"] = HudValue.FromNumber(270),
                    ["ticks"] = HudValue.FromNumber(12),
                },
            },
            new HudUnit
            {
                Id = "showcase.box", Source = "showcase", Role = HudUnitRole.Decoration,
                Primitive = HudUnitPrimitive.Box,
                Placement = new HudUnitPlacement
                {
                    Anchor = HudAnchor.TopRight, OffsetXDeg = -8, OffsetYDeg = 6,
                    WidthDeg = 7, HeightDeg = 4,
                },
                Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
                {
                    ["fill"] = HudValue.FromBool(false),
                },
            },
            new HudUnit
            {
                Id = "showcase.bracket", Source = "showcase", Role = HudUnitRole.Decoration,
                Primitive = HudUnitPrimitive.Bracket,
                Placement = new HudUnitPlacement
                {
                    Anchor = HudAnchor.BottomLeft, OffsetXDeg = 9, OffsetYDeg = -8,
                    WidthDeg = 8, HeightDeg = 4,
                },
            },
            new HudUnit
            {
                Id = "showcase.line.h", Source = "showcase", Role = HudUnitRole.Decoration,
                Primitive = HudUnitPrimitive.Line,
                Placement = new HudUnitPlacement { Anchor = HudAnchor.Center },
                Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
                {
                    ["dxDeg"] = HudValue.FromNumber(2), ["dyDeg"] = HudValue.FromNumber(0),
                },
            },
            new HudUnit
            {
                Id = "showcase.line.v", Source = "showcase", Role = HudUnitRole.Decoration,
                Primitive = HudUnitPrimitive.Line,
                Placement = new HudUnitPlacement { Anchor = HudAnchor.Center },
                Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
                {
                    ["dxDeg"] = HudValue.FromNumber(0), ["dyDeg"] = HudValue.FromNumber(2),
                },
            },
            new HudUnit
            {
                Id = "showcase.marker", Source = "showcase", Role = HudUnitRole.Marker,
                Primitive = HudUnitPrimitive.Marker,
                Placement = new HudUnitPlacement { Anchor = HudAnchor.Center, OffsetYDeg = 4 },
            },
            new HudUnit
            {
                Id = "showcase.group", Source = "showcase", Role = HudUnitRole.Decoration,
                Primitive = HudUnitPrimitive.Group,
                Placement = new HudUnitPlacement { Anchor = HudAnchor.MiddleRight, OffsetXDeg = -8 },
                Children =
                {
                    Text("showcase.group.a", "GROUP A", HudAnchor.MiddleRight, -12, -1.6, 1.0),
                    Text("showcase.group.b", "GROUP B", HudAnchor.MiddleRight, -12, 0.0, 1.0),
                },
            },
        };
        new EngineTapeFeature
        {
            SpeedTrendMs2 = 2.0, VerticalSpeedMs = 8.0,
        }.Collect(new HudFeatureContext
        {
            Snapshot = new TelemetrySnapshot
            {
                Valid = true, IasKmh = 450, AltM = 1200, VyMs = 8.0, HeadingDeg = 275,
            },
            Config = cfg,
            WidthPx = width,
            HeightPx = height,
            PxPerDeg = height / 45.0,
        }, units);
        var doc = HudUnitDocument.FromUnits(units);
        doc.Id = "example.showcase";
        doc.Name = "Engine showcase";
        doc.Description = "Editable sample using every engine primitive, expressions and user variables.";
        return new Example("showcase", "hud-units.json", doc);
    }

    /// <summary>Showcase for the threshold primitives: Bar (vertical/horizontal), ArcBand and Cross.</summary>
    private static Example ThresholdBars(HudConfig cfg, int width, int height)
    {
        static Dictionary<string, HudValue> D(params (string Key, HudValue Value)[] pairs)
        {
            var d = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase);
            foreach (var (k, v) in pairs) d[k] = v;
            return d;
        }

        var units = new List<HudUnit>
        {
            Text("bars.title", "THRESHOLD BARS", HudAnchor.TopCenter, 0, 4, 0.9),
            new HudUnit
            {
                Id = "bars.ias", Source = "bars", Role = HudUnitRole.Readout,
                Primitive = HudUnitPrimitive.Bar,
                Color = new HudColor(120, 220, 150),
                Placement = new HudUnitPlacement { Anchor = HudAnchor.MiddleLeft, OffsetXDeg = 10, OffsetYDeg = -4 },
                Data = D(
                    ("orientation", HudValue.FromText("vertical")),
                    ("lengthDeg", HudValue.FromNumber(17)),
                    ("thicknessDeg", HudValue.FromNumber(1.5)),
                    ("valueExpression", HudValue.FromText("ias")),
                    ("min", HudValue.FromNumber(0)), ("max", HudValue.FromNumber(1000)),
                    ("zones", HudValue.FromText("900:1000:#EF4444:0.28")),
                    ("thresholds", HudValue.FromText("700:#FACC15:700;900:#EF4444:900")),
                    ("ticks", HudValue.FromText("0;250;500;750;1000")),
                    ("tickSide", HudValue.FromText("outside")),
                    ("showValue", HudValue.FromBool(true)),
                    ("valueFormat", HudValue.FromText("0")), ("unit", HudValue.FromText("KM/H")),
                    ("valueAt", HudValue.FromText("marker")),
                    ("valueFontScale", HudValue.FromNumber(0.85))),
            },
            new HudUnit
            {
                Id = "bars.g", Source = "bars", Role = HudUnitRole.Readout,
                Primitive = HudUnitPrimitive.Bar,
                Color = new HudColor(125, 211, 252),
                Placement = new HudUnitPlacement { Anchor = HudAnchor.BottomLeft, OffsetXDeg = 10, OffsetYDeg = -10 },
                Data = D(
                    ("orientation", HudValue.FromText("horizontal")),
                    ("lengthDeg", HudValue.FromNumber(16)),
                    ("thicknessDeg", HudValue.FromNumber(0.9)),
                    ("valueExpression", HudValue.FromText("ny")),
                    ("min", HudValue.FromNumber(0)), ("max", HudValue.FromNumber(12)),
                    ("zones", HudValue.FromText("9:12:#EF4444:0.28")),
                    ("thresholds", HudValue.FromText("7:#FACC15:7G;9:#EF4444:9G")),
                    ("ticks", HudValue.FromText("0;3;6;9;12")),
                    ("tickSide", HudValue.FromText("outside")),
                    ("fillFrom", HudValue.FromText("start")),
                    ("showValue", HudValue.FromBool(true)),
                    ("valueFormat", HudValue.FromText("0.0")), ("unit", HudValue.FromText("G")),
                    ("valueAt", HudValue.FromText("end"))),
            },
            new HudUnit
            {
                Id = "bars.aoa", Source = "bars", Role = HudUnitRole.Readout,
                Primitive = HudUnitPrimitive.ArcBand,
                Color = new HudColor(250, 204, 21),
                Placement = new HudUnitPlacement { Anchor = HudAnchor.MiddleRight, OffsetXDeg = -14, OffsetYDeg = -2 },
                Data = D(
                    ("radiusDeg", HudValue.FromNumber(7.5)),
                    ("thicknessDeg", HudValue.FromNumber(1.3)),
                    ("startAngle", HudValue.FromNumber(135)), ("sweepAngle", HudValue.FromNumber(270)),
                    ("valueExpression", HudValue.FromText("aoa")),
                    ("min", HudValue.FromNumber(0)), ("max", HudValue.FromNumber(30)),
                    ("zones", HudValue.FromText("24:30:#EF4444:0.32")),
                    ("thresholds", HudValue.FromText("24:#FACC15:24;28:#EF4444:28")),
                    ("ticks", HudValue.FromText("0;10;20;30")),
                    ("showValue", HudValue.FromBool(true)),
                    ("valueFormat", HudValue.FromText("0.0")), ("unit", HudValue.FromText("°")),
                    ("valueAt", HudValue.FromText("center")),
                    ("valueFontScale", HudValue.FromNumber(1.15))),
            },
            new HudUnit
            {
                Id = "bars.warn", Source = "bars", Role = HudUnitRole.Alert,
                Primitive = HudUnitPrimitive.Cross,
                Color = new HudColor(248, 113, 113),
                Placement = new HudUnitPlacement { Anchor = HudAnchor.BottomRight, OffsetXDeg = -10, OffsetYDeg = -10 },
                Data = D(
                    ("style", HudValue.FromText("x")),
                    ("sizeDeg", HudValue.FromNumber(1.1)),
                    ("gapDeg", HudValue.FromNumber(0.12)),
                    ("lineWidth", HudValue.FromNumber(2.0)),
                    ("showRing", HudValue.FromBool(true)),
                    ("ringRadiusDeg", HudValue.FromNumber(1.9)),
                    ("ringLineWidth", HudValue.FromNumber(1.3))),
            },
        };
        var doc = HudUnitDocument.FromUnits(units);
        doc.Id = "example.threshold-bars";
        doc.Name = "Threshold bars / arc band / cross";
        doc.Description = "Hollow threshold Bar (horizontal + vertical), ArcBand gauge and a Cross warning mark.";
        return new Example("threshold-bars", "hud-units.json", doc);
    }

    private static HudUnit Text(string id, string text, HudAnchor anchor, double x, double y,
                                double fontScale, string? expression = null, string? animationId = null)
    {
        var unit = new HudUnit
        {
            Id = id,
            Source = "showcase",
            Role = HudUnitRole.Readout,
            Primitive = HudUnitPrimitive.Text,
            Text = text,
            Placement = new HudUnitPlacement
            {
                Anchor = anchor, OffsetXDeg = x, OffsetYDeg = y,
            },
            Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["fontScale"] = HudValue.FromNumber(fontScale),
            },
        };
        if (!string.IsNullOrWhiteSpace(expression))
            unit.Data["textExpression"] = HudValue.FromText(expression);
        if (!string.IsNullOrWhiteSpace(animationId))
            unit.AnimationId = animationId;
        return unit;
    }
}
