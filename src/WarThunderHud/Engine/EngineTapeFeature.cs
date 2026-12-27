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
    public SpeedUnit DisplaySpeedUnit { get; set; } = SpeedUnit.Kmh;
    public LengthUnit DisplayLengthUnit { get; set; } = LengthUnit.Metric;
    public HudColor RadarColor { get; set; } = new(255, 190, 60);
    public HudColor DangerColor { get; set; } = new(255, 60, 60);
    public double SpeedTrendMs2 { get; set; }
    public double VerticalSpeedMs { get; set; }

    public string Id => "tapes";

    public void Collect(HudFeatureContext context, ICollection<HudUnit> output)
    {
        if (ShowSpeed)
        {
            var speedFactor = Units.KmhPerSpeedUnit(DisplaySpeedUnit);
            var speedValue = (UseTas ? context.Snapshot.TasKmh : context.Snapshot.IasKmh) / speedFactor;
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
                    ["value"] = HudValue.FromNumber(speedValue),
                    ["min"] = HudValue.FromNumber(0),
                    ["max"] = HudValue.FromNumber(1500 / speedFactor),
                    ["tickStep"] = HudValue.FromNumber(Units.SpeedTickStep(DisplaySpeedUnit)),
                    ["halfTickCount"] = HudValue.FromNumber(4),
                    ["majorEvery"] = HudValue.FromNumber(2),
                    ["orientation"] = HudValue.FromText("vertical"),
                    ["showValueBox"] = HudValue.FromBool(true),
                    ["valueText"] = HudValue.FromText(Math.Round(speedValue).ToString("0")),
                    ["valueBoxSide"] = HudValue.FromNumber(1),
                    ["trendValue"] = HudValue.FromNumber(SpeedTrendMs2),
                    ["trendPxPerUnit"] = HudValue.FromNumber(0.5),
                    ["trendMaxPx"] = HudValue.FromNumber(80),
                },
            });
        }

        if (ShowAltitude)
        {
            var altitudeFactor = Units.MetresPerLengthUnit(DisplayLengthUnit);
            var altitudeM = AltitudeM ?? context.Snapshot.AltM;
            var altitudeValue = altitudeM / altitudeFactor;
            HudColor? altitudeColor = AltitudeIsRadar
                ? (altitudeM < 10 ? DangerColor : altitudeM < 50 ? RadarColor : null)
                : null;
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
                Color = altitudeColor,
                Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
                {
                    ["value"] = HudValue.FromNumber(altitudeValue),
                    ["altIsRadar"] = HudValue.FromBool(AltitudeIsRadar),
                    ["min"] = HudValue.FromNumber(0),
                    ["max"] = HudValue.FromNumber(20000 / altitudeFactor),
                    ["tickStep"] = HudValue.FromNumber(Units.AltTickStep(DisplayLengthUnit)),
                    ["halfTickCount"] = HudValue.FromNumber(4),
                    ["majorEvery"] = HudValue.FromNumber(2),
                    ["orientation"] = HudValue.FromText("vertical"),
                    ["showValueBox"] = HudValue.FromBool(true),
                    ["valueText"] = HudValue.FromText(Math.Round(altitudeValue).ToString("0")),
                    ["valueBoxSide"] = HudValue.FromNumber(-1),
                    ["trendValue"] = HudValue.FromNumber(VerticalSpeedMs),
                    ["trendPxPerUnit"] = HudValue.FromNumber(0.05),
                    ["trendMaxPx"] = HudValue.FromNumber(80),
                },
            });
        }
    }
}
