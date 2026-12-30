// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Text.Json.Serialization;

namespace WtHud.Customization;

/// <summary>
/// v1.0.3 unified animation clip model (one runtime evaluator for modules, elements and HUD units).
/// Per-property tracks; each key owns the outgoing easing to the next key.
/// </summary>
public sealed class HudAnimationKey
{
    [JsonPropertyName("time")] public double Time { get; set; }
    [JsonPropertyName("value")] public double Value { get; set; }
    [JsonPropertyName("easing")] public string Easing { get; set; } = "linear";
}

public sealed class HudAnimationTrack
{
    [JsonPropertyName("channel")] public string Channel { get; set; } = "";
    [JsonPropertyName("keys")] public List<HudAnimationKey> Keys { get; set; } = new();
}

/// <summary>
/// Normalized, immutable animation clip used by the runtime evaluator.
/// Built from the serialized <see cref="HudAnimationSpec"/> (new tracks or legacy mode/keyframes).
/// </summary>
public sealed class HudAnimationClip
{
    public static readonly HudAnimationClip Empty = new();

    public double Duration { get; init; }
    /// <summary>"loop" or "once".</summary>
    public string Loop { get; init; } = "loop";
    public IReadOnlyList<HudAnimationTrack> Tracks { get; init; } = Array.Empty<HudAnimationTrack>();
    /// <summary>Optional expression: false = play is paused and the base (static) image is shown.</summary>
    public string? Gate { get; init; }
    /// <summary>Optional expression: true = freeze on the base (static) image (legacy animationSteadyExpression).</summary>
    public string? Freeze { get; init; }
    /// <summary>Optional expression: playback speed. New clips use a multiplier; legacy speed expressions use Hz (see SpeedExpressionIsHz).</summary>
    public string? SpeedExpression { get; init; }
    /// <summary>Legacy animationCondition: false hides the target. Kept for compatibility; display model round migrates it to visibility.</summary>
    public string? HideCondition { get; init; }
    public bool SpeedExpressionIsHz { get; init; }
    public double BaseSpeedHz { get; init; } = 1.0;
    /// <summary>True for clips generated from legacy mode=blink/pulse (only those historically honored animationSpeedExpression).</summary>
    public bool LegacyModeSpeedEligible { get; init; }

    public bool IsEmpty
    {
        get
        {
            foreach (var t in Tracks)
                if (t.Keys.Count > 0) return false;
            return true;
        }
    }

    public static HudAnimationClip FromSpec(HudAnimationSpec? spec)
    {
        if (spec is null) return Empty;

        // New model: explicit tracks win over all legacy fields.
        if (spec.Tracks is { Count: > 0 } explicitTracks)
        {
            var tracks = NormalizeTracks(explicitTracks);
            if (tracks.Count == 0) return Empty;
            return new HudAnimationClip
            {
                Tracks = tracks,
                Duration = MaxTime(tracks),
                Loop = NormalizeLoop(spec.Loop),
                Gate = NonEmpty(spec.Gate),
                Freeze = NonEmpty(spec.Freeze),
                SpeedExpression = NonEmpty(spec.SpeedExpression),
                HideCondition = NonEmpty(spec.Condition),
            };
        }

        // Legacy keyframes: now effective in the 1.0 pipeline; split into per-property tracks.
        if (spec.Keyframes is { Count: > 0 })
        {
            var ordered = spec.Keyframes
                .Where(k => double.IsFinite(k.Time) && double.IsFinite(k.X) && double.IsFinite(k.Y)
                            && double.IsFinite(k.Scale) && double.IsFinite(k.Opacity))
                .Select(k => new HudKeyframe
                {
                    Time = Math.Max(0, k.Time), X = k.X, Y = k.Y, Scale = k.Scale,
                    Opacity = Math.Clamp(k.Opacity, 0, 1), Easing = NormalizeEasing(k.Easing),
                })
                .OrderBy(k => k.Time)
                .ToList();
            if (ordered.Count == 0) return Empty;
            var opacity = Track("opacity", ordered.Select(k => new HudAnimationKey { Time = k.Time, Value = k.Opacity, Easing = k.Easing }));
            var trackX = Track("offsetX", ordered.Select(k => new HudAnimationKey { Time = k.Time, Value = k.X, Easing = k.Easing }));
            var trackY = Track("offsetY", ordered.Select(k => new HudAnimationKey { Time = k.Time, Value = k.Y, Easing = k.Easing }));
            var trackScale = Track("scale", ordered.Select(k => new HudAnimationKey { Time = k.Time, Value = k.Scale, Easing = k.Easing }));
            var tracks = new List<HudAnimationTrack> { opacity, trackX, trackY, trackScale };
            return new HudAnimationClip
            {
                Tracks = tracks,
                Duration = MaxTime(tracks),
                Loop = NormalizeLoop(spec.Loop),
                Gate = NonEmpty(spec.Gate),
                Freeze = NonEmpty(spec.Freeze),
                SpeedExpression = NonEmpty(spec.SpeedExpression),
                HideCondition = NonEmpty(spec.Condition),
            };
        }

        // Legacy procedural modes -> exact keyframe equivalents.
        var mode = (spec.Mode ?? "").Trim().ToLowerInvariant();
        if (mode is not ("blink" or "pulse")) return Empty;

        double speed = double.IsFinite(spec.Speed) && spec.Speed > 0.01 ? spec.Speed : 0.01;
        double min = double.IsFinite(spec.Min) ? spec.Min : 0.0;
        double max = double.IsFinite(spec.Max) ? spec.Max : 1.0;
        List<HudAnimationKey> keys;
        double duration;
        if (mode == "blink")
        {
            // old: phase = time * speed; opacity = max for phase%2<1, else min. Period = 2/speed.
            duration = 2.0 / speed;
            keys = new List<HudAnimationKey>
            {
                new() { Time = 0, Value = max, Easing = "hold" },
                new() { Time = duration * 0.5, Value = min, Easing = "hold" },
                new() { Time = duration, Value = max, Easing = "hold" },
            };
        }
        else
        {
            // old: opacity = min + (max-min) * (0.5 + 0.5*sin(2*pi*speed*time)); period = 1/speed.
            // Five keys + sineIn/sineOut reproduce the sine curve exactly.
            duration = 1.0 / speed;
            double mid = (min + max) * 0.5;
            keys = new List<HudAnimationKey>
            {
                new() { Time = 0, Value = mid, Easing = "sineOut" },
                new() { Time = duration * 0.25, Value = max, Easing = "sineIn" },
                new() { Time = duration * 0.5, Value = mid, Easing = "sineOut" },
                new() { Time = duration * 0.75, Value = min, Easing = "sineIn" },
                new() { Time = duration, Value = mid, Easing = "linear" },
            };
        }
        var opacityTrack = Track("opacity", keys);
        return new HudAnimationClip
        {
            Tracks = new[] { opacityTrack },
            Duration = duration,
            Loop = NormalizeLoop(spec.Loop),
            Gate = NonEmpty(spec.Gate),
            Freeze = NonEmpty(spec.Freeze),
            SpeedExpression = NonEmpty(spec.SpeedExpression),
            HideCondition = NonEmpty(spec.Condition),
            BaseSpeedHz = speed,
            LegacyModeSpeedEligible = true,
        };
    }

    /// <summary>Apply legacy HUD-unit data overrides (animationGate / animationCondition / animationSpeedExpression / animationSteadyExpression).</summary>
    public HudAnimationClip WithLegacyData(string? gate, string? hideCondition, string? speedExpr, string? steadyExpr)
    {
        bool useSpeed = !string.IsNullOrWhiteSpace(speedExpr) && LegacyModeSpeedEligible
                        && string.IsNullOrWhiteSpace(SpeedExpression);
        return new HudAnimationClip
        {
            Duration = Duration,
            Loop = Loop,
            Tracks = Tracks,
            Gate = string.IsNullOrWhiteSpace(Gate) ? NonEmpty(gate) : Gate,
            Freeze = string.IsNullOrWhiteSpace(Freeze) ? NonEmpty(steadyExpr) : Freeze,
            SpeedExpression = useSpeed ? NonEmpty(speedExpr) : SpeedExpression,
            SpeedExpressionIsHz = useSpeed || SpeedExpressionIsHz,
            BaseSpeedHz = useSpeed ? (BaseSpeedHz > 0 ? BaseSpeedHz : 1.0) : BaseSpeedHz,
            HideCondition = string.IsNullOrWhiteSpace(HideCondition) ? NonEmpty(hideCondition) : HideCondition,
            LegacyModeSpeedEligible = LegacyModeSpeedEligible,
        };
    }

    public static string NormalizeEasing(string? easing)
    {
        var e = (easing ?? "").Trim();
        if (e.Length == 0) return "linear";
        foreach (var known in new[] { "linear", "hold", "easeIn", "easeOut", "easeInOut", "sineIn", "sineOut", "sineInOut" })
            if (string.Equals(e, known, StringComparison.OrdinalIgnoreCase)) return known;
        return e.ToLowerInvariant() switch
        {
            "step" or "stepped" => "hold",
            "easein" => "easeIn",
            "easeout" => "easeOut",
            "easeinout" => "easeInOut",
            "sinein" => "sineIn",
            "sineout" => "sineOut",
            "sineinout" => "sineInOut",
            _ => "linear",
        };
    }

    public static string NormalizeLoop(string? loop) =>
        string.Equals((loop ?? "").Trim(), "once", StringComparison.OrdinalIgnoreCase) ? "once" : "loop";

    private static string? NonEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static HudAnimationTrack Track(string channel, IEnumerable<HudAnimationKey> keys) => new()
    {
        Channel = channel,
        Keys = keys.OrderBy(k => k.Time).Select(k => new HudAnimationKey
        {
            Time = Math.Max(0, k.Time),
            Value = k.Value,
            Easing = NormalizeEasing(k.Easing),
        }).ToList(),
    };

    private static List<HudAnimationTrack> NormalizeTracks(IEnumerable<HudAnimationTrack> tracks)
    {
        var result = new List<HudAnimationTrack>();
        foreach (var track in tracks)
        {
            var channel = (track.Channel ?? "").Trim();
            if (channel.Length == 0) continue;
            var keys = track.Keys
                .Where(k => double.IsFinite(k.Time) && double.IsFinite(k.Value))
                .OrderBy(k => k.Time)
                .Select(k => new HudAnimationKey
                {
                    Time = Math.Max(0, k.Time),
                    Value = k.Value,
                    Easing = NormalizeEasing(k.Easing),
                })
                .ToList();
            if (keys.Count == 0) continue;
            result.Add(new HudAnimationTrack { Channel = channel, Keys = keys });
        }
        return result;
    }

    private static double MaxTime(IEnumerable<HudAnimationTrack> tracks)
    {
        double max = 0;
        foreach (var t in tracks)
            foreach (var k in t.Keys)
                if (k.Time > max) max = k.Time;
        return max;
    }
}
