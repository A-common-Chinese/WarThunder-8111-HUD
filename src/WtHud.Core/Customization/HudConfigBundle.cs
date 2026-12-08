// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Drawing.Text;
using System.Text.Json.Serialization;

namespace WtHud.Customization;

/// <summary>完整/部分配置包；缺失的域为 null，导入时跳过而不是清空。</summary>
public sealed class HudConfigBundle
{
    [JsonPropertyName("schemaVersion")] public int SchemaVersion { get; set; } = 1;
    [JsonPropertyName("kind")] public string Kind { get; set; } = "wthud-config";
    [JsonPropertyName("layout")] public HudLayoutFile? Layout { get; set; }
    [JsonPropertyName("color")] public HudColorFile? Color { get; set; }
    [JsonPropertyName("text")] public HudTextFile? Text { get; set; }
}

/// <summary>字体可用性检查，供导入颜色时提示回退。</summary>
public static class HudFontAvailability
{
    public const string DefaultFallback = "Microsoft YaHei UI";

    public static IReadOnlyList<string> MissingFamilies(HudColorFile color)
    {
        var installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var collection = new InstalledFontCollection();
            foreach (var family in collection.Families) installed.Add(family.Name);
        }
        catch
        {
            return Array.Empty<string>();
        }

        var missing = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var theme in color.Themes.Values)
            if (!string.IsNullOrWhiteSpace(theme.FontFamily) && !installed.Contains(theme.FontFamily))
                missing.Add(theme.FontFamily);
        foreach (var style in color.Overrides.Values)
            if (!string.IsNullOrWhiteSpace(style.FontFamily) && !installed.Contains(style.FontFamily))
                missing.Add(style.FontFamily!);
        return missing.ToList();
    }

    public static void ApplyFallback(HudColorFile color)
    {
        foreach (var theme in color.Themes.Values)
            if (!string.IsNullOrWhiteSpace(theme.FontFamily) && !Installed(theme.FontFamily))
                theme.FontFamily = DefaultFallback;
        foreach (var style in color.Overrides.Values)
            if (!string.IsNullOrWhiteSpace(style.FontFamily) && !Installed(style.FontFamily!))
                style.FontFamily = DefaultFallback;
    }

    private static bool Installed(string family)
    {
        try
        {
            using var collection = new InstalledFontCollection();
            return collection.Families.Any(f => string.Equals(f.Name, family, StringComparison.OrdinalIgnoreCase));
        }
        catch
        {
            return true;
        }
    }
}
