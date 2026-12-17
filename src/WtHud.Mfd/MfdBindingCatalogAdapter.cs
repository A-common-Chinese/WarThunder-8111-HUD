// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Engine;

namespace WtHud.UI.Mfd;

/// <summary>Exports reusable bindings/actions/subpages to the global catalog (all pages + subpages).</summary>
public static class MfdBindingCatalogAdapter
{
    public static HudBindingCatalog Export(IEnumerable<MfdPage> pages)
    {
        var catalog = new HudBindingCatalog { SchemaVersion = 1 };
        var visited = new HashSet<string>(StringComparer.Ordinal);
        foreach (var page in pages)
            ExportPage(catalog, page, page.CacheKey, visited);
        return catalog;
    }

    private static void ExportPage(HudBindingCatalog catalog, MfdPage page, string pageId,
        HashSet<string> visited)
    {
        if (!visited.Add(pageId)) return;
        if (page.NoCache) return;
        var index = 0;
        foreach (var item in page.Items)
        {
            var id = MfdPageIds.ItemId(pageId, item.LabelKey, index++);
            var hasBinding = item.GetBool is not null || item.GetNumber is not null
                             || item.GetText is not null || item.GetChoice is not null
                             || item.GetPreset is not null;
            var hasAction = item.Run is not null || item.SubPage is not null;
            if (hasBinding || hasAction)
            {
                catalog.Entries.Add(new HudBindingEntry
                {
                    Key = id,
                    PageId = pageId,
                    LabelKey = item.LabelKey,
                    LabelText = item.LabelText,
                    Kind = item.Kind.ToString(),
                    Unit = item.Unit,
                    Step = item.Step,
                    Min = item.Min == double.MinValue ? -1e9 : item.Min,
                    Max = item.Max == double.MaxValue ? 1e9 : item.Max,
                    Choices = item.Choices,
                    BindingKey = hasBinding ? id : null,
                    ActionId = hasAction ? id : null,
                    SubPageId = item.SubPage is null ? null : MfdPageIds.SubPageId(id),
                });
            }
            if (item.SubPage is { } subPage)
            {
                try
                {
                    ExportPage(catalog, subPage(), MfdPageIds.SubPageId(id), visited);
                }
                catch { }
            }
        }
    }
}
