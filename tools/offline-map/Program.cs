// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.
//
// Optional standalone "offline map" companion for WtHud.  It reads locally converted terrain
// rasters (from wrpl-acmi's terrain converter) + the local 8111 API, computes terrain-derived
// AGL and writes it to the WtHud data directory as agl-feed.json.
// It is NOT part of the WtHud base package: the base HUD only reads the optional feed file.
//
// Map pool (A) + auto on-demand conversion (B) + manual override (D):
//   * pool   = <data>\terrain\maps\<id>\<id>.data (as before, plus multiple maps)
//   * auto   = map id from the live War Thunder temp replay header (levels/<id>.bin)
//   * B      = missing auto-detected map is converted by an external configured command
//   * D      = offline-map.json {"map":"air_xxx"|"auto"} or Ctrl+Alt+M cycles auto/cached maps

using System.Globalization;
using System.Text.Json;

namespace WtHud.OfflineMap;

internal static class Program
{
    private static readonly JsonSerializerOptions JsonOut = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };
    private static readonly JsonSerializerOptions JsonPretty = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public static async Task<int> Main(string[] args)
    {
        var opts = Options.Parse(args);
        if (opts.ShowHelp)
        {
            Console.WriteLine(Options.Help);
            return 0;
        }
        var log = new Log(opts.LogPath, opts.Verbose);
        try
        {
            var dataDir = opts.DataDir ?? ResolveDataDir();
            var feedPath = opts.FeedPath ?? Environment.GetEnvironmentVariable("WTHUD_AGL_FEED")
                           ?? Path.Combine(dataDir, "agl-feed.json");
            var terrainRoot = opts.TerrainRoot ?? Environment.GetEnvironmentVariable("WTHUD_TERRAIN_DIR")
                              ?? Path.Combine(dataDir, "terrain");
            var cfg = OfflineMapConfig.Load(dataDir, log);
            string? forced = opts.MapId;
            if (forced is null)
            {
                var envMap = Environment.GetEnvironmentVariable("WTHUD_TERRAIN_MAP");
                if (!string.IsNullOrWhiteSpace(envMap)) forced = envMap.Trim();
            }
            bool forcedByCli = forced is not null;
            if (forced is not null)
            {
                if (forced.Equals("auto", StringComparison.OrdinalIgnoreCase)) cfg.Map = "auto";
                else cfg.Map = forced;
            }
            if (opts.NoConvert) cfg.AutoConvert = false;
            if (opts.NoHotkey) cfg.Hotkey = "";

            var pool = new TerrainPool(terrainRoot);
            log.Info($"terrain pool: {pool.Ids.Count} map(s) in {pool.Root}" +
                     (pool.Ids.Count > 0 ? " [" + string.Join(", ", pool.Ids) + "]" : ""));
            var session = new MapSession(cfg, dataDir, terrainRoot, pool, log, forcedByCli);
            HotkeyWatcher? hotkey = null;
            if (!opts.NoHotkey && !forcedByCli)
            {
                hotkey = HotkeyWatcher.Create(cfg.Hotkey, log);
                if (hotkey is not null) log.Info($"manual map override hotkey: {hotkey.Spec} (cycles auto / cached maps)");
            }
            else if (forcedByCli)
            {
                log.Info("--map / WTHUD_TERRAIN_MAP fixes the map for this process; config/hotkey overrides are ignored");
            }

            if (opts.List)
            {
                PrintPool(pool, session, log);
                return 0;
            }

            using var http = new HttpClient { Timeout = TimeSpan.FromMilliseconds(900) };
            var api = opts.ApiUrl.TrimEnd('/');

            if (opts.Once)
            {
                AglSample once;
                try { once = await session.PollAsync(http, api, allowAutoConvert: false); }
                catch (Exception ex) { once = AglSample.Invalid(session.LastRequestedMap, "8111 unavailable: " + ex.Message); }
                WriteFeed(feedPath, once);
                Console.WriteLine(JsonSerializer.Serialize(once, JsonPretty));
                return once.Valid ? 0 : 2;
            }

            log.Info("feed=" + feedPath);
            log.Info("running — Ctrl+C to stop; auto map from live battle; writes feed while in a match with a Player icon on /map_obj.json");
            using var cts = new CancellationTokenSource();
            Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };
            int failStreak = 0;
            DateTime cfgStamp = ConfigStamp(dataDir);
            while (!cts.IsCancellationRequested)
            {
                // Pick up hand edits of offline-map.json (map override / autoConvert / converter).
                DateTime stamp = ConfigStamp(dataDir);
                if (stamp != cfgStamp)
                {
                    cfgStamp = stamp;
                    var reloaded = OfflineMapConfig.Load(dataDir, log);
                    if (opts.NoConvert) reloaded.AutoConvert = false;
                    if (opts.NoHotkey) reloaded.Hotkey = "";
                    session.UpdateConfig(reloaded);
                    log.Info($"config reloaded: map={reloaded.Map} autoConvert={reloaded.AutoConvert} converter={(MapConverter.IsConfigured(reloaded) ? "set" : "not set")}");
                }
                if (hotkey is not null && hotkey.Pressed()) session.CycleMapOverride(log);

                AglSample sample;
                try
                {
                    sample = await session.PollAsync(http, api, allowAutoConvert: true);
                    failStreak = 0;
                }
                catch (Exception ex)
                {
                    failStreak++;
                    if (failStreak == 1 || failStreak % 40 == 0)
                        log.Info($"waiting for 8111: {ex.GetType().Name}: {ex.Message}");
                    sample = AglSample.Invalid(session.LastRequestedMap, "8111 unavailable: " + ex.Message);
                }
                try { WriteFeed(feedPath, sample); }
                catch (Exception ex) { log.Info("feed write failed: " + ex.Message); }
                if (opts.Verbose && sample.Valid)
                    log.Info($"x={sample.X:F4} y={sample.Y:F4} H={sample.HeightM:F0} terrain={sample.TerrainElevationM:F1} terrainAgl={sample.TerrainAglM:F1} aircraft={sample.Aircraft}");
                try { await Task.Delay(opts.IntervalMs, cts.Token); }
                catch (OperationCanceledException) { break; }
            }
            try { WriteFeed(feedPath, AglSample.Invalid(session.LastRequestedMap, "module stopped")); } catch { }
            return 0;
        }
        catch (Exception ex)
        {
            log.Info("fatal: " + ex.Message);
            return 1;
        }
    }

    private static DateTime ConfigStamp(string dataDir)
    {
        try { return File.GetLastWriteTimeUtc(Path.Combine(dataDir, OfflineMapConfig.FileName)); }
        catch { return DateTime.MinValue; }
    }

    private static void PrintPool(TerrainPool pool, MapSession session, Log log)
    {
        Console.WriteLine($"terrain root: {pool.Root}");
        Console.WriteLine($"cached maps: {pool.Ids.Count}");
        foreach (var id in pool.Ids)
        {
            string dir = Path.Combine(pool.Root, "maps", id);
            string meta = Path.Combine(dir, "metadata.json");
            long bytes = 0;
            string info = "";
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(meta));
                if (doc.RootElement.TryGetProperty("output", out var o))
                {
                    int w = o.TryGetProperty("width", out var wv) ? wv.GetInt32() : 0;
                    int h = o.TryGetProperty("height", out var hv) ? hv.GetInt32() : 0;
                    double mn = o.TryGetProperty("minimum_m", out var miv) && miv.TryGetDouble(out var mnv) ? mnv : double.NaN;
                    double mx = o.TryGetProperty("maximum_m", out var mav) && mav.TryGetDouble(out var mxv) ? mxv : double.NaN;
                    bytes = o.TryGetProperty("data_bytes", out var db) && db.TryGetInt64(out var dbv) ? dbv : 0;
                    info = $"{w}x{h}  {bytes / 1048576.0:F1} MiB  elev {mn:F0}..{mx:F0} m";
                }
            }
            catch { info = "(metadata unreadable)"; }
            Console.WriteLine($"  {id,-28} {info}");
        }
        string detected = MapLocator.DetectCurrentMapId() ?? "(none)";
        Console.WriteLine($"mode: {(session.ForcedByCli ? "CLI/env forced" : "config")} map={session.ConfiguredMap}; live detected: {detected}");
        Console.WriteLine("manual override: offline-map.json {\"map\":\"<id>|auto\"} or Ctrl+Alt+M in game");
    }

    private static void WriteFeed(string path, AglSample sample)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(sample, JsonOut));
        File.Move(tmp, path, overwrite: true);
    }

    /// <summary>Same data-dir resolution as WtHud (portable \data, .wthud\home.txt, installer default).</summary>
    private static string ResolveDataDir()
    {
        string? env = Environment.GetEnvironmentVariable("WTHUD_DATA_DIR");
        if (!string.IsNullOrWhiteSpace(env)) return Path.GetFullPath(env);
        string exeDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (File.Exists(Path.Combine(exeDir, "portable.flag")) || Directory.Exists(Path.Combine(exeDir, "data")))
            return Path.Combine(exeDir, "data");
        // Optional module extracted into a subfolder of a portable WtHud (e.g. <root>\offline-map\):
        string? parent = Path.GetDirectoryName(exeDir);
        if (!string.IsNullOrEmpty(parent)
            && (File.Exists(Path.Combine(parent, "portable.flag")) || Directory.Exists(Path.Combine(parent, "data"))))
            return Path.Combine(parent, "data");
        try
        {
            var homeFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".wthud", "home.txt");
            if (File.Exists(homeFile))
            {
                var root = File.ReadAllText(homeFile).Trim().Trim('"');
                if (root.Length > 0) return Path.Combine(root, "data");
            }
        }
        catch { }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WtHud");
    }
}

/// <summary>Per-process pool + live map selection / conversion state.</summary>
internal sealed class MapSession
{
    private readonly string _dataDir, _terrainRoot;
    private readonly TerrainPool _pool;
    private readonly Log _log;
    private readonly bool _forcedByCli;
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

    public MapSession(OfflineMapConfig cfg, string dataDir, string terrainRoot, TerrainPool pool, Log log, bool forcedByCli)
    {
        _cfg = cfg; _dataDir = dataDir; _terrainRoot = terrainRoot; _pool = pool; _log = log; _forcedByCli = forcedByCli;
    }

    public bool ForcedByCli => _forcedByCli;
    public string ConfiguredMap => _cfg.Map;
    public string? LoadedMap => _loadedMap;
    public string LastRequestedMap => _lastRequested ?? _loadedMap ?? "";

    public void UpdateConfig(OfflineMapConfig cfg) => _cfg = cfg;

    public async Task<AglSample> PollAsync(HttpClient http, string api, bool allowAutoConvert)
    {
        _pool.Refresh(); // pick up maps copied / converted into the pool while running
        // 1. Finish any background conversion started for a previous poll.
        if (_convertTask is not null && _convertTask.IsCompleted)
        {
            var task = _convertTask; string? map = _convertingMap;
            _convertTask = null; _convertingMap = null;
            ConversionResult res;
            try { res = await task; } catch (Exception ex) { res = new ConversionResult(false, -1, ex.Message); }
            _pool.Refresh();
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

        // 2. Decide which map this poll wants.
        bool auto;
        string? desired;
        if (_forcedByCli) { auto = _cfg.Map.Equals("auto", StringComparison.OrdinalIgnoreCase); desired = auto ? null : _cfg.Map; }
        else if (_cfg.Map.Equals("auto", StringComparison.OrdinalIgnoreCase)) { auto = true; desired = null; }
        else { auto = false; desired = _cfg.Map.Trim(); }
        if (auto)
        {
            desired = MapLocator.DetectCurrentMapId();
            if (desired is null)
            {
                _lastRequested = "";
                _log.InfoOnce("waiting for match map: no live aces __temp<pid>.wrpl header yet " +
                              "(start a battle, or set offline-map.json map / press Ctrl+Alt+M with --map auto)");
                return AglSample.Invalid("", "waiting for match map (no live aces __temp replay header)");
            }
        }
        desired = desired!.Trim();
        _lastRequested = desired;
        string source = auto ? "auto" : "manual";

        // 3. Load cached raster, or trigger / report on-demand conversion (B).
        if (_loadedMap is null || !_loadedMap.Equals(desired, StringComparison.OrdinalIgnoreCase))
        {
            string? cachedId = _pool.Resolve(desired);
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
                    return AglSample.Invalid(desired, $"terrain load failed for '{cachedId}': {ex.Message}");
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
                        _log.Info($"terrain map '{desired}' not cached (auto-detected); starting on-demand conversion…");
                        _convertTask = MapConverter.RunAsync(_cfg, desired, _terrainRoot, _dataDir, _log, _convertCts.Token);
                    }
                    int elapsed = (int)(DateTime.UtcNow - _convertStarted).TotalSeconds;
                    return AglSample.Invalid(desired, $"converting terrain map '{desired}' ({elapsed}s)…");
                }
                string why = recentFailure
                    ? $"auto-convert failed for '{desired}'; press Ctrl+Alt+M to pick a cached map or edit offline-map.json"
                    : $"terrain map '{desired}' not cached; run terrain-pool convert, or press Ctrl+Alt+M to pick a cached map";
                _log.InfoOnce("map missing: " + why);
                return AglSample.Invalid(desired, why);
            }
        }

        // 4. Poll 8111 and sample the loaded raster.
        return await PollSampleAsync(http, api, _terrain!, _log);
    }

    /// <summary>Cycle manual override: auto -> cached maps (sorted) -> auto; persists offline-map.json.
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
        log.Info($"hotkey: map override -> {next} (saved {OfflineMapConfig.FileName}); auto-detect {(next == "auto" ? "on" : "ignored while manual")}");
    }

    private static async Task<AglSample> PollSampleAsync(HttpClient http, string api, TerrainStore terrain, Log log)
    {
        var state = await GetJsonAsync(http, api + "/state");
        var indicators = await GetJsonAsync(http, api + "/indicators");
        var mapObj = await GetJsonAsync(http, api + "/map_obj.json");
        double? h = TryNumber(state, "H, m");
        bool stateValid = state.TryGetProperty("valid", out var sv) && sv.ValueKind == JsonValueKind.True;
        string aircraft = indicators.TryGetProperty("type", out var tv) ? tv.GetString() ?? "" : "";
        double? ralt = TryNumber(indicators, "radio_altitude");
        (double X, double Y)? self = null;
        if (mapObj.ValueKind == JsonValueKind.Array)
        {
            foreach (var e in mapObj.EnumerateArray())
            {
                if (e.TryGetProperty("type", out var tp) && tp.GetString() == "aircraft"
                    && e.TryGetProperty("icon", out var ic) && ic.GetString() == "Player")
                {
                    if (TryNumber(e, "x") is double x && TryNumber(e, "y") is double y)
                        self = (x, y);
                    break;
                }
            }
        }
        if (!stateValid || h is not double height || self is not { } pos)
        {
            string why = !stateValid ? "state invalid" : h is null ? "no H" : "no Player icon in map_obj (not in a match?)";
            log.InfoOnce("waiting: " + why);
            return AglSample.Invalid(terrain.MapId, why, aircraft, ralt);
        }
        double elev = terrain.Sample(pos.X, pos.Y);
        double agl = height - elev;
        return new AglSample
        {
            Valid = true,
            UpdatedUtc = DateTime.UtcNow,
            MapId = terrain.MapId,
            Aircraft = aircraft,
            X = pos.X,
            Y = pos.Y,
            HeightM = Math.Round(height, 1),
            TerrainElevationM = Math.Round(elev, 1),
            TerrainAglM = Math.Round(agl, 1),
            RadioAltM = ralt is double r ? Math.Round(r, 1) : null,
            Source = "terrain",
        };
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

    private static double? TryNumber(JsonElement e, string name)
    {
        if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(name, out var p)
            || p.ValueKind != JsonValueKind.Number || !p.TryGetDouble(out var d) || !double.IsFinite(d))
            return null;
        return d;
    }
}

internal sealed class AglSample
{
    public int Schema { get; set; } = 1;
    public bool Valid { get; set; }
    public DateTime UpdatedUtc { get; set; }
    public string MapId { get; set; } = "";
    public string Aircraft { get; set; } = "";
    public string Source { get; set; } = "terrain";
    public double? X { get; set; }
    public double? Y { get; set; }
    public double? HeightM { get; set; }
    public double? TerrainElevationM { get; set; }
    public double? TerrainAglM { get; set; }
    public double? RadioAltM { get; set; }
    public string? Error { get; set; }

    public static AglSample Invalid(string mapId, string error, string aircraft = "", double? radioAlt = null) => new()
    {
        Valid = false, UpdatedUtc = DateTime.UtcNow, MapId = mapId, Aircraft = aircraft, RadioAltM = radioAlt, Error = error,
    };
}

internal sealed class Options
{
    public string? MapId, TerrainRoot, FeedPath, DataDir, LogPath;
    public string ApiUrl = "http://127.0.0.1:8111";
    public int IntervalMs = 250;
    public bool Once, Verbose, ShowHelp, List, NoConvert, NoHotkey;

    public const string Help = """
WtHud.OfflineMap — optional offline-map companion (terrain-derived AGL feed for WtHud)

Usage:
  WtHud.OfflineMap.exe [--map auto|<id>] [--terrain <cache>] [--feed <agl-feed.json>]
                       [--data <WtHud data dir>] [--api http://127.0.0.1:8111]
                       [--interval 250] [--once] [--list] [--verbose] [--log <file>]

Map pool / auto selection:
  Default map = "auto": read the current battle's map id from War Thunder's live temp replay
  (%TEMP%\__temp<aces pid>.wrpl header contains levels/<map>.bin; 8111 does not expose map id).
  The cache may contain many maps: <terrain>\maps\<id>\<id>.data + metadata.json.

  --map <id|auto>  Force a map for this process (D manual override; "auto" forces auto-detect).
  --list           List cached maps + detected live map, then exit (no 8111 needed).
  --no-convert     Disable on-demand conversion from offline-map.json even if configured.
  --no-hotkey      Disable the manual map-cycle hotkey (default Ctrl+Alt+M).

  --terrain    terrain pool root (contains maps/<id>/…); default: <data>\terrain (env WTHUD_TERRAIN_DIR)
  --feed       output feed; default: <data>\agl-feed.json (env WTHUD_AGL_FEED)
  --data       WtHud data dir (or env WTHUD_DATA_DIR; else portable data / home.txt / %LocalAppData%\WtHud)
  --once       poll 8111 once, write feed and print sample (exit 0 valid, 2 not in match / no map)
  --verbose    print one line per valid sample

Manual override (D):
  data\offline-map.json: {"map":"auto"} or {"map":"air_pyrenees"} — watched live (no restart needed).
  In game: Ctrl+Alt+M cycles auto -> cached maps -> auto and persists the choice to offline-map.json.
  CLI/env --map or WTHUD_TERRAIN_MAP fixes the map for the process (ignores config/hotkey).

On-demand conversion (B), in data\offline-map.json:
  {"map":"auto","autoConvert":true,"converter":"python",
   "converterArgs":"tools\\terrain-pool\\terrain_pool.py convert --ids {map} --pool \"{pool}\" --data \"{data}\"",
   "converterTimeoutSec":300,"hotkey":"Ctrl+Alt+M"}
  Placeholders: {map} {pool} {terrain} {data} {game}. The converter runs only when the
  auto-detected map is missing; while it runs the feed is valid:false (HUD uses real radio or Missing).
  If converter is empty / autoConvert false, a missing map just stays invalid until converted manually.
  Converted rasters are NOT shipped: generate them locally from your own game files.
""";

    public static Options Parse(string[] args)
    {
        var o = new Options();
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            string? Next() => i + 1 < args.Length ? args[++i] : null;
            switch (a)
            {
                case "--map": o.MapId = Next(); break;
                case "--terrain": o.TerrainRoot = Next(); break;
                case "--feed": o.FeedPath = Next(); break;
                case "--data": o.DataDir = Next(); break;
                case "--log": o.LogPath = Next(); break;
                case "--api": o.ApiUrl = Next() ?? o.ApiUrl; break;
                case "--interval": if (int.TryParse(Next(), out int ms) && ms >= 50) o.IntervalMs = ms; break;
                case "--once": o.Once = true; break;
                case "--list": o.List = true; break;
                case "--no-convert": o.NoConvert = true; break;
                case "--no-hotkey": o.NoHotkey = true; break;
                case "--verbose": o.Verbose = true; break;
                case "--help": case "-h": o.ShowHelp = true; break;
                default: throw new ArgumentException("unknown argument: " + a);
            }
        }
        return o;
    }
}

internal sealed class TerrainPool
{
    public string Root { get; }
    public List<string> Ids { get; private set; } = new();

    public TerrainPool(string root)
    {
        Root = Path.GetFullPath(root);
        Refresh();
    }

    public void Refresh()
    {
        string maps = Path.Combine(Root, "maps");
        if (!Directory.Exists(maps)) { Ids = new List<string>(); return; }
        try
        {
            Ids = Directory.GetDirectories(maps)
                .Select(Path.GetFileName)
                .Where(d => d is not null && File.Exists(Path.Combine(maps, d!, "metadata.json")))
                .Select(d => d!)
                .OrderBy(d => d, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch { Ids = new List<string>(); }
    }

    public string? Resolve(string id) =>
        Ids.FirstOrDefault(d => d.Equals(id, StringComparison.OrdinalIgnoreCase));

    public bool Has(string id) => Resolve(id) is not null;
}

internal sealed class TerrainStore
{
    public string MapId { get; private init; } = "";
    public int Width { get; private init; }
    public int Height { get; private init; }
    public string FilePath { get; private init; } = "";
    private short[] _data = Array.Empty<short>();

    public static TerrainStore Load(string root, string mapId, Log log)
    {
        root = Path.GetFullPath(root);
        string mapsDir = Path.Combine(root, "maps");
        if (!Directory.Exists(mapsDir))
            throw new DirectoryNotFoundException($"terrain cache not found: {mapsDir} (expected maps/<id>/<id>.data + metadata.json)");
        if (string.IsNullOrWhiteSpace(mapId))
            throw new ArgumentException("terrain map id is required");
        string dir = Path.Combine(mapsDir, mapId);
        string metaPath = Path.Combine(dir, "metadata.json");
        if (!File.Exists(metaPath)) throw new FileNotFoundException("terrain metadata not found: " + metaPath);
        using var doc = JsonDocument.Parse(File.ReadAllText(metaPath));
        var r = doc.RootElement;
        if (!r.TryGetProperty("output", out var output)) throw new InvalidDataException("metadata missing output");
        int w = output.GetProperty("width").GetInt32();
        int h = output.GetProperty("height").GetInt32();
        string dataFile = output.TryGetProperty("data_file", out var df) ? df.GetString() ?? $"{mapId}.data" : $"{mapId}.data";
        string dataPath = Path.Combine(dir, dataFile);
        if (!File.Exists(dataPath)) throw new FileNotFoundException("terrain data not found: " + dataPath);
        long expect = (long)w * h * 2;
        long actual = new FileInfo(dataPath).Length;
        if (w <= 0 || h <= 0 || actual != expect)
            throw new InvalidDataException($"terrain raster size mismatch: {actual} bytes, expected {expect} ({w}x{h} int16)");
        var bytes = File.ReadAllBytes(dataPath);
        var shorts = new short[w * h];
        Buffer.BlockCopy(bytes, 0, shorts, 0, bytes.Length);
        return new TerrainStore { MapId = mapId, Width = w, Height = h, FilePath = dataPath, _data = shorts };
    }

    /// <summary>
    /// Bilinear sample.  Validated on air_afghan (2026-12-22): raster is 4096x4096 north-to-south /
    /// west-to-east; 8111 map_obj x/y map directly as col = x*W - 0.5, row = y*H - 0.5 (no flip),
    /// zero vertical datum offset vs H - radio_altitude (residual mean ~0 m, std ~1.8 m).
    /// Other maps use the same formula; validate vertical datum per map with a radio-altitude aircraft.
    /// </summary>
    public double Sample(double x, double y)
    {
        double c = Math.Clamp(x * Width - 0.5, 0, Width - 1);
        double rr = Math.Clamp(y * Height - 0.5, 0, Height - 1);
        int c0 = (int)Math.Floor(c), r0 = (int)Math.Floor(rr);
        int c1 = Math.Min(Width - 1, c0 + 1), r1 = Math.Min(Height - 1, r0 + 1);
        double fc = c - c0, fr = rr - r0;
        double a = _data[r0 * Width + c0], b = _data[r0 * Width + c1];
        double d = _data[r1 * Width + c0], e = _data[r1 * Width + c1];
        return a * (1 - fc) * (1 - fr) + b * fc * (1 - fr) + d * (1 - fc) * fr + e * fc * fr;
    }
}

internal sealed class Log
{
    private readonly string? _path;
    private readonly bool _verbose;
    private readonly HashSet<string> _once = new();

    public Log(string? path, bool verbose)
    {
        _path = path;
        _verbose = verbose;
        if (!string.IsNullOrWhiteSpace(path))
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        }
    }

    public void Info(string msg)
    {
        string line = $"[{DateTime.Now:HH:mm:ss}] {msg}";
        Console.WriteLine(line);
        if (!string.IsNullOrWhiteSpace(_path))
            try { File.AppendAllText(_path, line + Environment.NewLine); } catch { }
    }

    public void InfoOnce(string msg)
    {
        if (_once.Add(msg)) Info(msg);
    }
}
