// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;
using WtHud.Telemetry;

namespace WtHud.UI.Mfd;

/// <summary>
/// Builds MfdItems for user-defined bindings/actions. They read and write hud-variables.json,
/// which custom HudUnit expressions can also read. Expressions are side-effect free and only
/// see user variables/clock; no enemy/contact data is available here.
/// </summary>
internal static class MfdUserBindingFactory
{
    public static MfdItem CreateBinding(HudPageItemRecord row, HudUserBindingRecord binding,
                                       HudVariableStore store, string dataDirectory)
    {
        var labelKey = row.LabelKey;
        var labelText = row.LabelText ?? row.LabelKey;
        var unit = row.Unit;
        Func<HudConfig, bool>? enabled = string.IsNullOrWhiteSpace(binding.Condition)
            ? null
            : _ => EvalBool(binding.Condition!, store);
        switch (binding.Kind)
        {
            case "ReadOnly":
                return new MfdItem
                {
                    LabelKey = labelKey, LabelText = labelText, Unit = unit, Kind = ItemKind.ReadOnly,
                    EnabledWhen = enabled,
                    GetText = _ => string.IsNullOrWhiteSpace(binding.Expression)
                        ? binding.Value
                        : EvalText(binding.Expression!, store),
                };
            case "Number":
            {
                var expression = binding.Expression;
                return new MfdItem
                {
                    LabelKey = labelKey, LabelText = labelText, Unit = unit, Kind = ItemKind.Number,
                    Step = binding.Step, Min = binding.Min, Max = binding.Max, EnabledWhen = enabled,
                    GetNumber = _ => string.IsNullOrWhiteSpace(expression)
                        ? store.GetValue(binding.Variable).AsNumber()
                        : EvalNumber(expression, store),
                    SetNumber = (_, value) =>
                    {
                        store.SetValue(binding.Variable, HudValue.FromNumber(value));
                        store.Save(dataDirectory);
                    },
                };
            }
            case "Text":
            {
                var expression = binding.Expression;
                return new MfdItem
                {
                    LabelKey = labelKey, LabelText = labelText, Unit = unit, Kind = ItemKind.Text,
                    EnabledWhen = enabled,
                    GetText = _ => string.IsNullOrWhiteSpace(expression)
                        ? store.GetValue(binding.Variable).AsText()
                        : EvalText(expression, store),
                    SetText2 = (_, value) =>
                    {
                        store.SetValue(binding.Variable, HudValue.FromText(value));
                        store.Save(dataDirectory);
                    },
                };
            }
            case "Enum":
            {
                var choices = binding.Choices ?? Array.Empty<string>();
                return new MfdItem
                {
                    LabelKey = labelKey, LabelText = labelText, Unit = unit,
                    Kind = ItemKind.Enum, Choices = choices, EnabledWhen = enabled,
                    GetChoice = _ =>
                    {
                        var current = string.IsNullOrWhiteSpace(binding.Expression)
                            ? store.GetValue(binding.Variable).AsText()
                            : EvalText(binding.Expression!, store);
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
            }
            case "KeyBinding":
            {
                // Incremental pages can bind a variable to the same live capture page as the
                // built-in key rows (e.g. TerrainKit's offline_map_hotkey). The variable is the
                // authority; `binding.Value` is the default shown when the variable is absent
                // and used by RESET / capture-page RequestDefault.
                var fallback = (binding.Value ?? "").Trim();
                return new MfdItem
                {
                    LabelKey = labelKey, LabelText = labelText, Unit = unit,
                    Kind = ItemKind.KeyBinding, EnabledWhen = enabled,
                    KeyDefault = fallback.Length == 0 ? null : fallback,
                    KeyMode = "trigger",
                    GetText = _ =>
                    {
                        var v = store.GetValue(binding.Variable);
                        var text = (v.Kind == HudValueKind.Missing ? fallback : v.AsText()).Trim();
                        return text.Equals("none", StringComparison.OrdinalIgnoreCase)
                            || text.Equals("off", StringComparison.OrdinalIgnoreCase) ? "" : text;
                    },
                    SetText2 = (_, value) =>
                    {
                        store.SetValue(binding.Variable, HudValue.FromText((value ?? "").Trim()));
                        store.Save(dataDirectory);
                    },
                };
            }
            default:
            {
                var expression = binding.Expression;
                var invert = binding.Invert;
                return new MfdItem
                {
                    LabelKey = labelKey, LabelText = labelText, Unit = unit, Kind = ItemKind.Toggle,
                    EnabledWhen = enabled,
                    GetBool = _ =>
                    {
                        var value = string.IsNullOrWhiteSpace(expression)
                            ? store.GetValue(binding.Variable).AsBool()
                            : EvalBool(expression, store);
                        return invert ? !value : value;
                    },
                    SetBool = (_, value) =>
                    {
                        store.SetValue(binding.Variable, HudValue.FromBool(invert ? !value : value));
                        store.Save(dataDirectory);
                    },
                };
            }
        }
    }

    public static MfdItem CreateAction(HudPageItemRecord row, HudUserActionRecord action,
                                       HudVariableStore store, string dataDirectory)
    {
        var labelKey = row.LabelKey;
        var labelText = row.LabelText ?? row.LabelKey;
        if (action.Kind == "OpenPage")
        {
            return new MfdItem
            {
                LabelKey = labelKey, LabelText = labelText, Kind = ItemKind.Submenu,
                SubPage = () =>
                {
                    var pages = MfdPageRenderer.BuildEffective(dataDirectory);
                    return pages.FirstOrDefault(p => p.Key == action.Value || p.TitleKey == action.Value)
                           ?? new MfdPage
                           {
                               Key = action.Value,
                               TitleKey = action.Value,
                               MenuKey = action.Value,
                               MenuHintKey = "menu.hint.custompage",
                               TitleText = "Missing page: " + action.Value,
                               Items = new List<MfdItem>(),
                           };
                },
            };
        }
        return new MfdItem
        {
            LabelKey = labelKey,
            LabelText = labelText,
            Kind = ItemKind.Action,
            Run = _ =>
            {
                if (!string.IsNullOrWhiteSpace(action.Condition) && !EvalBool(action.Condition!, store))
                    return;
                if (action.Kind == "Command")
                {
                    MfdUserCommandRegistry.TryExecute(action.Value, store, dataDirectory);
                    return;
                }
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
                    case "Expression":
                        store.SetValue(action.Variable, Eval(action.ValueExpression ?? "", store));
                        break;
                    default:
                        store.SetValue(action.Variable,
                            string.IsNullOrWhiteSpace(action.ValueExpression)
                                ? ParseValue(action.Value, current)
                                : Eval(action.ValueExpression!, store));
                        break;
                }
                store.Save(dataDirectory);
            },
        };
    }

    private static HudValue Eval(string expression, HudVariableStore store)
    {
        var variables = store.Merge(HudClockVariables.Create());
        var context = new HudEvalContext
        {
            Snapshot = new TelemetrySnapshot { Valid = true },
            Variables = variables,
        };
        return HudExpression.CompileCached(expression, variables.Keys).Evaluate(context);
    }

    private static bool EvalBool(string expression, HudVariableStore store)
    {
        try { return Eval(expression, store).AsBool(); }
        catch (HudExpressionException) { return false; }
    }

    private static double EvalNumber(string expression, HudVariableStore store)
    {
        try { return Eval(expression, store).AsNumber(); }
        catch (HudExpressionException) { return 0; }
    }

    private static string EvalText(string expression, HudVariableStore store)
    {
        try { return Eval(expression, store).AsText(); }
        catch (HudExpressionException) { return ""; }
    }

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
