// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;

namespace WtHud;

/// <summary>
/// Legacy speed/altitude tape geometry as HudUnits. Mirrors AddSpeedTape/AddAltTape:
/// 50 km/h (100 km/h major) speed ticks, 100 m (200 m major) altitude ticks, boxed values,
/// ACC/MACH readouts, V/S, trend bars, radar altitude and unit labels.
/// </summary>
internal sealed class EngineLegacyTapeFeature : IHudFeature
{
    public bool ShowSpeed { get; set; } = true;
    public bool ShowAltitude { get; set; } = true;
    public bool UseTas { get; set; }
    public bool FormationOnly { get; set; }
    public bool Overspeed { get; set; }
    public double? TargetSpeedKmh { get; set; }
    public bool AmberAccelZero { get; set; }
    public double AccelScale { get; set; } = 1.0;
    public double IasKmh { get; set; }
    public double TasKmh { get; set; }
    public double Mach { get; set; }
    public double AccelMs2 { get; set; }
    public double AltitudeM { get; set; }
    public bool AltitudeIsRadar { get; set; }
    public double VyMs { get; set; }
    public SpeedUnit DisplaySpeedUnit { get; set; } = SpeedUnit.Kmh;
    public LengthUnit DisplayLengthUnit { get; set; } = LengthUnit.Metric;
    public double SpeedOffsetDeg { get; set; } = 12.0;
    public double AltOffsetDeg { get; set; } = 12.0;
    public double AimSpeedOffsetDeg { get; set; } = 19.0;
    public double AimAltOffsetDeg { get; set; } = 19.0;
    /// <summary>0..1 aim-layout blend: tapes glide outward to Aim*OffsetDeg (old classic aim layout).</summary>
    public double Blend { get; set; }
    public double SpeedOffsetX { get; set; }
    public double SpeedOffsetY { get; set; }
    public double AltOffsetX { get; set; }
    public double AltOffsetY { get; set; }
    public double SpeedScale { get; set; } = 1.0;
    public double AltScale { get; set; } = 1.0;
    public double CenterOffsetXDeg { get; set; }
    public double CenterOffsetYDeg { get; set; }
    public HudColor Color { get; set; } = new(255, 255, 255);
    public HudColor WarnColor { get; set; } = new(255, 190, 60);
    public HudColor DangerColor { get; set; } = new(255, 60, 60);

    public string Id => "tapes";

    public void Collect(HudFeatureContext context, ICollection<HudUnit> output)
    {
        var px = context.PxPerDeg;
        _px = px;
        var line = Math.Max(1.0, 0.05 * px);
        var font = 0.72 * px;
        var fontSmall = 0.55 * px;
        var speedOffset = SpeedOffsetDeg + (AimSpeedOffsetDeg - SpeedOffsetDeg) * Blend;
        var altOffset = AltOffsetDeg + (AimAltOffsetDeg - AltOffsetDeg) * Blend;
        if (ShowSpeed) Speed(output, px, line, font * SpeedScale, fontSmall * SpeedScale, speedOffset);
        if (ShowAltitude) Altitude(output, context, px, line, font * AltScale, fontSmall * AltScale, altOffset);
    }

    private void Speed(ICollection<HudUnit> output, double px, double line, double font, double fontSmall, double offsetDeg)
    {
        var x = -offsetDeg - SpeedOffsetX;
        var cy = SpeedOffsetY;
        var span = 6.2;
        var speedUnit = DisplaySpeedUnit;
        var kmhPerUnit = Units.KmhPerSpeedUnit(speedUnit);
        var tickStep = Units.SpeedTickStep(speedUnit);
        var majorStep = Units.SpeedMajorStep(speedUnit);
        var shownKmh = UseTas ? TasKmh : IasKmh;
        var shownDisp = shownKmh / kmhPerUnit;
        var pxPerKmh = 1.5 * px / 50.0;
        var rangeDisp = (span * px) / pxPerKmh / kmhPerUnit;
        var col = Color;

        output.Add(Line("engine.speed.axis", x, cy - span, 0, span * 2, line, col));
        var startV = Math.Floor((shownDisp - rangeDisp) / tickStep) * tickStep;
        for (var v = startV; v <= shownDisp + rangeDisp; v += tickStep)
        {
            if (v < 0) continue;
            var localY = (shownDisp - v) * (1.5 / 50.0 * kmhPerUnit);
            if (Math.Abs(localY) > span) continue;
            var major = Math.Abs(v % majorStep) < 0.01;
            output.Add(Line("engine.speed.tick." + v.ToString("0", CultureInfo.InvariantCulture),
                x + (major ? -1.0 : -0.6), cy + localY, major ? 1.0 : 0.6, 0, line, Fade(col, 0.8)));
            if (major && Math.Abs(localY) > 2.8)
                output.Add(Text("engine.speed.label." + v.ToString("0", CultureInfo.InvariantCulture),
                    x - 2.6, cy + localY, ((int)Math.Round(v)).ToString("0", CultureInfo.InvariantCulture),
                    fontSmall, Fade(col, 0.7), "right"));
        }

        var overspeed = Overspeed;
        var speedText = Units.SpeedText(shownKmh, speedUnit);
        var boxWidth = BoxWidthDeg(speedText, font, px);
        var boxColor = overspeed ? DangerColor : col;
        Boxed(output, "speed.value", x - 0.6 - boxWidth, cy, boxWidth, speedText, font, boxColor, line);

        if (TargetSpeedKmh is double tgt && tgt > 1)
        {
            var dvShow = Units.SpeedDelta(tgt - shownKmh, speedUnit);
            if (dvShow != 0)
            {
                var boxLeft = x - 0.6 - boxWidth;
                output.Add(Text("engine.speed.delta", boxLeft, cy + 1.55,
                    (dvShow > 0 ? "+" : "-") + Math.Abs(dvShow).ToString(CultureInfo.InvariantCulture),
                    fontSmall * 0.95, Fade(WarnColor, 0.9), "left"));
            }
            var tY = Math.Clamp((shownKmh - tgt) * 1.5 / 50.0, -span, span);
            output.Add(Polyline("engine.speed.target", x, cy + tY, new[]
            {
                "-0.35,0", "-1.15,-0.5", "-1.15,0.5", "-0.35,0",
            }, 2.0, WarnColor));
        }

        var accText = "ACC " + AccelMs2.ToString("+0.0;-0.0", CultureInfo.InvariantCulture);
        if (FormationOnly) accText += " " + Units.AccelUnitLabel;
        output.Add(Text("engine.speed.acc", x + 1.7, cy + 2.6, accText, fontSmall,
            Math.Abs(AccelMs2) > 5 ? WarnColor : Fade(col, 0.9), "left"));
        output.Add(Text("engine.speed.mach", x + 1.7, cy + 4.1,
            "M " + Mach.ToString("0.00", CultureInfo.InvariantCulture), fontSmall, Fade(col, 0.9), "left"));

        var accLen = Math.Clamp(Math.Abs(AccelMs2) * 0.50 * px, 0, 5.0 * px) / px;
        var accBarX = x + 1.3;
        var accW = line * AccelScale;
        output.Add(Line("engine.speed.accZero", accBarX - 0.25, cy, 0.5, 0, accW,
            AmberAccelZero ? Fade(WarnColor, 0.9) : Fade(col, 0.55)));
        if (accLen > 0.15)
        {
            var dir = AccelMs2 >= 0 ? -1 : 1;
            output.Add(Line("engine.speed.accBar", accBarX, cy, 0, dir * accLen, accW, Fade(col, 0.85)));
        }

        output.Add(Text("engine.speed.unit", x - 4.6, cy - 3.4, Units.SpeedCapsLabel(speedUnit),
            fontSmall * 0.85, Fade(col, 0.5), "right"));
    }

    private void Altitude(ICollection<HudUnit> output, HudFeatureContext context, double px,
                          double line, double font, double fontSmall, double offsetDeg)
    {
        var x = offsetDeg + AltOffsetX;
        var cy = AltOffsetY;
        var span = 6.2;
        var lengthUnit = DisplayLengthUnit;
        var metresPerUnit = Units.MetresPerLengthUnit(lengthUnit);
        var tickStep = Units.AltTickStep(lengthUnit);
        var majorStep = Units.AltMajorStep(lengthUnit);
        var altDisp = AltitudeM / metresPerUnit;
        var pxPerM = 1.5 * px / 100.0;
        var rangeDisp = (span * px) / pxPerM / metresPerUnit;
        var col = Color;

        output.Add(Line("engine.alt.axis", x, cy - span, 0, span * 2, line, col));
        var startV = Math.Floor((altDisp - rangeDisp) / tickStep) * tickStep;
        for (var v = startV; v <= altDisp + rangeDisp; v += tickStep)
        {
            if (v < 0) continue;
            var localY = (altDisp - v) * (1.5 / 100.0 * metresPerUnit);
            if (Math.Abs(localY) > span) continue;
            var major = Math.Abs(v % majorStep) < 0.01;
            output.Add(Line("engine.alt.tick." + v.ToString("0", CultureInfo.InvariantCulture),
                x, cy + localY, major ? 1.0 : 0.6, 0, line, Fade(col, 0.8)));
            if (major && Math.Abs(localY) > 2.8)
                output.Add(Text("engine.alt.label." + v.ToString("0", CultureInfo.InvariantCulture),
                    x + 2.6, cy + localY, ((int)Math.Round(v)).ToString("0", CultureInfo.InvariantCulture),
                    fontSmall, Fade(col, 0.7), "left"));
        }

        var tapeColor = col;
        if (AltitudeIsRadar)
        {
            if (AltitudeM < 10) tapeColor = DangerColor;
            else if (AltitudeM < 50) tapeColor = WarnColor;
        }
        var altText = Units.LengthText(AltitudeM, lengthUnit);
        var boxWidth = BoxWidthDeg(altText, font, px);
        Boxed(output, "alt.value", x + 0.6, cy, boxWidth, altText, font, tapeColor, line);
        if (AltitudeIsRadar)
            output.Add(Text("engine.alt.ra", x + 2.2, cy - 2.4, "RA", fontSmall * 0.85,
                Fade(tapeColor, 0.8), "left"));

        var vyLen = Math.Clamp(Math.Abs(VyMs) * 0.05 * px, 0, 5.0 * px) / px;
        var vyBarX = x - 1.3;
        output.Add(Line("engine.alt.vyZero", vyBarX - 0.25, cy, 0.5, 0, line, Fade(col, 0.55)));
        if (vyLen > 0.15)
        {
            var dir = VyMs >= 0 ? -1 : 1;
            output.Add(Line("engine.alt.vyBar", vyBarX, cy, 0, dir * vyLen, line, Fade(col, 0.85)));
        }

        var vsText = "V/S " + (VyMs >= 0 ? "+" : "") + Units.VerticalSpeedNumber(VyMs, lengthUnit);
        if (FormationOnly) vsText += " " + Units.VerticalSpeedUnitLabel(lengthUnit);
        output.Add(Text("engine.alt.vs", x - 1.5, cy + 2.6, vsText, fontSmall, Fade(col, 0.9), "right"));
        output.Add(Text("engine.alt.unit", x + 4.6, cy - 3.4, Units.LengthCapsLabel(lengthUnit),
            fontSmall * 0.85, Fade(col, 0.5), "left"));
    }

    private void Boxed(ICollection<HudUnit> output, string id, double leftX, double y,
                       double widthDeg, string text, double fontPx, HudColor color, double lineWidth)
    {
        var px = _px;
        var cx = CenterOffsetXDeg + leftX + widthDeg * 0.5;
        var cy = CenterOffsetYDeg + y;
        var heightDeg = fontPx * 1.45 / Math.Max(1.0, px);
        output.Add(new HudUnit
        {
            Id = "engine." + id + ".box",
            Source = Id,
            Role = HudUnitRole.Readout,
            Primitive = HudUnitPrimitive.Box,
            Placement = new HudUnitPlacement
            {
                Anchor = HudAnchor.Center, OffsetXDeg = cx, OffsetYDeg = cy,
                WidthDeg = widthDeg, HeightDeg = heightDeg,
            },
            Color = color,
            Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["lineWidth"] = HudValue.FromNumber(lineWidth),
            },
        });
        output.Add(new HudUnit
        {
            Id = "engine." + id + ".text",
            Source = Id,
            Role = HudUnitRole.Readout,
            Primitive = HudUnitPrimitive.Text,
            Text = text,
            Placement = new HudUnitPlacement
            {
                Anchor = HudAnchor.Center, OffsetXDeg = cx, OffsetYDeg = cy,
            },
            Color = color,
            Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["align"] = HudValue.FromText("center"),
                // theme base * DPI; fontPx already includes old classic 0.72 factor.
                ["fontScale"] = HudValue.FromNumber(fontPx / Math.Max(0.001, px)),
            },
        });
    }

    private double _px;

    private HudUnit Line(string id, double x, double y, double dx, double dy,
                         double width, HudColor color) => new()
    {
        Id = id, Source = Id, Role = HudUnitRole.Decoration, Primitive = HudUnitPrimitive.Line,
        Placement = Place(x, y), Color = color,
        Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
        {
            ["dxDeg"] = HudValue.FromNumber(dx),
            ["dyDeg"] = HudValue.FromNumber(dy),
            ["lineWidth"] = HudValue.FromNumber(width),
        },
    };

    private HudUnit Polyline(string id, double x, double y, string[] points, double width, HudColor color) => new()
    {
        Id = id, Source = Id, Role = HudUnitRole.Decoration, Primitive = HudUnitPrimitive.Polyline,
        Placement = Place(x, y), Color = color,
        Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
        {
            ["points"] = HudValue.FromText(string.Join(";", points)),
            ["lineWidth"] = HudValue.FromNumber(width),
        },
    };

    private HudUnit Text(string id, double x, double y, string text, double fontPx, HudColor color,
                         string align) => new()
    {
        Id = id, Source = Id, Role = HudUnitRole.Readout, Primitive = HudUnitPrimitive.Text,
        Text = text, Placement = Place(x, y), Color = color,
        Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
        {
            ["align"] = HudValue.FromText(align),
            ["fontScale"] = HudValue.FromNumber(fontPx / Math.Max(0.001, _px)),
        },
    };

    private HudUnitPlacement Place(double x, double y) => new()
    {
        Anchor = HudAnchor.Center,
        OffsetXDeg = CenterOffsetXDeg + x,
        OffsetYDeg = CenterOffsetYDeg + y,
    };

    private static double TextWidthEm(string text)
    {
        double w = 0;
        foreach (var ch in text) w += ch < 0x80 ? 0.62 : 1.0;
        return w;
    }

    private static double BoxWidthDeg(string text, double fontPx, double px)
    {
        var em = TextWidthEm(text);
        return Math.Max(fontPx * 2.0, em * fontPx + fontPx * 0.35) / Math.Max(1.0, px);
    }

    private static HudColor Fade(HudColor color, double alpha) =>
        new(color.R, color.G, color.B,
            (byte)Math.Clamp((int)(color.A * Math.Clamp(alpha, 0, 1)), 0, 255));
}
