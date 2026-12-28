// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using WtHud.Customization;

namespace WtHud.Engine;

/// <summary>
/// User state shared by custom HUD units and user-defined MFD controls. This is the storage
/// layer for the 1.0 skeleton: a page Toggle can write a variable that a HudUnit expression
/// reads, without code changes.
/// </summary>
public sealed class HudVariableStore
{
    public const string FileName = "hud-variables.json";
    public int SchemaVersion { get; set; } = 1;

    public Dictionary<string, HudVariableRecord> Variables { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly Regex NamePattern = new("^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.Compiled);

    public static bool IsValidName(string name) =>
        !string.IsNullOrWhiteSpace(name) && NamePattern.IsMatch(name)
        && !HudFields.Names.Contains(name, StringComparer.OrdinalIgnoreCase)
        && !HudClockVariables.Contains(name)
        && !HudRuntimeVariables.Contains(name);

    public static HudVariableStore Load(string dataDirectory)
    {
        var path = Path.Combine(dataDirectory, FileName);
        if (!File.Exists(path)) return new HudVariableStore();
        try
        {
            return FromJson(File.ReadAllText(path)) ?? new HudVariableStore();
        }
        catch
        {
            return new HudVariableStore();
        }
    }

    private static readonly object CacheGate = new();
    private static string? _cacheDirectory;
    private static long _cacheStamp;
    private static long _cacheLength;
    private static HudVariableStore? _cacheStore;

    /// <summary>
    /// Hot-path load for per-frame HUD builds: returns the previous store while hud-variables.json
    /// is unchanged (mtime + length), avoiding a ReadAllText + JSON parse on every rebuild.
    /// Edits (including direct file edits) invalidate the cache by stamp; a missing file returns
    /// an empty store and also invalidates any previous entry.
    /// </summary>
    public static HudVariableStore LoadCached(string dataDirectory)
    {
        var path = Path.Combine(dataDirectory, FileName);
        long stamp = 0, length = 0;
        try
        {
            var info = new FileInfo(path);
            if (info.Exists) { stamp = info.LastWriteTimeUtc.Ticks; length = info.Length; }
        }
        catch { stamp = -1; }
        lock (CacheGate)
        {
            if (_cacheStore is not null && _cacheDirectory == dataDirectory
                && _cacheStamp == stamp && _cacheLength == length)
                return _cacheStore;
        }
        var loaded = Load(dataDirectory);
        lock (CacheGate)
        {
            _cacheDirectory = dataDirectory;
            _cacheStamp = stamp;
            _cacheLength = length;
            _cacheStore = loaded;
        }
        return loaded;
    }

    public void Save(string dataDirectory) =>
        File.WriteAllText(Path.Combine(dataDirectory, FileName), ToJson());

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    public static HudVariableStore? FromJson(string json) =>
        JsonSerializer.Deserialize<HudVariableStore>(json, Options);

    public HudValue GetValue(string name)
    {
        if (!Variables.TryGetValue(name, out var record)) return HudValue.Missing;
        return record.Type.ToLowerInvariant() switch
        {
            "bool" => HudValue.FromBool(record.Value.Equals("true", StringComparison.OrdinalIgnoreCase)),
            "text" => HudValue.FromText(record.Value),
            "color" => HudValue.FromColor(record.Value),
            "number" => double.TryParse(record.Value, NumberStyles.Any, CultureInfo.InvariantCulture,
                out var number)
                ? HudValue.FromNumber(number)
                : HudValue.FromNumber(0),
            _ => HudValue.FromText(record.Value),
        };
    }

    public bool SetValue(string name, HudValue value)
    {
        if (value.Kind == HudValueKind.Missing)
        {
            return Variables.Remove(name);
        }
        var (type, text) = value.Kind switch
        {
            HudValueKind.Number => ("number", value.AsNumber().ToString("R", CultureInfo.InvariantCulture)),
            HudValueKind.Bool => ("bool", value.AsBool() ? "true" : "false"),
            HudValueKind.Color => ("color", value.AsText()),
            _ => ("text", value.AsText()),
        };
        if (Variables.TryGetValue(name, out var existing)
            && existing.Type == type && existing.Value == text)
            return false;
        Variables[name] = new HudVariableRecord { Type = type, Value = text };
        return true;
    }

    public IReadOnlyDictionary<string, HudValue> ToVariables()
    {
        var result = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in Variables.Keys)
            result[name] = GetValue(name);
        return result;
    }

    /// <summary>Merge user variables over clock variables, without shadowing telemetry fields.</summary>
    public IReadOnlyDictionary<string, HudValue> Merge(IReadOnlyDictionary<string, HudValue> baseVariables)
    {
        var result = new Dictionary<string, HudValue>(baseVariables, StringComparer.OrdinalIgnoreCase);
        foreach (var pair in ToVariables())
        {
            if (result.ContainsKey(pair.Key) || HudFields.Names.Contains(pair.Key, StringComparer.OrdinalIgnoreCase))
                continue;
            result[pair.Key] = pair.Value;
        }
        return result;
    }

    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (SchemaVersion != 1) errors.Add("unsupported schemaVersion: " + SchemaVersion);
        foreach (var pair in Variables)
        {
            var name = pair.Key;
            var record = pair.Value;
            if (!NamePattern.IsMatch(name))
                errors.Add($"invalid variable name: {name}");
            else if (HudFields.Names.Contains(name, StringComparer.OrdinalIgnoreCase)
                     || HudClockVariables.Contains(name)
                     || HudRuntimeVariables.Contains(name))
                errors.Add($"variable name shadows a built-in field: {name}");
            var type = record.Type.ToLowerInvariant();
            if (type is not ("number" or "bool" or "text" or "color"))
            {
                errors.Add($"{name}: unsupported type: {record.Type}");
                continue;
            }
            if (type == "number"
                && !double.TryParse(record.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out _))
                errors.Add($"{name}: invalid number: {record.Value}");
            if (type == "bool" && record.Value is not ("true" or "false"))
                errors.Add($"{name}: invalid bool: {record.Value}");
        }
        return errors;
    }
}

public sealed class HudVariableRecord
{
    public string Type { get; set; } = "number";
    public string Value { get; set; } = "0";
}
