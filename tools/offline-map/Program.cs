// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.
//
// Optional standalone "offline map" companion for WtHud.  It reads a locally converted terrain
// raster (from wrpl-acmi's terrain converter, air_afghan tested) + the local 8111 API, computes
// terrain-derived AGL and writes it to the WtHud data directory as agl-feed.json.
// It is NOT part of the WtHud base package: the base HUD only reads the optional feed file.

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
            var mapId = opts.MapId ?? Environment.GetEnvironmentVariable("WTHUD_TERRAIN_MAP") ?? ReadMapFromConfig(dataDir);
            var terrain = TerrainStore.Load(terrainRoot, mapId, log);
            log.Info($"terrain map={terrain.MapId} {terrain.Width}x{terrain.Height} ({terrain.FilePath})");
            log.Info($"feed={feedPath}");

            using var cts = new CancellationTokenSource();
            Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };
            using var http = new HttpClient { Timeout = TimeSpan.FromMilliseconds(900) };
            var api = opts.ApiUrl.TrimEnd('/');

            if (opts.Once)
            {
                var sample = await PollOnceAsync(http, api, terrain, log);
                WriteFeed(feedPath, sample);
                Console.WriteLine(JsonSerializer.Serialize(sample, JsonPretty));
                return sample.Valid ? 0 : 2;
            }

            log.Info("running — Ctrl+C to stop; writes feed while in a match with a Player icon on /map_obj.json");
            int failStreak = 0;
            while (!cts.IsCancellationRequested)
            {
                AglSample sample;
                try
                {
                    sample = await PollOnceAsync(http, api, terrain, log);
                    failStreak = 0;
                }
                catch (Exception ex)
                {
                    failStreak++;
                    if (failStreak == 1 || failStreak % 40 == 0)
                        log.Info($"waiting for 8111: {ex.GetType().Name}: {ex.Message}");
                    sample = AglSample.Invalid(terrain.MapId, "8111 unavailable: " + ex.Message);
                }
                try { WriteFeed(feedPath, sample); }
                catch (Exception ex) { log.Info("feed write failed: " + ex.Message); }
                if (opts.Verbose && sample.Valid)
                    log.Info($"x={sample.X:F4} y={sample.Y:F4} H={sample.HeightM:F0} terrain={sample.TerrainElevationM:F1} terrainAgl={sample.TerrainAglM:F1} aircraft={sample.Aircraft}");
                try { await Task.Delay(opts.IntervalMs, cts.Token); }
                catch (OperationCanceledException) { break; }
            }
            try { WriteFeed(feedPath, AglSample.Invalid(terrain.MapId, "module stopped")); } catch { }
            return 0;
        }
        catch (Exception ex)
        {
            log.Info("fatal: " + ex.Message);
            return 1;
        }
    }

    private static async Task<AglSample> PollOnceAsync(HttpClient http, string api, TerrainStore terrain, Log log)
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

    private static void WriteFeed(string path, AglSample sample)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(sample, JsonOut));
        File.Move(tmp, path, overwrite: true);
    }

    private static string? ReadMapFromConfig(string dataDir)
    {
        try
        {
            var p = Path.Combine(dataDir, "offline-map.json");
            if (!File.Exists(p)) return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(p));
            return doc.RootElement.TryGetProperty("map", out var m) ? m.GetString() : null;
        }
        catch { return null; }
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
    public bool Once, Verbose, ShowHelp;

    public const string Help = """
WtHud.OfflineMap — optional offline-map companion (terrain-derived AGL feed for WtHud)

Usage:
  WtHud.OfflineMap.exe [--map air_afghan] [--terrain <cache>] [--feed <agl-feed.json>]
                       [--data <WtHud data dir>] [--api http://127.0.0.1:8111]
                       [--interval 250] [--once] [--verbose] [--log <file>]

  --map        terrain map id (or data\offline-map.json {"map":"air_afghan"}). If omitted and the
               cache contains exactly one map, that map is used.
  --terrain    converted terrain root (contains maps/<id>/<id>.data + metadata.json);
               default: <data dir>\terrain  (env WTHUD_TERRAIN_DIR)
  --feed       output feed path; default: <data dir>\agl-feed.json (env WTHUD_AGL_FEED)
  --data       WtHud data dir (or env WTHUD_DATA_DIR; else portable data / home.txt / %LocalAppData%\WtHud)
  --once       poll 8111 once, write the feed and print the sample (exit 0 if valid, 2 if not in match)
  --verbose    print one line per valid sample

The base WtHud reads agl-feed.json and uses terrainAgl only when the aircraft has no real
radio_altitude.  Terrain rasters are NOT shipped: generate them locally from your own game files.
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
                case "--verbose": o.Verbose = true; break;
                case "--help": case "-h": o.ShowHelp = true; break;
                default: throw new ArgumentException("unknown argument: " + a);
            }
        }
        return o;
    }
}

internal sealed class TerrainStore
{
    public string MapId { get; private init; } = "";
    public int Width { get; private init; }
    public int Height { get; private init; }
    public string FilePath { get; private init; } = "";
    private short[] _data = Array.Empty<short>();

    public static TerrainStore Load(string root, string? mapId, Log log)
    {
        root = Path.GetFullPath(root);
        string mapsDir = Path.Combine(root, "maps");
        if (!Directory.Exists(mapsDir))
            throw new DirectoryNotFoundException($"terrain cache not found: {mapsDir} (expected maps/<id>/<id>.data + metadata.json)");
        if (string.IsNullOrWhiteSpace(mapId))
        {
            var ids = Directory.GetDirectories(mapsDir).Select(Path.GetFileName)
                .Where(d => d is not null && File.Exists(Path.Combine(mapsDir, d!, "metadata.json")))
                .OrderBy(d => d, StringComparer.OrdinalIgnoreCase).ToList();
            if (ids.Count == 1) mapId = ids[0]!;
            else throw new ArgumentException(ids.Count == 0
                ? $"no converted maps in {mapsDir}; run the terrain converter first"
                : $"multiple terrain maps in cache ({string.Join(", ", ids)}); pass --map or create data\\offline-map.json");
        }
        string dir = Path.Combine(mapsDir, mapId!);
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
        return new TerrainStore { MapId = mapId!, Width = w, Height = h, FilePath = dataPath, _data = shorts };
    }

    /// <summary>
    /// Bilinear sample.  Validated on air_afghan (2026-12-22): raster is 4096x4096 north-to-south /
    /// west-to-east; 8111 map_obj x/y map directly as col = x*W - 0.5, row = y*H - 0.5 (no flip),
    /// zero vertical datum offset vs H - radio_altitude (residual mean ~0 m, std ~1.8 m).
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
