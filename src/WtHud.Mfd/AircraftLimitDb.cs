// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace WtHud.Hud;

/// <summary>Structural speed limits of one aircraft, extracted from the game's flight model.</summary>
public sealed class AircraftLimit
{
    /// <summary>VNE: never-exceed indicated airspeed, km/h (0 = not available).</summary>
    [JsonPropertyName("vneIasKmh")] public double VneIasKmh { get; set; }

    /// <summary>MNE: never-exceed Mach number (0 = not available).</summary>
    [JsonPropertyName("vneMach")] public double VneMach { get; set; }
}

public sealed class AircraftLimitDocument
{
    [JsonPropertyName("schemaVersion")] public int SchemaVersion { get; set; }
    [JsonPropertyName("generatedAt")] public string GeneratedAt { get; set; } = "";
    [JsonPropertyName("source")] public string Source { get; set; } = "";
    [JsonPropertyName("upstreamCommit")] public string UpstreamCommit { get; set; } = "";
    [JsonPropertyName("snapshotId")] public string SnapshotId { get; set; } = "";
    [JsonPropertyName("aliases")] public Dictionary<string, string> Aliases { get; set; } = new();
    [JsonPropertyName("limits")] public Dictionary<string, AircraftLimit> Limits { get; set; } = new();
}

/// <summary>
/// Read-only per-aircraft VNE/MNE defaults (<c>aircraft-limits.json</c>).
/// <para>
/// Load order: optional file in the active data directory (lets a user/test override the
/// generated table) → embedded table built by <c>scripts/build-aircraft-limits.py</c> from the
/// WTSpeeder FM snapshot (which extracts <c>Strength.VNE</c>/<c>Strength.MNE</c> from
/// gszabi99/War-Thunder-Datamine flight models).
/// </para>
/// <para>These are <b>limits</b>, not alert thresholds. Fixed fallback thresholds stay in
/// airframes.json's <c>overspeedIas</c>/<c>overspeedMach</c> and hud-config.json.</para>
/// </summary>
public static class AircraftLimitDb
{
    private const string ResourceName = "aircraft-limits.json";
    private static Dictionary<string, AircraftLimit> _limits = new(StringComparer.OrdinalIgnoreCase);
    private static Dictionary<string, string> _aliases = new(StringComparer.OrdinalIgnoreCase);
    private static bool _loaded;

    public static string Source { get; private set; } = "";
    public static string GeneratedAt { get; private set; } = "";
    public static string UpstreamCommit { get; private set; } = "";
    public static string SnapshotId { get; private set; } = "";
    public static string LoadedFrom { get; private set; } = "";

    public static string FilePath => Path.Combine(WtHud.AppPaths.DataDirectory, "aircraft-limits.json");

    public static int Count
    {
        get { EnsureLoaded(); return _limits.Count; }
    }

    private static string Normalize(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "";
        // Unit names in the datamine use both "-" and "_" forms (a_10c / a-10c); treat
        // them as the same key so 8111 type strings match regardless of spelling.
        return name.Trim().ToLowerInvariant().Replace('-', '_');
    }

    public static void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;
        // docs/overspeed-vne.md: data-dir override → file beside WtHud.exe → embedded resource.
        // The exe-dir step was documented and aircraft-limits.json is copied to the output
        // directory, but the loader previously skipped it; if the embedded lookup failed the
        // table was silently empty and every aircraft fell back to generic thresholds
        // (e.g. F-15EX showed Mach 1.80 / 1400 km/h instead of MNE 2.55 / VNE 1629 km/h).
        var doc = TryLoadFile(FilePath)
                  ?? TryLoadFile(Path.Combine(AppContext.BaseDirectory, "aircraft-limits.json"))
                  ?? TryLoadEmbedded();
        if (doc == null) return;
        Source = doc.Source;
        GeneratedAt = doc.GeneratedAt;
        UpstreamCommit = doc.UpstreamCommit;
        SnapshotId = doc.SnapshotId;
        _aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in doc.Aliases ?? new()) _aliases[Normalize(kv.Key)] = kv.Value;
        _limits = new Dictionary<string, AircraftLimit>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in doc.Limits ?? new())
        {
            if (kv.Value == null) continue;
            var key = Normalize(kv.Key);
            if (key.Length == 0) continue;
            _limits[key] = kv.Value;
        }
    }

    /// <summary>Force a reload (tests / after replacing the data-dir file).</summary>
    public static void Reload()
    {
        _loaded = false;
        _limits.Clear();
        _aliases.Clear();
        Source = GeneratedAt = UpstreamCommit = SnapshotId = LoadedFrom = "";
    }

    private static AircraftLimitDocument? TryLoadFile(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var doc = JsonSerializer.Deserialize<AircraftLimitDocument>(
                File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (doc?.Limits is { Count: > 0 })
            {
                LoadedFrom = path;
                return doc;
            }
        }
        catch { /* fall back to embedded */ }
        return null;
    }

    private static AircraftLimitDocument? TryLoadEmbedded()
    {
        try
        {
            using var stream = typeof(AircraftLimitDb).Assembly.GetManifestResourceStream(ResourceName);
            if (stream == null) return null;
            var doc = JsonSerializer.Deserialize<AircraftLimitDocument>(
                stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (doc?.Limits is { Count: > 0 })
            {
                LoadedFrom = "embedded:" + ResourceName;
                return doc;
            }
        }
        catch { /* no table available */ }
        return null;
    }

    /// <summary>Resolve a vehicle type to the key actually used by the table (for diagnostics).</summary>
    public static string ResolveKey(string? vehicle)
    {
        EnsureLoaded();
        var key = Normalize(vehicle);
        if (key.Length == 0) return "";
        if (_limits.ContainsKey(key)) return key;
        if (_aliases.TryGetValue(key, out var target))
        {
            var t = Normalize(target);
            if (_limits.ContainsKey(t)) return t;
        }
        return "";
    }

    public static bool TryGet(string? vehicle, out AircraftLimit limit)
    {
        EnsureLoaded();
        var key = ResolveKey(vehicle);
        if (key.Length > 0 && _limits.TryGetValue(key, out var found) && found != null)
        {
            limit = found;
            return true;
        }
        limit = new AircraftLimit();
        return false;
    }

    public static AircraftLimit Get(string? vehicle) => TryGet(vehicle, out var l) ? l : new AircraftLimit();
}
