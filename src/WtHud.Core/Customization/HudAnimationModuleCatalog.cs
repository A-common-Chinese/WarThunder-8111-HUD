// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

namespace WtHud.Customization;

/// <summary>一个内置动画模块可编辑的几何参数。</summary>
public sealed record HudModuleParameter(string Key, string Label, double Default);

/// <summary>
/// 内置动画模块的参数目录。默认布局、编辑器和几何回退值都从这里取，
/// 避免参数名和默认值散落在 HudGeometry / Editor / HudDefaults 三处。
/// </summary>
public static class HudAnimationModuleCatalog
{
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<HudModuleParameter>> Parameters =
        new Dictionary<string, IReadOnlyList<HudModuleParameter>>(StringComparer.Ordinal)
        {
            ["speedTape"] =
            [
                new("offsetDeg", "普通水平距离", 12.0),
                new("aimOffsetDeg", "瞄准水平距离", 19.0),
                new("spanDeg", "半长", 6.2),
            ],
            ["altTape"] =
            [
                new("offsetDeg", "普通水平距离", 12.0),
                new("aimOffsetDeg", "瞄准水平距离", 19.0),
                new("spanDeg", "半长", 6.2),
            ],
            ["heading"] =
            [
                new("offsetDeg", "普通高度", 12.5),
                new("aimOffsetDeg", "瞄准高度", 19.5),
                new("spanDeg", "半宽", 6.0),
                new("pixelsPer10Deg", "每 10° 像素", 2.4),
                new("labelEveryDeg", "数字间隔（度）", 30.0),
                new("tickEveryDeg", "刻度间隔（度）", 10.0),
                new("showValue", "显示中央数值（1/0）", 1.0),
                new("valueTens", "中央数值取十位（1/0）", 0.0),
                new("showCurrentMark", "显示当前航向三角（1/0）", 1.0),
                new("labelFontScale", "标签字号倍率", 1.0),
            ],
            ["pitchLadder"] =
            [
                new("rungStepDeg", "梯级间隔", 5.0),
                new("aimDropDeg", "瞄准下压", 5.0),
                new("bracketScale", "括号宽度倍率", 1.0),
                new("gapScale", "中央间隙倍率", 1.0),
                new("labelGapScale", "标签间距倍率", 1.0),
                new("hookScale", "端钩长度倍率", 1.0),
                new("labelFontScale", "标签字号倍率", 1.0),
                new("maxRungDeg", "最高梯级（度）", 90.0),
                new("rungClipDeg", "梯级纵向裁剪（度）", 7.0),
            ],
            ["bankScale"] =
            [
                new("radiusDeg", "普通半径", 8.6),
                new("aimRadiusDeg", "瞄准半径", 17.2),
                new("tickSpanDeg", "刻度范围", 60.0),
                new("aimCenterUpDeg", "瞄准上移", 0.5),
                new("tickEveryDeg", "刻度间隔（度）", 10.0),
                new("labelEveryDeg", "数字间隔（度）", 30.0),
                new("tickLenScale", "刻度长度倍率", 1.0),
                new("labelGapDeg", "标签间距（度）", 1.2),
                new("labelFontScale", "标签字号倍率", 1.0),
                new("showPointer", "显示当前滚转指针（1/0）", 1.0),
                new("showReadout", "显示滚转读数（1/0）", 1.0),
                new("rotateWithBank", "随滚转旋转刻度盘（1/0）", 0.0),
                new("linear", "线性滚转刻度（1=线性 / 0=弧形）", 0.0),
                new("horizontalScale", "线性刻度横向倍率", 1.0),
            ],
        };

    public static IReadOnlyList<HudModuleParameter> For(string moduleId) =>
        Parameters.TryGetValue(moduleId, out var list) ? list : Array.Empty<HudModuleParameter>();

    public static double DefaultFor(string moduleId, string key, double fallback = 0)
    {
        foreach (var item in For(moduleId))
            if (string.Equals(item.Key, key, StringComparison.Ordinal)) return item.Default;
        return fallback;
    }
}
