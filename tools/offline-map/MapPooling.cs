// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.
//
// Map-pool helpers for the optional WtHud.OfflineMap companion:
//   * OfflineMapConfig        - data\offline-map.json (auto / manual map, on-demand converter, hotkey)
//   * MapLocator              - current battle map id from War Thunder's live temp replay header
//   * MapConverter            - optional on-demand conversion through an external converter command
//   * HotkeyWatcher           - in-game manual override cycle (default Ctrl+Alt+M)

using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WtHud.OfflineMap;

internal sealed class OfflineMapConfig
{
    public const string FileName = "offline-map.json";

    /// <summary>"auto" = detect from the live battle; any other value = explicit manual map override.</summary>
    public string Map { get; set; } = "auto";

    /// <summary>When a matched map is not cached, run Converter/ConverterArgs in the background.
    /// OFF by default: conversion must happen in the first-run TerrainKit wizard (before playing),
    /// never automatically after the user has already entered a battle.</summary>
    public bool AutoConvert { get; set; } = false;

    /// <summary>External converter executable (e.g. python, powershell, a wrapper exe). Empty disables auto-convert.</summary>
    public string Converter { get; set; } = "";

    /// <summary>Converter arguments. Placeholders: {map} {pool} {terrain} {data} {game}.</summary>
    public string ConverterArgs { get; set; } = "";

    public int ConverterTimeoutSec { get; set; } = 300;

    /// <summary>Global hotkey to cycle auto / cached maps while a match is running. Empty = disabled.</summary>
    public string Hotkey { get; set; } = "Ctrl+Alt+M";

    public static readonly JsonSerializerOptions ReadOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static OfflineMapConfig Load(string dataDir, Log log)
    {
        string path = Path.Combine(dataDir, FileName);
        if (!File.Exists(path)) return new OfflineMapConfig();
        try
        {
            var cfg = JsonSerializer.Deserialize<OfflineMapConfig>(File.ReadAllText(path), ReadOpts)
                      ?? new OfflineMapConfig();
            cfg.Map = string.IsNullOrWhiteSpace(cfg.Map) ? "auto" : cfg.Map.Trim();
            cfg.Converter ??= "";
            cfg.ConverterArgs ??= "";
            cfg.Hotkey ??= "";
            cfg.ConverterTimeoutSec = Math.Clamp(cfg.ConverterTimeoutSec, 30, 1800);
            return cfg;
        }
        catch (Exception ex)
        {
            log.Info($"offline-map.json invalid ({ex.Message}); using defaults");
            return new OfflineMapConfig();
        }
    }

    /// <summary>Persist only the "map" override, preserving the other JSON fields the user wrote.</summary>
    public static void SaveMapOverride(string dataDir, string value, Log log)
    {
        try
        {
            Directory.CreateDirectory(dataDir);
            string path = Path.Combine(dataDir, FileName);
            JsonObject obj;
            if (File.Exists(path))
            {
                try { obj = JsonNode.Parse(File.ReadAllText(path), documentOptions: new JsonDocumentOptions
                      { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) as JsonObject ?? new JsonObject(); }
                catch { obj = new JsonObject(); }
            }
            else obj = new JsonObject();
            obj["map"] = value;
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, obj.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + Environment.NewLine);
            File.Move(tmp, path, overwrite: true);
        }
        catch (Exception ex) { log.Info("could not save map override: " + ex.Message); }
    }
}

internal static class MapLocator
{
    /// <summary>
    /// Map id from %TEMP%\__temp&lt;aces pid&gt;.wrpl (header "levels/&lt;map&gt;.bin").
    /// WARNING: this is NOT the live battle map.  The temp replay is created at battle start but
    /// its header only changes to the just-finished battle's map at match end (observed
    /// 2026-12-22: using it for live selection labelled every match as the previous map; all
    /// terrain AGL was therefore sampled from the wrong map).  OfflineMap now uses it ONLY to
    /// label the battle that just ended for learning map fingerprints.  Returns null when no
    /// temp replay/header is readable.
    /// </summary>
    public static string? DetectCurrentMapId()
    {
        // Diagnostics/tests only: read a replay file chosen by the caller instead of hunting for aces.
        var overrideFile = Environment.GetEnvironmentVariable("WTHUD_TEMP_REPLAY_FILE");
        if (!string.IsNullOrWhiteSpace(overrideFile)) return ReadReplayMapId(overrideFile);
        string temp = Path.GetTempPath();
        try
        {
            var pids = new List<int>();
            foreach (var p in Process.GetProcessesByName("aces")) pids.Add(p.Id);
            // Prefer the replay owned by the running game process.
            foreach (var pid in pids)
            {
                var id = ReadReplayMapId(Path.Combine(temp, $"__temp{pid}.wrpl"));
                if (id is not null) return id;
            }
            // Some setups launch the game under another wrapper name; accept a very recent temp replay.
            var newest = Directory.EnumerateFiles(temp, "__temp*.wrpl")
                .Select(p => (Path: p, Time: SafeMtime(p)))
                .Where(x => x.Time != DateTime.MinValue && (DateTime.UtcNow - x.Time).TotalMinutes < 15)
                .OrderByDescending(x => x.Time).FirstOrDefault();
            if (newest.Path is not null) return ReadReplayMapId(newest.Path);
        }
        catch { }
        return null;
    }

    private static DateTime SafeMtime(string path)
    {
        try { return File.GetLastWriteTimeUtc(path); } catch { return DateTime.MinValue; }
    }

    /// <summary>Read only the first 8 KB of a temp .wrpl and extract levels/&lt;id&gt;.bin.</summary>
    public static string? ReadReplayMapId(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var buf = new byte[8192];
            int n = fs.Read(buf, 0, buf.Length);
            if (n <= 0) return null;
            ReadOnlySpan<byte> span = buf.AsSpan(0, n);
            ReadOnlySpan<byte> prefix = "levels/"u8;
            int start = span.IndexOf(prefix);
            if (start < 0) return null;
            start += prefix.Length;
            int end = span[start..].IndexOf(".bin"u8);
            if (end <= 0 || end > 80) return null;
            var raw = span.Slice(start, end);
            foreach (byte c in raw)
                if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-'))
                    return null;
            string id = Encoding.ASCII.GetString(raw).Trim();
            return id.Length > 0 ? id : null;
        }
        catch { return null; }
    }
}

internal sealed record ConversionResult(bool Ok, int ExitCode, string Summary);

internal static class MapConverter
{
    public static bool IsConfigured(OfflineMapConfig cfg) =>
        !string.IsNullOrWhiteSpace(cfg.Converter) && !string.IsNullOrWhiteSpace(cfg.ConverterArgs);

    public static async Task<ConversionResult> RunAsync(OfflineMapConfig cfg, string mapId, string terrainRoot,
        string dataDir, Log log, CancellationToken ct)
    {
        string exe = Environment.ExpandEnvironmentVariables(cfg.Converter.Trim());
        string args = Expand(cfg.ConverterArgs, mapId, terrainRoot, dataDir);
        log.Info($"auto-convert start: map={mapId} exe={exe} args={args}");
        var psi = new ProcessStartInfo
        {
            FileName = exe,
            Arguments = args,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = Directory.Exists(dataDir) ? dataDir : AppContext.BaseDirectory,
        };
        try
        {
            using var proc = new Process { StartInfo = psi };
            if (!proc.Start())
                return new ConversionResult(false, -1, "converter did not start");
            var stdout = proc.StandardOutput.ReadToEndAsync();
            var stderr = proc.StandardError.ReadToEndAsync();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(cfg.ConverterTimeoutSec));
            try { await proc.WaitForExitAsync(timeout.Token); }
            catch (OperationCanceledException)
            {
                try { proc.Kill(entireProcessTree: true); } catch { }
                return new ConversionResult(false, -1, $"converter timeout after {cfg.ConverterTimeoutSec}s");
            }
            string outText = await stdout;
            string errText = await stderr;
            string tail = Tail(string.IsNullOrWhiteSpace(errText) ? outText : outText + "\n" + errText, 1800);
            bool ok = proc.ExitCode == 0;
            log.Info($"auto-convert {(ok ? "done" : "FAILED")}: map={mapId} exit={proc.ExitCode}");
            if (!string.IsNullOrWhiteSpace(tail)) log.Info("converter output: " + tail.Replace("\r", "").Replace("\n", " | "));
            return new ConversionResult(ok, proc.ExitCode, tail);
        }
        catch (Exception ex)
        {
            log.Info($"auto-convert error: map={mapId} {ex.GetType().Name}: {ex.Message}");
            return new ConversionResult(false, -1, ex.Message);
        }
    }

    private static string Expand(string template, string mapId, string terrainRoot, string dataDir)
    {
        string game = Environment.GetEnvironmentVariable("WTHUD_WT_GAME")
                      ?? @"D:\Program Files (x86)\Steam\steamapps\common\War Thunder";
        return template
            .Replace("{map}", mapId, StringComparison.Ordinal)
            .Replace("{pool}", terrainRoot, StringComparison.Ordinal)
            .Replace("{terrain}", terrainRoot, StringComparison.Ordinal)
            .Replace("{data}", dataDir, StringComparison.Ordinal)
            .Replace("{game}", game, StringComparison.Ordinal);
    }

    private static string Tail(string text, int max)
    {
        text = text.Trim();
        return text.Length <= max ? text : text[^max..];
    }
}

/// <summary>Minimal global hotkey poller (GetAsyncKeyState, no window/message loop needed).</summary>
internal sealed class HotkeyWatcher
{
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);

    private readonly List<int> _mods = new();
    private readonly int _vk;
    private bool _wasDown;
    public string Spec { get; }

    private HotkeyWatcher(string spec, List<int> mods, int vk)
    { Spec = spec; _mods = mods; _vk = vk; }

    public static HotkeyWatcher? Create(string? spec, Log log)
    {
        spec = (spec ?? "").Trim();
        if (spec.Length == 0 || spec.Equals("none", StringComparison.OrdinalIgnoreCase)
            || spec.Equals("off", StringComparison.OrdinalIgnoreCase)) return null;
        var mods = new List<int>();
        int vk = 0;
        foreach (var raw in spec.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string k = raw.ToUpperInvariant();
            switch (k)
            {
                case "CTRL": case "CONTROL": mods.Add(0x11); break;
                case "ALT": case "MENU": mods.Add(0x12); break;
                case "SHIFT": mods.Add(0x10); break;
                case "WIN": case "WINDOWS": mods.Add(0x5B); break;
                default:
                    vk = KeyNameToVk(k);
                    if (vk == 0)
                    {
                        log.Info($"hotkey '{spec}' not supported (use Ctrl/Alt/Shift + A-Z/0-9/F1-F12, arrows, PgUp/PgDn, Space/Tab/Enter, OEM symbols, NUM0-9 or MOUSE1-5); disabled");
                        return null;
                    }
                    break;
            }
        }
        if (vk == 0) { log.Info($"hotkey '{spec}' has no key; disabled"); return null; }
        return new HotkeyWatcher(spec, mods, vk);
    }

    /// <summary>Accepted key names mirror the HUD capture page (KeyBinding.NameToVk + mouse keys).</summary>
    private static int KeyNameToVk(string k)
    {
        if (k.Length == 1 && ((k[0] >= 'A' && k[0] <= 'Z') || (k[0] >= '0' && k[0] <= '9')))
            return k[0];
        if (k.StartsWith("F", StringComparison.Ordinal) && int.TryParse(k[1..], out int f) && f >= 1 && f <= 12)
            return 0x70 + f - 1;
        if (k.Length == 4 && k.StartsWith("NUM", StringComparison.Ordinal) && k[3] >= '0' && k[3] <= '9')
            return 0x60 + (k[3] - '0');
        return k switch
        {
            "MOUSE1" or "LMB" or "MOUSEL" or "MOUSELEFT" or "LBUTTON" or "VK_LBUTTON" => 0x01,
            "MOUSE2" or "RMB" or "MOUSER" or "MOUSERIGHT" or "RBUTTON" or "VK_RBUTTON" => 0x02,
            "MOUSE3" or "MMB" or "MOUSEM" or "MOUSEMIDDLE" or "MBUTTON" or "VK_MBUTTON" => 0x04,
            "MOUSE4" or "X1" or "XBUTTON1" or "MOUSEBACK" or "MOUSE_BACK" => 0x05,
            "MOUSE5" or "X2" or "XBUTTON2" or "MOUSEFORWARD" or "MOUSE_FORWARD" => 0x06,
            "TAB" => 0x09,
            "SPACE" => 0x20,
            "ENTER" or "RETURN" => 0x0D,
            "ESC" or "ESCAPE" => 0x1B,
            "UP" => 0x26,
            "DOWN" => 0x28,
            "LEFT" => 0x25,
            "RIGHT" => 0x27,
            "PGUP" or "PAGEUP" => 0x21,
            "PGDN" or "PAGEDOWN" => 0x22,
            "HOME" => 0x24,
            "END" => 0x23,
            "INSERT" or "INS" => 0x2D,
            "DELETE" or "DEL" => 0x2E,
            "BACKSPACE" or "BACK" => 0x08,
            "`" or "~" or "OEMTILDE" or "OEM3" => 0xC0,
            "-" or "OEMMINUS" => 0xBD,
            "=" or "OEMPLUS" => 0xBB,
            "[" or "OEMOPENBRACKETS" or "OEM4" => 0xDB,
            "]" or "OEMCLOSEBRACKETS" or "OEM6" => 0xDD,
            "\\" or "OEMPIPE" or "OEM5" or "OEMBACKSLASH" => 0xDC,
            ";" or "OEMSEMICOLON" or "OEM1" => 0xBA,
            "'" or "OEMQUOTES" or "OEM7" => 0xDE,
            "," or "OEMCOMMA" => 0xBC,
            "." or "OEMPERIOD" => 0xBE,
            "/" or "OEMQUESTION" or "OEM2" => 0xBF,
            "OEM8" => 0xDF,
            "OEM102" => 0xE2,
            _ => 0,
        };
    }

    /// <summary>True exactly once on the rising edge while all modifiers are held.</summary>
    public bool Pressed()
    {
        bool modsDown = true;
        foreach (int m in _mods)
        {
            if ((GetAsyncKeyState(m) & 0x8000) == 0) { modsDown = false; break; }
        }
        bool down = modsDown && (GetAsyncKeyState(_vk) & 0x8000) != 0;
        bool edge = down && !_wasDown;
        _wasDown = down;
        return edge;
    }
}
