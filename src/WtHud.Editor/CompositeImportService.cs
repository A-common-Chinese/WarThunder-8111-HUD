// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.IO;
using WtHud.Engine;

namespace WtHud.UI.EditorWpf;

/// <summary>
/// UI + CLI shared import path for composite libraries. Interactive callers pass a prompt that
/// returns per-conflict resolutions (or null to cancel); CLI passes null and defaults to
/// RenameIncoming (keep local + import incoming under new ids with rewritten references).
/// </summary>
public static class CompositeImportService
{
    public const string CancelledMessage = "已取消导入（组合图元冲突未处理）";

    private static string ResolvePrompt(List<CompositeConflict> conflicts,
        Func<List<CompositeConflict>, Dictionary<string, CompositeResolution>?>? prompt,
        out Dictionary<string, CompositeResolution>? resolutions)
    {
        resolutions = null;
        if (conflicts.Count == 0) return "";
        if (prompt is null)
        {
            resolutions = conflicts.ToDictionary(c => c.Id, _ => CompositeResolution.RenameIncoming, StringComparer.OrdinalIgnoreCase);
            return "（组合图元冲突 " + conflicts.Count + " 项：已自动重命名包内定义并改写引用）";
        }
        resolutions = prompt(conflicts);
        if (resolutions is null) return CancelledMessage;
        return "（组合图元冲突 " + conflicts.Count + " 项已按选择合并）";
    }

    public static StyleApplyResult ImportPackage(string path, string dataDir,
        Func<List<CompositeConflict>, Dictionary<string, CompositeResolution>?>? prompt)
    {
        HudProject project;
        HudCompositeFile incoming;
        try
        {
            project = HudProjectStore.LoadPackage(path);
            incoming = project.ExtraFiles.TryGetValue(HudCompositeStore.FileName, out var raw) && !string.IsNullOrWhiteSpace(raw)
                ? (HudCompositeFile.FromJson(raw) ?? new HudCompositeFile()) : new HudCompositeFile();
        }
        catch
        {
            return OfficialStyleApplier.ImportPackage(path, dataDir);
        }
        if (!incoming.Composites.Any(d => !d.IsOfficial))
            return OfficialStyleApplier.ImportPackage(path, dataDir);
        var local = HudCompositeStore.Load(dataDir);
        var conflicts = HudCompositeMerge.Analyze(local, incoming);
        var note = ResolvePrompt(conflicts, prompt, out var resolutions);
        if (note == CancelledMessage) return new StyleApplyResult { Ok = false, Message = CancelledMessage };
        var plan = HudCompositeMerge.Build(local, incoming, resolutions);
        string? temp = null;
        try
        {
            var actual = path;
            if (plan.RenameMap.Count > 0)
            {
                var stagedProject = HudCompositeMerge.RewriteProject(project, plan.RenameMap);
                stagedProject.ExtraFiles[HudCompositeStore.FileName] =
                    new HudCompositeFile { SchemaVersion = incoming.SchemaVersion, Composites = plan.IncomingKept }.ToJson();
                temp = Path.Combine(Path.GetTempPath(), "wthud-import-merge-" + Guid.NewGuid().ToString("N") + ".wthudpkg");
                HudProjectStore.SavePackage(stagedProject, temp);
                actual = temp;
            }
            var result = OfficialStyleApplier.ImportPackage(actual, dataDir);
            if (result.Ok && plan.Merged.Composites.Count > 0) HudCompositeStore.Save(dataDir, plan.Merged);
            if (result.Ok && note.Length > 0) result = result with { Message = result.Message + note };
            return result;
        }
        finally
        {
            if (temp is not null) try { File.Delete(temp); } catch { }
        }
    }

    public static StyleApplyResult ImportFolder(string folder, string dataDir, string? color = null,
        string backupPrefix = "import", bool preserveFeatures = false,
        Func<List<CompositeConflict>, Dictionary<string, CompositeResolution>?>? prompt = null)
    {
        if (!Directory.Exists(folder)) return OfficialStyleApplier.ImportFolder(folder, dataDir, color, backupPrefix, preserveFeatures);
        HudCompositeFile incoming;
        try { incoming = HudCompositeStore.Load(folder); }
        catch { return OfficialStyleApplier.ImportFolder(folder, dataDir, color, backupPrefix, preserveFeatures); }
        var hasLayout = Directory.EnumerateFiles(folder, "*", SearchOption.TopDirectoryOnly).Any(f =>
        {
            var n = Path.GetFileName(f).ToLowerInvariant();
            return n.EndsWith(".hudlayout") || n == "hud-layout.json" || n.EndsWith(".wthud-layout.json");
        });
        if (!incoming.Composites.Any(d => !d.IsOfficial) || !hasLayout)
            return OfficialStyleApplier.ImportFolder(folder, dataDir, color, backupPrefix, preserveFeatures);
        var local = HudCompositeStore.Load(dataDir);
        var conflicts = HudCompositeMerge.Analyze(local, incoming);
        var note = ResolvePrompt(conflicts, prompt, out var resolutions);
        if (note == CancelledMessage) return new StyleApplyResult { Ok = false, Message = CancelledMessage };
        var plan = HudCompositeMerge.Build(local, incoming, resolutions);
        string? staged = null;
        try
        {
            var actual = folder;
            if (plan.RenameMap.Count > 0)
            {
                staged = Path.Combine(Path.GetTempPath(), "wthud-import-merge-" + Guid.NewGuid().ToString("N"));
                HudCompositeMerge.CopyFolderRewritten(folder, staged, plan.RenameMap);
                actual = staged;
            }
            var result = OfficialStyleApplier.ImportFolder(actual, dataDir, color, backupPrefix, preserveFeatures);
            if (result.Ok && plan.Merged.Composites.Count > 0) HudCompositeStore.Save(dataDir, plan.Merged);
            if (result.Ok && note.Length > 0) result = result with { Message = result.Message + note };
            return result;
        }
        finally
        {
            if (staged is not null) try { Directory.Delete(staged, true); } catch { }
        }
    }
}
