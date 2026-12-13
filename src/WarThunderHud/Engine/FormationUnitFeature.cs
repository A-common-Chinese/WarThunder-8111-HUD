// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;

namespace WtHud;

/// <summary>
/// First feature migrated to the engine path: friendly formation markers.
/// It only emits semantic units; placement/style/animation belong to the presentation layer.
/// </summary>
internal sealed class FormationUnitFeature : IHudFeature
{
    private const double TapePxPerDegRatio = 0.24;
    private const int MarkCap = 4;

    public IReadOnlyList<FriendlyContact> Contacts { get; set; } = Array.Empty<FriendlyContact>();
    public bool IncludeGuidance { get; set; } = true;

    public string Id => "formation";

    public void Collect(HudFeatureContext context, ICollection<HudUnit> output)
    {
        var count = Math.Min(Contacts.Count, MarkCap);
        for (var i = 0; i < count; i++)
        {
            var contact = Contacts[i];
            var bearing = NormalizeBearing(contact.RelBearingDeg);
            var marker = new HudUnit
            {
                Id = "formation.marker." + i,
                Source = Id,
                Role = HudUnitRole.Marker,
                Primitive = HudUnitPrimitive.Marker,
                Placement = new HudUnitPlacement
                {
                    Anchor = HudAnchor.TopCenter,
                    OffsetXDeg = bearing * TapePxPerDegRatio,
                    OffsetYDeg = 12.0,
                    WidthDeg = 1.2,
                    HeightDeg = 1.2,
                },
                Data = new Dictionary<string, Customization.HudValue>(StringComparer.OrdinalIgnoreCase)
                {
                    ["relBearingDeg"] = Customization.HudValue.FromNumber(bearing),
                    ["rangeM"] = Customization.HudValue.FromNumber(contact.RangeM),
                    ["icon"] = Customization.HudValue.FromText(contact.Icon ?? ""),
                    ["onTape"] = Customization.HudValue.FromBool(Math.Abs(bearing) <= 60),
                    ["direction"] = Customization.HudValue.FromNumber(bearing >= 0 ? 1 : -1),
                },
            };
            marker.Children.Add(new HudUnit
            {
                Id = marker.Id + ".range",
                Source = Id,
                Role = HudUnitRole.Readout,
                Primitive = HudUnitPrimitive.Text,
                Text = FormatRange(contact.RangeM),
                Placement = new HudUnitPlacement
                {
                    Anchor = HudAnchor.TopCenter,
                    OffsetXDeg = bearing * TapePxPerDegRatio,
                    OffsetYDeg = 13.6,
                },
            });
            output.Add(marker);
        }

        if (IncludeGuidance)
        output.Add(new HudUnit
        {
            Id = "formation.guidance",
            Source = Id,
            Role = HudUnitRole.Guidance,
            Primitive = HudUnitPrimitive.Text,
            Text = context.Snapshot.Valid ? "FORMATION" : "",
            Placement = new HudUnitPlacement
            {
                Anchor = HudAnchor.Center,
                OffsetYDeg = 9.0,
            },
        });
    }

    private static double NormalizeBearing(double value)
    {
        while (value > 180) value -= 360;
        while (value < -180) value += 360;
        return value;
    }

    private static string FormatRange(double rangeM) =>
        rangeM >= 1000
            ? (rangeM / 1000.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "km"
            : Math.Round(rangeM).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "m";
}
