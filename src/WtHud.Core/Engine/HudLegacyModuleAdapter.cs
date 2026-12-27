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
            Text = module.Slots.Values
                       .Select(slot => slot.Text?.Literal)
                       .FirstOrDefault(text => !string.IsNullOrWhiteSpace(text))
                   ?? module.Id,
            StyleId = module.Style is null ? "" : "legacy-style",
            AnimationId = module.Animation is null ? "" : "legacy-animation",
        };
        unit.Data["moduleId"] = HudValue.FromText(module.Id);
        unit.Data["kind"] = HudValue.FromText(module.Kind.ToString());
        unit.Data["group"] = HudValue.FromText(module.Group);
        unit.Data["space"] = HudValue.FromText(module.Space.ToString());
        unit.Data["order"] = HudValue.FromNumber(module.Order);
        unit.Data["enabled"] = HudValue.FromBool(module.Enabled);
        unit.Data["scale"] = HudValue.FromNumber(module.Scale);
        unit.Data["offsetX"] = HudValue.FromNumber(module.Offset.X);
        unit.Data["offsetY"] = HudValue.FromNumber(module.Offset.Y);
        if (module.Anchor is { } moduleAnchor)
            unit.Data["anchor"] = HudValue.FromText(moduleAnchor.ToString());
        if (module.Style is not null)
        {
            unit.Data["style"] = HudValue.FromText("legacy-style");
            if (module.Style.FontSize is { } fontSize)
                unit.Data["style.fontSize"] = HudValue.FromNumber(fontSize);
            if (!string.IsNullOrWhiteSpace(module.Style.FontFamily))
                unit.Data["style.fontFamily"] = HudValue.FromText(module.Style.FontFamily);
            if (!string.IsNullOrWhiteSpace(module.Style.Color))
                unit.Data["style.color"] = HudValue.FromText(module.Style.Color);
        }
        if (module.Animation is { } animation)
        {
            unit.Data["animation.mode"] = HudValue.FromText(animation.Mode);
            unit.Data["animation.speed"] = HudValue.FromNumber(animation.Speed);
            unit.Data["animation.min"] = HudValue.FromNumber(animation.Min);
            unit.Data["animation.max"] = HudValue.FromNumber(animation.Max);
            if (!string.IsNullOrWhiteSpace(animation.Condition))
                unit.Data["animation.condition"] = HudValue.FromText(animation.Condition);
            unit.Data["animation.keyframes"] = HudValue.FromNumber(animation.Keyframes.Count);
        }
        foreach (var slotPair in module.Slots)
        {
            var slotId = slotPair.Key;
            var slot = slotPair.Value;
            var prefix = "slot." + slotId + ".";
            unit.Data[prefix + "type"] = HudValue.FromText(slot.Type.ToString());
            if (!string.IsNullOrWhiteSpace(slot.Expression))
                unit.Data[prefix + "expression"] = HudValue.FromText(slot.Expression);
            if (!string.IsNullOrWhiteSpace(slot.Text?.Literal))
                unit.Data[prefix + "text"] = HudValue.FromText(slot.Text.Literal);
            if (!string.IsNullOrWhiteSpace(slot.Text?.Expression))
                unit.Data[prefix + "textExpression"] = HudValue.FromText(slot.Text.Expression);
            if (!string.IsNullOrWhiteSpace(slot.Text?.L10nKey))
                unit.Data[prefix + "l10nKey"] = HudValue.FromText(slot.Text.L10nKey);
            if (slot.Visibility is { } visibility && !string.IsNullOrWhiteSpace(visibility.Expression))
                unit.Data[prefix + "visibility"] = HudValue.FromText(visibility.Expression);
            unit.Data[prefix + "offsetX"] = HudValue.FromNumber(slot.Offset.X);
            unit.Data[prefix + "offsetY"] = HudValue.FromNumber(slot.Offset.Y);
            unit.Data[prefix + "scale"] = HudValue.FromNumber(slot.Scale);
        }
        if (module.Slots.TryGetValue("value", out var value))
        {
            if (!string.IsNullOrWhiteSpace(value.Text?.Literal))
                ((HudUnit)unit).Data["literal"] = HudValue.FromText(value.Text.Literal);
            if (!string.IsNullOrWhiteSpace(value.Text?.Expression))
                unit.Data["expression"] = HudValue.FromText(value.Text.Expression);
        }

        foreach (var element in module.Elements.Values)
        {
            if (!string.IsNullOrWhiteSpace(element.Text?.Expression))
                unit.Data["element." + element.Id + ".textExpression"] = HudValue.FromText(element.Text.Expression);
            if (element.Parameters.Count > 0)
            {
                foreach (var parameter in element.Parameters)
                    unit.Data["element." + element.Id + ".param." + parameter.Key] = HudValue.FromNumber(parameter.Value);
            }
            unit.Children.Add(new HudUnit
            {
                Id = module.Id + "." + element.Id,
                Source = "legacy.element",
                Role = HudUnitRole.Decoration,
                Primitive = PrimitiveOfElement(element),
                Placement = unit.Placement,
                Visible = true,
                Text = element.Text?.Literal ?? "",
                Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
                {
                    ["element.offsetX"] = HudValue.FromNumber(element.Offset.X),
                    ["element.offsetY"] = HudValue.FromNumber(element.Offset.Y),
                    ["element.scale"] = HudValue.FromNumber(element.Scale),
                },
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

    /// <summary>
    /// Write the editable subset of an adapted base unit back to its legacy layout module.
    /// "HUD 单元 → 编辑选中…" edits a HudUnit; for units that already exist in the layout only
    /// offset / scale / enabled / main colour have a direct legacy-module equivalent. The 1.0
    /// renderer derives placement.Offset/Scale and the module style colour from these fields,
    /// so applying them here makes a base-unit edit visible to preview/save instead of
    /// silently landing in an editor-only draft.
    /// </summary>
    public static void ApplyBaseUnitEdits(HudModuleDef module, double offsetX, double offsetY,
        double scale, bool enabled, string? color)
    {
        module.Offset = new HudOffset(offsetX, offsetY);
        module.Scale = scale;
        module.Enabled = enabled;
        module.Style ??= new HudStyleOverride();
        module.Style.Color = string.IsNullOrWhiteSpace(color) ? null : color.Trim();
    }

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
            "ringTape" => HudUnitPrimitive.RingTape,
            "planeArrow" => HudUnitPrimitive.PlaneArrow,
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
            "ringTape" => HudUnitPrimitive.RingTape,
            "polyline" => HudUnitPrimitive.Polyline,
            "planeArrow" => HudUnitPrimitive.PlaneArrow,
            _ => HudUnitPrimitive.Text,
        };
    }

    private static HudUnitPlacement? KnownPlacement(HudModuleDef module)
    {
        HudUnitPlacement? placement = module.Id switch
        {
            "speedTape" => new HudUnitPlacement
            {
                Anchor = HudAnchor.MiddleLeft, OffsetXDeg = -12, OffsetYDeg = 0,
                HeightDeg = 12.4,
            },
            "altTape" => new HudUnitPlacement
            {
                Anchor = HudAnchor.MiddleRight, OffsetXDeg = 12, OffsetYDeg = 0,
                HeightDeg = 12.4,
            },
            "heading" or "bankScale" => new HudUnitPlacement
            {
                Anchor = HudAnchor.TopCenter, OffsetXDeg = 0, OffsetYDeg = 8,
            },
            "speedAlerts" => new HudUnitPlacement
            {
                Anchor = HudAnchor.Center, OffsetXDeg = 0, OffsetYDeg = -3,
            },
            "bottomAlerts" => new HudUnitPlacement
            {
                Anchor = HudAnchor.BottomCenter, OffsetXDeg = 0, OffsetYDeg = -6,
            },
            "edgeReturn" => new HudUnitPlacement
            {
                Anchor = HudAnchor.BottomCenter, OffsetXDeg = 0, OffsetYDeg = -8,
            },
            "dataBlock" => new HudUnitPlacement
            {
                Anchor = HudAnchor.BottomLeft, OffsetXDeg = 8, OffsetYDeg = -10,
            },
            "navFriendly" or "navEnemy" or "navUnits" => new HudUnitPlacement
            {
                Anchor = HudAnchor.BottomRight, OffsetXDeg = -8,
                OffsetYDeg = module.Id == "navFriendly" ? -8 : module.Id == "navEnemy" ? -10 : -12,
            },
            "pitchLadder" or "horizon" or "noseRef" or "fpm" => new HudUnitPlacement
            {
                Anchor = HudAnchor.Center, OffsetXDeg = 0,
                OffsetYDeg = module.Id == "fpm" ? -2 : 0,
            },
            _ => null,
        };
        if (placement is null) return null;
        placement = new HudUnitPlacement
        {
            Anchor = placement.Anchor,
            OffsetXDeg = placement.OffsetXDeg + module.Offset.X,
            OffsetYDeg = placement.OffsetYDeg + module.Offset.Y,
            Scale = placement.Scale * module.Scale,
            WidthDeg = placement.WidthDeg,
            HeightDeg = placement.HeightDeg,
        };
        return placement;
    }

    private static HudUnitPlacement PlacementOf(HudModuleDef module)
    {
        if (KnownPlacement(module) is { } known)
            return known;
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
