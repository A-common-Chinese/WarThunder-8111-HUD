// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using WtHud.Customization;

namespace WtHud.Engine;

/// <summary>
/// New 1.0 project format: three separable parts.
///   hud-layout.json   placements only (references modules by id)
///   hud-modules.json  engine-native module definitions (feature or units)
///   hud-color.json    themes / style overrides / text overrides
/// A layout entry whose module definition is missing is a warning, never an error: the entry is
/// ignored on load and the rest of the layout still works.
/// </summary>
public static class HudProjectFiles
{
    public const string LayoutFileName = "hud-layout.hudlayout";
    public const string ModulesFileName = "hud-modules.hudmodules";
    public const string ColorFileName = "hud-color.hudcolor";
    public const string PackageExtension = ".wthudpkg";
    public const string LegacyLayoutFileName = "hud-layout.json";
    public const string LegacyModulesFileName = "hud-modules.json";
    public const string LegacyColorFileName = "hud-color.json";
    public const string LayoutKind = "wthud-layout";
    public const string ModulesKind = "wthud-modules";
    public const string ColorKind = "wthud-color";
    public const string LegacyBackupDirectory = "legacy-v1";
    public const string ShellKey = "wthud";
    public const string ShellFormatLayout = "layout";
    public const string ShellFormatModules = "modules";
    public const string ShellFormatColor = "color";
    public const string ShellFormatPackage = "package";

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };
}

public sealed class HudProjectLayoutFile
{
    [JsonPropertyName("schemaVersion")] public int SchemaVersion { get; set; } = 2;
    [JsonPropertyName("kind")] public string Kind { get; set; } = HudProjectFiles.LayoutKind;
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("description")] public string Description { get; set; } = "";
    /// <summary>Global HUD scale (1.0 = design composition; the target layout ships 0.65 for live readability).</summary>
    [JsonPropertyName("uiScale")] public double UiScale { get; set; } = 1.0;
    /// <summary>1.0 view identity used by MFD view-specific rows (classic / target / ffr-31mr).</summary>
    [JsonPropertyName("viewId")] public string? ViewId { get; set; }
    [JsonPropertyName("groups")] public Dictionary<string, HudGroupDef> Groups { get; set; } = new();
    [JsonPropertyName("profiles")] public List<HudProfileDef> Profiles { get; set; } = new();
    [JsonPropertyName("placements")] public List<HudPlacementDef> Placements { get; set; } = new();
    /// <summary>Optional control-bus config (scope, bindings, parent hierarchy); exported with the layout.</summary>
    [JsonPropertyName("bus")] public WtHud.Bus.HudLayoutBusConfig? Bus { get; set; }
    /// <summary>Formation mode presentation profile: which normal modules stay in FormationOnly and layout cues.</summary>
    [JsonPropertyName("formation")] public HudFormationConfig? Formation { get; set; }
    /// <summary>Per-layout AHRS source label placement (offset in degrees from screen centre; optional).</summary>
    [JsonPropertyName("sourceLabel")] public HudSourceLabelConfig? SourceLabel { get; set; }
}

public sealed class HudSourceLabelConfig
{
    /// <summary>Horizontal offset from screen centre in degrees (negative = left).</summary>
    [JsonPropertyName("offsetX")] public double OffsetX { get; set; } = 9.0;
    /// <summary>Vertical offset from screen centre in degrees, before yoff (positive = down).</summary>
    [JsonPropertyName("offsetY")] public double OffsetY { get; set; } = 7.8;
}

public sealed class HudFormationConfig
{
    [JsonPropertyName("core")] public HudFormationCoreConfig Core { get; set; } = new();
    [JsonPropertyName("only")] public HudFormationOnlyConfig Only { get; set; } = new();
    [JsonPropertyName("cues")] public HudFormationCuesConfig Cues { get; set; } = new();
}

public sealed class HudFormationCoreConfig
{
    [JsonPropertyName("enabled")] public bool Enabled { get; set; } = true;
}

public sealed class HudFormationOnlyConfig
{
    /// <summary>Module ids kept visible in "只显示编队" (formation + these modules). Empty = legacy fallback.</summary>
    [JsonPropertyName("keep")] public List<string> Keep { get; set; } = new();
}

public sealed class HudFormationCuesConfig
{
    [JsonPropertyName("headingTarget")] public bool HeadingTarget { get; set; } = true;
}

public sealed class HudPlacementDef
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    /// <summary>Reference to a module in hud-modules.json. Missing module => warning + skip.</summary>
    [JsonPropertyName("module")] public string Module { get; set; } = "";
    [JsonPropertyName("group")] public string Group { get; set; } = "";
    [JsonPropertyName("space")] public string Space { get; set; } = "screen";
    [JsonPropertyName("anchor")] public HudAnchor Anchor { get; set; } = HudAnchor.Center;
    [JsonPropertyName("widthDeg")] public double WidthDeg { get; set; }
    [JsonPropertyName("heightDeg")] public double HeightDeg { get; set; }
    [JsonPropertyName("offset")] public HudOffset Offset { get; set; } = new();
    [JsonPropertyName("scale")] public double Scale { get; set; } = 1.0;
    [JsonPropertyName("order")] public int Order { get; set; }
    [JsonPropertyName("enabled")] public bool Enabled { get; set; } = true;
    /// <summary>Optional aiming/zoom layout override (extra offset/scale, hide when aiming).</summary>
    [JsonPropertyName("aim")] public HudAimOverride? Aim { get; set; }
}

public sealed class HudModulesFile
{
    public const int CurrentSchemaVersion = 2;
    [JsonPropertyName("schemaVersion")] public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    [JsonPropertyName("kind")] public string Kind { get; set; } = HudProjectFiles.ModulesKind;
    [JsonPropertyName("modules")] public Dictionary<string, HudModuleDefinition> Modules { get; set; } = new();
    /// <summary>Text overrides live with the module definitions (not in the color part).</summary>
    [JsonPropertyName("texts")] public Dictionary<string, string> Texts { get; set; } = new();
    [JsonPropertyName("textOverrides")]
    public Dictionary<string, Dictionary<string, string>> TextOverrides { get; set; } = new();
}

/// <summary>Single-file project package: layout + modules (incl. texts) + color.</summary>
public sealed class HudProjectPackage
{
    [JsonPropertyName("schemaVersion")] public int SchemaVersion { get; set; } = 1;
    [JsonPropertyName("kind")] public string Kind { get; set; } = "wthud-package";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("description")] public string Description { get; set; } = "";
    [JsonPropertyName("layout")] public HudProjectLayoutFile Layout { get; set; } = new();
    [JsonPropertyName("modules")] public HudModulesFile Modules { get; set; } = new();
    [JsonPropertyName("color")] public HudColorProject Color { get; set; } = new();
    /// <summary>Engine extras carried by a full project package: MFD pages/catalog, variables, units,
    /// features and custom feature documents, keyed by relative file name (raw JSON text).</summary>
    [JsonPropertyName("extras")] public Dictionary<string, string> Extras { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public static class HudModuleKinds
{
    public const string Feature = "feature";
    public const string Units = "units";
}

/// <summary>Engine-native module definition. No legacy slot/element body lives here.</summary>
public sealed class HudModuleDefinition
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("description")] public string Description { get; set; } = "";
    /// <summary>"feature" (built-in engine feature + parameters) or "units" (engine HudUnits).</summary>
    [JsonPropertyName("kind")] public string Kind { get; set; } = HudModuleKinds.Units;
    /// <summary>Engine feature id for kind=feature (heading/pitchLadder/bankScale/fpm/...).</summary>
    [JsonPropertyName("feature")] public string Feature { get; set; } = "";
    [JsonPropertyName("parameters")] public Dictionary<string, double> Parameters { get; set; } = new();
    [JsonPropertyName("visibility")] public HudVisibilitySpec? Visibility { get; set; }
    [JsonPropertyName("style")] public HudStyleOverride? Style { get; set; }
    [JsonPropertyName("animation")] public HudAnimationSpec? Animation { get; set; }
    [JsonPropertyName("units")] public List<HudUnitRecord> Units { get; set; } = new();
}

public sealed class HudColorProject
{
    [JsonPropertyName("schemaVersion")] public int SchemaVersion { get; set; } = 2;
    [JsonPropertyName("kind")] public string Kind { get; set; } = HudProjectFiles.ColorKind;
    [JsonPropertyName("themes")] public Dictionary<string, HudThemeTokens> Themes { get; set; } = new();
    [JsonPropertyName("overrides")] public Dictionary<string, HudStyleOverride> Overrides { get; set; } = new();
}

public sealed class HudProject
{
    public HudProjectLayoutFile Layout { get; init; } = new();
    public HudModulesFile Modules { get; init; } = new();
    public HudColorProject Color { get; init; } = new();
    public List<string> Warnings { get; init; } = new();
    public List<string> MissingModules { get; init; } = new();
    public bool ConvertedFromLegacy { get; init; }
    public string Directory { get; init; } = "";
    /// <summary>Project identity for portable packages/projects (not part of the three layout files).</summary>
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    /// <summary>Engine extras carried by a portable package/export (relative name -> raw JSON text).</summary>
    public Dictionary<string, string> ExtraFiles { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public HudThemeTokens ResolveTheme(string? themeId = null)
    {
        if (!string.IsNullOrWhiteSpace(themeId) && Color.Themes.TryGetValue(themeId!, out var t)) return t;
        if (Color.Themes.TryGetValue("default", out var d)) return d;
        return Color.Themes.Values.FirstOrDefault() ?? new HudThemeTokens();
    }

    public IReadOnlyList<HudPlacementDef> ResolvePlacements()
    {
        var result = new List<HudPlacementDef>();
        foreach (var placement in Layout.Placements)
        {
            if (string.IsNullOrWhiteSpace(placement.Module)) continue;
            if (!Modules.Modules.ContainsKey(placement.Module)) continue;
            result.Add(placement);
        }
        return result;
    }
}
