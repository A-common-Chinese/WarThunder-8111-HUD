// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Engine;

namespace WtHud.UI.Mfd;

/// <summary>Stable ids shared by the exported page document and the runtime registry.</summary>
internal static class MfdPageIds
{
    public static string ItemId(string pageId, string labelKey, int index) =>
        pageId + "." + labelKey + "." + index;

    public static string SubPageId(string itemId) => itemId + ".sub";
}

/// <summary>
/// Resolves serialized page rows (top-level pages and every subpage) back to the built-in
/// delegate-bearing items. The page document stores ids only; this registry is the bridge to
/// the existing MFD behavior.
/// </summary>
internal sealed class MfdPageRegistry
{
    private readonly Dictionary<string, MfdItem> _items = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Func<MfdPage>> _subPages = new(StringComparer.Ordinal);

    public static MfdPageRegistry Build(IEnumerable<MfdPage> pages)
    {
        var registry = new MfdPageRegistry();
        var visited = new HashSet<string>(StringComparer.Ordinal);
        foreach (var page in pages)
            registry.Register(page, page.CacheKey, visited);
        return registry;
    }

    private void Register(MfdPage page, string pageId, HashSet<string> visited)
    {
        if (!visited.Add(pageId)) return;
        var index = 0;
        foreach (var item in page.Items)
        {
            var id = MfdPageIds.ItemId(pageId, item.LabelKey, index++);
            _items[id] = item;
            if (item.SubPage is { } subPage)
            {
                var subId = MfdPageIds.SubPageId(id);
                _subPages[subId] = subPage;
                try { Register(subPage(), subId, visited); }
                catch { /* dynamic subpage may need runtime state */ }
            }
        }
    }

    public bool TryGetItem(string id, out MfdItem item) => _items.TryGetValue(id, out item!);

    public bool TryGetSubPage(string id, out Func<MfdPage> subPage) =>
        _subPages.TryGetValue(id, out subPage!);

    public IReadOnlyCollection<string> Keys =>
        _items.Keys.Concat(_subPages.Keys).ToHashSet(StringComparer.Ordinal);

    public int ItemCount => _items.Count;
    public int SubPageCount => _subPages.Count;
}
