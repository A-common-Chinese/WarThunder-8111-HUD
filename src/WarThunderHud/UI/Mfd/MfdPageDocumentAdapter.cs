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
                MenuKey = page.MenuKey,
                MenuHintKey = page.MenuHintKey,
                ParentTitleKey = page.ParentTitleKey,
                NoCache = page.NoCache,
            };
            var index = 0;
            foreach (var item in page.Items)
            {
                var kind = item.Kind.ToString();
                record.Items.Add(new HudPageItemRecord
                {
                    Id = pageId + "." + item.LabelKey + "." + index++,
                    LabelKey = item.LabelKey,
                    LabelText = item.LabelText,
                    Kind = kind,
                    Unit = item.Unit,
                    Step = item.Step,
                    Min = item.Min == double.MinValue ? -1e9 : item.Min,
                    Max = item.Max == double.MaxValue ? 1e9 : item.Max,
                    Choices = item.Choices,
                    BindingKey = kind is "Toggle" or "Number" or "Choice" or "Text"
                        ? item.LabelKey
                        : null,
                    ActionId = kind is "Action" or "Submenu" ? item.LabelKey : null,
                    SubPageId = item.SubPage is null ? null : pageId + "." + item.LabelKey + ".sub",
                });
            }
            document.Pages.Add(record);
        }
        return document;
    }
}
