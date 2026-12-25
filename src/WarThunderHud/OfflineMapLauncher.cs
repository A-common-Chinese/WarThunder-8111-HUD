// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using WtHud.Hud;

namespace WtHud;

/// <summary>
/// Starts the optional WtHud.OfflineMap companion automatically when local terrain rasters
/// have already been downloaded/converted (<c>&lt;data&gt;\terrain\maps\&lt;id&gt;\metadata.json + data</c>).
/// The companion is only a subprocess; the HUD still reads its agl-feed.json exactly as before.
/// Opt out with <c>--no-offlinemap</c> or <c>WTHUD_NO_OFFLINEMAP=1</c>; an already-running
/// companion (manually started or left from a previous run) is reused and never killed here.
/// </summary>
internal static class OfflineMapLauncher
{
    private const string ExeName = "WtHud.OfflineMap.exe";
    private const string ProcessName = "WtHud.OfflineMap";
    private static readonly object Gate = new();
    private static Process? _child;

    internal static string TerrainRootFor(string dataDir)
    {
        var env = Environment.GetEnvironmentVariable("WTHUD_TERRAIN_DIR");
        return string.IsNullOrWhiteSpace(env) ? Path.Combine(dataDir, "terrain") : env;
    }

    /// <summary>True when at least one complete cached terrain map exists (metadata.json + raster).</summary>
    internal static bool HasCachedTerrain(string terrainRoot)
    {
        try
        {
            var maps = Path.Combine(terrainRoot, "maps");
            if (!Directory.Exists(maps)) return false;
            foreach (var dir in Directory.EnumerateDirectories(maps))
            {
                var meta = Path.Combine(dir, "metadata.json");
                if (!File.Exists(meta)) continue;
                string id = Path.GetFileName(dir);
                if (File.Exists(Path.Combine(dir, id + ".data"))) return true;
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(meta));
                    if (doc.RootElement.TryGetProperty("output", out var output)
                        && output.TryGetProperty("data_file", out var df)
                        && df.GetString() is { Length: > 0 } name
                        && File.Exists(Path.Combine(dir, name))) return true;
                }
                catch { /* malformed/partial map: ignore */ }
            }
            return false;
        }
        catch { return false; }
    }

    internal static string? FindExe(string baseDir)
    {
        var env = Environment.GetEnvironmentVariable("WTHUD_OFFLINEMAP_EXE");
        if (!string.IsNullOrWhiteSpace(env) && File.Exists(env)) return Path.GetFullPath(env);
        foreach (var candidate in new[]
                 {
                     Path.Combine(baseDir, ExeName),
                     Path.Combine(baseDir, "tools", "offline-map", ExeName),
                     Path.Combine(baseDir, "tools", "offline-map", "bin", "Release", "net8.0", ExeName),
                     Path.Combine(baseDir, "tools", "offline-map", "bin", "Release", "net8.0", "win-x64", ExeName),
                 })
            if (File.Exists(candidate)) return candidate;
        return null;
    }

    internal static bool IsCompanionRunning()
    {
        try
        {
            return Process.GetProcessesByName(ProcessName).Any(p =>
            {
                try { return !p.HasExited; } catch { return false; }
            });
        }
        catch { return false; }
    }

    /// <summary>Auto-start at HUD overlay startup (after the single-instance lock is owned).</summary>
    public static void TryAutoStart(string dataDir, bool demo)
    {
        if (demo)
        {
            Log.Info("offline-map auto-start skipped (demo mode)");
            return;
        }
        if (Environment.GetEnvironmentVariable("WTHUD_NO_OFFLINEMAP") == "1")
        {
            Log.Info("offline-map auto-start disabled by WTHUD_NO_OFFLINEMAP=1");
            return;
        }
        lock (Gate)
        {
            if (_child is { HasExited: false }) return;
            string terrainRoot = TerrainRootFor(dataDir);
            if (!HasCachedTerrain(terrainRoot))
            {
                Log.Info("offline-map auto-start: no cached terrain maps (manual companion launch remains available)");
                return;
            }
            string? exe = FindExe(AppContext.BaseDirectory);
            if (exe is null)
            {
                Log.Warn("offline-map auto-start: cached terrain found but WtHud.OfflineMap.exe is missing",
                    ("terrain", terrainRoot));
                return;
            }
            // WTHUD_OFFLINEMAP_FORCE=1 is a diagnostic escape hatch (e.g. separate data dirs /
            // testing auto-start while another companion process happens to be running).
            bool force = Environment.GetEnvironmentVariable("WTHUD_OFFLINEMAP_FORCE") == "1";
            if (!force && IsCompanionRunning())
            {
                Log.Info("offline-map auto-start: companion already running — reusing it");
                return;
            }
            try
            {
                string logPath = Path.Combine(dataDir, "offline-map.log");
                var psi = new ProcessStartInfo
                {
                    FileName = exe,
                    WorkingDirectory = Path.GetDirectoryName(exe) ?? AppContext.BaseDirectory,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
                psi.ArgumentList.Add("--data");
                psi.ArgumentList.Add(dataDir);
                psi.ArgumentList.Add("--log");
                psi.ArgumentList.Add(logPath);
                psi.ArgumentList.Add("--parent-pid");
                psi.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
                var child = Process.Start(psi);
                _child = child;
                Log.Info("offline-map auto-start: launched companion because cached terrain exists",
                    ("exe", exe), ("terrain", terrainRoot),
                    ("maps", Directory.GetDirectories(Path.Combine(terrainRoot, "maps")).Length.ToString(CultureInfo.InvariantCulture)),
                    ("pid", child?.Id.ToString(CultureInfo.InvariantCulture) ?? "?"));
            }
            catch (Exception ex)
            {
                Log.Warn("offline-map auto-start failed", ("error", ex.Message));
            }
        }
    }

    /// <summary>Stop only the companion started by this HUD process; reused/external instances are left alone.</summary>
    public static void Stop()
    {
        lock (Gate)
        {
            var child = _child;
            _child = null;
            if (child is null) return;
            try
            {
                if (!child.HasExited)
                {
                    child.Kill(entireProcessTree: true);
                    child.WaitForExit(1500);
                }
            }
            catch { /* already gone */ }
            try { child.Dispose(); } catch { }
        }
    }
}
