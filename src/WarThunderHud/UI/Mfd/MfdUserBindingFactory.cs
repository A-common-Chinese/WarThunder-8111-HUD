// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using WtHud.Customization;
using WtHud.Engine;

namespace WtHud.UI.Mfd;

/// <summary>
/// Builds MfdItems for user-defined bindings/actions. They read and write hud-variables.json,
/// which custom HudUnit expressions can also read.
/// </summary>
internal static class MfdUserBindingFactory
{
    public static MfdItem CreateBinding(HudPageItemRecord row, HudUserBindingRecord binding,
                                       HudVariableStore store, string dataDirectory)
    {
        var labelKey = row.LabelKey;
        var labelText = row.LabelText ?? row.LabelKey;
        var unit = row.Unit;
        switch (binding.Kind)
        {
            case "Number":
                return new MfdItem
                {
                    LabelKey = labelKey, LabelText = labelText, Unit = unit,
                    Kind = ItemKind.Number,
                    Step = binding.Step, Min = binding.Min, Max = binding.Max,
                    GetNumber = _ => store.GetValue(binding.Variable).AsNumber(),
                    SetNumber = (_, value) =>
                    {
                        store.SetValue(binding.Variable, HudValue.FromNumber(value));
                        store.Save(dataDirectory);
                    },
                };
            case "Text":
                return new MfdItem
                {
                    LabelKey = labelKey, LabelText = labelText, Unit = unit,
                    Kind = ItemKind.Text,
                    GetText = _ => store.GetValue(binding.Variable).AsText(),
                    SetText2 = (_, value) =>
                    {
                        store.SetValue(binding.Variable, HudValue.FromText(value));
                        store.Save(dataDirectory);
                    },
                };
            case "Enum":
                var choices = binding.Choices ?? Array.Empty<string>();
                return new MfdItem
                {
                    LabelKey = labelKey, LabelText = labelText, Unit = unit,
                    Kind = ItemKind.Enum, Choices = choices,
                    GetChoice = _ =>
                    {
                        var current = store.GetValue(binding.Variable).AsText();
                        var index = Array.FindIndex(choices, c => string.Equals(c, current, StringComparison.Ordinal));
                        return index < 0 ? 0 : index;
                    },
                    SetChoice = (_, index) =>
                    {
                        if (index < 0 || index >= choices.Length) return;
                        store.SetValue(binding.Variable, HudValue.FromText(choices[index]));
                        store.Save(dataDirectory);
                    },
                };
            default:
                return new MfdItem
                {
                    LabelKey = labelKey, LabelText = labelText, Unit = unit,
                    Kind = ItemKind.Toggle,
                    GetBool = _ => store.GetValue(binding.Variable).AsBool(),
                    SetBool = (_, value) =>
                    {
                        store.SetValue(binding.Variable, HudValue.FromBool(value));
                        store.Save(dataDirectory);
                    },
                };
        }
    }

    public static MfdItem CreateAction(HudPageItemRecord row, HudUserActionRecord action,
                                       HudVariableStore store, string dataDirectory) => new()
    {
        LabelKey = row.LabelKey,
        LabelText = row.LabelText ?? row.LabelKey,
        Kind = ItemKind.Action,
        Run = _ =>
        {
            var current = store.GetValue(action.Variable);
            switch (action.Kind)
            {
                case "Toggle":
                    store.SetValue(action.Variable, HudValue.FromBool(!current.AsBool()));
                    break;
                case "Increment":
                    var delta = double.TryParse(action.Value, NumberStyles.Any, CultureInfo.InvariantCulture,
                        out var parsed) ? parsed : 1;
                    store.SetValue(action.Variable, HudValue.FromNumber(current.AsNumber() + delta));
                    break;
                case "Reset":
                    store.SetValue(action.Variable, current.Kind switch
                    {
                        HudValueKind.Bool => HudValue.FromBool(false),
                        HudValueKind.Text or HudValueKind.Color => HudValue.FromText(""),
                        _ => HudValue.FromNumber(0),
                    });
                    break;
                default:
                    store.SetValue(action.Variable, ParseValue(action.Value, current));
                    break;
            }
            store.Save(dataDirectory);
        },
    };

    private static HudValue ParseValue(string text, HudValue current)
    {
        if (current.Kind == HudValueKind.Bool
            || text.Equals("true", StringComparison.OrdinalIgnoreCase)
            || text.Equals("false", StringComparison.OrdinalIgnoreCase))
            return HudValue.FromBool(text.Equals("true", StringComparison.OrdinalIgnoreCase));
        if (current.Kind == HudValueKind.Number
            || double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out _))
            return HudValue.FromNumber(double.TryParse(text, NumberStyles.Any,
                CultureInfo.InvariantCulture, out var number) ? number : 0);
        return HudValue.FromText(text);
    }
}
