// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

namespace WtHud.Customization;

/// <summary>One read-only output of a runtime state machine (expression variable).</summary>
public sealed class HudStateVariableInfo
{
    public string Id { get; init; } = "";
    public string Label { get; init; } = "";
    /// <summary>bool | number</summary>
    public string Type { get; init; } = "bool";
    public string Description { get; init; } = "";
    public string Unit { get; init; } = "";
    public bool ReadOnly => true;
    public bool Ephemeral => true;
}

/// <summary>Metadata for one runtime state machine exposed to 1.0 expressions / the workbench.</summary>
public sealed class HudStateMachineInfo
{
    public string Id { get; init; } = "";
    public string Label { get; init; } = "";
    public string Description { get; init; } = "";
    public IReadOnlyList<string> States { get; init; } = Array.Empty<string>();
    public IReadOnlyList<HudStateVariableInfo> Outputs { get; init; } = Array.Empty<HudStateVariableInfo>();
}

/// <summary>
/// Read-only state-machine outputs exposed to HUD units and the workbench variable page.
/// This is the "state" half of the runtime variable bus: unlike writable controls in hud-bus.json
/// these values are derived every frame from the real state machines, are never persisted, and
/// are not editable from MFD or layout bus bindings. Existing runtime variable names
/// (alert_*, terrain_impact_*, formation_*, aim_blend) remain canonical.
/// </summary>
public static class HudStateMachines
{
    private static HudStateVariableInfo B(string id, string label, string description) => new()
    {
        Id = id, Label = label, Type = "bool", Description = description,
    };

    private static HudStateVariableInfo N(string id, string label, string description, string unit = "") => new()
    {
        Id = id, Label = label, Type = "number", Description = description, Unit = unit,
    };

    public static IReadOnlyList<HudStateMachineInfo> All { get; } = new[]
    {
        new HudStateMachineInfo
        {
            Id = "alert",
            Label = "告警状态机",
            Description = "超速 / 失速 / AOA / 下降率 / 低油量 / 拉起等告警的评估结果。布尔量表示当前是否告警；" +
                          "迟滞、驻留与阈值由运行时判定，表达式只读结果。",
            States = new[] { "正常", "告警" },
            Outputs = new[]
            {
                B("alert_overspeed", "超速告警", "超速告警生效时为 true"),
                B("alert_sinkrate", "下降率告警", "下降率（下沉率）告警生效时为 true"),
                B("alert_aoa", "AOA 告警", "AOA 警告生效时为 true"),
                B("alert_stall", "失速告警", "失速告警生效时为 true"),
                N("alert_stall_level", "失速告警等级", "失速告警等级：0 = 无，1 = 警告，2 = 硬失速", "level"),
                B("alert_bingo", "低油量告警", "低油量（Bingo）告警生效时为 true"),
                B("alert_pullup", "拉起告警", "PULL UP 拉起告警生效时为 true"),
                B("alert_edge", "边界告警", "边界告警生效时为 true"),
                B("alert_notice_warn", "提示警告色", "当前提示使用警告色时为 true"),
            },
        },
        new HudStateMachineInfo
        {
            Id = "terrain_impact",
            Label = "地形撞击状态机",
            Description = "基于 OfflineMap 前向 AGL 曲线的撞击预测监控：on-delay 后进入告警，带释放迟滞与 off-delay。" +
                          "TTI、闪烁速度与常亮判定都由监控状态机给出，表达式只读结果。",
            States = new[] { "安全", "预警中", "告警中" },
            Outputs = new[]
            {
                B("alert_terrain_impact", "撞击告警", "预测撞击告警生效时为 true（与 PULL UP 独立）"),
                N("terrain_impact_tti", "预计撞击时间", "预计撞击剩余秒数；未告警或不可用为 -1", "s"),
                N("terrain_impact_blink_speed", "闪烁速度", "告警 Cross 的闪烁速度；未告警时回退到 3.2", "Hz"),
                B("terrain_impact_steady", "持续点亮", "TTI 很小时为 true：Cross 不闪烁、保持常亮"),
            },
        },
        new HudStateMachineInfo
        {
            Id = "formation",
            Label = "编队状态机",
            Description = "僚机编队到位判定：Converge（收敛）→ Maintain（保持），手动解除进入 Disabled；" +
                          "回退带迟滞。相位仅在编队辅助开启且处于僚机编队流程时有值；长机或未开启时三态均为 false。" +
                          "编队辅助开关/模式用 formation_active、formation_has_guide 判断。",
            States = new[] { "收敛（Converge）", "保持（Maintain）", "已解除（Disabled）" },
            Outputs = new[]
            {
                B("formation_converge", "编队 · 收敛中", "尚未满足到位保持条件，正在收敛"),
                B("formation_maintain", "编队 · 保持中", "已满足到位条件并保持（40 m / 2 s 判定）"),
                B("formation_disabled", "编队 · 已解除", "僚机编队辅助开启且已手动解除（Disabled）"),
                B("formation_active", "编队辅助已开启", "编队辅助总开关开启（长机/僚机均可能为 true）"),
                B("formation_has_guide", "有编队引导", "当前存在编队引导目标"),
            },
        },
        new HudStateMachineInfo
        {
            Id = "turn_assist",
            Label = "转向辅助状态机",
            Description = "长机编队的转弯辅助状态机：Off → Arming（等方向）→ Active（已锁方向）。" +
                          "未启用或非长机（无 TurnAssist 提示）时 turn_assist_off = true。",
            States = new[] { "关闭（Off）", "等待方向（Arming）", "已锁定（Active）" },
            Outputs = new[]
            {
                B("turn_assist_off", "转向辅助 · 关闭", "当前没有转向辅助提示（未启用 / 非长机 / 已退出）"),
                B("turn_assist_arming", "转向辅助 · 等待方向", "已开启，等待坡度方向锁定的过渡阶段"),
                B("turn_assist_active", "转向辅助 · 已锁定", "方向已锁定，正在按目标坡度给出指令"),
            },
        },
        new HudStateMachineInfo
        {
            Id = "hud_hide",
            Label = "HUD 隐藏状态机",
            Description = "HudHideState：每个隐藏来源独立记 bool，任一为 true 即 hud_hidden。优先级 P0 手动 > P1 视角/人在回路 > P2 地图/记分板；" +
                          "Esc 只清 P2，F5/失焦/换局清全部。地面静止自动隐藏是渲染条件，不在本状态机内。",
            States = new[] { "显示中", "隐藏中" },
            Outputs = new[]
            {
                B("hud_hidden", "HUD 隐藏（聚合）", "任一隐藏来源生效时为 true"),
                B("hud_hidden_manual", "隐藏 · 手动按住（P0）", "按住隐藏键（默认 U）超过 220 ms 生效"),
                B("hud_hidden_view", "隐藏 · 视角（P1）", "座舱 / 机头 / 导引头 / 吊舱按各自开关隐藏"),
                B("hud_hidden_manloop", "隐藏 · 人在回路（P1）", "武器操作员视角锁存隐藏"),
                B("hud_hidden_map", "隐藏 · 地图（P2）", "按住地图键（默认 M）时隐藏"),
                B("hud_hidden_scoreboard", "隐藏 · 记分板（P2）", "记分板键（默认 TAB）切换锁存"),
            },
        },
        new HudStateMachineInfo
        {
            Id = "view",
            Label = "视角状态机",
            Description = "PodViewState：V 键循环或直键切换后的当前视角（Third / Seeker / Pod / Cockpit / Nose）；" +
                          "五个布尔输出互斥（吊舱视角下 view_pod = true，不区分吊舱序号）。",
            States = new[] { "第三人称（Third）", "导引头（Seeker）", "吊舱（Pod）", "座舱（Cockpit）", "机头（Nose）" },
            Outputs = new[]
            {
                B("view_third", "第三人称", "当前视角为第三人称"),
                B("view_seeker", "导引头", "当前视角为导引头（电视/红外制导头）"),
                B("view_pod", "吊舱", "当前视角为瞄准吊舱（可能有 1–2 个）"),
                B("view_cockpit", "座舱", "当前视角为座舱"),
                B("view_nose", "机头", "当前视角为机头视角"),
            },
        },
    };

    public static IEnumerable<HudStateVariableInfo> Outputs => All.SelectMany(m => m.Outputs);

    public static IEnumerable<string> OutputIds => Outputs.Select(o => o.Id).Distinct(StringComparer.OrdinalIgnoreCase);

    private static Dictionary<string, HudStateMachineInfo?> _byOutput = BuildIndex();

    private static Dictionary<string, HudStateMachineInfo?> BuildIndex()
    {
        var map = new Dictionary<string, HudStateMachineInfo?>(StringComparer.OrdinalIgnoreCase);
        foreach (var machine in All)
            foreach (var output in machine.Outputs)
                map[output.Id] = machine;
        return map;
    }

    public static bool Contains(string? id) => !string.IsNullOrWhiteSpace(id) && _byOutput.ContainsKey(id);

    public static HudStateMachineInfo? MachineOf(string? outputId) =>
        outputId is not null && _byOutput.TryGetValue(outputId, out var m) ? m : null;

    public static HudStateVariableInfo? FindOutput(string? id) =>
        string.IsNullOrWhiteSpace(id)
            ? null
            : All.SelectMany(m => m.Outputs).FirstOrDefault(o => string.Equals(o.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>State-machine outputs as an expression-variable dictionary (read-only snapshot).</summary>
    public static IReadOnlyDictionary<string, HudValue> AsVariables(HudRuntimeState state)
    {
        var all = HudRuntimeVariables.Create(null, state);
        var result = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in OutputIds)
            if (all.TryGetValue(id, out var value)) result[id] = value;
        return result;
    }
}
