// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Hud;

namespace WtHud.Customization;

/// <summary>
/// 0.6 默认自定义配置。结构按定稿的四层：
/// <c>top/middle/bottom → left/center/right → leaf module → slot</c>。
/// <para>★ 默认值先只保证结构和字段完整；渲染接入后还要逐像素对齐 0.5.12。</para>
/// </summary>
public static class HudDefaults
{
    public static HudLayoutFile CreateLayout(HudConfig? cfg = null)
    {
        var layout = new HudLayoutFile
        {
            SchemaVersion = 1,
            Groups = new Dictionary<string, HudGroupDef>
            {
                ["top"] = Group(HudAnchor.TopCenter, 0, 0),
                ["middle"] = Group(HudAnchor.Center, 0, 0),
                ["bottom"] = Group(HudAnchor.BottomCenter, 0, 0),
            },
            Profiles = new List<HudProfileDef>
            {
                new() { Id = "default", Match = { "*" } },
            },
        };

        AddRegion(layout.Groups["top"], "left", 0, 0);
        AddRegion(layout.Groups["top"], "center", 0, 0);
        AddRegion(layout.Groups["top"], "right", 0, 0);
        AddRegion(layout.Groups["middle"], "left", 0, 0);
        AddRegion(layout.Groups["middle"], "center", 0, 0);
        AddRegion(layout.Groups["middle"], "right", 0, 0);
        AddRegion(layout.Groups["bottom"], "left", 0, 0);
        AddRegion(layout.Groups["bottom"], "center", 0, 0);
        AddRegion(layout.Groups["bottom"], "right", 0, 0);

        // ---- top ----
        layout.Modules["bankScale"] = Module("bankScale", HudModuleKind.AttitudeReference, "top.center",
            Slots(("source", "bank"), ("gain", "1"), ("offset", "0"), ("smoothTau", "0.08")));
        layout.Modules["heading"] = Module("heading", HudModuleKind.ScaleTape, "top.center",
            Slots(("value", "heading"), ("min", "0"), ("max", "360"), ("tick", "5")));
        layout.Modules["heading"].Slots["currentMark"] = new HudSlotDef { Type = HudSlotType.Color };
        layout.Modules["heading"].Slots["targetMark"] = new HudSlotDef { Type = HudSlotType.Color };

        // ---- middle.left ----
        var speed = Module("speedTape", HudModuleKind.ScaleTape, "middle.left",
            Slots(("value", "ias"), ("min", "0"), ("max", "1500"), ("tick", "20")));
        speed.Slots["overspeed"] = new HudSlotDef { Type = HudSlotType.Color };
    speed.Elements["accel"] = Element("accel", ("value", "0"));
        layout.Modules["speedTape"] = speed;

        // ---- middle.center ----
        layout.Modules["pitchLadder"] = Module("pitchLadder", HudModuleKind.AttitudeReference, "middle.center",
            Slots(("source", "pitch"), ("gain", "1"), ("offset", "0"), ("smoothTau", "0.08")));
        layout.Modules["horizon"] = Module("horizon", HudModuleKind.AttitudeReference, "middle.center",
            Slots(("source", "pitch"), ("gain", "1"), ("offset", "0"), ("smoothTau", "0.08")));
        layout.Modules["fpm"] = Module("fpm", HudModuleKind.AttitudeReference, "middle.center",
            Slots(("source", "pitch"), ("gain", "1"), ("offset", "0"), ("smoothTau", "0.08")));
        layout.Modules["noseRef"] = Module("noseRef", HudModuleKind.AttitudeReference, "middle.center",
            Slots(("source", "pitch"), ("gain", "1"), ("offset", "0"), ("smoothTau", "0.08")));
        layout.Modules["speedAlerts"] = Module("speedAlerts", HudModuleKind.StatusAlert, "middle.center",
            Slots(("condition", "ias > 0")));
        layout.Modules["speedAlerts"].Slots["text"] = new HudSlotDef
        {
            Type = HudSlotType.Text,
            Text = new HudTextSpec { Literal = "STALL" },
        };

        // ---- middle.right ----
        var alt = Module("altTape", HudModuleKind.ScaleTape, "middle.right",
            Slots(("value", "alt"), ("min", "0"), ("max", "20000"), ("tick", "100")));
        alt.Slots["radarAlt"] = new HudSlotDef { Type = HudSlotType.Color };
    alt.Elements["climbRate"] = Element("climbRate", ("value", "vy"));
        layout.Modules["altTape"] = alt;

        // ---- bottom.left ----
        var data = Module("dataBlock", HudModuleKind.DataTable, "bottom.left");
        data.Elements["g"] = Element("g", ("value", "ny"), label: "G");
        data.Elements["aoa"] = Element("aoa", ("value", "aoa"), label: "AOA");
        data.Elements["fuel"] = Element("fuel", ("value", "fuel"), label: "FUEL");
        data.Elements["alt"] = Element("alt", ("value", "alt"), label: "ALT");
        data.Slots["gWarn"] = new HudSlotDef { Type = HudSlotType.Color };
        data.Slots["gDanger"] = new HudSlotDef { Type = HudSlotType.Color };
        data.Slots["fuelWarn"] = new HudSlotDef { Type = HudSlotType.Color };
        data.Slots["fuelDanger"] = new HudSlotDef { Type = HudSlotType.Color };
        layout.Modules["dataBlock"] = data;

        // ---- bottom.center ----
        layout.Modules["bottomAlerts"] = Module("bottomAlerts", HudModuleKind.StatusAlert, "bottom.center",
            Slots(("condition", "false")));
        layout.Modules["bottomAlerts"].Slots["terrain"] = new HudSlotDef { Type = HudSlotType.Color };
        layout.Modules["edgeReturn"] = Module("edgeReturn", HudModuleKind.TextNotice, "bottom.center", TextSlots());
        layout.Modules["edgeReturn"].Visibility = new HudVisibilitySpec { Expression = "false" };

        // ---- bottom.right ----
        layout.Modules["navFriendly"] = Module("navFriendly", HudModuleKind.NavReadout, "bottom.right",
            TextSlots());
        layout.Modules["navEnemy"] = Module("navEnemy", HudModuleKind.NavReadout, "bottom.right",
            TextSlots());
        layout.Modules["navUnits"] = Module("navUnits", HudModuleKind.NavReadout, "bottom.right",
            TextSlots());

        // 0.6.x：把原先写死在 HudGeometry 里的动画/瞄准参数显式写入默认布局。
        // 这些值和旧常量一致，所以默认视觉不变；以后编辑器直接改这里。
        foreach (var (moduleId, parameters) in HudAnimationModuleCatalog.Parameters)
        {
            if (!layout.Modules.TryGetValue(moduleId, out var module)) continue;
            foreach (var parameter in parameters)
                module.Parameters[parameter.Key] = parameter.Default;
        }

        if (cfg is not null) MigrateOldLayout(layout, cfg);
        return layout;
    }

    private static void SetParams(HudModuleDef module, params (string Key, double Value)[] values)
    {
        foreach (var (key, value) in values) module.Parameters[key] = value;
    }

    /// <summary>按注册表创建一个空的内置模块实例；用于编辑器「添加模块」。</summary>
    public static HudModuleDef? CreateModule(string id)
    {
        var definition = HudAnimationModuleRegistry.Get(id);
        if (definition is null) return null;
        var module = new HudModuleDef
        {
            Id = definition.Id,
            Kind = definition.Kind,
            Group = definition.DefaultGroup,
        };
        foreach (var parameter in definition.Parameters)
            module.Parameters[parameter.Key] = parameter.Default;
        return module;
    }

    public static HudTextFile CreateText() => new();

    public static HudThemeFile CreateTheme() => new()
    {
        SchemaVersion = 1,
        Themes =
        {
            ["default"] = new HudThemeTokens
            {
                FontFamily = "Consolas",
                FontSize = 16,
                Colors =
                {
                    ["hud"] = "#3CFF6E",
            ["ink"] = "#E6F4FF",
                    ["accent"] = "#8FC6E8",
                    ["muted"] = "#9CC8E6",
                    ["warn"] = "#FFB347",
                    ["danger"] = "#FF5A3C",
                ["info"] = "#8FC6E8",
                ["success"] = "#7CFFB2",
                ["white"] = "#E6F4FF",
                ["green"] = "#7CFFB2",
                ["red"] = "#FF5A3C",
                ["orange"] = "#FFB347",
                ["yellow"] = "#FFD878",
                ["cyan"] = "#8FC6E8",
                },
            },
        },
    };

    /// <summary>旧 hud-config.json 的 layout 字段迁移到新结构；只映射已有字段，不覆盖表达式。</summary>
    public static void MigrateOldLayout(HudLayoutFile layout, HudConfig cfg)
    {
        var old = cfg.Layout;
        if (layout.Modules.TryGetValue("speedTape", out var speed))
        {
            speed.Offset.X = old.SpeedOffsetX;
            speed.Offset.Y = old.SpeedOffsetY;
            speed.Scale = old.SpeedScale;
        }
        if (layout.Modules.TryGetValue("altTape", out var alt))
        {
            alt.Offset.X = old.AltOffsetX;
            alt.Offset.Y = old.AltOffsetY;
            alt.Scale = old.AltScale;
        }
        if (layout.Modules.TryGetValue("heading", out var heading))
        {
            heading.Offset.Y = old.HeadingOffsetY;
            heading.Scale = old.HeadingScale;
        }
        if (layout.Modules.TryGetValue("dataBlock", out var data))
        {
            data.Offset.Y = old.DataBlockOffsetY;
            data.Scale = old.DataBlockScale;
        }
        if (layout.Modules.TryGetValue("navFriendly", out var nav))
        {
            nav.Offset.Y = old.NavOffsetY;
            nav.Scale = old.NavScale;
        }
        if (layout.Modules.TryGetValue("bottomAlerts", out var alerts))
        {
            alerts.Offset.Y = old.TransitOffsetY;
            alerts.Scale = old.TransitScale;
        }
    }

    private static HudGroupDef Group(HudAnchor anchor, double x, double y) => new()
    {
        Anchor = anchor,
        Offset = new HudOffset(x, y),
        Scale = 1.0,
        ScaleMode = HudScaleMode.Uniform,
    };

    private static void AddRegion(HudGroupDef group, string name, double x, double y) =>
        group.Regions[name] = new HudRegionDef
        {
            Anchor = HudAnchor.Center,
            Offset = new HudOffset(x, y),
            Scale = 1.0,
            ScaleMode = HudScaleMode.Uniform,
        };

    private static HudModuleDef Module(string id, HudModuleKind kind, string group,
                                      Dictionary<string, HudSlotDef>? slots = null) => new()
    {
        Id = id,
        Kind = kind,
        Group = group,
        Slots = slots ?? new Dictionary<string, HudSlotDef>(),
    };

    private static HudElementDef Element(string id, (string Key, string Expr) slot, string? label = null)
    {
        var element = new HudElementDef
        {
            Id = id,
            Slots = { [slot.Key] = new HudSlotDef { Type = HudSlotType.Number, Expression = slot.Expr } },
        };
        if (label is not null) element.Text = new HudTextSpec { Literal = label };
        return element;
    }

    private static Dictionary<string, HudSlotDef> TextSlots() => new()
    {
        ["value"] = new HudSlotDef { Type = HudSlotType.Text },
    };

    private static Dictionary<string, HudSlotDef> Slots(params (string Key, string Expr)[] slots)
    {
        var map = new Dictionary<string, HudSlotDef>();
        foreach (var (key, expr) in slots)
            map[key] = new HudSlotDef { Type = HudSlotType.Number, Expression = expr };
        return map;
    }
}
