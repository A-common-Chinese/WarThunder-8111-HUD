// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Hud;

namespace WtHud.Engine;

/// <summary>
/// X / plus marker (wp8f warning X, VoidMei crosshair): four arms around the unit origin,
/// optional centre gap, rotation and surrounding ring. Animation (blink/pulse) and glow are
/// applied by the presentation layer like any other unit.
/// </summary>
public sealed class HudCrossSpec
{
    public double CenterX { get; init; }
    public double CenterY { get; init; }
    /// <summary>Half-extent from centre to an arm's outer point (px).</summary>
    public double HalfSizePx { get; init; } = 16;
    /// <summary>false = X (diagonals); true = plus (+).</summary>
    public bool Plus { get; init; }
    public double GapPx { get; init; }
    public double RotationDeg { get; init; }
    public double LineWidth { get; init; } = 2;
    public HudColor Color { get; init; } = new(255, 255, 255);
    public bool ShowRing { get; init; }
    public double RingRadiusPx { get; init; }
    public double RingLineWidth { get; init; } = 1.5;
    public HudColor? RingColor { get; init; }
    public string ModuleId { get; init; } = "";
    public string SlotId { get; init; } = "";
}

public static partial class HudDraw
{
    public static void Cross(ICollection<HudPrim> prims, HudCrossSpec s)
    {
        if (s.HalfSizePx <= 0.01 || s.Color.A == 0) return;
        var rad = s.RotationDeg * Math.PI / 180.0;
        var cos = Math.Cos(rad);
        var sin = Math.Sin(rad);
        var half = s.HalfSizePx;
        // Gap is measured along the arm; clamp so a gap never swallows the whole marker.
        var gapHalf = Math.Clamp(s.GapPx * 0.5, 0, half * 0.9);
        var dirs = s.Plus
            ? new[] { (1.0, 0.0), (-1.0, 0.0), (0.0, 1.0), (0.0, -1.0) }
            : new[] { (1.0, 1.0), (-1.0, 1.0), (1.0, -1.0), (-1.0, -1.0) };
        foreach (var (ux, uy) in dirs)
        {
            // Arm endpoint extent: X reaches ±half on both axes, plus reaches half on its axis.
            var ex = ux * half;
            var ey = uy * half;
            var armLen = Math.Sqrt(ex * ex + ey * ey);
            if (armLen <= 0.01) continue;
            var t0 = gapHalf / armLen;
            if (t0 > 1) t0 = 1;
            var x0 = ex * t0;
            var y0 = ey * t0;
            var rx0 = x0 * cos - y0 * sin;
            var ry0 = x0 * sin + y0 * cos;
            var rx1 = ex * cos - ey * sin;
            var ry1 = ex * sin + ey * cos;
            if (Math.Abs(rx1 - rx0) < 0.01 && Math.Abs(ry1 - ry0) < 0.01) continue;
            prims.Add(new HudPrim
            {
                ModuleId = s.ModuleId,
                SlotId = s.SlotId,
                Kind = HudPrimKind.Line,
                Width = s.LineWidth,
                Color = s.Color,
                Points = { (s.CenterX + rx0, s.CenterY + ry0), (s.CenterX + rx1, s.CenterY + ry1) },
            });
        }
        if (s.ShowRing)
        {
            var radius = s.RingRadiusPx > 0 ? s.RingRadiusPx : half * 1.65;
            prims.Add(new HudPrim
            {
                ModuleId = s.ModuleId,
                SlotId = s.SlotId + ".ring",
                Kind = HudPrimKind.Circle,
                Points = { (s.CenterX, s.CenterY) },
                Radius = radius,
                Width = s.RingLineWidth,
                Color = s.RingColor ?? s.Color,
            });
        }
    }
}
