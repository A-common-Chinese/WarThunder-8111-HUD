// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Engine;

namespace WtHud.UI.Mfd;

/// <summary>
/// Exports the currently built MFD pages into the shared page document. Delegates are not
/// serialized; each row keeps a stable id so a later binding/action registry can resolve it.
/// </summary>
internal static class MfdPageDocumentAdapter
{
    public static HudPageDocument Export(IEnumerable<MfdPage> pages)
    {
        var document = new HudPageDocument { SchemaVersion = 1 };
        foreach (var page in pages)
        {
            var pageId = page.CacheKey;
            var record = new HudPageRecord
            {
                Id = pageId,
                TitleKey = page.TitleKey,
                TitleText = page.TitleText,
                MenuText = page.MenuText,
                MenuKey = page.MenuKey,
                MenuHintKey = page.MenuHintKey,
                ParentTitleKey = page.ParentTitleKey,
                NoCache = page.NoCache,
            };
            var index = 0;
            foreach (var item in page.Items)
            {
                var id = MfdPageIds.ItemId(pageId, item.LabelKey, index++);
                var hasBinding = item.GetBool is not null || item.GetNumber is not null
                                 || item.GetText is not null || item.GetChoice is not null
                                 || item.GetPreset is not null;
                var hasAction = item.Run is not null || item.SubPage is not null;
                record.Items.Add(new HudPageItemRecord
                {
                    Id = id,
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
            document.Pages.Add(record);
        }
        return document;
    }
}
