// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using WtHud.Telemetry;

namespace WtHud.Customization;

/// <summary>
/// 表达式可用的遥测字段目录。数值统一用快照的规范单位（km/h、m、m/s、deg、G、kg、s），
/// 显示换算由槽位的 unit/format 决定；这里不偷偷换单位（仅 8111 的 0..1 指示量换算为 %、
/// m/s 空速换算为 km/h，并在 HudFieldCatalog 的说明里写明原始值）。
/// 名称、原始输出（/state M 等）、单位和说明的完整清单见 <see cref="HudFieldCatalog"/>。
/// </summary>
public static class HudFields
{
    private static readonly Dictionary<string, Func<TelemetrySnapshot, HudValue>> Map = BuildMap();

    private static Dictionary<string, Func<TelemetrySnapshot, HudValue>> BuildMap()
    {
        var m = new Dictionary<string, Func<TelemetrySnapshot, HudValue>>(StringComparer.OrdinalIgnoreCase)
        {
            // ---- 原有字段（名字/单位/行为保持不变） ----
            ["ias"] = s => HudValue.FromNumber(s.IasKmh),
            ["iasKmh"] = s => HudValue.FromNumber(s.IasKmh),
            // 派生：IAS 短窗加速度（m/s²；告警循环写入，见 TelemetrySnapshot.IasAccelMs2）。
            ["iasAccel"] = s => HudValue.FromNumber(s.IasAccelMs2),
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
            ["vehicle"] = s => HudValue.FromText(s.VehicleType),
            ["vehicleType"] = s => HudValue.FromText(s.VehicleType),
            ["poiX"] = s => Nullable(s.PoiX),
            ["poiY"] = s => Nullable(s.PoiY),
            ["poiValid"] = s => HudValue.FromBool(s.PoiX.HasValue && s.PoiY.HasValue),
            ["terrainElevation"] = s => Nullable(s.TerrainElevationM),
            ["terrainAgl"] = s => Nullable(s.TerrainAglM),
            // Effective AGL is resolved once per frame by the live loop (radio → 400 ms hold → terrain).
            // Fall back to the immediate priority only for synthetic snapshots (selftests/fixtures).
            ["agl"] = s => s.EffectiveAglM is double ea ? HudValue.FromNumber(ea)
                : s.RadioAltM is double ra ? HudValue.FromNumber(ra) : Nullable(s.TerrainAglM),
            ["aglSource"] = s => !string.IsNullOrEmpty(s.AglSource) ? HudValue.FromText(s.AglSource)
                : s.RadioAltM.HasValue ? HudValue.FromText("radio")
                : s.TerrainAglM.HasValue ? HudValue.FromText("terrain") : HudValue.Missing,
        };

        // ---- /state aliases for duplicated concepts (existing legacy names remain) ----
        m["mach.state"] = s => HudValue.FromNumber(s.Mach);
        m["gear.state"] = s => HudValue.FromNumber(s.GearPercent);
        m["flaps.state"] = s => HudValue.FromNumber(s.FlapsPercent);
        m["airbrake.state"] = s => HudValue.FromNumber(s.AirbrakePercent);
        m["fuel.state"] = s => HudValue.FromNumber(s.FuelKg);
        m["aileron.state"] = s => Nullable(s.AileronPercent);
        m["elevator.state"] = s => Nullable(s.ElevatorPercent);
        m["rudder.state"] = s => Nullable(s.RudderPercent);

        // ---- /state engine families ----
        var stateEngine = new (string Key, string Fmt, double Scale)[]
        {
            ("throttle", "throttle {0}, %", 1),
            ("rpm", "RPM {0}", 1),
            ("thrust", "thrust {0}, kgs", 1),
            ("manifold", "manifold pressure {0}, atm", 1),
            ("oilTemp", "oil temp {0}, C", 1),
            ("waterTemp", "water temp {0}, C", 1),
            ("power", "power {0}, hp", 1),
            ("efficiency", "efficiency {0}, %", 1),
            ("mixture", "mixture {0}, %", 1),
            ("radiator", "radiator {0}, %", 1),
            ("magneto", "magneto {0}", 1),
            ("pitch", "pitch {0}, deg", 1),
        };
        foreach (var fam in stateEngine)
        {
            for (int e = 1; e <= 4; e++)
            {
                int ee = e;
                string rawKey = string.Format(CultureInfo.InvariantCulture, fam.Fmt, ee);
                m[$"{fam.Key}{ee}.state"] = s => Scaled(s.StateNumbers, rawKey, fam.Scale);
            }
        }

        // ---- /indicators fields (numeric; scales documented in the catalog) ----
        var indicators = new (string Name, string RawKey, double Scale)[]
        {
            ("gear.indicators", "gears", 100),
            ("gear1.indicators", "gears1", 100),
            ("gearLampDown.indicators", "gear_lamp_down", 1),
            ("gearLampUp.indicators", "gear_lamp_up", 1),
            ("gearLampOff.indicators", "gear_lamp_off", 1),
            ("gearsLamp.indicators", "gears_lamp", 1),
            ("flaps.indicators", "flaps", 100),
            ("flaps1.indicators", "flaps1", 100),
            ("flapsIndicator.indicators", "flaps_indicator", 100),
            ("airbrake.indicators", "airbrake_indicator", 100),
            ("airbrakeLever.indicators", "airbrake_lever", 100),
            ("mach.indicators", "mach", 1),
            ("speed.indicators", "speed", 3.6),
            ("fuel.indicators", "fuel", 1),
            ("fuel1.indicators", "fuel1", 1),
            ("throttle.indicators", "throttle", 100),
            ("throttle1.indicators", "throttle1", 100),
            ("throttle2.indicators", "throttle2", 100),
            ("throttle3.indicators", "throttle3", 100),
            ("rpm.indicators", "rpm", 1),
            ("rpm1.indicators", "rpm1", 1),
            ("rpmMin.indicators", "rpm_min", 1),
            ("rpm1Min.indicators", "rpm1_min", 1),
            ("rpmHour.indicators", "rpm_hour", 1),
            ("rpm1Hour.indicators", "rpm1_hour", 1),
            ("oilPressure.indicators", "oil_pressure", 1),
            ("oilPressure1.indicators", "oil_pressure1", 1),
            ("headTemp.indicators", "head_temperature", 1),
            ("headTemp1.indicators", "head_temperature1", 1),
            ("waterTemp.indicators", "water_temperature", 1),
            ("waterTemp1.indicators", "water_temperature1", 1),
            ("fuelPressure.indicators", "fuel_pressure", 1),
            ("fuelPressure1.indicators", "fuel_pressure1", 1),
            ("gMeter.indicators", "g_meter", 1),
            ("gMeterMin.indicators", "g_meter_min", 1),
            ("gMeterMax.indicators", "g_meter_max", 1),
            ("vario.indicators", "vario", 1),
            ("altimeterHour.indicators", "altitude_hour", 1),
            ("altimeterMin.indicators", "altitude_min", 1),
            ("altimeter10k.indicators", "altitude_10k", 1),
            ("clockHour.indicators", "clock_hour", 1),
            ("clockMin.indicators", "clock_min", 1),
            ("clockSec.indicators", "clock_sec", 1),
            ("compass1.indicators", "compass1", 1),
            ("compass2.indicators", "compass2", 1),
            ("bank1.indicators", "bank1", 1),
            ("pedals1.indicators", "pedals1", 1),
            ("pedals2.indicators", "pedals2", 1),
            ("pedals3.indicators", "pedals3", 1),
            ("pedals4.indicators", "pedals4", 1),
            ("pedals5.indicators", "pedals5", 1),
            ("pedals6.indicators", "pedals6", 1),
            ("pedals7.indicators", "pedals7", 1),
            ("pedals8.indicators", "pedals8", 1),
            ("stickAilerons1.indicators", "stick_ailerons1", 1),
            ("stickElevator1.indicators", "stick_elevator1", 1),
            ("weapon1.indicators", "weapon1", 1),
            ("weapon2.indicators", "weapon2", 1),
            ("weapon3.indicators", "weapon3", 1),
            ("weapon4.indicators", "weapon4", 1),
            ("weaponLockLamp2.indicators", "weapon_lock_lamp2", 1),
            ("blister1.indicators", "blister1", 1),
            ("blister2.indicators", "blister2", 1),
            ("blister3.indicators", "blister3", 1),
            ("blister4.indicators", "blister4", 1),
            ("blister5.indicators", "blister5", 1),
            ("blister6.indicators", "blister6", 1),
            ("blister7.indicators", "blister7", 1),
            ("blister8.indicators", "blister8", 1),
            ("blister9.indicators", "blister9", 1),
            ("blister10.indicators", "blister10", 1),
            ("blister11.indicators", "blister11", 1),
            ("blister12.indicators", "blister12", 1),
            ("blister13.indicators", "blister13", 1),
            ("blister14.indicators", "blister14", 1),
            ("blister15.indicators", "blister15", 1),
            ("blister16.indicators", "blister16", 1),
        };
        foreach (var item in indicators)
        {
            string rawKey = item.RawKey;
            double scale = item.Scale;
            m[item.Name] = s => Scaled(s.IndicatorNumbers, rawKey, scale);
        }

        // fields that already live in the typed snapshot but were never exposed as variables
        m["trimmer.indicators"] = s => Nullable(s.Trimmer);
        m["stickAilerons.indicators"] = s => Nullable(s.StickAilerons);
        m["stickElevator.indicators"] = s => Nullable(s.StickElevator);
        m["pedals.indicators"] = s => Nullable(s.Pedals);
        for (int n = 1; n <= 4; n++)
        {
            int nn = n;
            m[$"ammo{nn}.indicators"] = s => nn <= s.Ammo.Count && s.Ammo[nn - 1] >= 0
                ? HudValue.FromNumber(s.Ammo[nn - 1]) : HudValue.Missing;
        }
        // wing_sweep_lever is documented as a string but some aircraft may emit a number.
        m["wingSweep.indicators"] = s =>
        {
            if (s.IndicatorNumbers.TryGetValue("wing_sweep_lever", out var wv)) return HudValue.FromNumber(wv);
            if (s.IndicatorTexts.TryGetValue("wing_sweep_lever", out var wt) && !string.IsNullOrWhiteSpace(wt))
            {
                return double.TryParse(wt, NumberStyles.Float, CultureInfo.InvariantCulture, out var wn)
                    ? HudValue.FromNumber(wn) : HudValue.FromText(wt);
            }
            return HudValue.Missing;
        };

        // ---- aggregates ----
        m["engineCount"] = s =>
        {
            int count = 0;
            for (int e = 1; e <= 4; e++)
            {
                if (Raw(s.StateNumbers, $"throttle {e}, %") is not null
                    || Raw(s.StateNumbers, $"RPM {e}") is not null
                    || Raw(s.StateNumbers, $"thrust {e}, kgs") is not null
                    || Raw(s.StateNumbers, $"power {e}, hp") is not null)
                    count = e;
            }
            return HudValue.FromNumber(count);
        };
        m["throttleMax"] = s => Aggregate(s, "throttle {0}, %", 0, max: true);
        m["rpmMax"] = s => Aggregate(s, "RPM {0}", 0, max: true);
        m["thrustTotal"] = s => Aggregate(s, "thrust {0}, kgs", 0, max: false);
        return m;
    }

    private static double? Raw(IReadOnlyDictionary<string, double>? map, string key) =>
        map is not null && map.TryGetValue(key, out var v) && double.IsFinite(v) ? v : null;

    private static HudValue Scaled(IReadOnlyDictionary<string, double>? map, string key, double scale) =>
        Raw(map, key) is double v ? HudValue.FromNumber(v * scale) : HudValue.Missing;

    private static HudValue Aggregate(TelemetrySnapshot s, string fmt, double unused, bool max)
    {
        double? acc = null;
        for (int e = 1; e <= 4; e++)
        {
            if (Raw(s.StateNumbers, string.Format(CultureInfo.InvariantCulture, fmt, e)) is not double v) continue;
            acc = acc is null ? v : (max ? Math.Max(acc.Value, v) : acc.Value + v);
        }
        return acc is double a ? HudValue.FromNumber(a) : HudValue.Missing;
    }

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

    /// <summary>字段名清单，给配置页/文档/工作台用。</summary>
    public static IReadOnlyCollection<string> Names => Map.Keys;

    private static HudValue Nullable(double? value) =>
        value.HasValue ? HudValue.FromNumber(value.Value) : HudValue.Missing;
}
