// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Engine;

namespace WtHud.UI.Mfd;

/// <summary>
/// Applies an optional mfd-pages.json overlay to the code-built pages. The overlay can reorder,
/// hide and relabel rows while every behavior still resolves through <see cref="MfdPageRegistry"/>.
/// Missing/invalid documents fall back to the legacy pages.
/// </summary>
internal static class MfdPageRenderer
{
    public static List<MfdPage> BuildEffective(string dataDirectory)
    {
        var built = MfdPages.Build();
        var path = Path.Combine(dataDirectory, "mfd-pages.json");
        var document = HudPageDocument.Load(path);
        if (document is null || document.Validate().Count > 0 || document.Pages.Count == 0)
            return built;

        var registry = MfdPageRegistry.Build(built);
        var byKey = built.ToDictionary(p => p.CacheKey, StringComparer.Ordinal);
        var result = new List<MfdPage>();
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var pageRecord in document.Pages)
        {
            if (!byKey.TryGetValue(pageRecord.Id, out var page)) continue;
            var items = new List<MfdItem>();
            foreach (var itemRecord in pageRecord.Items)
            {
                var resolveId = itemRecord.BindingKey ?? itemRecord.ActionId ?? itemRecord.Id;
                if (!registry.TryGetItem(resolveId, out var item)) continue;
                if (itemRecord.LabelKey != item.LabelKey || itemRecord.LabelText != item.LabelText)
                    item = item.WithLabel(itemRecord.LabelKey, itemRecord.LabelText);
                items.Add(item);
            }
            result.Add(page.WithItems(items));
            used.Add(pageRecord.Id);
        }
        // New code pages not present in an old overlay stay available.
        result.AddRange(built.Where(page => !used.Contains(page.CacheKey)));
        return result;
    }
}
