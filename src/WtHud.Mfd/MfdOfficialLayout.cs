// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Engine;

namespace WtHud.UI.Mfd;

/// <summary>
/// Official MFD page tree for the 1.0 architecture:
/// 快捷 → 显示 → 数值 → 功能 → 记录 → 键位 (top-level), each with second-level entry subpages.
/// Restructure() migrates the old flat official page document in place, keeping row bindings,
/// ControlId overrides and custom pages; re-running is a no-op.
/// </summary>
public static class MfdOfficialLayout
{
    public const string QuickId = "page.quick";
    public const string DisplayId = "page.display";
    public const string ValuesId = "page.values";
    public const string FunctionsId = "page.functions";
    public const string RecordsId = "page.records";
    public const string KeysId = "page.keys";
    public static readonly string[] TopIds = { QuickId, DisplayId, ValuesId, FunctionsId, RecordsId, KeysId };
    public const int TopLevelCount = 6;

    private const string D = "page.display";
    private const string E = "page.elements";
    private const string F = "page.formationTune";
    private const string FS = "page.formationTune.row.formationShapeMenu.3.sub";
    private const string FW = "page.formationTune.row.fWingMenu.5.sub";
    private const string FL = "page.formationTune.row.fLeadMenu.6.sub";
    private const string FT = "page.formationTune.row.fLeadMenu.6.sub.row.turnAssistMenu.3.sub";
    private const string DC = "datalink.conn";
    private const string DLS = "datalink.conn.row.dlStatusMenu.5.sub";
    private const string DCF = "datalink.conn.row.cfgMenu.6.sub";
    private const string DCI = "datalink.conn.row.cfgMenu.6.sub.row.cfgInbox.1.sub";
    private const string C = "page.camera";
    private const string A = "page.alerts";
    private const string K = "page.keys";
    private const string P = "page.panel";
    private const string DG = "page.diag";
    private const string EN = "engine";
    private const string LT = "page.display.row.layoutTune.19.sub";
    private const string AC = "page.display.row.layoutTune.19.sub.row.advancedCustom.0.sub";

    // Old official page ids that are replaced by the new tree. Anything else is user-created and kept.
    private static readonly HashSet<string> OldOfficialIds = new(StringComparer.Ordinal)
    {
        D, E, F, FS, FW, FL, FT, DC, DLS, DCF, DCI, C, A, K, P,
        "page.airframe", "page.snapshots", "page.flightlog", DG, "page.diag.row.dlStatusMenu.0.sub", EN,
        "page.formationTune.row.dlConnMenu.7.sub", "page.formationTune.row.dlConnMenu.7.sub.row.dlStatusMenu.5.sub",
        "page.formationTune.row.dlConnMenu.7.sub.row.cfgMenu.6.sub",
        "page.formationTune.row.dlConnMenu.7.sub.row.cfgMenu.6.sub.row.cfgInbox.1.sub",
        "page.display.row.layoutTune.19.sub", AC,
    };

    private sealed record RowRef(string Page, string Label);
    private sealed class SubSpec
    {
        public required string Id { get; init; }
        public required string Title { get; init; }
        public RowRef[] Rows { get; init; } = Array.Empty<RowRef>();
        public string? DynamicOldId { get; init; }
        public string[]? Views { get; init; }
    }
    private sealed class TopSpec
    {
        public required string Id { get; init; }
        public required string Title { get; init; }
        public required SubSpec[] Subs { get; init; }
    }

    // View-specific rows: shown greyed out ("当前布局未使用") on other layouts.
    private static readonly Dictionary<string, string[]> RowViews = new(StringComparer.Ordinal)
    {
        ["row.tapeRadar"] = new[] { MfdViewContext.Classic, MfdViewContext.Target }, // alt tape radar selection (no FFR radar-alt element)
        ["row.radarAltUnit"] = new[] { MfdViewContext.Classic, MfdViewContext.Target }, // radio-alt input unit (no FFR radar-alt element)
        ["row.configDebug"] = new[] { MfdViewContext.Classic }, // classic bottom-alert debug block
        ["row.playerName"] = new[] { MfdViewContext.Target },   // layout2 splash name only
        ["row.aimRmb"] = new[] { MfdViewContext.Target },       // aim offsets exist in layout2 only
    };

    private static RowRef R(string page, string label) => new(page, label);
    private static RowRef[] Rows(string page, params string[] labels) => labels.Select(l => new RowRef(page, l)).ToArray();

    private static readonly TopSpec[] Tree =
    {
        new() { Id = QuickId, Title = "快捷", Subs = Array.Empty<SubSpec>() },
        new() { Id = DisplayId, Title = "显示", Subs = new[]
        {
            new SubSpec { Id = "mfdp.display.switches", Title = "显示开关", Rows = new[] { R(E, "row.show_hud"), R(D, "row.hideCockpit"), R(D, "row.hideNose"), R(D, "row.hideGround"), R(D, "row.extrapolate"), R(C, "row.tapeRadar") } },
            new SubSpec { Id = "mfdp.display.attitude", Title = "姿态元素", Rows = Rows(E, "row.show_fpm", "row.show_pitch_ladder", "row.show_horizon", "row.show_bank_scale", "row.show_w", "row.show_nose_ref") },
            new SubSpec { Id = "mfdp.display.heading", Title = "航向 · 速度 · 高度", Rows = Rows(E, "row.show_heading", "row.show_speed", "row.show_alt") },
            new SubSpec { Id = "mfdp.display.fuel", Title = "燃油 · AOA", Rows = Rows(E, "row.show_fuel", "row.show_aoa") },
            new SubSpec { Id = "mfdp.display.data", Title = "数据元素", Rows = Rows(E, "row.show_data_block", "row.show_g", "row.show_mach", "row.show_tas", "row.show_accel", "row.show_vy") },
            new SubSpec { Id = "mfdp.display.nav", Title = "导航与提示", Rows = Rows(E, "row.show_nav", "row.show_edge", "row.show_notice", "row.show_splash") },
            new SubSpec { Id = "mfdp.display.alerts", Title = "告警显示", Rows = Rows(E, "row.show_alert_overspeed", "row.show_alert_aoa", "row.show_alert_stall", "row.show_alert_sinkrate", "row.show_alert_pullup", "row.show_alert_bingo", "row.show_alert_status") },
            new SubSpec { Id = "mfdp.display.pod", Title = "吊舱 / 导引头", Rows = Rows(D, "row.podViewEnabled", "row.podViewCount", "row.seekerViewEnabled") },
            new SubSpec { Id = "mfdp.display.fx", Title = "显示效果", Rows = Rows(D, "row.configDebug", "row.playerName") },
            new SubSpec { Id = "mfdp.display.panel", Title = "面板与语言", Rows = Rows(P, "row.inkColor", "row.accentColor", "row.mfdScale", "row.mfdCompact", "lang.panel", "lang.screen", "lang.alerts", "lang.follow", "lang.reset") },
        } },
        new() { Id = ValuesId, Title = "数值", Subs = new[]
        {
            new SubSpec { Id = "mfdp.values.units", Title = "单位制", Rows = Rows(D, "row.speedUnit", "row.lengthUnit") },
            new SubSpec { Id = "mfdp.values.display", Title = "显示参数", Rows = Rows(D, "row.fov", "row.yoff", "row.ladderOffset", "row.holeX", "row.holeY", "row.hole", "row.groundSpeed", "row.groundDelay", "row.endurance") },
            new SubSpec { Id = "mfdp.values.alerts", Title = "告警阈值", Rows = Rows(A, "row.stallAoa", "row.spaaRange", "row.aoaWarn", "row.overspeedMach", "row.overspeedIas", "row.pullUp", "row.sinkRate", "row.bingo", "row.afAlert", "row.edgeMargin") },
            new SubSpec { Id = "mfdp.values.attitude", Title = "姿态与校准", Rows = Rows(C, "row.pitchzero", "row.rollCoupleMode", "row.rollCouple", "row.bankSign", "row.pitchSign", "row.pitchSignRedetect", "row.aoaIndexer", "row.bankTrim", "row.fpmTrim", "row.radarAltUnit") },
            new SubSpec { Id = "mfdp.values.formation", Title = "编队基础", Rows = new[] { R(F, "row.role"), R(FS, "row.fShape"), R(FS, "row.fSlot"), R(FS, "row.fSpacing"), R(FS, "row.fSlant"), R(FS, "row.fMargin"), R(FS, "row.wingSide"), R(FS, "row.fWingOffset"), R(FS, "row.fStationBack"), R(FS, "row.fUpM"), R(F, "row.fDoneHold"), R(F, "row.fDoneBand"), R(F, "row.fDropBand") } },
            new SubSpec { Id = "mfdp.values.wing", Title = "编队翼机", Rows = Rows(FW, "row.leadIcon", "row.fCallsign", "row.dataLinkLeadId", "row.dataLinkLeadState", "row.fAlignDeg", "row.fSteadyDeg", "row.fSteadyKmh", "row.fVertFirst", "row.fVertGate", "row.fVertMax", "row.fFarRange", "row.fKp", "row.fKpNear", "row.fKi", "row.fKv", "row.fBlendM", "row.fTau", "row.fLeadMin", "row.fLeadMax", "row.formationWarnG", "row.fMaxRatio", "row.fMinRatio") },
            new SubSpec { Id = "mfdp.values.lead", Title = "编队长机与转向", Rows = new[] { R(FL, "row.leadHeading"), R(FL, "row.leadMach"), R(FL, "row.dataLinkWings"), R(FT, "row.turnG"), R(FT, "row.turnTol"), R(FT, "row.turnBank"), R(FT, "row.turnStatus"), R(FT, "row.turnWing") } },
        } },
        new() { Id = FunctionsId, Title = "功能", Subs = new[]
        {
            new SubSpec { Id = "mfdp.functions.formation", Title = "编队辅助", Rows = new[] { R(F, "row.formation"), R(F, "row.formationOnly"), R(FW, "row.fLeadFeed"), R(FL, "row.formationOmni"), R(FT, "row.turnBcast") } },
            new SubSpec { Id = "mfdp.functions.datalink", Title = "数据链", Rows = Rows(DC, "row.dataLinkOn", "row.fMapOnly", "row.dataLinkPeer", "row.dataLinkPeerNow", "row.dataLinkId") },
            new SubSpec { Id = "mfdp.functions.dlstatus", Title = "数据链状态", Rows = Rows(DLS, "row.apiHealth", "row.dataLinkRole", "row.dataLinkState", "row.dataLinkNodes", "row.dataLinkTeam", "row.dataLinkWings", "row.dataLinkPort", "row.dataLinkDesc") },
            new SubSpec { Id = "mfdp.functions.dlcfg", Title = "配置传递", Rows = Rows(DCF, "row.cfgBroadcast", "row.cfgExport", "row.cfgImport") },
            new SubSpec { Id = "mfdp.functions.dlinbox", Title = "配置收件箱", DynamicOldId = DCI },
            new SubSpec { Id = "mfdp.functions.other", Title = "其他功能", Rows = Rows(C, "row.aimRmb") },
        } },
        new() { Id = RecordsId, Title = "记录", Subs = new[]
        {
            new SubSpec { Id = "page.snapshots", Title = "快照", DynamicOldId = "page.snapshots" },
            new SubSpec { Id = "page.flightlog", Title = "飞行记录", DynamicOldId = "page.flightlog" },
            new SubSpec { Id = "page.airframe", Title = "机型", DynamicOldId = "page.airframe" },
            new SubSpec { Id = "mfdp.records.diag", Title = "诊断", Rows = new[] { R(DG, "row.diagState"), R(DG, "row.diagInd"), R(DG, "row.diagMap"), R(DG, "row.diagInfo"), R(DG, "row.version"), R(DG, "row.mapFlip"), R(DG, "row.stallMem"), R(DG, "row.pitchMem"), R(DG, "row.dupKeys"), R(DG, "row.debugShowAll"), R(DG, "row.copyDiag"), R(DG, "row.update"), R(DG, "row.checkUpdate"), R(DG, "row.recEnabled"), R(DG, "row.recKeep"), R(C, "row.source") } },
        } },
        new() { Id = KeysId, Title = "键位", Subs = new[]
        {
            new SubSpec { Id = "mfdp.keys.display", Title = "显示与界面按键", Rows = Rows(K, "row.keyShow", "row.keyZoom", "row.keyView", "row.keyMap", "row.keyScore", "row.keyBrake", "row.keySave", "row.keyHole", "row.keySettings") },
            new SubSpec { Id = "mfdp.keys.functions", Title = "功能按键", Rows = Rows(K, "row.keyFormation", "row.keyExit", "row.keyHoldHide", "row.keySeeker", "row.keyPod", "row.keyTps", "row.keySeekerToggle", "row.keyManLoop", "row.keyManLoopHeli", "row.keyAoaCheck", "row.keyHideReset") },
            new SubSpec { Id = "mfdp.keys.attitude", Title = "姿态与转向按键", Rows = new[] { R(C, "row.keyPitchZero"), R(C, "row.keyBankFlip"), R(C, "row.keyBodyFixed"), R(C, "row.keyReset"), R(FT, "row.turnKey") } },
            new SubSpec { Id = "mfdp.keys.tools", Title = "键位工具", Rows = Rows(K, "row.keyFix1", "row.keyFix2", "row.keyFix3", "row.importWt") },
            new SubSpec { Id = "mfdp.keys.panel", Title = "面板按键", Rows = Rows(P, "row.realisticKeys") },
        } },
    };

    public static bool IsNewLayout(HudPageDocument doc) =>
        doc.FindPage(QuickId) is not null && doc.FindPage(ValuesId) is not null && doc.FindPage(FunctionsId) is not null;

    public static bool HasLegacyOfficialPages(HudPageDocument doc) =>
        doc.Pages.Any(p => OldOfficialIds.Contains(p.Id));

    /// <summary>Rebuild official pages into the 1.0 six-page tree. Returns true when changed.</summary>
    public static bool Restructure(HudPageDocument doc)
    {
        if (IsNewLayout(doc)) return false;
        var oldPages = doc.Pages.ToList();
        var oldById = new Dictionary<string, HudPageRecord>(StringComparer.Ordinal);
        foreach (var p in oldPages) oldById[p.Id] = p;
        var rowLookup = new Dictionary<(string, string), HudPageItemRecord>();
        foreach (var p in oldPages)
            foreach (var r in p.Items)
                if (!string.IsNullOrWhiteSpace(r.LabelKey) && !rowLookup.ContainsKey((p.Id, r.LabelKey)))
                    rowLookup[(p.Id, r.LabelKey)] = r;
        var custom = oldPages.Where(p => !OldOfficialIds.Contains(p.Id)).ToList();
        var newPages = new List<HudPageRecord>();
        newPages.Add(new HudPageRecord
        {
            Id = QuickId, TitleKey = "page.quick", TitleText = "快捷", MenuText = "快捷", MenuKey = QuickId,
            MenuHintKey = "menu.hint.custompage", NoCache = true,
        });
        foreach (var top in Tree)
        {
            if (top.Id == QuickId) continue;
            var topRec = new HudPageRecord
            {
                Id = top.Id, TitleKey = top.Id, TitleText = top.Title, MenuText = top.Title, MenuKey = top.Id,
                MenuHintKey = top.Id switch
                {
                    DisplayId => "menu.hint.display", KeysId => "menu.hint.keys", _ => "menu.hint.custompage",
                },
            };
            newPages.Add(topRec);
            foreach (var sub in top.Subs)
            {
                HudPageRecord? existingDynamic = null;
                if (sub.DynamicOldId is not null) oldById.TryGetValue(sub.DynamicOldId, out existingDynamic);
                var dynamicRecordId = existingDynamic?.Id;
                var menuRow = new HudPageItemRecord
                {
                    Id = top.Id + ".menu." + sub.Id, LabelKey = "menu." + sub.Id, LabelText = sub.Title,
                    Kind = "Submenu", SubPageId = dynamicRecordId ?? sub.Id,
                };
                topRec.Items.Add(menuRow);
                if (sub.DynamicOldId is not null)
                {
                    if (existingDynamic is not null)
                    {
                        var rec = new HudPageRecord
                        {
                            Id = existingDynamic.Id, TitleKey = existingDynamic.TitleKey, MenuKey = existingDynamic.MenuKey,
                            MenuHintKey = existingDynamic.MenuHintKey, TitleText = sub.Title, MenuText = sub.Title,
                            ParentTitleKey = top.Id, NoCache = existingDynamic.NoCache,
                            BuilderKey = existingDynamic.BuilderKey, Items = existingDynamic.Items,
                        };
                        newPages.Add(rec);
                    }
                    else
                    {
                        // Partial old documents may lack a dynamic page; recreate its metadata so the
                        // registry/builder can supply rows again.
                        var isInbox = sub.DynamicOldId == DCI;
                        newPages.Add(new HudPageRecord
                        {
                            Id = sub.Id,
                            TitleKey = isInbox ? "page.cfgMenu" : sub.Id,
                            MenuKey = isInbox ? "page.cfgMenu" : sub.Id,
                            MenuHintKey = isInbox ? "menu.hint.custompage" : "menu.hint." + sub.Id.Replace("page.", ""),
                            TitleText = sub.Title, MenuText = sub.Title, ParentTitleKey = top.Id,
                            NoCache = isInbox || sub.DynamicOldId == "page.airframe",
                            BuilderKey = sub.DynamicOldId,
                        });
                    }
                    continue;
                }
                var pageRec = new HudPageRecord
                {
                    Id = sub.Id, TitleKey = sub.Id, TitleText = sub.Title, MenuText = sub.Title, MenuKey = sub.Id,
                    MenuHintKey = "menu.hint.custompage", ParentTitleKey = top.Id,
                };
                var added = 0;
                foreach (var rr in sub.Rows)
                {
                    if (!rowLookup.TryGetValue((rr.Page, rr.Label), out var srcRow)) continue;
                    var row = CloneRow(srcRow);
                    if (sub.Views is { Length: > 0 }) row.Views = sub.Views.ToArray();
                    else if (RowViews.TryGetValue(row.LabelKey, out var rv)) row.Views = rv.ToArray();
                    // Keep ids unique and deterministic in the new tree.
                    row.Id = sub.Id + "." + row.LabelKey;
                    if (pageRec.Items.Any(i => i.Id == row.Id)) row.Id += "." + (++added);
                    pageRec.Items.Add(row);
                    added++;
                }
                newPages.Add(pageRec);
            }
        }
        // Preserve user-created pages (and their subpages) after official pages.
        newPages.AddRange(custom);
        doc.Pages = newPages;
        return true;
    }

    /// <summary>
    /// Upgrade a document that was already migrated to the six-page tree by an earlier build:
    /// drop retired legacy subpages/rows and add view tags to the remaining view-specific rows.
    /// Idempotent; row removals/title changes never append an MFD id segment.
    /// </summary>
    public static bool UpgradeNewTree(HudPageDocument doc)
    {
        if (!IsNewLayout(doc)) return false;
        var changed = false;
        var retired = new HashSet<string>(StringComparer.Ordinal)
        {
            "mfdp.values.classic", "mfdp.functions.engine", "mfdp.functions.custom",
        };
        foreach (var pg in doc.Pages)
        {
            var before = pg.Items.Count;
            pg.Items.RemoveAll(i => i.Kind == "Submenu" && i.SubPageId is not null && retired.Contains(i.SubPageId));
            if (pg.Items.Count != before) changed = true;
            if (pg.Id == "page.functions")
                foreach (var item in pg.Items)
                    if (item.LabelText == "自动编队辅助") { item.LabelText = "编队辅助"; changed = true; }
            if (pg.Id == "mfdp.display.nav")
            {
                var navBefore = pg.Items.Count;
                pg.Items.RemoveAll(i => i.LabelKey is "row.show_formation" or "row.show_custom");
                if (pg.Items.Count != navBefore) changed = true;
            }
            if (pg.Id == "mfdp.functions.formation" || pg.Id == "mfdp.display.nav")
            {
                if (pg.TitleText == "自动编队辅助") { pg.TitleText = "编队辅助"; changed = true; }
                if (pg.MenuText == "自动编队辅助") { pg.MenuText = "编队辅助"; changed = true; }
            }
        }
        var retiredBefore = doc.Pages.Count;
        doc.Pages.RemoveAll(p => retired.Contains(p.Id));
        if (doc.Pages.Count != retiredBefore) changed = true;
        foreach (var pg in doc.Pages)
            foreach (var item in pg.Items)
                if (RowViews.TryGetValue(item.LabelKey, out var views))
                {
                    if (item.Views is null || !item.Views.SequenceEqual(views))
                    {
                        item.Views = views.ToArray();
                        changed = true;
                    }
                }
        return changed;
    }

    private static HudPageItemRecord CloneRow(HudPageItemRecord s) => new()
    {
        Id = s.Id, LabelKey = s.LabelKey, LabelText = s.LabelText, Kind = s.Kind, Unit = s.Unit, Step = s.Step,
        Min = s.Min, Max = s.Max, Choices = s.Choices?.ToArray(), BindingKey = s.BindingKey, ActionId = s.ActionId,
        SubPageId = s.SubPageId, EnabledWhen = s.EnabledWhen, ControlId = s.ControlId, Views = s.Views?.ToArray(),
    };
}
