// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Text.Json;
using WtHud.Hud;

namespace WtHud.Customization;

/// <summary>0.6 自定义配置集合：三个文件独立加载，互不影响。</summary>
public sealed class HudCustomizationSet
{
    public required HudLayoutFile Layout { get; set; }
    public required HudTextFile Text { get; set; }
    public required HudThemeFile Theme { get; set; }
    public HudColorFile Color { get; set; } = new();
    public required string BaseDirectory { get; init; }
    /// <summary>True when the editor loaded a 1.0 layout/modules/color project; saves go to the three new files.</summary>
    public bool ProjectMode { get; set; }
    public string? ProjectDirectory { get; set; }
    /// <summary>1.0 project global HUD scale; 1.0 = design composition.</summary>
    public double UiScale { get; set; } = 1.0;
    /// <summary>Layout name/description carried by the editor model (project mode writes them to hud-layout).</summary>
    public string LayoutName { get; set; } = "";
    public string LayoutDescription { get; set; } = "";
    public List<string> Warnings { get; } = new();

    /// <summary>按当前机型匹配到的配置档 id；没有 profiles 时为 null。</summary>
    public string? ActiveProfileId { get; set; }

    /// <summary>已应用当前机型配置档的布局（渲染层读这一份，不直接改原始 Layout）。</summary>
    public HudLayoutFile EffectiveLayout { get; set; } = null!;

    /// <summary>当前机型配置档指定的主题 id；null/空 = default。</summary>
    public string? ActiveThemeId { get; set; }

    public string LayoutPath => Path.Combine(BaseDirectory, HudCustomizationLoader.LayoutFileName);
    public string TextPath => Path.Combine(BaseDirectory, HudCustomizationLoader.TextFileName);
    public string ThemePath => Path.Combine(BaseDirectory, HudCustomizationLoader.ThemeFileName);
    public string ColorPath => Path.Combine(BaseDirectory, HudCustomizationLoader.ColorFileName);

    /// <summary>复制原始布局并叠加机型配置档，返回可安全修改/渲染的副本。</summary>
    public HudLayoutFile BuildEffectiveLayout(string? vehicleType)
    {
        var json = JsonSerializer.Serialize(Layout, HudCustomizationLoader.JsonOptions);
        var clone = JsonSerializer.Deserialize<HudLayoutFile>(json, HudCustomizationLoader.JsonOptions)
                    ?? new HudLayoutFile();
        var profile = HudProfileMatcher.Select(clone.Profiles, vehicleType);
        HudProfileMatcher.Apply(clone, profile);
        ActiveProfileId = profile?.Id;
        ActiveThemeId = profile?.Theme;
        return clone;
    }

    public HudProfileDef? SelectProfile(string? vehicleType) =>
        HudProfileMatcher.Select(Layout.Profiles, vehicleType);

    public string? ResolveText(string key) => Text.Resolve(key, ActiveProfileId);

    /// <summary>保存三个独立 JSON；返回 null = 成功，否则是中文错误。</summary>
    public string? SaveAll()
    {
        if (ProjectMode) return WtHud.Engine.HudProjectBridge.SaveFromSet(this);
        var error = SaveLayout();
        if (error is not null) return error;
        error = SaveColor();
        if (error is not null) return error;
        return SaveText();
    }

    public string? SaveLayout()
    {
        try
        {
            if (ProjectMode)
            {
                var dir = string.IsNullOrWhiteSpace(ProjectDirectory) ? BaseDirectory : ProjectDirectory!;
                var project = WtHud.Engine.HudProjectBridge.ProjectFromSet(this);
                WtHud.Engine.HudProjectStore.SaveLayoutFile(
                    Path.Combine(dir, WtHud.Engine.HudProjectFiles.LayoutFileName), project.Layout);
                return null;
            }
            var errors = HudLayoutValidator.Validate(Layout);
            if (errors.Count > 0) return "配置校验失败：\n" + string.Join("\n", errors);
            var clone = JsonSerializer.Deserialize<HudLayoutFile>(
                JsonSerializer.Serialize(Layout, HudCustomizationLoader.JsonOptions),
                HudCustomizationLoader.JsonOptions) ?? new HudLayoutFile();
            HudColorOverrides.Clear(clone);
            WriteAtomic(LayoutPath, JsonSerializer.Serialize(clone, HudCustomizationLoader.JsonOptions));
            HudExpression.ClearCache();
            return null;
        }
        catch (Exception ex)
        {
            return "保存布局失败：" + ex.Message;
        }
    }

    public string? SaveColor()
    {
        try
        {
            if (ProjectMode)
            {
                var dir = string.IsNullOrWhiteSpace(ProjectDirectory) ? BaseDirectory : ProjectDirectory!;
                var project = WtHud.Engine.HudProjectBridge.ProjectFromSet(this);
                WtHud.Engine.HudProjectStore.SaveColorFile(
                    Path.Combine(dir, WtHud.Engine.HudProjectFiles.ColorFileName), project.Color);
                return null;
            }
            Color.Themes = Theme.Themes;
            Color.Overrides = HudColorOverrides.Extract(Layout);
            WriteAtomic(ColorPath, JsonSerializer.Serialize(Color, HudCustomizationLoader.JsonOptions));
            return null;
        }
        catch (Exception ex)
        {
            return "保存颜色失败：" + ex.Message;
        }
    }

    public string? SaveText()
    {
        try
        {
            if (ProjectMode)
            {
                var dir = string.IsNullOrWhiteSpace(ProjectDirectory) ? BaseDirectory : ProjectDirectory!;
                var project = WtHud.Engine.HudProjectBridge.ProjectFromSet(this);
                WtHud.Engine.HudProjectStore.SaveModulesFile(
                    Path.Combine(dir, WtHud.Engine.HudProjectFiles.ModulesFileName), project.Modules);
                return null;
            }
            WriteAtomic(TextPath, JsonSerializer.Serialize(Text, HudCustomizationLoader.JsonOptions));
            return null;
        }
        catch (Exception ex)
        {
            return "保存文本失败：" + ex.Message;
        }
    }

    private static void WriteAtomic(string path, string json)
    {
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, json);
        File.Move(tmp, path, overwrite: true);
    }

    public HudThemeTokens ResolveTheme(string? id = null)
    {
        id ??= ActiveThemeId;
        if (!string.IsNullOrWhiteSpace(id) && Theme.Themes.TryGetValue(id!, out var named)) return named;
        if (Theme.Themes.TryGetValue("default", out var fallback)) return fallback;
        return HudDefaults.CreateTheme().Themes["default"];
    }
}

/// <summary>机型配置档匹配：精确 &gt; 前缀/后缀通配 &gt; 默认 <c>*</c>。</summary>
public static class HudProfileMatcher
{
    public static HudProfileDef? Select(IEnumerable<HudProfileDef> profiles, string? vehicleType)
    {
        var vehicle = (vehicleType ?? "").Trim();
        HudProfileDef? best = null;
        var bestScore = -1;
        foreach (var profile in profiles)
        {
            var score = Score(profile.Match, vehicle);
            if (score > bestScore)
            {
                best = profile;
                bestScore = score;
            }
        }
        return best;
    }

    /// <summary>0 = 不匹配；1 = <c>*</c> 默认；越高越具体。</summary>
    public static int Score(IReadOnlyList<string> patterns, string vehicle)
    {
        var best = -1;
        foreach (var raw in patterns)
        {
            var pattern = (raw ?? "").Trim();
            if (pattern.Length == 0) continue;
            if (pattern == "*")
            {
                best = Math.Max(best, 1);
                continue;
            }
            if (vehicle.Length == 0) continue;
            if (pattern.EndsWith('*') && pattern.Length > 1)
            {
                var prefix = pattern[..^1];
                if (vehicle.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    best = Math.Max(best, 100 + prefix.Length);
                continue;
            }
            if (pattern.StartsWith('*') && pattern.Length > 1)
            {
                var suffix = pattern[1..];
                if (vehicle.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    best = Math.Max(best, 80 + suffix.Length);
                continue;
            }
            if (vehicle.Equals(pattern, StringComparison.OrdinalIgnoreCase))
                best = Math.Max(best, 1000 + pattern.Length);
        }
        return best;
    }

    /// <summary>把配置档覆盖应用到布局（原地修改；调用方需要保留默认布局时先复制）。</summary>
    public static void Apply(HudLayoutFile layout, HudProfileDef? profile)
    {
        if (profile is null) return;
        foreach (var (id, over) in profile.Groups)
        {
            if (!layout.Groups.TryGetValue(id, out var group)) continue;
            if (over.Anchor is { } anchor) group.Anchor = anchor;
            if (over.Offset is { } offset) group.Offset = new HudOffset(offset.X, offset.Y);
            if (over.Scale is { } scale) group.Scale = scale;
            if (over.Visibility is { } visibility) group.Visibility = visibility;
            if (over.Style is { } style) group.Style = style;
            if (over.Regions is { } regions)
                foreach (var (name, region) in regions) group.Regions[name] = region;
        }
        foreach (var (id, over) in profile.Modules)
        {
            if (!layout.Modules.TryGetValue(id, out var module)) continue;
            if (over.Group is { } group) module.Group = group;
            if (over.Offset is { } offset) module.Offset = new HudOffset(offset.X, offset.Y);
            if (over.Scale is { } scale) module.Scale = scale;
            if (over.Visibility is { } visibility) module.Visibility = visibility;
            if (over.Style is { } style) module.Style = style;
            if (over.Slots is { } slots)
                foreach (var (key, slot) in slots) module.Slots[key] = slot;
        }
    }
}

/// <summary>
/// 三个独立 JSON 的加载器：
/// <list type="bullet">
/// <item><c>hud-layout.json</c> 模块结构/表达式/显隐/样式绑定</item>
/// <item><c>hud-text.json</c> 标签/单位/告警文案</item>
/// <item><c>hud-theme.json</c> 字体/字号/颜色 token</item>
/// </list>
/// 单文件损坏只回退该文件，不拖垮 hud-config.json。
/// </summary>
public static class HudCustomizationLoader
{
    public const string LayoutFileName = "hud-layout.json";
    public const string TextFileName = "hud-text.json";
    public const string ThemeFileName = "hud-theme.json";
    public const string ColorFileName = "hud-color.json";

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
    };

    public static HudCustomizationSet Load(string baseDirectory, HudConfig? cfg = null,
                                           string? vehicleType = null, bool createIfMissing = true)
    {
        var dir = string.IsNullOrWhiteSpace(baseDirectory) ? AppContext.BaseDirectory : baseDirectory;
        HudExpression.ClearCache();
        var warnings = new List<string>();

        var layoutFallback = HudDefaults.CreateLayout(cfg);
        var textFallback = HudDefaults.CreateText();
        var themeFallback = HudDefaults.CreateTheme();

        var layout = ReadFile(Path.Combine(dir, LayoutFileName), layoutFallback, warnings, createIfMissing);
        var text = ReadFile(Path.Combine(dir, TextFileName), textFallback, warnings, createIfMissing);
        var theme = ReadFile(Path.Combine(dir, ThemeFileName), themeFallback, warnings, createIfMissing);
        var colorPath = Path.Combine(dir, ColorFileName);
        HudColorFile color;
        if (File.Exists(colorPath))
        {
            color = ReadFile(colorPath, new HudColorFile { Themes = themeFallback.Themes }, warnings, createIfMissing);
        }
        else
        {
            // 旧版没有 hud-color.json：用 hud-theme.json 作为颜色，并把布局里的 Style 迁出来。
            color = new HudColorFile { Themes = theme.Themes };
            var migrated = HudColorOverrides.Extract(layout);
            foreach (var (path, style) in migrated) color.Overrides[path] = style;
            if (migrated.Count > 0) warnings.Add("已把 hud-layout.json 中的颜色/外观迁移到 hud-color.json 内存模型");
        }
        HudColorOverrides.Apply(layout, color);
        theme = new HudThemeFile { SchemaVersion = color.SchemaVersion, Themes = color.Themes };

        NormalizeLayout(layout, warnings);
        try { HudPresetStore.EnsureStock(dir); }
        catch (Exception ex) { warnings.Add("默认预设创建失败: " + ex.Message); }

        var set = new HudCustomizationSet
        {
            Layout = layout,
            Text = text,
            Theme = theme,
            Color = color,
            BaseDirectory = dir,
        };
        set.EffectiveLayout = set.BuildEffectiveLayout(vehicleType);
        set.Warnings.AddRange(warnings);
        return set;
    }

    private static T ReadFile<T>(string path, T fallback, List<string> warnings, bool createIfMissing)
        where T : class
    {
        if (!File.Exists(path))
        {
            if (createIfMissing)
            {
                try
                {
                    File.WriteAllText(path, JsonSerializer.Serialize(fallback, JsonOptions));
                }
                catch (Exception ex)
                {
                    warnings.Add($"{Path.GetFileName(path)} 创建失败: {ex.Message}");
                }
            }
            return fallback;
        }

        try
        {
            var json = File.ReadAllText(path);
            var parsed = JsonSerializer.Deserialize<T>(json, JsonOptions);
            if (parsed is null)
            {
                warnings.Add($"{Path.GetFileName(path)} 解析为空，使用默认值");
                return fallback;
            }
            return parsed;
        }
        catch (Exception ex)
        {
            try { File.Copy(path, path + ".bad", overwrite: true); } catch { }
            warnings.Add($"{Path.GetFileName(path)} 加载失败，已保留 .bad 并使用默认值: {ex.Message}");
            return fallback;
        }
    }

    public static void NormalizeLayout(HudLayoutFile layout, List<string>? warnings)
    {
        if (layout.SchemaVersion > 2)
            warnings?.Add($"hud-layout.json schemaVersion={layout.SchemaVersion}，当前程序只认识 2");
        if (layout.SchemaVersion <= 0) layout.SchemaVersion = 1;
        layout.Groups ??= new Dictionary<string, HudGroupDef>();
        layout.Modules ??= new Dictionary<string, HudModuleDef>();
        layout.Profiles ??= new List<HudProfileDef>();
        if (layout.SchemaVersion < 2)
        {
            // v1 时代模块是固定集合；缺少的内置模块按默认结构补齐。
            // v2 起“移除模块”是用户意图，不再自动补回。
            foreach (var definition in HudAnimationModuleRegistry.All)
            {
                if (layout.Modules.ContainsKey(definition.Id)) continue;
                var module = HudDefaults.CreateModule(definition.Id);
                if (module is not null) layout.Modules[definition.Id] = module;
            }
            layout.SchemaVersion = 2;
        }

        foreach (var (id, module) in layout.Modules)
        {
            if (string.IsNullOrWhiteSpace(module.Id)) module.Id = id;
            if (string.IsNullOrWhiteSpace(module.Group))
            {
                warnings?.Add($"模块 {id} 没有 group，已忽略");
                continue;
            }
            var parts = module.Group.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length != 2 || !layout.Groups.ContainsKey(parts[0])
                || !layout.Groups[parts[0]].Regions.ContainsKey(parts[1]))
                warnings?.Add($"模块 {id} 的 group={module.Group} 不存在（应为 top/middle/bottom 的 left/center/right）");
        }
    }
}
