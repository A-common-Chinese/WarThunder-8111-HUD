// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3.0 or later.
//
// Bridge between the optional incremental MFD "terrain map" menu and OfflineMap.
// The MFD page's action rows write the user variable `terrain_map` in data\hud-variables.json
// (auto / air_x ...); the KeyBinding row writes `offline_map_hotkey`.  OfflineMap reads both:
// terrain_map as the authoritative manual selection, offline_map_hotkey as the hotkey override.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WtHud.OfflineMap;

internal static class MfdSelection
{
    public const string VariableName = "terrain_map";
    public const string HotkeyVariableName = "offline_map_hotkey";
    public const string VariablesFile = "hud-variables.json";

    /// <summary>Returns Present=false when there is no hud-variables.json / no terrain_map variable.</summary>
    public static (bool Present, string Value) Read(string dataDir)
    {
        var r = ReadVariable(dataDir, VariableName);
        return (r.Present, r.Present && r.Value.Length == 0 ? "auto" : r.Value);
    }

    /// <summary>MFD offline-map hotkey variable.  Present + empty = explicitly disabled; absent =
    /// fall back to offline-map.json.hotkey.</summary>
    public static (bool Present, string Value) ReadHotkey(string dataDir) =>
        ReadVariable(dataDir, HotkeyVariableName);

    /// <summary>Generic text variable reader (preserves explicit empty strings).</summary>
    public static (bool Present, string Value) ReadVariable(string dataDir, string name)
    {
        try
        {
            string path = Path.Combine(dataDir, VariablesFile);
            if (!File.Exists(path)) return (false, "");
            var root = JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
            if (root?["variables"] is not JsonObject vars) return (false, "");
            foreach (var kv in vars)
            {
                if (!string.Equals(kv.Key, name, StringComparison.OrdinalIgnoreCase)) continue;
                string value = "";
                if (kv.Value is JsonObject rec && rec["value"] is JsonValue jv)
                {
                    if (jv.TryGetValue<string>(out var s)) value = s;
                    else value = jv.ToJsonString().Trim('"');
                }
                return (true, (value ?? "").Trim());
            }
        }
        catch { }
        return (false, "");
    }

    /// <summary>Set data\hud-variables.json terrain_map = value, preserving all other variables/fields.
    /// Used by the Ctrl+Alt+M cycle so the MFD menu and the hotkey stay in sync.</summary>
    public static bool Write(string dataDir, string value, Log log) =>
        WriteVariable(dataDir, VariableName, value, log);

    /// <summary>Set the offline map hotkey variable (used by tests / optional sync).</summary>
    public static bool WriteHotkey(string dataDir, string value, Log log) =>
        WriteVariable(dataDir, HotkeyVariableName, value, log);

    public static bool WriteVariable(string dataDir, string name, string value, Log log)
    {
        try
        {
            Directory.CreateDirectory(dataDir);
            string path = Path.Combine(dataDir, VariablesFile);
            JsonObject root;
            if (File.Exists(path))
            {
                try { root = JsonNode.Parse(File.ReadAllText(path)) as JsonObject ?? new JsonObject(); }
                catch { root = new JsonObject(); }
            }
            else root = new JsonObject();
            if (root["schemaVersion"] is null) root["schemaVersion"] = 1;
            if (root["variables"] is not JsonObject vars)
            {
                vars = new JsonObject();
                root["variables"] = vars;
            }
            string? existingKey = vars.Select(kv => kv.Key)
                .FirstOrDefault(k => string.Equals(k, name, StringComparison.OrdinalIgnoreCase));
            string key = existingKey ?? name;
            var rec = vars[key] as JsonObject ?? new JsonObject();
            rec["type"] = "text";
            rec["value"] = value;
            vars[key] = rec;
            string tmp = path + ".terrain.tmp";
            File.WriteAllText(tmp, root.ToJsonString(new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            }) + Environment.NewLine);
            File.Move(tmp, path, overwrite: true);
            return true;
        }
        catch (Exception ex)
        {
            log.Info($"could not write hud-variables.json {name}: " + ex.Message);
            return false;
        }
    }
}

/// <summary>
/// Effective offline-map hotkey policy.  Precedence (highest first):
/// --no-hotkey / --map forced (both disable) → MFD variable offline_map_hotkey (present; empty/none/off = disabled)
/// → offline-map.json hotkey → disabled.  Kept pure for --hotkey-selftest.
/// </summary>
internal static class HotkeyPolicy
{
    public static string Normalize(string? spec)
    {
        spec = (spec ?? "").Trim();
        if (spec.Equals("none", StringComparison.OrdinalIgnoreCase)
            || spec.Equals("off", StringComparison.OrdinalIgnoreCase)) return "";
        return spec;
    }

    public static string Effective(bool forcedByCli, bool noHotkey, string fileHotkey,
                                   (bool Present, string Value) mfdHotkey)
    {
        if (forcedByCli || noHotkey) return "";
        return Normalize(mfdHotkey.Present ? mfdHotkey.Value : fileHotkey);
    }
}
