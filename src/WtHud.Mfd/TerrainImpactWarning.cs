// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Text.Json;
using WtHud.Engine;

namespace WtHud.Hud;

/// <summary>
/// Predicted-AGL curve produced by WtHud.OfflineMap for the CURRENT straight flight vector:
/// <c>aglM[i]</c> is predicted AGL at <c>i * dtS</c> seconds (t=0 is the current position).
/// This is terrain-surface AGL (no trees/buildings); the HUD applies the user's lead n and
/// clearance Δ and decides whether/when to flash the big Cross.
/// </summary>
public sealed class TerrainImpactProfile
{
    public bool Valid { get; set; }
    public string Method { get; set; } = "straight-vector";
    public double DtS { get; set; } = 0.25;
    public double HorizonS { get; set; }
    public double? TrackDeg { get; set; }
    public double? GroundSpeedMs { get; set; }
    /// <summary>Current true airspeed (km/h) written by OfflineMap; drives the speed lead bonus.</summary>
    public double? TasKmh { get; set; }
    public bool Truncated { get; set; }
    public double[] AglM { get; set; } = Array.Empty<double>();
    public string? Error { get; set; }
}

/// <summary>
/// User settings for terrain-impact warning. They live in <c>hud-variables.json</c> and are
/// edited by the terrain companion's incremental MFD page (TerrainKit):
///   terrain_impact_enabled (bool, default true)
///   terrain_impact_lead_s  (number, default 5 s, range 2..20; effective lead = n + speed bonus, no floor)
///   terrain_impact_clearance_m (number, default 50 m, range 0..300)
/// </summary>
public sealed record TerrainImpactSettings(bool Enabled, double LeadS, double ClearanceM)
{
    public const string EnabledVar = "terrain_impact_enabled";
    public const string LeadVar = "terrain_impact_lead_s";
    public const string ClearanceVar = "terrain_impact_clearance_m";
    public const double DefaultLeadS = 5.0;
    public const double DefaultClearanceM = 50.0;

    public static readonly TerrainImpactSettings Default = new(true, DefaultLeadS, DefaultClearanceM);

    private static readonly object Gate = new();
    private static string _cachePath = "";
    private static DateTime _cacheStamp = DateTime.MinValue;
    private static TerrainImpactSettings _cache = Default;

    public static void ResetCache()
    {
        lock (Gate) { _cachePath = ""; _cacheStamp = DateTime.MinValue; _cache = Default; }
    }

    /// <summary>Read the MFD variables; missing/invalid values fall back to defaults (cached by mtime).</summary>
    public static TerrainImpactSettings Load(string dataDir)
    {
        try
        {
            var path = Path.Combine(dataDir, HudVariableStore.FileName);
            var stamp = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
            lock (Gate)
            {
                if (_cachePath == path && _cacheStamp == stamp) return _cache;
                var store = HudVariableStore.Load(dataDir);
                bool enabled = true;
                var ev = store.GetValue(EnabledVar);
                if (ev.Kind != WtHud.Customization.HudValueKind.Missing) enabled = ev.AsBool();
                double lead = DefaultLeadS;
                var lv = store.GetValue(LeadVar);
                if (lv.Kind == WtHud.Customization.HudValueKind.Number && double.IsFinite(lv.AsNumber()))
                    lead = lv.AsNumber();
                double clearance = DefaultClearanceM;
                var cv = store.GetValue(ClearanceVar);
                if (cv.Kind == WtHud.Customization.HudValueKind.Number && double.IsFinite(cv.AsNumber()))
                    clearance = cv.AsNumber();
                var value = new TerrainImpactSettings(
                    enabled,
                    Math.Clamp(lead, 1.0, 20.0),
                    Math.Clamp(clearance, 0.0, 300.0));
                _cachePath = path;
                _cacheStamp = stamp;
                _cache = value;
                return value;
            }
        }
        catch
        {
            return Default;
        }
    }
}

/// <summary>Result of evaluating the predicted-AGL curve against the user's lead time n and clearance Δ.</summary>
public readonly record struct TerrainImpactDecision(
    bool Valid,
    bool RawAlert,
    double TtiS,
    double LeadS,
    double ClearanceM,
    double ThresholdM,
    double CurrentAglM,
    double MinAglM,
    string Reason,
    double BaseLeadS = 0,
    double SpeedKmh = 0,
    double SpeedBonusS = 0)
{
    public static TerrainImpactDecision Invalid(string reason) =>
        new(false, false, double.PositiveInfinity, 0, 0, 0, 0, 0, reason);
}

/// <summary>
/// Pure terrain-impact trigger logic (no state):
///   agl(t) comes pre-computed from the companion along the current flight vector.
///   - if current AGL is above Δ, warning fires when predicted AGL first reaches Δ (early warning);
///   - if already at/below Δ (low-level flight), use physical terrain contact (AGL &lt;= 0) so plain
///     low-level flight does not scream continuously; descending toward terrain still triggers;
///   - TTI is linearly interpolated between 0.25 s samples; alert iff TTI &lt;= lead_eff (base n + speed bonus).
/// </summary>
public static class TerrainImpactWarning
{
    // ---- speed-dependent alert threshold (2026-12-26) ----
    // Faster aircraft take longer to roll/pull out: TTI threshold = base n + speed bonus.
    //   bonus = SpeedGainSPer100Kmh * max(0, TAS - SpeedRefKmh) / 100
    // Below the reference speed the base n applies unchanged.  Calibrated gentler after the first
    // live test ("整体过于严格"): bonus only above 600 km/h at 0.35 s per 100 km/h.  Default n=5 s
    // (user clarified "默认5"): 900 km/h = 6.05 s, 1000 = 6.4 s, 1200 = 7.1 s, 1500 = 8.15 s.
    public const double SpeedRefKmh = 600.0;
    public const double SpeedGainSPer100Kmh = 0.35;

    /// <summary>Extra lead seconds for the current true airspeed (0 at/below SpeedRefKmh).</summary>
    public static double SpeedBonusFor(double tasKmh)
    {
        if (!double.IsFinite(tasKmh) || tasKmh <= SpeedRefKmh) return 0.0;
        return SpeedGainSPer100Kmh * (tasKmh - SpeedRefKmh) / 100.0;
    }

    /// <summary>
    /// Blink-speed ramp for the big Cross (HudAnimate "Speed" units: a blink cycle takes
    /// 2 / Speed seconds; warning-flash is 3.2 = 0.625 s/cycle).  When alerting starts at
    /// TTI ≈ lead the Cross blinks at the original warning-flash speed; as TTI approaches
    /// <see cref="SteadyTtiS"/> the blink speeds up to <see cref="BlinkSpeedMax"/>, then
    /// stays fully lit (no blink) when TTI &lt;= <see cref="SteadyTtiS"/>.
    /// </summary>
    public const double SteadyTtiS = 2.0;
    public const double BlinkSpeedAtLead = 3.2;
    public const double BlinkSpeedMax = 12.0;

    /// <summary>True when the predicted impact is close enough that the Cross should stay lit.</summary>
    public static bool ShouldSteady(double ttiS) =>
        double.IsFinite(ttiS) && ttiS <= SteadyTtiS + 1e-9;

    /// <summary>
    /// Blink speed (HudAnimate Speed) as a function of predicted time-to-impact: linear from
    /// BlinkSpeedAtLead at TTI = lead to BlinkSpeedMax at TTI = SteadyTtiS; clamped outside.
    /// </summary>
    public static double BlinkSpeed(double ttiS, double leadS)
    {
        if (!double.IsFinite(ttiS)) return BlinkSpeedAtLead;
        if (ShouldSteady(ttiS)) return BlinkSpeedMax;
        double lead = Math.Clamp(leadS, SteadyTtiS + 0.05, 40.0);
        double span = lead - SteadyTtiS;
        if (span <= 1e-6) return BlinkSpeedAtLead;
        double closeness = Math.Clamp((lead - ttiS) / span, 0.0, 1.0);
        return BlinkSpeedAtLead + (BlinkSpeedMax - BlinkSpeedAtLead) * closeness;
    }

    public static TerrainImpactDecision Evaluate(TerrainImpactProfile? profile, TerrainImpactSettings settings)
    {
        if (!settings.Enabled) return TerrainImpactDecision.Invalid("disabled");
        if (profile is null || !profile.Valid || profile.AglM is null || profile.AglM.Length < 2)
            return TerrainImpactDecision.Invalid("no valid predicted-AGL profile");
        double dt = profile.DtS;
        if (!double.IsFinite(dt) || dt <= 0.01 || dt > 2.0) return TerrainImpactDecision.Invalid("invalid dtS");

        double baseLead = Math.Clamp(settings.LeadS, 1.0, 20.0);
        double clearance = Math.Clamp(settings.ClearanceM, 0.0, 300.0);
        // TAS is the aircraft's energy/speed for maneuver-time scaling (not the horizontal
        // ground-speed component, which shrinks in a steep dive).  Old feeds without tasKmh
        // fall back to GroundSpeedMs*3.6; without either, no speed bonus (base n only).
        double speedKmh = profile.TasKmh is double tas && double.IsFinite(tas) && tas > 0
            ? tas
            : (profile.GroundSpeedMs is double gs && double.IsFinite(gs) && gs > 0 ? gs * 3.6 : 0.0);
        double speedBonus = SpeedBonusFor(speedKmh);
        double lead = baseLead + speedBonus;
        var agl = profile.AglM;
        double agl0 = agl[0];
        if (!double.IsFinite(agl0)) return TerrainImpactDecision.Invalid("non-finite AGL[0]");
        // Already on/below the terrain surface (e.g. runway roll with tiny clamped negative AGL):
        // no predicted-impact warning — the aircraft is not about to hit terrain from the air.
        if (agl0 <= 0.0) return TerrainImpactDecision.Invalid("at-or-below-terrain");
        // Already at/below the safety margin: only true terrain contact (AGL<=0) is meaningful,
        // otherwise a normal low-level flight would alert permanently just because Δ > AGL.
        double threshold = agl0 > clearance ? clearance : 0.0;

        double tti = double.PositiveInfinity;
        double minAgl = double.PositiveInfinity;
        // Look slightly beyond the lead time so the monitor can apply its +1 s release hysteresis
        // without re-evaluating the profile.
        double searchT = lead + TerrainImpactMonitor.ReleaseHysteresisS + 0.25;
        for (int i = 0; i < agl.Length; i++)
        {
            double t = i * dt;
            if (t > searchT + 1e-9) break;
            double v = agl[i];
            if (!double.IsFinite(v)) return TerrainImpactDecision.Invalid("non-finite predicted AGL");
            if (v < minAgl) minAgl = v;
        }
        if (agl0 <= threshold)
        {
            tti = 0;
            minAgl = Math.Min(minAgl, agl0);
        }
        else
        {
            for (int i = 1; i < agl.Length; i++)
            {
                double t = i * dt;
                if (t > searchT + 1e-9) break;
                if (agl[i] > threshold) continue;
                double prev = agl[i - 1], cur = agl[i];
                double frac = prev - cur > 1e-9
                    ? Math.Clamp((prev - threshold) / (prev - cur), 0.0, 1.0)
                    : 0.0;
                tti = (i - 1 + frac) * dt;
                break;
            }
        }
        bool raw = double.IsFinite(tti) && tti <= lead + 1e-9;
        return new TerrainImpactDecision(
            true, raw, tti, lead, clearance, threshold, agl0,
            double.IsFinite(minAgl) ? minAgl : agl0, raw ? "predicted-impact" : "clear",
            baseLead, speedKmh, speedBonus);
    }
}

/// <summary>
/// Stateful wrapper around <see cref="TerrainImpactWarning"/>: short on-delay (0.15 s), release
/// hysteresis (+1 s lead) and off-delay (0.35 s) so the big blinking Cross does not flicker on
/// individual 4 Hz feed samples. Disabled switch clears immediately.
/// </summary>
public sealed class TerrainImpactMonitor
{
    public const double OnDelayS = 0.15;
    public const double OffDelayS = 0.35;
    public const double ReleaseHysteresisS = 1.0;

    private double _onTime;
    private double _offTime;
    private string _mapId = "";

    public bool Alert { get; private set; }
    public TerrainImpactDecision Last { get; private set; }

    public void Reset()
    {
        Alert = false;
        Last = default;
        _onTime = 0;
        _offTime = 0;
        _mapId = "";
    }

    public bool Update(TerrainImpactProfile? profile, TerrainImpactSettings settings, double dt, string? mapId = null)
    {
        if (!settings.Enabled)
        {
            Reset();
            return false;
        }
        if (mapId != null && !string.Equals(_mapId, mapId, StringComparison.OrdinalIgnoreCase))
        {
            _mapId = mapId;
            _onTime = 0;
            _offTime = 0;
        }
        var d = TerrainImpactWarning.Evaluate(profile, settings);
        Last = d;
        if (dt <= 0 || !double.IsFinite(dt)) dt = 0.0;

        if (!Alert)
        {
            _offTime = 0;
            if (d.Valid && d.RawAlert)
            {
                _onTime += dt;
                if (_onTime >= OnDelayS) { Alert = true; _onTime = 0; }
            }
            else
            {
                _onTime = 0;
            }
        }
        else
        {
            _onTime = 0;
            // Keep the alert while TTI is within lead + 1 s (release hysteresis).
            bool stillClose = d.Valid && double.IsFinite(d.TtiS) && d.TtiS <= d.LeadS + ReleaseHysteresisS;
            if (stillClose)
            {
                _offTime = 0;
            }
            else
            {
                _offTime += dt;
                if (_offTime >= OffDelayS) { Alert = false; _offTime = 0; }
            }
        }
        return Alert;
    }
}
