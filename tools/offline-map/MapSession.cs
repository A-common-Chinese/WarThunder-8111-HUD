// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.
//
// Per-process map-pool selection for WtHud.OfflineMap.
//
// IMPORTANT (observed 2026-12-22): %TEMP%\__temp<aces pid>.wrpl is created at battle start but
// its header only changes to the just-finished battle's map at match end.  Every match was thus
// labelled as the previous map when using it directly.  It is now used ONLY to label the
// just-ended match for learning; live selection uses the learned map_info/map_obj fingerprint
// (MapSignatures.cs), with manual override (offline-map.json / Ctrl+Alt+M / --map) as fallback.

using System.Globalization;
using System.Text.Json;

namespace WtHud.OfflineMap;

internal sealed class MapSession
{
    private readonly string _dataDir, _terrainRoot;
    private readonly TerrainPool _pool;
    private readonly Log _log;
    private readonly bool _forcedByCli;
    private readonly MapSignatureStore _sigs;
    private OfflineMapConfig _cfg;

    private TerrainStore? _terrain;
    private string? _loadedMap;
    private string? _lastRequested;
    private Task<ConversionResult>? _convertTask;
    private CancellationTokenSource? _convertCts;
    private string? _convertingMap;
    private string? _failedMap;
    private DateTime _failedAt;
    private DateTime _convertStarted;
    // Auto re-evaluation debounce: a single noisy sample (e.g. AGL -0.1 m on the runway) must
    // not wipe a legitimate learned binding; require several consecutive invalid samples.
    private const double NegativeAglToleranceM = 30.0;
    private const int AutoInvalidateConsecutive = 3;
    private string? _suspectMap;
    private int _suspectCount;
    private DateTime _suspectSinceUtc;
    private DateTime _poolRefreshedAt = DateTime.MinValue;

    private string? _infoSig, _afSig;                 // latest observed signatures
    private string? _matchInfoSig, _matchAfSig;       // signature observed during the active match
    private string? _lastTempHeader;
    private bool _tempInit;
    private readonly HashSet<string> _boundNoted = new(StringComparer.Ordinal);
    private DateTime _lastUnknownLogAt;

    public MapSession(OfflineMapConfig cfg, string dataDir, string terrainRoot, TerrainPool pool, Log log, bool forcedByCli)
    {
        _cfg = cfg; _dataDir = dataDir; _terrainRoot = terrainRoot; _pool = pool; _log = log; _forcedByCli = forcedByCli;
        _sigs = MapSignatureStore.Load(terrainRoot, log);
        var mfdInit = MfdSelection.Read(dataDir);
        if (mfdInit.Present) _log.Info($"MFD terrain_map selection: {mfdInit.Value} (hud-variables.json)");
    }

    public bool ForcedByCli => _forcedByCli;
    public string ConfiguredMap => _cfg.Map;
    public string? LoadedMap => _loadedMap;
    public string LastRequestedMap => _lastRequested ?? _loadedMap ?? "";
    public string LastSource { get; private set; } = "waiting";
    public int LearnedCount => _sigs.Count;
    public string? LastInfoSignature => _infoSig;
    public string? LastAirdromeSignature => _afSig;

    /// <summary>Called when offline-map.json is edited externally (or by the hotkey); persists a
    /// manual choice as the learned binding for the current live signature.</summary>
    public void UpdateConfig(OfflineMapConfig cfg)
    {
        _cfg = cfg;
        if (MfdSelection.Read(_dataDir).Present)
        {
            _log.InfoOnce("offline-map.json map is ignored while the MFD terrain_map variable is present (hotkey syncs both)");
            return;
        }
        bool auto = cfg.Map.Equals("auto", StringComparison.OrdinalIgnoreCase);
        if (!auto && !_forcedByCli && (_infoSig is not null || _afSig is not null))
        {
            if (_sigs.Bind(_infoSig, _afSig, cfg.Map.Trim()))
            {
                _sigs.Save();
                _log.Info($"manual map '{cfg.Map.Trim()}' remembered for the current map signature (learned={_sigs.Count})");
            }
        }
    }

    public async Task<AglSample> PollAsync(HttpClient http, string api, bool allowAutoConvert)
    {
        // Pool refresh scans all cached maps (165+ dirs). 4 Hz was wasteful; 0.2 Hz is enough for
        // external conversions and an explicit Refresh after our own conversion keeps it prompt.
        if ((DateTime.UtcNow - _poolRefreshedAt).TotalSeconds >= 5.0)
        {
            _pool.Refresh();
            _poolRefreshedAt = DateTime.UtcNow;
        }
        // 1. Finish any background conversion started for a previous poll.
        if (_convertTask is not null && _convertTask.IsCompleted)
        {
            var task = _convertTask; string? map = _convertingMap;
            _convertTask = null; _convertingMap = null;
            ConversionResult res;
            try { res = await task; } catch (Exception ex) { res = new ConversionResult(false, -1, ex.Message); }
            _pool.Refresh();
            _poolRefreshedAt = DateTime.UtcNow;
            if (map is not null && res.Ok && _pool.Has(map))
            {
                _log.Info($"auto-convert finished for '{map}'; pool now has {_pool.Ids.Count} map(s)");
                _failedMap = null;
            }
            else if (map is not null)
            {
                _failedMap = map; _failedAt = DateTime.UtcNow;
                _log.Info($"auto-convert failed for '{map}' (exit={res.ExitCode}): {res.Summary}");
            }
        }

        // 2. Fetch the live API and build a live fingerprint.  state/indicators/map_obj/map_info are
        //    one coherent poll while in a match; map identity comes from map_info + map_obj (never
        //    the temp replay). Out of a match (state.valid=false) an idle fast path skips the other
        //    three endpoints and only keeps the temp-header learning (for the battle that just ended).
        var state = await GetJsonAsync(http, api + "/state");
        bool stateValid = state.TryGetProperty("valid", out var sv) && sv.ValueKind == JsonValueKind.True;
        double? h = TryNumber(state, "H, m");
        if (!stateValid)
        {
            LearnFromTempHeader();
            return AglSample.Invalid(_loadedMap ?? "", "not in a match (state invalid)", "", null);
        }
        var indicators = await GetJsonAsync(http, api + "/indicators");
        var mapObj = await GetJsonAsync(http, api + "/map_obj.json");
        var mapInfo = await GetJsonOptionalAsync(http, api + "/map_info.json");
        string aircraft = indicators.TryGetProperty("type", out var tv) ? tv.GetString() ?? "" : "";
        double? ralt = TryNumber(indicators, "radio_altitude");
        (double X, double Y)? self = FindPlayer(mapObj);
        bool inMatch = stateValid && h is not null && self is not null;

        string? infoSig = MapFingerprint.BuildInfoSignature(mapInfo);
        string? afSig = MapFingerprint.BuildAirfieldSignature(mapObj);
        if (infoSig is not null) _infoSig = infoSig;
        if (afSig is not null) _afSig = afSig;
        if (inMatch)
        {
            if (infoSig is not null) _matchInfoSig = infoSig;
            if (afSig is not null) _matchAfSig = afSig;
        }

        // 3. Learn: when the temp replay header changes, it now names the battle that JUST ended.
        //    Bind the live signature observed during that battle to its true map id.
        LearnFromTempHeader();

        // 4. Resolve which map this poll wants: manual override (CLI/MFD menu/config/hotkey) or learned signature.
        //    The incremental MFD menu writes hud-variables.json terrain_map and is authoritative while
        //    the variable exists; CLI/env --map still wins for the process.
        var mfd = MfdSelection.Read(_dataDir);
        bool auto;
        string? desired;
        if (_forcedByCli)
        {
            auto = _cfg.Map.Equals("auto", StringComparison.OrdinalIgnoreCase);
            desired = auto ? null : _cfg.Map.Trim();
        }
        else if (mfd.Present)
        {
            auto = mfd.Value.Equals("auto", StringComparison.OrdinalIgnoreCase);
            desired = auto ? null : mfd.Value.Trim();
        }
        else if (_cfg.Map.Equals("auto", StringComparison.OrdinalIgnoreCase)) { auto = true; desired = null; }
        else { auto = false; desired = _cfg.Map.Trim(); }

        string source;
        if (!auto)
        {
            source = _forcedByCli ? "manual-cli" : (mfd.Present ? "mfd-menu" : "manual");
            if (!_forcedByCli && inMatch && (infoSig is not null || afSig is not null))
            {
                var bindInfo = infoSig ?? _infoSig;
                var bindAf = afSig ?? _afSig;
                // Do NOT remember a manual pick when the live layout already belongs to another
                // learned map: a manual override left active across a map switch used to poison
                // map-signatures.json (wrong map kept being auto-selected afterwards).
                string? conflict = _sigs.ConflictMap(bindInfo, bindAf, desired!);
                if (conflict is not null)
                {
                    _log.InfoOnce($"manual map '{desired}' NOT remembered: current layout matches learned map '{conflict}' — choose '{conflict}' or 自动识别");
                }
                else if (_sigs.Bind(bindInfo, bindAf, desired!))
                {
                    _sigs.Save();
                    _log.Info($"manual map '{desired}' remembered for the current map signature (learned={_sigs.Count})");
                }
            }
        }
        else
        {
            string? learned = _sigs.Lookup(infoSig, afSig);
            if (learned is null)
            {
                _lastRequested = "";
                LastSource = "unknown";
                string why = inMatch
                    ? $"unknown map fingerprint — press Ctrl+Alt+M to pick the current map (it will be remembered), " +
                      $"or edit offline-map.json map. info={MapFingerprint.Short(infoSig)} af={MapFingerprint.Short(afSig)}"
                    : "waiting for match map fingerprint (not in a battle yet)";
                // Don't spam once per poll while a new mode/layout is unlearned; at most every 30 s.
                var nowUtc = DateTime.UtcNow;
                if (_lastUnknownLogAt == default || (nowUtc - _lastUnknownLogAt).TotalSeconds > 30)
                {
                    _lastUnknownLogAt = nowUtc;
                    _log.Info("map id: " + why);
                }
                return AglSample.Invalid("", why, aircraft, ralt);
            }
            desired = learned;
            source = "learned-signature";
        }

        desired = desired!.Trim();
        _lastRequested = desired;
        LastSource = source;

        // 5. Load the cached raster, or trigger / report on-demand conversion (B).
        if (_loadedMap is null || !_loadedMap.Equals(desired, StringComparison.OrdinalIgnoreCase))
        {
            string? cachedId = _pool.Resolve(desired);
            // Throttled pool scan must not delay newly converted / manually picked maps:
            // on a miss, refresh immediately (but at most once per second while still missing).
            if (cachedId is null && (DateTime.UtcNow - _poolRefreshedAt).TotalSeconds >= 1.0)
            {
                _pool.Refresh();
                _poolRefreshedAt = DateTime.UtcNow;
                cachedId = _pool.Resolve(desired);
            }
            if (cachedId is not null)
            {
                try
                {
                    var store = TerrainStore.Load(_terrainRoot, cachedId, _log);
                    _terrain = store; _loadedMap = cachedId;
                    _failedMap = null;
                    _log.Info($"terrain map loaded: {cachedId} ({store.Width}x{store.Height}) source={source}");
                }
                catch (Exception ex)
                {
                    _terrain = null; _loadedMap = null;
                    _log.Info($"terrain load failed for '{cachedId}': {ex.Message}");
                    return AglSample.Invalid(desired, $"terrain load failed for '{cachedId}': {ex.Message}", aircraft, ralt);
                }
            }
            else
            {
                _terrain = null; _loadedMap = null;
                bool recentFailure = _failedMap is not null
                                     && _failedMap.Equals(desired, StringComparison.OrdinalIgnoreCase)
                                     && (DateTime.UtcNow - _failedAt).TotalSeconds < 60;
                bool configured = allowAutoConvert && auto && _cfg.AutoConvert && MapConverter.IsConfigured(_cfg);
                if (configured && !recentFailure)
                {
                    if (_convertingMap is null || !_convertingMap.Equals(desired, StringComparison.OrdinalIgnoreCase))
                    {
                        _convertCts?.Cancel();
                        _convertCts = new CancellationTokenSource();
                        _convertingMap = desired; _convertStarted = DateTime.UtcNow;
                        _log.Info($"terrain map '{desired}' not cached; starting on-demand conversion…");
                        _convertTask = MapConverter.RunAsync(_cfg, desired, _terrainRoot, _dataDir, _log, _convertCts.Token);
                        LastSource = "converting";
                    }
                    int elapsed = (int)(DateTime.UtcNow - _convertStarted).TotalSeconds;
                    return AglSample.Invalid(desired, $"converting terrain map '{desired}' ({elapsed}s)…", aircraft, ralt);
                }
                string why = recentFailure
                    ? $"auto-convert failed for '{desired}'; press Ctrl+Alt+M to pick a cached map or edit offline-map.json"
                    : $"terrain map '{desired}' not cached; run TerrainKit first-run / terrain_pool.py convert --ids {desired} before playing " +
                      $"(in-game auto-convert is off; Ctrl+Alt+M or the MFD menu can pick a cached map)";
                _log.InfoOnce("map missing: " + why);
                return AglSample.Invalid(desired, why, aircraft, ralt);
            }
        }

        // 6. Build the sample from the already-fetched 8111 payload.
        if (!inMatch)
        {
            string why = !stateValid ? "state invalid" : h is null ? "no H" : "no Player icon in map_obj (not in a match?)";
            _log.InfoOnce("waiting: " + why);
            return AglSample.Invalid(_terrain!.MapId, why, aircraft, ralt);
        }
        double elev = _terrain!.Sample(self!.Value.X, self.Value.Y);
        double height = h!.Value;
        double aglNow = height - elev;
        string? invalid = ValidateSample(self.Value.X, self.Value.Y, height, elev, aglNow, _terrain);
        if (invalid is not null)
        {
            string badMap = _terrain.MapId;
            LastSource = "invalid-sample";
            _lastRequested = badMap;
            string detail = $"terrain sample INVALID for map '{badMap}': {invalid} " +
                            $"(height={height:F1} m, terrain={elev:F1} m, agl={aglNow:F1} m, x={self.Value.X:F3}, y={self.Value.Y:F3})";
            _log.Info(detail);
            if (auto)
            {
                // Auto re-evaluation: never feed a physically impossible sample.  Drop the suspect
                // binding; the next poll resolves again from the live fingerprint (possibly another
                // candidate) and the match end re-learns the true map from the replay header.
                // Debounce: only clear after 3 consecutive invalid samples for the same map
                // (>=0.5 s); transient raster/datum noise must not destroy the binding.
                var nowInvalid = DateTime.UtcNow;
                if (!string.Equals(_suspectMap, badMap, StringComparison.OrdinalIgnoreCase))
                {
                    _suspectMap = badMap;
                    _suspectCount = 0;
                    _suspectSinceUtc = nowInvalid;
                }
                _suspectCount++;
                bool sustained = _suspectCount >= AutoInvalidateConsecutive
                                 && (nowInvalid - _suspectSinceUtc).TotalSeconds >= 0.5;
                if (sustained)
                {
                    bool removed = _sigs.Invalidate(infoSig ?? _infoSig, afSig ?? _afSig, badMap);
                    _suspectMap = null;
                    _suspectCount = 0;
                    if (removed)
                    {
                        _sigs.Save();
                        _log.Info($"auto re-evaluation: cleared suspect binding '{badMap}' after {AutoInvalidateConsecutive} invalid samples (learned={_sigs.Count}); " +
                                  "re-resolving next poll; HUD keeps real radio/Missing; match end will re-learn");
                    }
                    _loadedMap = null; _terrain = null;
                    return AglSample.Invalid("", detail +
                        "; map binding cleared for automatic re-evaluation — HUD uses real radio/Missing; " +
                        "pick another map via Ctrl+Alt+M / MFD menu or let the match end re-learn", aircraft, ralt);
                }
                return AglSample.Invalid("", detail +
                    $"; suspect sample {_suspectCount}/{AutoInvalidateConsecutive} — binding kept for re-check; HUD uses real radio/Missing", aircraft, ralt);
            }
            return AglSample.Invalid(badMap, detail +
                "; manual map rejected — choose another map or 自动识别", aircraft, ralt);
        }
        // Forward terrain-impact prediction (straight current flight vector): TAS + Vy from
        // /state, heading from /indicators compass, terrain sampled ahead from the same raster.
        // HUD applies the user's n (lead) and Δ (clearance) from hud-variables.json.
        // Radio altitude (normalised to metres) anchors AGL(0) to the measured clearance, so the
        // prediction follows relative terrain rise instead of the raster/baro absolute datum.
        double? tas = TryNumber(state, "TAS, km/h");
        if (tas is null) tas = TryNumber(state, "IAS, km/h");
        double? vy = TryNumber(state, "Vy, m/s");
        double? heading = TryNumber(indicators, "compass");
        double? radioAltM = ImpactPredictor.NormalizeRadioAltMeters(ralt, aglNow);
        var impact = ImpactPredictor.Build(self.Value.X, self.Value.Y, height, tas, vy, heading, _terrain!,
            radioAltM: radioAltM);
        _suspectMap = null; _suspectCount = 0;
        return new AglSample
        {
            Valid = true,
            UpdatedUtc = DateTime.UtcNow,
            MapId = _terrain.MapId,
            Aircraft = aircraft,
            X = self.Value.X,
            Y = self.Value.Y,
            HeightM = Math.Round(height, 1),
            TerrainElevationM = Math.Round(elev, 1),
            TerrainAglM = Math.Max(0.0, Math.Round(aglNow, 1)),
            RadioAltM = radioAltM is double r ? Math.Round(r, 1) : null,
            InfoSig = _infoSig,
            AfSig = _afSig,
            Source = "terrain",
            Impact = impact,
        };
    }

    /// <summary>
    /// Battle-end learning: when the temp replay header changes it names the battle that just
    /// ended; bind the last in-match fingerprint to it. Runs in both the full poll and the
    /// out-of-match idle fast path.
    /// </summary>
    private void LearnFromTempHeader()
    {
        string? tempHeader = MapLocator.DetectCurrentMapId();
        if (!_tempInit) { _tempInit = true; _lastTempHeader = tempHeader; }
        else if (!string.IsNullOrEmpty(tempHeader)
                 && !string.Equals(tempHeader, _lastTempHeader, StringComparison.OrdinalIgnoreCase))
        {
            _lastTempHeader = tempHeader;
            if (_matchInfoSig is not null || _matchAfSig is not null)
            {
                bool changed = _sigs.Bind(_matchInfoSig, _matchAfSig, tempHeader!);
                _sigs.Save();
                _log.Info($"learned map signature -> {tempHeader} from finished battle " +
                          $"(info={MapFingerprint.Short(_matchInfoSig)} af={MapFingerprint.Short(_matchAfSig)}; " +
                          $"{(changed ? "new" : "refreshed")}; learned={_sigs.Count})");
                _matchInfoSig = null; _matchAfSig = null;
            }
            else _log.Info($"battle ended -> {tempHeader} (no live signature observed; nothing to learn)");
        }
    }

    /// <summary>Reject physically impossible terrain samples instead of feeding negative radar
    /// height / PULL UP to the HUD.  A wrong high-mountain map over Spain produced agl=-2000 m;
    /// such samples must trigger auto re-evaluation, never a negative altimeter reading.</summary>
    private static string? ValidateSample(double x, double y, double height, double elev, double agl, TerrainStore terrain)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y)) return "non-finite map position";
        if (x < -0.02 || x > 1.02 || y < -0.02 || y > 1.02) return $"map position out of bounds ({x:F3},{y:F3})";
        if (!double.IsFinite(height)) return "non-finite altitude";
        if (height < -100 || height > 30000) return $"implausible altitude {height:F1} m";
        if (!double.IsFinite(elev)) return "non-finite terrain elevation";
        if (terrain.MinM is double mn && elev < mn - 250) return $"terrain elevation {elev:F1} m below raster range [{mn:F0}..{terrain.MaxM:F0}]";
        if (terrain.MaxM is double mx && elev > mx + 250) return $"terrain elevation {elev:F1} m above raster range [{terrain.MinM:F0}..{mx:F0}]";
        if (!double.IsFinite(agl)) return "non-finite AGL";
        // Raster quantization / airfield datum noise can produce small negative AGL near the
        // ground (observed -0.1 m on the runway).  Only a clearly wrong map is rejected; tiny
        // negatives are clamped to 0 when written to the feed.
        if (agl < -NegativeAglToleranceM)
            return $"negative terrain AGL {agl:F1} m (below -{NegativeAglToleranceM:F0} m tolerance)";
        if (agl > 50000) return $"implausible terrain AGL {agl:F1} m";
        return null;
    }

    /// <summary>Cycle manual override: auto -> cached maps (sorted) -> auto; persists offline-map.json.
    /// A picked map is remembered for the current live signature; selecting auto clears that binding.
    /// Only active when no CLI/env --map is forcing the map for this process.</summary>
    public void CycleMapOverride(Log log)
    {
        if (_forcedByCli) { log.Info("hotkey ignored: --map/WTHUD_TERRAIN_MAP fixes the map for this process"); return; }
        var values = new List<string> { "auto" };
        values.AddRange(_pool.Ids);
        int idx = values.FindIndex(v => v.Equals(_cfg.Map, StringComparison.OrdinalIgnoreCase));
        string next = values[(idx + 1) % values.Count];
        _cfg.Map = next;
        OfflineMapConfig.SaveMapOverride(_dataDir, next, log);
        // Keep the optional MFD menu (hud-variables.json terrain_map) in sync with the hotkey.
        bool wroteVar = MfdSelection.Write(_dataDir, next, log);
        if (next.Equals("auto", StringComparison.OrdinalIgnoreCase))
        {
            bool removed = _sigs.Unbind(_infoSig, _afSig);
            if (removed) _sigs.Save();
            log.Info($"hotkey: map override -> auto (saved; mfd var={wroteVar}); cleared learned binding for current signature={removed}");
        }
        else
        {
            bool bound = _sigs.Bind(_infoSig, _afSig, next);
            if (bound) _sigs.Save();
            log.Info($"hotkey: map override -> {next} (saved; mfd var={wroteVar}); remembered for current map signature={bound} (learned={_sigs.Count})");
        }
    }

    private static (double X, double Y)? FindPlayer(JsonElement mapObj)
    {
        if (mapObj.ValueKind != JsonValueKind.Array) return null;
        foreach (var e in mapObj.EnumerateArray())
        {
            if (e.TryGetProperty("type", out var tp) && tp.GetString() == "aircraft"
                && e.TryGetProperty("icon", out var ic) && ic.GetString() == "Player")
            {
                if (TryNumber(e, "x") is double x && TryNumber(e, "y") is double y) return (x, y);
                return null;
            }
        }
        return null;
    }

    private static async Task<JsonElement> GetJsonAsync(HttpClient http, string url)
    {
        using var resp = await http.GetAsync(url);
        resp.EnsureSuccessStatusCode();
        string text = await resp.Content.ReadAsStringAsync();
        if (string.IsNullOrWhiteSpace(text)) return default;
        using var doc = JsonDocument.Parse(text);
        return doc.RootElement.Clone();
    }

    /// <summary>map_info.json is absent / 404 while not in a battle; treat that as an empty payload.</summary>
    private static async Task<JsonElement> GetJsonOptionalAsync(HttpClient http, string url)
    {
        try
        {
            using var resp = await http.GetAsync(url);
            if (!resp.IsSuccessStatusCode) return default;
            string text = await resp.Content.ReadAsStringAsync();
            if (string.IsNullOrWhiteSpace(text)) return default;
            using var doc = JsonDocument.Parse(text);
            return doc.RootElement.Clone();
        }
        catch { return default; }
    }

    private static double? TryNumber(JsonElement e, string name)
    {
        if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(name, out var p)
            || p.ValueKind != JsonValueKind.Number || !p.TryGetDouble(out var d) || !double.IsFinite(d))
            return null;
        return d;
    }
}
