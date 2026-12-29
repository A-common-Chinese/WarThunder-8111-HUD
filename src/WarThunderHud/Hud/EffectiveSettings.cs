// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

namespace WtHud.Hud;

/// <summary>某个数值当前来自哪一层（详情页/诊断显示用）。</summary>
public enum ValueSource
{
    /// <summary>三层都没有非零值。</summary>
    None,
    /// <summary>机型覆盖（perVehicleOverrides），只影响这一台。</summary>
    Override,
    /// <summary>机型档案（airframes.json）。</summary>
    Profile,
    /// <summary>全局配置，影响所有没覆盖的机型。</summary>
    Global,
}

/// <summary>
/// 运行时生效值：机型覆盖（perVehicleOverrides）→ 机型档案（airframes.json）→ 全局配置。
///
/// 面板里「按机型」改的值必须在这里生效，否则 HUD 实际用的是旧口径，
/// 而面板只是显示了一组没接线的数字（v0.3.1 的 bug：7 项参数只在面板里存在）。
/// </summary>
public static class EffectiveSettings
{
    public static double PitchZeroDeg(HudConfig cfg, string? vehicle) =>
        SettingsRouter.GetForVehicle(cfg, vehicle, "row.pitchzero", cfg.PitchZeroDeg);

    public static double BankTrimDeg(HudConfig cfg, string? vehicle) =>
        SettingsRouter.GetForVehicle(cfg, vehicle, "row.bankTrim", cfg.BankTrimDeg);

    public static double FpmTrimDeg(HudConfig cfg, string? vehicle) =>
        SettingsRouter.GetForVehicle(cfg, vehicle, "row.fpmTrim", cfg.FpmTrimDeg);

    public static double AoaWarnDeg(HudConfig cfg, string? vehicle, AirframeProfile profile) =>
        SettingsRouter.GetForVehicle(cfg, vehicle, "row.aoaWarn",
            profile.AoaWarn > 0 ? profile.AoaWarn : cfg.AoaWarnDeg);

    /// <summary>
    /// 固定兜底 IAS 阈值（绝对 km/h；不是 VNE）。优先级：机型覆盖 > 档案 overspeedIas > 全局。
    /// </summary>
    public static double OverspeedKmh(HudConfig cfg, string? vehicle, AirframeProfile profile) =>
        SettingsRouter.GetForVehicle(cfg, vehicle, "row.overspeedIas",
            profile.OverspeedIas > 0 ? profile.OverspeedIas : cfg.OverspeedKmh);

    /// <summary>固定兜底 Mach 阈值（绝对 Mach；不是 MNE）。优先级：机型覆盖 > 档案 overspeedMach > 全局。</summary>
    public static double OverspeedMach(HudConfig cfg, string? vehicle, AirframeProfile profile) =>
        SettingsRouter.GetForVehicle(cfg, vehicle, "row.overspeedMach",
            profile.OverspeedMach > 0 ? profile.OverspeedMach : cfg.OverspeedMach);

    /// <summary>
    /// Fixed fallback that participates in the live/replay alert. When the aircraft has a
    /// real VNE from the cockpit or the limits table, the global default 1400 km/h is only a
    /// fallback for missing data — it must NOT clamp the structural limit (F-15EX MNE 2.55
    /// was triggering at Mach 1.80 because of it). Only an explicit per-aircraft fixed value
    /// (row.overspeedIas override or airframes.overspeedIas) still participates with VNE.
    /// When VNE is missing, the global fixed value is used as before.
    /// </summary>
    public static double OverspeedFallbackIas(HudConfig cfg, string? vehicle, AirframeProfile profile, double vneKmh)
    {
        if (vneKmh > 0)
        {
            if (SettingsRouter.TryGetForVehicle(cfg, vehicle, "row.overspeedIas", out var overridden))
                return Math.Max(0, overridden);
            return profile.OverspeedIas > 0 ? profile.OverspeedIas : 0;
        }
        return OverspeedKmh(cfg, vehicle, profile);
    }

    /// <summary>Mach counterpart of <see cref="OverspeedFallbackIas"/>.</summary>
    public static double OverspeedFallbackMach(HudConfig cfg, string? vehicle, AirframeProfile profile, double mne)
    {
        if (mne > 0)
        {
            if (SettingsRouter.TryGetForVehicle(cfg, vehicle, "row.overspeedMach", out var overridden))
                return Math.Max(0, overridden);
            return profile.OverspeedMach > 0 ? profile.OverspeedMach : 0;
        }
        return OverspeedMach(cfg, vehicle, profile);
    }

    /// <summary>预测提前量 t（秒，默认 5，范围 0..10）。可全局设置，也可按机型覆盖。</summary>
    public static double OverspeedLookaheadS(HudConfig cfg, string? vehicle)
    {
        var v = SettingsRouter.GetForVehicle(cfg, vehicle, "row.overspeedLookahead", cfg.OverspeedLookaheadS);
        if (double.IsNaN(v) || double.IsInfinity(v)) v = 5.0;
        return Math.Clamp(v, 0.0, 10.0);
    }

    /// <summary>IAS 安全余量 Δ（km/h，≥ 0）。可全局设置，也可按机型覆盖。</summary>
    public static double OverspeedMarginKmh(HudConfig cfg, string? vehicle)
    {
        var v = SettingsRouter.GetForVehicle(cfg, vehicle, "row.overspeedMarginIas", cfg.OverspeedMarginKmh);
        return double.IsFinite(v) ? Math.Clamp(v, 0.0, 500.0) : 15.0;
    }

    /// <summary>Mach 安全余量 Δ（≥ 0）。可全局设置，也可按机型覆盖。</summary>
    public static double OverspeedMarginMach(HudConfig cfg, string? vehicle)
    {
        var v = SettingsRouter.GetForVehicle(cfg, vehicle, "row.overspeedMarginMach", cfg.OverspeedMarginMach);
        return double.IsFinite(v) ? Math.Clamp(v, 0.0, 1.0) : 0.02;
    }

    /// <summary>
    /// 生效 VNE（IAS km/h；0 = 无数据）。8111 座舱 <c>vne</c>（m/s→km/h）是 VNE 原始数值的
    /// <b>最高优先级</b>（高于 airframes.json 手填 <c>vneIas</c>）；其后才是 airframes 手动值、
    /// 最后是 aircraft-limits.json 的拉取值。
    /// </summary>
    public static double VneIasKmh(HudConfig cfg, string? vehicle, AirframeProfile profile, double? cockpitVneMs = null)
    {
        if (cockpitVneMs is double vm && double.IsFinite(vm) && vm > 10) return vm * 3.6;
        if (profile.VneIas > 0) return profile.VneIas;
        return AircraftLimitDb.Get(vehicle).VneIasKmh;
    }

    /// <summary>
    /// 生效 MNE（Mach；0 = 无数据）。8111 不提供 MNE，所以顺序是 airframes.json <c>vneMach</c>
    /// 手动值 → aircraft-limits.json 拉取值。<b>绝不从 VNE / 当地声速反推 MNE</b>：
    /// 没有 MNE 数据时，Mach 路不启用动态预测（只保留绝对固定兜底）。
    /// </summary>
    public static double VneMach(HudConfig cfg, string? vehicle, AirframeProfile profile)
    {
        if (profile.VneMach > 0) return profile.VneMach;
        return AircraftLimitDb.Get(vehicle).VneMach;
    }

    public static double StallAoaDeg(HudConfig cfg, string? vehicle, AirframeProfile profile) =>
        SettingsRouter.GetForVehicle(cfg, vehicle, "row.stallAoa",
            profile.StallAoa > 0 ? profile.StallAoa : cfg.StallAoaDeg);

    /// <summary>
    /// AOA 指示器量纲：机型覆盖（自检结果或面板手选）&gt; 全局默认。
    /// <para>0 = 归一 / 1 = 度数 / 2 = 关闭。未自检、未手选的机型拿到 0，行为与 0.5.10 一致。</para>
    /// </summary>
    public static AoaIndexerUnit AoaIndexerUnit(HudConfig cfg, string? vehicle) =>
        SettingsRouter.GetForVehicle(cfg, vehicle, "row.aoaIndexer", cfg.AoaIndexerUnit) switch
        {
            <= 0 => WtHud.Hud.AoaIndexerUnit.Default,
            1 => WtHud.Hud.AoaIndexerUnit.Degrees,
            2 => WtHud.Hud.AoaIndexerUnit.Off,
            _ => WtHud.Hud.AoaIndexerUnit.Default,   // 手改 json 写成 9 也回落旧行为
        };

    /// <summary>下降率告警阈值（m/s，正值）：机型覆盖 > 机型档案 > 全局（0 时由调用方回退 40）。</summary>
    public static double SinkRateMs(HudConfig cfg, string? vehicle, AirframeProfile profile) =>
        SettingsRouter.GetForVehicle(cfg, vehicle, "row.sinkRate",
            profile.SinkRate > 0 ? profile.SinkRate : cfg.SinkRateMs);

    /// <summary>PULL UP 提前量（秒，TTI 小于它触发）：机型覆盖 > 机型档案 > 全局（0 = 默认 5）。</summary>
    public static double PullUpTtiS(HudConfig cfg, string? vehicle, AirframeProfile profile) =>
        SettingsRouter.GetForVehicle(cfg, vehicle, "row.pullUp",
            profile.PullUpTti > 0 ? profile.PullUpTti : cfg.PullUpTtiS);

    /// <summary>
    /// 解析「某一台机型」的生效值和来源：覆盖 &gt; 档案 &gt; 全局。
    /// 详情页必须按这个顺序显示，否则全局值被显示成「默认」，看起来像没生效。
    /// </summary>
    public static (double Value, ValueSource Source) Resolve(
        HudConfig cfg, string? vehicle, string key, double profileValue, double globalValue)
    {
        if (SettingsRouter.TryGetForVehicle(cfg, vehicle, key, out var overridden))
            return (overridden, ValueSource.Override);
        if (profileValue > 0)
            return (profileValue, ValueSource.Profile);
        if (globalValue > 0)
            return (globalValue, ValueSource.Global);
        return (0, ValueSource.None);
    }
}
