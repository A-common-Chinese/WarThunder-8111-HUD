// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

namespace WtHud.Telemetry;

/// <summary>
/// Stateful resolver for the single effective-AGL variable consumed by altitude alerts,
/// the radar-altitude tape, <c>radio_alt_value</c> and the <c>agl</c>/<c>aglSource</c> fields.
///
/// Priority:
///   1. fresh real <c>radio_altitude</c> (already converted to metres) → source "radio";
///   2. for <see cref="RadioHoldMs"/> after the real value vanishes, keep the last radio value
///      (source "radio") so a momentary dropout does not step to terrain AGL / flicker alerts;
///   3. optional offline-map <c>terrainAgl</c> → source "terrain";
///   4. otherwise no value / no source (Missing).
///
/// Switching vehicles (or an invalid frame) resets the hold; one game/match can change aircraft
/// without restarting WtHud, and the old aircraft's radio value must not leak into the new one.
/// </summary>
public sealed class EffectiveAglResolver
{
    /// <summary>Radio-loss grace before switching to terrain AGL (user chose 0.3–0.5 s).</summary>
    public const long RadioHoldMs = 400;

    private double? _lastRadioM;
    private long _lastRadioAtMs;
    private string _vehicle = "";
    private bool _hasVehicle;

    public (double? ValueM, string? Source) Resolve(
        double? radioAglM, double? terrainAglM, string vehicle, long nowMs, bool valid)
    {
        vehicle ??= "";
        if (!valid)
        {
            Reset();
            return (null, null);
        }
        if (!_hasVehicle || !string.Equals(vehicle, _vehicle, StringComparison.OrdinalIgnoreCase))
        {
            _lastRadioM = null;
            _lastRadioAtMs = 0;
            _vehicle = vehicle;
            _hasVehicle = true;
        }

        // Negative / absurd values are treated as missing, not clamped into a fake reading.
        // Real radio altimeters and terrain AGL are non-negative; a negative terrain AGL is the
        // signature of a wrong map, so let it fall through to Missing and let OfflineMap re-evaluate.
        if (radioAglM is double radio && double.IsFinite(radio) && radio >= 0 && radio <= 50000)
        {
            _lastRadioM = radio;
            _lastRadioAtMs = nowMs;
            return (radio, "radio");
        }

        if (_lastRadioM is double held && nowMs >= _lastRadioAtMs && nowMs - _lastRadioAtMs <= RadioHoldMs)
            return (held, "radio");

        if (terrainAglM is double terrain && double.IsFinite(terrain) && terrain >= 0 && terrain <= 50000)
            return (terrain, "terrain");

        return (null, null);
    }

    public void Reset()
    {
        _lastRadioM = null;
        _lastRadioAtMs = 0;
        _vehicle = "";
        _hasVehicle = false;
    }
}
