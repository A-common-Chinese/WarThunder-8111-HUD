// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Hud;

namespace WtHud.Input;

/// <summary>
/// 键位冲突检测：同一个组合键不能同时绑到两个互不相干的动作。
/// <para>少数动作是**故意同键**的（吊舱/第三人称组合键、减速板/人在回路的飞机-直升机备用键），
/// 这些在白名单里；其余重复一律算冲突。</para>
/// <para>键值比较用 <see cref="KeyBinding.SameAs"/>，修饰键不同不算冲突（V 与 CTRL+V 可以共存）。</para>
/// </summary>
public static class KeyConflicts
{
    public readonly record struct Slot(string Field, string LabelKey, string Value);

    /// <summary>所有键位行（顺序与「按键」页一致）。空值也列出，由调用方过滤。</summary>
    public static IReadOnlyList<Slot> Slots(HudConfig c) => new[]
    {
        new Slot("PitchZeroKey", "row.keyPitchZero", c.PitchZeroKey),
        new Slot("BankFlipKey", "row.keyBankFlip", c.BankFlipKey),
        new Slot("BodyFixedKey", "row.keyBodyFixed", c.BodyFixedKey),
        new Slot("ResetKey", "row.keyReset", c.ResetKey),
        new Slot("StallKey", "row.keyStall", c.StallKey),
        new Slot("ShowKey", "row.keyShow", c.ShowKey),
        new Slot("ZoomKey", "row.keyZoom", c.ZoomKey),
        new Slot("ViewKey", "row.keyView", c.ViewKey),
        new Slot("MapKey", "row.keyMap", c.MapKey),
        new Slot("ScoreboardKey", "row.keyScore", c.ScoreboardKey),
        new Slot("AirbrakeKey", "row.keyBrake", c.AirbrakeKey),
        new Slot("AirbrakeKeyHeli", "row.keyBrake", c.AirbrakeKeyHeli),
        new Slot("SaveKey", "row.keySave", c.SaveKey),
        new Slot("CursorHoleKey", "row.keyHole", c.CursorHoleKey),
        new Slot("SettingsKey", "row.keySettings", c.SettingsKey),
        new Slot("FormationKey", "row.keyFormation", c.FormationKey),
        new Slot("ExitKey", "row.keyExit", c.ExitKey),
        new Slot("HoldHideKey", "row.keyHoldHide", c.HoldHideKey),
        new Slot("SeekerViewKey", "row.keySeeker", c.SeekerViewKey),
        new Slot("PodViewKey", "row.keyPod", c.PodViewKey),
        new Slot("TpsViewKey", "row.keyTps", c.TpsViewKey),
        new Slot("SeekerToggleKey", "row.keySeekerToggle", c.SeekerToggleKey),
        new Slot("ManLoopKey", "row.keyManLoop", c.ManLoopKey),
        new Slot("ManLoopKeyHeli", "row.keyManLoopHeli", c.ManLoopKeyHeli),
        new Slot("AoaIndexerCheckKey", "row.keyAoaCheck", c.AoaIndexerCheckKey),
        new Slot("HideResetKey", "row.keyHideReset", c.HideResetKey),
    };

    /// <summary>「按键」页的 labelKey → 配置字段；不是键位行时返回 null。</summary>
    public static string? FieldOfLabelKey(string labelKey) => labelKey switch
    {
        "row.keyPitchZero" => "PitchZeroKey",
        "row.keyBankFlip" => "BankFlipKey",
        "row.keyBodyFixed" => "BodyFixedKey",
        "row.keyReset" => "ResetKey",
        "row.keyStall" => "StallKey",
        "row.keyShow" => "ShowKey",
        "row.keyZoom" => "ZoomKey",
        "row.keyView" => "ViewKey",
        "row.keyMap" => "MapKey",
        "row.keyScore" => "ScoreboardKey",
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
        _ => null,
    };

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
