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
    public double TickSpanDeg { get; set; } = 60;
    public HudColor Color { get; set; } = new(255, 255, 255);
    public HudColor WarnColor { get; set; } = new(255, 190, 60);

    public string Id => "bankScale";

    public void Collect(HudFeatureContext context, ICollection<HudUnit> output)
    {
        if (AttAlpha <= 0.05) return;
        var r = RadiusDeg;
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
                Placement = Place(CenterOffsetXDeg + x1, CenterOffsetYDeg + y1),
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
                        CenterOffsetYDeg + Math.Sin(ang) * tr),
                    Color = Fade(Color, AttAlpha * 0.8),
                });
            }
        }

        var pa = (-90 + Math.Clamp(BankDeg, -60, 60)) * Math.PI / 180.0;
        var tipR = r - 1.6;
        var baseR = r - 3.9;
        var hw = 0.9;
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
            Placement = Place(CenterOffsetXDeg, CenterOffsetYDeg),
            Color = Fade(WarnColor, AttAlpha),
            Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["points"] = HudValue.FromText(
                    $"{tx:0.###},{ty:0.###};{bx + px:0.###},{by + py:0.###};" +
                    $"{bx - px:0.###},{by - py:0.###};{tx:0.###},{ty:0.###}"),
            },
        });
        var midR = (tipR + baseR) / 2.0 + 0.25;
        output.Add(new HudUnit
        {
            Id = "engine.bankScale.value",
            Source = Id,
            Role = HudUnitRole.Readout,
            Primitive = HudUnitPrimitive.Text,
            Text = Math.Round(Math.Abs(BankDeg)).ToString("0"),
            Placement = Place(CenterOffsetXDeg + Math.Cos(pa) * midR,
                CenterOffsetYDeg + Math.Sin(pa) * midR),
            Color = Fade(WarnColor, AttAlpha),
            Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["fontScale"] = HudValue.FromNumber(0.78),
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
                CenterOffsetYDeg + Math.Sin(pa) * signR),
            Color = Fade(WarnColor, AttAlpha),
            Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["fontScale"] = HudValue.FromNumber(1.05),
            },
        });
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
