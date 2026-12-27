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
        new("verticalRingLadder", "纵向圆环俯仰梯"),
        new("planeArrow", "3D 平面箭头（光标形）"),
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
                part.Parameters["majorTickLenDeg"] = 1.44;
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
            case "verticalRingLadder":
            {
                // Composite preset: one upright ring pitch ladder = two mirrored RingTape halves.
                // Right/front half: pitch p sits at angle p; left/back half: at 180 - p.
                // Both share the same valueExpression; shared params are duplicated onto both
                // parts so every RingTape unit stays independently editable/composable.
                var right = Part("right", "ringTape", 0, 0, radius: 24, lineWidth: 1.4);
                var left = Part("left", "ringTape", 0, 0, radius: 24, lineWidth: 1.4);
                foreach (var part in new[] { left, right })
                {
                    part.Slots["value"] = new HudSlotDef
                    {
                        Type = HudSlotType.Text,
                        Text = new HudTextSpec { Expression = "pitch" },
                    };
                    part.Slots["labelFormat"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Literal = "0" } };
                    part.Slots["labelAlign"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Literal = "center" } };
                    part.Parameters["radiusDeg"] = 24;
                    part.Parameters["deflectionPx"] = 360;
                    part.Parameters["currentAngleDeg"] = 0;
                    part.Parameters["valueAngleDeg"] = 0;
                    part.Parameters["valueOffsetX"] = 0;
                    part.Parameters["valueOffsetY"] = 0;
                    part.Parameters["anglePerUnitDeg"] = 1;
                    part.Parameters["wrap"] = 0;
                    part.Parameters["min"] = -90;
                    part.Parameters["max"] = 90;
                    part.Parameters["tickStep"] = 5;
                    part.Parameters["labelStep"] = 10;
                    part.Parameters["majorTickStep"] = 10;
                    part.Parameters["emphasisTickStep"] = 20;
                    part.Parameters["emphasisCount"] = 4;
                    part.Parameters["emphasisGapDeg"] = 2.2;
                    part.Parameters["tickLenDeg"] = 1.7;
                    part.Parameters["majorTickLenDeg"] = 2.8;
                    part.Parameters["emphasisTickLenDeg"] = 4.6;
                    part.Parameters["tickHorizontal"] = 0;
                    part.Parameters["tickDirection"] = -1;
                    part.Parameters["labelDirection"] = 1;
                    part.Parameters["valueDirection"] = 1;
                    part.Parameters["labelGapDeg"] = 0.8;
                    part.Parameters["fontSize"] = 16;
                    part.Parameters["fontScale"] = 1.0;
                    part.Parameters["lineWidth"] = 1.4;
                    part.Parameters["tickLineWidth"] = 1.2;
                    part.Parameters["majorTickLineWidth"] = 1.5;
                    part.Parameters["emphasisTickLineWidth"] = 2.0;
                    part.Parameters["showSpine"] = 0;
                    part.Parameters["showTicks"] = 1;
                    part.Parameters["showLabels"] = 1;
                    part.Parameters["showValue"] = 0;
                    part.Parameters["valueBox"] = 0;
                    part.Parameters["hideCurrentLabel"] = 0;
                    part.Parameters["perspective"] = 0;
                    part.Parameters["farFade"] = 0;
                    part.Parameters["glow"] = 1;
                    part.Parameters["glowWidth"] = 3.4;
                    part.Parameters["glowAlpha"] = 0.14;
                    part.Parameters["glowLayers"] = 1;
                }
                // Right/front half: visible around 0°, pitch → angle +pitch.
                right.Parameters["visibleStartDeg"] = -25;
                right.Parameters["visibleEndDeg"] = 25;
                right.Parameters["currentAngleDeg"] = 0;
                right.Parameters["valueAngleDeg"] = 0;
                right.Parameters["anglePerUnitDeg"] = 1;
                // Left/back half: visible around 180°, pitch → angle 180 - pitch.
                left.Parameters["visibleStartDeg"] = 155;
                left.Parameters["visibleEndDeg"] = 205;
                left.Parameters["currentAngleDeg"] = 180;
                left.Parameters["valueAngleDeg"] = 180;
                left.Parameters["anglePerUnitDeg"] = -1;
                module.Slots["shape"].Text = new HudTextSpec { Literal = "text" };
                module.Slots["value"].Text = new HudTextSpec { Expression = "pitch" };
                module.Elements["right"] = right;
                module.Elements["left"] = left;
                break;
            }
            case "planeArrow":
            {
                var part = Part("arrow", "planeArrow", 0, 0, lineWidth: 2.0);
                part.Slots["value"] = new HudSlotDef
                {
                    Type = HudSlotType.Text, Text = new HudTextSpec { Expression = "0" },
                };
                part.Slots["secondary"] = new HudSlotDef
                {
                    Type = HudSlotType.Text, Text = new HudTextSpec { Expression = "" },
                };
                part.Parameters["tiltXDeg"] = 35;
                part.Parameters["tiltYDeg"] = 0;
                part.Parameters["tiltZDeg"] = 0;
                part.Parameters["tiltRollMultiplier"] = 1.0;
                part.Parameters["distanceDeg"] = 4.0;
                part.Parameters["lengthDeg"] = 3.2;
                part.Parameters["widthDeg"] = 1.05;
                part.Parameters["notch"] = 0.28;
                part.Parameters["inward"] = 0;
                part.Parameters["perspectiveDeg"] = 60;
                part.Parameters["filled"] = 0;
                part.Parameters["labelFontScale"] = 0.85;
                part.Parameters["labelGapDeg"] = 0.15;
                part.Parameters["labelBackDeg"] = 0.35;
                part.Parameters["glow"] = 1;
                part.Parameters["glowWidth"] = 3.6;
                part.Parameters["glowAlpha"] = 0.22;
                part.Parameters["glowLayers"] = 2;
                module.Elements["arrow"] = part;
                module.Slots["shape"].Text = new HudTextSpec { Literal = "planeArrow" };
                module.Slots["value"].Text = new HudTextSpec { Expression = "0" };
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
