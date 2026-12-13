// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;

namespace WtHud;

/// <summary>
/// Second built-in readout migration: the G/AoA/FUEL/ALT data block becomes HudUnits.
/// The old dataBlock renderer remains the default until parity is reached.
/// </summary>
internal sealed class EngineDataBlockFeature : IHudFeature
{
    public string Id => "dataBlock";

    public void Collect(HudFeatureContext context, ICollection<HudUnit> output)
    {
        var s = context.Snapshot;
        Add(output, 0, "engine.dataBlock.g", "G", s.NyG.ToString("0.0"));
        Add(output, 1, "engine.dataBlock.aoa", "AOA", s.AoaDeg.ToString("0.0"));
        Add(output, 2, "engine.dataBlock.fuel", "FUEL", s.FuelKg > 0 ? s.FuelKg.ToString("0") : "--");
        Add(output, 3, "engine.dataBlock.alt", "ALT", s.AltM.ToString("0"));
    }

    private static void Add(ICollection<HudUnit> output, int row, string id, string label, string value)
    {
        output.Add(new HudUnit
        {
            Id = id,
            Source = "dataBlock",
            Role = HudUnitRole.Readout,
            Primitive = HudUnitPrimitive.Text,
            Text = label + "  " + value,
            Placement = new HudUnitPlacement
            {
                Anchor = HudAnchor.BottomLeft,
                OffsetXDeg = 8,
                OffsetYDeg = -10 - row * 1.2,
            },
        });
    }
}
