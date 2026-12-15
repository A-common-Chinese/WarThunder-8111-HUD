// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace WtHud.Engine;

/// <summary>
/// Global catalog of rows that can be reused across MFD pages. A catalog entry carries the
/// stable binding/action/subpage ids but no delegates; the runtime registry resolves them.
/// </summary>
public sealed class HudBindingCatalog
{
    public int SchemaVersion { get; set; } = 1;
    public List<HudBindingEntry> Entries { get; set; } = new();

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    public static HudBindingCatalog? FromJson(string json) =>
        JsonSerializer.Deserialize<HudBindingCatalog>(json, Options);

    public void Save(string path) => File.WriteAllText(path, ToJson());

    public static HudBindingCatalog? Load(string path) =>
        File.Exists(path) ? FromJson(File.ReadAllText(path)) : null;

    public IReadOnlyCollection<string> KnownKeys => Entries
        .SelectMany(e => new[] { e.Key, e.SubPageId })
        .Where(k => !string.IsNullOrWhiteSpace(k))
        .Select(k => k!)
        .ToHashSet(StringComparer.Ordinal);

    public HudBindingEntry? Find(string key) =>
        Entries.FirstOrDefault(e => string.Equals(e.Key, key, StringComparison.Ordinal));

    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (SchemaVersion != 1) errors.Add("unsupported catalog schemaVersion: " + SchemaVersion);
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in Entries)
        {
            if (string.IsNullOrWhiteSpace(entry.Key)) errors.Add("catalog entry key is empty");
            else if (!keys.Add(entry.Key)) errors.Add("duplicate catalog key: " + entry.Key);
            if (string.IsNullOrWhiteSpace(entry.Kind)) errors.Add(entry.Key + ": kind is empty");
            if (string.IsNullOrWhiteSpace(entry.PageId)) errors.Add(entry.Key + ": page id is empty");
            if (string.IsNullOrWhiteSpace(entry.BindingKey) && string.IsNullOrWhiteSpace(entry.ActionId)
                && string.IsNullOrWhiteSpace(entry.SubPageId) && !IsInfoKind(entry.Kind))
                errors.Add(entry.Key + ": no binding/action/subpage");
        }
        return errors;
    }

    public static bool IsInfoKind(string kind) => kind is "ReadOnly" or "Detail" or "Info";
}

public sealed class HudBindingEntry
{
    public string Key { get; set; } = "";
    public string PageId { get; set; } = "";
    public string LabelKey { get; set; } = "";
    public string? LabelText { get; set; }
    public string Kind { get; set; } = "ReadOnly";
    public string Unit { get; set; } = "";
    public double Step { get; set; } = 1;
    public double Min { get; set; } = -1e9;
    public double Max { get; set; } = 1e9;
    public string[]? Choices { get; set; }
    public string? BindingKey { get; set; }
    public string? ActionId { get; set; }
    public string? SubPageId { get; set; }
    public string? EnabledWhen { get; set; }
}
