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
        new("polyline", "折线（W 形）"),
        new("tape", "刻度带"),
        new("verticalRing", "纵向立体圆环"),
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
            case "polyline":
            {
                var part = Part("path", "polyline", 0, 0, lineWidth: 2.0);
                part.Slots["points"] = new HudSlotDef
                {
                    Type = HudSlotType.Text,
                    Text = new HudTextSpec { Literal = "-4.6,0; -2.3,2.1; 0,0.2; 2.3,2.1; 4.6,0" },
                };
                part.Slots["value"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Literal = "" } };
                part.Parameters["rotationDeg"] = 0;
                part.Parameters["dashDeg"] = 0;
                part.Parameters["gapDeg"] = 0;
                module.Elements["path"] = part;
                break;
            }
            case "tape":
            {
                var part = Part("tape", "tape", 0, 0, lineWidth: 2.0);
                part.Slots["value"] = new HudSlotDef
                {
                    Type = HudSlotType.Text,
                    Text = new HudTextSpec { Expression = "ias/10" },
                };
                part.Slots["labelFormat"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Literal = "0" } };
                part.Slots["unit"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Literal = "KM/H" } };
                part.Slots["secondary"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Literal = "" } };
                part.Parameters["tickStep"] = 1;
                part.Parameters["labelStep"] = 5;
                part.Parameters["pixelsPerUnit"] = 30;
                part.Parameters["heightDeg"] = 25;
                part.Parameters["tickLenDeg"] = 0.9;
                part.Parameters["labelGapDeg"] = 0.5;
                part.Parameters["tickDir"] = -1;
                part.Parameters["min"] = 0;
                part.Parameters["max"] = 1000;
                part.Parameters["showCurrent"] = 0;
                part.Parameters["showUnit"] = 0;
                part.Parameters["showSecondary"] = 0;
                part.Parameters["rotationDeg"] = 0;
                part.Parameters["dashDeg"] = 0;
                part.Parameters["gapDeg"] = 0;
                module.Elements["tape"] = part;
                break;
            }
            case "verticalRing":
            {
                // Upright pseudo-3D ring tape (vertical ring, horizontal normal, depth→X deflection).
                // valueExpression placeholder: the value slot is intentionally empty; fill e.g. "heading".
                var part = Part("ring", "ringTape", 0, 0, radius: 12, lineWidth: 1.6);
                part.Slots["value"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Expression = "" } };
                part.Slots["labelFormat"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Literal = "0" } };
                part.Slots["labelAlign"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Literal = "center" } };
                part.Parameters["visibleStartDeg"] = 0;
                part.Parameters["visibleEndDeg"] = 360;
                part.Parameters["deflectionPx"] = 64;
                part.Parameters["currentAngleDeg"] = 30;
                part.Parameters["valueAngleDeg"] = 180;
                part.Parameters["valueOffsetX"] = 0;
                part.Parameters["valueOffsetY"] = 0;
                part.Parameters["anglePerUnitDeg"] = 1.0;
                part.Parameters["wrap"] = 360;
                part.Parameters["min"] = 0;
                part.Parameters["max"] = 360;
                part.Parameters["tickStep"] = 15;
                part.Parameters["labelStep"] = 45;
                part.Parameters["majorTickStep"] = 45;
                part.Parameters["tickLenDeg"] = 0.55;
                part.Parameters["majorTickLenDeg"] = 0.95;
                part.Parameters["tickHorizontal"] = 1;
                part.Parameters["tickDirection"] = 1;
                part.Parameters["labelDirection"] = 1;
                part.Parameters["valueDirection"] = 1;
                part.Parameters["labelGapDeg"] = 0.45;
                part.Parameters["fontSize"] = 16;
                part.Parameters["fontScale"] = 0.95;
                part.Parameters["tickLineWidth"] = 1.1;
                part.Parameters["showSpine"] = 1;
                part.Parameters["showTicks"] = 1;
                part.Parameters["showLabels"] = 1;
                part.Parameters["showValue"] = 1;
                part.Parameters["valueBox"] = 1;
                part.Parameters["hideCurrentLabel"] = 1;
                part.Parameters["valueGapDeg"] = 3.0;
                part.Parameters["valueFontScale"] = 1.15;
                part.Parameters["valueBoxLineWidth"] = 1.8;
                part.Parameters["perspective"] = 0.25;
                part.Parameters["farFade"] = 0.45;
                part.Parameters["glow"] = 1;
                part.Parameters["glowWidth"] = 4.2;
                part.Parameters["glowAlpha"] = 0.16;
                part.Parameters["glowLayers"] = 2;
                module.Elements["ring"] = part;
                break;
            }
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
