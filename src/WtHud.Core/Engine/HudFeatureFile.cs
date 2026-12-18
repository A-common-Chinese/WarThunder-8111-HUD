// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace WtHud.Engine;

/// <summary>
/// Engine feature switches. Since 1.0 the engine path is the default: all migrated features
/// (including <c>legacyEngine</c>) default to on. An explicit <c>false</c> in hud-features.json
/// still opts a switch out.
/// </summary>
public sealed class HudFeatureFile
{
    public const string FileName = "hud-features.json";

    public int SchemaVersion { get; set; } = 1;

    public Dictionary<string, bool> Features { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["formation"] = true,
        ["tapes"] = true,
        ["dataBlock"] = true,
        ["custom"] = true,
        ["alerts"] = true,
        ["navigation"] = true,
        ["heading"] = true,
        ["fpm"] = true,
        ["bankScale"] = true,
        ["attitude"] = true,
        ["status"] = true,
        ["legacyEngine"] = true,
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

    public static HudFeatureFile FromJson(string json)
    {
        var file = JsonSerializer.Deserialize<HudFeatureFile>(json, Options) ?? new HudFeatureFile();
        // Older/partial files only mention a few switches; missing keys take the new default (on).
        var defaults = new HudFeatureFile();
        foreach (var (key, value) in defaults.Features)
            if (!file.Features.ContainsKey(key)) file.Features[key] = value;
        return file;
    }

    public static HudFeatureFile Load(string dataDirectory)
    {
        // 1.0: engine feature switches are controls in hud-bus.json. Loading the legacy file is
        // only used during migration (LoadOrCreate converts it and writes the bus file).
        var bus = WtHud.Bus.HudControlBus.LoadOrCreate(dataDirectory);
        if (File.Exists(WtHud.Bus.HudControlBus.PathFor(dataDirectory)))
            return WtHud.Bus.HudControlBus.BuildFeatures(bus);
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
        var bus = WtHud.Bus.HudControlBus.LoadOrCreate(dataDirectory);
        WtHud.Bus.HudControlBus.SyncFeatures(bus, this);
        WtHud.Bus.HudControlBus.Save(bus, dataDirectory);
        return;
        // Legacy raw write kept below for reference/migration tooling only (unreachable in 1.0).
#pragma warning disable CS0162
        var path = Path.Combine(dataDirectory, FileName);
        File.WriteAllText(path, ToJson());
#pragma warning restore CS0162
    }
}


public sealed class HudCustomFeatureRecord
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string File { get; set; } = "";
    public bool Enabled { get; set; } = true;
}
