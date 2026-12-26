// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using System.Text.Json;
using WtHud.Hud;

namespace WtHud.Telemetry;

/// <summary>One status frame written by the optional offline-map companion program.</summary>
public sealed record AglFeedSample(
    bool Valid,
    DateTime UpdatedUtc,
    string MapId,
    string Aircraft,
    double? TerrainElevationM,
    double? TerrainAglM,
    TerrainImpactProfile? Impact = null)
{
    /// <summary>Own-ship normalised map position reported by OfflineMap for this poll.</summary>
    public double? X { get; init; }
    public double? Y { get; init; }
    /// <summary>Live /map_info.json fingerprint (same format as terrain/map-signatures.json).</summary>
    public string InfoSignature { get; init; } = "";
    /// <summary>Live /map_obj.json airfield+bombing layout fingerprint.</summary>
    public string AirfieldSignature { get; init; } = "";
}

/// <summary>
/// Reads the optional offline-map module's local feed file (<c>agl-feed.json</c> in the WtHud
/// data directory, or <c>WTHUD_AGL_FEED</c>).  The base HUD contains no terrain decoding or
/// game-file access: without the companion program (or when the feed is stale) everything here
/// simply reports "no data" and the HUD behaves exactly as before.
/// </summary>
public sealed class AglFeedReader : IDisposable
{
    public const string FileName = "agl-feed.json";
    private const double StaleAfterSeconds = 2.0;

    public string FeedPath { get; }

    private readonly CancellationTokenSource _cts = new();
    private volatile AglFeedSample? _latest;
    private Thread? _thread;

    public AglFeedReader(string? feedPath = null)
    {
        FeedPath = feedPath
                   ?? Environment.GetEnvironmentVariable("WTHUD_AGL_FEED")
                   ?? Path.Combine(WtHud.AppPaths.DataDirectory, FileName);
    }

    public void Start()
    {
        if (_thread != null) return;
        _thread = new Thread(() => Loop(_cts.Token))
        {
            IsBackground = true,
            Name = "WtHud.AglFeed",
        };
        _thread.Start();
    }

    /// <summary>Latest valid and fresh sample, or null (module absent / stale / game not in a match).</summary>
    public AglFeedSample? Current
    {
        get
        {
            var s = _latest;
            if (s is null || !s.Valid) return null;
            double age = (DateTime.UtcNow - s.UpdatedUtc).TotalSeconds;
            return age >= -5.0 && age <= StaleAfterSeconds ? s : null;
        }
    }

    private void Loop(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                _latest = ReadOnce(FeedPath);
            }
            catch
            {
                // Keep the previous value; Current() ages it out after StaleAfterSeconds.
            }
            try { _cts.Token.WaitHandle.WaitOne(200); }
            catch { return; }
        }
    }

    private static AglFeedSample? ReadOnce(string path)
    {
        if (!File.Exists(path)) return null;
        return ParseSample(File.ReadAllText(path));
    }

    /// <summary>Parse one agl-feed.json payload (camelCase keys); exposed for self-tests.</summary>
    internal static AglFeedSample? ParseSample(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var r = doc.RootElement;
            if (r.ValueKind != JsonValueKind.Object) return null;
            bool valid = r.TryGetProperty("valid", out var v) && v.ValueKind == JsonValueKind.True;
            if (!valid) return new AglFeedSample(false, DateTime.UtcNow, "", "", null, null);
            if (!r.TryGetProperty("updatedUtc", out var ut)
                || !DateTime.TryParse(ut.GetString(), CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var updated))
                return null;
            string mapId = r.TryGetProperty("mapId", out var mi) ? mi.GetString() ?? "" : "";
            string aircraft = r.TryGetProperty("aircraft", out var ac) ? ac.GetString() ?? "" : "";
            double? elev = ReadNullableNumber(r, "terrainElevationM");
            double? agl = ReadNullableNumber(r, "terrainAglM");
            // Never accept an impossible terrain sample as a radar-altitude source: a wrong map
            // selection can produce negative AGL (e.g. -2034 m), which must fall back to the real
            // radio altimeter / Missing instead of showing a negative radar height or firing PULL UP.
            if (string.IsNullOrWhiteSpace(mapId)) return new AglFeedSample(false, DateTime.UtcNow, "", "", null, null);
            if (agl is double a && (a < 0 || a > 50000)) return new AglFeedSample(false, DateTime.UtcNow, "", "", null, null);
            if (elev is double e && (e < -12000 || e > 12000)) return new AglFeedSample(false, DateTime.UtcNow, "", "", null, null);
            return new AglFeedSample(true, updated, mapId, aircraft, elev, agl, ParseImpact(r))
            {
                X = ReadNullableNumber(r, "x"),
                Y = ReadNullableNumber(r, "y"),
                InfoSignature = r.TryGetProperty("infoSig", out var isig) && isig.ValueKind == JsonValueKind.String
                    ? isig.GetString() ?? "" : "",
                AirfieldSignature = r.TryGetProperty("afSig", out var asig) && asig.ValueKind == JsonValueKind.String
                    ? asig.GetString() ?? "" : "",
            };
        }
        catch (JsonException) { return null; }
    }

    /// <summary>
    /// Parse the optional forward-impact profile written by WtHud.OfflineMap:
    /// <c>{"impact":{"valid":true,"dtS":0.25,"aglM":[...],...}}</c>.  Missing / malformed /
    /// invalid means "no prediction" (never a fabricated alert).
    /// </summary>
    internal static TerrainImpactProfile? ParseImpact(JsonElement root)
    {
        if (!root.TryGetProperty("impact", out var it) || it.ValueKind != JsonValueKind.Object) return null;
        bool valid = it.TryGetProperty("valid", out var vv) && vv.ValueKind == JsonValueKind.True;
        string error = it.TryGetProperty("error", out var er) && er.ValueKind == JsonValueKind.String
            ? er.GetString() ?? "" : "";
        if (!valid) return new TerrainImpactProfile { Valid = false, Error = error };
        if (!it.TryGetProperty("dtS", out var dtv) || !dtv.TryGetDouble(out double dt) || !double.IsFinite(dt) || dt < 0.05 || dt > 2.0)
            return new TerrainImpactProfile { Valid = false, Error = "bad dtS" };
        if (!it.TryGetProperty("aglM", out var arr) || arr.ValueKind != JsonValueKind.Array) return null;
        int len = arr.GetArrayLength();
        if (len < 2 || len > 400) return new TerrainImpactProfile { Valid = false, Error = "bad aglM length" };
        var agl = new double[len];
        for (int i = 0; i < len; i++)
        {
            if (!arr[i].TryGetDouble(out double a) || !double.IsFinite(a) || a < -5000 || a > 60000)
                return new TerrainImpactProfile { Valid = false, Error = "bad aglM sample" };
            agl[i] = a;
        }
        double? track = it.TryGetProperty("trackDeg", out var td) && td.TryGetDouble(out double tdv) && double.IsFinite(tdv) ? tdv : null;
        double? gs = it.TryGetProperty("groundSpeedMs", out var gd) && gd.TryGetDouble(out double gdv) && double.IsFinite(gdv) ? gdv : null;
        double? tasKmh = it.TryGetProperty("tasKmh", out var tv) && tv.TryGetDouble(out double tvd)
                         && double.IsFinite(tvd) && tvd > 0 && tvd <= 5000 ? tvd : null;
        double horizon = it.TryGetProperty("horizonS", out var hv) && hv.TryGetDouble(out double hdv) && double.IsFinite(hdv)
            ? hdv : (len - 1) * dt;
        bool truncated = it.TryGetProperty("truncated", out var trv) && trv.ValueKind == JsonValueKind.True;
        string method = it.TryGetProperty("method", out var mv) && mv.ValueKind == JsonValueKind.String
            ? mv.GetString() ?? "straight-vector" : "straight-vector";
        return new TerrainImpactProfile
        {
            Valid = true, Method = method, DtS = dt, HorizonS = horizon,
            TrackDeg = track, GroundSpeedMs = gs, TasKmh = tasKmh, Truncated = truncated, AglM = agl,
        };
    }

    private static double? ReadNullableNumber(JsonElement r, string name)
    {
        if (!r.TryGetProperty(name, out var p) || p.ValueKind != JsonValueKind.Number) return null;
        return p.TryGetDouble(out var d) && double.IsFinite(d) ? d : null;
    }

    public void Dispose()
    {
        _cts.Cancel();
        try { _thread?.Join(500); } catch { }
        _cts.Dispose();
    }
}
