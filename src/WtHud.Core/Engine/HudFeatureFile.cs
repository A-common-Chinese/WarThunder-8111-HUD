// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace WtHud.Engine;

/// <summary>
/// Engine feature switches. Default is all off so 0.7.4 behavior remains the default until
/// each migrated feature reaches parity.
/// </summary>
public sealed class HudFeatureFile
{
    public const string FileName = "hud-features.json";

    public int SchemaVersion { get; set; } = 1;

    public Dictionary<string, bool> Features { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["formation"] = false,
        ["tapes"] = false,
        ["dataBlock"] = false,
        ["custom"] = false,
        ["alerts"] = false,
        ["navigation"] = false,
        ["heading"] = false,
        ["fpm"] = false,
        ["bankScale"] = false,
        ["attitude"] = false,
        ["status"] = false,
        ["legacyEngine"] = false,
    };

    /// <summary>Optional user HudUnit document, relative to the data directory.</summary>
    public string CustomUnitFile { get; set; } = "hud-units.json";

    /// <summary>Additional user HudUnit documents loaded as independent custom features.</summary>
    public List<HudCustomFeatureRecord> CustomFeatures { get; set; } = new();

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    public bool IsEnabled(string id) =>
        Features.TryGetValue(id, out var enabled) && enabled;

    public void Set(string id, bool enabled) => Features[id] = enabled;

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    public static HudFeatureFile FromJson(string json) =>
        JsonSerializer.Deserialize<HudFeatureFile>(json, Options) ?? new HudFeatureFile();

    public static HudFeatureFile Load(string dataDirectory)
    {
        var path = Path.Combine(dataDirectory, FileName);
        if (!File.Exists(path)) return new HudFeatureFile();
        try
        {
            return FromJson(File.ReadAllText(path));
        }
        catch
        {
            return new HudFeatureFile();
        }
    }

    public void Save(string dataDirectory)
    {
        var path = Path.Combine(dataDirectory, FileName);
        File.WriteAllText(path, ToJson());
    }
}


public sealed class HudCustomFeatureRecord
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string File { get; set; } = "";
    public bool Enabled { get; set; } = true;
}
