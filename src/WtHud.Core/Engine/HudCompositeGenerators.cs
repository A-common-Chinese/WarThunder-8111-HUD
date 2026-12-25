// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using WtHud.Customization;

namespace WtHud.Engine;

/// <summary>
/// Built-in composite generators: definitions whose parts are computed from params at expansion
/// time. First generator: "tick-ruler" (linear ruler axis + major/minor ticks + labels). Instances
/// still store the generated parts statically inside the Group; the generator only runs when the
/// definition is expanded/regenerated (e.g. changing a generator instance's params in the editor).
/// </summary>
public static class HudCompositeGenerators
{
    public const string TickRuler = "tick-ruler";
    public const string Bar = "bar";
    public const string ArcBand = "arc-band";
    public const string Tape = "tape";
    public const string Gauge = "gauge";
    public const string ArcTape = "arc-tape";
    public const string RingTape = "ring-tape";
    public const string Cross = "cross";

    public static readonly string[] Known =
        { TickRuler, Bar, ArcBand, Tape, Gauge, ArcTape, RingTape, Cross };

    private static readonly HashSet<string> CaptionKeys = new(StringComparer.OrdinalIgnoreCase)
        { "caption", "captionColor", "captionScale", "captionOffsetXDeg", "captionOffsetYDeg" };

    private static string Get(IReadOnlyDictionary<string, string> p, string key, string fallback) =>
        p.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v) ? v : fallback;

    private static double Num(IReadOnlyDictionary<string, string> p, string key, double fallback)
    {
        var s = Get(p, key, fallback.ToString(CultureInfo.InvariantCulture));
        return double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && double.IsFinite(n) ? n : fallback;
    }

    private static bool Bool(IReadOnlyDictionary<string, string> p, string key, bool fallback)
    {
        var s = Get(p, key, fallback ? "true" : "false").Trim().ToLowerInvariant();
        return s is "true" or "1" or "yes";
    }

    public static List<HudCompositePart> Expand(string generator, HudCompositeDef def, IReadOnlyDictionary<string, string> parameters)
    {
        switch (generator)
        {
            case TickRuler: return TickRulerParts(parameters);
            case Bar: return DynamicWrapper(HudUnitPrimitive.Bar, parameters);
            case ArcBand: return DynamicWrapper(HudUnitPrimitive.ArcBand, parameters);
            case Tape: return DynamicWrapper(HudUnitPrimitive.Tape, parameters);
            case Gauge: return DynamicWrapper(HudUnitPrimitive.Gauge, parameters);
            case ArcTape: return DynamicWrapper(HudUnitPrimitive.ArcTape, parameters);
            case RingTape: return DynamicWrapper(HudUnitPrimitive.RingTape, parameters);
            case Cross: return DynamicWrapper(HudUnitPrimitive.Cross, parameters);
            default: return new List<HudCompositePart>();
        }
    }

    /// <summary>
    /// Wraps one engine-rendered parameterised widget as a single composite part (plus an optional
    /// caption Text part). Every non-caption param is forwarded as a `{{key}}` data template, so
    /// runtime substitution keeps value/format/colour overrides live; geometry changes to the
    /// wrapper (length/radius/etc.) re-run the generator when the editor saves instance params.
    /// </summary>
    private static List<HudCompositePart> DynamicWrapper(HudUnitPrimitive primitive, IReadOnlyDictionary<string, string> p)
    {
        var part = new HudCompositePart
        {
            Id = primitive.ToString().ToLowerInvariant(), Role = HudUnitRole.Readout, Primitive = primitive,
            OffsetXDeg = 0, OffsetYDeg = 0, Scale = 1, Color = null,
            Data = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
        };
        foreach (var pair in p)
        {
            if (CaptionKeys.Contains(pair.Key) || string.IsNullOrWhiteSpace(pair.Value)) continue;
            part.Data[pair.Key] = "{{" + pair.Key + "}}";
        }
        var parts = new List<HudCompositePart> { part };
        if (!string.IsNullOrWhiteSpace(Get(p, "caption", "")))
        {
            var text = new HudCompositePart
            {
                Id = "caption", Role = HudUnitRole.Decoration, Primitive = HudUnitPrimitive.Text,
                Text = "{{caption}}",
                OffsetXDeg = Num(p, "captionOffsetXDeg", 0), OffsetYDeg = Num(p, "captionOffsetYDeg", -3.2),
                Scale = 1, Color = null,
                Data =
                {
                    ["fontScale"] = Num(p, "captionScale", 0.75).ToString("0.###", CultureInfo.InvariantCulture),
                    ["align"] = "center",
                    ["color"] = "{{captionColor}}",
                },
            };
            parts.Add(text);
        }
        return parts;
    }

    private static List<HudCompositePart> TickRulerParts(IReadOnlyDictionary<string, string> p)
    {
        var parts = new List<HudCompositePart>();
        var len = Math.Clamp(Num(p, "lengthDeg", 8), 1, 24);
        var start = Num(p, "start", 0);
        var step = Math.Max(0.05, Num(p, "majorStep", 1));
        var minor = Math.Clamp((int)Math.Round(Num(p, "minorPerMajor", 4)), 0, 10);
        var labelEvery = Math.Max(1, (int)Math.Round(Num(p, "labelEvery", 2)));
        var tickLen = Math.Clamp(Num(p, "tickLenDeg", 0.45), 0.1, 2.0);
        var lw = Math.Max(0.5, Num(p, "lineWidth", 1.2));
        var labelScale = Math.Clamp(Num(p, "labelScale", 0.65), 0.3, 2.0);
        var vertical = Get(p, "orientation", "h").Trim().ToLowerInvariant().StartsWith("v");
        var showLabels = Bool(p, "showLabels", true);
        var majors = Math.Min(40, Math.Max(1, (int)Math.Floor(len / step + 1e-9)));
        // Colours stay as templates so instance-level colour overrides work without regenerating.
        HudCompositePart Part(string id, HudUnitPrimitive prim, double x, double y) => new()
        {
            Id = id, Role = HudUnitRole.Decoration, Primitive = prim,
            OffsetXDeg = x, OffsetYDeg = y, Scale = 1, Color = null,
            Data = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
        };
        void Line(string id, double x, double y, double dx, double dy, string colorKey, double width)
        {
            var part = Part(id, HudUnitPrimitive.Line, x, y);
            part.Data["dxDeg"] = dx.ToString("0.####", CultureInfo.InvariantCulture);
            part.Data["dyDeg"] = dy.ToString("0.####", CultureInfo.InvariantCulture);
            part.Data["lineWidth"] = width.ToString("0.###", CultureInfo.InvariantCulture);
            part.Data["color"] = "{{" + colorKey + "}}";
            part.Data["lineCap"] = "round";
            parts.Add(part);
        }
        var half = len / 2.0;
        if (!vertical)
        {
            Line("axis", -half, 0, len, 0, "color", lw);
            for (var j = 0; j <= majors; j++)
            {
                var x = -half + j * step;
                if (x > half + 1e-6) break;
                var major = j == majors || Math.Abs(j * step + step - len) > step * 0.5; // last / standard major both drawn
                Line("tick.major." + j, x, 0, 0, tickLen, "color", lw);
                if (minor > 0 && j < majors)
                {
                    for (var k = 1; k < minor; k++)
                    {
                        var mx = x + k * step / minor;
                        if (mx > half + 1e-6) break;
                        Line($"tick.minor.{j}.{k}", mx, 0, 0, tickLen * 0.55, "color", lw * 0.8);
                    }
                }
                if (showLabels && j % labelEvery == 0)
                {
                    var value = start + j * step;
                    var t = Part("label." + j, HudUnitPrimitive.Text, x, tickLen + 0.34);
                    t.Text = value.ToString("0.###", CultureInfo.InvariantCulture);
                    t.Role = HudUnitRole.Readout;
                    t.Data["fontScale"] = labelScale.ToString("0.###", CultureInfo.InvariantCulture);
                    t.Data["align"] = "center";
                    t.Data["color"] = "{{labelColor}}";
                    parts.Add(t);
                }
            }
        }
        else
        {
            Line("axis", 0, -half, 0, len, "color", lw);
            for (var j = 0; j <= majors; j++)
            {
                var y = -half + j * step;
                if (y > half + 1e-6) break;
                Line("tick.major." + j, 0, y, tickLen, 0, "color", lw);
                if (minor > 0 && j < majors)
                {
                    for (var k = 1; k < minor; k++)
                    {
                        var my = y + k * step / minor;
                        if (my > half + 1e-6) break;
                        Line($"tick.minor.{j}.{k}", 0, my, tickLen * 0.55, 0, "color", lw * 0.8);
                    }
                }
                if (showLabels && j % labelEvery == 0)
                {
                    var value = start + j * step;
                    var t = Part("label." + j, HudUnitPrimitive.Text, tickLen + 0.34, y);
                    t.Text = value.ToString("0.###", CultureInfo.InvariantCulture);
                    t.Role = HudUnitRole.Readout;
                    t.Data["fontScale"] = labelScale.ToString("0.###", CultureInfo.InvariantCulture);
                    t.Data["align"] = "left";
                    t.Data["color"] = "{{labelColor}}";
                    parts.Add(t);
                }
            }
        }
        return parts;
    }
}
