// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;

namespace WtHud;

/// <summary>
/// Legacy formation marker geometry: on-tape triangles, off-tape edge arrows, range labels,
/// lane assignment and above-tape placement. Mirrors AddFormationAssist.
/// </summary>
internal sealed class LegacyFormationFeature : IHudFeature
{
    private const int MarkCap = 4;
    private const int MaxLanes = 4;
    private const double HalfSpanDeg = 6.0;
    private const double LaneStepDeg = 2.6;
    private const double RangeTextDeg = 2.4;
    private const double TapeRatio = 0.24;

    public IReadOnlyList<FriendlyContact> Contacts { get; set; } = Array.Empty<FriendlyContact>();
    public LengthUnit LengthUnit { get; set; } = LengthUnit.Metric;
    public double CenterOffsetXDeg { get; set; }
    public double CenterOffsetYDeg { get; set; }
    public double HeadingOffsetDeg { get; set; } = 12.5;
    public double FormationOffsetY { get; set; }
    public double FormationScale { get; set; } = 1.0;
    public HudColor FriendlyColor { get; set; } = new(140, 200, 255);

    public string Id => "formation";

    public void Collect(HudFeatureContext context, ICollection<HudUnit> output)
    {
        if (Contacts.Count == 0) return;
        var px = context.PxPerDeg;
        _px = px;
        var line = Math.Max(1.0, 0.05 * px);
        var fontSmall = 0.55 * px * FormationScale;
        var y = FormationOffsetY - HeadingOffsetDeg;
        var tapeY = context.HeightPx / 2.0 + (CenterOffsetYDeg + y) * px;

        var n = Math.Min(Contacts.Count, MarkCap);
        var marks = new Mark[n];
        for (var i = 0; i < n; i++)
        {
            var f = Contacts[i];
            var bearing = Normalize(f.RelBearingDeg);
            var rawX = bearing * TapeRatio;
            var onTape = Math.Abs(rawX) <= HalfSpanDeg;
            var dir = bearing > 0 ? 1.0 : -1.0;
            var x = onTape ? rawX : dir * HalfSpanDeg;
            var text = Units.DistanceLong(f.RangeM, LengthUnit);
            var textWidthPx = TextWidthEm(text) * fontSmall;
            double centerX, halfWidthPx;
            if (onTape)
            {
                centerX = x;
                halfWidthPx = Math.Max(1.1 * px, textWidthPx) / 2.0 / px;
            }
            else
            {
                var innerOffsetPx = 0.75 * px + textWidthPx;
                centerX = x - dir * innerOffsetPx / 2.0 / px;
                halfWidthPx = innerOffsetPx / 2.0 / px;
            }
            marks[i] = new Mark(bearing, x, centerX, halfWidthPx, onTape, text, i);
        }
        Array.Sort(marks, (a, b) =>
        {
            var c = a.CenterX.CompareTo(b.CenterX);
            if (c != 0) return c;
            var d = a.RelBearingDeg.CompareTo(b.RelBearingDeg);
            return d != 0 ? d : a.SourceIndex.CompareTo(b.SourceIndex);
        });
        var centers = new double[n];
        var halfWidths = new double[n];
        for (var i = 0; i < n; i++)
        {
            centers[i] = marks[i].CenterX;
            halfWidths[i] = marks[i].HalfWidthPx;
        }
        var maxLanes = Math.Min(MaxLanes, MaxLanesFittingAboveTape(tapeY, px, fontSmall));
        var lanes = AssignLanes(centers, halfWidths, maxLanes);

        for (var i = 0; i < n; i++)
        {
            var lane = lanes[i];
            if (lane < 0) continue;
            var m = marks[i];
            var laneY = y - lane * LaneStepDeg;
            var textY = laneY - RangeTextDeg;
            if (m.OnTape)
            {
                output.Add(Polyline("formation.marker." + i, m.X, laneY,
                    new[] { "0,-1.0", "-0.55,-1.65", "0.55,-1.65", "0,-1.0" }, line, FriendlyColor));
                output.Add(Text("formation.marker." + i + ".range", m.X, textY,
                    m.RangeText, fontSmall, "center", FriendlyColor));
            }
            else
            {
                var dir = m.RelBearingDeg > 0 ? 1.0 : -1.0;
                var ex = m.X;
                output.Add(Polyline("formation.marker." + i, ex, laneY,
                    new[]
                    {
                        $"{(-dir * 0.5).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)},-1.6",
                        "0,-1.05",
                        $"{(-dir * 0.5).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)},-0.5",
                    }, line, FriendlyColor));
                output.Add(Text("formation.marker." + i + ".range",
                    ex - dir * 0.75, textY, m.RangeText, fontSmall,
                    dir > 0 ? "right" : "left", FriendlyColor));
            }
        }
    }

    private HudUnit Polyline(string id, double x, double y, string[] points, double lineWidth, HudColor color)
    {
        return new HudUnit
        {
            Id = id,
            Source = Id,
            Role = HudUnitRole.Marker,
            Primitive = HudUnitPrimitive.Polyline,
            Placement = Place(x, y),
            Color = color,
            Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["points"] = HudValue.FromText(string.Join(";", points)),
                ["lineWidth"] = HudValue.FromNumber(lineWidth),
            },
        };
    }

    private HudUnit Text(string id, double x, double y, string text, double fontPx, string align, HudColor color) => new()
    {
        Id = id,
        Source = Id,
        Role = HudUnitRole.Readout,
        Primitive = HudUnitPrimitive.Text,
        Text = text,
        Placement = Place(x, y),
        Color = color,
        Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
        {
            ["align"] = HudValue.FromText(align),
            ["fontScale"] = HudValue.FromNumber(fontPx / Math.Max(0.001, 0.72 * _px)),
        },
    };

    private HudUnitPlacement Place(double x, double y) => new()
    {
        Anchor = HudAnchor.Center,
        OffsetXDeg = CenterOffsetXDeg + x,
        OffsetYDeg = CenterOffsetYDeg + y,
    };

    private double _px;

    private static double Normalize(double d)
    {
        while (d > 180) d -= 360;
        while (d < -180) d += 360;
        return d;
    }

    private static int[] AssignLanes(IReadOnlyList<double> centerX, IReadOnlyList<double> halfWidth, int maxLanes)
    {
        var n = centerX.Count;
        var lanes = new int[n];
        if (n == 0) return lanes;
        if (maxLanes <= 0 || halfWidth.Count != n)
        {
            for (var i = 0; i < n; i++) lanes[i] = -1;
            return lanes;
        }
        var right = new double[maxLanes];
        var used = new bool[maxLanes];
        for (var i = 0; i < n; i++)
        {
            var left = centerX[i] - halfWidth[i];
            var lane = -1;
            for (var k = 0; k < maxLanes; k++)
            {
                if (used[k] && left < right[k]) continue;
                lane = k;
                used[k] = true;
                right[k] = centerX[i] + halfWidth[i];
                break;
            }
            lanes[i] = lane;
        }
        return lanes;
    }

    private static int MaxLanesFittingAboveTape(double tapeY, double px, double fontSmall)
    {
        var textHalfPx = 0.5 * fontSmall + 1.0;
        var topMarginPx = Math.Max(1.5, 0.15 * px);
        var baseTextTopPx = tapeY - RangeTextDeg * px - textHalfPx;
        if (baseTextTopPx < topMarginPx) return 1;
        var lanes = 1 + (int)((baseTextTopPx - topMarginPx) / (LaneStepDeg * px));
        return Math.Clamp(lanes, 1, MaxLanes);
    }

    private static double TextWidthEm(string text)
    {
        double w = 0;
        foreach (var ch in text) w += ch < 0x80 ? 0.62 : 1.0;
        return w;
    }

    private readonly record struct Mark(double RelBearingDeg, double X, double CenterX,
        double HalfWidthPx, bool OnTape, string RangeText, int SourceIndex);
}
