// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace WtHud.UI.Mfd;

/// <summary>One quick-page entry; key is the stable MFD row LabelKey (e.g. row.show_fpm).</summary>
public sealed class MfdQuickEntry
{
    [JsonPropertyName("key")] public string Key { get; set; } = "";
    [JsonPropertyName("label")] public string? Label { get; set; }
}

/// <summary>Local per-player quick-page configuration (hud-quick.json). Not exported with official styles.</summary>
public sealed class MfdQuickFile
{
    [JsonPropertyName("schemaVersion")] public int SchemaVersion { get; set; } = 1;
    [JsonPropertyName("items")] public List<MfdQuickEntry> Items { get; set; } = new();
}

public static class MfdQuickOptions
{
    public const string FileName = "hud-quick.json";
    private static readonly JsonSerializerOptions Opts = new()
    {
        WriteIndented = true, PropertyNameCaseInsensitive = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string PathFor(string dataDir) => Path.Combine(dataDir, FileName);

    public static MfdQuickFile Load(string dataDir)
    {
        try
        {
            var path = PathFor(dataDir);
            if (File.Exists(path))
            {
                var file = JsonSerializer.Deserialize<MfdQuickFile>(File.ReadAllText(path), Opts);
                if (file is not null)
                {
                    file.Items ??= new();
                    file.Items = file.Items.Where(i => !string.IsNullOrWhiteSpace(i.Key))
                        .GroupBy(i => i.Key, StringComparer.Ordinal).Select(g => g.First()).ToList();
                    return file;
                }
            }
        }
        catch { /* corrupt quick file: fall back to empty */ }
        return new MfdQuickFile();
    }

    public static void Save(string dataDir, MfdQuickFile file)
    {
        Directory.CreateDirectory(dataDir);
        file.Items = file.Items.Where(i => !string.IsNullOrWhiteSpace(i.Key))
            .GroupBy(i => i.Key, StringComparer.Ordinal).Select(g => g.First()).ToList();
        var path = PathFor(dataDir);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(file, Opts));
        File.Move(tmp, path, overwrite: true);
    }
}
