// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using WtHud.Customization;
using WtHud.Engine;

namespace WtHud;

public static partial class Program
{
    /// <summary>
    /// Import an official incremental HUD overlay (extras-only: hud-units.json + hud-variables.json
    /// + optional hud-features.json; NO layout/modules). Merges by ID/key without touching the
    /// current layout:
    ///   * hud-units.json: merge units[] by units[].id (incoming same-id wins; local-only kept);
    ///   * hud-variables.json: local-first (seed missing defaults, never overwrite user settings);
    ///   * feature "custom" is enabled so the custom unit renders in the current layout;
    ///   * backup of the affected files in data\backup-overlay-*; idempotent.
    ///
    /// Usage: WtHud.exe overlayimport &lt;overlay-folder&gt; [dataDir]
    /// </summary>
    private static int OverlayImport(string[] args)
    {
        const string usage = "usage: WtHud.exe overlayimport <overlay-folder> [dataDir]";
        if (args.Length < 2 || string.IsNullOrWhiteSpace(args[1]) || !Directory.Exists(args[1]))
        {
            Console.Error.WriteLine(usage);
            return 2;
        }
        string folder = Path.GetFullPath(args[1]);
        string dataDir = Path.GetFullPath(args.Length > 2 ? args[2] : WtHud.AppPaths.DataDirectory);
        try
        {
            // Official incremental HUD layout is extras-only. A full style (layout/modules) must go
            // through the normal layout importer, not silently overwrite the user's layout here.
            if (Directory.GetFiles(folder, "*.hudlayout", SearchOption.TopDirectoryOnly).Length > 0
                || Directory.GetFiles(folder, "*.hudmodules", SearchOption.TopDirectoryOnly).Length > 0
                || File.Exists(Path.Combine(folder, "hud-layout.json"))
                || File.Exists(Path.Combine(folder, "hud-modules.hudmodules")))
            {
                Console.Error.WriteLine("overlayimport: expected an extras-only overlay (hud-units/hud-variables/hud-features), but the folder also contains a layout/modules file; use the normal layout importer for full styles.");
                return 2;
            }
            string unitsPath = Path.Combine(folder, "hud-units.json");
            string varsPath = Path.Combine(folder, "hud-variables.json");
            string featPath = Path.Combine(folder, "hud-features.json");
            if (!File.Exists(unitsPath) && !File.Exists(varsPath) && !File.Exists(featPath))
            {
                Console.Error.WriteLine("overlayimport: no hud-units.json / hud-variables.json / hud-features.json in " + folder);
                return 2;
            }
            Directory.CreateDirectory(dataDir);

            // Backup current affected files (best effort; unchanged data never blocks the import).
            string backupDir = "";
            try
            {
                var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                var existing = new[] { "hud-units.json", "hud-variables.json", "hud-features.json", "hud-bus.json", "hud-bus-remarks.json" }
                    .Select(n => Path.Combine(dataDir, n)).Where(File.Exists).ToList();
                if (existing.Count > 0)
                {
                    backupDir = Path.Combine(dataDir, "backup-overlay-" + stamp);
                    int n = 1;
                    while (Directory.Exists(backupDir)) backupDir = Path.Combine(dataDir, "backup-overlay-" + stamp + "-" + (++n));
                    Directory.CreateDirectory(backupDir);
                    foreach (var f in existing) File.Copy(f, Path.Combine(backupDir, Path.GetFileName(f)), overwrite: true);
                }
            }
            catch { backupDir = ""; }

            // ---- hud-variables.json: local-first seed (never overwrite user's n/Δ/switch) ----
            int varsAdded = 0, varsKept = 0;
            var varsTarget = Path.Combine(dataDir, "hud-variables.json");
            if (File.Exists(varsPath))
            {
                var incRoot = JsonNode.Parse(File.ReadAllText(varsPath)) as JsonObject
                              ?? throw new InvalidDataException("hud-variables.json is not an object");
                if (incRoot["variables"] is JsonObject incVars)
                {
                    JsonObject locRoot;
                    try { locRoot = File.Exists(varsTarget) ? JsonNode.Parse(File.ReadAllText(varsTarget)) as JsonObject ?? new JsonObject() : new JsonObject(); }
                    catch { locRoot = new JsonObject(); }
                    if (locRoot["variables"] is not JsonObject locVars)
                    {
                        locVars = new JsonObject();
                        locRoot["variables"] = locVars;
                    }
                    locRoot["schemaVersion"] ??= 1;
                    foreach (var pair in incVars)
                    {
                        if (locVars.ContainsKey(pair.Key)) { varsKept++; continue; }
                        locVars[pair.Key] = pair.Value?.DeepClone();
                        varsAdded++;
                    }
                    File.WriteAllText(varsTarget, locRoot.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
                }
            }

            // ---- hud-units.json: merge units[] by id ----
            int unitsAdded = 0, unitsUpdated = 0, unitsKept = 0;
            if (File.Exists(unitsPath))
            {
                var incoming = HudUnitDocument.Load(unitsPath)
                               ?? throw new InvalidDataException("hud-units.json could not be parsed");
                // Expressions may reference runtime alert vars (alert_terrain_impact, ...) and user vars.
                var extraFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var n in HudRuntimeVariables.Names) extraFields.Add(n);
                foreach (var n in HudClockVariables.Create().Keys) extraFields.Add(n);
                foreach (var n in HudVariableStore.Load(dataDir).Variables.Keys) extraFields.Add(n);
                if (File.Exists(varsPath))
                {
                    try
                    {
                        if (JsonNode.Parse(File.ReadAllText(varsPath)) is JsonObject vr && vr["variables"] is JsonObject vv)
                            foreach (var p in vv) extraFields.Add(p.Key);
                    }
                    catch { }
                }
                var errors = incoming.Validate(extraFields);
                if (errors.Count > 0)
                {
                    foreach (var e in errors) Console.Error.WriteLine("invalid: " + e);
                    return 3;
                }
                string target = Path.Combine(dataDir, "hud-units.json");
                HudUnitDocument? local = null;
                if (File.Exists(target))
                {
                    try { local = HudUnitDocument.Load(target); } catch { local = null; }
                }
                var localUnits = local?.Units ?? new List<HudUnitRecord>();
                var incomingIds = new HashSet<string>(incoming.Units.Select(u => u.Id), StringComparer.OrdinalIgnoreCase);
                var mergedUnits = new List<HudUnitRecord>();
                foreach (var u in localUnits)
                {
                    if (incomingIds.Contains(u.Id)) continue;
                    mergedUnits.Add(u);
                    unitsKept++;
                }
                foreach (var u in incoming.Units)
                {
                    if (localUnits.Any(l => string.Equals(l.Id, u.Id, StringComparison.OrdinalIgnoreCase))) unitsUpdated++;
                    else unitsAdded++;
                    mergedUnits.Add(u);
                }
                var combined = new HudUnitDocument
                {
                    SchemaVersion = incoming.SchemaVersion,
                    Id = incoming.Id,
                    Name = incoming.Name,
                    Author = incoming.Author,
                    Version = incoming.Version,
                    Description = incoming.Description,
                    Units = mergedUnits,
                };
                combined.Save(target);
            }

            // ---- enable the custom-unit feature (in 1.0 this syncs hud-bus.json) ----
            var features = HudFeatureFile.Load(dataDir);
            if (File.Exists(featPath))
            {
                try
                {
                    var fr = JsonNode.Parse(File.ReadAllText(featPath)) as JsonObject;
                    if (fr?["features"] is JsonObject ff)
                        foreach (var p in ff)
                            if (p.Value is JsonValue jv && jv.TryGetValue(out bool b)) features.Set(p.Key, b);
                }
                catch { /* keep custom=true below */ }
            }
            features.Set("custom", true);
            if (string.IsNullOrWhiteSpace(features.CustomUnitFile)) features.CustomUnitFile = "hud-units.json";
            features.Save(dataDir);

            Console.WriteLine($"overlay imported: {Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))}"
                + $"  units added={unitsAdded} updated={unitsUpdated} kept-local={unitsKept}"
                + $"  vars added={varsAdded} kept-local={varsKept}"
                + $"  custom=true" + (backupDir.Length > 0 ? $"  backup={backupDir}" : ""));
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("overlayimport failed: " + ex.Message);
            return 3;
        }
    }
}
