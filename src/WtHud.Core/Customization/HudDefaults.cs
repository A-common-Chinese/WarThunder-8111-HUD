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

        foreach (var definition in HudAnimationModuleRegistry.All)
        {
            var module = CreateModule(definition.Id);
            if (module is not null) layout.Modules[module.Id] = module;
        }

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

    /// <summary>按注册表创建一个内置模块实例，包含默认 slots/elements/参数。</summary>
    public static HudModuleDef? CreateModule(string id)
    {
        HudModuleDef? module = id switch
        {
            "bankScale" => Module("bankScale", HudModuleKind.AttitudeReference, "top.center",
                Slots(("source", "bank"), ("gain", "1"), ("offset", "0"), ("smoothTau", "0.08"))),
            "heading" => HeadingModule(),
            "speedTape" => SpeedModule(),
            "altTape" => AltModule(),
            "pitchLadder" => Attitude("pitchLadder"),
            "horizon" => Attitude("horizon"),
            "fpm" => Attitude("fpm"),
            "noseRef" => Attitude("noseRef"),
            "speedAlerts" => SpeedAlertsModule(),
            "dataBlock" => DataBlockModule(),
            "bottomAlerts" => BottomAlertsModule(),
            "edgeReturn" => EdgeReturnModule(),
            "navFriendly" => Module("navFriendly", HudModuleKind.NavReadout, "bottom.right", TextSlots()),
            "navEnemy" => Module("navEnemy", HudModuleKind.NavReadout, "bottom.right", TextSlots()),
            "navUnits" => Module("navUnits", HudModuleKind.NavReadout, "bottom.right", TextSlots()),
            _ => null,
        };
        if (module is null) return null;
        module.Order = HudAnimationModuleRegistry.DefaultDrawOrder.GetValueOrDefault(id);
        foreach (var parameter in HudAnimationModuleCatalog.For(id))
            module.Parameters[parameter.Key] = parameter.Default;
        return module;
    }

    private static HudModuleDef HeadingModule()
    {
        var m = Module("heading", HudModuleKind.ScaleTape, "top.center",
            Slots(("value", "heading"), ("min", "0"), ("max", "360"), ("tick", "5")));
        m.Slots["currentMark"] = new HudSlotDef { Type = HudSlotType.Color };
        m.Slots["targetMark"] = new HudSlotDef { Type = HudSlotType.Color };
        return m;
    }

    private static HudModuleDef SpeedModule()
    {
        var m = Module("speedTape", HudModuleKind.ScaleTape, "middle.left",
            Slots(("value", "ias"), ("min", "0"), ("max", "1500"), ("tick", "20")));
        m.Slots["overspeed"] = new HudSlotDef { Type = HudSlotType.Color };
        m.Elements["accel"] = Element("accel", ("value", "0"));
        return m;
    }

    private static HudModuleDef AltModule()
    {
        var m = Module("altTape", HudModuleKind.ScaleTape, "middle.right",
            Slots(("value", "alt"), ("min", "0"), ("max", "20000"), ("tick", "100")));
        m.Slots["radarAlt"] = new HudSlotDef { Type = HudSlotType.Color };
        m.Elements["climbRate"] = Element("climbRate", ("value", "vy"));
        return m;
    }

    private static HudModuleDef Attitude(string id) =>
        Module(id, HudModuleKind.AttitudeReference, "middle.center",
            Slots(("source", "pitch"), ("gain", "1"), ("offset", "0"), ("smoothTau", "0.08")));

    private static HudModuleDef SpeedAlertsModule()
    {
        var m = Module("speedAlerts", HudModuleKind.StatusAlert, "middle.center",
            Slots(("condition", "ias > 0")));
        m.Slots["text"] = new HudSlotDef
        {
            Type = HudSlotType.Text,
            Text = new HudTextSpec { Literal = "STALL" },
        };
        return m;
    }

    private static HudModuleDef DataBlockModule()
    {
        var m = Module("dataBlock", HudModuleKind.DataTable, "bottom.left");
        m.Elements["g"] = Element("g", ("value", "ny"), label: "G");
        m.Elements["aoa"] = Element("aoa", ("value", "aoa"), label: "AOA");
        m.Elements["fuel"] = Element("fuel", ("value", "fuel"), label: "FUEL");
        m.Elements["alt"] = Element("alt", ("value", "alt"), label: "ALT");
        m.Slots["gWarn"] = new HudSlotDef { Type = HudSlotType.Color };
        m.Slots["gDanger"] = new HudSlotDef { Type = HudSlotType.Color };
        m.Slots["fuelWarn"] = new HudSlotDef { Type = HudSlotType.Color };
        m.Slots["fuelDanger"] = new HudSlotDef { Type = HudSlotType.Color };
        return m;
    }

    private static HudModuleDef BottomAlertsModule()
    {
        var m = Module("bottomAlerts", HudModuleKind.StatusAlert, "bottom.center",
            Slots(("condition", "false")));
        m.Slots["terrain"] = new HudSlotDef { Type = HudSlotType.Color };
        return m;
    }

    private static HudModuleDef EdgeReturnModule()
    {
        var m = Module("edgeReturn", HudModuleKind.TextNotice, "bottom.center", TextSlots());
        m.Visibility = new HudVisibilitySpec { Expression = "false" };
        return m;
    }

    /// <summary>创建一个最小自定义文本模块；自定义绘制参数放在 parameters。</summary>
    public static HudModuleDef CreateCustomModule(string id)
    {
        var module = Module(id, HudModuleKind.Custom, "middle.center", TextSlots());
        module.Slots["shape"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Literal = "text" } };
        module.Parameters["xDeg"] = 0;
        module.Parameters["yDeg"] = 0;
        module.Parameters["fontSize"] = 16;
        module.Parameters["widthDeg"] = 10;
        module.Parameters["heightDeg"] = 2;
        module.Parameters["radiusDeg"] = 2;
        module.Parameters["lineWidth"] = 1;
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
