// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.ComponentModel;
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
    Custom,             // 自定义动画模块（0.6.x 预留）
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

[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class HudOffset
{
    [DisplayName("左右偏移（度）")]
    [Description("负数往左，正数往右；0 = 原位置")]
    [JsonPropertyName("x")] public double X { get; set; }
    [DisplayName("上下偏移（度）")]
    [Description("负数往上，正数往下；0 = 原位置")]
    [JsonPropertyName("y")] public double Y { get; set; }

    public HudOffset() { }
    public HudOffset(double x, double y) { X = x; Y = y; }
    public override string ToString() => $"左右 {X:0.##}°，上下 {Y:0.##}°";
}

/// <summary>模块/区域/槽位的显示条件。全局隐藏状态仍然优先，表达式不能强行显示。</summary>
[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class HudVisibilitySpec
{
    [DisplayName("默认显示")]
    [Description("没有填公式时，是否默认显示")]
    [JsonPropertyName("default")] public bool Default { get; set; } = true;
    [DisplayName("公式（表达式）")]
    [Description("类似 Excel，例如 ny、round(ny,1)、ny > 6 ? \"HIGH\" : \"OK\"；留空 = 默认")]
    [JsonPropertyName("expression")] public string? Expression { get; set; }
    [DisplayName("隐藏方式")]
    [Description("SkipDraw = 保留位置；Collapse = 后面的内容上移")]
    [JsonPropertyName("mode")] public HudHideMode Mode { get; set; } = HudHideMode.SkipDraw;

    public override string ToString() =>
        string.IsNullOrWhiteSpace(Expression) ? (Default ? "默认显示" : "默认隐藏") : Expression!;
}

/// <summary>可改文本：固定文本 / 表达式 / 内置多语言 key。优先级 Literal &gt; Expression &gt; L10nKey。</summary>
[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class HudTextSpec
{
    [DisplayName("固定文字")]
    [Description("直接显示这段文字，例如 重量")]
    [JsonPropertyName("literal")] public string? Literal { get; set; }
    [DisplayName("公式（表达式）")]
    [Description("类似 Excel，例如 ny、round(ny,1)、ny > 6 ? \"HIGH\" : \"OK\"；留空 = 默认")]
    [JsonPropertyName("expression")] public string? Expression { get; set; }
    [DisplayName("内置文案 key")]
    [Description("使用程序自带的翻译文本，通常留空")]
    [JsonPropertyName("l10nKey")] public string? L10nKey { get; set; }
    [DisplayName("文字过长处理")]
    [Description("None = 不处理；Clip = 裁掉；Shrink = 缩小")]
    [JsonPropertyName("fit")] public HudTextFit Fit { get; set; } = HudTextFit.None;

    public override string ToString() =>
        Literal ?? (string.IsNullOrWhiteSpace(Expression) ? (L10nKey ?? "默认") : Expression!);
}

/// <summary>局部样式覆盖；null = 继承上级。</summary>
[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class HudStyleOverride
{
    [DisplayName("字体")]
    [Description("例如 Consolas / Microsoft YaHei UI")]
    [JsonPropertyName("fontFamily")] public string? FontFamily { get; set; }
    [DisplayName("字号")]
    [Description("留空 = 继承主题；16 = 标准大小")]
    [JsonPropertyName("fontSize")] public double? FontSize { get; set; }
    [DisplayName("字重")]
    [Description("Normal / Bold / Light 等")]
    [JsonPropertyName("fontWeight")] public string? FontWeight { get; set; }
    [DisplayName("斜体")]
    [JsonPropertyName("italic")] public bool? Italic { get; set; }
    [DisplayName("颜色")]
    [Description("主题色名（ink/accent/danger）或 #RRGGBB")]
    [JsonPropertyName("color")] public string? Color { get; set; }
    [DisplayName("透明度")]
    [Description("0 = 全透明，1 = 不透明")]
    [JsonPropertyName("opacity")] public double? Opacity { get; set; }

    public override string ToString()
    {
        var parts = new List<string>();
        if (FontFamily is not null) parts.Add(FontFamily);
        if (FontSize is not null) parts.Add(FontSize.Value.ToString("0.#") + "px");
        if (Color is not null) parts.Add(Color);
        return parts.Count == 0 ? "默认外观" : string.Join(" · ", parts);
    }
}

/// <summary>主题 token：字体、字号、颜色名表。模块只引用 token 或做局部覆盖。</summary>
[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class HudThemeTokens
{
    [JsonPropertyName("fontFamily")] public string FontFamily { get; set; } = "Consolas";
    [JsonPropertyName("fontSize")] public double FontSize { get; set; } = 16;
    [JsonPropertyName("fontWeight")] public string FontWeight { get; set; } = "Normal";
    [JsonPropertyName("italic")] public bool Italic { get; set; }
        [Browsable(false)]
[JsonPropertyName("colors")] public Dictionary<string, string> Colors { get; set; } = new();

    public override string ToString() => $"{FontFamily} {FontSize:0.#}px · {Colors.Count} 色";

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

/// <summary>瞄准模式下的布局覆盖。为 null 表示该节点在瞄准模式下不额外移动。</summary>
[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class HudAimOverride
{
    [DisplayName("瞄准偏移")]
    [Description("瞄准模式下相对普通布局的额外偏移，单位是度")]
    [JsonPropertyName("offset")] public HudOffset? Offset { get; set; }

    [DisplayName("瞄准缩放")]
    [Description("瞄准模式下的额外缩放；null = 不缩放")]
    [JsonPropertyName("scale")] public double? Scale { get; set; }

    [DisplayName("瞄准时显示")]
    [Description("null = 继承；false = 瞄准时隐藏；true = 瞄准时显示")]
    [JsonPropertyName("visible")] public bool? Visible { get; set; }

    public override string ToString() => Offset is null && Scale is null && Visible is null
        ? "(无覆盖)" : $"{Offset} · {Scale:0.##} · {Visible}";
}

[TypeConverter(typeof(ExpandableObjectConverter))]

/// <summary>自定义模块的简单时间动画。第一版只做闪烁/呼吸，关键帧后续扩展。</summary>
public sealed class HudAnimationSpec
{
    [DisplayName("动画模式")]
    [Description("none / blink / pulse")]
    [JsonPropertyName("mode")] public string Mode { get; set; } = "none";

    [DisplayName("速度")]
    [Description("每秒周期数；1 = 每秒一次")]
    [JsonPropertyName("speed")] public double Speed { get; set; } = 1.0;

    [DisplayName("最暗")]
    [Description("透明度下限，0..1")]
    [JsonPropertyName("min")] public double Min { get; set; } = 0.2;

    [DisplayName("最亮")]
    [Description("透明度上限，0..1")]
    [JsonPropertyName("max")] public double Max { get; set; } = 1.0;

    [DisplayName("动画条件")]
    [Description("可选条件表达式，例如 inflight、ias > 300；为空 = 一直播放")]
    [JsonPropertyName("condition")] public string? Condition { get; set; }

    [DisplayName("关键帧")]
    [Description("按时间循环插值；为空 = 只用 blink/pulse")]
    [JsonPropertyName("keyframes")] public List<HudKeyframe> Keyframes { get; set; } = new();

    // ---- v1.0.3 unified animation clip (new primary model; old fields above are legacy input/migration) ----
    [JsonPropertyName("tracks")] public List<HudAnimationTrack>? Tracks { get; set; }
    /// <summary>"loop" (default) or "once".</summary>
    [JsonPropertyName("loop")] public string? Loop { get; set; }
    /// <summary>Expression: false pauses playback on the static base pose (target stays visible).</summary>
    [JsonPropertyName("gate")] public string? Gate { get; set; }
    /// <summary>Expression: true freezes on the static base pose (legacy animationSteadyExpression).</summary>
    [JsonPropertyName("freeze")] public string? Freeze { get; set; }
    /// <summary>Expression: playback speed. For new clips a multiplier (default 1); legacy data speed expressions use Hz via migration.</summary>
    [JsonPropertyName("speedExpression")] public string? SpeedExpression { get; set; }
    /// <summary>
    /// Edge trigger for the default clip: on false→true the clip restarts from local time 0;
    /// while false the static base is shown. Empty = always playing (old behavior).
    /// </summary>
    [JsonPropertyName("trigger")] public string? Trigger { get; set; }
    /// <summary>
    /// Ordered conditional animation states (first matching state wins; default clip applies when none match).
    /// State activation is edge-like: entering a state resets its local animation clock to 0.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [JsonPropertyName("states")] public List<HudAnimationState>? States { get; set; }

    /// <summary>
    /// Called by the retained legacy animation controls (mode / speed / min / max / keyframe grid)
    /// when they take over from a v1.0.3 track clip: legacy fields become the active input again.
    /// Does not touch Condition (hide condition) so editing the legacy condition keeps the new clip.
    /// </summary>
    public void ClearUnifiedClip()
    {
        Tracks = null;
        Loop = null;
        Gate = null;
        Freeze = null;
        SpeedExpression = null;
        Trigger = null;
        States = null;
    }

    public override string ToString() => $"{Mode} · {Speed:0.##}";
}

/// <summary>One named conditional animation state (multi-state switching).</summary>
public sealed class HudAnimationState
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("name")] public string? Name { get; set; }
    /// <summary>Expression: this state is active while it evaluates true (states checked in list order).</summary>
    [JsonPropertyName("condition")] public string Condition { get; set; } = "";
    [JsonPropertyName("animation")] public HudAnimationSpec Animation { get; set; } = new();
}


/// <summary>自定义模块的关键帧：按时间循环插值。</summary>
public sealed class HudKeyframe
{
    [DisplayName("时间")]
    [Description("秒；从 0 开始，循环播放")]
    [JsonPropertyName("time")] public double Time { get; set; }

    [DisplayName("X 偏移")]
    [Description("相对模块位置的左右偏移，单位是度")]
    [JsonPropertyName("x")] public double X { get; set; }

    [DisplayName("Y 偏移")]
    [Description("相对模块位置的上下偏移，单位是度")]
    [JsonPropertyName("y")] public double Y { get; set; }

    [DisplayName("缩放")]
    [Description("1 = 原大小")]
    [JsonPropertyName("scale")] public double Scale { get; set; } = 1.0;

    [DisplayName("透明度")]
    [Description("0..1")]
    [JsonPropertyName("opacity")] public double Opacity { get; set; } = 1.0;

    [DisplayName("缓动")]
    [Description("linear / easeIn / easeOut / easeInOut")]
    [JsonPropertyName("easing")] public string Easing { get; set; } = "linear";
}

public sealed class HudRegionDef
{
    [DisplayName("对齐锚点")]
    [Description("这块内容的参考点：左上/中/右下等")]
    [JsonPropertyName("anchor")] public HudAnchor Anchor { get; set; } = HudAnchor.Center;
    [DisplayName("偏移")]
    [Description("相对原位置的左右/上下移动，单位是度")]
    [JsonPropertyName("offset")] public HudOffset Offset { get; set; } = new();
    [DisplayName("缩放")]
    [Description("1 = 原大小，1.2 = 放大 20%，0.8 = 缩小 20%")]
    [JsonPropertyName("scale")] public double Scale { get; set; } = 1.0;
    [DisplayName("缩放方式")]
    [Description("建议 Uniform（等比），避免姿态/矢量被拉歪")]
    [JsonPropertyName("scaleMode")] public HudScaleMode ScaleMode { get; set; } = HudScaleMode.Uniform;
    [DisplayName("显示条件")]
    [Description("留空 = 默认；可填 inflight、ny > 1 等公式")]
    [JsonPropertyName("visibility")] public HudVisibilitySpec? Visibility { get; set; }
    [DisplayName("外观")]
    [Description("字体、字号、颜色等局部覆盖")]
    [JsonPropertyName("style")] public HudStyleOverride? Style { get; set; }

    [DisplayName("瞄准模式")]
    [Description("瞄准模式下的额外布局覆盖；null = 不额外移动")]
    [JsonPropertyName("aim")] public HudAimOverride? Aim { get; set; }

    public override string ToString() => $"{Anchor} · {Offset}";

}

public sealed class HudGroupDef
{
    [DisplayName("对齐锚点")]
    [Description("这块内容的参考点：左上/中/右下等")]
    [JsonPropertyName("anchor")] public HudAnchor Anchor { get; set; } = HudAnchor.Center;
    [DisplayName("偏移")]
    [Description("相对原位置的左右/上下移动，单位是度")]
    [JsonPropertyName("offset")] public HudOffset Offset { get; set; } = new();
    [DisplayName("缩放")]
    [Description("1 = 原大小，1.2 = 放大 20%，0.8 = 缩小 20%")]
    [JsonPropertyName("scale")] public double Scale { get; set; } = 1.0;
    [DisplayName("缩放方式")]
    [Description("建议 Uniform（等比），避免姿态/矢量被拉歪")]
    [JsonPropertyName("scaleMode")] public HudScaleMode ScaleMode { get; set; } = HudScaleMode.Uniform;
    [DisplayName("显示条件")]
    [Description("留空 = 默认；可填 inflight、ny > 1 等公式")]
    [JsonPropertyName("visibility")] public HudVisibilitySpec? Visibility { get; set; }
    [DisplayName("外观")]
    [Description("字体、字号、颜色等局部覆盖")]
    [JsonPropertyName("style")] public HudStyleOverride? Style { get; set; }

    [DisplayName("瞄准模式")]
    [Description("瞄准模式下的额外布局覆盖；null = 不额外移动")]
    [JsonPropertyName("aim")] public HudAimOverride? Aim { get; set; }

    /// <summary>left / center / right；空字典 = 该大模块还没有区域。</summary>
        [Browsable(false)]
[DisplayName("区域")]
    [Description("left / center / right 三个区域")]
    [JsonPropertyName("regions")] public Dictionary<string, HudRegionDef> Regions { get; set; } = new();
}

[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class HudSlotDef
{
    [DisplayName("数据类型")]
    [Description("Number 数值 / Text 文字 / Bool 开关 / Color 颜色")]
    [JsonPropertyName("type")] public HudSlotType Type { get; set; } = HudSlotType.Number;
    [DisplayName("公式（表达式）")]
    [Description("类似 Excel，例如 ny、round(ny,1)、ny > 6 ? \"HIGH\" : \"OK\"；留空 = 默认")]
    [JsonPropertyName("expression")] public string? Expression { get; set; }
    [DisplayName("文字")]
    [Description("固定文字或文字公式")]
    [JsonPropertyName("text")] public HudTextSpec? Text { get; set; }
    [DisplayName("显示条件")]
    [Description("留空 = 默认；可填 inflight、ny > 1 等公式")]
    [JsonPropertyName("visibility")] public HudVisibilitySpec? Visibility { get; set; }
    [DisplayName("外观")]
    [Description("字体、字号、颜色等局部覆盖")]
    [JsonPropertyName("style")] public HudStyleOverride? Style { get; set; }


    /// <summary>槽位级位置微调；相对模块当前位置，单位是度。</summary>
    [DisplayName("位置微调")]
    [Description("相对模块的微调；0 = 跟随模块")]
    [JsonPropertyName("offset")] public HudOffset Offset { get; set; } = new();

    [DisplayName("缩放微调")]
    [Description("1 = 不缩放；只影响该槽位")]
    [JsonPropertyName("scale")] public double Scale { get; set; } = 1.0;

    [DisplayName("瞄准模式")]
    [Description("瞄准模式下的额外布局覆盖；null = 不额外移动")]
    [JsonPropertyName("aim")] public HudAimOverride? Aim { get; set; }

    [DisplayName("动画")]
    [Description("槽位级动画；只影响这个槽位")]
    [JsonPropertyName("animation")] public HudAnimationSpec? Animation { get; set; }

    public override string ToString() => $"{Type} · {Expression ?? Text?.ToString() ?? "(默认)"}";

}

/// <summary>模块里的子元素（例如速度带里的加速度、高度带里的爬升率）。</summary>
[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class HudElementDef
{
    [DisplayName("ID")]
    [Description("程序内部使用的唯一标识，一般不要改")]
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [DisplayName("偏移")]
    [Description("相对原位置的左右/上下移动，单位是度")]
    [JsonPropertyName("offset")] public HudOffset Offset { get; set; } = new();
    [DisplayName("缩放")]
    [Description("1 = 原大小，1.2 = 放大 20%，0.8 = 缩小 20%")]
    [JsonPropertyName("scale")] public double Scale { get; set; } = 1.0;

    [DisplayName("参数")]
    [Description("自定义图元的局部参数；未填时继承模块参数")]
    [JsonPropertyName("parameters")] public Dictionary<string, double> Parameters { get; set; } = new();

    [DisplayName("显示条件")]
    [Description("留空 = 默认；可填 inflight、ny > 1 等公式")]
    [JsonPropertyName("visibility")] public HudVisibilitySpec? Visibility { get; set; }
    [DisplayName("文字")]
    [Description("固定文字或文字公式")]
    [JsonPropertyName("text")] public HudTextSpec? Text { get; set; }
    [DisplayName("外观")]
    [Description("字体、字号、颜色等局部覆盖")]
    [JsonPropertyName("style")] public HudStyleOverride? Style { get; set; }
        [DisplayName("瞄准模式")]
    [Description("瞄准模式下的额外布局覆盖；null = 不额外移动")]
    [JsonPropertyName("aim")] public HudAimOverride? Aim { get; set; }

    [DisplayName("动画")]
    [Description("自定义模块的简单时间动画；null = 不启用")]
    [JsonPropertyName("animation")] public HudAnimationSpec? Animation { get; set; }

    [Browsable(false)]
[DisplayName("槽位")]
    [Description("这一块里可单独设置的内容")]
    [JsonPropertyName("slots")] public Dictionary<string, HudSlotDef> Slots { get; set; } = new();

    public override string ToString() => $"{Id} · {Text}";

}

public sealed class HudModuleDef
{
    [DisplayName("ID")]
    [Description("程序内部使用的唯一标识，一般不要改")]
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [DisplayName("模块类型")]
    [Description("数值类 / 动画类，由程序决定可用功能")]
    [JsonPropertyName("kind")] public HudModuleKind Kind { get; set; } = HudModuleKind.PrimaryReadout;
    /// <summary>区域路径，例如 <c>middle.left</c>。</summary>
    [DisplayName("所属区域")]
    [Description("格式：middle.center / bottom.left 等")]
    [JsonPropertyName("group")] public string Group { get; set; } = "";
    [DisplayName("偏移")]
    [Description("相对原位置的左右/上下移动，单位是度")]
    [JsonPropertyName("offset")] public HudOffset Offset { get; set; } = new();
    [DisplayName("缩放")]
    [Description("1 = 原大小，1.2 = 放大 20%，0.8 = 缩小 20%")]
    [JsonPropertyName("scale")] public double Scale { get; set; } = 1.0;

    [DisplayName("坐标系")]
    [Description("parent = 跟随父级；screen = 直接相对屏幕")]
    [JsonPropertyName("space")] public string Space { get; set; } = "parent";

    [DisplayName("屏幕锚点")]
    [Description("space=screen 时使用")]
    [JsonPropertyName("anchor")] public HudAnchor? Anchor { get; set; }

    [DisplayName("显示条件")]
    [Description("留空 = 默认；可填 inflight、ny > 1 等公式")]
    [JsonPropertyName("visibility")] public HudVisibilitySpec? Visibility { get; set; }
    [DisplayName("外观")]
    [Description("字体、字号、颜色等局部覆盖")]
    [JsonPropertyName("style")] public HudStyleOverride? Style { get; set; }
        [Browsable(false)]
[DisplayName("槽位")]
    [Description("这一块里可单独设置的内容")]
    [JsonPropertyName("slots")] public Dictionary<string, HudSlotDef> Slots { get; set; } = new();
        [Browsable(false)]
[DisplayName("子元素")]
    [Description("例如数据块的行、速度带里的加速度")]
    [JsonPropertyName("elements")] public Dictionary<string, HudElementDef> Elements { get; set; } = new();

    [DisplayName("启用")]
    [Description("false = 这个动画模块不生成；默认 true")]
    [JsonPropertyName("enabled")] public bool Enabled { get; set; } = true;

    [DisplayName("绘制顺序")]
    [Description("数值越小越先绘制；0 = 使用内置默认顺序")]
    [JsonPropertyName("order")] public int Order { get; set; }

    [DisplayName("参数")]
    [Description("动画模块的几何参数，例如 radiusDeg / spanDeg / rungStepDeg")]
    [JsonPropertyName("parameters")] public Dictionary<string, double> Parameters { get; set; } = new();

    [DisplayName("瞄准模式")]
    [Description("瞄准模式下的额外布局覆盖；null = 不额外移动")]
    [JsonPropertyName("aim")] public HudAimOverride? Aim { get; set; }

    [DisplayName("动画")]
    [Description("自定义模块的简单时间动画；null = 不启用")]
    [JsonPropertyName("animation")] public HudAnimationSpec? Animation { get; set; }

    [JsonIgnore] public HudModuleCategory Category => Kind.CategoryOf();
}

/// <summary>机型配置档对某个大模块的局部覆盖。</summary>
[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class HudGroupOverride
{
    [JsonPropertyName("anchor")] public HudAnchor? Anchor { get; set; }
    [JsonPropertyName("offset")] public HudOffset? Offset { get; set; }
    [JsonPropertyName("scale")] public double? Scale { get; set; }
    [DisplayName("显示条件")]
    [Description("留空 = 默认；可填 inflight、ny > 1 等公式")]
    [JsonPropertyName("visibility")] public HudVisibilitySpec? Visibility { get; set; }
    [DisplayName("外观")]
    [Description("字体、字号、颜色等局部覆盖")]
    [JsonPropertyName("style")] public HudStyleOverride? Style { get; set; }
    [Browsable(false)]
    [JsonPropertyName("regions")]
    public Dictionary<string, HudRegionDef>? Regions { get; set; }

    public override string ToString() => $"覆盖 · {Offset}";

}

/// <summary>机型配置档对某个叶子模块的局部覆盖。</summary>
[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class HudModuleOverride
{
    [JsonPropertyName("group")] public string? Group { get; set; }
    [JsonPropertyName("offset")] public HudOffset? Offset { get; set; }
    [JsonPropertyName("scale")] public double? Scale { get; set; }
    [DisplayName("显示条件")]
    [Description("留空 = 默认；可填 inflight、ny > 1 等公式")]
    [JsonPropertyName("visibility")] public HudVisibilitySpec? Visibility { get; set; }
    [DisplayName("外观")]
    [Description("字体、字号、颜色等局部覆盖")]
    [JsonPropertyName("style")] public HudStyleOverride? Style { get; set; }
    [Browsable(false)]
    [JsonPropertyName("slots")] public Dictionary<string, HudSlotDef>? Slots { get; set; }

    public override string ToString() => $"覆盖 · {Group ?? "(继承)"}";

}

public sealed class HudProfileDef
{
    [DisplayName("ID")]
    [Description("程序内部使用的唯一标识，一般不要改")]
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    /// <summary>机型匹配：精确机型、<c>f_16c*</c> 前缀通配、<c>*</c> 默认。</summary>
    [DisplayName("匹配机型")]
    [Description("精确机型、f_16c* 或 *")]
    [JsonPropertyName("match")] public List<string> Match { get; set; } = new();
    /// <summary>该机型使用的主题 id（hud-theme.json 的 key）；空 = default。</summary>
    [DisplayName("使用主题")]
    [Description("hud-theme.json 里的主题 id，留空 = default")]
    [JsonPropertyName("theme")] public string? Theme { get; set; }
        [Browsable(false)]
[JsonPropertyName("groups")] public Dictionary<string, HudGroupOverride> Groups { get; set; } = new();
        [Browsable(false)]
[JsonPropertyName("modules")] public Dictionary<string, HudModuleOverride> Modules { get; set; } = new();
}

public sealed class HudLayoutFile
{
    [JsonPropertyName("schemaVersion")] public int SchemaVersion { get; set; } = 1;
    [JsonPropertyName("groups")] public Dictionary<string, HudGroupDef> Groups { get; set; } = new();
    [JsonPropertyName("modules")] public Dictionary<string, HudModuleDef> Modules { get; set; } = new();
    [JsonPropertyName("profiles")] public List<HudProfileDef> Profiles { get; set; } = new();
}
