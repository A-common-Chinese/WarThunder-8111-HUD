// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

namespace WtHud.Engine;

/// <summary>
/// User-defined feature made only of serialized HudUnits. It is intentionally static:
/// no code, no data source, no enemy coordinates. This is the first step toward
/// declarative user features.
/// </summary>
public sealed class StaticHudUnitFeature : IHudFeature
{
    public IReadOnlyList<HudUnit> Units { get; init; } = Array.Empty<HudUnit>();

    public string Id => "custom";

    public void Collect(HudFeatureContext context, ICollection<HudUnit> output)
    {
        foreach (var unit in Units) output.Add(unit);
    }
}
