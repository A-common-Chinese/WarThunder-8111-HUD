// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Customization;

namespace WtHud.Engine;

/// <summary>
/// Compatibility bridge from the 0.7 layout module model to the engine unit model.
/// It does not render anything yet; it gives the editor and future migration a common
/// semantic tree without changing the old renderer.
/// </summary>
public static class HudLegacyModuleAdapter
{
    public static HudUnit Adapt(HudModuleDef module)
    {
        var unit = new HudUnit
        {
            Id = module.Id,
            Source = "legacy." + module.Kind,
            Role = RoleOf(module.Kind),
            Primitive = PrimitiveOf(module),
            Placement = PlacementOf(module),
            Visible = module.Enabled,
            StyleId = module.Style is null ? "" : "legacy-style",
            AnimationId = module.Animation is null ? "" : "legacy-animation",
        };
        unit.Data["moduleId"] = HudValue.FromText(module.Id);
        unit.Data["kind"] = HudValue.FromText(module.Kind.ToString());
        unit.Data["group"] = HudValue.FromText(module.Group);
        unit.Data["space"] = HudValue.FromText(module.Space.ToString());
        if (module.Slots.TryGetValue("value", out var value))
        {
            if (!string.IsNullOrWhiteSpace(value.Text?.Literal))
                ((HudUnit)unit).Data["literal"] = HudValue.FromText(value.Text.Literal);
            if (!string.IsNullOrWhiteSpace(value.Text?.Expression))
                unit.Data["expression"] = HudValue.FromText(value.Text.Expression);
        }

        foreach (var element in module.Elements.Values)
        {
            unit.Children.Add(new HudUnit
            {
                Id = module.Id + "." + element.Id,
                Source = "legacy.element",
                Role = HudUnitRole.Decoration,
                Primitive = PrimitiveOfElement(element),
                Placement = unit.Placement,
                Visible = true,
                Text = element.Text?.Literal ?? "",
            });
        }

        return unit;
    }

    public static IReadOnlyList<HudUnit> AdaptAll(HudLayoutFile layout) =>
        layout.Modules.Values
            .OrderBy(m => m.Order)
            .ThenBy(m => m.Id, StringComparer.Ordinal)
            .Select(Adapt)
            .ToList();

    private static HudUnitRole RoleOf(HudModuleKind kind) => kind switch
    {
        HudModuleKind.StatusAlert => HudUnitRole.Status,
        HudModuleKind.NavReadout => HudUnitRole.Readout,
        HudModuleKind.TextNotice => HudUnitRole.Guidance,
        HudModuleKind.PrimaryReadout or HudModuleKind.ScaleTape
            or HudModuleKind.DataTable => HudUnitRole.Readout,
        _ => HudUnitRole.Decoration,
    };

    private static HudUnitPrimitive PrimitiveOf(HudModuleDef module)
    {
        if (module.Kind == HudModuleKind.ScaleTape) return HudUnitPrimitive.Tape;
        if (module.Kind == HudModuleKind.AttitudeReference) return HudUnitPrimitive.Group;
        if (module.Kind != HudModuleKind.Custom) return HudUnitPrimitive.Text;

        var shape = module.Slots.TryGetValue("shape", out var slot)
            ? slot.Text?.Literal?.Trim().ToLowerInvariant()
            : null;
        return shape switch
        {
            "box" => HudUnitPrimitive.Box,
            "bracket" => HudUnitPrimitive.Bracket,
            "line" => HudUnitPrimitive.Line,
            "circle" => HudUnitPrimitive.Circle,
            "ring" => HudUnitPrimitive.Gauge,
            "polyline" => HudUnitPrimitive.Polyline,
            _ => HudUnitPrimitive.Text,
        };
    }

    private static HudUnitPrimitive PrimitiveOfElement(HudElementDef element)
    {
        var shape = element.Slots.TryGetValue("shape", out var slot)
            ? slot.Text?.Literal?.Trim().ToLowerInvariant()
            : null;
        return shape switch
        {
            "box" => HudUnitPrimitive.Box,
            "line" => HudUnitPrimitive.Line,
            "circle" => HudUnitPrimitive.Circle,
            "ring" => HudUnitPrimitive.Gauge,
            _ => HudUnitPrimitive.Text,
        };
    }

    private static HudUnitPlacement PlacementOf(HudModuleDef module)
    {
        var parts = module.Group.Split('.', StringSplitOptions.RemoveEmptyEntries);
        var vertical = parts.Length > 0 ? parts[0] : "middle";
        var horizontal = parts.Length > 1 ? parts[1] : "center";

        var anchor = (vertical, horizontal) switch
        {
            ("top", "left") => HudAnchor.TopLeft,
            ("top", "right") => HudAnchor.TopRight,
            ("top", _) => HudAnchor.TopCenter,
            ("bottom", "left") => HudAnchor.BottomLeft,
            ("bottom", "right") => HudAnchor.BottomRight,
            ("bottom", _) => HudAnchor.BottomCenter,
            ("middle", "left") => HudAnchor.MiddleLeft,
            ("middle", "right") => HudAnchor.MiddleRight,
            _ => HudAnchor.Center,
        };

        return new HudUnitPlacement
        {
            Anchor = string.Equals(module.Space, "screen", StringComparison.OrdinalIgnoreCase)
                ? (module.Anchor ?? anchor)
                : HudAnchor.Center,
            OffsetXDeg = module.Offset.X,
            OffsetYDeg = module.Offset.Y,
            Scale = module.Scale,
        };
    }
}
