// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.
//
// Live map identification for OfflineMap.
//
// Why not the temp replay?  %TEMP%\__temp<aces pid>.wrpl is created at battle start but its
// header/levels/<id>.bin only becomes the *finished* battle's map at match end (observed
// 2026-12-22: every match was labelled as the previous map).  The temp replay is therefore
// used ONLY to label the just-finished battle for learning, never to select the live map.
//
// The live API (8111) does not expose a map id, but /map_info.json + /map_obj.json provide a
// stable fingerprint: map bounds/grid/generation/hud_type + runway/bombing-point layout.
// We learn signature -> mapId:
//   * from the finished battle's replay header at match end, and
//   * immediately when the user manually picks a map (hotkey / offline-map.json / --map).
// First encounter on an unknown map feeds valid:false (HUD keeps radio/Missing, never a wrong
// map); after the match ends the signature is remembered and later matches auto-select.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WtHud.OfflineMap;

internal static class MapFingerprint
{
    public static string? BuildInfoSignature(JsonElement mapInfo)
    {
        if (mapInfo.ValueKind != JsonValueKind.Object) return null;
        var parts = new List<string>();
        foreach (var (key, digits) in new[]
                 {
                     ("map_min", 1), ("map_max", 1), ("grid_size", 1),
                     ("grid_zero", 1), ("grid_steps", 1),
                 })
        {
            if (!mapInfo.TryGetProperty(key, out var arr) || arr.ValueKind != JsonValueKind.Array) continue;
            var vals = new List<string>();
            foreach (var v in arr.EnumerateArray())
                if (v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) && double.IsFinite(d))
                    vals.Add(Math.Round(d, digits).ToString("0.#", CultureInfo.InvariantCulture));
            if (vals.Count > 0) parts.Add(key + "=" + string.Join(",", vals));
        }
        foreach (var (key, digits) in new[] { ("map_generation", 0), ("hud_type", 0) })
        {
            if (mapInfo.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) && double.IsFinite(d))
                parts.Add(key + "=" + Math.Round(d, digits).ToString("0.#", CultureInfo.InvariantCulture));
        }
        // Require at least bounds + one grid field so a half-empty payload is not a signature.
        if (!parts.Any(p => p.StartsWith("map_min=", StringComparison.Ordinal))
            || !parts.Any(p => p.StartsWith("grid_size=", StringComparison.Ordinal))) return null;
        return string.Join(";", parts);
    }

    public static string? BuildAirfieldSignature(JsonElement mapObj)
    {
        if (mapObj.ValueKind != JsonValueKind.Array) return null;
        var afs = new List<string>();
        var bps = new List<string>();
        foreach (var o in mapObj.EnumerateArray())
        {
            if (o.ValueKind != JsonValueKind.Object || !o.TryGetProperty("type", out var tp)) continue;
            switch (tp.GetString())
            {
                case "airfield":
                {
                    var q = new List<double>();
                    foreach (var k in new[] { "sx", "sy", "ex", "ey" })
                        q.Add(TryNum(o, k));
                    if (q.All(double.IsFinite)) afs.Add(string.Join(",", q.Select(v => Math.Round(v, 4).ToString("0.####", CultureInfo.InvariantCulture))));
                    break;
                }
                case "bombing_point":
                {
                    double x = TryNum(o, "x"), y = TryNum(o, "y");
                    if (double.IsFinite(x) && double.IsFinite(y))
                        bps.Add(Math.Round(x, 4).ToString("0.####", CultureInfo.InvariantCulture) + "," +
                                Math.Round(y, 4).ToString("0.####", CultureInfo.InvariantCulture));
                    break;
                }
            }
        }
        if (afs.Count == 0 && bps.Count == 0) return null;
        afs.Sort(StringComparer.Ordinal); bps.Sort(StringComparer.Ordinal);
        return "af:" + string.Join("|", afs) + ";bp:" + string.Join("|", bps);
    }

    private static double TryNum(JsonElement o, string name) =>
        o.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number && p.TryGetDouble(out var d) ? d : double.NaN;

    /// <summary>Runway-only part of the airfield signature ("af:...").  Bombing points can change
    /// between missions/modes on the same map; runways are the stable, map-specific discriminator.</summary>
    public static string? RunwaySignature(string? afSig)
    {
        if (string.IsNullOrEmpty(afSig)) return null;
        int bp = afSig.IndexOf(";bp:", StringComparison.Ordinal);
        var head = bp >= 0 ? afSig[..bp] : afSig;
        return head.StartsWith("af:", StringComparison.Ordinal) && head.Length > 3 ? head : null;
    }

    public static string Short(string? sig)
    {
        if (string.IsNullOrEmpty(sig)) return "-";
        return sig.Length <= 110 ? sig : sig[..107] + "...";
    }
}

internal sealed class MapFingerprintEntry
{
    public string MapId { get; set; } = "";
    public string? Info { get; set; }
    public string? Airfield { get; set; }
    public string? Runway { get; set; }
    public int Hits { get; set; } = 1;
}

/// <summary>
/// Learned fingerprints as a list of ENTRIES, not global single-value maps.  One map may own many
/// entries (different modes/missions have different airport/bombing layouts, and the same map_info
/// grid can be shared by several maps).  Lookup uses combinations:
///   exact airfield layout  ->  runway-only layout  ->  info signature only when unambiguous.
/// Entries with a shared info signature are kept (so their airfield pair still resolves) but the
/// info component alone is marked ambiguous and never used to guess.
/// </summary>
internal sealed class MapSignatureStore
{
    private readonly string _path;
    private readonly Log _log;
    private readonly List<MapFingerprintEntry> _entries = new();
    private readonly HashSet<string> _knownAmbiguousInfo = new(StringComparer.Ordinal);

    /// <summary>Distinct learned maps (one map may have several fingerprint entries).</summary>
    public int Count => _entries.Select(e => e.MapId).Distinct(StringComparer.OrdinalIgnoreCase).Count();
    public int EntryCount => _entries.Count;

    private MapSignatureStore(string path, Log log)
    {
        _path = path; _log = log;
    }

    public static MapSignatureStore Load(string terrainRoot, Log log)
    {
        string path = Path.Combine(Path.GetFullPath(terrainRoot), "map-signatures.json");
        var s = new MapSignatureStore(path, log);
        try
        {
            if (!File.Exists(path)) return s;
            var root = JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
            if (root is null) return s;
            bool migrationNeeded = false;
            if (root["ambiguous"] is JsonArray ja)
                foreach (var n in ja)
                    if (n is JsonValue jv && jv.TryGetValue<string>(out var info) && !string.IsNullOrWhiteSpace(info))
                        s._knownAmbiguousInfo.Add(info);
            if (root["entries"] is JsonArray arr)
            {
                foreach (var n in arr)
                {
                    if (n is not JsonObject o) continue;
                    string map = o["mapId"] is JsonValue mv && mv.TryGetValue<string>(out var m) ? m : "";
                    if (string.IsNullOrWhiteSpace(map)) continue;
                    string? info = o["info"] is JsonValue iv && iv.TryGetValue<string>(out var i) ? i : null;
                    string? af = o["airfield"] is JsonValue av && av.TryGetValue<string>(out var a) ? a : null;
                    string? rw = o["runway"] is JsonValue rv && rv.TryGetValue<string>(out var r) ? r : null;
                    int hits = o["hits"] is JsonValue hv && hv.TryGetValue<int>(out var h) ? Math.Max(1, h) : 1;
                    s.AddEntry(new MapFingerprintEntry { MapId = map.Trim(), Info = info, Airfield = af, Runway = rw, Hits = hits });
                }
            }
            else
            {
                // v1 flat tables -> per-map single-component entries (multiple entries per map allowed).
                migrationNeeded = true;
                if (root["airfields"] is JsonObject sa)
                    foreach (var kv in sa)
                        if (kv.Value is JsonValue jv && jv.TryGetValue<string>(out var map) && !string.IsNullOrWhiteSpace(map))
                            s.AddEntry(new MapFingerprintEntry { MapId = map, Airfield = kv.Key, Runway = MapFingerprint.RunwaySignature(kv.Key) });
                if (root["signatures"] is JsonObject si)
                    foreach (var kv in si)
                        if (kv.Value is JsonValue jv && jv.TryGetValue<string>(out var map) && !string.IsNullOrWhiteSpace(map))
                            s.AddEntry(new MapFingerprintEntry { MapId = map, Info = kv.Key });
            }
            if (migrationNeeded)
            {
                s.Save();
                log.Info($"map-signatures.json migrated to v2 entries ({s.EntryCount} entries / {s.Count} maps)");
            }
        }
        catch (Exception ex) { log.Info("map-signatures.json unreadable: " + ex.Message); }
        return s;
    }

    private void AddEntry(MapFingerprintEntry e)
    {
        e.MapId = e.MapId.Trim();
        if (string.IsNullOrWhiteSpace(e.MapId)) return;
        e.Info = string.IsNullOrWhiteSpace(e.Info) ? null : e.Info;
        e.Airfield = string.IsNullOrWhiteSpace(e.Airfield) ? null : e.Airfield;
        e.Runway = e.Runway ?? MapFingerprint.RunwaySignature(e.Airfield);
        if (string.IsNullOrWhiteSpace(e.Runway)) e.Runway = null;
        // same map + same info + same airfield = duplicate observation -> bump hits
        var dup = _entries.FirstOrDefault(x => x.MapId.Equals(e.MapId, StringComparison.OrdinalIgnoreCase)
            && x.Info == e.Info && x.Airfield == e.Airfield);
        if (dup is not null) { dup.Hits += Math.Max(1, e.Hits); return; }
        _entries.Add(e);
    }

    /// <summary>Resolve a live fingerprint.  Returns null when unknown or genuinely ambiguous
    /// (never guess between two different maps).</summary>
    public string? Lookup(string? infoSig, string? afSig)
    {
        infoSig = string.IsNullOrWhiteSpace(infoSig) ? null : infoSig;
        afSig = string.IsNullOrWhiteSpace(afSig) ? null : afSig;
        if (afSig is not null)
        {
            var hits = _entries.Where(e => e.Airfield == afSig).ToList();
            if (hits.Count == 0 && MapFingerprint.RunwaySignature(afSig) is { } rw)
                hits = _entries.Where(e => e.Runway == rw).ToList();
            if (hits.Count > 0)
                return Pick(hits, infoSig);
            // An airport/bombing layout was present but matches no learned layout.  Different
            // modes of the same map have different layouts, and map_info grids collide across
            // maps: trust the layout, wait for a manual pick / match-end learning instead of
            // guessing from info (which loaded a wrong high-mountain map and gave AGL -210 m).
            return null;
        }
        // Info alone (only when map_obj has no airport/bombing layout at all) is the weakest
        // signal: usable only when not known-ambiguous and all entries carrying it agree.
        if (infoSig is null || _knownAmbiguousInfo.Contains(infoSig)) return null;
        var infoHits = _entries.Where(e => e.Info == infoSig).ToList();
        if (infoHits.Count == 0) return null;
        return infoHits.Select(e => e.MapId).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 1
            ? infoHits[0].MapId : null;
    }

    /// <summary>
    /// Safety for manual picks: returns another map id when the live layout (or, with no layout, the
    /// info-only signature) is already learned for a DIFFERENT map.  In that case the manual pick
    /// must not be bound to the current signature — otherwise switching maps while a manual
    /// override is still active would poison the learned fingerprints (observed 2026-12-26:
    /// air_afghan got air_grand_canyon's layout, then auto lookup picked the wrong map).
    /// Returns null when binding the manual pick is safe (matches only this map, or is a new layout).
    /// </summary>
    public string? ConflictMap(string? infoSig, string? afSig, string mapId)
    {
        mapId = (mapId ?? "").Trim();
        if (afSig is not null)
        {
            var hits = _entries.Where(e => e.Airfield == afSig).ToList();
            if (hits.Count == 0 && MapFingerprint.RunwaySignature(afSig) is { } rw)
                hits = _entries.Where(e => e.Runway == rw).ToList();
            if (hits.Count > 0)
            {
                var other = hits.Select(e => e.MapId)
                    .FirstOrDefault(m => !m.Equals(mapId, StringComparison.OrdinalIgnoreCase));
                if (other is not null) return other;
                return null; // layout already belongs only to this map: safe
            }
            return null; // layout unknown: manual pick is allowed to teach it (new mode/layout)
        }
        if (infoSig is null) return null;
        var maps = _entries.Where(e => e.Info == infoSig)
            .Select(e => e.MapId).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (maps.Count > 0 && maps.All(m => !m.Equals(mapId, StringComparison.OrdinalIgnoreCase)))
            return maps[0];
        return null;
    }

    private static string? Pick(List<MapFingerprintEntry> hits, string? infoSig)
    {
        static string? One(IEnumerable<MapFingerprintEntry> hs)
        {
            var maps = hs.Select(e => e.MapId).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            return maps.Count == 1 ? maps[0] : null;
        }
        var m = One(hits);
        if (m is not null) return m;
        if (infoSig is not null)
        {
            var filtered = hits.Where(e => e.Info == infoSig).ToList();
            if (filtered.Count > 0) return One(filtered);
        }
        return null;
    }

    /// <summary>Learn one fingerprint set for mapId.  Same map may accumulate many entries
    /// (different modes/layouts).  Returns true when something changed.</summary>
    public bool Bind(string? infoSig, string? afSig, string mapId)
    {
        mapId = (mapId ?? "").Trim();
        if (mapId.Length == 0) return false;
        infoSig = string.IsNullOrWhiteSpace(infoSig) ? null : infoSig;
        afSig = string.IsNullOrWhiteSpace(afSig) ? null : afSig;
        string? rw = MapFingerprint.RunwaySignature(afSig);
        bool changed = false;

        // 1) exact same combination already learned?
        MapFingerprintEntry? hit = infoSig is not null && afSig is not null
            ? _entries.FirstOrDefault(e => e.Info == infoSig && e.Airfield == afSig)
            : infoSig is not null
                ? _entries.FirstOrDefault(e => e.Info == infoSig && e.Airfield is null)
                : afSig is not null
                    ? _entries.FirstOrDefault(e => e.Airfield == afSig && e.Info is null)
                    : null;
        if (hit is not null)
        {
            if (!hit.MapId.Equals(mapId, StringComparison.OrdinalIgnoreCase))
            {
                _log.Info($"fingerprint correction: {MapFingerprint.Short(infoSig)} / {MapFingerprint.Short(afSig)} '{hit.MapId}' -> '{mapId}'");
                hit.MapId = mapId; changed = true;
            }
            hit.Hits++;
            return changed;
        }

        // 2) upgrade a legacy single-component entry of the same map (e.g. af-only -> info+af pair)
        if (infoSig is not null && afSig is not null)
        {
            var up = _entries.FirstOrDefault(e => e.MapId.Equals(mapId, StringComparison.OrdinalIgnoreCase) && e.Airfield == afSig && e.Info is null)
                  ?? _entries.FirstOrDefault(e => e.MapId.Equals(mapId, StringComparison.OrdinalIgnoreCase) && e.Info == infoSig && e.Airfield is null);
            if (up is not null)
            {
                up.Info = infoSig; up.Airfield = afSig; up.Runway = rw; up.Hits++;
                return true;
            }
        }

        // 3) otherwise add a new fingerprint set for this map (multi-mode / multi-layout support)
        _entries.Add(new MapFingerprintEntry { MapId = mapId, Info = infoSig, Airfield = afSig, Runway = rw, Hits = 1 });
        return true;
    }

    /// <summary>Clear entries for the current live signature (manual auto/override).</summary>
    public bool Unbind(string? infoSig, string? afSig)
    {
        infoSig = string.IsNullOrWhiteSpace(infoSig) ? null : infoSig;
        afSig = string.IsNullOrWhiteSpace(afSig) ? null : afSig;
        string? rw = MapFingerprint.RunwaySignature(afSig);
        int before = _entries.Count;
        _entries.RemoveAll(e =>
            (infoSig is not null && e.Info == infoSig && e.Airfield is null)
            || (afSig is not null && e.Airfield == afSig)
            || (afSig is not null && rw is not null && e.Runway == rw));
        return _entries.Count != before;
    }

    /// <summary>Invalid terrain sample: remove only the binding(s) for THIS signature that point to
    /// the suspect map; other layouts/modes of the same map stay learned.  Returns true if removed.</summary>
    public bool Invalidate(string? infoSig, string? afSig, string mapId)
    {
        infoSig = string.IsNullOrWhiteSpace(infoSig) ? null : infoSig;
        afSig = string.IsNullOrWhiteSpace(afSig) ? null : afSig;
        string? rw = MapFingerprint.RunwaySignature(afSig);
        int before = _entries.Count;
        bool IsMap(MapFingerprintEntry e) => e.MapId.Equals(mapId, StringComparison.OrdinalIgnoreCase);
        bool removed = false;
        if (infoSig is not null && afSig is not null)
        {
            int n = _entries.RemoveAll(e => IsMap(e) && e.Info == infoSig && e.Airfield == afSig);
            removed |= n > 0;
        }
        if (!removed && afSig is not null)
        {
            int n = _entries.RemoveAll(e => IsMap(e) && e.Airfield == afSig);
            removed |= n > 0;
        }
        if (!removed && rw is not null)
        {
            int n = _entries.RemoveAll(e => IsMap(e) && e.Runway == rw);
            removed |= n > 0;
        }
        if (!removed && infoSig is not null)
        {
            int n = _entries.RemoveAll(e => IsMap(e) && e.Info == infoSig && e.Airfield is null);
            removed |= n > 0;
        }
        return _entries.Count != before;
    }

    public void Save()
    {
        try
        {
            var dir = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            // Derive v1-compatible tables for older readers / --list; only unambiguous values.
            var byInfo = new Dictionary<string, string>(StringComparer.Ordinal);
            var byAf = new Dictionary<string, string>(StringComparer.Ordinal);
            var byRw = new Dictionary<string, string>(StringComparer.Ordinal);
            var ambiguous = new HashSet<string>(_knownAmbiguousInfo, StringComparer.Ordinal);
            foreach (var g in _entries.Where(e => e.Info is not null).GroupBy(e => e.Info!, StringComparer.Ordinal))
            {
                var maps = g.Select(e => e.MapId).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if (maps.Count == 1 && !ambiguous.Contains(g.Key)) byInfo[g.Key] = maps[0];
                else ambiguous.Add(g.Key);
            }
            foreach (var g in _entries.Where(e => e.Airfield is not null).GroupBy(e => e.Airfield!, StringComparer.Ordinal))
            {
                var maps = g.Select(e => e.MapId).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if (maps.Count == 1) byAf[g.Key] = maps[0];
            }
            foreach (var g in _entries.Where(e => e.Runway is not null).GroupBy(e => e.Runway!, StringComparer.Ordinal))
            {
                var maps = g.Select(e => e.MapId).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if (maps.Count == 1) byRw[g.Key] = maps[0];
            }
            var entriesJson = new JsonArray();
            foreach (var e in _entries.OrderBy(e => e.MapId, StringComparer.OrdinalIgnoreCase)
                         .ThenBy(e => e.Info, StringComparer.Ordinal).ThenBy(e => e.Airfield, StringComparer.Ordinal))
            {
                var o = new JsonObject { ["mapId"] = e.MapId };
                if (e.Info is not null) o["info"] = e.Info;
                if (e.Airfield is not null) o["airfield"] = e.Airfield;
                if (e.Runway is not null) o["runway"] = e.Runway;
                o["hits"] = e.Hits;
                entriesJson.Add(o);
            }
            var root = new JsonObject
            {
                ["version"] = 2,
                ["note"] = "Learned fingerprint sets: one map may have several entries (modes/layouts); info is weakest, airport layout/runway decides. Local only; no game assets.",
                ["updatedUtc"] = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                ["entries"] = entriesJson,
                ["signatures"] = ToJson(byInfo),
                ["airfields"] = ToJson(byAf),
                ["runways"] = ToJson(byRw),
                ["ambiguous"] = new JsonArray(ambiguous.OrderBy(x => x, StringComparer.Ordinal).Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()),
            };
            string tmp = _path + ".tmp";
            File.WriteAllText(tmp, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + Environment.NewLine);
            File.Move(tmp, _path, overwrite: true);
        }
        catch (Exception ex) { _log.Info("could not save map-signatures.json: " + ex.Message); }
    }

    private static JsonObject ToJson(Dictionary<string, string> d)
    {
        var o = new JsonObject();
        foreach (var kv in d.OrderBy(k => k.Key, StringComparer.Ordinal)) o[kv.Key] = kv.Value;
        return o;
    }
}
