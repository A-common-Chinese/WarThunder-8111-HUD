// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3.0 or later.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using WtHud.Engine;

namespace WtHud.Bus;

/// <summary>
/// MFD id policy on save: compare control-key behavior with the previous document. Only
/// non-incremental control-key changes append a new id segment and archive the old id document
/// into backup-mfd-*; pure additions and presentation changes keep the id.
/// </summary>
public static class MfdDocumentPolicy
{
    public const string OfficialRoot = MfdId.OfficialRoot;

    public static string ControlSignature(HudPageDocument doc)
    {
        var controls = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var c in doc.Controls.OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            controls[c.Id] = string.Join("|", c.Type, Canon(c.Default), c.Parent ?? "", c.Scope ?? "");
        }
        var itemBindings = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var item in doc.Pages.SelectMany(p => p.Items))
        {
            if (!string.IsNullOrWhiteSpace(item.ControlId)) itemBindings[item.Id] = item.ControlId!;
        }
        return JsonSerializer.Serialize(new { controls, itemBindings });
    }

    private static string Canon(JsonNode? n) => n?.ToJsonString() ?? "null";

    private static Dictionary<string, string> ControlDefs(HudPageDocument doc) =>
        doc.Controls.ToDictionary(c => c.Id, c => string.Join("|", c.Type, Canon(c.Default), c.Parent ?? "", c.Scope ?? ""), StringComparer.Ordinal);

    private static Dictionary<string, string> ItemControls(HudPageDocument doc)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var item in doc.Pages.SelectMany(p => p.Items))
            map[item.Id] = item.ControlId ?? "";
        return map;
    }

    /// <summary>True when existing control keys changed behavior; additions and presentation edits do not count.</summary>
    public static bool ControlKeysChanged(HudPageDocument previous, HudPageDocument next)
    {
        var pc = ControlDefs(previous);
        var nc = ControlDefs(next);
        foreach (var (id, def) in pc)
        {
            if (!nc.TryGetValue(id, out var now) || now != def) return true; // modified or deleted control key
        }
        var pi = ItemControls(previous);
        var ni = ItemControls(next);
        foreach (var item in next.Pages.SelectMany(p => p.Items))
        {
            if (!pi.TryGetValue(item.Id, out var oldCtrl)) continue; // new item: addition
            var newCtrl = ni[item.Id];
            if (!string.Equals(oldCtrl, newCtrl, StringComparison.Ordinal))
            {
                // empty -> control id is the one-time official rebind of a legacy delegate row
                // (row.showHud / row.ladder / row.fpm / row.splashEnabled); it preserves behavior
                // and must not append an MFD id segment.
                if (string.IsNullOrWhiteSpace(oldCtrl) && !string.IsNullOrWhiteSpace(newCtrl)) continue;
                return true; // rebinding existing row / removing its control
            }
        }
        return false;
    }

    public static bool IsPureAdditive(HudPageDocument previous, HudPageDocument next) => !ControlKeysChanged(previous, next);

    public static string NewScratchId(string? dataDir = null)
    {
        var device = DeviceId.GetOrCreate();
        return MfdId.NewRoot(device, KnownIds(dataDir));
    }

    public static List<string> KnownIds(string? dataDir)
    {
        var ids = new List<string>();
        if (string.IsNullOrWhiteSpace(dataDir) || !Directory.Exists(dataDir)) return ids;
        try
        {
            var active = Path.Combine(dataDir, "mfd-pages.json");
            if (File.Exists(active))
            {
                try { var d = HudPageDocument.Load(active); if (d is not null && !string.IsNullOrWhiteSpace(d.Id)) ids.Add(d.Id); } catch { }
            }
            foreach (var dir in Directory.EnumerateDirectories(dataDir, "backup-mfd-*"))
            {
                var pf = Path.Combine(dir, "mfd-pages.json");
                if (File.Exists(pf))
                {
                    try { var d = HudPageDocument.Load(pf); if (d is not null && !string.IsNullOrWhiteSpace(d.Id)) ids.Add(d.Id); } catch { }
                }
                var idf = Path.Combine(dir, "mfd-id.txt");
                if (File.Exists(idf))
                {
                    try { var s = File.ReadAllText(idf).Trim(); if (!string.IsNullOrWhiteSpace(s)) ids.Add(s); } catch { }
                }
            }
        }
        catch { }
        return ids.Distinct(StringComparer.Ordinal).ToList();
    }

    /// <summary>Load previous document at path; apply id bump + archive if control keys changed, then write.</summary>
    public static void PrepareSave(HudPageDocument doc, string path)
    {
        var dataDir = Path.GetDirectoryName(path) ?? WtHud.AppPaths.DataDirectory;
        HudPageDocument? previous = null;
        if (File.Exists(path))
        {
            try { previous = HudPageDocument.Load(path); } catch { }
        }
        if (string.IsNullOrWhiteSpace(doc.Id)) doc.Id = MfdId.OfficialRoot;
        if (previous is not null)
        {
            if (string.IsNullOrWhiteSpace(previous.Id)) previous.Id = MfdId.OfficialRoot;
            if (string.Equals(doc.Id, previous.Id, StringComparison.Ordinal))
            {
                if (ControlKeysChanged(previous, doc))
                {
                    var known = KnownIds(dataDir);
                    known.Add(previous.Id);
                    doc.Id = MfdId.Append(previous.Id, DeviceId.GetOrCreate(), known);
                    Archive(previous, dataDir, previous.Id, "non-incremental-save");
                }
            }
            else
            {
                // explicit id change (new scratch / manually bumped): archive the replaced doc
                Archive(previous, dataDir, previous.Id, "id-changed");
            }
        }
        if (!MfdId.IsValid(doc.Id, out _)) doc.Id = MfdId.OfficialRoot;
    }

    public static string Archive(HudPageDocument doc, string dataDir, string? id = null, string reason = "backup")
    {
        Directory.CreateDirectory(dataDir);
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var dir = Path.Combine(dataDir, "backup-mfd-" + stamp);
        var n = 1;
        while (Directory.Exists(dir)) dir = Path.Combine(dataDir, "backup-mfd-" + stamp + "-" + (++n).ToString(CultureInfo.InvariantCulture));
        Directory.CreateDirectory(dir);
        doc.SaveRaw(Path.Combine(dir, "mfd-pages.json"));
        File.WriteAllText(Path.Combine(dir, "mfd-id.txt"), (id ?? doc.Id) ?? "");
        File.WriteAllText(Path.Combine(dir, "reason.txt"), reason);
        // archive bus + remarks so custom switches/parents can be restored together
        foreach (var name in new[] { HudControlBus.FileName, HudControlBus.RemarksFileName })
        {
            var src = Path.Combine(dataDir, name);
            if (File.Exists(src)) { try { File.Copy(src, Path.Combine(dir, name), overwrite: true); } catch { } }
        }
        return dir;
    }
}
