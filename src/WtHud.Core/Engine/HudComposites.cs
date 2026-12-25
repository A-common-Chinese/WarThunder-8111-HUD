// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Text.Json;
using System.Text.Json.Serialization;
using WtHud.Customization;
using WtHud.Hud;

namespace WtHud.Engine;

/// <summary>One stable part inside a composite definition. Offsets are relative to the composite origin (degrees).</summary>
public sealed class HudCompositePart
{
    public string Id { get; set; } = "";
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
            Description = "深色底 + 标签 + 实时数值 + 单位；数值文字可用 textExpression 换字段。",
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
                    Text = "IAS", OffsetXDeg = -2.9, OffsetYDeg = 0, Color = "#9AFFFFFF",
                    Data = { ["fontScale"] = "0.75", ["align"] = "left", ["fontWeight"] = "SemiBold" },
                },
                new HudCompositePart
                {
                    Id = "value", Role = HudUnitRole.Readout, Primitive = HudUnitPrimitive.Text,
                    Text = "000", OffsetXDeg = 0.3, OffsetYDeg = 0, Color = "#78FF96",
                    Data = { ["fontScale"] = "1.05", ["align"] = "center", ["fontWeight"] = "Bold", ["textExpression"] = "ias" },
                },
                new HudCompositePart
                {
                    Id = "unit", Role = HudUnitRole.Readout, Primitive = HudUnitPrimitive.Text,
                    Text = "KM/H", OffsetXDeg = 2.2, OffsetYDeg = 0.15, Color = "#9AFFFFFF",
                    Data = { ["fontScale"] = "0.65", ["align"] = "left" },
                },
            },
        },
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

    public static List<string> Validate(HudCompositeFile file, bool allowOfficial = true)
    {
        var errors = new List<string>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var def in file.Composites)
        {
            if (string.IsNullOrWhiteSpace(def.Id)) { errors.Add("组合图元 id 为空"); continue; }
            if (!ids.Add(def.Id)) errors.Add("组合图元 id 重复: " + def.Id);
            if (!allowOfficial && def.IsOfficial) errors.Add("用户组合图元不能使用 official 命名空间: " + def.Id);
            if (def.IsOfficial && def.Id.StartsWith("official.", StringComparison.OrdinalIgnoreCase) == false)
                errors.Add("official 组合图元 id 应以 official. 开头: " + def.Id);
            if (def.Parts.Count == 0) { errors.Add(def.Id + ": 没有部件"); continue; }
            if (def.Parts.Count > 128) errors.Add(def.Id + ": 部件过多（上限 128）");
            var partIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var part in def.Parts)
            {
                if (string.IsNullOrWhiteSpace(part.Id)) { errors.Add(def.Id + ": part id 为空"); continue; }
                if (!partIds.Add(part.Id)) errors.Add(def.Id + ": part id 重复: " + part.Id);
                if (part.Primitive == HudUnitPrimitive.Group)
                    errors.Add(def.Id + "." + part.Id + ": 组合图元暂不支持嵌套组合（part 不能是 Group）");
                if (!double.IsFinite(part.OffsetXDeg) || !double.IsFinite(part.OffsetYDeg) || !double.IsFinite(part.Scale))
                    errors.Add(def.Id + "." + part.Id + ": offset/scale 不是有限数字");
                if (!string.IsNullOrWhiteSpace(part.Color) && !HudUnitRecord.TryParseColor(part.Color, out _))
                    errors.Add(def.Id + "." + part.Id + ": 颜色格式应为 #RRGGBB 或 #AARRGGBB");
            }
        }
        return errors;
    }

    public static HudColor? ParseColor(string? text) =>
        !string.IsNullOrWhiteSpace(text) && HudUnitRecord.TryParseColor(text, out var c) ? c : null;

    private static string? ColorText(HudColor? color) => color is { } c
        ? c.A == 255 ? $"#{c.R:X2}{c.G:X2}{c.B:X2}" : $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}"
        : null;

    /// <summary>Expands <paramref name="def"/> into group.Children; group itself stays a Group unit.</summary>
    public static void ApplyDefinition(HudCompositeDef def, HudUnit group)
    {
        group.Primitive = HudUnitPrimitive.Group;
        group.Data[IdKey] = HudValue.FromText(def.Id);
        group.Data[VersionKey] = HudValue.FromText(def.Version);
        group.Data[NameKey] = HudValue.FromText(def.Name);
        group.Data[NamespaceKey] = HudValue.FromText(def.Namespace);
        group.Children.Clear();
        foreach (var part in def.Parts)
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
                    Scale = part.Scale <= 0 ? 1.0 : part.Scale,
                },
                Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase),
            };
            foreach (var pair in part.Data) child.Data[pair.Key] = HudValue.FromText(pair.Value);
            group.Children.Add(child);
        }
    }

    public static HudUnit CreateInstance(HudCompositeDef def, string id, HudUnitPlacement placement, string source = "editor")
    {
        var group = new HudUnit
        {
            Id = id,
            Source = source,
            Role = HudUnitRole.Decoration,
            Primitive = HudUnitPrimitive.Group,
            Placement = placement,
        };
        ApplyDefinition(def, group);
        return group;
    }

    /// <summary>
    /// Builds a definition from a unit: a Group's children become parts (same-anchor children are exact;
    /// mixed anchors use a 1280x720 reference canvas for the anchor delta); a basic unit becomes a
    /// single-part definition. Existing composite Groups keep their local offsets as-is.
    /// </summary>
    public static HudCompositeDef CaptureDefinition(HudUnit unit, string id, string name, string version,
        string author, string description, string ns = NamespaceUser)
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
                if (wasComposite || c.Anchor == g.Anchor)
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
                var part = new HudCompositePart
                {
                    Id = partId, Role = child.Role, Primitive = child.Primitive, Text = child.Text,
                    OffsetXDeg = dx, OffsetYDeg = dy, Scale = c.Scale <= 0 ? 1.0 : c.Scale,
                    Color = ColorText(child.Color), AnimationId = child.AnimationId, Visible = child.Visible,
                    Data = child.Data.ToDictionary(p => p.Key, p => p.Value.AsText(), StringComparer.OrdinalIgnoreCase),
                };
                def.Parts.Add(part);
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

    /// <summary>Makes a fresh user composite id from a display name.</summary>
    public static string NewUserId(string name)
    {
        var slug = new string((name ?? "").Trim().ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray());
        slug = string.Join('-', slug.Split('-', StringSplitOptions.RemoveEmptyEntries));
        if (slug.Length > 24) slug = slug[..24];
        if (slug.Length == 0) slug = "composite";
        return "user." + slug + "." + Guid.NewGuid().ToString("N")[..6];
    }
}
