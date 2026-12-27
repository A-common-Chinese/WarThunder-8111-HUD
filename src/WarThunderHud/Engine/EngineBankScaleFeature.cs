// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;

namespace WtHud;

/// <summary>Bank scale migration: ticks, labels and the current-bank pointer as HudUnits.</summary>
internal sealed class EngineBankScaleFeature : IHudFeature
{
    public double BankDeg { get; set; }
    public double AttAlpha { get; set; } = 1;
    public double CenterOffsetXDeg { get; set; }
    public double CenterOffsetYDeg { get; set; }
    public double RadiusDeg { get; set; } = 8.6;
    public double AimRadiusDeg { get; set; } = 17.2;
    public double AimCenterUpDeg { get; set; } = 0.5;
    /// <summary>0..1 aim-layout blend: radius doubles and the scale lifts (old classic aim layout).</summary>
    public double Blend { get; set; }
    public double TickSpanDeg { get; set; } = 60;
    public bool TargetStyle { get; set; }
    public bool Linear { get; set; }
    public double HorizontalScale { get; set; } = 1.0;
    public bool RotateWithBank { get; set; }
    public double TickEveryDeg { get; set; } = 10.0;
    public double LabelEveryDeg { get; set; } = 30.0;
    public double TickLenScale { get; set; } = 1.0;
    public double LabelFontScale { get; set; } = 1.0;
    public bool ShowPointer { get; set; } = true;
    public bool ShowReadout { get; set; } = true;
    public double TargetLineWidth { get; set; } = 1.0;
    public double PresentationFontSize { get; set; }
    public HudColor Color { get; set; } = new(255, 255, 255);
    public HudColor WarnColor { get; set; } = new(255, 190, 60);

    public string Id => "bankScale";

    public void Collect(HudFeatureContext context, ICollection<HudUnit> output)
    {
        if (AttAlpha <= 0.05) return;
        if (TargetStyle && Linear)
        {
            CollectLinearTarget(context, output);
            return;
        }
        var r = RadiusDeg + (AimRadiusDeg - RadiusDeg) * Blend;
        var centerY = CenterOffsetYDeg - AimCenterUpDeg * Blend;
        var presentationFont = PresentationFontSize > 0 ? PresentationFontSize : 0.72 * context.PxPerDeg;
        var unitFontScale = 0.72 * context.PxPerDeg / Math.Max(1.0, presentationFont);
        var span = (int)Math.Round(TickSpanDeg);
        for (var a = -span; a <= span; a += 10)
        {
            var ang = (-90 + a) * Math.PI / 180.0;
            var major = a == 0 || Math.Abs(a) == 30 || Math.Abs(a) == 60;
            var len = (major ? 1.0 : 0.55);
            var x1 = Math.Cos(ang) * r;
            var y1 = Math.Sin(ang) * r;
            var x2 = Math.Cos(ang) * (r + len);
            var y2 = Math.Sin(ang) * (r + len);
            output.Add(new HudUnit
            {
                Id = "engine.bankScale.tick." + (a + 90),
                Source = Id,
                Role = HudUnitRole.Decoration,
                Primitive = HudUnitPrimitive.Line,
                Placement = Place(CenterOffsetXDeg + x1, centerY + y1),
                Color = Fade(Color, AttAlpha * (major ? 1.0 : 0.65)),
                Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
                {
                    ["dxDeg"] = HudValue.FromNumber(x2 - x1),
                    ["dyDeg"] = HudValue.FromNumber(y2 - y1),
                },
            });
            if (major && a != 0)
            {
                var tr = r + len + 1.2;
                output.Add(new HudUnit
                {
                    Id = "engine.bankScale.label." + (a + 90),
                    Source = Id,
                    Role = HudUnitRole.Readout,
                    Primitive = HudUnitPrimitive.Text,
                    Text = Math.Abs(a).ToString(),
                    Placement = Place(CenterOffsetXDeg + Math.Cos(ang) * tr,
                        centerY + Math.Sin(ang) * tr),
                    Color = Fade(Color, AttAlpha * 0.8),
                    Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["fontScale"] = HudValue.FromNumber(unitFontScale * LabelFontScale),
                    },
                });
            }
        }

        var pa = (-90 + Math.Clamp(BankDeg, -60, 60)) * Math.PI / 180.0;
        var tipR = r - 1.6;
        var baseR = r - 3.9;
        var hw = 0.9;
        if (ShowPointer)
        {
        var tx = Math.Cos(pa) * tipR;
        var ty = Math.Sin(pa) * tipR;
        var bx = Math.Cos(pa) * baseR;
        var by = Math.Sin(pa) * baseR;
        var px = -Math.Sin(pa) * hw;
        var py = Math.Cos(pa) * hw;
        output.Add(new HudUnit
        {
            Id = "engine.bankScale.pointer",
            Source = Id,
            Role = HudUnitRole.Marker,
            Primitive = HudUnitPrimitive.Polyline,
            Placement = Place(CenterOffsetXDeg, centerY),
            Color = Fade(WarnColor, AttAlpha),
            Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["points"] = HudValue.FromText(
                    $"{tx:0.###},{ty:0.###};{bx + px:0.###},{by + py:0.###};" +
                    $"{bx - px:0.###},{by - py:0.###};{tx:0.###},{ty:0.###}"),
            },
        });
        }
        if (!ShowReadout) return;
        var midR = (tipR + baseR) / 2.0 + 0.25;
        output.Add(new HudUnit
        {
            Id = "engine.bankScale.value",
            Source = Id,
            Role = HudUnitRole.Readout,
            Primitive = HudUnitPrimitive.Text,
            Text = Math.Round(Math.Abs(BankDeg)).ToString("0"),
            Placement = Place(CenterOffsetXDeg + Math.Cos(pa) * midR,
                centerY + Math.Sin(pa) * midR),
            Color = Fade(WarnColor, AttAlpha),
            Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["fontScale"] = HudValue.FromNumber(unitFontScale * 0.78),
            },
        });
        var signR = midR - 0.95;
        output.Add(new HudUnit
        {
            Id = "engine.bankScale.sign",
            Source = Id,
            Role = HudUnitRole.Readout,
            Primitive = HudUnitPrimitive.Text,
            Text = BankDeg >= 0 ? "+" : "-",
            Placement = Place(CenterOffsetXDeg + Math.Cos(pa) * signR,
                centerY + Math.Sin(pa) * signR),
            Color = Fade(WarnColor, AttAlpha),
            Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["fontScale"] = HudValue.FromNumber(unitFontScale * 1.05),
            },
        });
    }

    /// <summary>Target-layout linear roll scale: fixed 15/5 ticks on a horizontal bar.</summary>
    private void CollectLinearTarget(HudFeatureContext context, ICollection<HudUnit> output)
    {
        var px = context.PxPerDeg;
        var line = Math.Max(1.0, TargetLineWidth);
        var span = Math.Max(1.0, TickSpanDeg);
        var every = Math.Max(0.1, TickEveryDeg);
        var labelEvery = Math.Max(every, LabelEveryDeg);
        var rotation = RotateWithBank ? BankDeg : 0.0;
        var presentationFont = PresentationFontSize > 0 ? PresentationFontSize : 0.55 * px;
        var labelFontScale = 0.55 * px * LabelFontScale / Math.Max(1.0, presentationFont);
        for (var a = -span; a <= span + 1e-9; a += every)
        {
            var x = CenterOffsetXDeg + (a - rotation) * HorizontalScale;
            var labeled = Math.Abs(a / labelEvery - Math.Round(a / labelEvery)) < 0.01;
            var major = Math.Abs(a) < 0.001 || labeled;
            var len = (major ? 1.15 : 0.70) * px * TickLenScale;
            output.Add(new HudUnit
            {
                Id = "engine.bankScale.tick." + a.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture),
                Source = Id,
                Role = HudUnitRole.Decoration,
                Primitive = HudUnitPrimitive.Line,
                Placement = Place(x, CenterOffsetYDeg - len * 0.5 / px),
                Color = Fade(Color, AttAlpha * (major ? 1.0 : 0.65)),
                Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
                {
                    ["dxDeg"] = HudValue.FromNumber(0),
                    ["dyDeg"] = HudValue.FromNumber(len / px),
                    ["lineWidth"] = HudValue.FromNumber(line),
                },
            });
            if (labeled && Math.Abs(a) > 0.001)
            {
                output.Add(new HudUnit
                {
                    Id = "engine.bankScale.label." + a.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture),
                    Source = Id,
                    Role = HudUnitRole.Readout,
                    Primitive = HudUnitPrimitive.Text,
                    Text = Math.Abs(a).ToString("0", System.Globalization.CultureInfo.InvariantCulture),
                    Placement = Place(x, CenterOffsetYDeg),
                    Color = Fade(Color, AttAlpha * 0.8),
                    Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["align"] = HudValue.FromText("center"),
                        ["fontScale"] = HudValue.FromNumber(labelFontScale),
                    },
                });
            }
        }
    }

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
