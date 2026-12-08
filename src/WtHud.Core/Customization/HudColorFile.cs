// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Text.Json.Serialization;

namespace WtHud.Customization;

/// <summary>独立的颜色/外观文件：主题 token + 按模块路径的样式覆盖。</summary>
public sealed class HudColorFile
{
    [JsonPropertyName("schemaVersion")] public int SchemaVersion { get; set; } = 1;
    [JsonPropertyName("themes")] public Dictionary<string, HudThemeTokens> Themes { get; set; } = new();
    [JsonPropertyName("overrides")] public Dictionary<string, HudStyleOverride> Overrides { get; set; } = new();
}

/// <summary>在布局与颜色文件之间搬运 Style。</summary>
public static class HudColorOverrides
{
    public static void Apply(HudLayoutFile layout, HudColorFile color)
    {
        foreach (var (path, style) in color.Overrides)
            SetStyle(layout, path, style);
    }

    public static Dictionary<string, HudStyleOverride> Extract(HudLayoutFile layout)
    {
        var result = new Dictionary<string, HudStyleOverride>(StringComparer.Ordinal);
        foreach (var (moduleId, module) in layout.Modules)
        {
            if (module.Style is not null) result[moduleId] = module.Style;
            foreach (var (slotId, slot) in module.Slots)
                if (slot.Style is not null) result[moduleId + "." + slotId] = slot.Style;
            foreach (var (elementId, element) in module.Elements)
            {
                if (element.Style is not null) result[moduleId + "." + elementId] = element.Style;
                foreach (var (slotId, slot) in element.Slots)
                    if (slot.Style is not null) result[moduleId + "." + elementId + "." + slotId] = slot.Style;
            }
        }
        return result;
    }

    public static void Clear(HudLayoutFile layout)
    {
        foreach (var module in layout.Modules.Values)
        {
            module.Style = null;
            foreach (var slot in module.Slots.Values) slot.Style = null;
            foreach (var element in module.Elements.Values)
            {
                element.Style = null;
                foreach (var slot in element.Slots.Values) slot.Style = null;
            }
        }
    }

    private static void SetStyle(HudLayoutFile layout, string path, HudStyleOverride style)
    {
        var parts = path.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 1 && layout.Modules.TryGetValue(parts[0], out var module))
            module.Style = style;
        else if (parts.Length == 2
                 && layout.Modules.TryGetValue(parts[0], out var module2))
        {
            if (module2.Slots.TryGetValue(parts[1], out var slot)) slot.Style = style;
            else if (module2.Elements.TryGetValue(parts[1], out var element)) element.Style = style;
        }
        else if (parts.Length == 3
                 && layout.Modules.TryGetValue(parts[0], out var module3)
                 && module3.Elements.TryGetValue(parts[1], out var element3)
                 && element3.Slots.TryGetValue(parts[2], out var slot3))
            slot3.Style = style;
    }
}
