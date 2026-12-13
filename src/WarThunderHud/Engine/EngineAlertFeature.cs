// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;

namespace WtHud;

/// <summary>First alert migration: core warnings/status as semantic text units.</summary>
internal sealed class EngineAlertFeature : IHudFeature
{
    public bool Overspeed { get; set; }
    public bool Stall { get; set; }
    public bool PullUp { get; set; }
    public bool SinkRate { get; set; }
    public bool BingoFuel { get; set; }
    public bool AoaWarn { get; set; }
    public bool GearTransit { get; set; }
    public string GearText { get; set; } = "";
    public bool FlapsTransit { get; set; }
    public string FlapsText { get; set; } = "";
    public bool AirbrakeTransit { get; set; }
    public string AirbrakeText { get; set; } = "";
    public string Notice { get; set; } = "";

    public HudColor WarnColor { get; set; } = new(255, 190, 60);
    public HudColor DangerColor { get; set; } = new(255, 60, 60);
    public HudColor NoticeColor { get; set; } = new(255, 190, 60);

    public string Id => "alerts";

    public void Collect(HudFeatureContext context, ICollection<HudUnit> output)
    {
        Add(output, "engine.alert.overspeed", "OVERSPEED", 3.6, DangerColor);
        Add(output, "engine.alert.stall", "STALL", 5.2, DangerColor);
        Add(output, "engine.alert.pullup", "PULL UP", 7.0, DangerColor);
        Add(output, "engine.alert.sink", "SINK RATE", 8.4, WarnColor);
        Add(output, "engine.alert.aoa", "AOA", 9.8, WarnColor);
        Add(output, "engine.alert.bingo", "BINGO", 11.2, WarnColor);
        if (GearTransit) Add(output, "engine.status.gear", GearText, -7.0, WarnColor);
        if (FlapsTransit) Add(output, "engine.status.flaps", FlapsText, -8.2, WarnColor);
        if (AirbrakeTransit) Add(output, "engine.status.airbrake", AirbrakeText, -9.4, WarnColor);
        if (!string.IsNullOrWhiteSpace(Notice))
            Add(output, "engine.status.notice", Notice, 13.0, NoticeColor);
    }

    private void Add(ICollection<HudUnit> output, string id, string text, double y, HudColor color)
    {
        if (!ShouldShow(id) || string.IsNullOrWhiteSpace(text)) return;
        output.Add(new HudUnit
        {
            Id = id,
            Source = Id,
            Role = HudUnitRole.Alert,
            Primitive = HudUnitPrimitive.Text,
            Text = text,
            Placement = new HudUnitPlacement
            {
                Anchor = HudAnchor.Center,
                OffsetYDeg = y,
            },
            Color = color,
            Data = new Dictionary<string, Customization.HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["fontScale"] = Customization.HudValue.FromNumber(1.0),
            },
        });
    }

    private bool ShouldShow(string id) => id switch
    {
        "engine.alert.overspeed" => Overspeed,
        "engine.alert.stall" => Stall,
        "engine.alert.pullup" => PullUp,
        "engine.alert.sink" => SinkRate,
        "engine.alert.bingo" => BingoFuel,
        "engine.alert.aoa" => AoaWarn,
        _ => true,
    };
}
