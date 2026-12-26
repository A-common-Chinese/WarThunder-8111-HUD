// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Text.Json;
using System.Text.Json.Serialization;
using WtHud.Customization;

namespace WtHud.Engine;

/// <summary>
/// Shared MFD page document. The in-game panel and the desktop editor can both consume this
/// shape; behavior is resolved through binding/action ids instead of embedded delegates.
/// </summary>
public sealed class HudPageDocument
{
    public int SchemaVersion { get; set; } = 1;
    /// <summary>
    /// Numeric path id: official root 000000000000.00000000; a new segment is appended only
    /// when existing control keys change non-incrementally. Pure additions / presentation edits keep it.
    /// </summary>
    public string Id { get; set; } = WtHud.Bus.MfdId.OfficialRoot;
    /// <summary>Control keys introduced by this MFD document (can also be declared by a layout bus).</summary>
    public List<HudMfdControlRecord> Controls { get; set; } = new();
    /// <summary>Remarks carried with this MFD for its control ids; merged into global remarks on import.</summary>
    public Dictionary<string, string> Remarks { get; set; } = new(StringComparer.Ordinal);
    public List<HudPageRecord> Pages { get; set; } = new();
    public List<HudUserBindingRecord> Bindings { get; set; } = new();
    public List<HudUserActionRecord> Actions { get; set; } = new();

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    public static HudPageDocument? FromJson(string json) =>
        JsonSerializer.Deserialize<HudPageDocument>(json, Options);

    public void Save(string path)
    {
        WtHud.Bus.MfdDocumentPolicy.PrepareSave(this, path);
        File.WriteAllText(path, ToJson());
    }

    /// <summary>Write without id policy (used for backup archives).</summary>
    public void SaveRaw(string path) => File.WriteAllText(path, ToJson());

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
        if (ValidateItemShape(copy).Count > 0) return null;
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
        ControlId = source.ControlId,
        Views = source.Views?.ToArray(),
    };

    public static readonly IReadOnlySet<string> KnownKinds = new HashSet<string>(StringComparer.Ordinal)
    {
        "Toggle", "Number", "Enum", "Action", "KeyBinding", "Text", "Preset",
        "Detail", "ReadOnly", "Submenu",
    };

    public IReadOnlyList<string> Validate(IReadOnlyCollection<string>? knownBindings = null,
                                          IReadOnlyCollection<string>? knownVariables = null)
    {
        var errors = new List<string>();
        if (SchemaVersion != 1) errors.Add("unsupported schemaVersion: " + SchemaVersion);
        if (!WtHud.Bus.MfdId.IsValid(Id, out var idError)) errors.Add("id: " + idError);
        var controlDefs = new HashSet<string>(StringComparer.Ordinal);
        foreach (var c in Controls)
        {
            if (string.IsNullOrWhiteSpace(c.Id)) errors.Add("control id is empty");
            else if (!controlDefs.Add(c.Id)) errors.Add("duplicate control id: " + c.Id);
            else if (!WtHud.Bus.HudControlBus.IsValidControlId(c.Id))
                errors.Add("invalid control id or collides with read-only field: " + c.Id);
        }
        var known = knownBindings is null
            ? null
            : new HashSet<string>(knownBindings, StringComparer.Ordinal);
        var knownVars = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (knownVariables is not null) knownVars.UnionWith(knownVariables);
        foreach (var binding in Bindings)
            if (!string.IsNullOrWhiteSpace(binding.Variable)) knownVars.Add(binding.Variable);
        foreach (var action in Actions)
            if (!string.IsNullOrWhiteSpace(action.Variable)) knownVars.Add(action.Variable);
        void CheckExpression(string prefix, string? expression, bool required = false)
        {
            if (string.IsNullOrWhiteSpace(expression))
            {
                if (required) errors.Add(prefix + ": expression is required");
                return;
            }
            try
            {
                HudExpression.CompileCached(expression, knownVars);
            }
            catch (HudExpressionException ex)
            {
                errors.Add(prefix + ": " + ex.Message);
            }
        }

        var userKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var binding in Bindings)
        {
            var prefix = "user binding " + binding.Key;
            if (string.IsNullOrWhiteSpace(binding.Key)) errors.Add("user binding key is empty");
            else if (!userKeys.Add(binding.Key)) errors.Add("duplicate user binding key: " + binding.Key);
            var needsVariable = binding.Kind != "ReadOnly";
            if ((needsVariable || !string.IsNullOrWhiteSpace(binding.Variable))
                && !HudVariableStore.IsValidName(binding.Variable))
                errors.Add(prefix + ": invalid variable name: " + binding.Variable);
            // KeyBinding: text variable edited through the MFD capture page (e.g. incremental
            // TerrainKit page's offline map hotkey).  Value is the display/restore default.
            if (binding.Kind is not ("Toggle" or "Number" or "Enum" or "Text" or "ReadOnly" or "KeyBinding"))
                errors.Add(prefix + ": unsupported kind: " + binding.Kind);
            if (binding.Kind == "Number"
                && (!double.IsFinite(binding.Step) || binding.Step <= 0
                    || !double.IsFinite(binding.Min) || !double.IsFinite(binding.Max)
                    || binding.Min > binding.Max))
                errors.Add(prefix + ": invalid number range");
            if (binding.Kind == "Enum"
                && (binding.Choices is null || binding.Choices.Length == 0
                    || binding.Choices.Any(string.IsNullOrWhiteSpace)))
                errors.Add(prefix + ": Enum requires choices");
            if (binding.Kind == "ReadOnly"
                && string.IsNullOrWhiteSpace(binding.Expression) && string.IsNullOrWhiteSpace(binding.Value))
                errors.Add(prefix + ": ReadOnly requires expression or value");
            CheckExpression(prefix + " expression", binding.Expression);
            CheckExpression(prefix + " condition", binding.Condition);
            known?.Add(binding.Key);
        }
        foreach (var action in Actions)
        {
            var prefix = "user action " + action.Key;
            if (string.IsNullOrWhiteSpace(action.Key)) errors.Add("user action key is empty");
            else if (!userKeys.Add(action.Key)) errors.Add("duplicate user action key: " + action.Key);
            var needsVariable = action.Kind is not ("OpenPage" or "Command");
            if ((needsVariable || !string.IsNullOrWhiteSpace(action.Variable))
                && !HudVariableStore.IsValidName(action.Variable))
                errors.Add(prefix + ": invalid variable name: " + action.Variable);
            if (action.Kind is not ("Toggle" or "Set" or "Increment" or "Reset"
                or "Expression" or "OpenPage" or "Command"))
                errors.Add(prefix + ": unsupported kind: " + action.Kind);
            if (action.Kind == "OpenPage" && string.IsNullOrWhiteSpace(action.Value))
                errors.Add(prefix + ": OpenPage requires a target page id in value");
            if (action.Kind == "Command" && !HudUserCommands.Allowed.Contains(action.Value ?? ""))
                errors.Add(prefix + ": unsupported command: " + action.Value);
            CheckExpression(prefix + " condition", action.Condition);
            CheckExpression(prefix + " valueExpression", action.ValueExpression);
            if (action.Kind == "Expression" && string.IsNullOrWhiteSpace(action.ValueExpression))
                errors.Add(prefix + ": Expression action requires valueExpression");
            known?.Add(action.Key);
        }
        var pageIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var page in Pages)
        {
            if (string.IsNullOrWhiteSpace(page.Id)) errors.Add("page id is empty");
            else if (!pageIds.Add(page.Id)) errors.Add("duplicate page id: " + page.Id);
            if (string.IsNullOrWhiteSpace(page.TitleKey)) errors.Add(page.Id + ": titleKey is empty");
            if (string.IsNullOrWhiteSpace(page.MenuKey)) errors.Add(page.Id + ": menuKey is empty");
            if (string.IsNullOrWhiteSpace(page.MenuHintKey)) errors.Add(page.Id + ": menuHintKey is empty");
            var itemIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in page.Items)
                ValidateItem(page.Id, item, itemIds, known, errors);
        }
        return errors;
    }

    private static void ValidateItem(string pageId, HudPageItemRecord item, HashSet<string> itemIds,
                                     HashSet<string>? known, List<string> errors)
    {
        var prefix = pageId + "." + (string.IsNullOrWhiteSpace(item.Id) ? "?" : item.Id);
        if (string.IsNullOrWhiteSpace(item.Id)) errors.Add(pageId + ": item id is empty");
        else if (!itemIds.Add(item.Id)) errors.Add(pageId + ": duplicate item id: " + item.Id);
        if (string.IsNullOrWhiteSpace(item.LabelKey)) errors.Add(prefix + ": labelKey is empty");
        foreach (var shapeError in ValidateItemShape(item))
            errors.Add(prefix + ": " + shapeError);

        if (known is null) return;
        if (!string.IsNullOrWhiteSpace(item.BindingKey) && !known.Contains(item.BindingKey))
            errors.Add(prefix + ": unknown bindingKey: " + item.BindingKey);
        if (!string.IsNullOrWhiteSpace(item.ActionId) && !known.Contains(item.ActionId))
            errors.Add(prefix + ": unknown actionId: " + item.ActionId);
        if (!string.IsNullOrWhiteSpace(item.SubPageId) && !known.Contains(item.SubPageId))
            errors.Add(prefix + ": unknown subPageId: " + item.SubPageId);
    }

    /// <summary>Kind-specific shape checks shared by page validation and row creation.</summary>
    public static IReadOnlyList<string> ValidateItemShape(HudPageItemRecord item)
    {
        var errors = new List<string>();
        if (!KnownKinds.Contains(item.Kind)) errors.Add("unknown kind: " + item.Kind);
        switch (item.Kind)
        {
            case "Toggle":
            case "KeyBinding":
            case "Text":
            case "Preset":
                if (string.IsNullOrWhiteSpace(item.BindingKey) && string.IsNullOrWhiteSpace(item.ControlId))
                    errors.Add(item.Kind + " requires bindingKey");
                break;
            case "Number":
                if (string.IsNullOrWhiteSpace(item.BindingKey) && string.IsNullOrWhiteSpace(item.ControlId))
                    errors.Add("Number requires bindingKey");
                if (!double.IsFinite(item.Step) || item.Step <= 0)
                    errors.Add("Number step must be finite and > 0");
                if (!double.IsFinite(item.Min) || !double.IsFinite(item.Max) || item.Min > item.Max)
                    errors.Add("Number min/max must be finite and min <= max");
                break;
            case "Enum":
                if (string.IsNullOrWhiteSpace(item.BindingKey) && string.IsNullOrWhiteSpace(item.ControlId))
                    errors.Add("Enum requires bindingKey");
                if (item.Choices is null || item.Choices.Length == 0)
                    errors.Add("Enum requires choices");
                else if (item.Choices.Any(string.IsNullOrWhiteSpace))
                    errors.Add("Enum choices contain an empty value");
                break;
            case "Action":
                if (string.IsNullOrWhiteSpace(item.ActionId))
                    errors.Add("Action requires actionId");
                break;
            case "Submenu":
                if (string.IsNullOrWhiteSpace(item.SubPageId))
                    errors.Add("Submenu requires subPageId");
                break;
        }
        return errors;
    }

    /// <summary>Append a row from the global binding catalog, enforcing kind constraints.</summary>
    public HudPageItemRecord? AddItemFromCatalog(string pageId, HudBindingEntry entry)
    {
        var page = FindPage(pageId);
        if (page is null) return null;
        var template = new HudPageItemRecord
        {
            Id = pageId + ".catalog." + Guid.NewGuid().ToString("N")[..8],
            LabelKey = entry.LabelKey,
            LabelText = entry.LabelText ?? entry.LabelKey,
            Kind = entry.Kind,
            Unit = entry.Unit,
            Step = entry.Step,
            Min = entry.Min,
            Max = entry.Max,
            Choices = entry.Choices,
            BindingKey = entry.BindingKey,
            ActionId = entry.ActionId,
            SubPageId = entry.SubPageId,
            EnabledWhen = entry.EnabledWhen,
        };
        if (ValidateItemShape(template).Count > 0) return null;
        page.Items.Add(template);
        return template;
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
    /// <summary>
    /// Runtime-builder key for pages whose rows are computed at entry (e.g. received config
    /// offers / rotated config). The page metadata lives in the document; the builder only
    /// supplies dynamic rows, resolved through the behavior registry.
    /// </summary>
    public string? BuilderKey { get; set; }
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
    /// <summary>Bus control id bound to this row (custom page rows or overrides of built-in rows).</summary>
        public string? ControlId { get; set; }
        /// <summary>Optional view ids this row applies to (classic / target / ffr-31mr); empty = all views.</summary>
        public string[]? Views { get; set; }
}

public sealed class HudMfdControlRecord
{
    public string Id { get; set; } = "";
    public string Type { get; set; } = "toggle";
    public System.Text.Json.Nodes.JsonNode? Default { get; set; }
    public string? Parent { get; set; }
    public string Scope { get; set; } = "project";
    public string? Remark { get; set; }
}


public sealed class HudUserBindingRecord
{
    public string Key { get; set; } = "";
    public string Variable { get; set; } = "";
    public string Kind { get; set; } = "Toggle";
    public double Min { get; set; } = 0;
    public double Max { get; set; } = 100;
    public double Step { get; set; } = 1;
    public string[]? Choices { get; set; }
    public string? Expression { get; set; }
    public string? Condition { get; set; }
    public bool Invert { get; set; }
    public string Value { get; set; } = "";
}

public sealed class HudUserActionRecord
{
    public string Key { get; set; } = "";
    public string Variable { get; set; } = "";
    public string Kind { get; set; } = "Set";
    public string Value { get; set; } = "";
    public string? ValueExpression { get; set; }
    public string? Condition { get; set; }
}

public static class HudUserCommands
{
    public static readonly IReadOnlySet<string> Allowed = new HashSet<string>(StringComparer.Ordinal)
    {
        "open.customization",
        "reload.config",
    };
}
