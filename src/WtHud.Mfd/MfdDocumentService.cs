// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3.0 or later.

using System.Globalization;
using System.Text.Json.Nodes;
using WtHud.Bus;
using WtHud.Engine;

namespace WtHud.UI.Mfd;

public sealed class MfdConflict
{
    public string Key { get; set; } = "";
    public string Kind { get; set; } = "control"; // control | item
    public string Id { get; set; } = "";
    public string Label { get; set; } = "";
    public string Current { get; set; } = "";
    public string Incoming { get; set; } = "";
    public string Reason { get; set; } = "";
}

public sealed class MfdImportPlan
{
    public HudPageDocument Current { get; set; } = new();
    public HudPageDocument Incoming { get; set; } = new();
    public MfdIdRelation Relation { get; set; }
    public bool CanMerge { get; set; }
    public string CurrentId => Current.Id;
    public string IncomingId => Incoming.Id;
    public List<MfdConflict> Conflicts { get; set; } = new();
    public string Summary { get; set; } = "";
}

public sealed class MfdImportResult
{
    public bool Ok { get; set; }
    public bool Replaced { get; set; }
    public bool Merged { get; set; }
    public bool NeedsChoices { get; set; }
    public string Message { get; set; } = "";
    public string BackupDir { get; set; } = "";
    public string ActiveId { get; set; } = "";
    public MfdImportPlan? Plan { get; set; }
}

/// <summary>
/// Single MFD document model. Every exported/imported MFD is one HudPageDocument with an id.
/// Import rule is decided only by numeric id paths: incoming shorter prefix or equal -> merge
/// (conflict detection, one side per conflicting switch); longer / diverged / other root -> replace.
/// Official baseline stays read-only; restore archives current doc + buses into backup-mfd-*.
/// </summary>
public static class MfdDocumentService
{
    public const string MfdFileName = "mfd-pages.json";
    public static string PathFor(string dataDir) => Path.Combine(dataDir, MfdFileName);

    public static HudPageDocument OfficialDocument()
    {
        var doc = MfdPageDocumentAdapter.Export(MfdPages.Build());
        doc.Id = MfdId.OfficialRoot;
        MfdOfficialControls.EnsureOfficialControlsPage(doc);
        MfdOfficialLayout.Restructure(doc);
        MfdOfficialLayout.UpgradeNewTree(doc);
        return doc;
    }

    public static HudPageDocument LoadCurrent(string dataDir)
    {
        var path = PathFor(dataDir);
        if (File.Exists(path))
        {
            try
            {
                var doc = HudPageDocument.Load(path);
                if (doc is not null && doc.Validate().Count == 0 && doc.Pages.Count > 0)
                {
                    MfdOfficialControls.EnsureOfficialControlsPage(doc);
                    MfdOfficialLayout.Restructure(doc);
                    MfdOfficialLayout.UpgradeNewTree(doc);
                    return doc;
                }
            }
            catch { }
        }
        return OfficialDocument();
    }

    public static HudPageDocument SaveDocument(string dataDir, HudPageDocument doc)
    {
        Directory.CreateDirectory(dataDir);
        doc.Save(PathFor(dataDir));
        ApplyControlsToBus(dataDir, doc);
        return doc;
    }

    public static void ApplyControlsToBus(string dataDir, HudPageDocument doc)
    {
        var bus = HudControlBus.LoadOrCreate(dataDir);
        var changed = false;
        foreach (var c in doc.Controls)
        {
            if (string.IsNullOrWhiteSpace(c.Id)) continue;
            if (bus.Controls.TryGetValue(c.Id, out var existing))
            {
                var before = existing.Parent + "|" + existing.Scope + "|" + (existing.Default?.ToJsonString() ?? "") + "|" + existing.Type;
                if (!string.IsNullOrWhiteSpace(c.Type) && existing.Source is "layout" or "mfd") existing.Type = c.Type;
                if (!string.IsNullOrWhiteSpace(c.Scope)) existing.Scope = c.Scope;
                if (!string.IsNullOrWhiteSpace(c.Parent)) existing.Parent = c.Parent;
                if (c.Default is not null) { existing.Default ??= c.Default.DeepClone(); if (existing.Value is null) existing.Value = c.Default.DeepClone(); }
                if (!string.IsNullOrWhiteSpace(c.Remark)) existing.Remark = c.Remark;
                if (before != existing.Parent + "|" + existing.Scope + "|" + (existing.Default?.ToJsonString() ?? "") + "|" + existing.Type) changed = true;
            }
            else
            {
                bus.Controls[c.Id] = new HudControlDef
                {
                    Id = c.Id, Type = string.IsNullOrWhiteSpace(c.Type) ? HudControlTypes.Toggle : c.Type,
                    Value = c.Default?.DeepClone(), Default = c.Default?.DeepClone(),
                    Parent = c.Parent, Scope = string.IsNullOrWhiteSpace(c.Scope) ? "project" : c.Scope,
                    Source = "mfd", Remark = c.Remark,
                };
                changed = true;
            }
        }
        if (changed || doc.Controls.Count > 0) HudControlBus.Save(bus, dataDir);
        var remarks = doc.Controls.Where(c => !string.IsNullOrWhiteSpace(c.Remark))
            .Select(c => new KeyValuePair<string, string>(c.Id, c.Remark!));
        var combined = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (k, v) in remarks) combined[k] = v;
        foreach (var (k, v) in doc.Remarks) if (!string.IsNullOrWhiteSpace(v)) combined[k] = v;
        HudControlBus.MergeRemarks(combined, dataDir);
    }

    /// <summary>
    /// After a global control remark is edited, update MFD page rows that still show the old
    /// default label, so the new remark is visible on the HUD immediately. Rows with a bespoke
    /// LabelText (not equal to an old remark) keep their page-specific override.
    /// Returns the number of rows whose label changed.
    /// </summary>
    public static int SyncRemarkToPageLabels(HudPageDocument doc, string controlId,
        IEnumerable<string?> oldLabels, string? newLabel)
    {
        if (string.IsNullOrWhiteSpace(controlId)) return 0;
        var target = (newLabel ?? "").Trim();
        if (target.Length == 0) return 0;
        var olds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var old in oldLabels)
            if (!string.IsNullOrWhiteSpace(old)) olds.Add(old.Trim());
        // No previous remark (e.g. official controls whose remark was empty and whose rows
        // carry a generated label such as "W 基准线"): treat the edit as naming those rows.
        var generatedFallback = olds.Count == 0;
        var changed = 0;
        foreach (var page in doc.Pages)
            foreach (var item in page.Items)
            {
                if (!string.Equals(item.ControlId, controlId, StringComparison.Ordinal)) continue;
                if (string.IsNullOrWhiteSpace(item.LabelText)) continue; // already falls back to remark
                if (!generatedFallback && !olds.Contains(item.LabelText!.Trim())) continue;
                if (string.Equals(item.LabelText, target, StringComparison.Ordinal)) continue;
                item.LabelText = target;
                changed++;
            }
        return changed;
    }

    public static MfdImportPlan Analyze(HudPageDocument current, HudPageDocument incoming)
    {
        // Incoming documents produced by an older build still use the flat official pages:
        // migrate them to the six-page tree before comparing/merging.
        if (!MfdOfficialLayout.IsNewLayout(incoming) && MfdOfficialLayout.HasLegacyOfficialPages(incoming))
            MfdOfficialLayout.Restructure(incoming);
        var plan = new MfdImportPlan { Current = current, Incoming = incoming, Relation = MfdId.Relate(incoming.Id, current.Id) };
        plan.CanMerge = plan.Relation is MfdIdRelation.Equal or MfdIdRelation.IncomingAncestor;
        if (!plan.CanMerge)
        {
            plan.Summary = $"导入 ID {ManShort(incoming.Id)} 不是当前 {ManShort(current.Id)} 的前缀（或更长）→ 只能整体替换";
            return plan;
        }
        // 1) control key definition conflicts
        var curControls = current.Controls.ToDictionary(c => c.Id, StringComparer.Ordinal);
        foreach (var inc in incoming.Controls)
        {
            if (!curControls.TryGetValue(inc.Id, out var cur)) continue;
            if (ControlDefText(cur) == ControlDefText(inc)) continue;
            plan.Conflicts.Add(new MfdConflict
            {
                Key = "control:" + inc.Id, Kind = "control", Id = inc.Id,
                Label = inc.Remark ?? inc.Id,
                Current = ControlDefText(cur), Incoming = ControlDefText(inc),
                Reason = "同名控制键定义不同",
            });
        }
        // 2) existing rows rebound to another control key
        var curItems = current.Pages.SelectMany(p => p.Items).ToDictionary(i => i.Id, StringComparer.Ordinal);
        foreach (var inc in incoming.Pages.SelectMany(p => p.Items))
        {
            if (!curItems.TryGetValue(inc.Id, out var cur)) continue;
            var a = cur.ControlId ?? "";
            var b = inc.ControlId ?? "";
            if (string.Equals(a, b, StringComparison.Ordinal)) continue;
            plan.Conflicts.Add(new MfdConflict
            {
                Key = "item:" + inc.Id, Kind = "item", Id = inc.Id,
                Label = inc.LabelText ?? inc.LabelKey,
                Current = string.IsNullOrEmpty(a) ? "(内置默认)" : a,
                Incoming = string.IsNullOrEmpty(b) ? "(内置默认)" : b,
                Reason = "同一开关项绑定了不同控制键",
            });
        }
        plan.Summary = plan.Conflicts.Count == 0
            ? $"ID {ManShort(incoming.Id)} 可合并（{(plan.Relation == MfdIdRelation.Equal ? "同 ID 增量" : "短 ID 按通用处理")}），无冲突"
            : $"ID {ManShort(incoming.Id)} 可合并，发现 {plan.Conflicts.Count} 个冲突";
        return plan;
    }

    public static MfdImportResult Import(string dataDir, HudPageDocument incoming,
        IReadOnlyDictionary<string, bool>? useIncoming = null, bool forceReplace = false)
    {
        var current = LoadCurrent(dataDir);
        if (incoming.Validate().Count > 0)
            return new MfdImportResult { Ok = false, Message = "导入文件校验失败：" + string.Join("; ", incoming.Validate().Take(3)) };
        if (string.IsNullOrWhiteSpace(incoming.Id) || !MfdId.IsValid(incoming.Id, out _))
            return new MfdImportResult { Ok = false, Message = "导入 MFD 缺少合法 ID" };
        var plan = Analyze(current, incoming);
        if (forceReplace) plan.CanMerge = false;
        if (!plan.CanMerge)
        {
            var backup = MfdDocumentPolicy.Archive(current, dataDir, current.Id, "import-replace");
            var doc = HudPageDocument.FromJson(incoming.ToJson()) ?? incoming;
            doc.SaveRaw(PathFor(dataDir));
            ApplyControlsToBus(dataDir, doc);
            return new MfdImportResult
            {
                Ok = true, Replaced = true, ActiveId = doc.Id, BackupDir = backup, Plan = plan,
                Message = $"已替换当前 MFD → ID {MfdId.Short(doc.Id)}（旧文档归档 {Path.GetFileName(backup)}）",
            };
        }
        // merge: every conflict must have an explicit choice when conflicts exist
        if (plan.Conflicts.Count > 0 && (useIncoming is null || plan.Conflicts.Any(c => !useIncoming.ContainsKey(c.Key))))
            return new MfdImportResult { NeedsChoices = true, Plan = plan, Message = plan.Summary };

        var merged = BuildMerged(current, incoming, plan, useIncoming ?? new Dictionary<string, bool>());
        merged.Id = current.Id;
        var errs = merged.Validate();
        if (errs.Count > 0) return new MfdImportResult { Ok = false, Message = "合并结果校验失败：" + string.Join("; ", errs.Take(3)), Plan = plan };
        var arch = MfdDocumentPolicy.Archive(current, dataDir, current.Id, "import-merge");
        merged.SaveRaw(PathFor(dataDir));
        ApplyControlsToBus(dataDir, merged);
        return new MfdImportResult
        {
            Ok = true, Merged = true, ActiveId = merged.Id, BackupDir = arch, Plan = plan,
            Message = plan.Conflicts.Count == 0
                ? $"已合并（{plan.Relation}），ID 保持 {MfdId.Short(merged.Id)}"
                : $"已合并，冲突已按选择处理（保留 {plan.Conflicts.Count(c => !useIncoming!.GetValueOrDefault(c.Key))} / 采用导入 {plan.Conflicts.Count(c => useIncoming!.GetValueOrDefault(c.Key))}）",
        };
    }

    private static HudPageDocument BuildMerged(HudPageDocument current, HudPageDocument incoming,
        MfdImportPlan plan, IReadOnlyDictionary<string, bool> useIncoming)
    {
        var official = OfficialDocument();
        var officialItems = official.Pages.SelectMany(p => p.Items).Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
        var officialPages = official.Pages.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        var merged = HudPageDocument.FromJson(current.ToJson()) ?? current;
        var isEqual = plan.Relation == MfdIdRelation.Equal;

        // controls
        var blockedControls = new HashSet<string>(StringComparer.Ordinal);
        foreach (var inc in incoming.Controls)
        {
            var idx = merged.Controls.FindIndex(c => c.Id == inc.Id);
            if (idx < 0) { merged.Controls.Add(CloneControl(inc)); continue; }
            var cur = merged.Controls[idx];
            if (ControlDefText(cur) == ControlDefText(inc)) continue;
            if (useIncoming.GetValueOrDefault("control:" + inc.Id)) merged.Controls[idx] = CloneControl(inc);
            else blockedControls.Add(inc.Id); // losing conflicting control: its new rows are not merged
        }
        // pages / items
        foreach (var incPage in incoming.Pages)
        {
            var page = merged.FindPage(incPage.Id);
            if (page is null)
            {
                if (isEqual || !officialPages.Contains(incPage.Id))
                {
                    var np = ClonePage(incPage);
                    np.Items.RemoveAll(i => !string.IsNullOrWhiteSpace(i.ControlId) && blockedControls.Contains(i.ControlId!));
                    merged.Pages.Add(np);
                }
                continue;
            }
            foreach (var incItem in incPage.Items)
            {
                var curItem = page.Items.FirstOrDefault(i => i.Id == incItem.Id);
                if (curItem is null)
                {
                    // ancestor/universal doc must not resurrect an official row that current hid/removed
                    if (!isEqual && officialItems.Contains(incItem.Id)) continue;
                    // conflicting control kept on current side: do not merge the losing side's new rows
                    if (!string.IsNullOrWhiteSpace(incItem.ControlId) && blockedControls.Contains(incItem.ControlId!)) continue;
                    page.Items.Add(CloneItem(incItem));
                    continue;
                }
                var a = curItem.ControlId ?? "";
                var b = incItem.ControlId ?? "";
                if (!string.Equals(a, b, StringComparison.Ordinal) && useIncoming.GetValueOrDefault("item:" + incItem.Id))
                    curItem.ControlId = incItem.ControlId;
            }
        }
        // Incremental MFD documents (e.g. the optional TerrainKit map-selection page) carry their
        // own user bindings/actions.  Previously only controls/pages/items were merged, so such
        // rows arrived without their ActionId/BindingKey definitions and silently disappeared.
        // Additive merge: append keys that do not exist yet; keep the current side when a key is
        // already defined (a user's existing binding/action is never overwritten by an import).
        var curBindings = merged.Bindings.Select(b => b.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var inc in incoming.Bindings)
        {
            if (string.IsNullOrWhiteSpace(inc.Key) || curBindings.Contains(inc.Key)) continue;
            merged.Bindings.Add(CloneBinding(inc));
            curBindings.Add(inc.Key);
        }
        var curActions = merged.Actions.Select(a => a.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var inc in incoming.Actions)
        {
            if (string.IsNullOrWhiteSpace(inc.Key) || curActions.Contains(inc.Key)) continue;
            merged.Actions.Add(CloneAction(inc));
            curActions.Add(inc.Key);
        }
        foreach (var kv in incoming.Remarks)
            if (!string.IsNullOrWhiteSpace(kv.Value) && !merged.Remarks.ContainsKey(kv.Key))
                merged.Remarks[kv.Key] = kv.Value;
        return merged;
    }

    private static string ControlDefText(HudMfdControlRecord c) =>
        string.Join("|", c.Type, c.Default?.ToJsonString() ?? "null", c.Parent ?? "", c.Scope ?? "");

    private static string ControlDefText(HudControlDef c) =>
        string.Join("|", c.Type, c.Default?.ToJsonString() ?? "null", c.Parent ?? "", c.Scope ?? "");

    private static string ManShort(string? id) => MfdId.Short(id);

    private static HudMfdControlRecord CloneControl(HudMfdControlRecord c) => new()
    {
        Id = c.Id, Type = c.Type, Default = c.Default?.DeepClone(), Parent = c.Parent, Scope = c.Scope, Remark = c.Remark,
    };

    private static HudPageRecord ClonePage(HudPageRecord p) => new()
    {
        Id = p.Id, TitleKey = p.TitleKey, TitleText = p.TitleText, MenuText = p.MenuText, MenuKey = p.MenuKey,
        MenuHintKey = p.MenuHintKey, ParentTitleKey = p.ParentTitleKey, NoCache = p.NoCache, BuilderKey = p.BuilderKey,
        Items = p.Items.Select(CloneItem).ToList(),
    };

    private static HudPageItemRecord CloneItem(HudPageItemRecord i) => new()
    {
        Id = i.Id, LabelKey = i.LabelKey, LabelText = i.LabelText, Kind = i.Kind, Unit = i.Unit, Step = i.Step,
        Min = i.Min, Max = i.Max, Choices = i.Choices?.ToArray(), BindingKey = i.BindingKey, ActionId = i.ActionId,
        SubPageId = i.SubPageId, EnabledWhen = i.EnabledWhen, ControlId = i.ControlId, Views = i.Views?.ToArray(),
    };

    private static HudUserBindingRecord CloneBinding(HudUserBindingRecord b) => new()
    {
        Key = b.Key, Variable = b.Variable, Kind = b.Kind, Min = b.Min, Max = b.Max, Step = b.Step,
        Choices = b.Choices?.ToArray(), Expression = b.Expression, Condition = b.Condition, Invert = b.Invert,
        Value = b.Value,
    };

    private static HudUserActionRecord CloneAction(HudUserActionRecord a) => new()
    {
        Key = a.Key, Variable = a.Variable, Kind = a.Kind, Value = a.Value,
        ValueExpression = a.ValueExpression, Condition = a.Condition,
    };

    // ---------------------------------------------------------------- official backup / restore / scratch
    public static MfdImportResult RestoreOfficial(string dataDir)
    {
        var current = LoadCurrent(dataDir);
        var backup = MfdDocumentPolicy.Archive(current, dataDir, current.Id, "restore-official");
        var official = OfficialDocument();
        official.SaveRaw(PathFor(dataDir));
        HudControlBus.InvalidateCache();
        return new MfdImportResult
        {
            Ok = true, Replaced = true, ActiveId = official.Id, BackupDir = backup,
            Message = $"已恢复官方 MFD（当前自定义页/覆盖/增量已归档 {Path.GetFileName(backup)}）",
        };
    }

    public static HudPageDocument NewScratch(string dataDir)
    {
        var current = LoadCurrent(dataDir);
        if (current is not null && current.Id != MfdId.OfficialRoot || current?.Pages.Count > 0)
            MfdDocumentPolicy.Archive(current!, dataDir, current!.Id, "new-scratch");
        // New MFD layouts start from the classic MFD functional placeholder set: every
        // official page/row (controls, bindings, actions, sub-pages, dynamic-page metadata)
        // is real and usable, but the document gets a fresh numeric root id so the user can
        // freely reorganise pages/rows without touching the official document.
        var doc = OfficialDocument();
        doc.Id = MfdDocumentPolicy.NewScratchId(dataDir);
        doc.SaveRaw(PathFor(dataDir));
        return doc;
    }

    public static List<string> ListBackups(string dataDir)
    {
        if (!Directory.Exists(dataDir)) return new List<string>();
        return Directory.EnumerateDirectories(dataDir, "backup-mfd-*").OrderByDescending(d => d, StringComparer.Ordinal).ToList();
    }

    public static MfdImportResult RestoreBackup(string dataDir, string backupDir)
    {
        var p = Path.Combine(backupDir, MfdFileName);
        var doc = HudPageDocument.Load(p);
        if (doc is null) return new MfdImportResult { Ok = false, Message = "备份里没有可读取的 MFD 文档" };
        return Import(dataDir, doc);
    }
}
