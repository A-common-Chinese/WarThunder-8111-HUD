// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Text.Json;
using System.Text.Json.Nodes;

namespace WtHud.Engine;

/// <summary>
/// Safe merge for engine extras on import: hud-units (by id), hud-variables (by key),
/// hud-features (by feature key). Incoming entries win on same id/key; local-only entries are
/// kept. Other extras keep the historical overwrite behaviour. Used by package/folder imports.
/// </summary>
public static class HudExtrasMerge
{
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    public static string? Merge(string fileName, string localText, string incomingText)
    {
        try
        {
            switch (fileName.Replace('\\', '/').ToLowerInvariant())
            {
                case "hud-units.json":
                    return MergeCollection(localText, incomingText, "units", "id");
                case "hud-variables.json":
                    return MergeMap(localText, incomingText, "variables");
                case "hud-features.json":
                    return MergeMap(localText, incomingText, "features");
                default:
                    return null;
            }
        }
        catch
        {
            return null;
        }
    }

    private static string? MergeCollection(string localText, string incomingText, string arrayName, string keyName)
    {
        if (JsonNode.Parse(incomingText) is not JsonObject incRoot) return null;
        if (JsonNode.Parse(localText) is not JsonObject locRoot) return null;
        if (incRoot[arrayName] is not JsonArray incArr) return null;
        if (locRoot[arrayName] is not JsonArray locArr) return null;
        var incomingKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in incArr)
            if (item is JsonObject o && o[keyName] is JsonValue v && v.TryGetValue<string>(out var id)) incomingKeys.Add(id);
        var merged = new JsonArray();
        foreach (var item in locArr)
        {
            if (item is JsonObject o && o[keyName] is JsonValue v && v.TryGetValue<string>(out var id) && incomingKeys.Contains(id))
                continue;
            merged.Add(item?.DeepClone());
        }
        foreach (var item in incArr) merged.Add(item?.DeepClone());
        incRoot[arrayName] = merged;
        return incRoot.ToJsonString(WriteOptions);
    }

    private static string? MergeMap(string localText, string incomingText, string mapName)
    {
        if (JsonNode.Parse(incomingText) is not JsonObject incRoot) return null;
        if (JsonNode.Parse(localText) is not JsonObject locRoot) return null;
        var incMap = incRoot[mapName] as JsonObject;
        var locMap = locRoot[mapName] as JsonObject;
        if (incMap is null && locMap is null) return null;
        if (incMap is null) incMap = new JsonObject();
        var merged = new JsonObject();
        if (locMap is not null)
            foreach (var pair in locMap)
                if (!incMap.ContainsKey(pair.Key)) merged[pair.Key] = pair.Value?.DeepClone();
        foreach (var pair in incMap) merged[pair.Key] = pair.Value?.DeepClone();
        incRoot[mapName] = merged;
        return incRoot.ToJsonString(WriteOptions);
    }
}
