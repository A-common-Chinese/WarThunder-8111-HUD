// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

namespace WtHud.Customization;

/// <summary>内置动画/数值模块的静态定义。布局层可以创建/移除实例，渲染层按 Id 分发。</summary>
public sealed record HudAnimationModuleDefinition(
    string Id,
    string DisplayName,
    HudModuleKind Kind,
    string DefaultGroup,
    IReadOnlyList<HudModuleParameter> Parameters);

/// <summary>
/// 内置模块注册表。先统一模块元数据；下一步 HudGeometry 按这里的定义分发绘制，
/// 而不是继续在 Build 里写死 if/else。
/// </summary>
public static class HudAnimationModuleRegistry
{
    public static readonly IReadOnlyList<HudAnimationModuleDefinition> All =
    [
        Def("bankScale", "滚转梯", HudModuleKind.AttitudeReference, "top.center"),
        Def("heading", "航向带", HudModuleKind.ScaleTape, "top.center"),
        Def("speedTape", "速度带", HudModuleKind.ScaleTape, "middle.left"),
        Def("pitchLadder", "俯仰梯", HudModuleKind.AttitudeReference, "middle.center"),
        Def("horizon", "地平线", HudModuleKind.AttitudeReference, "middle.center"),
        Def("fpm", "飞行矢量", HudModuleKind.AttitudeReference, "middle.center"),
        Def("noseRef", "机头基准", HudModuleKind.AttitudeReference, "middle.center"),
        Def("speedAlerts", "速度告警", HudModuleKind.StatusAlert, "middle.center"),
        Def("altTape", "高度带", HudModuleKind.ScaleTape, "middle.right"),
        Def("dataBlock", "核心数据块", HudModuleKind.DataTable, "bottom.left"),
        Def("bottomAlerts", "下方告警", HudModuleKind.StatusAlert, "bottom.center"),
        Def("edgeReturn", "返回战区", HudModuleKind.TextNotice, "bottom.center"),
        Def("navFriendly", "友方机场", HudModuleKind.NavReadout, "bottom.right"),
        Def("navEnemy", "敌方机场", HudModuleKind.NavReadout, "bottom.right"),
        Def("navUnits", "地面单位", HudModuleKind.NavReadout, "bottom.right"),
    ];

    /// <summary>内置默认绘制顺序；布局模块的 order=0 时使用。</summary>
    public static readonly IReadOnlyDictionary<string, int> DefaultDrawOrder =
        new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["pitchLadder"] = 10,
            ["horizon"] = 20,
            ["bankScale"] = 30,
            ["heading"] = 40,
            ["speedTape"] = 50,
            ["altTape"] = 60,
            ["fpm"] = 70,
            ["dataBlock"] = 80,
            ["navFriendly"] = 90,
            ["navEnemy"] = 100,
            ["navUnits"] = 110,
            ["edgeReturn"] = 120,
            ["bottomAlerts"] = 130,
            ["speedAlerts"] = 140,
        };

    /// <summary>兼容旧代码的绘制顺序列表。</summary>
    public static readonly IReadOnlyList<string> CoreDrawOrder =
    [
        "pitchLadder", "horizon", "bankScale", "heading",
        "speedTape", "altTape", "fpm", "dataBlock",
    ];

    private static readonly Dictionary<string, HudAnimationModuleDefinition> ById =
        All.ToDictionary(d => d.Id, StringComparer.Ordinal);

    public static bool TryGet(string id, out HudAnimationModuleDefinition definition) =>
        ById.TryGetValue(id, out definition!);

    public static HudAnimationModuleDefinition? Get(string id) =>
        ById.TryGetValue(id, out var definition) ? definition : null;

    private static HudAnimationModuleDefinition Def(string id, string name, HudModuleKind kind, string group) =>
        new(id, name, kind, group, HudAnimationModuleCatalog.For(id));
}
