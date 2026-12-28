// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using WtHud.Customization;
using WtHud.Hud;

namespace WtHud.Engine;

/// <summary>One stable part inside a composite definition. Offsets are relative to the composite origin (degrees).</summary>
public sealed class HudCompositePart
{
    public string Id { get; set; } = "";
    /// <summary>When set, this part is a nested composite instance (primitive must be Group).</summary>
    public string? CompositeId { get; set; }
    /// <summary>Explicit parameter overrides for the nested composite.</summary>
    public Dictionary<string, string> ParamOverrides { get; set; } = new();
    /// <summary>Instance-level part overrides inside the nested composite (JSON, from CaptureOverrides).</summary>
    public string? OverridesJson { get; set; }
    public HudUnitRole Role { get; set; } = HudUnitRole.Decoration;
    public HudUnitPrimitive Primitive { get; set; } = HudUnitPrimitive.Text;
    public string Text { get; set; } = "";
    public double OffsetXDeg { get; set; }
    public double OffsetYDeg { get; set; }
    public double Scale { get; set; } = 1.0;
    public string? Color { get; set; }
    public string AnimationId { get; set; } = "";
    public bool Visible { get; set; } = true;
    public Dictionary<string, string> Data { get; set; } = new();
}

/// <summary>One parameter of a composite definition. Parts reference it as {{key}} in data/text.</summary>
public sealed class HudCompositeParam
{
    public string Key { get; set; } = "";
    public string Label { get; set; } = "";
    /// <summary>text | number | color | expression | bool (editor hint; values are always strings).</summary>
    public string Type { get; set; } = "text";
    public string Default { get; set; } = "";
    public string Description { get; set; } = "";
}

/// <summary>
/// User-editable composite primitive definition. Instances are stored as expanded <c>Group</c>
/// units (children = basic parts) so runtime/older builds render them without needing this file.
/// </summary>
public sealed class HudCompositeDef
{
    public string Id { get; set; } = "";
    /// <summary>official = shipped with WtHud (not packaged); user = local/custom (packaged when used).</summary>
    public string Namespace { get; set; } = "user";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Author { get; set; } = "";
    public string Version { get; set; } = "1.0";
    /// <summary>Optional built-in generator kind (e.g. "tick-ruler"); when set, Parts are generated at expansion.</summary>
    public string Generator { get; set; } = "";
    public List<HudCompositeParam> Params { get; set; } = new();
    public List<HudCompositePart> Parts { get; set; } = new();
    [JsonIgnore] public bool IsOfficial => string.Equals(Namespace, "official", StringComparison.OrdinalIgnoreCase);
}

public sealed class HudCompositeFile
{
    public int SchemaVersion { get; set; } = 1;
    public List<HudCompositeDef> Composites { get; set; } = new();

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    public static HudCompositeFile? FromJson(string json)
    {
        try { return JsonSerializer.Deserialize<HudCompositeFile>(json, Options); }
        catch { return null; }
    }
}

/// <summary>
/// Composite storage + expansion. Canonical on-disk form of an instance is a Group unit with
/// expanded children (Anchor=Center, offsets relative to the group origin) plus compositeId /
/// compositeVersion metadata. Definitions live in hud-composites.json for user composites and
/// in code for official ones; .wthudpkg carries that file via the existing extras mechanism.
/// </summary>
public static class HudCompositeStore
{
    public const string FileName = "hud-composites.json";
    public const string NamespaceOfficial = "official";
    public const string NamespaceUser = "user";
    public const string IdKey = "compositeId";
    public const string VersionKey = "compositeVersion";
    public const string NameKey = "compositeName";
    public const string NamespaceKey = "compositeNamespace";
    public const string ParamsKey = "compositeParams";
    public const string ParamOverridesKey = "compositeParamOverrides";
    public const string OverridesKey = "compositeOverrides";

    private static readonly Regex ParamRef = new(@"\{\{\s*([A-Za-z_][A-Za-z0-9_]*)\s*\}\}", RegexOptions.Compiled);

    public static bool HasTemplate(string? text) => !string.IsNullOrEmpty(text) && text.Contains("{{", StringComparison.Ordinal);

    public static IEnumerable<string> ReferencedParams(string? text)
    {
        if (string.IsNullOrEmpty(text)) yield break;
        foreach (Match m in ParamRef.Matches(text)) yield return m.Groups[1].Value;
    }

    /// <summary>Validates a parameter value according to its declared type. Returns null when valid.</summary>
    public static string? ValidateParamValue(HudCompositeParam param, string? value)
    {
        var v = value ?? "";
        if (string.IsNullOrWhiteSpace(v)) return null; // empty = unset / use engine or definition default
        switch ((param.Type ?? "text").ToLowerInvariant())
        {
            case "number":
                return double.TryParse(v.Trim(), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var n) && double.IsFinite(n)
                    ? null : "需要数字（number）";
            case "color":
                return HudUnitRecord.TryParseColor(v.Trim(), out _) ? null : "需要颜色 #RRGGBB 或 #AARRGGBB";
            case "bool":
                return v.Trim().ToLowerInvariant() is "true" or "false" or "1" or "0" ? null : "需要 true/false 或 1/0";
            case "expression":
                return string.IsNullOrWhiteSpace(v) ? "表达式不能为空" : null;
            default:
                return null;
        }
    }

    /// <summary>Replaces {{key}} placeholders; unresolved placeholders are kept (validation flags them).</summary>
    public static string Substitute(string? text, IReadOnlyDictionary<string, string>? values)
    {
        if (string.IsNullOrEmpty(text) || values is null || !text.Contains("{{", StringComparison.Ordinal)) return text ?? "";
        return ParamRef.Replace(text, m => values.TryGetValue(m.Groups[1].Value, out var v) ? v : m.Value);
    }

    public static Dictionary<string, string> DefaultParams(HudCompositeDef def)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in def.Params) if (!string.IsNullOrWhiteSpace(p.Key)) map[p.Key] = p.Default ?? "";
        return map;
    }

    private static Dictionary<string, string> ParseStringMap(string? json)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(json)) return map;
        try
        {
            if (JsonNode.Parse(json) is JsonObject obj)
                foreach (var pair in obj)
                    map[pair.Key] = pair.Value is null ? "" : pair.Value.GetValue<string>();
        }
        catch { }
        return map;
    }

    /// <summary>Effective parameter values stored on the instance (all defaults + overrides).</summary>
    public static Dictionary<string, string> ReadEffectiveParams(HudUnit group) =>
        ParseStringMap(group.Data.TryGetValue(ParamsKey, out var v) ? v.AsText() : null);

    /// <summary>Explicit per-instance overrides only (used when the definition defaults change).</summary>
    public static Dictionary<string, string> ReadExplicitParams(HudUnit group) =>
        ParseStringMap(group.Data.TryGetValue(ParamOverridesKey, out var v) ? v.AsText() : null);

    private static string ToParamJson(IReadOnlyDictionary<string, string> map) =>
        JsonSerializer.Serialize(map, new JsonSerializerOptions { WriteIndented = false });

    private static Dictionary<string, string> NormalizeOverrides(HudCompositeDef def, IReadOnlyDictionary<string, string>? overrides)
    {
        var defaults = DefaultParams(def);
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (overrides is null) return result;
        foreach (var pair in overrides)
            if (defaults.TryGetValue(pair.Key, out var dflt) && !string.Equals(pair.Value, dflt, StringComparison.Ordinal))
                result[pair.Key] = pair.Value;
        return result;
    }

    private static readonly (double Fx, double Fy)[] AnchorFractions =
    {
        (0, 0), (0.5, 0), (1, 0), (0, 0.5), (0.5, 0.5), (1, 0.5), (0, 1), (0.5, 1), (1, 1),
    };

    private static (double Fx, double Fy) Fraction(HudAnchor anchor)
    {
        var index = (int)anchor;
        return index >= 0 && index < AnchorFractions.Length ? AnchorFractions[index] : (0.5, 0.5);
    }

    public static bool IsComposite(HudUnit unit) =>
        unit.Primitive == HudUnitPrimitive.Group && GetCompositeId(unit) is not null;

    public static string? GetCompositeId(HudUnit unit) =>
        unit.Data.TryGetValue(IdKey, out var value) && !string.IsNullOrWhiteSpace(value.AsText())
            ? value.AsText().Trim() : null;

    public static string OfficialNamespace => NamespaceOfficial;

    private static HudCompositeDef DynDef(string id, string name, string generator, string description,
        params (string Key, string Label, string Type, string Default)[] parameters)
    {
        var def = new HudCompositeDef
        {
            Id = id, Namespace = NamespaceOfficial, Name = name, Version = "1.0", Author = "WtHud",
            Generator = generator, Description = description,
        };
        foreach (var p in parameters)
            def.Params.Add(new HudCompositeParam { Key = p.Key, Label = p.Label, Type = p.Type, Default = p.Default });
        return def;
    }

    public static IReadOnlyList<HudCompositeDef> OfficialDefinitions() => new[]
    {
        new HudCompositeDef
        {
            Id = "official.warning-x", Namespace = NamespaceOfficial,
            Name = "告警 X + 标签", Version = "1.0", Author = "WtHud",
            Description = "X/圆环告警记号 + WARN 标签；整体可缩放/移动，两部分可分别改色。",
            Parts =
            {
                new HudCompositePart
                {
                    Id = "x", Role = HudUnitRole.Alert, Primitive = HudUnitPrimitive.Cross,
                    OffsetXDeg = 0, OffsetYDeg = -0.6, Color = "#F87171",
                    Data =
                    {
                        ["style"] = "x", ["sizeDeg"] = "1.15", ["gapDeg"] = "0.12",
                        ["lineWidth"] = "2.2", ["showRing"] = "true", ["ringRadiusDeg"] = "2.0",
                        ["ringLineWidth"] = "1.2",
                    },
                },
                new HudCompositePart
                {
                    Id = "label", Role = HudUnitRole.Alert, Primitive = HudUnitPrimitive.Text,
                    Text = "WARN", OffsetXDeg = 0, OffsetYDeg = 2.15, Color = "#F87171",
                    Data = { ["fontScale"] = "0.8", ["fontWeight"] = "Bold", ["align"] = "center" },
                },
            },
        },
        new HudCompositeDef
        {
            Id = "official.value-tag", Namespace = NamespaceOfficial,
            Name = "数值标签", Version = "1.0", Author = "WtHud",
            Description = "深色底 + 标签 + 实时数值 + 单位；params: label / field（数值字段表达式）/ unit，可实例覆盖。",
            Params =
            {
                new HudCompositeParam { Key = "label", Label = "标签", Default = "IAS" },
                new HudCompositeParam { Key = "field", Label = "数值字段表达式", Type = "expression", Default = "ias" },
                new HudCompositeParam { Key = "unit", Label = "单位", Default = "KM/H" },
            },
            Parts =
            {
                new HudCompositePart
                {
                    Id = "bg", Role = HudUnitRole.Decoration, Primitive = HudUnitPrimitive.Box,
                    OffsetXDeg = 0, OffsetYDeg = 0, Color = "#99000000",
                    Data = { ["halfWidthDeg"] = "4.4", ["halfHeightDeg"] = "1.45", ["filled"] = "true" },
                },
                new HudCompositePart
                {
                    Id = "label", Role = HudUnitRole.Readout, Primitive = HudUnitPrimitive.Text,
                    Text = "{{label}}", OffsetXDeg = -2.9, OffsetYDeg = 0, Color = "#9AFFFFFF",
                    Data = { ["fontScale"] = "0.75", ["align"] = "left", ["fontWeight"] = "SemiBold" },
                },
                new HudCompositePart
                {
                    Id = "value", Role = HudUnitRole.Readout, Primitive = HudUnitPrimitive.Text,
                    Text = "000", OffsetXDeg = 0.3, OffsetYDeg = 0, Color = "#78FF96",
                    Data = { ["fontScale"] = "1.05", ["align"] = "center", ["fontWeight"] = "Bold", ["textExpression"] = "{{field}}" },
                },
                new HudCompositePart
                {
                    Id = "unit", Role = HudUnitRole.Readout, Primitive = HudUnitPrimitive.Text,
                    Text = "{{unit}}", OffsetXDeg = 2.2, OffsetYDeg = 0.15, Color = "#9AFFFFFF",
                    Data = { ["fontScale"] = "0.65", ["align"] = "left" },
                },
            },
        },
        new HudCompositeDef
        {
            Id = "official.tick-ruler", Namespace = NamespaceOfficial,
            Name = "刻度尺（生成器）", Version = "1.0", Author = "WtHud", Generator = HudCompositeGenerators.TickRuler,
            Description = "由内置 tick-ruler 生成器按参数生成轴线/主次刻度/标签；实例参数可覆盖长度/起点/步长/方向/颜色；复制为我的组合会物化为可编辑静态部件。",
            Params =
            {
                new HudCompositeParam { Key = "lengthDeg", Label = "总长度（度）", Type = "number", Default = "8" },
                new HudCompositeParam { Key = "start", Label = "起始值", Type = "number", Default = "0" },
                new HudCompositeParam { Key = "majorStep", Label = "主刻度步长", Type = "number", Default = "1" },
                new HudCompositeParam { Key = "minorPerMajor", Label = "每主刻度小格数", Type = "number", Default = "4" },
                new HudCompositeParam { Key = "labelEvery", Label = "每 N 个主刻度标数字", Type = "number", Default = "2" },
                new HudCompositeParam { Key = "tickLenDeg", Label = "主刻度长度（度）", Type = "number", Default = "0.45" },
                new HudCompositeParam { Key = "orientation", Label = "方向（h 水平 / v 垂直）", Type = "text", Default = "h" },
                new HudCompositeParam { Key = "showLabels", Label = "显示标签（true/false）", Type = "bool", Default = "true" },
                new HudCompositeParam { Key = "color", Label = "轴线/刻度颜色", Type = "color", Default = "#78FF96" },
                new HudCompositeParam { Key = "labelColor", Label = "标签颜色", Type = "color", Default = "#C8E6FF" },
                new HudCompositeParam { Key = "labelScale", Label = "标签字号缩放", Type = "number", Default = "0.65" },
                new HudCompositeParam { Key = "lineWidth", Label = "线宽", Type = "number", Default = "1.2" },
            },
        },
        // ---- dynamic-widget wrapper generators: expose the engine's parameterised widgets
        // through the composite definition/param/materialise pipeline (rendering stays in-engine).
        DynDef("official.bar", "阈值条（Bar 生成器）", HudCompositeGenerators.Bar,
            "由 bar 生成器封装 Bar：valueExpression/min/max/阈值/区域/刻度/颜色均可参数覆盖；底层动态填充仍由 Bar 渲染。",
            ("valueExpression", "数值表达式", "expression", "ias"), ("min", "最小值", "number", "0"), ("max", "最大值", "number", "100"),
            ("orientation", "方向 v/h", "text", "v"), ("lengthDeg", "长度（度）", "number", "8"), ("thicknessDeg", "厚度（度）", "number", "0.7"),
            ("thresholds", "阈值列表", "text", ""), ("zones", "区域列表", "text", ""), ("ticks", "刻度列表", "text", ""),
            ("showFill", "显示填充", "bool", "true"), ("showTrack", "显示轨道", "bool", "true"), ("showValue", "显示数值", "bool", "true"),
            ("valueFormat", "数值格式", "text", "0"), ("unit", "单位", "text", ""),
            ("color", "主色", "color", "#78FF96"), ("trackColor", "轨道色", "color", ""), ("borderColor", "边框色", "color", ""),
            ("fillColor", "填充色", "color", ""), ("thresholdColor", "阈值色", "color", ""), ("tickColor", "刻度色", "color", ""),
            ("valueMarkerColor", "当前值线色", "color", ""), ("valueColor", "读值颜色", "color", ""),
            ("caption", "标签文字（空=不显示）", "text", ""), ("captionColor", "标签颜色", "color", "#C8E6FF"),
            ("captionScale", "标签字号", "number", "0.75"), ("captionOffsetXDeg", "标签X偏移", "number", "0"), ("captionOffsetYDeg", "标签Y偏移", "number", "-3.2")),
        DynDef("official.arc-band", "弧形条带（ArcBand 生成器）", HudCompositeGenerators.ArcBand,
            "由 arc-band 生成器封装 ArcBand：圆弧条带填充/阈值/刻度/读值参数化；底层渲染仍由 ArcBand 执行。",
            ("valueExpression", "数值表达式", "expression", "ias"), ("min", "最小值", "number", "0"), ("max", "最大值", "number", "100"),
            ("radiusDeg", "半径（度）", "number", "8"), ("thicknessDeg", "厚度（度）", "number", "1.2"),
            ("startAngle", "起始角", "number", "-90"), ("sweepAngle", "扫过角", "number", "180"),
            ("thresholds", "阈值列表", "text", ""), ("zones", "区域列表", "text", ""), ("ticks", "刻度列表", "text", ""),
            ("showFill", "显示填充", "bool", "true"), ("showTrack", "显示轨道", "bool", "true"), ("showValue", "显示数值", "bool", "true"),
            ("valueFormat", "数值格式", "text", "0"), ("unit", "单位", "text", ""),
            ("color", "主色", "color", "#78FF96"), ("trackColor", "轨道色", "color", ""), ("fillColor", "填充色", "color", ""),
            ("thresholdColor", "阈值色", "color", ""), ("tickColor", "刻度色", "color", ""), ("valueColor", "读值颜色", "color", ""),
            ("valueMarkerColor", "当前值线色", "color", ""),
            ("caption", "标签文字（空=不显示）", "text", ""), ("captionColor", "标签颜色", "color", "#C8E6FF"),
            ("captionScale", "标签字号", "number", "0.75"), ("captionOffsetXDeg", "标签X偏移", "number", "0"), ("captionOffsetYDeg", "标签Y偏移", "number", "0")),
        DynDef("official.gauge", "表盘（Gauge 生成器）", HudCompositeGenerators.Gauge,
            "由 gauge 生成器封装 Gauge 表盘；数值/量程/角度/刻度/指针/颜色参数化，保留动态指针渲染。",
            ("valueExpression", "数值表达式", "expression", "ias"), ("min", "最小值", "number", "0"), ("max", "最大值", "number", "100"),
            ("startAngle", "起始角", "number", ""), ("sweepAngle", "扫过角", "number", ""), ("ticks", "刻度列表", "text", ""), ("radiusDeg", "半径（度）", "number", ""),
            ("lineWidth", "线宽", "number", ""), ("fontScale", "字号", "number", ""), ("showNeedle", "显示指针", "bool", "true"), ("showValue", "显示数值", "bool", ""),
            ("color", "主色", "color", "#78FF96"), ("arcColor", "弧色", "color", ""), ("tickColor", "刻度色", "color", ""),
            ("needleColor", "指针色", "color", ""), ("valueColor", "读值颜色", "color", ""),
            ("caption", "标签文字（空=不显示）", "text", ""), ("captionColor", "标签颜色", "color", "#C8E6FF"),
            ("captionScale", "标签字号", "number", "0.75"), ("captionOffsetXDeg", "标签X偏移", "number", "0"), ("captionOffsetYDeg", "标签Y偏移", "number", "-3.2")),
        DynDef("official.tape", "刻度带（Tape 生成器）", HudCompositeGenerators.Tape,
            "由 tape 生成器封装 Tape 刻度带；数值/量程/步长/格式/颜色参数化，保留滚动刻度与趋势渲染。",
            ("valueExpression", "数值表达式", "expression", "ias"), ("min", "最小值", "number", "0"), ("max", "最大值", "number", "100"),
            ("orientation", "方向 v/h", "text", "v"), ("heightDeg", "高度/长度（度）", "number", "12"), ("lineWidth", "线宽", "number", "1.2"), ("fontScale", "字号", "number", "1.0"),
            ("tickStep", "刻度步长", "number", "5"), ("labelStep", "标签步长", "number", "10"), ("majorEvery", "主刻度间隔", "number", "2"), ("halfTickCount", "半程刻度数", "number", "3"),
            ("labelFormat", "标签格式", "text", "0"), ("showCurrent", "显示当前值", "bool", "true"), ("showValueBox", "显示值框", "bool", "true"),
            ("color", "主色", "color", "#78FF96"), ("axisColor", "轴线色", "color", ""), ("tickColor", "刻度色", "color", ""), ("labelColor", "刻度标签色", "color", ""),
            ("valueColor", "数值色", "color", ""), ("valueBoxColor", "值框色", "color", ""), ("trendColor", "趋势色", "color", ""), ("pointerColor", "指针色", "color", ""),
            ("caption", "标签文字（空=不显示）", "text", ""), ("captionColor", "标签颜色", "color", "#C8E6FF"),
            ("captionScale", "标签字号", "number", "0.75"), ("captionOffsetXDeg", "标签X偏移", "number", "0"), ("captionOffsetYDeg", "标签Y偏移", "number", "-3.2")),
        DynDef("official.arc-tape", "弧形刻度（ArcTape 生成器）", HudCompositeGenerators.ArcTape,
            "由 arc-tape 生成器封装 ArcTape 弧形刻度；量程/角度/步长/格式/颜色参数化，保留弧形刻度渲染。",
            ("valueExpression", "数值表达式", "expression", "ias"), ("min", "最小值", "number", "0"), ("max", "最大值", "number", "100"),
            ("radiusDeg", "半径（度）", "number", ""), ("centerAngleDeg", "中心角", "number", ""), ("sweepAngleDeg", "扫过角", "number", ""), ("anglePerUnitDeg", "每单位角度", "number", ""),
            ("tickStep", "刻度步长", "number", ""), ("labelStep", "标签步长", "number", ""), ("majorTickStep", "主刻度步长", "number", ""), ("labelFormat", "标签格式", "text", ""),
            ("fontScale", "字号", "number", ""), ("showArc", "显示弧", "bool", ""), ("showTicks", "显示刻度", "bool", ""), ("showLabels", "显示标签", "bool", ""), ("showValue", "显示数值", "bool", ""),
            ("color", "主色", "color", "#78FF96"), ("arcColor", "弧色", "color", ""), ("tickColor", "刻度色", "color", ""), ("labelColor", "刻度标签色", "color", ""),
            ("valueColor", "数值色", "color", ""), ("valueBoxColor", "值框色", "color", ""), ("centerMarkerColor", "中心标记色", "color", ""),
            ("caption", "标签文字（空=不显示）", "text", ""), ("captionColor", "标签颜色", "color", "#C8E6FF"),
            ("captionScale", "标签字号", "number", "0.75"), ("captionOffsetXDeg", "标签X偏移", "number", "0"), ("captionOffsetYDeg", "标签Y偏移", "number", "-3.2")),
        DynDef("official.ring-tape", "环形刻度（RingTape 生成器）", HudCompositeGenerators.RingTape,
            "由 ring-tape 生成器封装 RingTape 环形刻度；量程/角度/步长/格式/颜色参数化，保留环形刻度渲染。",
            ("valueExpression", "数值表达式", "expression", "ias"), ("min", "最小值", "number", "0"), ("max", "最大值", "number", "100"),
            ("radiusDeg", "半径（度）", "number", ""), ("anglePerUnitDeg", "每单位角度", "number", ""), ("tickStep", "刻度步长", "number", ""), ("labelStep", "标签步长", "number", ""),
            ("majorTickStep", "主刻度步长", "number", ""), ("labelFormat", "标签格式", "text", ""), ("fontScale", "字号", "number", ""),
            ("showSpine", "显示环线", "bool", ""), ("showTicks", "显示刻度", "bool", ""), ("showLabels", "显示标签", "bool", ""), ("showValue", "显示数值", "bool", ""), ("valueBox", "显示值框", "bool", ""),
            ("color", "主色", "color", "#78FF96"), ("spineColor", "环线色", "color", ""), ("tickColor", "刻度色", "color", ""), ("labelColor", "刻度标签色", "color", ""),
            ("markerColor", "当前值标记色", "color", ""), ("valueColor", "数值色", "color", ""), ("valueBoxColor", "值框色", "color", ""),
            ("caption", "标签文字（空=不显示）", "text", ""), ("captionColor", "标签颜色", "color", "#C8E6FF"),
            ("captionScale", "标签字号", "number", "0.75"), ("captionOffsetXDeg", "标签X偏移", "number", "0"), ("captionOffsetYDeg", "标签Y偏移", "number", "-3.2")),
        DynDef("official.cross-mark", "十字/叉形标记（Cross 生成器）", HudCompositeGenerators.Cross,
            "由 cross 生成器封装 Cross 标记（x/plus + 可选圆环）；样式/大小/线宽/颜色参数化。",
            ("style", "样式 x/plus", "text", "x"), ("sizeDeg", "大小（度）", "number", "1.5"), ("gapDeg", "中心留空", "number", ""), ("rotationDeg", "旋转角", "number", ""),
            ("lineWidth", "线宽", "number", ""), ("showRing", "显示圆环", "bool", "true"), ("ringRadiusDeg", "圆环半径", "number", ""), ("ringLineWidth", "圆环线宽", "number", ""),
            ("color", "主色", "color", "#F87171"), ("ringColor", "圆环色", "color", ""),
            ("caption", "标签文字（空=不显示）", "text", ""), ("captionColor", "标签颜色", "color", "#C8E6FF"),
            ("captionScale", "标签字号", "number", "0.75"), ("captionOffsetXDeg", "标签X偏移", "number", "0"), ("captionOffsetYDeg", "标签Y偏移", "number", "0")),
    };

    public static HudCompositeFile Load(string dataDir)
    {
        var path = Path.Combine(dataDir, FileName);
        if (!File.Exists(path)) return new HudCompositeFile();
        var file = HudCompositeFile.FromJson(File.ReadAllText(path)) ?? new HudCompositeFile();
        return file;
    }

    public static void Save(string dataDir, HudCompositeFile file)
    {
        Directory.CreateDirectory(dataDir);
        var path = Path.Combine(dataDir, FileName);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, file.ToJson());
        if (File.Exists(path)) File.Replace(tmp, path, null);
        else File.Move(tmp, path);
    }

    /// <summary>Official definitions first, then user definitions; official ids cannot be overridden.</summary>
    public static List<HudCompositeDef> All(string dataDir)
    {
        var result = OfficialDefinitions().ToList();
        var official = result.Select(d => d.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var def in Load(dataDir).Composites)
            if (!official.Contains(def.Id) && !string.IsNullOrWhiteSpace(def.Id)) result.Add(def);
        return result;
    }

    public static HudCompositeDef? Find(string dataDir, string id) =>
        All(dataDir).FirstOrDefault(d => string.Equals(d.Id, id, StringComparison.OrdinalIgnoreCase));

    private static Dictionary<string, HudCompositeDef> BuildCatalog(HudCompositeFile file, IReadOnlyList<HudCompositeDef>? extra)
    {
        var all = new Dictionary<string, HudCompositeDef>(StringComparer.OrdinalIgnoreCase);
        foreach (var d in OfficialDefinitions()) all[d.Id] = d;
        if (extra is not null) foreach (var d in extra) if (!string.IsNullOrWhiteSpace(d.Id)) all[d.Id] = d;
        foreach (var d in file.Composites) if (!string.IsNullOrWhiteSpace(d.Id)) all[d.Id] = d;
        return all;
    }

    public static List<string> Validate(HudCompositeFile file, bool allowOfficial = true, IReadOnlyList<HudCompositeDef>? catalog = null)
    {
        var errors = new List<string>();
        var all = BuildCatalog(file, catalog);
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var def in file.Composites)
        {
            if (string.IsNullOrWhiteSpace(def.Id)) { errors.Add("组合图元 id 为空"); continue; }
            if (!ids.Add(def.Id)) errors.Add("组合图元 id 重复: " + def.Id);
            if (!allowOfficial && def.IsOfficial) errors.Add("用户组合图元不能使用 official 命名空间: " + def.Id);
            if (def.IsOfficial && def.Id.StartsWith("official.", StringComparison.OrdinalIgnoreCase) == false)
                errors.Add("official 组合图元 id 应以 official. 开头: " + def.Id);
            if (def.Parts.Count == 0 && string.IsNullOrWhiteSpace(def.Generator)) { errors.Add(def.Id + ": 没有部件"); continue; }
            if (def.Parts.Count > 128) errors.Add(def.Id + ": 部件过多（上限 128）");
            var hasGenerator = !string.IsNullOrWhiteSpace(def.Generator);
            if (hasGenerator && !HudCompositeGenerators.Known.Contains(def.Generator, StringComparer.OrdinalIgnoreCase))
                errors.Add(def.Id + ": 未知生成器 " + def.Generator);
            var paramKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var param in def.Params)
            {
                if (string.IsNullOrWhiteSpace(param.Key) || !Regex.IsMatch(param.Key, "^[A-Za-z_][A-Za-z0-9_]*$"))
                { errors.Add(def.Id + ": 参数 key 无效（需 [A-Za-z_][A-Za-z0-9_]*）: " + param.Key); continue; }
                if (!paramKeys.Add(param.Key)) errors.Add(def.Id + ": 参数 key 重复: " + param.Key);
                if (param.Type is not ("text" or "number" or "color" or "expression" or "bool"))
                    errors.Add(def.Id + "." + param.Key + ": 参数 type 只能是 text/number/color/expression/bool");
                else if (ValidateParamValue(param, param.Default) is { } paramError)
                    errors.Add(def.Id + "." + param.Key + ": 默认值无效（" + paramError + "）");
            }
            if (hasGenerator) continue; // parts are generated at expansion; static Parts (if any) are ignored
            var partIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var part in def.Parts)
            {
                if (string.IsNullOrWhiteSpace(part.Id)) { errors.Add(def.Id + ": part id 为空"); continue; }
                if (!partIds.Add(part.Id)) errors.Add(def.Id + ": part id 重复: " + part.Id);
                if (!double.IsFinite(part.OffsetXDeg) || !double.IsFinite(part.OffsetYDeg) || !double.IsFinite(part.Scale))
                    errors.Add(def.Id + "." + part.Id + ": offset/scale 不是有限数字");
                if (!string.IsNullOrWhiteSpace(part.CompositeId))
                {
                    if (part.Primitive != HudUnitPrimitive.Group)
                        errors.Add(def.Id + "." + part.Id + ": 嵌套组合 part 的 primitive 必须是 Group");
                    if (!all.TryGetValue(part.CompositeId, out var nested))
                    {
                        errors.Add(def.Id + "." + part.Id + ": 引用了不存在的组合 " + part.CompositeId);
                    }
                    else
                    {
                        var nestedKeys = nested.Params.Select(p => p.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
                        foreach (var key in part.ParamOverrides.Keys)
                            if (!nestedKeys.Contains(key))
                                errors.Add(def.Id + "." + part.Id + ": 嵌套参数覆盖 " + key + " 不存在于 " + nested.Id);
                    }
                    continue;
                }
                if (part.Primitive == HudUnitPrimitive.Group)
                    errors.Add(def.Id + "." + part.Id + ": 非嵌套 part 不能是 Group（要嵌套请设置 compositeId）");
                if (!string.IsNullOrWhiteSpace(part.Color) && !HudUnitRecord.TryParseColor(part.Color, out _))
                    errors.Add(def.Id + "." + part.Id + ": 颜色格式应为 #RRGGBB 或 #AARRGGBB");
                if (HasTemplate(part.Color))
                    errors.Add(def.Id + "." + part.Id + ": part.color 不支持 {{参数}}；请留空 part.color 并在 data 里用 color/fillColor 等 = \"{{key}}\"");
                foreach (var text in new[] { part.Text }.Concat(part.Data.Values))
                    foreach (var key in ReferencedParams(text))
                        if (!paramKeys.Contains(key)) errors.Add(def.Id + "." + part.Id + ": 未定义参数 {{" + key + "}}");
            }
        }
        // Cycle / depth detection over nested composite references.
        foreach (var def in file.Composites)
            if (!string.IsNullOrWhiteSpace(def.Id)) CheckCycles(def.Id, all, new List<string>(), errors);
        return errors;
    }

    private static void CheckCycles(string id, Dictionary<string, HudCompositeDef> all, List<string> path, List<string> errors)
    {
        if (path.Count > 8) { errors.Add("组合图元嵌套过深（上限 8 层）: " + string.Join(" → ", path.Append(id))); return; }
        if (path.Contains(id, StringComparer.OrdinalIgnoreCase))
        {
            var cycle = string.Join(" → ", path.Append(id));
            if (!errors.Any(e => e.Contains("循环引用") && e.Contains(cycle))) errors.Add("组合图元循环引用: " + cycle);
            return;
        }
        if (!all.TryGetValue(id, out var def)) return;
        path.Add(id);
        foreach (var part in def.Parts)
            if (!string.IsNullOrWhiteSpace(part.CompositeId)) CheckCycles(part.CompositeId, all, path, errors);
        path.RemoveAt(path.Count - 1);
    }

    public static HudColor? ParseColor(string? text) =>
        !string.IsNullOrWhiteSpace(text) && HudUnitRecord.TryParseColor(text, out var c) ? c : null;

    private static string? ColorText(HudColor? color) => color is { } c
        ? c.A == 255 ? $"#{c.R:X2}{c.G:X2}{c.B:X2}" : $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}"
        : null;

    private static HudUnit BuildChild(HudUnit group, HudCompositePart part)
    {
        var child = new HudUnit
        {
            Id = group.Id + "." + part.Id,
            Source = group.Source,
            Role = part.Role,
            Primitive = part.Primitive,
            Text = part.Text,
            AnimationId = part.AnimationId,
            Visible = part.Visible,
            Color = ParseColor(part.Color),
            Placement = new HudUnitPlacement
            {
                Anchor = HudAnchor.Center,
                OffsetXDeg = part.OffsetXDeg,
                OffsetYDeg = part.OffsetYDeg,
                Scale = part.Scale <= 0 ? 1 : part.Scale,
            },
            Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase),
        };
        foreach (var pair in part.Data) child.Data[pair.Key] = HudValue.FromText(pair.Value);
        return child;
    }

    /// <summary>Copies a raw template child, substituting {{param}} in data values and text.
    /// Color is static (use data color/fillColor/... for parameterised colours).</summary>
    public static HudUnit ResolveChild(HudUnit child, IReadOnlyDictionary<string, string>? parameters)
    {
        var data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in child.Data)
            data[pair.Key] = HudValue.FromText(Substitute(pair.Value.AsText(), parameters));
        // Deep-copy children (and placement) per resolved instance. HudProjectRenderer's
        // ApplyPlacement now mutates fresh units in place (offset/scale/style); sharing the
        // template's children list here would let one composite instance transform another.
        var placement = child.Placement;
        var children = new List<HudUnit>(child.Children.Count);
        foreach (var grandChild in child.Children) children.Add(ResolveChild(grandChild, parameters));
        return new HudUnit
        {
            Id = child.Id, Source = child.Source, Role = child.Role, Primitive = child.Primitive,
            Placement = new HudUnitPlacement
            {
                Anchor = placement.Anchor, OffsetXDeg = placement.OffsetXDeg, OffsetYDeg = placement.OffsetYDeg,
                Scale = placement.Scale, WidthDeg = placement.WidthDeg, HeightDeg = placement.HeightDeg,
                VisibleInAim = placement.VisibleInAim, AimOffsetXDeg = placement.AimOffsetXDeg,
                AimOffsetYDeg = placement.AimOffsetYDeg, AimScale = placement.AimScale,
            },
            Text = Substitute(child.Text, parameters),
            StyleId = child.StyleId, AnimationId = child.AnimationId, Visible = child.Visible,
            Color = child.Color, Data = data, Children = children,
        };
    }

    /// <summary>
    /// Expands <paramref name="def"/> into group.Children; group itself stays a Group unit.
    /// Children keep the definition's templates in data/text; effective parameter values live on
    /// the group (compositeParams = all effective values for runtime; compositeParamOverrides = the
    /// explicit subset, so new defaults still reach instances that never overrode a param).
    /// </summary>
    private static HudCompositeDef? FindIn(IReadOnlyList<HudCompositeDef>? catalog, string id) =>
        catalog?.FirstOrDefault(d => string.Equals(d.Id, id, StringComparison.OrdinalIgnoreCase));

    public static void ApplyDefinition(HudCompositeDef def, HudUnit group, IReadOnlyDictionary<string, string>? overrides = null,
        IReadOnlyList<HudCompositeDef>? catalog = null, int depth = 0)
    {
        group.Primitive = HudUnitPrimitive.Group;
        group.Data[IdKey] = HudValue.FromText(def.Id);
        group.Data[VersionKey] = HudValue.FromText(def.Version);
        group.Data[NameKey] = HudValue.FromText(def.Name);
        group.Data[NamespaceKey] = HudValue.FromText(def.Namespace);
        var explicitMap = overrides is not null
            ? NormalizeOverrides(def, overrides)
            : NormalizeOverrides(def, ReadExplicitParams(group));
        var effective = DefaultParams(def);
        foreach (var pair in explicitMap) effective[pair.Key] = pair.Value;
        group.Data[ParamsKey] = HudValue.FromText(ToParamJson(effective));
        group.Data[ParamOverridesKey] = HudValue.FromText(ToParamJson(explicitMap));
        group.Children.Clear();
        if (depth > 8) return;
        var parts = string.IsNullOrWhiteSpace(def.Generator)
            ? def.Parts
            : HudCompositeGenerators.Expand(def.Generator, def, effective);
        foreach (var part in parts)
        {
            if (!string.IsNullOrWhiteSpace(part.CompositeId))
            {
                var nested = FindIn(catalog, part.CompositeId);
                if (nested is null) continue;
                var nestedGroup = CreateInstance(nested, group.Id + "." + part.Id,
                    new HudUnitPlacement
                    {
                        Anchor = HudAnchor.Center, OffsetXDeg = part.OffsetXDeg, OffsetYDeg = part.OffsetYDeg,
                        Scale = part.Scale <= 0 ? 1 : part.Scale,
                    }, group.Source, part.ParamOverrides, catalog, depth + 1);
                nestedGroup.Role = part.Role;
                nestedGroup.Visible = part.Visible;
                nestedGroup.AnimationId = part.AnimationId;
                ApplyOverrides(nestedGroup, part.OverridesJson, catalog);
                group.Children.Add(nestedGroup);
            }
            else
            {
                group.Children.Add(BuildChild(group, part));
            }
        }
    }

    public static HudUnit CreateInstance(HudCompositeDef def, string id, HudUnitPlacement placement, string source = "editor",
        IReadOnlyDictionary<string, string>? overrides = null, IReadOnlyList<HudCompositeDef>? catalog = null, int depth = 0)
    {
        var group = new HudUnit
        {
            Id = id,
            Source = source,
            Role = HudUnitRole.Decoration,
            Primitive = HudUnitPrimitive.Group,
            Placement = placement,
        };
        ApplyDefinition(def, group, overrides, catalog, depth);
        return group;
    }

    /// <summary>
    /// Builds a definition from a unit: a Group's children become parts (same-anchor children are exact;
    /// mixed anchors use a 1280x720 reference canvas for the anchor delta); a basic unit becomes a
    /// single-part definition. Existing composite Groups keep their local offsets as-is.
    /// </summary>
    public static HudCompositeDef CaptureDefinition(HudUnit unit, string id, string name, string version,
        string author, string description, string ns = NamespaceUser, IReadOnlyList<HudCompositeDef>? catalog = null)
    {
        const double refW = 1280, refH = 720, pxPerDeg = 16;
        var def = new HudCompositeDef
        {
            Id = id, Namespace = ns, Name = string.IsNullOrWhiteSpace(name) ? unit.Id : name,
            Version = string.IsNullOrWhiteSpace(version) ? "1.0" : version,
            Author = author ?? "", Description = description ?? "",
        };
        var wasComposite = IsComposite(unit);
        if (unit.Primitive == HudUnitPrimitive.Group)
        {
            var g = unit.Placement;
            var (gxf, gyf) = Fraction(g.Anchor);
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var index = 0;
            foreach (var child in unit.Children)
            {
                var c = child.Placement;
                double dx, dy;
                double legacyScale = 0;
                if (!wasComposite && child.Data.TryGetValue("element.offsetX", out var elx)
                    && child.Data.TryGetValue("element.offsetY", out var ely))
                {
                    // Legacy custom-module adapter stores element-local offsets in data; keep them
                    // as part-local offsets so migrated parts don't all collapse to the origin.
                    dx = elx.AsNumber();
                    dy = ely.AsNumber();
                    if (child.Data.TryGetValue("element.scale", out var esc) && esc.AsNumber() > 0)
                        legacyScale = esc.AsNumber();
                }
                else if (wasComposite || c.Anchor == g.Anchor)
                {
                    dx = c.OffsetXDeg - (wasComposite ? 0 : g.OffsetXDeg);
                    dy = c.OffsetYDeg - (wasComposite ? 0 : g.OffsetYDeg);
                }
                else
                {
                    var (cxf, cyf) = Fraction(c.Anchor);
                    dx = (cxf - gxf) * refW / pxPerDeg + c.OffsetXDeg - g.OffsetXDeg;
                    dy = (cyf - gyf) * refH / pxPerDeg + c.OffsetYDeg - g.OffsetYDeg;
                }
                index++;
                var baseId = child.Id.StartsWith(unit.Id + ".", StringComparison.Ordinal)
                    ? child.Id[(unit.Id.Length + 1)..] : "part" + index;
                if (string.IsNullOrWhiteSpace(baseId)) baseId = "part" + index;
                var partId = baseId;
                var n = 2;
                while (!used.Add(partId)) partId = baseId + "_" + n++;
                if (HudCompositeStore.IsComposite(child))
                {
                    var nestedId = GetCompositeId(child)!;
                    var nestedDef = FindIn(catalog, nestedId);
                    def.Parts.Add(new HudCompositePart
                    {
                        Id = partId, Role = child.Role, Primitive = HudUnitPrimitive.Group, CompositeId = nestedId,
                        ParamOverrides = new Dictionary<string, string>(ReadExplicitParams(child), StringComparer.OrdinalIgnoreCase),
                        OverridesJson = nestedDef is null ? null : CaptureOverrides(nestedDef, child, catalog),
                    OffsetXDeg = dx, OffsetYDeg = dy,
                    Scale = (legacyScale > 0 ? legacyScale : c.Scale) <= 0 ? 1.0 : (legacyScale > 0 ? legacyScale : c.Scale),
                        AnimationId = child.AnimationId, Visible = child.Visible,
                    });
                }
                else
                {
                    var part = new HudCompositePart
                    {
                        Id = partId, Role = child.Role, Primitive = child.Primitive, Text = child.Text,
                        OffsetXDeg = dx, OffsetYDeg = dy,
                        Scale = (legacyScale > 0 ? legacyScale : c.Scale) <= 0 ? 1.0 : (legacyScale > 0 ? legacyScale : c.Scale),
                        Color = ColorText(child.Color), AnimationId = child.AnimationId, Visible = child.Visible,
                        Data = child.Data.ToDictionary(p => p.Key, p => p.Value.AsText(), StringComparer.OrdinalIgnoreCase),
                    };
                    def.Parts.Add(part);
                }
            }
        }
        else
        {
            def.Parts.Add(new HudCompositePart
            {
                Id = "part1", Role = unit.Role, Primitive = unit.Primitive, Text = unit.Text,
                OffsetXDeg = 0, OffsetYDeg = 0, Scale = 1.0, Color = ColorText(unit.Color),
                AnimationId = unit.AnimationId, Visible = unit.Visible,
                Data = unit.Data.ToDictionary(p => p.Key, p => p.Value.AsText(), StringComparer.OrdinalIgnoreCase),
            });
        }
        return def;
    }

    private static bool SameColor(HudColor? a, HudColor? b) =>
        a is null ? b is null : b is not null && a.Value.R == b.Value.R && a.Value.G == b.Value.G
            && a.Value.B == b.Value.B && a.Value.A == b.Value.A;

    /// <summary>
    /// Diffs an instance's current children against the definition resolved with the instance's
    /// effective params. Used when a definition is updated so other instances keep their
    /// per-part edits (instance-level overrides). Returns null when nothing was overridden.
    /// </summary>
    public static string? CaptureOverrides(HudCompositeDef def, HudUnit group, IReadOnlyList<HudCompositeDef>? catalog = null)
    {
        if (group.Children.Count == 0) return null;
        var effective = ReadEffectiveParams(group);
        if (effective.Count == 0)
        {
            effective = DefaultParams(def);
            foreach (var pair in ReadExplicitParams(group)) effective[pair.Key] = pair.Value;
        }
        var overrides = new JsonObject();
        foreach (var part in def.Parts)
        {
            var actual = group.Children.FirstOrDefault(c => string.Equals(c.Id, group.Id + "." + part.Id, StringComparison.Ordinal));
            if (actual is null) continue;
            if (!string.IsNullOrWhiteSpace(part.CompositeId))
            {
                var no = new JsonObject();
                if (actual.Role != part.Role) no["role"] = actual.Role.ToString();
                if (actual.Visible != part.Visible) no["visible"] = actual.Visible;
                if (actual.AnimationId != part.AnimationId) no["animationId"] = actual.AnimationId;
                if (Math.Abs(actual.Placement.OffsetXDeg - part.OffsetXDeg) > 1e-6) no["offsetXDeg"] = actual.Placement.OffsetXDeg;
                if (Math.Abs(actual.Placement.OffsetYDeg - part.OffsetYDeg) > 1e-6) no["offsetYDeg"] = actual.Placement.OffsetYDeg;
                if (Math.Abs(actual.Placement.Scale - (part.Scale <= 0 ? 1 : part.Scale)) > 1e-6) no["scale"] = actual.Placement.Scale;
                var nestedDef = FindIn(catalog, part.CompositeId);
                if (nestedDef is not null)
                {
                    var nestedOverrides = CaptureOverrides(nestedDef, actual, catalog);
                    if (nestedOverrides is not null) no["nestedOverrides"] = nestedOverrides;
                }
                if (no.Count > 0) overrides[part.Id] = no;
                continue;
            }
            var expected = ResolveChild(BuildChild(group, part), effective);
            var o = new JsonObject();
            if (!string.Equals(actual.Text, expected.Text, StringComparison.Ordinal)) o["text"] = actual.Text;
            if (actual.Visible != expected.Visible) o["visible"] = actual.Visible;
            if (actual.AnimationId != expected.AnimationId) o["animationId"] = actual.AnimationId;
            if (actual.Role != expected.Role) o["role"] = actual.Role.ToString();
            if (actual.Primitive != expected.Primitive) o["primitive"] = actual.Primitive.ToString();
            if (Math.Abs(actual.Placement.OffsetXDeg - expected.Placement.OffsetXDeg) > 1e-6)
                o["offsetXDeg"] = actual.Placement.OffsetXDeg;
            if (Math.Abs(actual.Placement.OffsetYDeg - expected.Placement.OffsetYDeg) > 1e-6)
                o["offsetYDeg"] = actual.Placement.OffsetYDeg;
            if (Math.Abs(actual.Placement.Scale - expected.Placement.Scale) > 1e-6)
                o["scale"] = actual.Placement.Scale;
            if (!SameColor(actual.Color, expected.Color))
                o["color"] = actual.Color is { } ac ? JsonValue.Create(ColorText(ac)) : null;
            var data = new JsonObject();
            var dataChanged = false;
            foreach (var key in expected.Data.Keys.Union(actual.Data.Keys, StringComparer.OrdinalIgnoreCase))
            {
                var expectedValue = expected.Data.TryGetValue(key, out var ev) ? ev.AsText() : null;
                var actualValue = actual.Data.TryGetValue(key, out var av) ? av.AsText() : null;
                if (string.Equals(expectedValue, actualValue, StringComparison.Ordinal)) continue;
                data[key] = actualValue is null ? null : JsonValue.Create(actualValue);
                dataChanged = true;
            }
            if (dataChanged) o["data"] = data;
            if (o.Count > 0) overrides[part.Id] = o;
        }
        return overrides.Count == 0 ? null : overrides.ToJsonString();
    }

    /// <summary>Re-applies overrides captured by <see cref="CaptureOverrides"/> after a definition refresh.</summary>
    public static void ApplyOverrides(HudUnit group, string? json, IReadOnlyList<HudCompositeDef>? catalog = null)
    {
        if (string.IsNullOrWhiteSpace(json)) return;
        try
        {
            if (JsonNode.Parse(json) is not JsonObject root) return;
            foreach (var pair in root)
            {
                if (pair.Value is not JsonObject o) continue;
                var child = group.Children.FirstOrDefault(c =>
                    string.Equals(c.Id, group.Id + "." + pair.Key, StringComparison.Ordinal));
                if (child is null) continue;
                if (o.TryGetPropertyValue("text", out var textNode) && textNode is JsonValue tv)
                    child.Text = tv.GetValue<string>();
                if (o.TryGetPropertyValue("visible", out var visNode) && visNode is JsonValue vv)
                    child.Visible = vv.GetValue<bool>();
                if (o.TryGetPropertyValue("animationId", out var animNode) && animNode is JsonValue an)
                    child.AnimationId = an.GetValue<string>();
                if (o.TryGetPropertyValue("role", out var roleNode) && roleNode is JsonValue rn
                    && Enum.TryParse<HudUnitRole>(rn.GetValue<string>(), out var role)) child.Role = role;
                if (o.TryGetPropertyValue("primitive", out var primNode) && primNode is JsonValue pn
                    && Enum.TryParse<HudUnitPrimitive>(pn.GetValue<string>(), out var prim)) child.Primitive = prim;
                if (o.TryGetPropertyValue("offsetXDeg", out var oxNode) && oxNode is JsonValue ox)
                    child.Placement = WithPlacement(child.Placement, ox.GetValue<double>(), null, null);
                if (o.TryGetPropertyValue("offsetYDeg", out var oyNode) && oyNode is JsonValue oy)
                    child.Placement = WithPlacement(child.Placement, null, oy.GetValue<double>(), null);
                if (o.TryGetPropertyValue("scale", out var scaleNode) && scaleNode is JsonValue sn)
                    child.Placement = WithPlacement(child.Placement, null, null, sn.GetValue<double>());
                if (o.ContainsKey("color"))
                {
                    var colorNode = o["color"];
                    child.Color = colorNode is JsonValue cv ? ParseColor(cv.GetValue<string>()) : null;
                }
                if (o.TryGetPropertyValue("data", out var dataNode) && dataNode is JsonObject d)
                {
                    foreach (var dp in d)
                    {
                        if (dp.Value is null) child.Data.Remove(dp.Key);
                        else if (dp.Value is JsonValue dv) child.Data[dp.Key] = HudValue.FromText(dv.GetValue<string>());
                    }
                }
                if (o.TryGetPropertyValue("nestedOverrides", out var nestedNode) && nestedNode is JsonValue nv)
                    ApplyOverrides(child, nv.GetValue<string>(), catalog);
            }
        }
        catch { /* overrides are best-effort; never break loading */ }
    }

    private static HudUnitPlacement WithPlacement(HudUnitPlacement p, double? ox, double? oy, double? scale) => new()
    {
        Anchor = p.Anchor, OffsetXDeg = ox ?? p.OffsetXDeg, OffsetYDeg = oy ?? p.OffsetYDeg,
        Scale = scale ?? p.Scale, WidthDeg = p.WidthDeg, HeightDeg = p.HeightDeg,
        VisibleInAim = p.VisibleInAim, AimOffsetXDeg = p.AimOffsetXDeg, AimOffsetYDeg = p.AimOffsetYDeg,
        AimScale = p.AimScale,
    };

    private static readonly Regex CompositeIdRef = new("\"compositeId\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.Compiled);

    /// <summary>Finds all compositeId values referenced by serialized project/unit documents.</summary>
    public static HashSet<string> CollectReferencedIds(IEnumerable<string> jsonTexts)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var text in jsonTexts)
        {
            if (string.IsNullOrEmpty(text) || !text.Contains("compositeId", StringComparison.Ordinal)) continue;
            foreach (Match m in CompositeIdRef.Matches(text))
            {
                var raw = m.Groups[1].Value;
                try
                {
                    var unescaped = JsonSerializer.Deserialize<string>("\"" + raw + "\"");
                    if (!string.IsNullOrWhiteSpace(unescaped)) ids.Add(unescaped);
                }
                catch { if (!string.IsNullOrWhiteSpace(raw)) ids.Add(raw); }
            }
        }
        return ids;
    }

    /// <summary>
    /// Dependency closure of non-official definitions referenced by root documents (plus nested
    /// refs of included definitions). Official definitions are code-built and never packaged.
    /// </summary>
    public static List<HudCompositeDef> Closure(HudCompositeFile file, IEnumerable<string> rootTexts)
    {
        var all = new Dictionary<string, HudCompositeDef>(StringComparer.OrdinalIgnoreCase);
        foreach (var d in file.Composites)
            if (!d.IsOfficial && !string.IsNullOrWhiteSpace(d.Id)) all[d.Id] = d;
        var result = new List<HudCompositeDef>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Visit(string id, int depth)
        {
            if (depth > 10 || !seen.Add(id) || !all.TryGetValue(id, out var def)) return;
            result.Add(def);
            foreach (var part in def.Parts)
                if (!string.IsNullOrWhiteSpace(part.CompositeId)) Visit(part.CompositeId, depth + 1);
        }
        foreach (var id in CollectReferencedIds(rootTexts)) Visit(id, 0);
        // Stable file order.
        var order = file.Composites.Select((d, i) => (d.Id, i)).ToDictionary(x => x.Id, x => x.i, StringComparer.OrdinalIgnoreCase);
        result.Sort((a, b) => (order.TryGetValue(a.Id, out var ia) ? ia : int.MaxValue)
            .CompareTo(order.TryGetValue(b.Id, out var ib) ? ib : int.MaxValue));
        return result;
    }

    /// <summary>Serialized filtered hud-composites.json for a package, or null when nothing is referenced.</summary>
    public static string? BuildClosureJson(HudCompositeFile file, IEnumerable<string> rootTexts)
    {
        var closure = Closure(file, rootTexts);
        if (closure.Count == 0) return null;
        return new HudCompositeFile { SchemaVersion = file.SchemaVersion, Composites = closure }.ToJson();
    }

    /// <summary>Makes a fresh user composite id from a display name.</summary>
    public static string NewUserId(string name)
    {
        var slug = new string((name ?? "").Trim().ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray());
        slug = string.Join('-', slug.Split('-', StringSplitOptions.RemoveEmptyEntries));
        if (slug.Length > 24) slug = slug[..24];
        if (slug.Length == 0) slug = "composite";
        return "user." + slug + "." + Guid.NewGuid().ToString("N")[..6];
    }

    /// <summary>Materializes a generator definition into an editable static definition using default params.</summary>
    public static HudCompositeDef MaterializeGenerator(HudCompositeDef def)
    {
        if (string.IsNullOrWhiteSpace(def.Generator)) return def;
        def.Parts = HudCompositeGenerators.Expand(def.Generator, def, DefaultParams(def));
        def.Generator = "";
        return def;
    }

    /// <summary>Deep copy of a definition under a new id/name (used by import rename and "copy as my composite").</summary>
    public static HudCompositeDef CloneDefinition(HudCompositeDef def, string newId, string newName,
        string ns = NamespaceUser)
    {
        var copy = HudCompositeFile.FromJson(new HudCompositeFile { Composites = { def } }.ToJson())!.Composites[0];
        copy.Id = newId;
        copy.Name = newName;
        copy.Namespace = ns;
        return copy;
    }
}
