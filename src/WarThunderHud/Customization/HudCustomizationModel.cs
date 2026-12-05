// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Text.Json.Serialization;

namespace WtHud.Customization;

/// <summary>0.6 的两大类：数值表示类 / 动画显示类。</summary>
public enum HudModuleCategory
{
    Numeric,
    Animated,
}

/// <summary>
/// 叶子模块的具体类型。前 6 个属于数值表示类，后 4 个属于动画显示类。
/// <para>分类口径按「自定义契约」：数值类只改表达式/文本/格式；动画类改数据源与变换参数，
/// 几何模板仍由渲染器固定。</para>
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum HudModuleKind
{
    // ---- 数值表示类 ----
    PrimaryReadout,     // A1 主读数
    ScaleTape,          // A2 刻度带（速度/高度/航向）
    DataTable,          // A3 数据表
    StatusAlert,        // A4 状态/告警
    NavReadout,         // A5 导航读数
    TextNotice,         // A6 文本提示

    // ---- 动画显示类 ----
    AttitudeReference,  // B1 姿态基准
    SpatialGuidance,    // B2 空间引导
    TrendVector,        // B3 趋势/矢量
    StateAnimation,     // B4 状态动效
}

public static class HudModuleKindExtensions
{
    public static HudModuleCategory CategoryOf(this HudModuleKind kind) =>
        kind is HudModuleKind.PrimaryReadout or HudModuleKind.ScaleTape or HudModuleKind.DataTable
             or HudModuleKind.StatusAlert or HudModuleKind.NavReadout or HudModuleKind.TextNotice
            ? HudModuleCategory.Numeric
            : HudModuleCategory.Animated;
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum HudSlotType { Number, Text, Bool, Color }

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum HudHideMode { SkipDraw, Collapse }

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum HudTextFit { None, Clip, Shrink }

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum HudScaleMode { Uniform, Free }

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum HudAnchor
{
    TopLeft, TopCenter, TopRight,
    MiddleLeft, Center, MiddleRight,
    BottomLeft, BottomCenter, BottomRight,
}

public sealed class HudOffset
{
    [JsonPropertyName("x")] public double X { get; set; }
    [JsonPropertyName("y")] public double Y { get; set; }

    public HudOffset() { }
    public HudOffset(double x, double y) { X = x; Y = y; }
}

/// <summary>模块/区域/槽位的显示条件。全局隐藏状态仍然优先，表达式不能强行显示。</summary>
public sealed class HudVisibilitySpec
{
    [JsonPropertyName("default")] public bool Default { get; set; } = true;
    [JsonPropertyName("expression")] public string? Expression { get; set; }
    [JsonPropertyName("mode")] public HudHideMode Mode { get; set; } = HudHideMode.SkipDraw;
}

/// <summary>可改文本：固定文本 / 表达式 / 内置多语言 key。优先级 Literal &gt; Expression &gt; L10nKey。</summary>
public sealed class HudTextSpec
{
    [JsonPropertyName("literal")] public string? Literal { get; set; }
    [JsonPropertyName("expression")] public string? Expression { get; set; }
    [JsonPropertyName("l10nKey")] public string? L10nKey { get; set; }
    [JsonPropertyName("fit")] public HudTextFit Fit { get; set; } = HudTextFit.None;
}

/// <summary>局部样式覆盖；null = 继承上级。</summary>
public sealed class HudStyleOverride
{
    [JsonPropertyName("fontFamily")] public string? FontFamily { get; set; }
    [JsonPropertyName("fontSize")] public double? FontSize { get; set; }
    [JsonPropertyName("fontWeight")] public string? FontWeight { get; set; }
    [JsonPropertyName("italic")] public bool? Italic { get; set; }
    [JsonPropertyName("color")] public string? Color { get; set; }
    [JsonPropertyName("opacity")] public double? Opacity { get; set; }
}

/// <summary>主题 token：字体、字号、颜色名表。模块只引用 token 或做局部覆盖。</summary>
public sealed class HudThemeTokens
{
    [JsonPropertyName("fontFamily")] public string FontFamily { get; set; } = "Consolas";
    [JsonPropertyName("fontSize")] public double FontSize { get; set; } = 16;
    [JsonPropertyName("fontWeight")] public string FontWeight { get; set; } = "Normal";
    [JsonPropertyName("italic")] public bool Italic { get; set; }
    [JsonPropertyName("colors")] public Dictionary<string, string> Colors { get; set; } = new();
}

public sealed class HudThemeFile
{
    [JsonPropertyName("schemaVersion")] public int SchemaVersion { get; set; } = 1;
    [JsonPropertyName("themes")] public Dictionary<string, HudThemeTokens> Themes { get; set; } = new();
}

public sealed class HudTextFile
{
    [JsonPropertyName("schemaVersion")] public int SchemaVersion { get; set; } = 1;

    /// <summary>全局文本覆盖，key 形如 <c>dataBlock.row0.label</c>。</summary>
    [JsonPropertyName("texts")] public Dictionary<string, string> Texts { get; set; } = new();

    /// <summary>机型配置档文本覆盖：profileId → key → text。</summary>
    [JsonPropertyName("overrides")]
    public Dictionary<string, Dictionary<string, string>> Overrides { get; set; } = new();

    public string? Resolve(string key, string? profileId)
    {
        if (profileId is not null
            && Overrides.TryGetValue(profileId, out var scoped)
            && scoped.TryGetValue(key, out var scopedText))
            return scopedText;
        return Texts.TryGetValue(key, out var text) ? text : null;
    }
}

public sealed class HudRegionDef
{
    [JsonPropertyName("anchor")] public HudAnchor Anchor { get; set; } = HudAnchor.Center;
    [JsonPropertyName("offset")] public HudOffset Offset { get; set; } = new();
    [JsonPropertyName("scale")] public double Scale { get; set; } = 1.0;
    [JsonPropertyName("scaleMode")] public HudScaleMode ScaleMode { get; set; } = HudScaleMode.Uniform;
    [JsonPropertyName("visibility")] public HudVisibilitySpec? Visibility { get; set; }
    [JsonPropertyName("style")] public HudStyleOverride? Style { get; set; }
}

public sealed class HudGroupDef
{
    [JsonPropertyName("anchor")] public HudAnchor Anchor { get; set; } = HudAnchor.Center;
    [JsonPropertyName("offset")] public HudOffset Offset { get; set; } = new();
    [JsonPropertyName("scale")] public double Scale { get; set; } = 1.0;
    [JsonPropertyName("scaleMode")] public HudScaleMode ScaleMode { get; set; } = HudScaleMode.Uniform;
    [JsonPropertyName("visibility")] public HudVisibilitySpec? Visibility { get; set; }
    [JsonPropertyName("style")] public HudStyleOverride? Style { get; set; }

    /// <summary>left / center / right；空字典 = 该大模块还没有区域。</summary>
    [JsonPropertyName("regions")] public Dictionary<string, HudRegionDef> Regions { get; set; } = new();
}

public sealed class HudSlotDef
{
    [JsonPropertyName("type")] public HudSlotType Type { get; set; } = HudSlotType.Number;
    [JsonPropertyName("expression")] public string? Expression { get; set; }
    [JsonPropertyName("text")] public HudTextSpec? Text { get; set; }
    [JsonPropertyName("visibility")] public HudVisibilitySpec? Visibility { get; set; }
    [JsonPropertyName("style")] public HudStyleOverride? Style { get; set; }
}

/// <summary>模块里的子元素（例如速度带里的加速度、高度带里的爬升率）。</summary>
public sealed class HudElementDef
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("offset")] public HudOffset Offset { get; set; } = new();
    [JsonPropertyName("scale")] public double Scale { get; set; } = 1.0;
    [JsonPropertyName("visibility")] public HudVisibilitySpec? Visibility { get; set; }
    [JsonPropertyName("text")] public HudTextSpec? Text { get; set; }
    [JsonPropertyName("style")] public HudStyleOverride? Style { get; set; }
    [JsonPropertyName("slots")] public Dictionary<string, HudSlotDef> Slots { get; set; } = new();
}

public sealed class HudModuleDef
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("kind")] public HudModuleKind Kind { get; set; } = HudModuleKind.PrimaryReadout;
    /// <summary>区域路径，例如 <c>middle.left</c>。</summary>
    [JsonPropertyName("group")] public string Group { get; set; } = "";
    [JsonPropertyName("offset")] public HudOffset Offset { get; set; } = new();
    [JsonPropertyName("scale")] public double Scale { get; set; } = 1.0;
    [JsonPropertyName("visibility")] public HudVisibilitySpec? Visibility { get; set; }
    [JsonPropertyName("style")] public HudStyleOverride? Style { get; set; }
    [JsonPropertyName("slots")] public Dictionary<string, HudSlotDef> Slots { get; set; } = new();
    [JsonPropertyName("elements")] public Dictionary<string, HudElementDef> Elements { get; set; } = new();

    [JsonIgnore] public HudModuleCategory Category => Kind.CategoryOf();
}

/// <summary>机型配置档对某个大模块的局部覆盖。</summary>
public sealed class HudGroupOverride
{
    [JsonPropertyName("anchor")] public HudAnchor? Anchor { get; set; }
    [JsonPropertyName("offset")] public HudOffset? Offset { get; set; }
    [JsonPropertyName("scale")] public double? Scale { get; set; }
    [JsonPropertyName("visibility")] public HudVisibilitySpec? Visibility { get; set; }
    [JsonPropertyName("style")] public HudStyleOverride? Style { get; set; }
    [JsonPropertyName("regions")]
    public Dictionary<string, HudRegionDef>? Regions { get; set; }
}

/// <summary>机型配置档对某个叶子模块的局部覆盖。</summary>
public sealed class HudModuleOverride
{
    [JsonPropertyName("group")] public string? Group { get; set; }
    [JsonPropertyName("offset")] public HudOffset? Offset { get; set; }
    [JsonPropertyName("scale")] public double? Scale { get; set; }
    [JsonPropertyName("visibility")] public HudVisibilitySpec? Visibility { get; set; }
    [JsonPropertyName("style")] public HudStyleOverride? Style { get; set; }
    [JsonPropertyName("slots")] public Dictionary<string, HudSlotDef>? Slots { get; set; }
}

public sealed class HudProfileDef
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    /// <summary>机型匹配：精确机型、<c>f_16c*</c> 前缀通配、<c>*</c> 默认。</summary>
    [JsonPropertyName("match")] public List<string> Match { get; set; } = new();
    /// <summary>该机型使用的主题 id（hud-theme.json 的 key）；空 = default。</summary>
    [JsonPropertyName("theme")] public string? Theme { get; set; }
    [JsonPropertyName("groups")] public Dictionary<string, HudGroupOverride> Groups { get; set; } = new();
    [JsonPropertyName("modules")] public Dictionary<string, HudModuleOverride> Modules { get; set; } = new();
}

public sealed class HudLayoutFile
{
    [JsonPropertyName("schemaVersion")] public int SchemaVersion { get; set; } = 1;
    [JsonPropertyName("groups")] public Dictionary<string, HudGroupDef> Groups { get; set; } = new();
    [JsonPropertyName("modules")] public Dictionary<string, HudModuleDef> Modules { get; set; } = new();
    [JsonPropertyName("profiles")] public List<HudProfileDef> Profiles { get; set; } = new();
}
