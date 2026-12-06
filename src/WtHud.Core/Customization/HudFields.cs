// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Telemetry;

namespace WtHud.Customization;

/// <summary>
/// 表达式可用的遥测字段目录。数值统一用快照的规范单位（km/h、m、m/s、deg、G、kg、s），
/// 显示换算由槽位的 unit/format 决定；这里不偷偷换单位。
/// </summary>
public static class HudFields
{
    private static readonly Dictionary<string, Func<TelemetrySnapshot, HudValue>> Map =
        new(StringComparer.OrdinalIgnoreCase)
        {
            // ---- 数值 ----
            ["ias"] = s => HudValue.FromNumber(s.IasKmh),
            ["iasKmh"] = s => HudValue.FromNumber(s.IasKmh),
            ["tas"] = s => HudValue.FromNumber(s.TasKmh),
            ["tasKmh"] = s => HudValue.FromNumber(s.TasKmh),
            ["mach"] = s => HudValue.FromNumber(s.Mach),
            ["alt"] = s => HudValue.FromNumber(s.AltM),
            ["altM"] = s => HudValue.FromNumber(s.AltM),
            ["vy"] = s => HudValue.FromNumber(s.VyMs),
            ["vyMs"] = s => HudValue.FromNumber(s.VyMs),
            ["aoa"] = s => HudValue.FromNumber(s.AoaDeg),
            ["aoaDeg"] = s => HudValue.FromNumber(s.AoaDeg),
            ["aos"] = s => HudValue.FromNumber(s.AosDeg),
            ["aosDeg"] = s => HudValue.FromNumber(s.AosDeg),
            ["ny"] = s => HudValue.FromNumber(s.NyG),
            ["gLoad"] = s => HudValue.FromNumber(s.NyG),
            ["rollRate"] = s => HudValue.FromNumber(s.RollRateDegS),
            ["rollRateDegS"] = s => HudValue.FromNumber(s.RollRateDegS),
            ["heading"] = s => HudValue.FromNumber(s.HeadingDeg),
            ["headingDeg"] = s => HudValue.FromNumber(s.HeadingDeg),
            ["fuel"] = s => HudValue.FromNumber(s.FuelKg),
            ["fuelKg"] = s => HudValue.FromNumber(s.FuelKg),
            ["fuel0"] = s => HudValue.FromNumber(s.Fuel0Kg),
            ["fuel0Kg"] = s => HudValue.FromNumber(s.Fuel0Kg),
            ["fuelFrac"] = s => HudValue.FromNumber(s.FuelFraction),
            ["radioAlt"] = s => Nullable(s.RadioAltM),
            ["radioAltM"] = s => Nullable(s.RadioAltM),
            ["gear"] = s => HudValue.FromNumber(s.GearPercent),
            ["gearPercent"] = s => HudValue.FromNumber(s.GearPercent),
            ["flaps"] = s => HudValue.FromNumber(s.FlapsPercent),
            ["flapsPercent"] = s => HudValue.FromNumber(s.FlapsPercent),
            ["airbrake"] = s => HudValue.FromNumber(s.AirbrakePercent),
            ["airbrakePercent"] = s => HudValue.FromNumber(s.AirbrakePercent),
            ["vne"] = s => Nullable(s.VneMs),
            ["vneMs"] = s => Nullable(s.VneMs),
            ["turnRate"] = s => Nullable(s.TurnRateDegS),
            ["turnRateDegS"] = s => Nullable(s.TurnRateDegS),
            ["pitch"] = s => Nullable(s.PitchDeg),
            ["pitchDeg"] = s => Nullable(s.PitchDeg),
            ["bank"] = s => Nullable(s.BankDeg),
            ["bankDeg"] = s => Nullable(s.BankDeg),
            ["flightPathAngle"] = s => HudValue.FromNumber(s.FlightPathAngleDeg),
            ["elapsed"] = s => HudValue.FromNumber(s.ElapsedSeconds),
            ["elapsedSeconds"] = s => HudValue.FromNumber(s.ElapsedSeconds),
            ["seq"] = s => HudValue.FromNumber(s.Seq),
            ["aoaIndexer"] = s => Nullable(s.AoaIndexer),

            // ---- 布尔 ----
            ["valid"] = s => HudValue.FromBool(s.Valid),
            ["inflight"] = s => HudValue.FromBool(s.InFlight),
            ["hasHeading"] = s => HudValue.FromBool(s.HasHeading),
            ["stateValid"] = s => HudValue.FromBool(s.Caps.StateValid),
            ["indicatorsValid"] = s => HudValue.FromBool(s.Caps.IndicatorsValid),
            ["hasNativeAttitude"] = s => HudValue.FromBool(s.Caps.HasNativeAttitude),
            ["hasAmmo"] = s => HudValue.FromBool(s.Caps.HasAmmo),
            ["hasFuelIndicator"] = s => HudValue.FromBool(s.Caps.HasFuelIndicator),
            ["hasAltimeterIndicator"] = s => HudValue.FromBool(s.Caps.HasAltimeterIndicator),
            ["hasVariometer"] = s => HudValue.FromBool(s.Caps.HasVariometer),

            // ---- 文本 ----
            ["vehicle"] = s => HudValue.FromText(s.VehicleType),
            ["vehicleType"] = s => HudValue.FromText(s.VehicleType),
        };

    public static bool Contains(string name) => Map.ContainsKey(name);

    public static bool TryGet(string name, TelemetrySnapshot snapshot, out HudValue value)
    {
        if (Map.TryGetValue(name, out var getter))
        {
            value = getter(snapshot);
            return true;
        }
        value = HudValue.Missing;
        return false;
    }

    /// <summary>字段名清单，给配置页/文档用。</summary>
    public static IReadOnlyCollection<string> Names => Map.Keys;

    private static HudValue Nullable(double? value) =>
        value.HasValue ? HudValue.FromNumber(value.Value) : HudValue.Missing;
}
