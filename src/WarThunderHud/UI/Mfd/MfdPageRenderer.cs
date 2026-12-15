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
    public static string GetStamp(string dataDirectory)
    {
        static string FileStamp(string path) => File.Exists(path)
            ? new FileInfo(path).Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":"
              + new FileInfo(path).LastWriteTimeUtc.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture)
            : "";
        return FileStamp(Path.Combine(dataDirectory, "mfd-pages.json")) + "|"
               + FileStamp(Path.Combine(dataDirectory, HudVariableStore.FileName));
    }

    public static List<MfdPage> BuildEffective(string dataDirectory)
    {
        var built = MfdPages.Build();
        var path = Path.Combine(dataDirectory, "mfd-pages.json");
        var document = HudPageDocument.Load(path);
        if (document is null || document.Validate().Count > 0 || document.Pages.Count == 0)
            return built;

        var registry = MfdPageRegistry.Build(built);
        var variables = HudVariableStore.Load(dataDirectory);
        var userBindings = document.Bindings
            .GroupBy(b => b.Key, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var userActions = document.Actions
            .GroupBy(a => a.Key, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var byKey = built.ToDictionary(p => p.CacheKey, StringComparer.Ordinal);
        var result = new List<MfdPage>();
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var pageRecord in document.Pages)
        {
            var items = ResolveItems(pageRecord, registry, userBindings, userActions, variables, dataDirectory);
            if (byKey.TryGetValue(pageRecord.Id, out var page))
            {
                result.Add(page.WithItems(items, pageRecord.TitleText, pageRecord.MenuText));
                used.Add(pageRecord.Id);
            }
            else
            {
                // A page created only in the document has no built-in special behavior; it still
                // renders through the generic item page and resolves rows by binding/action id.
                result.Add(new MfdPage
                {
                    Key = pageRecord.Id,
                    TitleKey = string.IsNullOrWhiteSpace(pageRecord.TitleKey) ? pageRecord.Id : pageRecord.TitleKey,
                    MenuKey = string.IsNullOrWhiteSpace(pageRecord.MenuKey) ? pageRecord.Id : pageRecord.MenuKey,
                    MenuHintKey = string.IsNullOrWhiteSpace(pageRecord.MenuHintKey)
                        ? "menu.hint.custompage"
                        : pageRecord.MenuHintKey,
                    TitleText = pageRecord.TitleText,
                    MenuText = pageRecord.MenuText,
                    ParentTitleKey = pageRecord.ParentTitleKey,
                    NoCache = true,
                    Items = items,
                });
            }
        }
        // New code pages not present in an old overlay stay available.
        result.AddRange(built.Where(page => !used.Contains(page.CacheKey)));
        return result;
    }

    private static List<MfdItem> ResolveItems(HudPageRecord record, MfdPageRegistry registry,
        IReadOnlyDictionary<string, HudUserBindingRecord> userBindings,
        IReadOnlyDictionary<string, HudUserActionRecord> userActions,
        HudVariableStore variables, string dataDirectory)
    {
        var items = new List<MfdItem>();
        foreach (var itemRecord in record.Items)
        {
            MfdItem? item = null;
            var resolveId = itemRecord.BindingKey ?? itemRecord.ActionId ?? itemRecord.Id;
            if (registry.TryGetItem(resolveId, out var builtItem))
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
            if (item is not null) items.Add(item);
        }
        return items;
    }
}
