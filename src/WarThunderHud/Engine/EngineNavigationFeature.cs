// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;

namespace WtHud;

/// <summary>
/// Navigation readouts migrated to HudUnits. Enemy location/target display is intentionally
/// not part of this feature; only friendly/nav text and the edge-return arrow are exposed.
/// </summary>
internal sealed class EngineNavigationFeature : IHudFeature
{
    public string FriendlyText { get; set; } = "";
    public string Unit1Text { get; set; } = "";
    public string Unit2Text { get; set; } = "";
    public bool EdgeWarning { get; set; }
    public string EdgeArrow { get; set; } = "";

    public HudColor FriendlyColor { get; set; } = new(120, 200, 255);
    public HudColor EdgeColor { get; set; } = new(255, 190, 60);

    public string Id => "navigation";

    public void Collect(HudFeatureContext context, ICollection<HudUnit> output)
    {
        Add(output, "engine.nav.friendly", FriendlyText, -10, FriendlyColor);
        Add(output, "engine.nav.unit1", Unit1Text, -11.4, FriendlyColor);
        Add(output, "engine.nav.unit2", Unit2Text, -12.8, FriendlyColor);
        if (EdgeWarning && !string.IsNullOrWhiteSpace(EdgeArrow))
            Add(output, "engine.nav.edge", EdgeArrow, 0, EdgeColor);
    }

    private void Add(ICollection<HudUnit> output, string id, string text, double y, HudColor color)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        output.Add(new HudUnit
        {
            Id = id,
            Source = Id,
            Role = HudUnitRole.Readout,
            Primitive = HudUnitPrimitive.Text,
            Text = text,
            Placement = new HudUnitPlacement
            {
                Anchor = HudAnchor.MiddleRight,
                OffsetXDeg = -8,
                OffsetYDeg = y,
            },
            Color = color,
        });
    }
}
