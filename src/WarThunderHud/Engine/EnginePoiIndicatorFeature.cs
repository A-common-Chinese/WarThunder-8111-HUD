// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;

namespace WtHud;

/// <summary>
/// 布局1/布局2/FFR-31MR/D 的 POI 方向指示器：POI 激活时在 HUD 上画一条竖线，横向位置 = POI 相对机头的方位角
/// （+右 / -左，0 = 正中间 = 机头对准 POI）。超出 ±MaxOffsetDeg 时竖线贴边并画一个小箭头。
/// 只读自机/POI 的地图坐标 + 航向；不读任何敌方单位信息、不注入游戏。
/// </summary>
internal sealed class EnginePoiIndicatorFeature : IHudFeature
{
    public double? RelativeBearingDeg { get; set; }
    public double CenterOffsetXDeg { get; set; }
    public double CenterOffsetYDeg { get; set; }
    public double HalfHeightDeg { get; set; } = 5.5;
    public double MaxOffsetDeg { get; set; } = 35.0;
    public double LineWidth { get; set; } = 1.3;
    public double Alpha { get; set; } = 0.95;
    // Renderer resolves the project theme's optional "poi" token (FFR-31MR/D → accent cyan),
    // falling back to the "warn" token; this default is only for direct (non-renderer) callers.
    public HudColor Color { get; set; } = new(255, 190, 60);

    public string Id => "poiIndicator";

    public void Collect(HudFeatureContext context, ICollection<HudUnit> output)
    {
        if (RelativeBearingDeg is not double rel || !double.IsFinite(rel)) return;
        var px = context.PxPerDeg;
        double maxOff = Math.Max(1.0, MaxOffsetDeg);
        double off = Math.Clamp(rel, -maxOff, maxOff);
        double half = Math.Max(0.5, HalfHeightDeg);
        double line = Math.Max(1.0, 0.05 * px) * Math.Max(0.25, LineWidth);
        var col = Fade(Color, Alpha);

        output.Add(new HudUnit
        {
            Id = "engine.poiIndicator.line",
            Source = Id,
            Role = HudUnitRole.Marker,
            Primitive = HudUnitPrimitive.Line,
            // Line primitives draw from the placement anchor to +dyDeg. Anchor at (centre - half)
            // so the bar spans [-half, +half] around the HUD centre (the documented "上下总长 11°");
            // previously it hung from the centre down and the above-range chevron floated detached.
            Placement = Place(CenterOffsetXDeg + off, CenterOffsetYDeg - half),
            Color = col,
            Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["dxDeg"] = HudValue.FromNumber(0),
                ["dyDeg"] = HudValue.FromNumber(2.0 * half),
                ["lineWidth"] = HudValue.FromNumber(line),
            },
        });

        if (rel > maxOff + 0.05 || rel < -maxOff - 0.05)
        {
            double s = rel > 0 ? 1 : -1;
            // Small outward-pointing chevron above the clamped line so "beyond range" reads as a direction.
            output.Add(new HudUnit
            {
                Id = "engine.poiIndicator.arrow",
                Source = Id,
                Role = HudUnitRole.Marker,
                Primitive = HudUnitPrimitive.Polyline,
                Placement = Place(CenterOffsetXDeg + off, CenterOffsetYDeg - half - 0.8),
                Color = col,
                Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
                {
                    ["points"] = HudValue.FromText(
                        string.Create(System.Globalization.CultureInfo.InvariantCulture,
                            $"{0.9 * s:0.###},0;{-0.35 * s:0.###},-0.55;{-0.35 * s:0.###},0.55;{0.9 * s:0.###},0")),
                },
            });
        }
    }

    private static HudUnitPlacement Place(double x, double y) => new()
    {
        Anchor = HudAnchor.Center,
        OffsetXDeg = x,
        OffsetYDeg = y,
    };

    private static HudColor Fade(HudColor color, double alpha) =>
        new(color.R, color.G, color.B,
            (byte)Math.Clamp((int)(color.A * Math.Clamp(alpha, 0, 1)), 0, 255));
}
