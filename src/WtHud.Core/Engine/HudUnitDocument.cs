// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Text.Json;
using System.Text.Json.Serialization;
using WtHud.Customization;
using WtHud.Hud;

namespace WtHud.Engine;

/// <summary>Serializable engine document used by the editor and future user-defined features.</summary>
public sealed class HudUnitDocument
{
    public int SchemaVersion { get; set; } = 1;
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Author { get; set; } = "";
    public string Version { get; set; } = "1.0";
    public string Description { get; set; } = "";
    public List<HudUnitRecord> Units { get; set; } = new();

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    public static HudUnitDocument FromUnits(IEnumerable<HudUnit> units) => new()
    {
        Units = units.Select(HudUnitRecord.From).ToList(),
    };

    public IReadOnlyList<HudUnit> ToUnits() => Units.Select(u => u.ToUnit()).ToList();

    /// <summary>Structural and expression validation used before installing a package.</summary>
    public IReadOnlyList<string> Validate(IReadOnlyCollection<string>? extraFields = null)
    {
        var errors = new List<string>();
        if (SchemaVersion != 1) errors.Add("unsupported schemaVersion: " + SchemaVersion);
        if (Units.Count > 1024) errors.Add("too many units: " + Units.Count);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        // Runtime alert/status booleans (alert_terrain_impact, alert_pullup, ...) and clock
        // variables are always valid expression fields for custom units, independent of what
        // user variables happen to exist in hud-variables.json.
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (extraFields is not null)
            foreach (var field in extraFields) allowed.Add(field);
        foreach (var name in HudRuntimeVariables.Names) allowed.Add(name);
        foreach (var name in HudClockVariables.Create().Keys) allowed.Add(name);
        foreach (var unit in Units) ValidateUnit(unit, 0, ids, errors, allowed);
        return errors;
    }

    private static void ValidateUnit(HudUnitRecord unit, int depth, HashSet<string> ids,
                                     List<string> errors, IReadOnlyCollection<string>? extraFields)
    {
        if (depth > 12) errors.Add("unit nesting too deep: " + unit.Id);
        if (string.IsNullOrWhiteSpace(unit.Id)) errors.Add("unit id is empty");
        else if (!ids.Add(unit.Id)) errors.Add("duplicate unit id: " + unit.Id);
        if (unit.Children.Count > 512) errors.Add("too many children on " + unit.Id);
        if (!string.IsNullOrWhiteSpace(unit.Color) && !HudUnitRecord.TryParseColor(unit.Color, out _))
            errors.Add(unit.Id + ": invalid color: " + unit.Color);
        foreach (var key in new[]
                 {
                     "textExpression", "valueExpression", "offsetXExpression", "offsetYExpression",
                     "scaleExpression", "visibleExpression", "colorExpression", "rotationExpression",
                     "directionExpression", "labelExpression",
                     "animationGate", "animationCondition",
                     "animationSpeedExpression", "animationSteadyExpression",
                 })
        {
            if (!unit.Data.TryGetValue(key, out var expression) || string.IsNullOrWhiteSpace(expression))
                continue;
            // Composite template children keep {{param}} placeholders until render time; the
            // resolved expression is validated per-instance in the runtime evaluator and the
            // composite definition is validated by HudCompositeStore.Validate.
            if (HudCompositeStore.HasTemplate(expression)) continue;
            try
            {
                HudExpression.CompileCached(expression, extraFields);
            }
            catch (HudExpressionException ex)
            {
                errors.Add(unit.Id + "." + key + ": " + ex.Message);
            }
        }
        if (unit.Animation is { } anim)
        {
            foreach (var (key, expression) in new[]
                     {
                         ("animation.gate", anim.Gate), ("animation.freeze", anim.Freeze),
                         ("animation.speedExpression", anim.SpeedExpression),
                         ("animation.condition", anim.Condition),
                         ("animation.trigger", anim.Trigger),
                     })
            {
                if (string.IsNullOrWhiteSpace(expression)) continue;
                try { HudExpression.CompileCached(expression, extraFields); }
                catch (HudExpressionException ex) { errors.Add(unit.Id + "." + key + ": " + ex.Message); }
            }
            if (anim.Tracks is { Count: > 0 })
            {
                foreach (var track in anim.Tracks)
                {
                    if (!new[] { "opacity", "offsetX", "offsetY", "scale" }.Contains(track.Channel ?? "", StringComparer.OrdinalIgnoreCase))
                        errors.Add(unit.Id + ": unknown animation channel " + track.Channel);
                    double last = double.NegativeInfinity;
                    for (var i = 0; i < track.Keys.Count; i++)
                    {
                        var key = track.Keys[i];
                        if (!double.IsFinite(key.Time) || key.Time < 0 || key.Time < last)
                            errors.Add(unit.Id + ": animation key " + i + " has invalid time");
                        last = key.Time;
                        if (!double.IsFinite(key.Value))
                            errors.Add(unit.Id + ": animation key " + i + " has invalid value");
                    }
                }
            }
            if (!string.IsNullOrWhiteSpace(anim.Loop)
                && !anim.Loop.Equals("loop", StringComparison.OrdinalIgnoreCase)
                && !anim.Loop.Equals("once", StringComparison.OrdinalIgnoreCase))
                errors.Add(unit.Id + ": unknown animation loop " + anim.Loop);
            if (anim.States is { Count: > 0 } states)
            {
                var stateIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var state in states)
                {
                    if (string.IsNullOrWhiteSpace(state.Id) || !stateIds.Add(state.Id))
                        errors.Add(unit.Id + ": duplicate/empty animation state id " + state.Id);
                    if (string.IsNullOrWhiteSpace(state.Condition))
                        errors.Add(unit.Id + ": animation state " + state.Id + " has empty condition");
                    else
                    {
                        try { HudExpression.CompileCached(state.Condition, extraFields); }
                        catch (HudExpressionException ex) { errors.Add(unit.Id + ".state[" + state.Id + "]: " + ex.Message); }
                    }
                    if (state.Animation.Gate is { Length: > 0 } g)
                        try { HudExpression.CompileCached(g, extraFields); }
                        catch (HudExpressionException ex) { errors.Add(unit.Id + ".state[" + state.Id + "].gate: " + ex.Message); }
                }
            }
        }
        foreach (var child in unit.Children) ValidateUnit(child, depth + 1, ids, errors, extraFields);
    }

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    public static HudUnitDocument? FromJson(string json) =>
        JsonSerializer.Deserialize<HudUnitDocument>(json, Options);

    public void Save(string path) => File.WriteAllText(path, ToJson());

    public static HudUnitDocument? Load(string path) =>
        File.Exists(path) ? FromJson(File.ReadAllText(path)) : null;
}

public sealed class HudUnitRecord
{
    public string Id { get; set; } = "";
    public string Source { get; set; } = "";
    public HudUnitRole Role { get; set; }
    public HudUnitPrimitive Primitive { get; set; }
    public HudUnitPlacementRecord Placement { get; set; } = new();
    public string Text { get; set; } = "";
    public string StyleId { get; set; } = "";
    public string AnimationId { get; set; } = "";
    /// <summary>v1.0.3 inline animation clip (optional; takes precedence over AnimationId). Omitted when null.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public HudAnimationSpec? Animation { get; set; }
    public bool Visible { get; set; } = true;
    public string? Color { get; set; }
    public Dictionary<string, string> Data { get; set; } = new();
    public List<HudUnitRecord> Children { get; set; } = new();

    public static HudUnitRecord From(HudUnit unit) => new()
    {
        Id = unit.Id,
        Source = unit.Source,
        Role = unit.Role,
        Primitive = unit.Primitive,
        Placement = HudUnitPlacementRecord.From(unit.Placement),
        Text = unit.Text,
        StyleId = unit.StyleId,
        AnimationId = unit.AnimationId,
        Animation = unit.Animation,
        Visible = unit.Visible,
        Color = unit.Color is { } color
            ? color.A == 255
                ? $"#{color.R:X2}{color.G:X2}{color.B:X2}"
                : $"#{color.A:X2}{color.R:X2}{color.G:X2}{color.B:X2}"
            : null,
        Data = unit.Data.ToDictionary(p => p.Key, p => p.Value.AsText(), StringComparer.OrdinalIgnoreCase),
        Children = unit.Children.Select(From).ToList(),
    };

    public static bool TryParseColor(string? text, out HudColor color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var valueText = text.Trim();
        if (valueText.StartsWith('#')) valueText = valueText[1..];
        if (valueText.Length is not (6 or 8)) return false;
        if (!uint.TryParse(valueText, System.Globalization.NumberStyles.HexNumber, null, out var value))
            return false;
        color = new HudColor((byte)(value >> 16), (byte)(value >> 8), (byte)value,
            valueText.Length == 8 ? (byte)(value >> 24) : (byte)255);
        return true;
    }

    public HudUnit ToUnit()
    {
        var unit = new HudUnit
        {
            Id = Id,
            Source = Source,
            Role = Role,
            Primitive = Primitive,
            Placement = Placement.ToPlacement(),
            Text = Text,
            StyleId = StyleId,
            AnimationId = AnimationId,
            Animation = Animation,
            Visible = Visible,
            Color = TryParseColor(Color, out var parsedColor) ? parsedColor : null,
        };
        foreach (var pair in Data)
            unit.Data[pair.Key] = HudValue.FromText(pair.Value);
        foreach (var child in Children) unit.Children.Add(child.ToUnit());
        return unit;
    }
}

public sealed class HudUnitPlacementRecord
{
    public HudAnchor Anchor { get; set; } = HudAnchor.Center;
    public double OffsetXDeg { get; set; }
    public double OffsetYDeg { get; set; }
    public double Scale { get; set; } = 1;
    public double WidthDeg { get; set; }
    public double HeightDeg { get; set; }
    public bool VisibleInAim { get; set; } = true;
    public double AimOffsetXDeg { get; set; }
    public double AimOffsetYDeg { get; set; }
    public double AimScale { get; set; } = 1;

    public static HudUnitPlacementRecord From(HudUnitPlacement p) => new()
    {
        Anchor = p.Anchor,
        OffsetXDeg = p.OffsetXDeg,
        OffsetYDeg = p.OffsetYDeg,
        Scale = p.Scale,
        WidthDeg = p.WidthDeg,
        HeightDeg = p.HeightDeg,
        VisibleInAim = p.VisibleInAim,
        AimOffsetXDeg = p.AimOffsetXDeg,
        AimOffsetYDeg = p.AimOffsetYDeg,
        AimScale = p.AimScale,
    };

    public HudUnitPlacement ToPlacement() => new()
    {
        Anchor = Anchor,
        OffsetXDeg = OffsetXDeg,
        OffsetYDeg = OffsetYDeg,
        Scale = Scale,
        WidthDeg = WidthDeg,
        HeightDeg = HeightDeg,
        VisibleInAim = VisibleInAim,
        AimOffsetXDeg = AimOffsetXDeg,
        AimOffsetYDeg = AimOffsetYDeg,
        AimScale = AimScale,
    };
}
