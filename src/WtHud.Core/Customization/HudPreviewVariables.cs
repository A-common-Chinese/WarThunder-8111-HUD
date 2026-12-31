// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;

namespace WtHud.Customization;

/// <summary>
/// Editor-only preview variable overrides. Passed by WtHud.Editor via
/// <c>WT_PREVIEW_VAR_OVERRIDES</c> (e.g. "alert_terrain_impact=true;terrain_impact_tti=3.5")
/// and applied to the preview eval context only; real overlay/telemetry is never touched.
/// Used by the timeline's 预览变量 dialog so state-machine conditions (incl. terrain-impact
/// alert/TTI/steady) can be previewed without a live alert.
/// </summary>
public static class HudPreviewVariables
{
    public const string EnvOverrides = "WT_PREVIEW_VAR_OVERRIDES";

    public static Dictionary<string, HudValue> FromEnvironment()
    {
        var result = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase);
        var raw = Environment.GetEnvironmentVariable(EnvOverrides);
        if (string.IsNullOrWhiteSpace(raw)) return result;
        foreach (var item in raw.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var eq = item.IndexOf('=');
            if (eq <= 0) continue;
            var name = item[..eq].Trim();
            var text = item[(eq + 1)..].Trim();
            if (name.Length == 0) continue;
            if (string.Equals(text, "true", StringComparison.OrdinalIgnoreCase) || string.Equals(text, "false", StringComparison.OrdinalIgnoreCase))
                result[name] = HudValue.FromBool(string.Equals(text, "true", StringComparison.OrdinalIgnoreCase));
            else if (double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number))
                result[name] = HudValue.FromNumber(number);
            else
                result[name] = HudValue.FromText(text);
        }
        return result;
    }

    /// <summary>Override the given variable map in place; aim_active is derived from aim_blend unless explicit.</summary>
    public static void Apply(IDictionary<string, HudValue> vars, IReadOnlyDictionary<string, HudValue>? overrides = null)
    {
        overrides ??= FromEnvironment();
        if (overrides.Count == 0) return;
        foreach (var pair in overrides) vars[pair.Key] = pair.Value;
        if (overrides.ContainsKey("aim_blend") && !overrides.ContainsKey("aim_active")
            && vars.TryGetValue("aim_blend", out var blend))
            vars["aim_active"] = HudValue.FromBool(blend.AsNumber() > 0.5);
    }
}
