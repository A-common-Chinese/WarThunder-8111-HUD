// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Engine;

namespace WtHud.UI.Mfd;

/// <summary>Exports reusable bindings/actions/subpages to the global catalog.</summary>
internal static class MfdBindingCatalogAdapter
{
    public static HudBindingCatalog Export(IEnumerable<MfdPage> pages)
    {
        var catalog = new HudBindingCatalog { SchemaVersion = 1 };
        foreach (var page in pages)
        {
            var index = 0;
            foreach (var item in page.Items)
            {
                var id = MfdPageIds.ItemId(page.CacheKey, item.LabelKey, index++);
                var hasBinding = item.GetBool is not null || item.GetNumber is not null
                                 || item.GetText is not null || item.GetChoice is not null
                                 || item.GetPreset is not null;
                var hasAction = item.Run is not null || item.SubPage is not null;
                if (!hasBinding && !hasAction) continue;
                catalog.Entries.Add(new HudBindingEntry
                {
                    Key = id,
                    PageId = page.CacheKey,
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
        }
        return catalog;
    }
}
