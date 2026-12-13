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
    public HudUnitRole Role { get; init; } = HudUnitRole.Decoration;
    public HudUnitPrimitive Primitive { get; init; } = HudUnitPrimitive.Text;
    public HudUnitPlacement Placement { get; init; } = new();
    public string Text { get; init; } = "";
    public string StyleId { get; init; } = "";
    public string AnimationId { get; init; } = "";
    public bool Visible { get; init; } = true;
    public HudColor? Color { get; init; }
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
    Tape,
    Gauge,
    Group,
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
