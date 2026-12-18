// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3.0 or later.

using System.Text.Json.Serialization;

namespace WtHud.Bus;

/// <summary>Layout-side control declarations: scope + defaults + opt-in parent override.</summary>
public sealed class HudLayoutBusControl
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("type")] public string Type { get; set; } = "toggle";
    [JsonPropertyName("value")] public System.Text.Json.Nodes.JsonNode? Value { get; set; }
    [JsonPropertyName("default")] public System.Text.Json.Nodes.JsonNode? Default { get; set; }
    [JsonPropertyName("parent")] public string? Parent { get; set; }
    [JsonPropertyName("scope")] public string Scope { get; set; } = "project";
    [JsonPropertyName("remark")] public string? Remark { get; set; }
}

/// <summary>One HUD-target binding: control -> target (module:/unit:/layout/feature:/opt:).</summary>
public sealed class HudLayoutBusBinding
{
    /// <summary>Official semantic role (e.g. fpm, pitch_ladder, speed) resolved through the shared control layout.</summary>
    [JsonPropertyName("role")] public string? Role { get; set; }
    [JsonPropertyName("control")] public string Control { get; set; } = "";
    /// <summary>layout | module:&lt;moduleId&gt; | unit:&lt;unitIdPrefix&gt; | opt:&lt;field&gt; | feature:&lt;id&gt;.</summary>
    [JsonPropertyName("target")] public string Target { get; set; } = "";
    /// <summary>visible (only effect currently consumed by the project renderer).</summary>
    [JsonPropertyName("effect")] public string Effect { get; set; } = "visible";
    [JsonPropertyName("scope")] public string Scope { get; set; } = "project";
    [JsonPropertyName("enabled")] public bool Enabled { get; set; } = true;
}

/// <summary>
/// Stored inside hud-layout.hudlayout as "bus": exported with the project. Scope, bindings and
/// parent relations here are layout-owned and independent of MFD ids.
/// </summary>
public sealed class HudLayoutBusConfig
{
    [JsonPropertyName("schemaVersion")] public int SchemaVersion { get; set; } = 1;
    [JsonPropertyName("controls")] public List<HudLayoutBusControl> Controls { get; set; } = new();
    [JsonPropertyName("bindings")] public List<HudLayoutBusBinding> Bindings { get; set; } = new();
    /// <summary>child control id -> parent control id (parent gates child; child never changes parent).</summary>
    [JsonPropertyName("parents")] public Dictionary<string, string> Parents { get; set; } = new(StringComparer.Ordinal);
    [JsonPropertyName("remarks")] public Dictionary<string, string> Remarks { get; set; } = new(StringComparer.Ordinal);
    [JsonPropertyName("mfdPages")] public List<string> MfdPages { get; set; } = new();
}
