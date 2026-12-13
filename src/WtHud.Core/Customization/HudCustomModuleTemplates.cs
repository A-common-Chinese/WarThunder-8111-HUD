// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

namespace WtHud.Customization;

/// <summary>自定义模块的组合模板。编辑器添加自定义模块时可直接选一个。</summary>
public static class HudCustomModuleTemplates
{
    public sealed record Definition(string Id, string Name);

    public static readonly IReadOnlyList<Definition> All =
    [
        new("blank", "空白"),
        new("crosshair", "准星"),
        new("targetBox", "目标框"),
        new("scaleLine", "刻度线"),
    ];

    public static HudModuleDef Create(string moduleId, string templateId)
    {
        var module = HudDefaults.CreateCustomModule(moduleId);
        switch (templateId)
        {
            case "crosshair":
                module.Elements["ring"] = Part("ring", "circle", 0, 0, radius: 1.8, width: 0, height: 0);
                module.Elements["h"] = Part("h", "line", 0, 0, width: 6, height: 0, lineWidth: 1.2);
                module.Elements["v"] = Part("v", "line", 0, 0, width: 0, height: 4, lineWidth: 1.2);
                module.Elements["v"].Slots["shape"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Literal = "cross" } };
                break;
            case "targetBox":
                module.Elements["box"] = Part("box", "box", 0, 0, width: 8, height: 4, lineWidth: 1.4);
                module.Elements["label"] = Part("label", "text", 0, -2.8, width: 0, height: 0);
                module.Elements["label"].Slots["value"].Text = new HudTextSpec { Literal = "TGT" };
                break;
            case "scaleLine":
                module.Elements["line"] = Part("line", "line", 0, 0, width: 10, height: 0, lineWidth: 1.2);
                module.Elements["label"] = Part("label", "text", 0, 1.6, width: 0, height: 0);
                module.Elements["label"].Slots["value"].Text = new HudTextSpec { Literal = "10" };
                break;
            case "ringDial":
                module.Slots["shape"].Text = new HudTextSpec { Literal = "ring" };
                module.Slots["value"].Text = new HudTextSpec { Expression = "ias" };
                module.Parameters["min"] = 0;
                module.Parameters["max"] = 1200;
                module.Parameters["startAngle"] = -135;
                module.Parameters["sweepAngle"] = 270;
                module.Parameters["ticks"] = 12;
                module.Parameters["radiusDeg"] = 3.2;
                module.Parameters["lineWidth"] = 1.4;
                module.Parameters["fontSize"] = 14;
                break;
            case "accelDial":
                module.Slots["shape"].Text = new HudTextSpec { Literal = "ring" };
                module.Slots["value"].Text = new HudTextSpec { Expression = "accel" };
                module.Parameters["min"] = -10;
                module.Parameters["max"] = 10;
                module.Parameters["startAngle"] = -135;
                module.Parameters["sweepAngle"] = 270;
                module.Parameters["ticks"] = 10;
                module.Parameters["radiusDeg"] = 3.2;
                module.Parameters["lineWidth"] = 1.4;
                module.Parameters["fontSize"] = 14;
                break;
        }
        return module;
    }

    private static HudElementDef Part(string id, string shape, double x, double y,
                                      double width = 0, double height = 0,
                                      double radius = 0, double lineWidth = 1.2)
    {
        var element = new HudElementDef
        {
            Id = id,
            Offset = new HudOffset(x, y),
            Scale = 1.0,
        };
        element.Slots["shape"] = new HudSlotDef
        {
            Type = HudSlotType.Text,
            Text = new HudTextSpec { Literal = shape },
        };
        element.Slots["value"] = new HudSlotDef { Type = HudSlotType.Text };
        if (width > 0) element.Parameters["widthDeg"] = width;
        if (height > 0) element.Parameters["heightDeg"] = height;
        if (radius > 0) element.Parameters["radiusDeg"] = radius;
        element.Parameters["lineWidth"] = lineWidth;
        return element;
    }
}
