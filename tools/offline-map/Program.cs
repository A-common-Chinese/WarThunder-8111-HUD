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
        if (opts.ImpactSelfTest) return ImpactSelfTest.Run();
        if (opts.HotkeySelfTest) return HotkeySelfTest.Run();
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
            log.Info($"learned map signatures: {session.LearnedCount} ({Path.Combine(terrainRoot, "map-signatures.json")})" +
                     (session.LearnedCount == 0
                         ? " — first meeting of a map needs a manual pick (Ctrl+Alt+M / offline-map.json); it is remembered after that battle ends"
                         : ""));
            // Effective hotkey = MFD variable offline_map_hotkey (authoritative when present) else
            // offline-map.json.hotkey.  Re-evaluated every loop so the incremental MFD key row
            // takes effect live; a changed spec rebuilds the passive watcher.
            HotkeyWatcher? hotkey = null;
            string activeHotkey = "\0";
            void RefreshHotkey()
            {
                var hv = MfdSelection.ReadHotkey(dataDir);
                string next = HotkeyPolicy.Effective(forcedByCli, opts.NoHotkey, cfg.Hotkey, hv);
                if (string.Equals(next, activeHotkey, StringComparison.OrdinalIgnoreCase)) return;
                activeHotkey = next;
                hotkey = next.Length == 0 ? null : HotkeyWatcher.Create(next, log);
                if (next.Length == 0)
                {
                    if (forcedByCli)
                        log.Info("--map / WTHUD_TERRAIN_MAP fixes the map for this process; config/hotkey overrides are ignored");
                    else
                        log.Info("manual map override hotkey disabled" +
                                 (hv.Present ? " (offline_map_hotkey is empty in hud-variables.json)" : ""));
                }
                else if (hotkey is not null)
                    log.Info($"manual map override hotkey: {hotkey.Spec} (cycles auto / cached maps; from {(hv.Present ? "hud-variables.json offline_map_hotkey" : "offline-map.json")})");
            }
            RefreshHotkey();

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
                WriteStatus(dataDir, session, once);
                Console.WriteLine(JsonSerializer.Serialize(once, JsonPretty));
                return once.Valid ? 0 : 2;
            }

            // Auto-started by WtHud: stop when the parent HUD is gone (also covers a HUD crash
            // where ProcessExit cleanup never runs).  --list/--once are one-shot and ignore this.
            bool ParentGone()
            {
                if (opts.ParentPid is not int pp || pp <= 0) return false;
                try
                {
                    using var parent = System.Diagnostics.Process.GetProcessById(pp);
                    return parent.HasExited;
                }
                catch { return true; }
            }
            if (ParentGone())
            {
                log.Info($"parent WtHud (pid {opts.ParentPid}) is not running; exiting auto-started companion");
                return 0;
            }

            log.Info("feed=" + feedPath);
            log.Info($"running — Ctrl+C to stop; auto map from live battle; writes feed while in a match with a Player icon on /map_obj.json; interval={opts.IntervalMs}ms idle={opts.IdleIntervalMs}ms"
                + (opts.ParentPid is int parentNote ? $" (auto-started by WtHud pid {parentNote})" : ""));
            using var cts = new CancellationTokenSource();
            Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };
            int failStreak = 0;
            DateTime cfgStamp = ConfigStamp(dataDir);
            while (!cts.IsCancellationRequested)
            {
                if (ParentGone())
                {
                    log.Info($"parent WtHud (pid {opts.ParentPid}) exited; stopping auto-started companion");
                    break;
                }
                // Pick up hand edits of offline-map.json (map override / autoConvert / converter).
                DateTime stamp = ConfigStamp(dataDir);
                if (stamp != cfgStamp)
                {
                    cfgStamp = stamp;
                    var reloaded = OfflineMapConfig.Load(dataDir, log);
                    if (opts.NoConvert) reloaded.AutoConvert = false;
                    if (opts.NoHotkey) reloaded.Hotkey = "";
                    cfg = reloaded;
                    session.UpdateConfig(reloaded);
                    log.Info($"config reloaded: map={reloaded.Map} autoConvert={reloaded.AutoConvert} converter={(MapConverter.IsConfigured(reloaded) ? "set" : "not set")}");
                }
                RefreshHotkey();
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
                WriteStatus(dataDir, session, sample);
                if (opts.Verbose && sample.Valid)
                    log.Info($"x={sample.X:F4} y={sample.Y:F4} H={sample.HeightM:F0} terrain={sample.TerrainElevationM:F1} terrainAgl={sample.TerrainAglM:F1} aircraft={sample.Aircraft}");
                // Idle backoff (1.0.2): out of a match the poll is cheap (only /state is fetched),
                // so poll at IdleIntervalMs; in a valid match keep the responsive IntervalMs for AGL/impact.
                int delayMs = sample.Valid ? opts.IntervalMs : Math.Max(opts.IntervalMs, opts.IdleIntervalMs);
                try { await Task.Delay(delayMs, cts.Token); }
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
        Console.WriteLine($"mode: {(session.ForcedByCli ? "CLI/env forced" : "config")} map={session.ConfiguredMap}; last finished battle (temp replay): {detected}");
        Console.WriteLine($"learned map signatures: {session.LearnedCount} ({(Path.Combine(pool.Root, "map-signatures.json"))})");
        try
        {
            string st = Path.Combine(Path.GetDirectoryName(pool.Root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) ?? pool.Root, "terrain-status.json");
            if (File.Exists(st)) Console.WriteLine("last status: " + File.ReadAllText(st).Replace("\r", "").Replace("\n", " "));
        }
        catch { }
        Console.WriteLine("live map id = learned fingerprint of /map_info + /map_obj (temp replay only labels the finished battle);");
        Console.WriteLine("unknown map: press Ctrl+Alt+M or set offline-map.json map; the pick is remembered for that map signature.");
    }

    private static void WriteStatus(string dataDir, MapSession session, AglSample sample)
    {
        try
        {
            var dir = Path.Combine(dataDir, "terrain-status.json");
            string tmp = dir + ".tmp";
            var st = new
            {
                updatedUtc = DateTime.UtcNow,
                valid = sample.Valid,
                mapId = sample.MapId,
                source = session.LastSource,
                learned = session.LearnedCount,
                infoSignature = MapFingerprint.Short(session.LastInfoSignature),
                airfieldSignature = MapFingerprint.Short(session.LastAirdromeSignature),
                error = sample.Error,
            };
            File.WriteAllText(tmp, JsonSerializer.Serialize(st, JsonPretty));
            File.Move(tmp, dir, overwrite: true);
        }
        catch { }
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
    // Live map fingerprint observed for this poll (same strings OfflineMap uses for
    // map-signatures.json).  WtHud copies these into wtlog so FlightLog can re-identify
    // the map from its own installed terrain/map-signatures.json.
    public string? InfoSig { get; set; }
    public string? AfSig { get; set; }
    public string? Error { get; set; }
    /// <summary>Forward terrain-impact prediction curve (straight current flight vector).</summary>
    public ImpactProfile? Impact { get; set; }

    public static AglSample Invalid(string mapId, string error, string aircraft = "", double? radioAlt = null) => new()
    {
        Valid = false, UpdatedUtc = DateTime.UtcNow, MapId = mapId, Aircraft = aircraft, RadioAltM = radioAlt, Error = error,
    };
}

internal sealed class Options
{
    public string? MapId, TerrainRoot, FeedPath, DataDir, LogPath;
    public int? ParentPid;
    public string ApiUrl = "http://127.0.0.1:8111";
    public int IntervalMs = 250;
    public int IdleIntervalMs = 1000;
    public bool Once, Verbose, ShowHelp, List, NoConvert, NoHotkey;
    public bool ImpactSelfTest, HotkeySelfTest;

    public const string Help = """
WtHud.OfflineMap — optional offline-map companion (terrain-derived AGL feed for WtHud)

Usage:
  WtHud.OfflineMap.exe [--map auto|<id>] [--terrain <cache>] [--feed <agl-feed.json>]
                       [--data <WtHud data dir>] [--api http://127.0.0.1:8111]
                       [--interval 250] [--idle-interval 1000] [--once] [--list] [--verbose] [--log <file>]
                       [--parent-pid <pid>]

Map pool / auto selection:
  Default map = "auto": identify the live battle from a learned fingerprint of /map_info.json +
  /map_obj.json (bounds/grid/generation + runway/bombing-point layout).  8111 has no map id, and
  %TEMP%\__temp<aces pid>.wrpl is NOT live: its header only becomes the just-finished battle's
  map at match end (using it earlier labelled every match as the previous map).  The temp replay
  is now used only to learn: when a battle ends its real map id is bound to the fingerprint seen
  during that battle.  A manually picked map is also remembered immediately (hotkey/config).
  First meeting of an unknown map: feed is valid:false (radio/Missing kept) until you pick it
  in the incremental MFD "地形地图 → 选择地图" menu / Ctrl+Alt+M / edit offline-map.json map;
  after this battle it is learned and later auto-selects.
  The cache may contain many maps: <terrain>\maps\<id>\<id>.data + metadata.json.

  --map <id|auto>  Force a map for this process (D manual override; "auto" forces auto-detect).
  --list           List cached maps + learned signatures / last status, then exit (no 8111 needed).
  --no-convert     Force autoConvert=false (it is already false by default; conversion belongs in
                   the first-run TerrainKit wizard, never automatically inside a battle).
  --no-hotkey      Disable the manual map-cycle hotkey (default Ctrl+Alt+M).
  --hotkey-selftest  Run the offline-map hotkey policy/parser/variable self-test and exit.
  --parent-pid <pid>  Exit when this parent process is gone (WtHud sets this when it
                   auto-starts the companion; manual runs normally omit it).

  --terrain    terrain pool root (contains maps/<id>/…); default: <data>\terrain (env WTHUD_TERRAIN_DIR)
  --feed       output feed; default: <data>\agl-feed.json (env WTHUD_AGL_FEED)
  --data       WtHud data dir (or env WTHUD_DATA_DIR; else portable data / home.txt / %LocalAppData%\WtHud)
  --once       poll 8111 once, write feed and print sample (exit 0 valid, 2 not in match / no map)
  --verbose    print one line per valid sample

Manual override (D):
  Incremental MFD "地形地图 → 选择地图" (TerrainKit) writes hud-variables.json terrain_map:
  auto / air_x.  While that variable exists it is the manual selector (source=mfd-menu); OfflineMap
  watches it live.  Ctrl+Alt+M cycles auto -> cached maps -> auto and syncs BOTH offline-map.json and
  terrain_map.  data\offline-map.json {"map":"auto"|"air_x"} is the fallback when the MFD variable
  is absent.  CLI/env --map or WTHUD_TERRAIN_MAP fixes the map for the process (highest priority).

First-run conversion (TerrainKit; NOT inside a battle):
  Double-click TerrainKit\first-run.cmd before playing.  It reminds you, converts all missing maps
  (default: all 70 air maps, 4096, ~2.2 GB), seeds the MFD menu and merges fingerprint-pack.json.
  offline-map.json autoConvert defaults to FALSE and the first-run flow never enables it: a missing
  map in battle only reports "not cached" (feed valid:false; HUD keeps radio/Missing).  The legacy
  autoConvert/converter/converterArgs fields remain only for advanced/manual use.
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
                case "--idle-interval": if (int.TryParse(Next(), out int ims) && ims >= 50) o.IdleIntervalMs = ims; break;
                case "--once": o.Once = true; break;
                case "--list": o.List = true; break;
                case "--impact-selftest": o.ImpactSelfTest = true; break;
                case "--hotkey-selftest": o.HotkeySelfTest = true; break;
                case "--no-convert": o.NoConvert = true; break;
                case "--no-hotkey": o.NoHotkey = true; break;
                case "--parent-pid": if (int.TryParse(Next(), out int pp) && pp > 0) o.ParentPid = pp; break;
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
    public double? MinM { get; private init; }
    public double? MaxM { get; private init; }
    public double? MinXM { get; private init; }
    public double? MinYM { get; private init; }
    public double? MaxXM { get; private init; }
    public double? MaxYM { get; private init; }
    public bool HasWorldBounds =>
        MinXM is double x0 && MaxXM is double x1 && MinYM is double y0 && MaxYM is double y1
        && x1 > x0 && y1 > y0;
    public double SpanXM => HasWorldBounds ? MaxXM!.Value - MinXM!.Value : 0;
    public double SpanYM => HasWorldBounds ? MaxYM!.Value - MinYM!.Value : 0;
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
        double? minM = output.TryGetProperty("minimum_m", out var mn) && mn.TryGetDouble(out var mnd) && double.IsFinite(mnd) ? mnd : null;
        double? maxM = output.TryGetProperty("maximum_m", out var mx) && mx.TryGetDouble(out var mxd) && double.IsFinite(mxd) ? mxd : null;
        // catalog.map_coord0/map_coord1: world extents in metres (e.g. -65536..65536 for
        // air_afghan). Needed to project the current velocity vector into normalized x/y.
        double? minX = null, minY = null, maxX = null, maxY = null;
        if (r.TryGetProperty("catalog", out var cat) && cat.ValueKind == JsonValueKind.Object)
        {
            double?[]? Pair(string name)
            {
                if (!cat.TryGetProperty(name, out var arr) || arr.ValueKind != JsonValueKind.Array || arr.GetArrayLength() < 2)
                    return null;
                if (!arr[0].TryGetDouble(out var a) || !arr[1].TryGetDouble(out var b)
                    || !double.IsFinite(a) || !double.IsFinite(b)) return null;
                return new double?[] { a, b };
            }
            if (Pair("map_coord0") is { } c0) { minX = c0[0]; minY = c0[1]; }
            if (Pair("map_coord1") is { } c1) { maxX = c1[0]; maxY = c1[1]; }
        }
        return new TerrainStore
        {
            MapId = mapId, Width = w, Height = h, FilePath = dataPath, MinM = minM, MaxM = maxM,
            MinXM = minX, MinYM = minY, MaxXM = maxX, MaxYM = maxY, _data = shorts,
        };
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
