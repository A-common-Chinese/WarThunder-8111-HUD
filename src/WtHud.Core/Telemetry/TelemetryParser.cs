// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3.0 or later.

using System.Globalization;
using System.Text.Json;

namespace WtHud.Telemetry;

/// <summary>
/// Converts the two raw 8111 payloads (/state and /indicators) into a TelemetrySnapshot.
/// Missing fields are tolerated on purpose: field availability varies per vehicle.
/// </summary>
public static class TelemetryParser
{
    /// <summary>
    /// 8111 的 <c>radio_altitude</c> 是**英尺**（实测：同帧 baro=91 m 时 raw=205，若当米算
    /// AGL &gt; 绝对高度，物理上不可能；按英尺 205 ft = 62 m AGL 才合理）。内部统一存米。
    /// </summary>
    private const double FeetToMetres = 0.3048;

    public static TelemetrySnapshot Parse(string? stateJson, string? indicatorsJson, TimeSpan elapsed, DateTime utcNow,
                                          long seq = 0)
    {
        double ias = 0, tas = 0, mach = 0, alt = 0, vy = 0, aoa = 0, aos = 0, ny = 1, wx = 0;
        double mfuel = 0, mfuel0 = 0, gearPct = 0, flapsPct = 0, airbrakePct = 0;
        // 舵面（/state）与配平（/indicators）都按「可能没有」处理，缺键留 null 而不是 0：
        // 0 会画成「中立位」，null 才是「这架飞机没报这个字段」。
        double? aileronPct = null, elevatorPct = null, rudderPct = null;
        double? trimmer = null;
        // 舵面指令轴（与上面三个同源、但精度高一个数量级：%/100 vs 0.001）
        double? stickAilerons = null, stickElevator = null, pedals = null;
        // Some aircraft expose a real radio altimeter; most do not (the API has no terrain data).
        double? radioAlt = null;
        double? vne = null;
        double? aoaIndexer = null;
        bool stateValid = false;
        var stateNumbers = new Dictionary<string, double>(StringComparer.Ordinal);
        var indicatorNumbers = new Dictionary<string, double>(StringComparer.Ordinal);
        var indicatorTexts = new Dictionary<string, string>(StringComparer.Ordinal);

        if (!string.IsNullOrWhiteSpace(stateJson))
        {
            using var doc = JsonDocument.Parse(stateJson);
            var r = doc.RootElement;
            ReadNumbersInto(r, stateNumbers);
            stateValid = GetBool(r, "valid");
            ias = GetDouble(r, "IAS, km/h");
            tas = GetDouble(r, "TAS, km/h");
            mach = GetDouble(r, "M");
            alt = GetDouble(r, "H, m");
            vy = GetDouble(r, "Vy, m/s");
            aoa = GetDouble(r, "AoA, deg");
            aos = GetDouble(r, "AoS, deg");
            ny = GetDouble(r, "Ny", 1);
            wx = GetDouble(r, "Wx, deg/s");
            mfuel = GetDouble(r, "Mfuel, kg");
            mfuel0 = GetDouble(r, "Mfuel0, kg");
            gearPct = GetDouble(r, "gear, %", -1);
            flapsPct = GetDouble(r, "flaps, %", -1);
            airbrakePct = GetDouble(r, "airbrake, %", -1);
            aileronPct = GetNullableDouble(r, "aileron, %");
            elevatorPct = GetNullableDouble(r, "elevator, %");
            rudderPct = GetNullableDouble(r, "rudder, %");
            if (r.TryGetProperty("radio_altitude", out _)) radioAlt = GetDouble(r, "radio_altitude");
        }

        string vehicle = "";
        double heading = 0;
        bool hasHeading = false;
        double? pitch = null, bank = null, turn = null;
        double fuelInd = 0;
        bool indValid = false;
        var ammo = new List<double>();
        int indKeyCount = 0;
        bool hasAttitude = false, hasAltInd = false, hasVario = false, hasFuelInd = false;

        if (!string.IsNullOrWhiteSpace(indicatorsJson))
        {
            using var doc = JsonDocument.Parse(indicatorsJson);
            var r = doc.RootElement;
            ReadNumbersInto(r, indicatorNumbers);
            ReadTextsInto(r, indicatorTexts);
            indValid = GetBool(r, "valid");
            indKeyCount = r.EnumerateObject().Count();
            vehicle = GetString(r, "type");
            heading = GetDouble(r, "compass");
            hasHeading = r.TryGetProperty("compass", out _);
            hasAttitude = r.TryGetProperty("aviahorizon_pitch", out _) || r.TryGetProperty("bank", out _);
            hasAltInd = r.TryGetProperty("altitude_hour", out _);
            hasVario = r.TryGetProperty("vario", out _);
            hasFuelInd = r.TryGetProperty("fuel", out _);

            if (r.TryGetProperty("aviahorizon_pitch", out _)) pitch = GetDouble(r, "aviahorizon_pitch");
            // aviahorizon_roll is the real roll angle in degrees (sign inverted vs. our
            // convention). The "bank" field is a different, small-range quantity (observed
            // +/-8) and must not drive the bank pointer; keep it only as a fallback.
            if (r.TryGetProperty("aviahorizon_roll", out _)) bank = -GetDouble(r, "aviahorizon_roll");
            else if (r.TryGetProperty("bank", out _)) bank = GetDouble(r, "bank");
            if (r.TryGetProperty("turn", out _)) turn = GetDouble(r, "turn");
            if (radioAlt is null && r.TryGetProperty("radio_altitude", out _)) radioAlt = GetDouble(r, "radio_altitude");
            if (r.TryGetProperty("aoa_indexer1", out _)) aoaIndexer = GetDouble(r, "aoa_indexer1");
            if (r.TryGetProperty("vne", out _)) vne = GetDouble(r, "vne");   // cockpit Vne, m/s
            if (hasFuelInd) fuelInd = GetDouble(r, "fuel");

            // 俯仰配平量（−1..1）。实测它是唯一能拿到的「人工输入」痕迹：
            // 8111 的 stick_* 已经被配平/增稳合并过，只有 trimmer 还留着原始设定。
            trimmer = GetNullableDouble(r, "trimmer");

            // 舵面指令轴（−1..1）：含配平与增稳，精度比 /state 的整数百分比高一个数量级。
            stickAilerons = GetNullableDouble(r, "stick_ailerons");
            stickElevator = GetNullableDouble(r, "stick_elevator");
            pedals = GetNullableDouble(r, "pedals");
            for (int i = 1; i <= 4; i++)
            {
                if (r.TryGetProperty($"ammo_counter{i}", out _)) ammo.Add(GetDouble(r, $"ammo_counter{i}"));
            }
        }

        // Fallbacks when /state is unavailable or a value is absent.
        if (mfuel <= 0 && fuelInd > 0) mfuel = fuelInd;

        bool valid = stateValid || indValid;
        // On the apron AoA/AoS contain garbage (observed -28.9 / -36.4 deg),
        // so attitude-facing symbology must be suppressed until actually flying.
        bool inFlight = valid && ias > 30.0;

        var caps = new Capabilities
        {
            HasNativeAttitude = hasAttitude,
            HasAmmo = ammo.Count > 0,
            HasFuelIndicator = hasFuelInd,
            HasAltimeterIndicator = hasAltInd,
            HasVariometer = hasVario,
            IndicatorKeyCount = indKeyCount,
            StateValid = stateValid,
            IndicatorsValid = indValid,
        };

        return new TelemetrySnapshot
        {
            Seq = seq,
            TimestampUtc = utcNow,
            ElapsedSeconds = elapsed.TotalSeconds,
            Valid = valid,
            InFlight = inFlight,
            VehicleType = vehicle,
            IasKmh = ias,
            TasKmh = tas,
            Mach = mach,
            RadioAltM = radioAlt,
            VneMs = vne,
            AoaIndexer = aoaIndexer,
            AltM = alt,
            VyMs = vy,
            AoaDeg = inFlight ? aoa : 0,
            AosDeg = inFlight ? aos : 0,
            NyG = ny,
            RollRateDegS = wx,
            GearPercent = gearPct,
            FlapsPercent = flapsPct,
            AirbrakePercent = airbrakePct,
            AileronPercent = aileronPct,
            ElevatorPercent = elevatorPct,
            RudderPercent = rudderPct,
            Trimmer = trimmer,
            StickAilerons = stickAilerons,
            StickElevator = stickElevator,
            Pedals = pedals,
            HeadingDeg = heading,
            HasHeading = hasHeading,
            FuelKg = mfuel,
            Fuel0Kg = mfuel0,
            PitchDeg = hasAttitude ? pitch : null,
            BankDeg = hasAttitude ? bank : null,
            TurnRateDegS = turn,
            Ammo = ammo,
            Caps = caps,
            StateNumbers = stateNumbers,
            IndicatorNumbers = indicatorNumbers,
            IndicatorTexts = indicatorTexts,
        };
    }

    /// <summary>Copy every numeric property of a raw 8111 payload into an ordinal-keyed map.</summary>
    private static void ReadNumbersInto(JsonElement r, Dictionary<string, double> target)
    {
        if (r.ValueKind != JsonValueKind.Object) return;
        foreach (var p in r.EnumerateObject())
        {
            switch (p.Value.ValueKind)
            {
                case JsonValueKind.Number when p.Value.TryGetDouble(out var n) && double.IsFinite(n):
                    target[p.Name] = n;
                    break;
                case JsonValueKind.String when double.TryParse(p.Value.GetString(), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out var sn) && double.IsFinite(sn):
                    target[p.Name] = sn;
                    break;
            }
        }
    }

    private static void ReadTextsInto(JsonElement r, Dictionary<string, string> target)
    {
        if (r.ValueKind != JsonValueKind.Object) return;
        foreach (var p in r.EnumerateObject())
            if (p.Value.ValueKind == JsonValueKind.String)
                target[p.Name] = p.Value.GetString() ?? "";
    }

    /// <summary>
    /// 取一个「可能不存在」的数值：缺键、null、非数字一律返回 null。
    /// 不能退回 <see cref="GetDouble"/> 的 0 —— 对舵面来说 0 是「中立位」，
    /// 会把「这架飞机没报这个字段」变成一条假的水平飞行数据。
    /// </summary>
    private static double? GetNullableDouble(JsonElement r, string name)
    {
        if (!r.TryGetProperty(name, out var e)) return null;
        return e.ValueKind switch
        {
            JsonValueKind.Number => e.GetDouble(),
            JsonValueKind.String => double.TryParse(e.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null,
            _ => null,
        };
    }

    private static double GetDouble(JsonElement r, string name, double fallback = 0)
    {
        if (!r.TryGetProperty(name, out var e)) return fallback;
        return e.ValueKind switch
        {
            JsonValueKind.Number => e.GetDouble(),
            JsonValueKind.String => double.TryParse(e.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : fallback,
            _ => fallback,
        };
    }

    private static bool GetBool(JsonElement r, string name)
    {
        if (!r.TryGetProperty(name, out var e)) return false;
        return e.ValueKind == JsonValueKind.True;
    }

    private static string GetString(JsonElement r, string name)
    {
        if (!r.TryGetProperty(name, out var e)) return "";
        return e.ValueKind == JsonValueKind.String ? (e.GetString() ?? "") : "";
    }
}






