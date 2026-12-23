// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Engine;

namespace WtHud.UI.Mfd;

/// <summary>Identifies the loaded 1.0 HUD view (layout) for view-specific MFD rows.</summary>
public static class MfdViewContext
{
    public const string Classic = "classic";
    public const string Target = "target";
    public const string Ffr = "ffr-31mr";
    /// <summary>Old saved projects/MFD documents used this view id before the FFR-31MR/D rename.
    /// Kept as an alias so existing data and older MFD exports keep working.</summary>
    public const string FfrLegacy = "ffr-41mr";

    public static string Normalize(string? viewId)
    {
        var v = (viewId ?? "").Trim().ToLowerInvariant();
        return v == FfrLegacy ? Ffr : v;
    }

    public static string Resolve(string dataDir)
    {
        try
        {
            var warnings = new List<string>();
            HudProjectLayoutFile? layout = null;
            var layoutPath = Path.Combine(dataDir, HudProjectFiles.LayoutFileName);
            if (File.Exists(layoutPath))
            {
                layout = HudProjectStore.LoadLayoutFile(layoutPath, warnings);
                if (!string.IsNullOrWhiteSpace(layout?.ViewId)) return Normalize(layout!.ViewId);
            }
            var modulesPath = Path.Combine(dataDir, HudProjectFiles.ModulesFileName);
            if (File.Exists(modulesPath))
            {
                var modules = HudProjectStore.LoadModulesFile(modulesPath, warnings);
                if (modules is not null)
                {
                    if (modules.Modules.Keys.Any(k => k.StartsWith("sci.", StringComparison.OrdinalIgnoreCase))) return Ffr;
                    if (modules.Modules.Keys.Any(k => k.StartsWith("target.", StringComparison.OrdinalIgnoreCase))) return Target;
                    return Classic;
                }
            }
            if (!string.IsNullOrWhiteSpace(layout?.Name))
            {
                if (layout!.Name.Contains("FFR", StringComparison.OrdinalIgnoreCase)) return Ffr;
                if (layout.Name.Contains("布局2") || layout.Name.Contains("目标", StringComparison.Ordinal)) return Target;
                if (layout.Name.Contains("布局1") || layout.Name.Contains("经典", StringComparison.Ordinal)) return Classic;
            }
        }
        catch { }
        return "";
    }

    public static string Label(string viewId) => viewId switch
    {
        Classic => "布局1 · 经典",
        Target => "布局2 · 目标",
        Ffr or FfrLegacy => "FFR-31MR/D",
        _ => "当前布局",
    };
}
