using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using WtHud.Engine;

namespace WtHud.Mcp;

/// <summary>Manages draft folders and their project files. Never writes to the active data directory.</summary>
internal sealed class DraftStore
{
    private readonly McpOptions _options;
    public DraftStore(McpOptions options) { _options = options; }

    public string Root => _options.DraftsDir;
    public string DataDir => _options.DataDir;
    public string StylesDir => _options.StylesDir;

    private static readonly string[] CoreFiles =
    {
        HudProjectFiles.LayoutFileName, HudProjectFiles.ModulesFileName, HudProjectFiles.ColorFileName,
    };

    public static string FormatFor(string file) => file switch
    {
        "layout" => HudProjectFiles.ShellFormatLayout,
        "modules" => HudProjectFiles.ShellFormatModules,
        "color" => HudProjectFiles.ShellFormatColor,
        _ => throw new McpToolException("file must be one of: layout, modules, color"),
    };

    public static string FileNameFor(string file) => file switch
    {
        "layout" => HudProjectFiles.LayoutFileName,
        "modules" => HudProjectFiles.ModulesFileName,
        "color" => HudProjectFiles.ColorFileName,
        _ => throw new McpToolException("file must be one of: layout, modules, color"),
    };

    public string NormalizeId(string? id)
    {
        id = (id ?? "").Trim();
        if (id.Length == 0 || id.Length > 64 || !System.Text.RegularExpressions.Regex.IsMatch(id, "^[A-Za-z0-9][A-Za-z0-9._-]*$"))
            throw new McpToolException("draftId 无效（只允许字母、数字、点、下划线、连字符，1-64 字符）");
        var dir = Path.GetFullPath(Path.Combine(_options.DraftsDir, id));
        var root = Path.GetFullPath(_options.DraftsDir);
        if (!dir.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new McpToolException("draftId 越界");
        return id;
    }

    public string DirOf(string? id) => Path.Combine(_options.DraftsDir, NormalizeId(id));
    public bool Exists(string? id) => Directory.Exists(DirOf(id));

    public string RequireDir(string? id)
    {
        var dir = DirOf(id);
        if (!Directory.Exists(dir)) throw new McpToolException($"找不到草稿: {id}。先用 list_drafts 或 create_draft。");
        return dir;
    }

    public string NewId(string? name)
    {
        Directory.CreateDirectory(_options.DraftsDir);
        var stem = "draft";
        if (!string.IsNullOrWhiteSpace(name))
        {
            var sb = new StringBuilder();
            foreach (var ch in name.Trim().ToLowerInvariant())
            {
                if (char.IsAsciiLetterOrDigit(ch)) sb.Append(ch);
                else if (ch is '-' or '_' or ' ') sb.Append('-');
            }
            var slug = sb.ToString().Trim('-');
            if (slug.Length > 28) slug = slug[..28].Trim('-');
            if (slug.Length > 0) stem = slug;
        }
        var baseId = $"{stem}-{DateTime.Now:yyyyMMdd-HHmmss}";
        var id = baseId;
        for (var n = 2; Directory.Exists(Path.Combine(_options.DraftsDir, id)); n++) id = baseId + "-" + n;
        return id;
    }

    public string MetaPath(string dir) => Path.Combine(dir, "draft.json");

    public DraftMeta LoadMeta(string dir)
    {
        var path = MetaPath(dir);
        if (!File.Exists(path)) return new DraftMeta { Id = Path.GetFileName(dir) };
        try
        {
            return JsonSerializer.Deserialize<DraftMeta>(File.ReadAllText(path), JsonDefaults.Indented) ?? new DraftMeta();
        }
        catch
        {
            return new DraftMeta { Id = Path.GetFileName(dir) };
        }
    }

    public void SaveMeta(string dir, DraftMeta meta)
    {
        meta.UpdatedUtc = DateTime.UtcNow.ToString("O");
        File.WriteAllText(MetaPath(dir), JsonSerializer.Serialize(meta, JsonDefaults.Indented), new UTF8Encoding(false));
    }

    public static void WriteWrapped(string path, string file, JsonNode data)
    {
        var format = FormatFor(file);
        var version = data["schemaVersion"]?.GetValue<int>() ?? 2;
        if (file == "modules") version = data["schemaVersion"]?.GetValue<int>() ?? 2;
        var shell = new JsonObject
        {
            ["wthud"] = new JsonObject
            {
                ["format"] = format,
                ["version"] = version,
                ["data"] = data.DeepClone(),
            },
        };
        File.WriteAllText(path, shell.ToJsonString(JsonDefaults.Indented), new UTF8Encoding(false));
    }

    public static JsonNode ReadUnwrapped(string path)
    {
        if (!File.Exists(path)) throw new McpToolException("文件不存在: " + path);
        var node = JsonNode.Parse(File.ReadAllText(path, Encoding.UTF8))
                   ?? throw new McpToolException("文件为空: " + path);
        if (node is JsonObject obj && obj["wthud"] is JsonObject shell && shell["data"] is JsonNode data)
            return data.DeepClone();
        return node.DeepClone();
    }

    public JsonNode ReadPart(string dir, string file) => ReadUnwrapped(Path.Combine(dir, FileNameFor(file)));

    /// <summary>Write one project part, validate the whole project, and roll back on failure.</summary>
    public (List<string> Errors, List<string> Warnings) WritePart(string dir, string file, JsonNode data)
    {
        var path = Path.Combine(dir, FileNameFor(file));
        var existed = File.Exists(path);
        var old = existed ? File.ReadAllBytes(path) : null;
        try
        {
            WriteWrapped(path, file, data);
            var project = HudProjectStore.Load(dir, false);
            var errors = ValidateProject(project);
            if (errors.Count > 0)
            {
                Restore(path, existed, old);
                return (errors, project.Warnings);
            }
            var meta = LoadMeta(dir);
            SaveMeta(dir, meta);
            return (new List<string>(), project.Warnings);
        }
        catch (Exception ex)
        {
            Restore(path, existed, old);
            return (new List<string> { ex.Message }, new List<string>());
        }
    }

    private static void Restore(string path, bool existed, byte[]? old)
    {
        if (existed && old is not null) File.WriteAllBytes(path, old);
        else if (File.Exists(path)) File.Delete(path);
    }

    public List<string> ValidateDir(string dir, out List<string> warnings, out HudProject project)
    {
        project = HudProjectStore.Load(dir, false);
        warnings = project.Warnings.ToList();
        return ValidateProject(project);
    }

    /// <summary>
    /// Full MCP validation: structural errors + content policy + load problems. A project whose
    /// modules file failed to parse can otherwise look "valid" (empty modules + missing refs), so
    /// warnings/missing modules must fail the draft instead of being silently reported as OK.
    /// </summary>
    public static List<string> ValidateProject(HudProject project)
    {
        var errors = HudProjectStore.Validate(project);
        errors.AddRange(PolicyErrors(project));
        foreach (var missing in project.MissingModules)
        {
            var msg = $"缺少模块: {missing}（布局项引用的模块无法解析或不存在；请检查 modules JSON 与 placement.module）";
            if (!errors.Contains(msg)) errors.Add(msg);
        }
        foreach (var warning in project.Warnings)
        {
            var msg = "加载问题: " + warning;
            if (!errors.Contains(msg)) errors.Add(msg);
        }
        return errors;
    }

    /// <summary>Documented data keys per primitive (also merged into get_catalog). Unknown keys produce warnings, not errors.</summary>
    public static readonly Dictionary<string, string[]> KnownDataKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Text"] = new[] { "textExpression", "fontScale", "align", "fontWeight", "fontFamily", "italic", "color", "colorExpression", "visibleExpression", "offsetXExpression", "offsetYExpression", "scaleExpression", "opacity", "glow", "glowWidth", "glowAlpha", "glowLayers", "animationMode", "animationSpeed", "animationMin", "animationMax", "animationCondition", "animationGate" },
        ["Line"] = new[] { "dxDeg", "dyDeg", "lineWidth", "rotationExpression", "offsetXExpression", "offsetYExpression", "scaleExpression", "color", "colorExpression", "visibleExpression", "opacity", "glow", "glowWidth", "glowAlpha", "glowLayers" },
        ["Polyline"] = new[] { "points", "closed", "lineWidth", "rotationExpression", "offsetXExpression", "offsetYExpression", "scaleExpression", "dashDeg", "gapDeg", "filled", "color", "colorExpression", "visibleExpression", "opacity", "glow", "glowWidth", "glowAlpha", "glowLayers" },
        ["Circle"] = new[] { "radiusDeg", "lineWidth", "filled", "rotationExpression", "offsetXExpression", "offsetYExpression", "scaleExpression", "color", "colorExpression", "visibleExpression", "opacity", "glow", "glowWidth", "glowAlpha", "glowLayers" },
        ["Box"] = new[] { "halfWidthDeg", "halfHeightDeg", "lineWidth", "filled", "color", "colorExpression", "visibleExpression", "opacity", "glow", "glowWidth", "glowAlpha", "glowLayers" },
        ["Bracket"] = new[] { "halfWidthDeg", "halfHeightDeg", "lineWidth", "color", "colorExpression", "visibleExpression", "opacity", "glow", "glowWidth", "glowAlpha", "glowLayers" },
        ["Marker"] = new[] { "onTape", "direction", "color", "colorExpression", "visibleExpression", "opacity", "glow", "glowWidth", "glowAlpha", "glowLayers" },
        ["Tape"] = new[] { "orientation", "valueExpression", "value", "tickStep", "labelStep", "halfTickCount", "majorEvery", "pixelsPerUnit", "heightDeg", "min", "max", "lineWidth", "fontScale", "tickLenDeg", "majorTickLenDeg", "labelFormat", "labelGapDeg", "showUnit", "showCurrent", "showSecondary", "tickDir", "halfLengthPx", "showValueBox", "valueText", "valueBoxSide", "trendValue", "trendPxPerUnit", "trendMaxPx", "altIsRadar", "color", "colorExpression", "visibleExpression", "opacity", "glow", "glowWidth", "glowAlpha", "glowLayers" , "axisColor", "tickColor", "labelColor", "valueColor", "valueBoxColor", "trendColor", "pointerColor" },
        ["Gauge"] = new[] { "valueExpression", "value", "min", "max", "startAngle", "sweepAngle", "ticks", "radiusDeg", "lineWidth", "fontScale", "showNeedle", "showValue", "color", "colorExpression", "visibleExpression", "opacity", "glow", "glowWidth", "glowAlpha", "glowLayers" , "arcColor", "tickColor", "needleColor", "valueColor" },
        ["Arc"] = new[] { "radiusDeg", "startAngle", "sweepAngle", "lineWidth", "color", "colorExpression", "visibleExpression", "opacity", "glow", "glowWidth", "glowAlpha", "glowLayers" },
        ["ArcTape"] = new[] { "radiusDeg", "centerAngleDeg", "sweepAngleDeg", "anglePerUnitDeg", "anglePower", "valueExpression", "value", "min", "max", "wrap", "tickStep", "labelStep", "majorTickStep", "tickLenDeg", "majorTickLenDeg", "tickDirection", "labelDirection", "valueDirection", "centerMarkerDirection", "labelGapDeg", "fontScale", "labelFormat", "labelAlign", "lineWidth", "tickLineWidth", "showArc", "showTicks", "showLabels", "showValue", "valueBox", "hideCenterLabels", "valueText", "valueGapDeg", "valueFontScale", "valueBoxLineWidth", "showCenterMarker", "centerMarkerSizeDeg", "centerMarkerGapDeg", "fadeEnds", "color", "colorExpression", "visibleExpression", "opacity", "glow", "glowWidth", "glowAlpha", "glowLayers", "animationMode", "animationSpeed", "animationMin", "animationMax", "animationCondition", "animationGate" , "arcColor", "tickColor", "majorTickColor", "labelColor", "valueColor", "valueBoxColor", "centerMarkerColor" },
        ["RingTape"] = new[] { "radiusDeg", "deflectionPx", "visibleStartDeg", "visibleEndDeg", "currentAngleDeg", "valueAngleDeg", "valueOffsetX", "valueOffsetY", "anglePerUnitDeg", "valueExpression", "value", "min", "max", "wrap", "tickStep", "labelStep", "majorTickStep", "emphasisTickStep", "emphasisCount", "emphasisGapDeg", "tickLenDeg", "majorTickLenDeg", "emphasisTickLenDeg", "tickHorizontal", "tickOrientation", "tickAngleDeg", "tickDirection", "labelDirection", "valueDirection", "labelGapDeg", "labelOffsetDeg", "fontScale", "labelFormat", "labelAlign", "lineWidth", "tickLineWidth", "majorTickLineWidth", "emphasisTickLineWidth", "showSpine", "showTicks", "showLabels", "showValue", "valueBox", "hideCurrentLabel", "valueGapDeg", "valueFontScale", "valueBoxLineWidth", "perspective", "farFade", "rotationExpression", "offsetXExpression", "offsetYExpression", "scaleExpression", "color", "colorExpression", "visibleExpression", "opacity", "glow", "glowWidth", "glowAlpha", "glowLayers", "animationMode", "animationSpeed", "animationMin", "animationMax", "animationCondition", "animationGate" , "spineColor", "tickColor", "majorTickColor", "emphasisTickColor", "labelColor", "markerColor", "valueColor", "valueBoxColor" },
        ["Group"] = new[] { "color", "colorExpression", "visibleExpression", "opacity", "compositeId", "compositeVersion", "compositeName", "compositeNamespace", "compositeParams", "compositeParamOverrides", "compositeOverrides" },
        ["PlaneArrow"] = new[] { "tiltXDeg", "tiltYDeg", "tiltZDeg", "tiltRollMultiplier", "distanceDeg", "directionExpression", "directionDeg", "inward", "lengthDeg", "widthDeg", "notch", "perspectiveDeg", "filled", "lineWidth", "glow", "glowWidth", "glowAlpha", "glowLayers", "labelExpression", "labelText", "labelFontScale", "labelGapDeg", "labelBackDeg", "color", "colorExpression", "visibleExpression", "opacity", "animationMode", "animationSpeed", "animationMin", "animationMax", "animationCondition", "animationGate" , "arrowColor", "labelColor" },
        ["Bar"] = new[] { "orientation", "lengthDeg", "thicknessDeg", "valueExpression", "value", "min", "max", "fillFrom", "showFill", "showTrack", "trackColor", "trackAlpha", "borderColor", "fillColor", "fillAlpha", "lineWidth", "thresholds", "zones", "ticks", "thresholdOvershootDeg", "thresholdLineWidth", "thresholdFontScale", "thresholdLabelGapDeg", "thresholdColor", "tickLenDeg", "tickSide", "tickLineWidth", "tickFontScale", "tickColor", "showValueMarker", "valueMarkerColor", "valueMarkerWidth", "valueMarkerOvershootDeg", "showValue", "valueText", "valueFormat", "unit", "valueFontSize", "valueFontScale", "valueColor", "valueGapDeg", "valueAt", "fontScale", "color", "colorExpression", "visibleExpression", "opacity", "glow", "glowWidth", "glowAlpha", "glowLayers" },
        ["ArcBand"] = new[] { "radiusDeg", "thicknessDeg", "startAngle", "sweepAngle", "valueExpression", "value", "min", "max", "fillFrom", "showFill", "showTrack", "trackColor", "trackAlpha", "fillColor", "fillAlpha", "lineWidth", "thresholds", "zones", "ticks", "zoneAlpha", "thresholdOvershootDeg", "thresholdLineWidth", "thresholdFontScale", "thresholdLabelGapDeg", "thresholdColor", "tickLenDeg", "tickSide", "tickLineWidth", "tickFontScale", "tickColor", "showValueMarker", "valueMarkerColor", "valueMarkerWidth", "valueMarkerOvershootDeg", "showValue", "valueText", "valueFormat", "unit", "valueFontSize", "valueFontScale", "valueColor", "valueAt", "valueGapDeg", "fontScale", "color", "colorExpression", "visibleExpression", "opacity", "glow", "glowWidth", "glowAlpha", "glowLayers" },
        ["Cross"] = new[] { "sizeDeg", "style", "gapDeg", "rotationDeg", "rotationExpression", "lineWidth", "ring", "showRing", "ringRadiusDeg", "ringLineWidth", "color", "colorExpression", "visibleExpression", "opacity", "glow", "glowWidth", "glowAlpha", "glowLayers" , "ringColor" },
    };

    public static List<string> UnknownDataWarnings(HudProject project)
    {
        var warnings = new List<string>();
        void Walk(HudUnitRecord u)
        {
            var keys = KnownDataKeys.TryGetValue(u.Primitive.ToString(), out var known) ? known : Array.Empty<string>();
            foreach (var key in u.Data.Keys)
            {
                if (Array.IndexOf(keys, key) >= 0) continue;
                warnings.Add($"未知 data 键（可能被忽略）: {u.Id} [{u.Primitive}] .{key}；参考 get_catalog.dataKeysByPrimitive 或 get_guide。");
            }
            foreach (var c in u.Children) Walk(c);
        }
        foreach (var m in project.Modules.Modules.Values)
            if (m.Kind == HudModuleKinds.Units)
                foreach (var u in m.Units) Walk(u);
        return warnings;
    }

    /// <summary>MCP-level content policy: never add or enable enemy-unit positions (8111 provides own-ship telemetry; official HUD hides enemy positions).</summary>
    public static List<string> PolicyErrors(HudProject project)
    {
        var errors = new List<string>();
        var blockedModules = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "navEnemy", "navUnits" };
        foreach (var p in project.Layout.Placements)
        {
            if (p.Enabled && blockedModules.Contains(p.Module))
                errors.Add($"策略限制：不允许启用敌方/单位位置模块 {p.Module}（placement {p.Id}）。官方内置不显示敌方位置；请保持禁用或删除。");
        }
        foreach (var (mid, m) in project.Modules.Modules)
        {
            if (m.Kind == HudModuleKinds.Feature && blockedModules.Contains(m.Feature))
            {
                var enabled = project.Layout.Placements.Any(p => p.Enabled && string.Equals(p.Module, mid, StringComparison.OrdinalIgnoreCase));
                if (enabled && !errors.Any(e => e.Contains(mid, StringComparison.OrdinalIgnoreCase)))
                    errors.Add($"策略限制：不允许启用敌方/单位位置模块 {mid}。");
            }
        }
        return errors;
    }

    public static string[] StyleCoreFiles => CoreFiles;

    public string? ResolveStyleDir(string baseName)
    {
        if (string.Equals(baseName, "empty", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(baseName, "blank", StringComparison.OrdinalIgnoreCase)) return null;
        if (!Directory.Exists(_options.StylesDir)) return null;
        var wanted = baseName.Trim();
        if (wanted is "layout2" or "布局2") wanted = "布局2";
        string? dir = null;
        foreach (var d in Directory.EnumerateDirectories(_options.StylesDir))
        {
            if (string.Equals(Path.GetFileName(d), wanted, StringComparison.OrdinalIgnoreCase)) { dir = d; break; }
        }
        if (dir is null) return null;
        return CoreFiles.All(f => File.Exists(Path.Combine(dir, f))) ? dir : null;
    }

    public string? FindRuntime() => File.Exists(_options.RuntimePath) ? _options.RuntimePath : null;
}
