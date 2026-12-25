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
        return head.StartsWith("af:", StringComparison.Ordinal) && head.Length > 5 ? head : null;
    }

    public static string Short(string? sig)
    {
        if (string.IsNullOrEmpty(sig)) return "-";
        return sig.Length <= 110 ? sig : sig[..107] + "...";
    }
}

internal sealed class MapSignatureStore
{
    private readonly string _path;
    private readonly Log _log;
    private readonly Dictionary<string, string> _byInfo = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _byAirfield = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _byRunway = new(StringComparer.Ordinal);
    private readonly HashSet<string> _ambiguousInfo = new(StringComparer.Ordinal);

    /// <summary>Distinct learned maps (an entry usually exists in both the info and airfield tables).</summary>
    public int Count => _byInfo.Values.Concat(_byAirfield.Values).Concat(_byRunway.Values)
        .Distinct(StringComparer.OrdinalIgnoreCase).Count();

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
            if (root["signatures"] is JsonObject si)
                foreach (var kv in si)
                    if (kv.Value is JsonValue jv && jv.TryGetValue<string>(out var map) && !string.IsNullOrWhiteSpace(map))
                        s._byInfo[kv.Key] = map;
            if (root["airfields"] is JsonObject sa)
                foreach (var kv in sa)
                    if (kv.Value is JsonValue jv && jv.TryGetValue<string>(out var map) && !string.IsNullOrWhiteSpace(map))
                        s._byAirfield[kv.Key] = map;
            if (root["runways"] is JsonObject sr)
                foreach (var kv in sr)
                    if (kv.Value is JsonValue jv && jv.TryGetValue<string>(out var map) && !string.IsNullOrWhiteSpace(map))
                        s._byRunway[kv.Key] = map;
            if (s._byRunway.Count == 0)
                foreach (var (afSig, map) in s._byAirfield)
                    if (MapFingerprint.RunwaySignature(afSig) is { } rw) s._byRunway[rw] = map;
            if (root["ambiguous"] is JsonArray ja)
                foreach (var n in ja)
                    if (n is JsonValue jv && jv.TryGetValue<string>(out var info) && !string.IsNullOrWhiteSpace(info))
                        s._ambiguousInfo.Add(info);
            foreach (var info in s._ambiguousInfo) s._byInfo.Remove(info);
        }
        catch (Exception ex) { log.Info("map-signatures.json unreadable: " + ex.Message); }
        return s;
    }

    /// <summary>Resolve a map from the live fingerprint.  Priority:
    /// 1) exact airfield+bombing signature; 2) runway-only signature (bombing points may vary per mission);
    /// 3) info signature only when it is unambiguous.  A shared map_info grid (e.g. several maps report
    /// grid_size=131144.1) must never override the runway layout — that caused a wrong high-mountain
    /// map to be loaded for Spain and produced negative terrain AGL.</summary>
    public string? Lookup(string? infoSig, string? afSig)
    {
        if (!string.IsNullOrEmpty(afSig))
        {
            if (_byAirfield.TryGetValue(afSig!, out var m1)) return m1;
            if (MapFingerprint.RunwaySignature(afSig) is { } rw && _byRunway.TryGetValue(rw, out var m2)) return m2;
        }
        if (!string.IsNullOrEmpty(infoSig) && !_ambiguousInfo.Contains(infoSig!)
            && _byInfo.TryGetValue(infoSig!, out var m3)) return m3;
        return null;
    }

    /// <summary>Bind the live signature to a map id.  Airfield/runway signatures win; an info
    /// signature already bound to a DIFFERENT map is marked ambiguous (never overwritten silently).</summary>
    public bool Bind(string? infoSig, string? afSig, string mapId)
    {
        bool changed = false;
        if (!string.IsNullOrEmpty(afSig))
        {
            if (!(_byAirfield.TryGetValue(afSig!, out var b) && b == mapId)) { _byAirfield[afSig!] = mapId; changed = true; }
            if (MapFingerprint.RunwaySignature(afSig) is { } rw && !(_byRunway.TryGetValue(rw, out var r) && r == mapId))
            { _byRunway[rw] = mapId; changed = true; }
        }
        if (!string.IsNullOrEmpty(infoSig))
        {
            if (_ambiguousInfo.Contains(infoSig!)) { /* known shared map_info: stay ambiguous */ }
            else if (!_byInfo.TryGetValue(infoSig!, out var a)) { _byInfo[infoSig!] = mapId; changed = true; }
            else if (a != mapId)
            {
                _byInfo.Remove(infoSig!); _ambiguousInfo.Add(infoSig!); changed = true;
                _log.Info($"info signature collision ({MapFingerprint.Short(infoSig)}) between '{a}' and '{mapId}' — marked ambiguous; runway layout decides");
            }
        }
        return changed;
    }

    public bool Unbind(string? infoSig, string? afSig)
    {
        bool changed = false;
        if (!string.IsNullOrEmpty(infoSig))
        {
            if (_byInfo.Remove(infoSig!)) changed = true;
            if (_ambiguousInfo.Remove(infoSig!)) changed = true;
        }
        if (!string.IsNullOrEmpty(afSig))
        {
            if (_byAirfield.Remove(afSig!)) changed = true;
            if (MapFingerprint.RunwaySignature(afSig) is { } rw && _byRunway.Remove(rw)) changed = true;
        }
        return changed;
    }

    /// <summary>Invalid terrain sample for this signature: drop bindings that point at the suspect
    /// map so the next poll re-evaluates (unknown → invalid feed; the next finished battle re-learns
    /// the true map id from the replay header).  Returns true when something was removed.</summary>
    public bool Invalidate(string? infoSig, string? afSig, string mapId)
    {
        bool changed = false;
        if (!string.IsNullOrEmpty(infoSig) && _byInfo.TryGetValue(infoSig!, out var a) && a == mapId)
        { _byInfo.Remove(infoSig!); changed = true; }
        if (!string.IsNullOrEmpty(afSig))
        {
            if (_byAirfield.TryGetValue(afSig!, out var b) && b == mapId) { _byAirfield.Remove(afSig!); changed = true; }
            if (MapFingerprint.RunwaySignature(afSig) is { } rw && _byRunway.TryGetValue(rw, out var r) && r == mapId)
            { _byRunway.Remove(rw); changed = true; }
        }
        return changed;
    }

    public void Save()
    {
        try
        {
            var dir = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var root = new JsonObject
            {
                ["version"] = 1,
                ["note"] = "Learned map_info/map_obj fingerprints -> map id. Local only; no game assets.",
                ["updatedUtc"] = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                ["signatures"] = ToJson(_byInfo),
                ["airfields"] = ToJson(_byAirfield),
                ["runways"] = ToJson(_byRunway),
                ["ambiguous"] = new JsonArray(_ambiguousInfo.OrderBy(x => x, StringComparer.Ordinal).Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()),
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
