// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;

namespace WtHud;

/// <summary>
/// Heading tape migration: emits a wrapping horizontal tape unit. The old heading renderer
/// stays the default until the engine path reaches visual parity.
/// </summary>
internal sealed class EngineHeadingFeature : IHudFeature
{
    public double HeadingDeg { get; set; }
    public bool ShowHeading { get; set; } = true;

    public string Id => "heading";

    public void Collect(HudFeatureContext context, ICollection<HudUnit> output)
    {
        if (!ShowHeading) return;
        var heading = ((HeadingDeg % 360) + 360) % 360;
        output.Add(new HudUnit
        {
            Id = "engine.headingTape",
            Source = Id,
            Role = HudUnitRole.Readout,
            Primitive = HudUnitPrimitive.Tape,
            Placement = new HudUnitPlacement
            {
                Anchor = HudAnchor.TopCenter,
                OffsetYDeg = 8,
                WidthDeg = 18,
            },
            Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["value"] = HudValue.FromNumber(heading),
                ["min"] = HudValue.FromNumber(0),
                ["max"] = HudValue.FromNumber(360),
                ["wrap"] = HudValue.FromNumber(360),
                ["tickStep"] = HudValue.FromNumber(5),
                ["halfTickCount"] = HudValue.FromNumber(6),
                ["majorEvery"] = HudValue.FromNumber(2),
                ["orientation"] = HudValue.FromText("horizontal"),
                ["showValueBox"] = HudValue.FromBool(true),
                ["valueText"] = HudValue.FromText(heading.ToString("0", CultureInfo.InvariantCulture)),
            },
        });
    }
}
