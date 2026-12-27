// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Customization;
using WtHud.Engine;

namespace WtHud;

/// <summary>FPM migration: circle and three reference lines as HudUnits.</summary>
internal sealed class EngineFpmFeature : IHudFeature
{
    public double AoaDeg { get; set; }
    public double AosDeg { get; set; }
    public double AosSign { get; set; } = 1;
    public double TrimDeg { get; set; }
    public double CenterOffsetXDeg { get; set; }
    public double CenterOffsetYDeg { get; set; }
    public bool ShowFpm { get; set; } = true;

    public string Id => "fpm";

    public void Collect(HudFeatureContext context, ICollection<HudUnit> output)
    {
        if (!ShowFpm) return;
        var fx = AosDeg * AosSign + CenterOffsetXDeg;
        var fy = AoaDeg + TrimDeg + CenterOffsetYDeg;
        const double r = 0.7;
        output.Add(Unit("engine.fpm.circle", fx, fy, HudUnitPrimitive.Circle,
            new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["radiusDeg"] = HudValue.FromNumber(r),
            }));
        output.Add(Line("engine.fpm.left", fx - r * 2.4, fy, r * 1.2, 0));
        output.Add(Line("engine.fpm.right", fx + r * 1.2, fy, r * 1.2, 0));
        output.Add(Line("engine.fpm.top", fx, fy - r, 0, -r * 0.8));
    }

    private HudUnit Line(string id, double x, double y, double dx, double dy) =>
        Unit(id, x, y, HudUnitPrimitive.Line,
            new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["dxDeg"] = HudValue.FromNumber(dx),
                ["dyDeg"] = HudValue.FromNumber(dy),
            });

    private HudUnit Unit(string id, double x, double y, HudUnitPrimitive primitive,
                         Dictionary<string, HudValue> data) => new()
    {
        Id = id,
        Source = Id,
        Role = HudUnitRole.Marker,
        Primitive = primitive,
        Placement = new HudUnitPlacement
        {
            Anchor = HudAnchor.Center,
            OffsetXDeg = x,
            OffsetYDeg = y,
        },
        Data = data,
    };
}
