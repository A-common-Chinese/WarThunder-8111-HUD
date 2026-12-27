// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using System.Text.Json;
using WtHud.Telemetry;

namespace WtHud;

/// <summary>A recording frame decoded into telemetry + attitude.</summary>
public readonly record struct ReplayFrame(double T, TelemetrySnapshot Snap, AttitudeSolution Att);

/// <summary>
/// Replays captured .jsonl recordings. Supports both the current sampler format
/// (<c>type:"sample"</c> flattened fields, schema 2) and the older raw
/// <c>state</c>/<c>ind</c> payload format.
/// </summary>
public static class ReplaySource
{
    public static IEnumerable<ReplayFrame> ReadFrames(string path)
    {
        foreach (var line in File.ReadLines(path))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            JsonDocument doc;
            try { doc = JsonDocument.Parse(line); } catch { continue; }
            using (doc)
            {
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object) continue;
                if (root.TryGetProperty("type", out var typeEl)
                    && typeEl.ValueKind == JsonValueKind.String
                    && string.Equals(typeEl.GetString(), "meta", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!root.TryGetProperty("t", out var tEl) || tEl.ValueKind != JsonValueKind.Number) continue;
                double t = tEl.GetDouble();

                if (root.TryGetProperty("ias_kmh", out _) || root.TryGetProperty("type", out var kind)
                    && kind.ValueKind == JsonValueKind.String
                    && string.Equals(kind.GetString(), "sample", StringComparison.OrdinalIgnoreCase))
                {
                    var att = ReadAttitude(root);
                    var snap = ReadSample(root, t, att);
                    yield return new ReplayFrame(t, snap, att);
                    continue;
                }

                // Older raw recording: optional "state" / "ind" payloads.
                string? state = root.TryGetProperty("state", out var s) && s.ValueKind == JsonValueKind.Object ? s.GetRawText() : null;
                string? ind = root.TryGetProperty("ind", out var i) && i.ValueKind == JsonValueKind.Object ? i.GetRawText() : null;
                if (state == null && ind == null && root.TryGetProperty("ias", out _))
                {
                    state = BuildLegacyState(root);
                    ind = BuildLegacyIndicators(root);
                }
                if (state == null && ind == null) continue;
                var legacySnap = TelemetryParser.Parse(state, ind, TimeSpan.FromSeconds(t), DateTime.UtcNow);
                var legacyAtt = new AttitudeSolution
                {
                    PitchDeg = legacySnap.PitchDeg ?? 0,
                    BankDeg = legacySnap.BankDeg ?? 0,
                    Source = legacySnap.PitchDeg.HasValue || legacySnap.BankDeg.HasValue
                        ? AttitudeSource.Estimated : AttitudeSource.Unavailable,
                    Confidence = legacySnap.PitchDeg.HasValue || legacySnap.BankDeg.HasValue ? 1 : 0,
                };
                yield return new ReplayFrame(t, legacySnap, legacyAtt);
            }
        }
    }

    private static TelemetrySnapshot ReadSample(JsonElement r, double t, AttitudeSolution att)
    {
        return new TelemetrySnapshot
        {
            Valid = Bool(r, "valid", true),
            InFlight = Bool(r, "inflight", false),
            VehicleType = Str(r, "vehicle", ""),
            ElapsedSeconds = t,
            IasKmh = Num(r, "ias_kmh", 0),
            TasKmh = Num(r, "tas_kmh", 0),
            Mach = Num(r, "mach", 0),
            AltM = Num(r, "alt_m", 0),
            RadioAltM = OptionalNum(r, "radio_alt_m"),
            VyMs = Num(r, "vy_ms", 0),
            AoaDeg = Num(r, "aoa_deg", 0),
            AosDeg = Num(r, "aos_deg", 0),
            NyG = Num(r, "ny_g", 1),
            RollRateDegS = Num(r, "roll_rate_dps", 0),
            HeadingDeg = Num(r, "hdg_deg", 0),
            HasHeading = Bool(r, "has_hdg", true),
            PitchDeg = att.PitchDeg,
            BankDeg = att.BankDeg,
            GearPercent = Num(r, "gear_pct", 0),
            FlapsPercent = Num(r, "flaps_pct", 0),
            AirbrakePercent = Num(r, "airbrake_pct", 0),
            AileronPercent = OptionalNum(r, "aileron_pct"),
            ElevatorPercent = OptionalNum(r, "elevator_pct"),
            RudderPercent = OptionalNum(r, "rudder_pct"),
            Trimmer = OptionalNum(r, "trimmer"),
            StickAilerons = OptionalNum(r, "stick_ailerons"),
            StickElevator = OptionalNum(r, "stick_elevator"),
            Pedals = OptionalNum(r, "pedals"),
            FuelKg = Num(r, "fuel_kg", 0),
            Fuel0Kg = Num(r, "fuel0_kg", 0),
            Caps = new Capabilities
            {
                IndicatorKeyCount = (int)Num(r, "indicator_keys", 0),
            },
        };
    }

    private static AttitudeSolution ReadAttitude(JsonElement r)
    {
        var src = Str(r, "att_src", "");
        var source = src.ToLowerInvariant() switch
        {
            "game" => AttitudeSource.Game,
            "unavailable" => AttitudeSource.Unavailable,
            "estimated" => AttitudeSource.Estimated,
            _ => AttitudeSource.Estimated,
        };
        var conf = Num(r, "att_conf", source == AttitudeSource.Unavailable ? 0 : 1);
        return new AttitudeSolution
        {
            PitchDeg = Num(r, "pitch_deg", 0),
            BankDeg = Num(r, "bank_deg", 0),
            Source = source,
            Confidence = Math.Clamp(conf, 0, 1),
        };
    }

    private static double Num(JsonElement r, string name, double fallback) =>
        r.TryGetProperty(name, out var e) && e.ValueKind == JsonValueKind.Number && e.TryGetDouble(out var v)
            ? v : fallback;

    private static double? OptionalNum(JsonElement r, string name) =>
        r.TryGetProperty(name, out var e) && e.ValueKind == JsonValueKind.Number && e.TryGetDouble(out var v)
            ? v : null;

    private static bool Bool(JsonElement r, string name, bool fallback) =>
        r.TryGetProperty(name, out var e) && (e.ValueKind == JsonValueKind.True || e.ValueKind == JsonValueKind.False)
            ? e.GetBoolean() : fallback;

    private static string Str(JsonElement r, string name, string fallback) =>
        r.TryGetProperty(name, out var e) && e.ValueKind == JsonValueKind.String
            ? e.GetString() ?? fallback : fallback;

    private static string BuildLegacyState(JsonElement r)
    {
        var d = new Dictionary<string, object?>();
        d["valid"] = r.TryGetProperty("valid", out var v) && v.ValueKind == JsonValueKind.True;
        AddIf(d, r, "ias", "IAS, km/h");
        AddIf(d, r, "tas", "TAS, km/h");
        AddIf(d, r, "alt", "H, m");
        AddIf(d, r, "vy", "Vy, m/s");
        AddIf(d, r, "aoa", "AoA, deg");
        AddIf(d, r, "aos", "AoS, deg");
        AddIf(d, r, "ny", "Ny");
        AddIf(d, r, "m", "M");
        return JsonSerializer.Serialize(d);
    }

    private static string BuildLegacyIndicators(JsonElement r)
    {
        var d = new Dictionary<string, object?>();
        d["valid"] = true;
        if (r.TryGetProperty("itype", out var it) && it.ValueKind == JsonValueKind.String) d["type"] = it.GetString();
        AddIf(d, r, "cmp", "compass");
        AddIf(d, r, "pitch", "aviahorizon_pitch");
        AddIf(d, r, "bank", "bank");
        AddIf(d, r, "turn", "turn");
        AddIf(d, r, "gm", "g_meter");
        return JsonSerializer.Serialize(d);
    }

    private static void AddIf(Dictionary<string, object?> d, JsonElement r, string src, string dst)
    {
        if (!r.TryGetProperty(src, out var e)) return;
        if (e.ValueKind == JsonValueKind.Number) d[dst] = e.GetDouble();
    }

    public static void Play(string path, double speed = 1.0, bool verbose = true)
    {
        var frames = ReadFrames(path).ToList();
        if (frames.Count == 0)
        {
            Console.WriteLine($"no usable frames in {path}");
            return;
        }
        Console.WriteLine($"replaying {frames.Count} frames from {Path.GetFileName(path)} at {speed:0.##}x");
        double t0 = frames[0].T;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        double lastWall = -1;
        foreach (var f in frames)
        {
            double target = (f.T - t0) / Math.Max(0.01, speed);
            double wait = target - (lastWall < 0 ? 0 : clock.Elapsed.TotalSeconds);
            if (wait > 0) Thread.Sleep(TimeSpan.FromSeconds(wait));
            lastWall = clock.Elapsed.TotalSeconds;
            if (verbose) Console.WriteLine(f.Snap.ToString() + "  caps: " + f.Snap.Caps);
        }
    }
}
