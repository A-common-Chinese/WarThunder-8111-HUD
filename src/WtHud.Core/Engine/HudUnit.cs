// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Customization;
using WtHud.Hud;
using WtHud.Telemetry;

namespace WtHud.Engine;

/// <summary>
/// Semantic display unit produced by a feature system. It carries data, not pixels:
/// placement/style/animation are resolved by the presentation layer.
/// </summary>
public sealed class HudUnit
{
    public required string Id { get; init; }
    public required string Source { get; init; }
    public HudUnitRole Role { get; set; } = HudUnitRole.Decoration;
    public HudUnitPrimitive Primitive { get; set; } = HudUnitPrimitive.Text;
    public HudUnitPlacement Placement { get; set; } = new();
    public string Text { get; set; } = "";
    public string StyleId { get; set; } = "";
    public string AnimationId { get; set; } = "";
    /// <summary>v1.0.3 unified inline animation clip (own clip or inherited module clip). Wins over AnimationId/legacy data.</summary>
    public HudAnimationSpec? Animation { get; set; }
    /// <summary>Stable playback-state key: module default units share one key; own element/unit clips get their own.</summary>
    public string AnimationKey { get; set; } = "";
    public bool Visible { get; set; } = true;
    public HudColor? Color { get; set; }
    public Dictionary<string, HudValue> Data { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public List<HudUnit> Children { get; init; } = new();

    public HudUnit WithData(string key, HudValue value)
    {
        Data[key] = value;
        return this;
    }
}

public enum HudUnitRole
{
    Decoration,
    Marker,
    Guidance,
    Readout,
    Status,
    Alert,
}

public enum HudUnitPrimitive
{
    Text,
    Line,
    Polyline,
    Box,
    Bracket,
    Marker,
    Circle,
    /// <summary>Free arc: radiusDeg + startAngle + sweepAngle (degrees; 0 = right, 90 = down).</summary>
    Arc,
    /// <summary>Curved tape: arc + radial ticks + labels + current value box/caret (see HudArcTapeSpec).</summary>
    ArcTape,
    /// <summary>Upright pseudo-3D ring tape (vertical ring, horizontal normal, depth→X deflection).</summary>
    RingTape,
    Tape,
    Gauge,
    Group,
    /// <summary>Flat arrow (cursor-dart shape) lying on a tilted 3D plane at the unit origin;
    /// direction/tilt/distance are in data; projected with HUD FOV perspective.</summary>
    PlaneArrow,
    /// <summary>Hollow threshold bar: filled from min→value; optional zones, threshold lines,
    /// ticks, value marker and readout (vertical or horizontal).</summary>
    Bar,
    /// <summary>Thick arc band with progress fill, threshold zones/marks and value marker.</summary>
    ArcBand,
    /// <summary>X or plus marker with optional centre gap and ring (warning X / reticle).</summary>
    Cross,
}

/// <summary>Placement is screen-space for now; layout groups can adapt it later.</summary>
public sealed class HudUnitPlacement
{
    public HudAnchor Anchor { get; init; } = HudAnchor.Center;
    public double OffsetXDeg { get; init; }
    public double OffsetYDeg { get; init; }
    public double Scale { get; init; } = 1.0;
    public double WidthDeg { get; init; }
    public double HeightDeg { get; init; }

    /// <summary>Aim-mode overlay. Units default to their normal placement.</summary>
    public bool VisibleInAim { get; init; } = true;
    public double AimOffsetXDeg { get; init; }
    public double AimOffsetYDeg { get; init; }
    public double AimScale { get; init; } = 1.0;
}

public sealed class HudFeatureContext
{
    public required TelemetrySnapshot Snapshot { get; init; }
    public required HudConfig Config { get; init; }
    public HudEvalContext? Eval { get; init; }
    public double WidthPx { get; init; }
    public double HeightPx { get; init; }
    public double PxPerDeg { get; init; } = 1.0;
    public bool AimMode { get; init; }
}

public interface IHudFeature
{
    string Id { get; }
    void Collect(HudFeatureContext context, ICollection<HudUnit> output);
}

public sealed class HudFeatureRegistry
{
    private readonly Dictionary<string, IHudFeature> _features = new(StringComparer.Ordinal);

    public IReadOnlyCollection<IHudFeature> Features => _features.Values;

    public HudFeatureRegistry Register(IHudFeature feature)
    {
        _features[feature.Id] = feature;
        return this;
    }

    public bool TryGet(string id, out IHudFeature feature) => _features.TryGetValue(id, out feature!);

    public void CollectAll(HudFeatureContext context, ICollection<HudUnit> output)
    {
        foreach (var feature in _features.Values) feature.Collect(context, output);
    }
}
