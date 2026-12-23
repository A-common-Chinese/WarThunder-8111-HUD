// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.
//
// Bridge between the optional incremental MFD "terrain map" menu and OfflineMap.
// The MFD page's action rows write the user variable `terrain_map` in data\hud-variables.json
// (auto / air_x ...).  OfflineMap reads it as the authoritative manual selection when present.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WtHud.OfflineMap;

internal static class MfdSelection
{
    public const string VariableName = "terrain_map";
    public const string VariablesFile = "hud-variables.json";

    /// <summary>Returns Present=false when there is no hud-variables.json / no terrain_map variable.</summary>
    public static (bool Present, string Value) Read(string dataDir)
    {
        try
        {
            string path = Path.Combine(dataDir, VariablesFile);
            if (!File.Exists(path)) return (false, "auto");
            var root = JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
            if (root?["variables"] is not JsonObject vars) return (false, "auto");
            foreach (var kv in vars)
            {
                if (!string.Equals(kv.Key, VariableName, StringComparison.OrdinalIgnoreCase)) continue;
                string value = "";
                if (kv.Value is JsonObject rec && rec["value"] is JsonValue jv)
                {
                    if (jv.TryGetValue<string>(out var s)) value = s;
                    else value = jv.ToJsonString().Trim('"');
                }
                value = value.Trim();
                return (true, value.Length == 0 ? "auto" : value);
            }
        }
        catch { }
        return (false, "auto");
    }

    /// <summary>Set data\hud-variables.json terrain_map = value, preserving all other variables/fields.
    /// Used by the Ctrl+Alt+M cycle so the MFD menu and the hotkey stay in sync.</summary>
    public static bool Write(string dataDir, string value, Log log)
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
                .FirstOrDefault(k => string.Equals(k, VariableName, StringComparison.OrdinalIgnoreCase));
            string key = existingKey ?? VariableName;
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
            log.Info("could not write hud-variables.json terrain_map: " + ex.Message);
            return false;
        }
    }
}
