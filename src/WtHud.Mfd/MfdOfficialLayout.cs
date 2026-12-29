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

    private sealed record RowRef(string Page, string Label, SubSpec? Sub = null);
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
        // row.playerName is global: SPLASH own-kill detection uses it on layout1 (classic) too,
        // plus flight-recording death detection. It must stay editable on every layout.
    };

    private static RowRef R(string page, string label) => new(page, label);
    private static RowRef Menu(SubSpec sub) => new("", sub.Id, sub);
    private static RowRef[] Rows(string page, params string[] labels) => labels.Select(l => new RowRef(page, l)).ToArray();

    /// <summary>Official rows added after older mfd-pages.json documents were generated; an
    /// existing document missing any of these is rebuilt once (user removals of other rows are
    /// respected because only this list triggers the rebuild).</summary>
    private static readonly string[] MigratedNewRows =
    {
        "row.hideThird", "row.hudFps", "row.overlayScale",
        "row.viewThirdEnabled", "row.viewCockpitEnabled", "row.viewNoseEnabled",
        "row.overspeedLookahead", "row.overspeedMarginIas", "row.overspeedMarginMach",
        // 1.0.0 键位优化：双槽位（开关/长按）、长按瞄准、布局/FOV 自定义、离线地图键位。
        "row.keyAimHold", "row.keyMapToggle", "row.keyScoreHold",
        "row.keyBodyFixed", "row.keyBodyFixedHold",
        "row.keyLayoutUp", "row.keyLayoutDown", "row.keyFovNarrow", "row.keyFovWide",
    };

    // Formation tuning hierarchy (mirrors the old formation tuning page: shape / wing / lead / turn assist).
    private static SubSpec FormationShapeSpec() => new()
    {
        Id = "mfdp.functions.formation.shape", Title = "队形",
        Rows = Rows(FS, "row.fShape", "row.fSlot", "row.fSpacing", "row.fSlant", "row.fMargin", "row.wingSide",
            "row.fWingOffset", "row.fStationBack", "row.fUpM"),
    };

    private static SubSpec FormationWingSpec() => new()
    {
        Id = "mfdp.functions.formation.wing", Title = "僚机参数",
        Rows = Rows(FW, "row.leadIcon", "row.fCallsign", "row.fAlignDeg", "row.fSteadyDeg", "row.fSteadyKmh",
            "row.fVertFirst", "row.fVertGate", "row.fVertMax", "row.fFarRange", "row.fKp", "row.fKpNear", "row.fKi",
            "row.fKv", "row.fBlendM", "row.fTau", "row.fLeadFeed", "row.fLeadMin", "row.fLeadMax", "row.formationWarnG",
            "row.fMaxRatio", "row.fMinRatio"),
    };

    private static SubSpec FormationTurnSpec() => new()
    {
        Id = "mfdp.functions.formation.lead.turn", Title = "转向辅助",
        Rows = Rows(FT, "row.turnKey", "row.turnG", "row.turnTol", "row.turnBcast", "row.turnBank", "row.turnStatus", "row.turnWing"),
    };

    private static SubSpec FormationLeadSpec() => new()
    {
        Id = "mfdp.functions.formation.lead", Title = "长机参数",
        Rows = new[]
        {
            R(FL, "row.leadHeading"), R(FL, "row.formationOmni"), R(FL, "row.leadMach"),
            Menu(FormationTurnSpec()),
        },
    };

    private static readonly TopSpec[] Tree =
    {
        new() { Id = QuickId, Title = "快捷", Subs = Array.Empty<SubSpec>() },
        new() { Id = DisplayId, Title = "显示", Subs = new[]
        {
            new SubSpec { Id = "mfdp.display.switches", Title = "显示开关", Rows = new[] { R(E, "row.show_hud"), R(D, "row.hideCockpit"), R(D, "row.hideNose"), R(D, "row.hideThird"), R(D, "row.hideGround"), R(D, "row.groundSpeed"), R(D, "row.groundDelay"), R(D, "row.extrapolate") } },
            new SubSpec { Id = "mfdp.display.attitude", Title = "姿态元素", Rows = Rows(E, "row.show_fpm", "row.show_pitch_ladder", "row.show_horizon", "row.show_bank_scale", "row.show_w", "row.show_nose_ref") },
            new SubSpec { Id = "mfdp.display.heading", Title = "航向 · 速度 · 高度", Rows = new[] { R(E, "row.show_heading"), R(E, "row.show_speed"), R(E, "row.show_alt"), R(C, "row.tapeRadar") } },
            new SubSpec { Id = "mfdp.display.fuel", Title = "燃油 · AOA", Rows = new[] { R(E, "row.show_fuel"), R(E, "row.show_aoa"), R(C, "row.aoaIndexer") } },
            new SubSpec { Id = "mfdp.display.data", Title = "数据元素", Rows = Rows(E, "row.show_data_block", "row.show_g", "row.show_mach", "row.show_tas", "row.show_accel", "row.show_vy") },
            new SubSpec { Id = "mfdp.display.nav", Title = "导航与提示", Rows = new[] { R(E, "row.show_nav"), R(E, "row.show_edge"), R(E, "row.show_notice"), R(E, "row.show_splash"), R(DG, "row.mapFlip") } },
            new SubSpec { Id = "mfdp.display.alerts", Title = "告警显示", Rows = Rows(E, "row.show_alert_overspeed", "row.show_alert_aoa", "row.show_alert_stall", "row.show_alert_sinkrate", "row.show_alert_pullup", "row.show_alert_bingo", "row.show_alert_status") },
            new SubSpec { Id = "mfdp.display.pod", Title = "吊舱 / 导引头 / 视角", Rows = Rows(D, "row.podViewEnabled", "row.podViewCount", "row.seekerViewEnabled", "row.viewThirdEnabled", "row.viewCockpitEnabled", "row.viewNoseEnabled") },
            new SubSpec { Id = "mfdp.display.units", Title = "单位制", Rows = new[] { R(D, "row.speedUnit"), R(D, "row.lengthUnit"), R(C, "row.radarAltUnit") } },
            new SubSpec { Id = "mfdp.display.calibration", Title = "姿态与校准", Rows = new[] { R(C, "row.pitchzero"), R(C, "row.rollCoupleMode"), R(C, "row.rollCouple"), R(C, "row.bankSign"), R(C, "row.pitchSign"), R(C, "row.pitchSignRedetect"), R(C, "row.bankTrim"), R(C, "row.fpmTrim") } },
            new SubSpec { Id = "mfdp.display.params", Title = "显示参数", Rows = new[] { R(D, "row.fov"), R(D, "row.yoff"), R(D, "row.ladderOffset"), R(D, "row.holeX"), R(D, "row.holeY"), R(D, "row.hole"), R(D, "row.hudFps"), R(D, "row.overlayScale") } },
            new SubSpec { Id = "mfdp.display.fx", Title = "显示效果", Rows = new[] { R(D, "row.configDebug"), R(D, "row.playerName"), R(DG, "row.debugShowAll") } },
            new SubSpec { Id = "mfdp.display.panel", Title = "面板与语言", Rows = Rows(P, "row.inkColor", "row.accentColor", "row.mfdScale", "row.mfdCompact", "lang.panel", "lang.screen", "lang.alerts", "lang.follow", "lang.reset") },
        } },
        new() { Id = ValuesId, Title = "数值", Subs = new[]
        {
            new SubSpec { Id = "mfdp.values.alerts", Title = "告警阈值", Rows = Rows(A, "row.stallAoa", "row.spaaRange", "row.aoaWarn", "row.overspeedMach", "row.overspeedIas", "row.overspeedLookahead", "row.overspeedMarginIas", "row.overspeedMarginMach", "row.pullUp", "row.sinkRate", "row.bingo", "row.afAlert", "row.edgeMargin") },
            new SubSpec { Id = "mfdp.values.endurance", Title = "续航", Rows = new[] { R(D, "row.endurance") } },
        } },
        new() { Id = FunctionsId, Title = "功能", Subs = new[]
        {
            new SubSpec
            {
                Id = "mfdp.functions.formation", Title = "编队辅助",
                Rows = new[]
                {
                    R(F, "row.role"), R(F, "row.formation"), R(F, "row.formationOnly"),
                    Menu(FormationShapeSpec()), R(F, "row.fDoneHold"),
                    Menu(FormationWingSpec()), Menu(FormationLeadSpec()),
                    R(F, "row.fDoneBand"), R(F, "row.fDropBand"),
                },
            },
            new SubSpec { Id = "mfdp.functions.datalink", Title = "数据链", Rows = new[] { R(DC, "row.dataLinkOn"), R(DC, "row.fMapOnly"), R(DC, "row.dataLinkPeer"), R(DC, "row.dataLinkPeerNow"), R(DC, "row.dataLinkId"), R(FW, "row.dataLinkLeadId"), R(FW, "row.dataLinkLeadState") } },
            new SubSpec { Id = "mfdp.functions.dlstatus", Title = "数据链状态", Rows = Rows(DLS, "row.apiHealth", "row.dataLinkRole", "row.dataLinkState", "row.dataLinkNodes", "row.dataLinkTeam", "row.dataLinkWings", "row.dataLinkPort", "row.dataLinkDesc") },
            new SubSpec { Id = "mfdp.functions.dlcfg", Title = "配置传递", Rows = Rows(DCF, "row.cfgBroadcast", "row.cfgExport", "row.cfgImport") },
            new SubSpec { Id = "mfdp.functions.dlinbox", Title = "配置收件箱", DynamicOldId = DCI },
        } },
        new() { Id = RecordsId, Title = "记录", Subs = new[]
        {
            new SubSpec { Id = "page.snapshots", Title = "快照", DynamicOldId = "page.snapshots" },
            new SubSpec { Id = "page.flightlog", Title = "飞行记录", DynamicOldId = "page.flightlog" },
            new SubSpec { Id = "page.airframe", Title = "机型", DynamicOldId = "page.airframe" },
            new SubSpec { Id = "mfdp.records.settings", Title = "记录设置", Rows = new[] { R(DG, "row.recEnabled"), R(DG, "row.recKeep") } },
            new SubSpec { Id = "mfdp.records.diag", Title = "诊断", Rows = new[] { R(DG, "row.diagState"), R(DG, "row.diagInd"), R(DG, "row.diagMap"), R(DG, "row.diagInfo"), R(DG, "row.version"), R(DG, "row.stallMem"), R(DG, "row.pitchMem"), R(DG, "row.dupKeys"), R(DG, "row.copyDiag"), R(DG, "row.update"), R(DG, "row.checkUpdate"), R(C, "row.source") } },
        } },
        new() { Id = KeysId, Title = "键位", Subs = new[]
        {
            // 有状态动作成对出现：开关键位 + 长按键位
            new SubSpec { Id = "mfdp.keys.state", Title = "状态按键（开关 / 长按）", Rows = Rows(K,
                "row.keyShow", "row.keyHoldHide", "row.keyZoom", "row.keyAimHold",
                "row.keyMapToggle", "row.keyMap", "row.keyScore", "row.keyScoreHold",
                "row.keyBodyFixed", "row.keyBodyFixedHold") },
            new SubSpec { Id = "mfdp.keys.functions", Title = "功能按键", Rows = Rows(K,
                "row.keyView", "row.keyBrake", "row.keySave", "row.keyHole", "row.keySettings",
                "row.keyFormation", "row.keyExit", "row.keySeeker", "row.keyPod", "row.keyTps",
                "row.keySeekerToggle", "row.keyManLoop", "row.keyManLoopHeli", "row.keyAoaCheck",
                "row.keyHideReset") },
            new SubSpec { Id = "mfdp.keys.attitude", Title = "姿态 · 布局 · 视场角按键", Rows = new[] {
                R(C, "row.keyPitchZero"), R(C, "row.keyBankFlip"), R(C, "row.keyReset"),
                R(K, "row.keyLayoutUp"), R(K, "row.keyLayoutDown"),
                R(K, "row.keyFovNarrow"), R(K, "row.keyFovWide") } },
            new SubSpec { Id = "mfdp.keys.tools", Title = "键位工具", Rows = Rows(K, "row.importWt") },
            new SubSpec { Id = "mfdp.keys.panel", Title = "面板按键", Rows = Rows(P, "row.realisticKeys") },
        } },
    };

    public static bool IsNewLayout(HudPageDocument doc) =>
        doc.FindPage(QuickId) is not null && doc.FindPage(ValuesId) is not null && doc.FindPage(FunctionsId) is not null;

    /// <summary>Reference row records from the current built pages, keyed by labelKey (first wins).
    /// Binding/action ids embed the flat-page item index; when rows move or the flat page order
    /// changes, old ids would resolve to null in MfdPageRegistry, so migrated rows take the
    /// current id from this reference while keeping user overrides/ControlId.</summary>
    private static Dictionary<string, HudPageItemRecord> ReferenceRows()
    {
        var reference = MfdPageDocumentAdapter.Export(MfdPages.Build());
        MfdOfficialControls.EnsureOfficialControlsPage(reference);
        var rows = new Dictionary<string, HudPageItemRecord>(StringComparer.Ordinal);
        foreach (var pg in reference.Pages)
            foreach (var item in pg.Items)
                if (item.Kind != "Submenu" && !string.IsNullOrWhiteSpace(item.LabelKey) && !rows.ContainsKey(item.LabelKey))
                    rows[item.LabelKey] = item;
        return rows;
    }

    private static void RemapRowToReference(HudPageItemRecord row, HudPageItemRecord refRow)
    {
        row.Kind = refRow.Kind;
        row.BindingKey = refRow.BindingKey;
        row.ActionId = refRow.ActionId;
        if (string.IsNullOrWhiteSpace(row.ControlId)) row.ControlId = refRow.ControlId;
    }

    public static bool HasLegacyOfficialPages(HudPageDocument doc) =>
        doc.Pages.Any(p => OldOfficialIds.Contains(p.Id));

    /// <summary>Rebuild official pages into the 1.0 six-page tree. Returns true when changed.</summary>
    public static bool Restructure(HudPageDocument doc)
    {
        if (IsNewLayout(doc)) return false;
        var referenceRows = ReferenceRows();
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
        HudPageRecord BuildStatic(SubSpec sub, string parentId)
        {
            var pageRec = new HudPageRecord
            {
                Id = sub.Id, TitleKey = sub.Id, TitleText = sub.Title, MenuText = sub.Title, MenuKey = sub.Id,
                MenuHintKey = "menu.hint.custompage", ParentTitleKey = parentId,
            };
            var added = 0;
            foreach (var rr in sub.Rows)
            {
                if (rr.Sub is { } child)
                {
                    var childPage = BuildStatic(child, sub.Id);
                    pageRec.Items.Add(new HudPageItemRecord
                    {
                        Id = sub.Id + ".menu." + child.Id, LabelKey = "menu." + child.Id, LabelText = child.Title,
                        Kind = "Submenu", SubPageId = childPage.Id,
                    });
                    continue;
                }
                if (!rowLookup.TryGetValue((rr.Page, rr.Label), out var srcRow)) continue;
                var row = CloneRow(srcRow);
                if (referenceRows.TryGetValue(rr.Label, out var remapRow)) RemapRowToReference(row, remapRow);
                if (sub.Views is { Length: > 0 }) row.Views = sub.Views.ToArray();
                else if (RowViews.TryGetValue(row.LabelKey, out var rv)) row.Views = rv.ToArray();
                // Keep ids unique and deterministic in the new tree.
                row.Id = sub.Id + "." + row.LabelKey;
                if (pageRec.Items.Any(i => i.Id == row.Id)) row.Id += "." + (++added);
                pageRec.Items.Add(row);
                added++;
            }
            newPages.Add(pageRec);
            return pageRec;
        }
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
                BuildStatic(sub, top.Id);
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
        // One-time IA migration for documents produced by an earlier six-page build:
        // display-related rows move from 数值/诊断/功能 into 显示; data-link rows move to 数据链;
        // recording rows get their own 记录设置 page. Rows keep their bindings/ControlId/overrides.
        if (!IsCurrentTree(doc))
        {
            RebuildNewTree(doc);
            changed = true;
        }
        // Rows added to the official Tree after older documents were generated must also appear
        // in existing user documents.  Only this explicit migration list is re-seeded, so a row
        // the user deliberately removed from their overlay is not resurrected.  Rebuild preserves
        // row bindings/ControlId overrides/custom pages and seeds missing rows from reference.
        var existingRowKeys = new HashSet<string>(
            doc.Pages.SelectMany(p => p.Items)
                .Where(i => i.Kind != "Submenu" && !string.IsNullOrWhiteSpace(i.LabelKey))
                .Select(i => i.LabelKey!),
            StringComparer.Ordinal);
        if (MigratedNewRows.Any(k => !existingRowKeys.Contains(k)))
        {
            RebuildNewTree(doc);
            changed = true;
        }
        else
        {
            // Rebuilds made before the toggle/hold flat-order change can carry stale index-based
            // binding ids; rebuild once so they resolve, then this is a no-op.
            var referenceRows = ReferenceRows();
            bool staleIds = doc.Pages.Where(p => p.Id.StartsWith("mfdp.keys.", StringComparison.Ordinal))
                .SelectMany(p => p.Items)
                .Any(i => i.Kind != "Submenu" && i.LabelKey is { } lk
                          && referenceRows.TryGetValue(lk, out var rr)
                          && (!string.Equals(rr.BindingKey, i.BindingKey, StringComparison.Ordinal)
                              || !string.Equals(rr.ActionId, i.ActionId, StringComparison.Ordinal)));
            if (staleIds) { RebuildNewTree(doc); changed = true; }
        }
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
        // 1.0.2: 玩家昵称 became global (layout1 SPLASH also uses it). Older docs carried the
        // layout2-only views gate, which greyed the row on 布局1 as "当前布局未使用"; clear it.
        foreach (var pg in doc.Pages)
            foreach (var item in pg.Items)
                if (item.LabelKey == "row.playerName" && item.Views is not null)
                {
                    item.Views = null;
                    changed = true;
                }
        // 1.0.2: HUD render gear gained the 自动 (adaptive) choice. Existing documents keep
        // their row, but need the new choices list so the MFD gear switch can cycle to AUTO.
        var gearChoices = new[] { "overlay.scale.native", "overlay.scale.auto", "overlay.scale.balanced", "overlay.scale.performance" };
        foreach (var pg in doc.Pages)
            foreach (var item in pg.Items)
                if (item.LabelKey == "row.overlayScale"
                    && (item.Choices is null || !item.Choices.SequenceEqual(gearChoices)))
                {
                    item.Choices = gearChoices.ToArray();
                    changed = true;
                }
        return changed;
    }

    /// <summary>Whether the six-page document already uses the reorganized display/values IA.</summary>
    private static bool IsCurrentTree(HudPageDocument doc) =>
        doc.FindPage("mfdp.display.units") is not null
        && doc.FindPage("mfdp.display.calibration") is not null
        && doc.FindPage("mfdp.display.params") is not null
        && doc.FindPage("mfdp.records.settings") is not null
        && doc.FindPage("mfdp.values.endurance") is not null
        && doc.FindPage("mfdp.display.params")?.Items.All(i => i.LabelKey != "row.endurance") == true
        && doc.FindPage("mfdp.functions.formation.shape") is not null
        && doc.FindPage("mfdp.functions.formation.wing") is not null
        && doc.FindPage("mfdp.functions.formation.lead") is not null
        && doc.FindPage("mfdp.functions.formation.lead.turn") is not null
        && doc.FindPage("mfdp.display.formation") is null
        && doc.FindPage("mfdp.values.units") is null
        && doc.FindPage("mfdp.values.display") is null
        && doc.FindPage("mfdp.values.attitude") is null
        && doc.FindPage("mfdp.values.formation") is null
        && doc.FindPage("mfdp.values.wing") is null
        && doc.FindPage("mfdp.values.lead") is null
        && doc.FindPage("mfdp.functions.other") is null;

    private static HudPageRecord ClonePage(HudPageRecord s) => new()
    {
        Id = s.Id, TitleKey = s.TitleKey, TitleText = s.TitleText, MenuText = s.MenuText,
        MenuKey = s.MenuKey, MenuHintKey = s.MenuHintKey, ParentTitleKey = s.ParentTitleKey,
        NoCache = s.NoCache, BuilderKey = s.BuilderKey, Items = s.Items.Select(CloneRow).ToList(),
    };

    /// <summary>Rebuild the official pages from the current Tree, preserving existing row records
    /// (bindings, ControlId overrides, label overrides, custom view tags), dynamic pages, the quick
    /// page and user-created pages. Missing rows are seeded from a fresh official document.</summary>
    private static void RebuildNewTree(HudPageDocument doc)
    {
        var reference = MfdPageDocumentAdapter.Export(MfdPages.Build());
        MfdOfficialControls.EnsureOfficialControlsPage(reference);
        Restructure(reference);
        var referenceRows = new Dictionary<string, HudPageItemRecord>(StringComparer.Ordinal);
        foreach (var pg in reference.Pages)
            foreach (var item in pg.Items)
                if (item.Kind != "Submenu" && !string.IsNullOrWhiteSpace(item.LabelKey) && !referenceRows.ContainsKey(item.LabelKey))
                    referenceRows[item.LabelKey] = item;
        var oldPages = doc.Pages.ToList();
        var oldRows = new Dictionary<string, HudPageItemRecord>(StringComparer.Ordinal);
        foreach (var pg in oldPages)
            foreach (var item in pg.Items)
                if (item.Kind != "Submenu" && !string.IsNullOrWhiteSpace(item.LabelKey) && !oldRows.ContainsKey(item.LabelKey))
                    oldRows[item.LabelKey] = item;
        var oldDynamic = new Dictionary<string, HudPageRecord>(StringComparer.Ordinal);
        foreach (var pg in oldPages)
        {
            if (!string.IsNullOrWhiteSpace(pg.BuilderKey)) oldDynamic[pg.BuilderKey] = pg;
            oldDynamic[pg.Id] = pg;
        }
        var newPages = new List<HudPageRecord>();
        var quick = oldPages.FirstOrDefault(p => p.Id == QuickId) ?? reference.FindPage(QuickId);
        if (quick is not null) newPages.Add(ClonePage(quick));
        HudPageRecord BuildStatic(SubSpec sub, string parentId)
        {
            var refPage = reference.FindPage(sub.Id);
            var pageRec = new HudPageRecord
            {
                Id = sub.Id, TitleKey = refPage?.TitleKey ?? sub.Id, TitleText = sub.Title,
                MenuText = sub.Title, MenuKey = sub.Id, MenuHintKey = "menu.hint.custompage",
                ParentTitleKey = parentId,
            };
            foreach (var rr in sub.Rows)
            {
                if (rr.Sub is { } child)
                {
                    var childPage = BuildStatic(child, sub.Id);
                    pageRec.Items.Add(new HudPageItemRecord
                    {
                        Id = sub.Id + ".menu." + child.Id, LabelKey = "menu." + child.Id, LabelText = child.Title,
                        Kind = "Submenu", SubPageId = childPage.Id,
                    });
                    continue;
                }
                HudPageItemRecord? row = null;
                if (oldRows.TryGetValue(rr.Label, out var oldRow)) row = CloneRow(oldRow);
                else if (referenceRows.TryGetValue(rr.Label, out var refRow)) row = CloneRow(refRow);
                if (row is null) continue;
                if (referenceRows.TryGetValue(rr.Label, out var remapRow)) RemapRowToReference(row, remapRow);
                if (sub.Views is { Length: > 0 }) row.Views = sub.Views.ToArray();
                else if (RowViews.TryGetValue(row.LabelKey, out var rv)) row.Views = rv.ToArray();
                else row.Views = null;
                row.Id = sub.Id + "." + row.LabelKey;
                var n = 0;
                while (pageRec.Items.Any(i => i.Id == row.Id)) row.Id = sub.Id + "." + row.LabelKey + "." + (++n);
                pageRec.Items.Add(row);
            }
            newPages.Add(pageRec);
            return pageRec;
        }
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
            foreach (var sub in top.Subs)
            {
                HudPageRecord pageRec;
                if (sub.DynamicOldId is not null)
                {
                    oldDynamic.TryGetValue(sub.DynamicOldId, out var src);
                    src ??= oldPages.FirstOrDefault(p => p.Id == sub.DynamicOldId || p.Id == sub.Id);
                    src ??= reference.Pages.FirstOrDefault(p => p.BuilderKey == sub.DynamicOldId
                                                               || p.Id == sub.DynamicOldId || p.Id == sub.Id);
                    if (src is null) continue;
                    pageRec = ClonePage(src);
                    pageRec.ParentTitleKey = top.Id;
                    pageRec.TitleText = sub.Title;
                    pageRec.MenuText = sub.Title;
                }
                else
                {
                    pageRec = BuildStatic(sub, top.Id);
                }
                topRec.Items.Add(new HudPageItemRecord
                {
                    Id = top.Id + ".menu." + sub.Id, LabelKey = "menu." + sub.Id, LabelText = sub.Title,
                    Kind = "Submenu", SubPageId = pageRec.Id,
                });
                if (sub.DynamicOldId is not null) newPages.Add(pageRec);
            }
            newPages.Add(topRec);
        }
        // Keep user-created pages and any dynamic pages outside the spec.
        var officialIds = new HashSet<string>(StringComparer.Ordinal);
        void CollectIds(SubSpec sub)
        {
            officialIds.Add(sub.Id);
            foreach (var rr in sub.Rows)
                if (rr.Sub is { } child) CollectIds(child);
            if (sub.DynamicOldId is null) return;
            officialIds.Add(sub.DynamicOldId);
            foreach (var p in oldPages)
                if (!string.IsNullOrWhiteSpace(p.BuilderKey) && p.BuilderKey == sub.DynamicOldId)
                    officialIds.Add(p.Id);
        }
        foreach (var top in Tree)
        {
            officialIds.Add(top.Id);
            foreach (var sub in top.Subs)
                CollectIds(sub);
        }
        foreach (var id in OldOfficialIds) officialIds.Add(id);
        foreach (var p in oldPages)
            if (p.Id.StartsWith("mfdp.", StringComparison.Ordinal)) officialIds.Add(p.Id);
        foreach (var p in oldPages)
        {
            if (officialIds.Contains(p.Id)) continue;
            if (newPages.Any(n => string.Equals(n.Id, p.Id, StringComparison.Ordinal))) continue;
            newPages.Add(ClonePage(p));
        }
        doc.Pages = newPages;
    }

    private static HudPageItemRecord CloneRow(HudPageItemRecord s) => new()
    {
        Id = s.Id, LabelKey = s.LabelKey, LabelText = s.LabelText, Kind = s.Kind, Unit = s.Unit, Step = s.Step,
        Min = s.Min, Max = s.Max, Choices = s.Choices?.ToArray(), BindingKey = s.BindingKey, ActionId = s.ActionId,
        SubPageId = s.SubPageId, EnabledWhen = s.EnabledWhen, ControlId = s.ControlId, Views = s.Views?.ToArray(),
    };
}
