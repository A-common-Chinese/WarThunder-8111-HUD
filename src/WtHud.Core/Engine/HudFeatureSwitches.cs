// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

namespace WtHud.Engine;

/// <summary>
/// One engine feature switch. Shared by the editor (all switches) and the in-game MFD
/// (Quick subset) so both surfaces write the same hud-features.json entries.
/// </summary>
public sealed record HudFeatureSwitch(string Id, string EditorLabel, string MfdLabelKey, bool Quick);

public static class HudFeatureSwitches
{
    /// <summary>Canonical order for editor and MFD.</summary>
    public static readonly IReadOnlyList<HudFeatureSwitch> All = new[]
    {
        new HudFeatureSwitch("formation", "编队标记/引导：LegacyFormationFeature", "row.engineFormation", true),
        new HudFeatureSwitch("tapes", "速度/高度带：EngineLegacyTapeFeature", "row.engineTapes", true),
        new HudFeatureSwitch("dataBlock", "数据块：EngineDataBlockFeature", "row.engineData", true),
        new HudFeatureSwitch("legacyEngine", "旧 HUD 全量引擎路径（legacyEngine）", "", false),
        new HudFeatureSwitch("status", "底部状态：EngineStatusFeature", "row.engineStatus", false),
        new HudFeatureSwitch("attitude", "姿态梯/地平线：EngineAttitudeFeature", "row.engineAttitude", false),
        new HudFeatureSwitch("bankScale", "坡度盘：EngineBankScaleFeature", "row.engineBankScale", false),
        new HudFeatureSwitch("fpm", "FPM：EngineFpmFeature", "row.engineFpm", false),
        new HudFeatureSwitch("heading", "航向带：EngineHeadingFeature", "row.engineHeading", false),
        new HudFeatureSwitch("navigation", "导航：EngineNavigationFeature", "row.engineNavigation", true),
        new HudFeatureSwitch("alerts", "告警：EngineAlertFeature", "row.engineAlerts", true),
        new HudFeatureSwitch("custom", "用户单元：hud-units.json（自定义 feature 包见下方）", "row.engineCustom", true),
    };

    public static IEnumerable<HudFeatureSwitch> Quick => All.Where(s => s.Quick);

    public static HudFeatureSwitch? Find(string id) =>
        All.FirstOrDefault(s => s.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
}
