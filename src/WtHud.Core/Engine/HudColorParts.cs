// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

namespace WtHud.Engine;

/// <summary>One independently colourable part of a complex primitive. Key is the unit data key.</summary>
public sealed record HudColorPart(string Key, string Label);

/// <summary>
/// Single source of truth for per-part colours of complex primitives. Used by the editor's
/// HUD-unit inspector (colour swatches), documentation and future tools. An empty value always
/// means "inherit the unit's main Colour" so existing documents look exactly the same.
/// </summary>
public static class HudColorParts
{
    private static readonly HudColorPart[] None = Array.Empty<HudColorPart>();

    private static readonly HudColorPart[] TapeParts =
    {
        new("axisColor", "轴线"),
        new("tickColor", "刻度"),
        new("labelColor", "数字标签"),
        new("valueBoxColor", "当前值框"),
        new("valueColor", "当前值文字"),
        new("trendColor", "趋势线"),
        new("pointerColor", "中央指针"),
    };

    private static readonly HudColorPart[] GaugeParts =
    {
        new("arcColor", "表盘弧"),
        new("tickColor", "刻度"),
        new("needleColor", "指针"),
        new("valueColor", "读数"),
    };

    private static readonly HudColorPart[] ArcTapeParts =
    {
        new("arcColor", "弧线"),
        new("tickColor", "刻度"),
        new("majorTickColor", "主刻度"),
        new("labelColor", "数字标签"),
        new("valueBoxColor", "当前值框"),
        new("valueColor", "当前值文字"),
        new("centerMarkerColor", "中心 caret"),
    };

    private static readonly HudColorPart[] RingTapeParts =
    {
        new("spineColor", "环线"),
        new("tickColor", "小刻度"),
        new("majorTickColor", "长刻度"),
        new("emphasisTickColor", "强调刻度"),
        new("labelColor", "数字标签"),
        new("markerColor", "当前值菱形"),
        new("valueColor", "数值文字"),
        new("valueBoxColor", "数值框"),
    };

    private static readonly HudColorPart[] PlaneArrowParts =
    {
        new("arrowColor", "箭头"),
        new("labelColor", "标签"),
    };

    private static readonly HudColorPart[] BarParts =
    {
        new("borderColor", "轨道描边"),
        new("fillColor", "填充"),
        new("trackColor", "空槽底色"),
        new("thresholdColor", "阈值线/标签默认色"),
        new("tickColor", "刻度"),
        new("valueMarkerColor", "当前值线"),
        new("valueColor", "读数"),
    };

    private static readonly HudColorPart[] ArcBandParts =
    {
        new("trackColor", "轨道"),
        new("fillColor", "填充"),
        new("thresholdColor", "阈值线/标签默认色"),
        new("tickColor", "刻度"),
        new("valueMarkerColor", "当前值线"),
        new("valueColor", "读数"),
    };

    private static readonly HudColorPart[] CrossParts =
    {
        new("ringColor", "圆环"),
    };

    public static IReadOnlyList<HudColorPart> For(HudUnitPrimitive primitive) => primitive switch
    {
        HudUnitPrimitive.Tape => TapeParts,
        HudUnitPrimitive.Gauge => GaugeParts,
        HudUnitPrimitive.ArcTape => ArcTapeParts,
        HudUnitPrimitive.RingTape => RingTapeParts,
        HudUnitPrimitive.PlaneArrow => PlaneArrowParts,
        HudUnitPrimitive.Bar => BarParts,
        HudUnitPrimitive.ArcBand => ArcBandParts,
        HudUnitPrimitive.Cross => CrossParts,
        _ => None,
    };

    /// <summary>True when the primitive has any independently colourable part.</summary>
    public static bool HasParts(HudUnitPrimitive primitive) => For(primitive).Count > 0;
}
