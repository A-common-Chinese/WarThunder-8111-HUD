// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;
using WtHud.UI;

namespace WtHud;

/// <summary>
/// Wingman formation guidance migrated to HudUnits: turn direction, range -> target range,
/// throttle action, lead-rate/over-G lines, lead target bank, notice and guide circle.
/// Lead-role status rows and turn-assist band remain on the legacy guidance path.
/// </summary>
internal sealed class LegacyFormationGuidanceFeature : IHudFeature
{
    public FormationLead? Guide { get; set; }
    public double AoaDeg { get; set; }
    public double FpmTrimDeg { get; set; }
    public double? LeadTargetBankDeg { get; set; }
    public string FormationNotice { get; set; } = "";
    public string FormationHint { get; set; } = "";
    public string FormationLinkText { get; set; } = "";
    public bool FormationLinkOk { get; set; }
    public double CenterOffsetXDeg { get; set; }
    public double CenterOffsetYDeg { get; set; }
    public LengthUnit LengthUnit { get; set; } = LengthUnit.Metric;
    public HudColor Color { get; set; } = new(255, 255, 255);
    public HudColor WarnColor { get; set; } = new(255, 190, 60);
    public HudColor FriendlyColor { get; set; } = new(140, 200, 255);

    public string Id => "bottomAlerts";

    public void Collect(HudFeatureContext context, ICollection<HudUnit> output)
    {
        if (Guide is not { } g) return;
        var px = context.PxPerDeg;
        _px = px;
        var font = 0.72 * px;
        var fontSmall = 0.55 * px;
        var col = Color;

        if (Math.Abs(g.TurnDeg) >= 0.6)
        {
            var ox = Math.Clamp(g.TurnDeg, -60.0, 60.0);
            var oy = Math.Clamp(AoaDeg + FpmTrimDeg, -4.0, 6.0);
            output.Add(new HudUnit
            {
                Id = "formation.guide.circle",
                Source = Id,
                Role = HudUnitRole.Guidance,
                Primitive = HudUnitPrimitive.Circle,
                Placement = Place(ox, oy, 0.55),
                Color = col,
                Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
                {
                    ["radiusDeg"] = HudValue.FromNumber(0.55),
                    ["lineWidth"] = HudValue.FromNumber(1.8),
                },
            });
        }

        if (!string.IsNullOrEmpty(FormationNotice))
            Text(output, "notice", 0, 2.85, FormationNotice, fontSmall * 1.35, col, "center");

        if (g.OverG)
        {
            Text(output, "turnG", 0, 3.45,
                string.Format(L10n.Get(LangScope.Alerts, "guide.turnGWarn"), g.TurnG),
                fontSmall * 1.25, WarnColor, "center");
        }
        else if (Math.Abs(g.LeadRateDeg) >= 1.5)
        {
            var rate = (int)Math.Round(Math.Abs(g.LeadRateDeg));
            var tpl = L10n.Get(LangScope.Alerts, g.LeadRateDeg > 0 ? "guide.leadTurnR" : "guide.leadTurnL");
            Text(output, "leadRate", 0, 3.45, string.Format(tpl, rate), fontSmall * 1.1,
                Fade(col, g.LeadFromLink ? 0.85 : 0.55), "center");
        }

        if (LeadTargetBankDeg is double leadBank)
        {
            var bankDir = leadBank >= 0 ? "R" : "L";
            Text(output, "leadBank", 0, -7.6,
                string.Format(L10n.Get(LangScope.Alerts, "guide.leadBank"), bankDir,
                    Math.Abs(leadBank).ToString("0", CultureInfo.InvariantCulture)),
                fontSmall, WarnColor, "center");
        }

        var turn = g.TurnDeg;
        while (turn > 180) turn -= 360;
        while (turn < -180) turn += 360;
        var deg = (int)Math.Round(Math.Abs(turn));
        string dir;
        if (deg <= 3) dir = L10n.Get(LangScope.Alerts, "guide.aligned");
        else
        {
            var tpl = L10n.Get(LangScope.Alerts, turn > 0 ? "guide.right" : "guide.left");
            dir = string.Format(tpl, deg);
        }
        Text(output, "dir", 0, 7.2, dir, font * 1.55, col, "center");

        if (!string.IsNullOrEmpty(FormationHint))
            Text(output, "hint", 0, 7.6, FormationHint, font * 1.15, WarnColor, "center");
        else if (!string.IsNullOrEmpty(FormationLinkText))
            Text(output, "link", 0, 4.9, FormationLinkText, font * 0.95,
                FormationLinkOk ? col : WarnColor, "center");

        var gap = 0.55;
        Text(output, "range", -gap, 10.4, Units.DistanceShort(g.RangeM, LengthUnit),
            fontSmall * 1.25, Fade(col, 0.85), "right");
        Text(output, "targetRange", gap, 10.4,
            "\u2192 " + Units.DistancePlain(g.TargetRangeM, LengthUnit),
            fontSmall * 1.25, Fade(col, 0.6), "left");

        if (g.Action != FormationAction.None)
        {
            var hold = g.Action == FormationAction.Hold;
            var act = L10n.Get(LangScope.Alerts, hold ? "guide.hold"
                : g.Action == FormationAction.Accelerate ? "guide.accel" : "guide.decel");
            Text(output, "action", 0, 9.6, act, fontSmall * 1.15, hold ? col : WarnColor, "center");
        }
    }

    private void Text(ICollection<HudUnit> output, string id, double x, double y, string text,
                      double fontPx, HudColor color, string align)
    {
        output.Add(new HudUnit
        {
            Id = "formation.guide." + id,
            Source = Id,
            Role = HudUnitRole.Guidance,
            Primitive = HudUnitPrimitive.Text,
            Text = text,
            Placement = Place(x, y),
            Color = color,
            Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["align"] = HudValue.FromText(align),
                ["fontScale"] = HudValue.FromNumber(fontPx / Math.Max(0.001, 0.72 * _px)),
            },
        });
    }

    private HudUnitPlacement Place(double x, double y, double widthDeg = 0) => new()
    {
        Anchor = HudAnchor.Center,
        OffsetXDeg = CenterOffsetXDeg + x,
        OffsetYDeg = CenterOffsetYDeg + y,
        WidthDeg = widthDeg,
        HeightDeg = widthDeg,
    };

    private double _px;

    private static HudColor Fade(HudColor color, double alpha) =>
        new(color.R, color.G, color.B,
            (byte)Math.Clamp((int)(color.A * Math.Clamp(alpha, 0, 1)), 0, 255));
}
