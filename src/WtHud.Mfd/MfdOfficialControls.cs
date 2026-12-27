// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Bus;
using WtHud.Engine;

namespace WtHud.UI.Mfd;

/// <summary>
/// Official shared MFD page generated from the shared Control Layout. Covers every shared
/// element switch (including ones not used by the current HUD); toggling an unused switch only
/// changes its bus value and has no visual effect. Rows are bus-bound via ControlId.
/// </summary>
public static class MfdOfficialControls
{
    public const string PageId = "page.elements";

    public static bool EnsureOfficialControlsPage(HudPageDocument doc)
    {
        var changed = false;
        // New six-page tree already carries every shared control in its display subpages.
        if (MfdOfficialLayout.IsNewLayout(doc)) return false;
        var layout = OfficialControlLayout.Current;
        // Official display-page rows that historically edited legacy HudConfig fields are rebound
        // to the shared bus controls (same switch as page.elements; no duplicate state).
        var rebind = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["row.showHud"] = "show_hud",
            ["row.ladder"] = "show_pitch_ladder",
            ["row.fpm"] = "show_fpm",
            ["row.splashEnabled"] = "show_splash",
        };
        foreach (var pg in doc.Pages)
            foreach (var item in pg.Items)
                if (string.IsNullOrWhiteSpace(item.ControlId)
                    && (rebind.TryGetValue(item.LabelKey ?? "", out var cid) || rebind.TryGetValue(item.Id, out cid)))
                {
                    item.ControlId = cid;
                    changed = true;
                }
        var page = doc.FindPage(PageId);
        if (page is null)
        {
            page = new HudPageRecord
            {
                Id = PageId, TitleKey = "page.elements", TitleText = "HUD 元素", MenuText = "HUD 元素",
                MenuKey = "page.elements", MenuHintKey = "menu.hint.custompage",
            };
            doc.Pages.Add(page);
            changed = true;
        }
        else
        {
            page.TitleText ??= "HUD 元素";
            page.MenuText ??= "HUD 元素";
        }
        var have = page.Items.Where(i => !string.IsNullOrWhiteSpace(i.ControlId)).Select(i => i.ControlId!).ToHashSet(StringComparer.Ordinal);
        foreach (var c in layout.Controls)
        {
            if (have.Contains(c.Id)) continue;
            var itemId = PageId + ".row." + c.Id;
            var n = 1;
            while (page.Items.Any(i => i.Id == itemId))
                itemId = PageId + ".row." + c.Id + "." + (++n).ToString(System.Globalization.CultureInfo.InvariantCulture);
            page.Items.Add(new HudPageItemRecord
            {
                Id = itemId, LabelKey = "row." + c.Id, LabelText = string.IsNullOrWhiteSpace(c.Remark) ? c.Id : c.Remark,
                Kind = "Toggle", ControlId = c.Id, BindingKey = null,
                Step = 1, Min = -1e9, Max = 1e9,
            });
            changed = true;
        }
        return changed;
    }
}
