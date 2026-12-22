// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;
using WtHud.UI;

namespace WtHud;

/// <summary>
/// Speed-alert migration: REDUCE SPEED and STALL boxes at the tape columns. The bottom
/// status boxes (gear/flaps/brake, BINGO/AOA, terrain, notice, config) live in
/// EngineStatusFeature.
/// </summary>
internal sealed class EngineAlertFeature : IHudFeature
{
    public bool Overspeed { get; set; }
    public int StallLevel { get; set; }
    public bool ForceTransitVisible { get; set; }
    public long? NowTicks { get; set; }
    public double CenterOffsetXDeg { get; set; }
    public double CenterOffsetYDeg { get; set; }
    public double TapeOffsetDeg { get; set; } = 12.0;
    public double AimTapeOffsetDeg { get; set; } = 19.0;
    /// <summary>0..1 aim-layout blend: STALL / REDUCE SPEED boxes follow the tapes outward.</summary>
    public double Blend { get; set; }
    public HudColor WarnColor { get; set; } = new(255, 190, 60);
    public HudColor DangerColor { get; set; } = new(255, 60, 60);

    public string Id => "alerts";

    public void Collect(HudFeatureContext context, ICollection<HudUnit> output)
    {
        var px = context.PxPerDeg;
        _px = px;
        var now = NowTicks ?? Environment.TickCount64;
        var line = Math.Max(1.0, 0.05 * px);
        var font = 0.72 * px;
        var phase250 = ForceTransitVisible || (now / 250) % 2 == 0;
        var phase220 = ForceTransitVisible || (now / 220) % 2 == 0;
        var tapeOffset = TapeOffsetDeg + (AimTapeOffsetDeg - TapeOffsetDeg) * Blend;

        if (Overspeed && phase250)
        {
            var text = L10n.Get(LangScope.Alerts, "reducespeed");
            var width = BoxWidthDeg(text, font * 0.92, px, 5.4);
            var left = -tapeOffset + 2.0;
            var right = tapeOffset - 2.0 - width;
            Boxed(output, "overspeed.left", left, 0.9, width, text, font * 0.92, DangerColor, line);
            Boxed(output, "overspeed.right", right, 0.9, width, text, font * 0.92, DangerColor, line);
        }

        if (StallLevel > 0 && phase220)
        {
            var reduceText = L10n.Get(LangScope.Alerts, "reducespeed");
            var stallText = L10n.Get(LangScope.Alerts, "stall");
            var reduceWidth = BoxWidthDeg(reduceText, font * 0.92, px, 5.4);
            var width = BoxWidthDeg(stallText, font * 0.92, px, reduceWidth);
            var color = StallLevel >= 2 ? DangerColor : WarnColor;
            var left = -tapeOffset + 2.0;
            var right = tapeOffset - 2.0 - width;
            Boxed(output, "stall.left", left, -1.5, width, stallText, font * 0.92, color, line);
            Boxed(output, "stall.right", right, -1.5, width, stallText, font * 0.92, color, line);
        }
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
            Id = "engine.alert." + id + ".box",
            Source = Id,
            Role = HudUnitRole.Alert,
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
            Id = "engine.alert." + id + ".text",
            Source = Id,
            Role = HudUnitRole.Alert,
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
                // theme base * DPI, with the legacy 0.72 factor already included in fontPx.
                ["fontScale"] = HudValue.FromNumber(fontPx / Math.Max(0.001, px)),
            },
        });
    }

    private double _px;

    private static double TextWidthEm(string text)
    {
        double w = 0;
        foreach (var ch in text) w += ch < 0x80 ? 0.62 : 1.0;
        return w;
    }

    private static double BoxWidthDeg(string text, double fontSize, double pxDeg, double minimum)
    {
        var em = Math.Max(1.8, TextWidthEm(text));
        var widthPx = em * fontSize + fontSize * 1.1;
        return Math.Max(minimum, widthPx / Math.Max(1.0, pxDeg));
    }
}
