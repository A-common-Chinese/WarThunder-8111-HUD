// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3.0 or later.

using WtHud.Hud;

namespace WtHud.Input;

/// <summary>
/// 键位冲突检测：同一个组合键不能同时绑到两个互不相干的动作。
/// <para>少数动作是**故意同键**的（吊舱/第三人称组合键、减速板/人在回路的飞机-直升机备用键），
/// 这些在白名单里；其余重复一律算冲突。</para>
/// <para>键值比较用 <see cref="KeyBinding.SameAs"/>，修饰键不同不算冲突（V 与 CTRL+V 可以共存）。</para>
/// <para>每个槽位还带一个 <see cref="Slot.Mode"/>：<c>toggle</c> = 开关键位（按一下锁存），
/// <c>hold</c> = 长按键位（按住生效、松开恢复），<c>trigger</c> = 一次性触发（保存/校准/切换视角等）。
/// 空字符串 = 未绑定，不参与冲突检测。</para>
/// </summary>
public static class KeyConflicts
{
    public readonly record struct Slot(string Field, string LabelKey, string Value, string Mode = "trigger");

    // 槽位定义（字段名 / 行标签 / 模式）。顺序与「按键」页尽量一致；校准页独有的四个键放在最后。
    private static readonly (string Field, string LabelKey, string Mode)[] Defs =
    {
        // ---- 有状态动作：每个动作「开关键位 + 长按键位」两个槽 ----
        ("ShowKey", "row.keyShow", "toggle"),
        ("HoldHideKey", "row.keyHoldHide", "hold"),
        ("ZoomKey", "row.keyZoom", "toggle"),
        ("AimHoldKey", "row.keyAimHold", "hold"),
        ("MapToggleKey", "row.keyMapToggle", "toggle"),
        ("MapKey", "row.keyMap", "hold"),
        ("ScoreboardKey", "row.keyScore", "toggle"),
        ("ScoreboardHoldKey", "row.keyScoreHold", "hold"),
        ("BodyFixedKey", "row.keyBodyFixed", "toggle"),
        ("BodyFixedHoldKey", "row.keyBodyFixedHold", "hold"),
        // ---- 单键动作 ----
        ("ViewKey", "row.keyView", "trigger"),
        ("AirbrakeKey", "row.keyBrake", "trigger"),
        ("AirbrakeKeyHeli", "row.keyBrake", "trigger"),
        ("SaveKey", "row.keySave", "trigger"),
        ("CursorHoleKey", "row.keyHole", "trigger"),
        ("SettingsKey", "row.keySettings", "trigger"),
        ("FormationKey", "row.keyFormation", "trigger"),
        ("ExitKey", "row.keyExit", "trigger"),
        ("SeekerViewKey", "row.keySeeker", "trigger"),
        ("PodViewKey", "row.keyPod", "trigger"),
        ("TpsViewKey", "row.keyTps", "trigger"),
        ("SeekerToggleKey", "row.keySeekerToggle", "trigger"),
        ("ManLoopKey", "row.keyManLoop", "trigger"),
        ("ManLoopKeyHeli", "row.keyManLoopHeli", "trigger"),
        ("AoaIndexerCheckKey", "row.keyAoaCheck", "trigger"),
        ("HideResetKey", "row.keyHideReset", "trigger"),
        ("FormationTurnAssistKey", "row.turnKey", "trigger"),
        // 布局 / 视场角步进键（原固定组合；Ctrl+Alt+R 已删除）
        ("LayoutUpKey", "row.keyLayoutUp", "trigger"),
        ("LayoutDownKey", "row.keyLayoutDown", "trigger"),
        ("FovNarrowKey", "row.keyFovNarrow", "trigger"),
        ("FovWideKey", "row.keyFovWide", "trigger"),
        // 校准页独有（BodyFixed 已在上面）
        ("PitchZeroKey", "row.keyPitchZero", "trigger"),
        ("BankFlipKey", "row.keyBankFlip", "trigger"),
        ("ResetKey", "row.keyReset", "trigger"),
    };

    private static string ValueOf(HudConfig c, string field) => field switch
    {
        "ShowKey" => c.ShowKey,
        "HoldHideKey" => c.HoldHideKey,
        "ZoomKey" => c.ZoomKey,
        "AimHoldKey" => c.AimHoldKey,
        "MapToggleKey" => c.MapToggleKey,
        "MapKey" => c.MapKey,
        "ScoreboardKey" => c.ScoreboardKey,
        "ScoreboardHoldKey" => c.ScoreboardHoldKey,
        "BodyFixedKey" => c.BodyFixedKey,
        "BodyFixedHoldKey" => c.BodyFixedHoldKey,
        "ViewKey" => c.ViewKey,
        "AirbrakeKey" => c.AirbrakeKey,
        "AirbrakeKeyHeli" => c.AirbrakeKeyHeli,
        "SaveKey" => c.SaveKey,
        "CursorHoleKey" => c.CursorHoleKey,
        "SettingsKey" => c.SettingsKey,
        "FormationKey" => c.FormationKey,
        "ExitKey" => c.ExitKey,
        "SeekerViewKey" => c.SeekerViewKey,
        "PodViewKey" => c.PodViewKey,
        "TpsViewKey" => c.TpsViewKey,
        "SeekerToggleKey" => c.SeekerToggleKey,
        "ManLoopKey" => c.ManLoopKey,
        "ManLoopKeyHeli" => c.ManLoopKeyHeli,
        "AoaIndexerCheckKey" => c.AoaIndexerCheckKey,
        "HideResetKey" => c.HideResetKey,
        "FormationTurnAssistKey" => c.FormationTurnAssistKey,
        "LayoutUpKey" => c.LayoutUpKey,
        "LayoutDownKey" => c.LayoutDownKey,
        "FovNarrowKey" => c.FovNarrowKey,
        "FovWideKey" => c.FovWideKey,
        "PitchZeroKey" => c.PitchZeroKey,
        "BankFlipKey" => c.BankFlipKey,
        "ResetKey" => c.ResetKey,
        _ => "",
    };

    /// <summary>所有键位行（顺序见 <see cref="Defs"/>）。空值也列出，由调用方过滤。</summary>
    public static IReadOnlyList<Slot> Slots(HudConfig c)
    {
        var list = new List<Slot>(Defs.Length);
        foreach (var d in Defs) list.Add(new Slot(d.Field, d.LabelKey, ValueOf(c, d.Field), d.Mode));
        return list;
    }

    /// <summary>「按键」页的 labelKey → 配置字段；不是键位行时返回 null。</summary>
    public static string? FieldOfLabelKey(string labelKey) => labelKey switch
    {
        "row.keyPitchZero" => "PitchZeroKey",
        "row.keyBankFlip" => "BankFlipKey",
        "row.keyBodyFixed" => "BodyFixedKey",
        "row.keyBodyFixedHold" => "BodyFixedHoldKey",
        "row.keyReset" => "ResetKey",
        "row.keyShow" => "ShowKey",
        "row.keyZoom" => "ZoomKey",
        "row.keyAimHold" => "AimHoldKey",
        "row.keyView" => "ViewKey",
        "row.keyMap" => "MapKey",
        "row.keyMapToggle" => "MapToggleKey",
        "row.keyScore" => "ScoreboardKey",
        "row.keyScoreHold" => "ScoreboardHoldKey",
        "row.keyBrake" => "AirbrakeKey",
        "row.keySave" => "SaveKey",
        "row.keyHole" => "CursorHoleKey",
        "row.keySettings" => "SettingsKey",
        "row.keyFormation" => "FormationKey",
        "row.keyExit" => "ExitKey",
        "row.keyHoldHide" => "HoldHideKey",
        "row.keySeeker" => "SeekerViewKey",
        "row.keyPod" => "PodViewKey",
        "row.keyTps" => "TpsViewKey",
        "row.keySeekerToggle" => "SeekerToggleKey",
        "row.keyManLoop" => "ManLoopKey",
        "row.keyManLoopHeli" => "ManLoopKeyHeli",
        "row.keyAoaCheck" => "AoaIndexerCheckKey",
        "row.keyHideReset" => "HideResetKey",
        "row.turnKey" => "FormationTurnAssistKey",
        "row.keyLayoutUp" => "LayoutUpKey",
        "row.keyLayoutDown" => "LayoutDownKey",
        "row.keyFovNarrow" => "FovNarrowKey",
        "row.keyFovWide" => "FovWideKey",
        _ => null,
    };

    /// <summary>槽位类型：toggle（开关键位）/ hold（长按键位）/ trigger（一次性触发）。</summary>
    public static string ModeOfField(string field)
    {
        foreach (var d in Defs) if (d.Field == field) return d.Mode;
        return "trigger";
    }

    public static string ModeOfLabelKey(string labelKey) =>
        FieldOfLabelKey(labelKey) is { } f ? ModeOfField(f) : "trigger";

    /// <summary>该字段的出厂默认值（新 HudConfig 的值；空串表示默认未绑定）。</summary>
    public static string DefaultOfField(string field)
    {
        var p = typeof(HudConfig).GetProperty(field);
        return p?.GetValue(new HudConfig()) as string ?? "";
    }

    /// <summary>
    /// 如果把 <paramref name="field"/> 改成 <paramref name="value"/>，会撞上的另一个键位。
    /// 没有冲突返回 null。空值 / 只会是修饰键的值不参与比较。
    /// </summary>
    public static Slot? FindConflict(HudConfig cfg, string field, string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var probe = KeyBinding.Parse(value, 0, value);
        if (probe.VirtualKey == 0) return null;

        foreach (var slot in Slots(cfg))
        {
            if (slot.Field == field) continue;
            if (string.IsNullOrWhiteSpace(slot.Value)) continue;
            if (Allowed(field, slot.Field)) continue;
            var other = KeyBinding.Parse(slot.Value, 0, slot.Value);
            if (other.VirtualKey != 0 && probe.SameAs(other)) return slot;
        }
        return null;
    }

    /// <summary>当前配置里的所有冲突对（同一对只报一次）。</summary>
    public static IReadOnlyList<(Slot A, Slot B)> All(HudConfig cfg)
    {
        var list = new List<(Slot, Slot)>();
        var slots = Slots(cfg);
        for (var i = 0; i < slots.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(slots[i].Value)) continue;
            var a = KeyBinding.Parse(slots[i].Value, 0, slots[i].Value);
            if (a.VirtualKey == 0) continue;
            for (var j = i + 1; j < slots.Count; j++)
            {
                if (string.IsNullOrWhiteSpace(slots[j].Value)) continue;
                if (Allowed(slots[i].Field, slots[j].Field)) continue;
                var b = KeyBinding.Parse(slots[j].Value, 0, slots[j].Value);
                if (b.VirtualKey != 0 && a.SameAs(b)) list.Add((slots[i], slots[j]));
            }
        }
        return list;
    }

    /// <summary>故意允许同键的动作对。</summary>
    private static bool Allowed(string a, string b) =>
        (a, b) switch
        {
            ("PodViewKey", "TpsViewKey") or ("TpsViewKey", "PodViewKey") => true,
            ("AirbrakeKey", "AirbrakeKeyHeli") or ("AirbrakeKeyHeli", "AirbrakeKey") => true,
            ("ManLoopKey", "ManLoopKeyHeli") or ("ManLoopKeyHeli", "ManLoopKey") => true,
            _ => false,
        };
}
