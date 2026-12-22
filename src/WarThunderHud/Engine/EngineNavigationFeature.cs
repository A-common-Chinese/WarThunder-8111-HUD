// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;
using WtHud.UI;

namespace WtHud;

/// <summary>
/// Navigation readouts migrated to HudUnits. Enemy airfield text remains on the built-in
/// hardcoded path; this feature only keeps the row offset it causes.
/// </summary>
internal sealed class EngineNavigationFeature : IHudFeature
{
    public string FriendlyText { get; set; } = "";
    public string EnemyText { get; set; } = "";
    public string Unit1Text { get; set; } = "";
    public string Unit2Text { get; set; } = "";
    public bool EnemyLinePresent { get; set; }
    public bool EnemyAirfieldAlert { get; set; }
    public bool EdgeWarning { get; set; }
    public string EdgeArrow { get; set; } = "";
    public bool ForceTransitVisible { get; set; }
    public long? NowTicks { get; set; }
    public double CenterOffsetXDeg { get; set; }
    public double CenterOffsetYDeg { get; set; }
    public double NavScale { get; set; } = 1.0;
    public double NavOffsetY { get; set; }
    public double Blend { get; set; }
    public HudColor Color { get; set; } = new(255, 255, 255);
    public HudColor WarnColor { get; set; } = new(255, 190, 60);
    public HudColor DangerColor { get; set; } = new(255, 60, 60);

    public string Id => "navigation";

    public void Collect(HudFeatureContext context, ICollection<HudUnit> output)
    {
        var px = context.PxPerDeg;
        var now = NowTicks ?? Environment.TickCount64;
        var x = 7.8;
        var y = 10.4 + 2.0 * Blend + NavOffsetY;

        if (!string.IsNullOrEmpty(FriendlyText))
        {
            output.Add(Text("engine.nav.friendly", x, y, FriendlyText,
                FontScale(0.55 * px * NavScale, px), Fade(Color, 0.85), "left", "navFriendly"));
            y += 1.55;
        }
        // Enemy airfield readout (layout1 navEnemy): the old engine migration only reserved a row
        // for it (EnemyLinePresent) and never emitted its text, so it vanished in layout1/1.0.
        // Match the classic AddNavEnemy: amber left-aligned text, or a blinking amber box when
        // EnemyAirfieldAlert is active; the row is always reserved so nav units keep their slot.
        if (!string.IsNullOrEmpty(EnemyText))
        {
            bool visible = !EnemyAirfieldAlert || (now / 300) % 2 == 0;
            if (visible)
            {
                if (EnemyAirfieldAlert)
                {
                    var enemyFont = 0.55 * px * NavScale * 0.95;
                    var enemyLine = Math.Max(1.0, 0.045 * px);
                    var enemyEm = Math.Max(1.8, TextWidthEm(EnemyText));
                    var enemyWidthPx = Math.Max(enemyFont * 2.0, enemyEm * enemyFont + enemyFont * 0.35);
                    var enemyWidthDeg = enemyWidthPx / Math.Max(1.0, px);
                    var enemyHeightDeg = enemyFont * 1.45 / Math.Max(1.0, px);
                    var amber = Fade(WarnColor, 1.0);
                    var cyDeg = CenterOffsetYDeg + y;
                    output.Add(new HudUnit
                    {
                        Id = "engine.nav.enemy.box",
                        Source = "navEnemy",
                        Role = HudUnitRole.Alert,
                        Primitive = HudUnitPrimitive.Box,
                        Placement = new HudUnitPlacement
                        {
                            Anchor = HudAnchor.Center,
                            OffsetXDeg = CenterOffsetXDeg + x + enemyWidthDeg / 2.0,
                            OffsetYDeg = cyDeg,
                            WidthDeg = enemyWidthDeg, HeightDeg = enemyHeightDeg,
                        },
                        Color = amber,
                        Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
                        {
                            ["lineWidth"] = HudValue.FromNumber(enemyLine),
                        },
                    });
                    output.Add(Text("engine.nav.enemy.text", x + enemyWidthDeg / 2.0, y, EnemyText,
                        FontScale(enemyFont, px), amber, "center", "navEnemy"));
                }
                else
                {
                    output.Add(Text("engine.nav.enemy.text", x, y, EnemyText,
                        FontScale(0.55 * px * NavScale, px), Fade(WarnColor, 0.9), "left", "navEnemy"));
                }
            }
            y += 1.55;
        }
        else if (EnemyLinePresent) y += 1.55;

        foreach (var unit in new[] { Unit1Text, Unit2Text })
        {
            if (string.IsNullOrEmpty(unit)) continue;
            output.Add(Text("engine.nav.unit." + output.Count, x, y, unit,
                FontScale(0.55 * px * NavScale * 0.92, px), Fade(Color, 0.80), "left", "navUnits"));
            y += 1.45;
        }

        if (!EdgeWarning || !(ForceTransitVisible || (now / 320) % 2 == 0)) return;
        var edgeFont = 0.72 * px * NavScale;
        var text = L10n.Get(LangScope.Alerts, "return") + " " + EdgeArrow;
        var em = Math.Max(1.8, TextWidthEm(text));
        var widthPx = Math.Max(edgeFont * 2.0, em * edgeFont + edgeFont * 0.35);
        var widthDeg = widthPx / Math.Max(1.0, px);
        var left = -widthDeg / 2.0;
        var cy = 6.5;
        var line = Math.Max(1.0, 0.045 * px);
        var heightDeg = edgeFont * 1.45 / Math.Max(1.0, px);
        output.Add(new HudUnit
        {
            Id = "engine.nav.edge.box",
            Source = "edgeReturn",
            Role = HudUnitRole.Alert,
            Primitive = HudUnitPrimitive.Box,
            Placement = new HudUnitPlacement
            {
                Anchor = HudAnchor.Center,
                OffsetXDeg = CenterOffsetXDeg + left + widthDeg / 2.0,
                OffsetYDeg = CenterOffsetYDeg + cy,
                WidthDeg = widthDeg, HeightDeg = heightDeg,
            },
            Color = DangerColor,
            Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["lineWidth"] = HudValue.FromNumber(line),
            },
        });
        output.Add(Text("engine.nav.edge.text", 0, cy, text,
            FontScale(edgeFont, px), DangerColor, "center", "edgeReturn"));
    }

    private HudUnit Text(string id, double x, double y, string text, double fontScale, HudColor color,
                         string align = "left", string moduleId = "navigation") => new()
    {
        Id = id,
        Source = moduleId,
        Role = HudUnitRole.Readout,
        Primitive = HudUnitPrimitive.Text,
        Text = text,
        Placement = new HudUnitPlacement
        {
            Anchor = HudAnchor.Center,
            OffsetXDeg = CenterOffsetXDeg + x,
            OffsetYDeg = CenterOffsetYDeg + y,
        },
        Color = color,
        Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
        {
            // Must honor the requested alignment: the RETURN edge warning is centred on the
            // boresight (was hard-coded left, so its text started at the centre and sat ~half
            // a label too far right while the box was centred).
            ["align"] = HudValue.FromText(align),
            ["fontScale"] = HudValue.FromNumber(fontScale),
        },
    };

    // Presentation text base is theme.FontSize * DPI; fontPx is the intended legacy-classic pixel
    // size (0.55*px / 0.72*px etc.), so divide by px — not 0.72*px — to avoid a 1/0.72 blow-up.
    private static double FontScale(double fontPx, double px) => fontPx / Math.Max(0.001, px);

    private static double TextWidthEm(string text)
    {
        double w = 0;
        foreach (var ch in text) w += ch < 0x80 ? 0.62 : 1.0;
        return w;
    }

    private static HudColor Fade(HudColor color, double alpha) =>
        new(color.R, color.G, color.B,
            (byte)Math.Clamp((int)(color.A * Math.Clamp(alpha, 0, 1)), 0, 255));
}
