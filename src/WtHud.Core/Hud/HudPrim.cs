// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3.0 or later.

namespace WtHud.Hud;

public enum HudAlign { Left, Center, Right }
public enum HudPrimKind { Line, Polyline, Circle, Arc, Text }
public enum HudTextStyle { Plain, Boxed, Caret }

public readonly struct HudColor
{
    public byte R { get; init; }
    public byte G { get; init; }
    public byte B { get; init; }
    public byte A { get; init; }
    public HudColor(byte r, byte g, byte b, byte a = 255) { R = r; G = g; B = b; A = a; }
}

/// <summary>Screen-space drawing command produced by the geometry layer.</summary>
public sealed class HudPrim
{
    /// <summary>0.6 自定义层用：这条 prim 属于哪个叶子模块（"speedTape" 等）。空 = 不参与自定义。</summary>
    public string ModuleId { get; set; } = "";
    /// <summary>模块内的槽位/行，例如 dataBlock 的 <c>g.value</c>；空 = 不参与槽位覆盖。</summary>
    public string SlotId { get; set; } = "";
    public HudPrimKind Kind { get; init; }
    public List<(double X, double Y)> Points { get; } = new();
    public string Text { get; set; } = "";
    public double Radius { get; set; }
    public double StartDeg { get; init; }
    public double SweepDeg { get; init; }
    public double Width { get; set; } = 2;
    public HudAlign Align { get; init; } = HudAlign.Center;
    public double FontSize { get; set; } = 18;
    /// <summary>0.6 样式：默认 Consolas；由自定义层覆盖。</summary>
    public string FontFamily { get; set; } = "Consolas";
    public string FontWeight { get; set; } = "Normal";
    public bool Italic { get; set; }
    public HudTextStyle TextStyle { get; init; } = HudTextStyle.Plain;
    public HudColor Color { get; set; }
    public bool Filled { get; init; }
    /// <summary>Polyline: close the last point back to the first (default true keeps legacy shapes closed).</summary>
    public bool Closed { get; init; } = true;

    public HudPrim Clone()
    {
        var copy = new HudPrim
        {
            ModuleId = ModuleId,
            SlotId = SlotId,
            Kind = Kind,
            Text = Text,
            Radius = Radius,
            StartDeg = StartDeg,
            SweepDeg = SweepDeg,
            Width = Width,
            Align = Align,
            FontSize = FontSize,
            FontFamily = FontFamily,
            FontWeight = FontWeight,
            Italic = Italic,
            TextStyle = TextStyle,
            Color = Color,
            Filled = Filled,
            Closed = Closed,
        };
        copy.Points.AddRange(Points);
        return copy;
    }
}
