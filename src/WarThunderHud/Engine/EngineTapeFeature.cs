// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;

namespace WtHud;

/// <summary>
/// First built-in tape migration: speed and altitude are emitted as HudUnits and drawn by
/// HudDraw.Tape. The old tape renderer stays the default until this path reaches visual parity.
/// </summary>
internal sealed class EngineTapeFeature : IHudFeature
{
    public bool ShowSpeed { get; set; } = true;
    public bool ShowAltitude { get; set; } = true;
    public bool UseTas { get; set; }
    public double? AltitudeM { get; set; }
    public bool AltitudeIsRadar { get; set; }

    public string Id => "tapes";

    public void Collect(HudFeatureContext context, ICollection<HudUnit> output)
    {
        if (ShowSpeed)
        {
            output.Add(new HudUnit
            {
                Id = "engine.speedTape",
                Source = Id,
                Role = HudUnitRole.Readout,
                Primitive = HudUnitPrimitive.Tape,
                Placement = new HudUnitPlacement
                {
                    Anchor = HudAnchor.Center,
                    OffsetXDeg = -12,
                    HeightDeg = 12.4,
                },
                Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
                {
                    ["value"] = HudValue.FromNumber(UseTas ? context.Snapshot.TasKmh : context.Snapshot.IasKmh),
                    ["min"] = HudValue.FromNumber(0),
                    ["max"] = HudValue.FromNumber(1500),
                    ["tickStep"] = HudValue.FromNumber(50),
                    ["halfTickCount"] = HudValue.FromNumber(4),
                    ["majorEvery"] = HudValue.FromNumber(2),
                    ["orientation"] = HudValue.FromText("vertical"),
                    ["showValueBox"] = HudValue.FromBool(true),
                    ["valueText"] = HudValue.FromText(Math.Round(context.Snapshot.IasKmh).ToString("0")),
                    ["valueBoxSide"] = HudValue.FromNumber(1),
                },
            });
        }

        if (ShowAltitude)
        {
            output.Add(new HudUnit
            {
                Id = "engine.altTape",
                Source = Id,
                Role = HudUnitRole.Readout,
                Primitive = HudUnitPrimitive.Tape,
                Placement = new HudUnitPlacement
                {
                    Anchor = HudAnchor.Center,
                    OffsetXDeg = 12,
                    HeightDeg = 12.4,
                },
                Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
                {
                    ["value"] = HudValue.FromNumber(AltitudeM ?? context.Snapshot.AltM),
                    ["altIsRadar"] = HudValue.FromBool(AltitudeIsRadar),
                    ["min"] = HudValue.FromNumber(0),
                    ["max"] = HudValue.FromNumber(20000),
                    ["tickStep"] = HudValue.FromNumber(100),
                    ["halfTickCount"] = HudValue.FromNumber(4),
                    ["majorEvery"] = HudValue.FromNumber(2),
                    ["orientation"] = HudValue.FromText("vertical"),
                    ["showValueBox"] = HudValue.FromBool(true),
                    ["valueText"] = HudValue.FromText(Math.Round(context.Snapshot.AltM).ToString("0")),
                    ["valueBoxSide"] = HudValue.FromNumber(-1),
                },
            });
        }
    }
}
