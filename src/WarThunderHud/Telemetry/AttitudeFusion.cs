// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3.0 or later.

using System.Collections.Generic;

namespace WtHud.Telemetry;

public enum AttitudeSource
{
    /// <summary>Native artificial horizon from /indicators (props, early jets).</summary>
    Game = 0,
    /// <summary>Synthesised from /state (required for top-tier jets).</summary>
    Estimated = 1,
    /// <summary>No usable attitude (on ground, low confidence, or data gap).</summary>
    Unavailable = 2,
}

public readonly struct AttitudeSolution
{
    public double PitchDeg { get; init; }
    public double BankDeg { get; init; }
    public AttitudeSource Source { get; init; }
    /// <summary>0..1, fades symbology in/out.</summary>
    public double Confidence { get; init; }
    public bool Usable => Source != AttitudeSource.Unavailable && Confidence > 0.2;

    public override string ToString() => $"{Source,-9} pitch={PitchDeg,6:F1} bank={BankDeg,6:F1} conf={Confidence:F2}";
}

/// <summary>
/// Produces a usable attitude for both vehicle generations.
///
/// NATIVE (props / early jets): /indicators exposes aviahorizon_pitch and bank.
/// The reading is used directly; what has to be decided per vehicle is only its sign
/// (some aircraft report the horizon pitch inverted), voted online against the
/// physical estimate and stored per airframe.
///
/// SYNTHETIC (top-tier jets, no attitude in the API):
///   pitch = flight path angle + AoA            (both from /state)
///   bank  = fusion of Wx roll-rate propagation (fast) with gated absolute references:
///           1. level recovery: heading steady, no roll, Ny ~ 1 -> 0 deg (recovers from drift)
///           2. coordinated turn: atan(V_h * dPsi/dt / g) from a least-squares heading slope
///           3. steady-turn Ny anchor: acos(1/Ny) with the sign taken from the current state
///           The references are slow corrections (tau = 1.2 s); Wx drives the short-term motion.
///
/// Validated offline on a Su-30MKK AHRS GAME recording (native bank_deg as ground truth):
/// overall RMSE/MAE 21.1/8.1 deg on a very aggressive test flight (loops + inverted + low-energy
/// high AoA), 2.9/0.9 deg in level flight, vs old turn-rate EST 28.3/12.3 and old Wx+Ny 38.1/16.9.
/// For aircraft without a raw compass the existing Wx integration + Ny anchor + gentle level
/// decay is kept (F-35/J-35/Rafale path); heading aircraft use the fusion above, which removes the
/// old unconditional decay and the |bank|<88 turn-reference gate that used to trap drift after loops.
///
/// Bank must NOT be derived from acos(1/Ny) alone: that identity only holds for a steady
/// level turn. During a pull-up (measured Ny 7-10 in a loop) it reports 80+ degrees
/// of bank while the aircraft is wings-level - observed as a wildly spinning ladder.
///
/// Compass differentiation also must not be done per frame: at 25 Hz the
/// quantisation noise dominates (measured 14.6 deg average error). A ~1 s window
/// linear trend is used instead.
/// </summary>
public sealed class AttitudeFusion
{
    private const double WindowSeconds = 1.6;
    private const int MaxSamples = 64;

    private readonly double _alpha;
    private readonly Queue<(double T, double Hdg)> _hdg = new();

    private double _pitchSmooth;
    private double _bankSmooth;
    private double _turnRateDegS;   // last least-squares heading rate (deg/s), diagnostics only
    private double _confidence = 1;
    private double _bankSign = 1.0; // 最近一次滚转的方向，稳定压坡度后 Wx 归零时靠它定符号
    private double _lastTime = double.NaN;

    // Fusion tuning (see class summary / offline fit report attitude-eval/fit-report-20261225.md).
    private const double HeadingWindowSeconds = 1.6;
    private const double HeadingMinSpanSeconds = 0.8;
    private const double FusionTauSeconds = 1.2;
    private const double LevelMaxTurnRateDegS = 0.6;
    private const double LevelMaxRollRateDegS = 2.5;
    private const double LevelMinNy = 0.75;
    private const double LevelMaxNy = 1.25;
    private const double FusionMaxAosDeg = 6.0;
    private const double TurnFullWeightRollRateDegS = 2.0;
    private const double TurnZeroWeightRollRateDegS = 8.0;
    private const double TurnRefMaxDeg = 80.0;
    private const double NyTurnToleranceDeg = 10.0;

    /// <summary>0 = auto-detect the native pitch sign, +1 / -1 = forced by the user.</summary>
    public int ForcedPitchSign { get; set; }

    /// <summary>-1 when the aircraft reports its horizon pitch inverted.</summary>
    public int DetectedPitchSign { get; private set; } = 1;

    private string _lastVehicle = "";
    private double _pitchDot;
    private int _pitchVotes;

    /// <summary>True once the automatic sign vote produced a result for the current vehicle.</summary>
    public bool SignDecided { get; private set; }

    public AttitudeFusion(double smoothing = 0.45)
    {
        _alpha = Math.Clamp(smoothing, 0.01, 1.0);
    }

    public AttitudeSolution Update(TelemetrySnapshot s)
    {
        // The match-loading placeholder has no meaningful attitude data. Sampling it
        // poisons the 60-sample vote (it used to flip the sign on entry).
        if (IsPlaceholderVehicle(s.VehicleType))
        {
            _hdg.Clear();
            _confidence = 0;
            return new AttitudeSolution { Source = AttitudeSource.Unavailable, Confidence = 0 };
        }

        if (!s.Valid || !s.InFlight)
        {
            _hdg.Clear();
            _confidence = 0;
            _bankSmooth *= 0.8;
            _lastTime = double.NaN;
            return new AttitudeSolution { Source = AttitudeSource.Unavailable, Confidence = 0 };
        }

        // ---- pitch ----
        double pitchSynth = s.FlightPathAngleDeg + s.AoaDeg;

        // ---- native path ----
        // The game value is used directly, except for its sign: some aircraft (F/A-18E, MiG-19)
        // report the horizon pitch inverted. Vote on the sign against the physical estimate
        // instead of trusting one convention; the user can force it with the pitchSign config.
        if (s.PitchDeg.HasValue && s.BankDeg.HasValue)
        {
            if (s.VehicleType != _lastVehicle)
            {
                _lastVehicle = s.VehicleType;
                _pitchDot = 0;
                _pitchVotes = 0;
                SignDecided = false;
                DetectedPitchSign = 1;
            }

            if (ForcedPitchSign != 0)
            {
                DetectedPitchSign = ForcedPitchSign;
            }
            else if (!SignDecided && _pitchVotes < 60 && Math.Abs(pitchSynth) > 3.0 && Math.Abs(s.PitchDeg.Value) > 1.0)
            {
                _pitchDot += s.PitchDeg.Value * pitchSynth;
                _pitchVotes++;
                if (_pitchVotes >= 60)
                {
                    SignDecided = true;
                    DetectedPitchSign = _pitchDot >= 0 ? 1 : -1;
                    Console.WriteLine($"native pitch sign for {_lastVehicle}: {DetectedPitchSign} " +
                                      "(auto-detected; persisted per vehicle)");
                }
            }

            _pitchSmooth = DetectedPitchSign * s.PitchDeg.Value;
            _bankSmooth = s.BankDeg.Value;
            _confidence = 1.0;
            return new AttitudeSolution
            {
                PitchDeg = _pitchSmooth,
                BankDeg = _bankSmooth,
                Source = AttitudeSource.Game,
                Confidence = 1.0,
            };
        }

        // ---- synthetic (EST) path ----
        // Vehicle change: do not carry the previous airframe's bank/roll sign/heading window.
        if (!string.Equals(s.VehicleType, _lastVehicle, StringComparison.OrdinalIgnoreCase))
        {
            _lastVehicle = s.VehicleType;
            _pitchSmooth = 0;
            _bankSmooth = 0;
            _bankSign = 1.0;
            _turnRateDegS = 0;
            _lastTime = double.NaN;
            _hdg.Clear();
            _pitchDot = 0;
            _pitchVotes = 0;
            SignDecided = false;
            DetectedPitchSign = 1;
        }
        if (ForcedPitchSign != 0) DetectedPitchSign = ForcedPitchSign;

        double pitchSigned = ForcedPitchSign != 0 ? pitchSynth * ForcedPitchSign : pitchSynth;
        _pitchSmooth += (pitchSigned - _pitchSmooth) * _alpha;

        double stepDt = double.IsNaN(_lastTime) ? 0.04 : Math.Clamp(s.ElapsedSeconds - _lastTime, 0.0, 0.2);
        _lastTime = s.ElapsedSeconds;

        double wx = s.RollRateDegS;
        double ny = s.NyG;
        double tasMs = Math.Max(1.0, s.TasKmh / 3.6);
        double vy = s.VyMs;
        if (Math.Abs(wx) > 15.0) _bankSign = Math.Sign(wx);

        // Short-term propagation from the /state roll rate (Wx, deg/s).  This is what makes
        // roll-in / roll-out immediate on every EST aircraft.
        double bank = Wrap180(_bankSmooth + wx * stepDt);

        if (s.HasHeading)
        {
            // Heading trend over ~1.6 s as a least-squares slope (deg/s).  First/last
            // differentiation was too noisy at 25 Hz; the regression also gives the span.
            _hdg.Enqueue((s.ElapsedSeconds, s.HeadingDeg));
            while (_hdg.Count > 2 && s.ElapsedSeconds - _hdg.Peek().T > HeadingWindowSeconds) _hdg.Dequeue();
            while (_hdg.Count > MaxSamples) _hdg.Dequeue();

            double? omega = null;
            if (_hdg.Count >= 2)
            {
                var arr = _hdg.ToArray();
                double span = arr[^1].T - arr[0].T;
                if (span >= HeadingMinSpanSeconds)
                {
                    int n = arr.Length;
                    double mt = 0, mh = 0;
                    var hs = new double[n];
                    double unwrapped = 0, prev = arr[0].Hdg;
                    for (int i = 0; i < n; i++)
                    {
                        if (i > 0) { unwrapped += Wrap180(arr[i].Hdg - prev); prev = arr[i].Hdg; }
                        hs[i] = unwrapped;
                        mt += arr[i].T - arr[0].T;
                        mh += hs[i];
                    }
                    mt /= n; mh /= n;
                    double cov = 0, var = 0;
                    for (int i = 0; i < n; i++)
                    {
                        double dt = (arr[i].T - arr[0].T) - mt;
                        cov += dt * (hs[i] - mh);
                        var += dt * dt;
                    }
                    if (var > 1e-6) omega = cov / var;
                }
            }
            _turnRateDegS = omega ?? 0;

            double wt = 0.0, phit = 0.0;
            bool turnRef = false;

            // (1) Level recovery: heading steady, no roll, Ny ~ 1.  Deliberately allowed
            // regardless of the current bank estimate so a loop/post-stall drift can recover.
            if (omega is double om0
                && Math.Abs(om0) <= LevelMaxTurnRateDegS
                && Math.Abs(wx) <= LevelMaxRollRateDegS
                && Math.Abs(s.AosDeg) <= FusionMaxAosDeg
                && ny >= LevelMinNy && ny <= LevelMaxNy)
            {
                phit = 0.0;
                wt = 1.0;
                turnRef = true;
            }
            // (2) Dynamic coordinated-turn reference.  Uses heading-turn physics as a slow
            // absolute reference, not as the sole bank source.  Weight fades out while rolling.
            else if (omega is double om && Math.Abs(s.AosDeg) <= FusionMaxAosDeg)
            {
                double absWx = Math.Abs(wx);
                if (absWx <= TurnFullWeightRollRateDegS) wt = 1.0;
                else if (absWx < TurnZeroWeightRollRateDegS)
                    wt = (TurnZeroWeightRollRateDegS - absWx) / (TurnZeroWeightRollRateDegS - TurnFullWeightRollRateDegS);
                if (wt > 0)
                {
                    double vh = Math.Sqrt(Math.Max(0.0, tasMs * tasMs - vy * vy));
                    phit = Math.Atan2(vh * (om * Math.PI / 180.0), 9.80665) * 180.0 / Math.PI;
                    phit = Math.Clamp(phit, -TurnRefMaxDeg, TurnRefMaxDeg);
                    turnRef = true;
                }
            }

            // (3) Steady-turn Ny anchor: magnitude acos(1/Ny), sign from current state / last roll.
            double wn = 0.0, phin = 0.0;
            if (Math.Abs(vy) < 3.0 && ny > 1.08 && ny < 2.6 && Math.Abs(wx) < 5.0 && Math.Abs(bank) < 95.0)
            {
                double mag = Math.Acos(Math.Clamp(1.0 / ny, -1.0, 1.0)) * 180.0 / Math.PI;
                double sign = bank >= 0 ? 1.0 : -1.0;
                if (Math.Abs(bank) <= 3.0) sign = _bankSign;
                phin = mag * sign;
                wn = 1.0;
                if (turnRef && Math.Abs(Wrap180(phin - phit)) > NyTurnToleranceDeg) wn = 0.0;
            }

            double wsum = wt + wn;
            if (wsum > 0)
            {
                double et = wt > 0 ? Wrap180(phit - bank) : 0.0;
                double en = wn > 0 ? Wrap180(phin - bank) : 0.0;
                double err = (wt * et + wn * en) / wsum;
                double alpha = 1.0 - Math.Exp(-stepDt / FusionTauSeconds);
                bank = Wrap180(bank + alpha * err);
            }
        }
        else
        {
            // No raw compass (F-35/J-35, Rafale C, ...): keep the proven Wx integration +
            // steady-turn Ny anchor + gentle level decay that these aircraft already used.
            // There is no heading to distinguish a shallow banked turn from level flight.
            _turnRateDegS = 0;
            bool steady = Math.Abs(vy) < 3.0 && ny > 1.08 && ny < 2.6 && Math.Abs(wx) < 5.0;
            if (steady)
            {
                double target = Math.Acos(Math.Clamp(1.0 / ny, -1.0, 1.0)) * 180.0 / Math.PI * _bankSign;
                double k = 1.0 - Math.Exp(-stepDt / 2.0);
                bank += (target - bank) * k;
            }
            else if (Math.Abs(wx) < 2.0)
            {
                double decay = 40.0 * stepDt;
                bank += Math.Clamp(-bank, -decay, decay);
            }
            bank = Wrap180(bank);
        }

        _bankSmooth = bank;
        // Confidence drops when the aircraft is manoeuvring hard or the data looks noisy.
        double noise = Math.Abs(ny - 1.0) > 4 ? 0.75 : 1.0;
        _confidence = Math.Min(1.0, _confidence + 0.1) * 0.98 + 0.02 * noise;

        return new AttitudeSolution
        {
            PitchDeg = _pitchSmooth,
            BankDeg = _bankSmooth,
            Source = AttitudeSource.Estimated,
            Confidence = Math.Clamp(_confidence, 0, 1),
        };
    }

    /// <summary>Restart the automatic pitch-sign vote (does not touch the forced value).</summary>
    public void ResetPitchSignDetection()
    {
        _pitchDot = 0;
        _pitchVotes = 0;
        SignDecided = false;
        _lastVehicle = "";
        DetectedPitchSign = ForcedPitchSign != 0 ? ForcedPitchSign : 1;
    }

    private static bool IsPlaceholderVehicle(string? vehicle) =>
        !string.IsNullOrWhiteSpace(vehicle)
        && vehicle.Trim().StartsWith("dummy_plane", StringComparison.OrdinalIgnoreCase);

    private static void Normalize(ref double angle)
    {
        while (angle > 180) angle -= 360;
        while (angle < -180) angle += 360;
    }

    private static double Wrap180(double angle)
    {
        while (angle > 180) angle -= 360;
        while (angle < -180) angle += 360;
        return angle;
    }

    /// <summary>Current low-passed turn rate, deg/s (exposed for testing/logging).</summary>
    public double TurnRateDegS => _turnRateDegS;
}












