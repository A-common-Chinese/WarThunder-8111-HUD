// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace WtHud.Engine;

/// <summary>
/// Shared MFD page document. The in-game panel and the desktop editor can both consume this
/// shape; behavior is resolved through binding/action ids instead of embedded delegates.
/// </summary>
public sealed class HudPageDocument
{
    public int SchemaVersion { get; set; } = 1;
    public List<HudPageRecord> Pages { get; set; } = new();

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    public static HudPageDocument? FromJson(string json) =>
        JsonSerializer.Deserialize<HudPageDocument>(json, Options);

    public void Save(string path) => File.WriteAllText(path, ToJson());

    public static HudPageDocument? Load(string path) =>
        File.Exists(path) ? FromJson(File.ReadAllText(path)) : null;

    public HudPageRecord AddPage(string titleText)
    {
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var page = new HudPageRecord
        {
            Id = "custom." + suffix,
            TitleKey = "page.custom." + suffix,
            MenuKey = "page.custom." + suffix,
            MenuHintKey = "menu.hint.custompage",
            TitleText = titleText,
            MenuText = titleText,
        };
        Pages.Add(page);
        return page;
    }

    public bool RemovePage(string pageId)
    {
        if (Pages.Count <= 1) return false;
        return Pages.RemoveAll(p => string.Equals(p.Id, pageId, StringComparison.Ordinal)) > 0;
    }

    public HudPageRecord? FindPage(string pageId) =>
        Pages.FirstOrDefault(p => string.Equals(p.Id, pageId, StringComparison.Ordinal));

    public HudPageItemRecord? FindItem(string itemId) =>
        Pages.SelectMany(p => p.Items).FirstOrDefault(i => string.Equals(i.Id, itemId, StringComparison.Ordinal));

    public bool MovePage(string pageId, int delta)
    {
        var index = Pages.FindIndex(p => string.Equals(p.Id, pageId, StringComparison.Ordinal));
        var target = index + delta;
        if (index < 0 || target < 0 || target >= Pages.Count) return false;
        (Pages[index], Pages[target]) = (Pages[target], Pages[index]);
        return true;
    }

    public bool MoveItem(string pageId, string itemId, int delta)
    {
        var page = FindPage(pageId);
        if (page is null) return false;
        var index = page.Items.FindIndex(i => string.Equals(i.Id, itemId, StringComparison.Ordinal));
        var target = index + delta;
        if (index < 0 || target < 0 || target >= page.Items.Count) return false;
        (page.Items[index], page.Items[target]) = (page.Items[target], page.Items[index]);
        return true;
    }

    public bool RemoveItem(string pageId, string itemId)
    {
        var page = FindPage(pageId);
        if (page is null) return false;
        return page.Items.RemoveAll(i => string.Equals(i.Id, itemId, StringComparison.Ordinal)) > 0;
    }

    public HudPageItemRecord? DuplicateItem(string pageId, string itemId)
    {
        var page = FindPage(pageId);
        if (page is null) return null;
        var index = page.Items.FindIndex(i => string.Equals(i.Id, itemId, StringComparison.Ordinal));
        if (index < 0) return null;
        var copy = CloneItem(page.Items[index], page.Items[index].Id + ".copy." + Guid.NewGuid().ToString("N")[..6]);
        page.Items.Insert(index + 1, copy);
        return copy;
    }

    /// <summary>Append a configured row by reusing another row's binding/action ids.</summary>
    public HudPageItemRecord? AddItemFrom(string pageId, string sourceItemId)
    {
        var page = FindPage(pageId);
        var source = FindItem(sourceItemId);
        if (page is null || source is null) return null;
        if (string.IsNullOrWhiteSpace(source.BindingKey) && string.IsNullOrWhiteSpace(source.ActionId)
            && string.IsNullOrWhiteSpace(source.SubPageId))
            return null;
        var copy = CloneItem(source, pageId + ".custom." + Guid.NewGuid().ToString("N")[..8]);
        if (string.IsNullOrWhiteSpace(copy.LabelText)) copy.LabelText = source.LabelKey;
        page.Items.Add(copy);
        return copy;
    }

    private static HudPageItemRecord CloneItem(HudPageItemRecord source, string id) => new()
    {
        Id = id,
        LabelKey = source.LabelKey,
        LabelText = source.LabelText,
        Kind = source.Kind,
        Unit = source.Unit,
        Step = source.Step,
        Min = source.Min,
        Max = source.Max,
        Choices = source.Choices,
        BindingKey = source.BindingKey,
        ActionId = source.ActionId,
        SubPageId = source.SubPageId,
        EnabledWhen = source.EnabledWhen,
    };

    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (SchemaVersion != 1) errors.Add("unsupported schemaVersion: " + SchemaVersion);
        var pageIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var page in Pages)
        {
            if (string.IsNullOrWhiteSpace(page.Id)) errors.Add("page id is empty");
            else if (!pageIds.Add(page.Id)) errors.Add("duplicate page id: " + page.Id);
            var itemIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in page.Items)
            {
                if (string.IsNullOrWhiteSpace(item.Id)) errors.Add(page.Id + ": item id is empty");
                else if (!itemIds.Add(item.Id)) errors.Add(page.Id + ": duplicate item id: " + item.Id);
            }
        }
        return errors;
    }
}

public sealed class HudPageRecord
{
    public string Id { get; set; } = "";
    public string TitleKey { get; set; } = "";
    public string? TitleText { get; set; }
    public string? MenuText { get; set; }
    public string MenuKey { get; set; } = "";
    public string MenuHintKey { get; set; } = "";
    public string? ParentTitleKey { get; set; }
    public bool NoCache { get; set; }
    public List<HudPageItemRecord> Items { get; set; } = new();
}

public sealed class HudPageItemRecord
{
    public string Id { get; set; } = "";
    public string LabelKey { get; set; } = "";
    public string? LabelText { get; set; }
    public string Kind { get; set; } = "ReadOnly";
    public string Unit { get; set; } = "";
    public double Step { get; set; } = 1;
    public double Min { get; set; } = double.MinValue;
    public double Max { get; set; } = double.MaxValue;
    public string[]? Choices { get; set; }
    public string? BindingKey { get; set; }
    public string? ActionId { get; set; }
    public string? SubPageId { get; set; }
    public string? EnabledWhen { get; set; }
}
