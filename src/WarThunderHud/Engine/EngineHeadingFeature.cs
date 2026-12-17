// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;

namespace WtHud;

/// <summary>
/// Heading tape migration. Geometry mirrors the legacy AddHeadingTape so the engine path can
/// be compared pixel-for-pixel: 6-degree half span, 30-degree major ticks, 00-style labels,
/// current mark and 3-digit current heading.
/// </summary>
internal sealed class EngineHeadingFeature : IHudFeature
{
    public double HeadingDeg { get; set; }
    public double? TargetHeadingDeg { get; set; }
    public double CenterOffsetXDeg { get; set; }
    public double CenterOffsetYDeg { get; set; }
    public double HeadingScale { get; set; } = 1.0;
    public double HeadingHalfSpanDeg { get; set; } = 6.0;
    public double PixelsPer10Deg { get; set; } = 2.4;
    public bool ShowHeading { get; set; } = true;
    /// <summary>Target layout: label every N degrees (default 30 = legacy 00/03/06...).</summary>
    public double LabelEveryDeg { get; set; } = 30.0;
    public double TickEveryDeg { get; set; } = 10.0;
    public bool ShowValue { get; set; } = true;
    public bool ValueTens { get; set; }
    public bool ShowCurrentMark { get; set; } = true;
    public double LabelFontScale { get; set; } = 1.0;
    public double TickLenScale { get; set; } = 1.0;
    public double PresentationFontSize { get; set; }
    public HudColor Color { get; set; } = new(255, 255, 255);
    public HudColor WarnColor { get; set; } = new(255, 190, 60);

    public string Id => "heading";

    public void Collect(HudFeatureContext context, ICollection<HudUnit> output)
    {
        if (!ShowHeading) return;
        var pxPerDeg = context.PxPerDeg;
        var line = Math.Max(1.0, 0.05 * pxPerDeg);
        var font = 0.72 * pxPerDeg * HeadingScale;
        var fontSmall = 0.55 * pxPerDeg * HeadingScale;
        var span = HeadingHalfSpanDeg;
        var pxPer10 = PixelsPer10Deg;
        var hdg = HeadingDeg;

        output.Add(Line("engine.heading.axis", CenterOffsetXDeg - span, CenterOffsetYDeg,
            span * 2, 0, line, Color));

        var tickEvery = Math.Max(1.0, TickEveryDeg);
        var labelEvery = Math.Max(tickEvery, LabelEveryDeg);
        var halfRange = HeadingHalfSpanDeg * 10 / PixelsPer10Deg;
        var first = Math.Ceiling((hdg - halfRange) / tickEvery) * tickEvery;
        var presentationFont = PresentationFontSize > 0
            ? PresentationFontSize
            : 0.72 * pxPerDeg * HeadingScale;
        var labelFontScale = 0.55 * pxPerDeg * HeadingScale * LabelFontScale
                             / Math.Max(0.01, presentationFont);
        for (var d = first; d <= hdg + halfRange; d += tickEvery)
        {
            var localX = (d - hdg) * pxPer10 / 10.0;
            if (Math.Abs(localX) > span) continue;
            var major = Math.Abs(d / labelEvery - Math.Round(d / labelEvery)) < 0.01;
            output.Add(Line("engine.heading.tick." + d.ToString("0.##", CultureInfo.InvariantCulture),
                CenterOffsetXDeg + localX, CenterOffsetYDeg,
                0, (major ? 0.9 : 0.5) * TickLenScale, line, Fade(Color, 0.8)));
            if (major)
            {
                var label = ((int)Math.Round(d) % 360 + 360) % 360;
                var twoDigitWrap = labelEvery < 29.9 && label == 0;
                var text = twoDigitWrap
                    ? "36"
                    : (label / 10).ToString("00", CultureInfo.InvariantCulture);
                output.Add(Text("engine.heading.label." + label,
                    CenterOffsetXDeg + localX, CenterOffsetYDeg - 0.9,
                    text,
                    labelFontScale,
                    Fade(Color, 0.8)));
            }
        }

        if (ShowCurrentMark)
        {
            output.Add(new HudUnit
            {
                Id = "engine.heading.currentMark",
                Source = Id,
                Role = HudUnitRole.Marker,
                Primitive = HudUnitPrimitive.Polyline,
                Placement = Place(CenterOffsetXDeg, CenterOffsetYDeg),
                Color = Color,
                Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
                {
                    ["points"] = HudValue.FromText("-0.7,1.6;0,0.35;0.7,1.6"),
                    ["lineWidth"] = HudValue.FromNumber(line),
                },
            });
        }
        if (ShowValue)
        {
            var valueHeading = ((int)Math.Round(hdg) % 360 + 360) % 360;
            var valueText = ValueTens
                ? (valueHeading / 10).ToString("00", CultureInfo.InvariantCulture)
                : valueHeading == 0
                    ? "000"
                    : valueHeading.ToString("000", CultureInfo.InvariantCulture);
            output.Add(Text("engine.heading.value", CenterOffsetXDeg, CenterOffsetYDeg + 2.3,
                valueText, 1.0, Color));
        }

        if (TargetHeadingDeg is double target)
        {
            var rel = target - hdg;
            while (rel > 180) rel -= 360;
            while (rel < -180) rel += 360;
            var hx = rel * pxPer10 / 10.0;
            if (Math.Abs(hx) <= span)
            {
                output.Add(new HudUnit
                {
                    Id = "engine.heading.targetMark",
                    Source = Id,
                    Role = HudUnitRole.Marker,
                    Primitive = HudUnitPrimitive.Polyline,
                    Placement = Place(CenterOffsetXDeg + hx, CenterOffsetYDeg),
                    Color = WarnColor,
                    Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["points"] = HudValue.FromText("-0.42,-0.80;0.42,-0.80;0,-0.12;-0.42,-0.80"),
                        ["lineWidth"] = HudValue.FromNumber(1.8),
                    },
                });
            }
        }
    }

    private HudUnit Line(string id, double x, double y, double dx, double dy,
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

    private HudUnit Text(string id, double x, double y, string text, double fontScale, HudColor color) => new()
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
            ["align"] = HudValue.FromText("center"),
            ["fontScale"] = HudValue.FromNumber(fontScale),
        },
    };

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
