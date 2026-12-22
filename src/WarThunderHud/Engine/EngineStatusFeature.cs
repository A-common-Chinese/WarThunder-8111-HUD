// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;
using WtHud.UI;

namespace WtHud;

/// <summary>
/// Bottom status migration: gear/flaps/airbrake boxes, BINGO/AOA, terrain alert boxes,
/// notice line and config-debug lines. Geometry mirrors the legacy AddGearFlaps /
/// AddTerrainAlerts / AddNotice / AddConfigDebug layout.
/// </summary>
internal sealed class EngineStatusFeature : IHudFeature
{
    public bool GearTransitActive { get; set; }
    public string GearTransitText { get; set; } = "";
    public bool GearConfirmActive { get; set; }
    public string GearConfirmText { get; set; } = "";
    public bool GearDownSteady { get; set; }
    public bool FlapsTransitActive { get; set; }
    public string FlapsTransitText { get; set; } = "";
    public bool FlapsDeployed { get; set; }
    public string FlapsSteadyText { get; set; } = "";
    public bool AirbrakeTransitActive { get; set; }
    public string AirbrakeTransitText { get; set; } = "";
    public bool AirbrakeDeployed { get; set; }
    public string AirbrakeSteadyText { get; set; } = "";
    public bool DeceleronAirbrake { get; set; }
    public bool BingoFuelAlert { get; set; }
    public bool AoaWarnAlert { get; set; }
    public bool PullUpAlert { get; set; }
    public bool SinkRateAlert { get; set; }
    public bool ForceTransitVisible { get; set; }
    public string NoticeText { get; set; } = "";
    public long NoticeUntilTicks { get; set; }
    public bool NoticeWarn { get; set; }
    public bool ConfigDebug { get; set; }
    public string[] ConfigDebugLines { get; set; } = Array.Empty<string>();
    public double TransitScale { get; set; } = 1.0;
    public double TransitOffsetY { get; set; }
    public double Blend { get; set; }
    public double CenterOffsetXDeg { get; set; }
    public double CenterOffsetYDeg { get; set; }
    public long? NowTicks { get; set; }
    public HudColor Color { get; set; } = new(255, 255, 255);
    public HudColor WarnColor { get; set; } = new(255, 190, 60);
    public HudColor DangerColor { get; set; } = new(255, 60, 60);

    public string Id => "status";

    public void Collect(HudFeatureContext context, ICollection<HudUnit> output)
    {
        var px = context.PxPerDeg;
        _px = px;
        _output = output;
        var now = NowTicks ?? Environment.TickCount64;
        var line = Math.Max(1.0, 0.045 * px);
        var font = 0.72 * px * TransitScale;
        var phase260 = ForceTransitVisible || (now / 260) % 2 == 0;
        var phase250 = ForceTransitVisible || (now / 250) % 2 == 0;
        var phase220 = ForceTransitVisible || (now / 220) % 2 == 0;

        const double rowStep = 1.9;
        const double leftX = -7.2;
        const double rightX = -1.8;
        var baseY = 8.3 + 2.0 * Blend + TransitOffsetY;
        var gearY = baseY;
        var flapsY = baseY + rowStep;
        var brakeY = baseY + 2 * rowStep;

        if (GearTransitActive && !string.IsNullOrEmpty(GearTransitText))
        {
            if (phase260) Boxed("gear", leftX, gearY, 5.0, GearTransitText, font, WarnColor, line);
        }
        else if (GearConfirmActive && !string.IsNullOrEmpty(GearConfirmText))
        {
            Boxed("gear", leftX, gearY, 5.0, GearConfirmText, font, Fade(Color, 0.95), line);
        }
        else if (GearDownSteady)
        {
            Boxed("gear", leftX, gearY, 5.0, L10n.Get(LangScope.Alerts, "gear.down"), font,
                Fade(Color, 0.9), line);
        }

        if (FlapsTransitActive && !string.IsNullOrEmpty(FlapsTransitText))
        {
            if (phase260) Boxed("flaps", leftX, flapsY, 5.0, FlapsTransitText, font, WarnColor, line);
        }
        else if (FlapsDeployed)
        {
            Boxed("flaps", leftX, flapsY, 5.0,
                L10n.Get(LangScope.Alerts, "label.flaps") + " " + FlapsSteadyText,
                font, Fade(WarnColor, 0.85), line);
        }

        if (AirbrakeTransitActive && !string.IsNullOrEmpty(AirbrakeTransitText))
        {
            if (DeceleronAirbrake || phase260)
                Boxed("airbrake", leftX, brakeY, 5.0, AirbrakeTransitText, font, WarnColor, line);
        }
        else if (AirbrakeDeployed)
        {
            Boxed("airbrake", leftX, brakeY, 5.0, AirbrakeSteadyText, font,
                Fade(WarnColor, 0.85), line);
        }

        if (BingoFuelAlert && phase260)
        {
            var text = L10n.Get(LangScope.Alerts, "bingo");
            var width = BoxWidthDeg(text, font, px, 5.0);
            Boxed("bingo", rightX, gearY, width, text, font, WarnColor, line);
        }
        if (AoaWarnAlert && phase260)
        {
            var text = L10n.Get(LangScope.Alerts, "aoa");
            var width = BoxWidthDeg(text, font, px, 5.0);
            Boxed("aoa", rightX, flapsY, width, text, font, DangerColor, line);
        }

        if (PullUpAlert && phase250)
        {
            var text = L10n.Get(LangScope.Alerts, "pullup");
            var fontT = 0.72 * px;
            var width = PixelBoxWidthDeg(text, fontT, px);
            Boxed("pullup", -width / 2, 2.6, width, text, fontT, DangerColor,
                Math.Max(1.0, 0.05 * px));
        }
        if (SinkRateAlert && phase250)
        {
            var text = L10n.Get(LangScope.Alerts, "sinkrate");
            var fontT = 0.72 * px;
            var width = PixelBoxWidthDeg(text, fontT, px);
            Boxed("sinkrate", -width / 2, 4.8, width, text, fontT, WarnColor,
                Math.Max(1.0, 0.05 * px));
        }

        if (!string.IsNullOrEmpty(NoticeText) && now < NoticeUntilTicks)
        {
            var fontN = 0.72 * px * 0.92;
            var color = NoticeWarn ? WarnColor : Fade(Color, 0.95);
            var width = PixelBoxWidthDeg(NoticeText, fontN, px);
            Boxed("notice", -width / 2, 14.4 + 2.0 * Blend, width, NoticeText, fontN, color,
                Math.Max(1.0, 0.045 * px));
        }

        if (ConfigDebug && ConfigDebugLines.Length > 0)
        {
            var fontD = 0.55 * px * 0.9;
            var lineD = Math.Max(1.0, 0.035 * px);
            var y = 13.0;
            foreach (var text in ConfigDebugLines)
            {
                Boxed("config." + y.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture),
                    9.0, y, 11.0, text, fontD, Color, lineD);
                y += 1.25;
            }
        }
    }

    private void Boxed(string id, double leftX, double y, double widthDeg, string text,
                       double fontPx, HudColor color, double lineWidth)
    {
        var px = _px;
        var cx = CenterOffsetXDeg + leftX + widthDeg * 0.5;
        var cy = CenterOffsetYDeg + y;
        var heightDeg = fontPx * 1.45 / Math.Max(1.0, px);
        _output!.Add(new HudUnit
        {
            Id = "engine.status." + id + ".box",
            Source = Id,
            Role = HudUnitRole.Status,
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
        _output.Add(new HudUnit
        {
            Id = "engine.status." + id + ".text",
            Source = Id,
            Role = HudUnitRole.Status,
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
                // Presentation text base is theme.FontSize * DPI scale; legacy classic layout1 used
                // 0.72 * pxPerDeg as its base.  fontPx already carries that 0.72 factor, so divide
                // by px (not 0.72*px) to keep PULL UP / SINK RATE / status boxes at the old size.
                ["fontScale"] = HudValue.FromNumber(fontPx / Math.Max(0.001, px)),
            },
        });
    }

    private double _px;
    private ICollection<HudUnit>? _output;

    private static double TextWidthEm(string text)
    {
        double w = 0;
        foreach (var ch in text) w += ch < 0x80 ? 0.62 : 1.0;
        return w;
    }

    private static double PixelBoxWidthDeg(string text, double fontSize, double pxDeg)
    {
        var widthPx = Math.Max(fontSize * 2.0, TextWidthEm(text) * fontSize + fontSize * 0.35);
        return widthPx / Math.Max(1.0, pxDeg);
    }

    private static double BoxWidthDeg(string text, double fontSize, double pxDeg, double minimum)
    {
        var em = Math.Max(1.8, TextWidthEm(text));
        var widthPx = em * fontSize + fontSize * 1.1;
        return Math.Max(minimum, widthPx / Math.Max(1.0, pxDeg));
    }

    private static HudColor Fade(HudColor c, double a) =>
        new(c.R, c.G, c.B, (byte)Math.Clamp((int)(c.A * Math.Clamp(a, 0, 1)), 0, 255));
}
