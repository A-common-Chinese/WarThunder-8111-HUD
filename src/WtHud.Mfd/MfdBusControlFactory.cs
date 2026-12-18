// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3.0 or later.

using WtHud.Bus;
using WtHud.Engine;
using WtHud.Hud;

namespace WtHud.UI.Mfd;

/// <summary>Builds MFD rows bound to hud-bus controls. The page only references a control id;
/// the bus owns its value/default/parent; any HUD layout reading the same variable reacts.</summary>
internal static class MfdBusControlFactory
{
    public static MfdItem? Create(HudPageItemRecord row, string dataDirectory)
    {
        var id = row.ControlId;
        if (string.IsNullOrWhiteSpace(id)) return null;
        var bus = HudControlBus.LoadOrCreate(dataDirectory);
        if (!bus.Controls.TryGetValue(id, out var def)) return null;
        var labelKey = string.IsNullOrWhiteSpace(row.LabelKey) ? id : row.LabelKey;
        var labelText = !string.IsNullOrWhiteSpace(row.LabelText) ? row.LabelText
            : !string.IsNullOrWhiteSpace(def.Remark) ? def.Remark
            : HudControlBus.RemarkFor(id, dataDirectory);
        // child rows stay disabled while any ancestor switch is off; parent remains independent
        Func<HudConfig, bool>? enabled = _ =>
        {
            var b = HudControlBus.LoadOrCreate(dataDirectory);
            if (!b.Controls.TryGetValue(id, out var c)) return false;
            var p = c.Parent;
            return string.IsNullOrWhiteSpace(p) || HudControlBus.EffectiveBool(b, p);
        };
        string Reload()
        {
            bus = HudControlBus.LoadOrCreate(dataDirectory);
            return id;
        }
        switch ((def.Type ?? "toggle").ToLowerInvariant())
        {
            case "number":
                return new MfdItem
                {
                    LabelKey = labelKey, LabelText = labelText, Unit = row.Unit,
                    Kind = ItemKind.Number, Step = def.Step ?? (row.Step > 0 ? row.Step : 1),
                    Min = def.Min ?? row.Min, Max = def.Max ?? row.Max, EnabledWhen = enabled,
                    GetNumber = _ => { Reload(); var v = HudControlBus.GetValue(bus, id); return v is not null && v.GetValueKind() == System.Text.Json.JsonValueKind.Number ? v.GetValue<double>() : 0; },
                    SetNumber = (_, value) => { Reload(); HudControlBus.SetValue(bus, id, System.Text.Json.Nodes.JsonValue.Create(value)); HudControlBus.Save(bus, dataDirectory); },
                };
            case "text":
                return new MfdItem
                {
                    LabelKey = labelKey, LabelText = labelText, Unit = row.Unit, Kind = ItemKind.Text, EnabledWhen = enabled,
                    GetText = _ => { Reload(); var v = HudControlBus.GetValue(bus, id); return v is not null && v.GetValueKind() == System.Text.Json.JsonValueKind.String ? v.GetValue<string>() : ""; },
                    SetText2 = (_, value) => { Reload(); HudControlBus.SetValue(bus, id, System.Text.Json.Nodes.JsonValue.Create(value)); HudControlBus.Save(bus, dataDirectory); },
                };
            case "enum":
            {
                var choices = row.Choices ?? def.Choices ?? Array.Empty<string>();
                return new MfdItem
                {
                    LabelKey = labelKey, LabelText = labelText, Kind = ItemKind.Enum, Choices = choices, EnabledWhen = enabled,
                    GetChoice = _ =>
                    {
                        Reload(); var v = HudControlBus.GetValue(bus, id);
                        var cur = v is not null && v.GetValueKind() == System.Text.Json.JsonValueKind.String ? v.GetValue<string>() : "";
                        var i = Array.FindIndex(choices, c => string.Equals(c, cur, StringComparison.Ordinal));
                        return i < 0 ? 0 : i;
                    },
                    SetChoice = (_, index) =>
                    {
                        if (index < 0 || index >= choices.Length) return;
                        Reload(); HudControlBus.SetValue(bus, id, System.Text.Json.Nodes.JsonValue.Create(choices[index])); HudControlBus.Save(bus, dataDirectory);
                    },
                };
            }
            default:
                return new MfdItem
                {
                    LabelKey = labelKey, LabelText = labelText, Kind = ItemKind.Toggle, EnabledWhen = enabled,
                    GetBool = _ => { Reload(); return HudControlBus.GetLocalBool(bus, id); },
                    SetBool = (_, value) => { Reload(); HudControlBus.SetBool(bus, id, value); HudControlBus.Save(bus, dataDirectory); },
                    DisabledText = _ => "父级开关关闭",
                };
        }
    }
}
