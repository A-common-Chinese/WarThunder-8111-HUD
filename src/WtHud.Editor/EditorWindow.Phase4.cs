// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using WtHud.Customization;
using WtHud.Engine;

namespace WtHud.UI.EditorWpf;

public sealed record VariableUsage(
    string Source,
    string Location,
    string Detail,
    int TabIndex,
    string? ModuleId = null,
    string? PageId = null,
    string? ItemId = null);

/// <summary>
/// Phase 4: variable usage index, cross-panel navigation, and the MFD catalog picker.
/// </summary>
public sealed partial class EditorWindow
{
    private Action<string, string?>? _mfdNavigate;
    private Action? _variableUsageRefresh;
    private string? _mfdSelectedPageId;
    private string? _mfdSelectedItemId;

    private static bool VariableMentioned(string? text, string variable)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        return Regex.IsMatch(text, @"(?<![A-Za-z0-9_])" + Regex.Escape(variable) + @"(?![A-Za-z0-9_])");
    }

    private List<VariableUsage> CollectVariableUsages(string variable)
    {
        var result = new List<VariableUsage>();
        if (string.IsNullOrWhiteSpace(variable)) return result;
        bool Ref(string? text) => VariableMentioned(text, variable);
        var dataDir = WtHud.AppPaths.DataDirectory;

        // ---- MFD pages: user bindings/actions, item visibility conditions --------------------
        var pagePath = Path.Combine(dataDir, "mfd-pages.json");
        var pages = HudPageDocument.Load(pagePath);
        if (pages is not null)
        {
            (string? PageId, string? ItemId) FindItem(string? key, bool binding)
            {
                foreach (var page in pages.Pages)
                    foreach (var item in page.Items)
                    {
                        var hit = binding ? item.BindingKey == key : item.ActionId == key;
                        if (hit) return (page.Id, item.Id);
                    }
                return (null, null);
            }

            foreach (var binding in pages.Bindings)
            {
                if (binding.Variable == variable)
                {
                    var (pageId, itemId) = FindItem(binding.Key, binding: true);
                    result.Add(new VariableUsage("MFD 页面", $"绑定 {binding.Key}",
                        $"Variable = {variable}", 4, PageId: pageId, ItemId: itemId));
                }
                if (Ref(binding.Expression))
                    result.Add(new VariableUsage("MFD 页面", $"绑定 {binding.Key} · Expression",
                        binding.Expression!, 4, PageId: FindItem(binding.Key, true).PageId, ItemId: FindItem(binding.Key, true).ItemId));
                if (Ref(binding.Condition))
                    result.Add(new VariableUsage("MFD 页面", $"绑定 {binding.Key} · Condition",
                        binding.Condition!, 4, PageId: FindItem(binding.Key, true).PageId, ItemId: FindItem(binding.Key, true).ItemId));
            }
            foreach (var action in pages.Actions)
            {
                if (action.Variable == variable)
                {
                    var (pageId, itemId) = FindItem(action.Key, binding: false);
                    result.Add(new VariableUsage("MFD 页面", $"动作 {action.Key}",
                        $"Variable = {variable}", 4, PageId: pageId, ItemId: itemId));
                }
                if (Ref(action.ValueExpression))
                    result.Add(new VariableUsage("MFD 页面", $"动作 {action.Key} · ValueExpression",
                        action.ValueExpression!, 4, PageId: FindItem(action.Key, false).PageId, ItemId: FindItem(action.Key, false).ItemId));
                if (Ref(action.Condition))
                    result.Add(new VariableUsage("MFD 页面", $"动作 {action.Key} · Condition",
                        action.Condition!, 4, PageId: FindItem(action.Key, false).PageId, ItemId: FindItem(action.Key, false).ItemId));
            }
            foreach (var page in pages.Pages)
                foreach (var item in page.Items)
                    if (Ref(item.EnabledWhen))
                        result.Add(new VariableUsage("MFD 页面",
                            $"{(page.TitleText ?? page.TitleKey)} / {item.LabelText ?? item.LabelKey} · EnabledWhen",
                            item.EnabledWhen!, 4, PageId: page.Id, ItemId: item.Id));
        }

        // ---- layout: slot/element expressions and visibility ---------------------------------
        // ---- 1.0 project modules: unit expressions + module visibility formulas ---------------
        try
        {
            if (HudProjectStore.IsNewPackage(dataDir))
            {
                var project = HudProjectStore.Load(dataDir, persistConverted: false);
                void VisitProjectUnit(HudUnitRecord unit, string moduleId)
                {
                    foreach (var (key, text) in unit.Data)
                        if (Ref(text))
                            result.Add(new VariableUsage("HUD 单元（1.0）", $"{moduleId} / {unit.Id} · {key}",
                                text, 3, ModuleId: moduleId));
                    foreach (var child in unit.Children) VisitProjectUnit(child, moduleId);
                }
                foreach (var (moduleId, module) in project.Modules.Modules)
                {
                    if (Ref(module.Visibility?.Expression))
                        result.Add(new VariableUsage("HUD 单元（1.0）", $"{moduleId} · visibility",
                            module.Visibility!.Expression!, 3, ModuleId: moduleId));
                    foreach (var unit in module.Units) VisitProjectUnit(unit, moduleId);
                }
            }
        }
        catch
        {
            // Project extras are optional for the variable index.
        }

        foreach (var (moduleId, module) in _set.Layout.Modules)
        {
            var moduleName = ModuleName(moduleId);
            foreach (var (slotId, slot) in module.Slots)
            {
                if (Ref(slot.Expression))
                    result.Add(new VariableUsage("布局", $"{moduleName} / 槽位 {slotId} · Expression",
                        slot.Expression!, 1, ModuleId: moduleId));
                if (Ref(slot.Text?.Expression))
                    result.Add(new VariableUsage("布局", $"{moduleName} / 槽位 {slotId} · Text",
                        slot.Text!.Expression!, 1, ModuleId: moduleId));
                if (Ref(slot.Visibility?.Expression))
                    result.Add(new VariableUsage("布局", $"{moduleName} / 槽位 {slotId} · Visibility",
                        slot.Visibility!.Expression!, 1, ModuleId: moduleId));
            }
            foreach (var (elementId, element) in module.Elements)
            {
                if (Ref(element.Text?.Expression))
                    result.Add(new VariableUsage("布局", $"{moduleName} / 元素 {elementId} · Text",
                        element.Text!.Expression!, 1, ModuleId: moduleId));
                if (Ref(element.Visibility?.Expression))
                    result.Add(new VariableUsage("布局", $"{moduleName} / 元素 {elementId} · Visibility",
                        element.Visibility!.Expression!, 1, ModuleId: moduleId));
            }
        }

        // ---- HUD units (hud-units.json) and custom feature packages ---------------------------
        void ScanUnits(HudUnitDocument? document, string source, int tabIndex, string prefix = "")
        {
            if (document is null) return;
            void Visit(HudUnitRecord unit)
            {
                if (Ref(unit.Text))
                    result.Add(new VariableUsage(source, prefix + unit.Id + " · Text",
                        unit.Text, tabIndex));
                foreach (var (key, text) in unit.Data)
                {
                    if (Ref(text))
                        result.Add(new VariableUsage(source, prefix + unit.Id + " · Data." + key,
                            text, tabIndex));
                }
                foreach (var child in unit.Children) Visit(child);
            }
            foreach (var unit in document.Units) Visit(unit);
        }

        ScanUnits(HudUnitDocument.Load(Path.Combine(dataDir, "hud-units.json")), "HUD 单元", 3);

        try
        {
            var features = HudFeatureFile.Load(dataDir);
            foreach (var feature in features.CustomFeatures)
            {
                if (string.IsNullOrWhiteSpace(feature.File)) continue;
                var path = Path.IsPathRooted(feature.File) ? feature.File : Path.Combine(dataDir, feature.File);
                var doc = HudUnitDocument.Load(path);
                ScanUnits(doc, "功能包 " + (string.IsNullOrWhiteSpace(feature.Name) ? feature.Id : feature.Name), 6,
                    feature.Id + " / ");
            }
        }
        catch
        {
            // Feature package files are optional for the variable index.
        }

        return result
            .OrderBy(u => u.TabIndex)
            .ThenBy(u => u.Source, StringComparer.Ordinal)
            .ThenBy(u => u.Location, StringComparer.Ordinal)
            .ToList();
    }

    private void NavigateToVariableUsage(VariableUsage usage)
    {
        switch (usage.TabIndex)
        {
            case 4:
                if (MfdPagesHost.Content is null) OnMfdPages(this, new RoutedEventArgs());
                WorkspaceTabs.SelectedIndex = 4;
                if (!string.IsNullOrEmpty(usage.PageId))
                    _mfdNavigate?.Invoke(usage.PageId!, usage.ItemId);
                break;
            case 1:
                WorkspaceTabs.SelectedIndex = 1;
                if (usage.ModuleId is not null
                    && _set.Layout.Modules.TryGetValue(usage.ModuleId, out var module))
                    SelectCanvasModuleInInspector(module);
                break;
            case 3:
                if (EngineUnitsHost.Content is null) EngineUnitsHost.Content = BuildEngineUnitsView();
                WorkspaceTabs.SelectedIndex = 3;
                break;
            case 6:
                if (EngineFeaturesHost.Content is null) EngineFeaturesHost.Content = BuildEngineFeaturesView();
                WorkspaceTabs.SelectedIndex = 6;
                break;
        }
        StatusText.Text = $"已跳转：{usage.Source} · {usage.Location}";
    }

    private string? PickCatalogKey(Window owner, HudBindingCatalog? catalog, HudPageDocument document,
        string property)
    {
        var entries = new List<(string Key, string Display)>();
        if (catalog is not null)
        {
            foreach (var entry in catalog.Entries)
            {
                var key = property switch
                {
                    "BindingKey" => entry.BindingKey is null ? null : entry.Key,
                    "ActionId" => entry.ActionId is null ? null : entry.Key,
                    "SubPageId" => entry.SubPageId,
                    _ => null,
                };
                if (string.IsNullOrWhiteSpace(key)) continue;
                entries.Add((key!, $"{(entry.LabelText ?? entry.LabelKey)}  [{entry.Kind}]  → {key}"));
            }
        }
        if (entries.Count == 0)
        {
            foreach (var page in document.Pages)
                foreach (var item in page.Items)
                {
                    var key = property switch
                    {
                        "BindingKey" => item.BindingKey,
                        "ActionId" => item.ActionId,
                        "SubPageId" => item.SubPageId,
                        _ => null,
                    };
                    if (!string.IsNullOrWhiteSpace(key))
                        entries.Add((key!, $"{(item.LabelText ?? item.LabelKey)}  [{item.Kind}]  → {key}"));
                }
        }
        entries = entries.GroupBy(e => e.Key, StringComparer.Ordinal).Select(g => g.First()).ToList();
        if (entries.Count == 0) return null;

        var window = new Window
        {
            Owner = owner,
            Title = "目录选择器 · " + property,
            Width = 620,
            Height = 520,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = EditorUi.Background,
            Foreground = EditorUi.Text,
        };
        var panel = new DockPanel { Margin = new Thickness(14) };
        var search = new TextBox
        {
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            Margin = new Thickness(0, 0, 0, 8),
            Padding = new Thickness(8, 5, 8, 5),
            ToolTip = "过滤目录项（名称 / key / 类型）",
        };
        DockPanel.SetDock(search, Dock.Top);
        var list = new ListBox
        {
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var ok = new Button { Content = "选用", Padding = new Thickness(14, 5, 14, 5), Margin = new Thickness(0, 0, 8, 0) };
        var cancel = new Button { Content = "取消", Padding = new Thickness(14, 5, 14, 5) };
        footer.Children.Add(ok);
        footer.Children.Add(cancel);
        DockPanel.SetDock(footer, Dock.Bottom);

        (string Key, string Display)[] shown = entries.ToArray();
        void ApplyFilter()
        {
            var q = search.Text.Trim();
            shown = entries.Where(e => q.Length == 0
                || e.Display.Contains(q, StringComparison.OrdinalIgnoreCase)).ToArray();
            list.ItemsSource = shown.Select(e => e.Display).ToList();
            if (shown.Length > 0) list.SelectedIndex = 0;
        }
        string? picked = null;
        search.TextChanged += (_, _) => ApplyFilter();
        list.MouseDoubleClick += (_, _) =>
        {
            if (list.SelectedIndex >= 0 && list.SelectedIndex < shown.Length)
            {
                picked = shown[list.SelectedIndex].Key;
                window.Close();
            }
        };
        ok.Click += (_, _) =>
        {
            if (list.SelectedIndex >= 0 && list.SelectedIndex < shown.Length)
            {
                picked = shown[list.SelectedIndex].Key;
                window.Close();
            }
        };
        cancel.Click += (_, _) => window.Close();

        panel.Children.Add(search);
        panel.Children.Add(list);
        panel.Children.Add(footer);
        window.Content = panel;
        ApplyFilter();
        search.Focus();
        window.ShowDialog();
        return picked;
    }
}
