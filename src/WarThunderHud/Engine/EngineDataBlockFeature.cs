// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;
using WtHud.UI;

namespace WtHud;

/// <summary>
/// Data-block migration. Emits label/value text units with the legacy G/AOA/FUEL/ALT/GRID
/// layout, colors and row spacing.
/// </summary>
internal sealed class EngineDataBlockFeature : IHudFeature
{
    public double NyG { get; set; }
    public double AoaDeg { get; set; }
    public double AltM { get; set; }
    public double EnduranceSeconds { get; set; } = -1;
    public string GridText { get; set; } = "";
    public LengthUnit LengthUnit { get; set; } = LengthUnit.Metric;
    public double DataBlockScale { get; set; } = 1.0;
    public double DataBlockOffsetY { get; set; }
    public double Blend { get; set; }
    public double CenterOffsetXDeg { get; set; }
    public double CenterOffsetYDeg { get; set; }
    public HudColor Color { get; set; } = new(255, 255, 255);
    public HudColor WarnColor { get; set; } = new(255, 190, 60);
    public HudColor DangerColor { get; set; } = new(255, 60, 60);

    public string Id => "dataBlock";

    public void Collect(HudFeatureContext context, ICollection<HudUnit> output)
    {
        var px = context.PxPerDeg;
        var font = 0.72 * px * DataBlockScale;
        var rowDeg = font * 1.45 / Math.Max(1.0, px);
        var y = 7.8 + 2.0 * Blend + DataBlockOffsetY;
        var col = Color;

        var g = NyG;
        var gColor = g >= 12.0 ? DangerColor
            : g >= 9.0 ? WarnColor
            : g <= -4.0 ? DangerColor
            : g <= -2.0 ? WarnColor
            : col;
        Row(output, "g", "G", g.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture),
            gColor, ref y, rowDeg, font);
        Row(output, "aoa", L10n.Get(LangScope.Alerts, "aoa"),
            AoaDeg.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture),
            col, ref y, rowDeg, font);
        if (EnduranceSeconds >= 0)
        {
            var secs = (int)EnduranceSeconds;
            var endText = $"{secs / 60}:{secs % 60:00}";
            var endColor = EnduranceSeconds < 120 ? DangerColor
                : EnduranceSeconds < 300 ? WarnColor : col;
            Row(output, "fuel", L10n.Get(LangScope.Alerts, "label.fuel"), endText, endColor, ref y, rowDeg, font);
        }
        else
        {
            Row(output, "fuel", L10n.Get(LangScope.Alerts, "label.fuel"), "--:--", col, ref y, rowDeg, font);
        }
        Row(output, "alt", L10n.Get(LangScope.Alerts, "label.alt"),
            Units.LengthText(AltM, LengthUnit), col, ref y, rowDeg, font);
        if (!string.IsNullOrEmpty(GridText))
            Row(output, "grid", L10n.Get(LangScope.Alerts, "label.grid"), GridText, col, ref y, rowDeg, font);
    }

    private void Row(ICollection<HudUnit> output, string id, string label, string value, HudColor color,
                     ref double y, double rowDeg, double font)
    {
        const double x = -12.0;
        output.Add(new HudUnit
        {
            Id = "engine.dataBlock." + id + ".label",
            Source = Id,
            Role = HudUnitRole.Readout,
            Primitive = HudUnitPrimitive.Text,
            Text = label,
            Placement = Place(x - 1.2, y),
            Color = Fade(color, 0.6),
            Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["align"] = HudValue.FromText("left"),
                // theme base * DPI, with the old classic 0.72 factor (matches legacy 0.72*px font).
                ["fontScale"] = HudValue.FromNumber(0.72 * DataBlockScale),
            },
        });
        output.Add(new HudUnit
        {
            Id = "engine.dataBlock." + id + ".value",
            Source = Id,
            Role = HudUnitRole.Readout,
            Primitive = HudUnitPrimitive.Text,
            Text = value,
            Placement = Place(x + 4.2, y),
            Color = color,
            Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["align"] = HudValue.FromText("right"),
                ["fontScale"] = HudValue.FromNumber(0.72 * DataBlockScale),
            },
        });
        y += rowDeg;
    }

    private HudUnitPlacement Place(double x, double y) => new()
    {
        Anchor = HudAnchor.Center,
        OffsetXDeg = CenterOffsetXDeg + x,
        OffsetYDeg = CenterOffsetYDeg + y,
    };

    private static HudColor Fade(HudColor color, double alpha) =>
        new(color.R, color.G, color.B,
            (byte)Math.Clamp((int)(color.A * Math.Clamp(alpha, 0, 1)), 0, 255));
}
