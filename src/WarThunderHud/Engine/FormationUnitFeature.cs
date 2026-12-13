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
    private const double HeadingHalfSpanDeg = 6.0;

    public IReadOnlyList<FriendlyContact> Contacts { get; set; } = Array.Empty<FriendlyContact>();
    public bool IncludeGuidance { get; set; } = true;
    public string GuidanceText { get; set; } = "FORMATION";
    public string ReadoutMain { get; set; } = "";
    public string ReadoutSub { get; set; } = "";

    public string Id => "formation";

    public void Collect(HudFeatureContext context, ICollection<HudUnit> output)
    {
        var count = Math.Min(Contacts.Count, MarkCap);
        var lanes = AssignLanes(count);
        for (var i = 0; i < count; i++)
        {
            var contact = Contacts[i];
            var bearing = NormalizeBearing(contact.RelBearingDeg);
            // Heading tape is 12 deg wide in the default layout; the tape scale is
            // 0.24 px/deg relative to the centre. Markers outside the tape pin to its edge.
            var rawOffset = bearing * TapePxPerDegRatio;
            var onTape = Math.Abs(rawOffset) <= HeadingHalfSpanDeg;
            var offsetX = onTape ? rawOffset : Math.Sign(bearing) * HeadingHalfSpanDeg;
            var lane = lanes[i];
            var laneY = 12.0 - lane * 1.15;
            var marker = new HudUnit
            {
                Id = "formation.marker." + i,
                Source = Id,
                Role = HudUnitRole.Marker,
                Primitive = HudUnitPrimitive.Marker,
                Placement = new HudUnitPlacement
                {
                    Anchor = HudAnchor.TopCenter,
                    OffsetXDeg = offsetX,
                    OffsetYDeg = laneY,
                    WidthDeg = 1.2,
                    HeightDeg = 1.2,
                },
                Data = new Dictionary<string, Customization.HudValue>(StringComparer.OrdinalIgnoreCase)
                {
                    ["relBearingDeg"] = Customization.HudValue.FromNumber(bearing),
                    ["rangeM"] = Customization.HudValue.FromNumber(contact.RangeM),
                    ["icon"] = Customization.HudValue.FromText(contact.Icon ?? ""),
                    ["onTape"] = Customization.HudValue.FromBool(onTape),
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
                    OffsetXDeg = offsetX,
                    OffsetYDeg = laneY + 1.6,
                },
            });
            output.Add(marker);
        }

        if (IncludeGuidance && !string.IsNullOrWhiteSpace(GuidanceText))
        {
            output.Add(new HudUnit
            {
                Id = "formation.guidance",
                Source = Id,
                Role = HudUnitRole.Guidance,
                Primitive = HudUnitPrimitive.Text,
                Text = GuidanceText,
                Placement = new HudUnitPlacement
                {
                    Anchor = HudAnchor.Center,
                    OffsetYDeg = 9.0,
                },
            });
        }
        if (IncludeGuidance && !string.IsNullOrWhiteSpace(ReadoutMain))
        {
            output.Add(new HudUnit
            {
                Id = "formation.readout.main",
                Source = Id,
                Role = HudUnitRole.Readout,
                Primitive = HudUnitPrimitive.Text,
                Text = ReadoutMain,
                Placement = new HudUnitPlacement
                {
                    Anchor = HudAnchor.Center,
                    OffsetYDeg = 7.4,
                },
                Data = { ["fontScale"] = Customization.HudValue.FromNumber(1.45) },
            });
        }
        if (IncludeGuidance && !string.IsNullOrWhiteSpace(ReadoutSub))
        {
            output.Add(new HudUnit
            {
                Id = "formation.readout.sub",
                Source = Id,
                Role = HudUnitRole.Readout,
                Primitive = HudUnitPrimitive.Text,
                Text = ReadoutSub,
                Placement = new HudUnitPlacement
                {
                    Anchor = HudAnchor.Center,
                    OffsetYDeg = 8.7,
                },
                Data = { ["fontScale"] = Customization.HudValue.FromNumber(1.3) },
            });
        }
    }

    private int[] AssignLanes(int count)
    {
        var lanes = new int[count];
        var centers = new double[count];
        var used = new bool[MarkCap + 1];
        for (var i = 0; i < count; i++)
        {
            centers[i] = Math.Sign(Contacts[i].RelBearingDeg) * HeadingHalfSpanDeg;
            var offset = Math.Clamp(Contacts[i].RelBearingDeg * TapePxPerDegRatio,
                -HeadingHalfSpanDeg, HeadingHalfSpanDeg);
            centers[i] = offset;
        }
        // Four contacts wide enough to overlap share at most four lanes; this is a
        // presentation approximation, not the final golden-parity lane solver.
        for (var i = 0; i < count; i++)
        {
            Array.Clear(used);
            for (var j = 0; j < i; j++)
            {
                if (Math.Abs(centers[i] - centers[j]) < 2.4) used[lanes[j]] = true;
            }
            var lane = 0;
            while (lane < MarkCap && used[lane]) lane++;
            lanes[i] = Math.Min(lane, MarkCap - 1);
        }
        return lanes;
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
