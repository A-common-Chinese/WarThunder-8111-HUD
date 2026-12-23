// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Engine;

namespace WtHud.UI.Mfd;

/// <summary>
/// Builds the runtime MFD pages from the engine page document (<c>mfd-pages.json</c>) only.
/// The document carries every top-level page and every subpage; behavior resolves through the
/// binding/action/subpage registry. Missing documents are seeded from the built-in pages;
/// older partial documents are migrated by adding the missing built-in pages/subpages.
/// </summary>
public static class MfdPageRenderer
{
    public static string GetStamp(string dataDirectory)
    {
        static string FileStamp(string path) => File.Exists(path)
            ? new FileInfo(path).Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":"
              + new FileInfo(path).LastWriteTimeUtc.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture)
            : "";
        return FileStamp(Path.Combine(dataDirectory, "mfd-pages.json")) + "|"
               + FileStamp(Path.Combine(dataDirectory, HudVariableStore.FileName)) + "|"
               + FileStamp(Path.Combine(dataDirectory, MfdQuickOptions.FileName)) + "|"
               + FileStamp(Path.Combine(dataDirectory, HudProjectFiles.LayoutFileName));
    }

    /// <summary>Load, seed or migrate the engine page document and return the full document.</summary>
    public static HudPageDocument EnsureDocument(string dataDirectory)
    {
        var built = MfdPages.Build();
        return LoadDocument(dataDirectory, built) ?? MfdPageDocumentAdapter.Export(built);
    }

    public static List<MfdPage> BuildEffective(string dataDirectory)
    {
        var built = MfdPages.Build();
        var document = LoadDocument(dataDirectory, built);
        if (document is null) return built;

        var registry = MfdPageRegistry.Build(built);
        var variables = HudVariableStore.Load(dataDirectory);
        var userBindings = document.Bindings
            .GroupBy(b => b.Key, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var userActions = document.Actions
            .GroupBy(a => a.Key, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var byKey = built.ToDictionary(p => p.CacheKey, StringComparer.Ordinal);
        var byId = document.Pages.ToDictionary(p => p.Id, StringComparer.Ordinal);
        var resolved = new Dictionary<string, MfdPage>(StringComparer.Ordinal);
        var itemsByRecord = new Dictionary<string, List<MfdItem>>(StringComparer.Ordinal);
        var viewId = MfdViewContext.Resolve(dataDirectory);

        MfdPage? ResolveSubPage(string subId)
        {
            if (resolved.TryGetValue(subId, out var cached)) return cached;
            if (!byId.TryGetValue(subId, out var record))
            {
                if (registry.TryGetSubPage(subId, out var fallback)) return fallback();
                return null;
            }
            var page = BuildRecordPage(record, isTop: false);
            if (!page.NoCache) resolved[subId] = page;
            return page;
        }

        MfdPage BuildRecordPage(HudPageRecord record, bool isTop)
        {
            // Dynamic pages: metadata is in the document, rows come from the registered builder.
            if (!string.IsNullOrWhiteSpace(record.BuilderKey))
            {
                if (byKey.TryGetValue(record.BuilderKey, out var builtPage))
                    return builtPage.WithItems(builtPage.Items, record.TitleText, record.MenuText);
                if (registry.TryGetSubPage(record.BuilderKey, out var build))
                {
                    var dynamicPage = build();
                    return dynamicPage.WithItems(dynamicPage.Items, record.TitleText, record.MenuText);
                }
            }
            var items = ResolveItems(record, registry, userBindings, userActions, variables,
                dataDirectory, ResolveSubPage, viewId);
            itemsByRecord[record.Id] = items;
            if (isTop && byKey.TryGetValue(record.Id, out var builtTop))
                return builtTop.WithItems(items, record.TitleText, record.MenuText);
            if (!isTop && byKey.TryGetValue(record.Id, out var builtSub))
                return builtSub.WithItems(items, record.TitleText, record.MenuText);
            return new MfdPage
            {
                Key = record.Id,
                TitleKey = string.IsNullOrWhiteSpace(record.TitleKey) ? record.Id : record.TitleKey,
                MenuKey = string.IsNullOrWhiteSpace(record.MenuKey) ? record.Id : record.MenuKey,
                MenuHintKey = string.IsNullOrWhiteSpace(record.MenuHintKey)
                    ? "menu.hint.custompage"
                    : record.MenuHintKey,
                TitleText = record.TitleText,
                MenuText = record.MenuText,
                ParentTitleKey = record.ParentTitleKey,
                NoCache = record.NoCache,
                Items = items,
            };
        }

        var result = new List<MfdPage>();
        foreach (var record in document.Pages)
        {
            // Subpages are reachable through their parent row's SubPage delegate, never as menu entries.
            if (!string.IsNullOrEmpty(record.ParentTitleKey)) continue;
            result.Add(BuildRecordPage(record, isTop: true));
        }
        // Resolve every subpage once so the quick page can reference rows inside any subpage.
        foreach (var record in document.Pages)
            if (!string.IsNullOrEmpty(record.ParentTitleKey))
                ResolveSubPage(record.Id);
        // Quick page: local per-player references (hud-quick.json) to resolved rows, in chosen order.
        var quickIndex = new Dictionary<string, MfdItem>(StringComparer.Ordinal);
        foreach (var pair in itemsByRecord)
            foreach (var it in pair.Value)
                if (!string.IsNullOrWhiteSpace(it.LabelKey) && !quickIndex.ContainsKey(it.LabelKey))
                    quickIndex[it.LabelKey] = it;
        var quickItems = new List<MfdItem>();
        foreach (var entry in MfdQuickOptions.Load(dataDirectory).Items)
        {
            if (!quickIndex.TryGetValue(entry.Key, out var it)) continue;
            quickItems.Add(string.IsNullOrWhiteSpace(entry.Label) ? it : it.WithLabel(it.LabelKey, entry.Label));
        }
        if (quickItems.Count == 0)
            quickItems.Add(new MfdItem
            {
                LabelKey = "row.quickEmpty", LabelText = "快捷页为空", Kind = ItemKind.ReadOnly,
                GetText = _ => "在编辑器 · MFD 页面 · 快捷页… 标记常用项",
            });
        var quickPage = new MfdPage
        {
            Key = MfdOfficialLayout.QuickId, TitleKey = MfdOfficialLayout.QuickId, TitleText = "快捷", MenuText = "快捷",
            MenuKey = MfdOfficialLayout.QuickId, MenuHintKey = "menu.hint.custompage", NoCache = true, Items = quickItems,
        };
        var quickAt = result.FindIndex(p => p.Key == MfdOfficialLayout.QuickId);
        if (quickAt >= 0) result[quickAt] = quickPage; else result.Insert(0, quickPage);
        return result;
    }

    private static HudPageDocument? LoadDocument(string dataDirectory, List<MfdPage> built)
    {
        var path = Path.Combine(dataDirectory, "mfd-pages.json");
        var existed = File.Exists(path);
        HudPageDocument? document = null;
        if (existed)
        {
            try { document = HudPageDocument.Load(path); }
            catch { document = null; }
            if (document is null || document.Validate().Count > 0 || document.Pages.Count == 0)
                return null; // invalid user file: fall back to built pages, do not overwrite it
        }

        var full = MfdPageDocumentAdapter.Export(built);
        if (!existed)
        {
            MfdOfficialControls.EnsureOfficialControlsPage(full);
            MfdOfficialLayout.Restructure(full);
            try { full.Save(path); } catch { }
            return full;
        }
        var officialPageChanged = MfdOfficialControls.EnsureOfficialControlsPage(document!);

        // Migrate an older overlay document to the full engine document: keep the user's page
        // order/overrides, append missing built-in pages/subpages, and mark dynamic pages.
        var changed = officialPageChanged;
        if (!MfdOfficialLayout.IsNewLayout(document!))
        {
        var existingIds = document.Pages.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        var fullById = full.Pages.ToDictionary(p => p.Id, StringComparer.Ordinal);
        foreach (var fullPage in full.Pages)
        {
            if (existingIds.Contains(fullPage.Id)) continue;
            document.Pages.Add(fullPage);
            changed = true;
        }
        foreach (var record in document.Pages)
        {
            if (record.BuilderKey is not null) continue;
            if (!fullById.TryGetValue(record.Id, out var fullRecord)) continue;
            if (!string.IsNullOrEmpty(fullRecord.BuilderKey))
            {
                // Dynamic pages are builder-owned: drop stale static rows captured by an older
                // export (e.g. the airframe list) and let the registered builder supply rows.
                if (record.BuilderKey != fullRecord.BuilderKey || record.Items.Count > 0)
                {
                    record.BuilderKey = fullRecord.BuilderKey;
                    record.Items.Clear();
                    changed = true;
                }
            }
        }
        }
        // Old flat official pages (including just-migrated partial docs) → new six-page tree.
        if (MfdOfficialLayout.Restructure(document!)) changed = true;
        if (MfdOfficialLayout.IsNewLayout(document!) && MfdOfficialLayout.UpgradeNewTree(document!)) changed = true;
        if (changed)
        {
            try
            {
                File.Copy(path, path + ".bak", overwrite: true);
                document.Save(path);
            }
            catch { }
        }
        return document;
    }

    private static List<MfdItem> ResolveItems(HudPageRecord record, MfdPageRegistry registry,
        IReadOnlyDictionary<string, HudUserBindingRecord> userBindings,
        IReadOnlyDictionary<string, HudUserActionRecord> userActions,
        HudVariableStore variables, string dataDirectory, Func<string, MfdPage?> resolveSubPage, string viewId)
    {
        var items = new List<MfdItem>();
        foreach (var itemRecord in record.Items)
        {
            MfdItem? item = null;
            var resolveId = itemRecord.BindingKey ?? itemRecord.ActionId ?? itemRecord.Id;
            if (!string.IsNullOrWhiteSpace(itemRecord.ControlId))
            {
                // Bus-bound row (custom page or explicit override of a built-in row).
                item = MfdBusControlFactory.Create(itemRecord, dataDirectory);
                if (item is not null && !string.IsNullOrWhiteSpace(itemRecord.LabelText))
                    item = item.WithLabel(itemRecord.LabelKey, itemRecord.LabelText);
            }
            else if (itemRecord.Kind == "Submenu" && !string.IsNullOrWhiteSpace(itemRecord.SubPageId)
                     && string.IsNullOrWhiteSpace(itemRecord.BindingKey) && string.IsNullOrWhiteSpace(itemRecord.ActionId))
            {
                // New-tree entry row: carries only label + subpage id; no built-in delegate needed.
                item = new MfdItem
                {
                    LabelKey = string.IsNullOrWhiteSpace(itemRecord.LabelKey) ? itemRecord.Id : itemRecord.LabelKey,
                    LabelText = itemRecord.LabelText, Kind = ItemKind.Submenu,
                };
            }
            else if (registry.TryGetItem(resolveId, out var builtItem))
            {
                item = builtItem;
                if (itemRecord.LabelKey != item.LabelKey || itemRecord.LabelText != item.LabelText)
                    item = item.WithLabel(itemRecord.LabelKey, itemRecord.LabelText);
            }
            else if (itemRecord.BindingKey is { } bindingKey
                     && userBindings.TryGetValue(bindingKey, out var binding))
            {
                item = MfdUserBindingFactory.CreateBinding(itemRecord, binding, variables, dataDirectory);
            }
            else if (itemRecord.ActionId is { } actionId
                     && userActions.TryGetValue(actionId, out var action))
            {
                item = MfdUserBindingFactory.CreateAction(itemRecord, action, variables, dataDirectory);
            }
            if (item is null) continue;
            if (itemRecord.Views is { Length: > 0 }
                && !itemRecord.Views.Any(v => string.Equals(MfdViewContext.Normalize(v), viewId, StringComparison.OrdinalIgnoreCase)))
                item = item.WithDisabled("当前布局未使用");
            if (!string.IsNullOrWhiteSpace(itemRecord.SubPageId))
            {
                var subId = itemRecord.SubPageId;
                var fallback = item.SubPage;
                item = item.WithSubPage(() => resolveSubPage(subId)
                    ?? fallback?.Invoke()
                    ?? new MfdPage
                    {
                        Key = subId,
                        TitleKey = subId,
                        MenuKey = subId,
                        MenuHintKey = "menu.hint.custompage",
                    });
            }
            items.Add(item);
        }
        return items;
    }
}
