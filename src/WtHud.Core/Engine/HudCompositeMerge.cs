// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Text.Json;

namespace WtHud.Engine;

public enum CompositeResolution
{
    /// <summary>Use the incoming definition (replaces local same-id definition; references stay).</summary>
    UseIncoming,
    /// <summary>Keep the local definition; drop the incoming conflicting definition.</summary>
    KeepLocal,
    /// <summary>Import the incoming definition under a new user id and rewrite incoming references.</summary>
    RenameIncoming,
}

public sealed record CompositeConflict(
    string Id, string Name, string LocalVersion, string IncomingVersion,
    string LocalSummary, string IncomingSummary);

public sealed class CompositeMergePlan
{
    public List<CompositeConflict> Conflicts { get; init; } = new();
    public Dictionary<string, CompositeResolution> Resolutions { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> RenameMap { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public HudCompositeFile Merged { get; init; } = new();
    public List<HudCompositeDef> IncomingKept { get; init; } = new();
}

/// <summary>
/// Import-time merge of user composite libraries. Official definitions are never overwritten;
/// conflicts can keep local, take incoming, or rename incoming and rewrite incoming references.
/// </summary>
public static class HudCompositeMerge
{
    private static string Canonical(HudCompositeDef def) =>
        new HudCompositeFile { Composites = { def } }.ToJson();

    private static string Summary(HudCompositeDef def) =>
        $"{def.Parts.Count} parts" + (def.Params.Count > 0 ? $", {def.Params.Count} params" : "") +
        (string.IsNullOrWhiteSpace(def.Author) ? "" : ", " + def.Author);

    public static List<CompositeConflict> Analyze(HudCompositeFile local, HudCompositeFile incoming)
    {
        var localById = local.Composites.Where(d => !d.IsOfficial)
            .GroupBy(d => d.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var conflicts = new List<CompositeConflict>();
        foreach (var inc in incoming.Composites)
        {
            if (inc.IsOfficial || string.IsNullOrWhiteSpace(inc.Id)) continue;
            if (!localById.TryGetValue(inc.Id, out var loc)) continue;
            if (string.Equals(Canonical(loc), Canonical(inc), StringComparison.Ordinal)) continue;
            conflicts.Add(new CompositeConflict(inc.Id, inc.Name, loc.Version, inc.Version, Summary(loc), Summary(inc)));
        }
        return conflicts;
    }

    public static CompositeMergePlan Build(HudCompositeFile local, HudCompositeFile incoming,
        IReadOnlyDictionary<string, CompositeResolution>? resolutions = null,
        Func<string, string>? renameFactory = null)
    {
        var conflicts = Analyze(local, incoming);
        var res = new Dictionary<string, CompositeResolution>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in conflicts)
            res[c.Id] = resolutions is not null && resolutions.TryGetValue(c.Id, out var r) ? r : CompositeResolution.RenameIncoming;
        var localUsers = local.Composites.Where(d => !d.IsOfficial && !string.IsNullOrWhiteSpace(d.Id)).ToList();
        var localById = localUsers.GroupBy(d => d.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var merged = new HudCompositeFile { SchemaVersion = local.SchemaVersion };
        merged.Composites.AddRange(localUsers);
        var renameMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var incomingAdded = new List<HudCompositeDef>();
        var kept = new List<HudCompositeDef>();
        foreach (var inc in incoming.Composites)
        {
            if (inc.IsOfficial || string.IsNullOrWhiteSpace(inc.Id)) continue;
            if (localById.TryGetValue(inc.Id, out var loc))
            {
                if (string.Equals(Canonical(loc), Canonical(inc), StringComparison.Ordinal)) continue;
                var action = res.TryGetValue(inc.Id, out var a) ? a : CompositeResolution.RenameIncoming;
                if (action == CompositeResolution.KeepLocal) continue;
                if (action == CompositeResolution.UseIncoming)
                {
                    merged.Composites.RemoveAll(d => string.Equals(d.Id, inc.Id, StringComparison.OrdinalIgnoreCase));
                    var taken = HudCompositeStore.CloneDefinition(inc, inc.Id, inc.Name, HudCompositeStore.NamespaceUser);
                    merged.Composites.Add(taken);
                    incomingAdded.Add(taken);
                    kept.Add(taken);
                    continue;
                }
                var newId = renameFactory?.Invoke(inc.Id) ?? HudCompositeStore.NewUserId(inc.Name + " imported");
                var guard = 2;
                while (localById.ContainsKey(newId) || incoming.Composites.Any(d => string.Equals(d.Id, newId, StringComparison.OrdinalIgnoreCase)))
                    newId = renameFactory?.Invoke(inc.Id + "-" + guard++) ?? HudCompositeStore.NewUserId(inc.Name + " imported " + guard++);
                renameMap[inc.Id] = newId;
                var renamed = HudCompositeStore.CloneDefinition(inc, newId, inc.Name + "（导入）", HudCompositeStore.NamespaceUser);
                merged.Composites.Add(renamed);
                incomingAdded.Add(renamed);
                kept.Add(renamed);
                continue;
            }
            var copy = HudCompositeStore.CloneDefinition(inc, inc.Id, inc.Name, HudCompositeStore.NamespaceUser);
            merged.Composites.Add(copy);
            incomingAdded.Add(copy);
            kept.Add(copy);
        }
        // Nested references inside incoming definitions follow renamed targets.
        if (renameMap.Count > 0)
        {
            foreach (var def in incomingAdded)
                foreach (var part in def.Parts)
                    if (!string.IsNullOrWhiteSpace(part.CompositeId)
                        && renameMap.TryGetValue(part.CompositeId, out var target))
                        part.CompositeId = target;
        }
        return new CompositeMergePlan
        {
            Conflicts = conflicts, Resolutions = res, RenameMap = renameMap, Merged = merged, IncomingKept = kept,
        };
    }

    /// <summary>Replaces quoted ids in serialized JSON (both raw and JSON-escaped forms).</summary>
    public static string RewriteText(string? text, IReadOnlyDictionary<string, string> renameMap)
    {
        if (string.IsNullOrEmpty(text) || renameMap.Count == 0) return text ?? "";
        var result = text;
        foreach (var pair in renameMap.OrderByDescending(p => p.Key.Length))
        {
            var rawOld = "\"" + pair.Key + "\"";
            var rawNew = "\"" + pair.Value + "\"";
            var escOld = JsonSerializer.Serialize(pair.Key);
            var escNew = JsonSerializer.Serialize(pair.Value);
            result = result.Replace(rawOld, rawNew, StringComparison.Ordinal).Replace(escOld, escNew, StringComparison.Ordinal);
        }
        return result;
    }

    /// <summary>Rewrites composite references in incoming package layout/modules/color/extras before saving.</summary>
    public static HudProject RewriteProject(HudProject project, IReadOnlyDictionary<string, string> renameMap)
    {
        if (renameMap.Count == 0) return project;
        var opts = HudProjectFiles.JsonOptions;
        return new HudProject
        {
            Layout = JsonSerializer.Deserialize<HudProjectLayoutFile>(
                RewriteText(JsonSerializer.Serialize(project.Layout, opts), renameMap), opts) ?? project.Layout,
            Modules = JsonSerializer.Deserialize<HudModulesFile>(
                RewriteText(JsonSerializer.Serialize(project.Modules, opts), renameMap), opts) ?? project.Modules,
            Color = JsonSerializer.Deserialize<HudColorProject>(
                RewriteText(JsonSerializer.Serialize(project.Color, opts), renameMap), opts) ?? project.Color,
            Warnings = project.Warnings,
            MissingModules = project.MissingModules,
            ConvertedFromLegacy = project.ConvertedFromLegacy,
            Directory = project.Directory,
            Name = project.Name,
            Description = project.Description,
            ExtraFiles = project.ExtraFiles.ToDictionary(p => p.Key, p => RewriteText(p.Value, renameMap), StringComparer.OrdinalIgnoreCase),
        };
    }

    private static readonly HashSet<string> TextExts = new(StringComparer.OrdinalIgnoreCase)
        { ".json", ".hudlayout", ".hudmodules", ".hudcolor", ".hudunits", ".txt", ".md" };

    /// <summary>Copies a folder (layout + extras) to a staging dir while rewriting renamed composite ids.</summary>
    public static void CopyFolderRewritten(string source, string destination, IReadOnlyDictionary<string, string> renameMap)
    {
        Directory.CreateDirectory(destination);
        foreach (var dir in Directory.GetDirectories(source))
        {
            var name = Path.GetFileName(dir);
            if (name.StartsWith("backup", StringComparison.OrdinalIgnoreCase)) continue;
            CopyFolderRewritten(dir, Path.Combine(destination, name), renameMap);
        }
        foreach (var file in Directory.GetFiles(source))
        {
            var name = Path.GetFileName(file);
            if (name.Contains(".old", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".bak", StringComparison.OrdinalIgnoreCase)) continue;
            var target = Path.Combine(destination, name);
            var ext = Path.GetExtension(file);
            if (TextExts.Contains(ext) && new FileInfo(file).Length < 32 * 1024 * 1024)
            {
                var text = File.ReadAllText(file);
                File.WriteAllText(target, RewriteText(text, renameMap));
            }
            else File.Copy(file, target, overwrite: true);
        }
    }
}
