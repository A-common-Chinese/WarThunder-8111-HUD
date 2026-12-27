// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

namespace WtHud.Hud;

/// <summary>Inputs for one overspeed-warning evaluation (all speeds in the user's displayed units).</summary>
public readonly record struct OverspeedInput(
    double IasKmh,
    double Mach,
    double IasAccelKmhS,
    double MachAccelPerS,
    double VneKmh,
    double Mne,
    double FixedIasKmh,
    double FixedMach,
    double LookaheadS,
    double MarginKmh,
    double MarginMach);

/// <summary>
/// Result of evaluating the predictive trigger.
/// <para>
/// Limits: VNE (IAS km/h) and MNE (Mach) from the pulled flight-model table / cockpit VNE.
/// Dynamic thresholds predict <c>limit - accel * t - margin</c> (accel clamped to ≥ 0).
/// Fixed floor thresholds (<c>FixedIasKmh</c>/<c>FixedMach</c>) are absolute km/h / Mach.
/// Any of the four conditions may fire; the lowest applicable threshold wins by construction.
/// </para>
/// </summary>
public readonly record struct OverspeedDecision(
    bool RawAlert,
    bool HasIas,
    bool HasMach,
    bool IasDynamic,
    bool IasFixed,
    bool MachDynamic,
    bool MachFixed,
    double IasDynamicThreshold,
    double IasFixedThreshold,
    double IasEffectiveThreshold,
    double MachDynamicThreshold,
    double MachFixedThreshold,
    double MachEffectiveThreshold)
{
    public string Rules
    {
        get
        {
            var parts = new List<string>(4);
            if (IasDynamic) parts.Add("ias-dyn");
            if (IasFixed) parts.Add("ias-fixed");
            if (MachDynamic) parts.Add("mach-dyn");
            if (MachFixed) parts.Add("mach-fixed");
            return parts.Count == 0 ? "none" : string.Join("+", parts);
        }
    }
}

/// <summary>Pure predictive overspeed trigger math (no state; easy to test).</summary>
public static class OverspeedWarning
{
    /// <summary>Upper bound on IAS acceleration used for prediction (km/h/s) — filters spikes.</summary>
    public const double MaxIasAccelKmhS = 60.0;

    /// <summary>Upper bound on Mach acceleration used for prediction (Mach/s).</summary>
    public const double MaxMachAccelPerS = 0.10;

    public static OverspeedDecision Evaluate(in OverspeedInput x)
    {
        double t = double.IsFinite(x.LookaheadS) ? Math.Clamp(x.LookaheadS, 0.0, 10.0) : 0.0;
        double marginI = double.IsFinite(x.MarginKmh) ? Math.Max(0.0, x.MarginKmh) : 0.0;
        double marginM = double.IsFinite(x.MarginMach) ? Math.Max(0.0, x.MarginMach) : 0.0;
        double aI = double.IsFinite(x.IasAccelKmhS) ? Math.Clamp(x.IasAccelKmhS, 0.0, MaxIasAccelKmhS) : 0.0;
        double aM = double.IsFinite(x.MachAccelPerS) ? Math.Clamp(x.MachAccelPerS, 0.0, MaxMachAccelPerS) : 0.0;

        double vne = double.IsFinite(x.VneKmh) && x.VneKmh > 0 ? x.VneKmh : 0.0;
        double mne = double.IsFinite(x.Mne) && x.Mne > 0 ? x.Mne : 0.0;
        double fixedI = double.IsFinite(x.FixedIasKmh) && x.FixedIasKmh > 0 ? x.FixedIasKmh : 0.0;
        double fixedM = double.IsFinite(x.FixedMach) && x.FixedMach > 0 ? x.FixedMach : 0.0;

        double iasDyn = 0, iasFix = 0, iasEff = 0;
        bool hasIas = false, iasDynamic = false, iasFixed = false;
        if (vne > 0)
        {
            hasIas = true;
            // A fixed fallback above the structural limit must never delay the real limit.
            iasFix = fixedI > 0 ? Math.Min(fixedI, vne) : vne;
            iasDyn = Math.Max(0.0, vne - marginI - aI * t);
            iasEff = Math.Min(iasFix, iasDyn);
            iasFixed = x.IasKmh >= iasFix;
            iasDynamic = x.IasKmh >= iasDyn;
        }
        else if (fixedI > 0)
        {
            hasIas = true;
            iasFix = fixedI;
            iasEff = iasFix;
            iasFixed = x.IasKmh >= iasFix;
        }

        double machDyn = 0, machFix = 0, machEff = 0;
        bool hasMach = false, machDynamic = false, machFixed = false;
        if (mne > 0)
        {
            hasMach = true;
            machFix = fixedM > 0 ? Math.Min(fixedM, mne) : mne;
            machDyn = Math.Max(0.0, mne - marginM - aM * t);
            machEff = Math.Min(machFix, machDyn);
            machFixed = x.Mach >= machFix;
            machDynamic = x.Mach >= machDyn;
        }
        else if (fixedM > 0)
        {
            hasMach = true;
            machFix = fixedM;
            machEff = machFix;
            machFixed = x.Mach >= machFix;
        }

        bool raw = iasDynamic || iasFixed || machDynamic || machFixed;
        return new OverspeedDecision(raw, hasIas, hasMach,
            iasDynamic, iasFixed, machDynamic, machFixed,
            iasDyn, iasFix, iasEff, machDyn, machFix, machEff);
    }
}

/// <summary>
/// Small state machine around <see cref="OverspeedWarning"/>: short on-delay (avoid a
/// single noisy poll lighting REDUCE SPEED), release hysteresis + off-delay (avoid flicker).
/// </summary>
public sealed class OverspeedMonitor
{
    public const double OnDelayS = 0.12;
    public const double OffDelayS = 0.30;
    public const double ReleaseHysteresisKmh = 10.0;
    public const double ReleaseHysteresisMach = 0.01;

    private double _onTime;
    private double _offTime;
    private string _vehicle = "";

    public bool Alert { get; private set; }
    public OverspeedDecision Last { get; private set; }

    public void Reset()
    {
        Alert = false;
        Last = default;
        _onTime = 0;
        _offTime = 0;
    }

    /// <summary>Reset the debounce/hold state when the aircraft changes.</summary>
    public void ResetForVehicle(string? vehicle)
    {
        var v = vehicle ?? "";
        if (!string.Equals(_vehicle, v, StringComparison.OrdinalIgnoreCase))
        {
            _vehicle = v;
            Reset();
        }
    }

    public bool Update(in OverspeedInput input, double dt, string? vehicle = null)
    {
        if (vehicle != null) ResetForVehicle(vehicle);
        var d = OverspeedWarning.Evaluate(input);
        Last = d;
        if (dt <= 0 || !double.IsFinite(dt)) dt = 0.0;

        if (!Alert)
        {
            _offTime = 0;
            if (d.RawAlert)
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
            bool belowIas = !d.HasIas || input.IasKmh < d.IasEffectiveThreshold - ReleaseHysteresisKmh;
            bool belowMach = !d.HasMach || input.Mach < d.MachEffectiveThreshold - ReleaseHysteresisMach;
            if (belowIas && belowMach)
            {
                _offTime += dt;
                if (_offTime >= OffDelayS) { Alert = false; _offTime = 0; }
            }
            else
            {
                _offTime = 0;
            }
        }
        return Alert;
    }
}
