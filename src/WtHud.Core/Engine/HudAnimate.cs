// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using System.Collections.Concurrent;
using WtHud.Customization;
using WtHud.Hud;

namespace WtHud.Engine;

public readonly record struct HudAnimationTransform(
    double OffsetXDeg, double OffsetYDeg, double Scale, double Opacity)
{
    public static readonly HudAnimationTransform Identity = new(0, 0, 1, 1);
}

/// <summary>
/// v1.0.3 unified animation runtime. All animation forms (new inline clip, built-in preset clip,
/// legacy mode/keyframes or legacy HUD-unit data fields) are resolved into one HudAnimationClip
/// and evaluated by the same evaluator. There is no second animation path.
/// </summary>
public static class HudAnimate
{
    public static HudAnimationTransform Evaluate(string? animationId, HudPresentationContext context)
    {
        var spec = HudAnimationPresets.Create(animationId);
        return EvaluateSpec(spec, context);
    }

    /// <summary>Evaluate any HudAnimationSpec (new tracks or legacy fields) without applying to prims.</summary>
    public static HudAnimationTransform EvaluateSpec(HudAnimationSpec? spec, HudPresentationContext context)
    {
        var clip = HudAnimationClip.FromSpec(spec);
        if (clip.IsEmpty) return HudAnimationTransform.Identity;
        var transform = EvaluateClip(clip, context, out var hidden);
        return hidden ? new HudAnimationTransform(0, 0, 1, 0) : transform;
    }

    /// <summary>Evaluate a unit's effective clip (inline/preset/legacy data) without applying it to prims.</summary>
    public static HudAnimationTransform EvaluateUnit(HudUnit unit, HudPresentationContext context, out bool hidden)
    {
        return EvaluateUnitCore(unit, context, out hidden);
    }

    public static void Apply(List<HudPrim> prims, HudUnit unit, HudPresentationContext context)
    {
        if (prims.Count == 0) return;
        var transform = EvaluateUnitCore(unit, context, out var hidden);
        if (hidden || transform.Opacity <= 0)
        {
            prims.Clear();
            return;
        }
        if (Math.Abs(transform.OffsetXDeg) < 1e-9 && Math.Abs(transform.OffsetYDeg) < 1e-9
            && Math.Abs(transform.Scale - 1) < 1e-9 && transform.Opacity >= 0.999)
            return;

        var dx = transform.OffsetXDeg * context.PxPerDeg;
        var dy = transform.OffsetYDeg * context.PxPerDeg;
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (var prim in prims)
            foreach (var (px, py) in prim.Points)
            {
                minX = Math.Min(minX, px); minY = Math.Min(minY, py);
                maxX = Math.Max(maxX, px); maxY = Math.Max(maxY, py);
            }
        var hasBounds = minX <= maxX;
        var cx = hasBounds ? (minX + maxX) * 0.5 : 0;
        var cy = hasBounds ? (minY + maxY) * 0.5 : 0;
        foreach (var prim in prims)
        {
            for (var i = 0; i < prim.Points.Count; i++)
            {
                var (px, py) = prim.Points[i];
                prim.Points[i] = (cx + (px - cx) * transform.Scale + dx,
                    cy + (py - cy) * transform.Scale + dy);
            }
            prim.Radius *= transform.Scale;
            prim.Width *= transform.Scale;
            prim.FontSize *= transform.Scale;
            var c = prim.Color;
            prim.Color = new HudColor(c.R, c.G, c.B,
                (byte)Math.Clamp((int)(c.A * transform.Opacity), 0, 255));
        }
    }

    private static HudAnimationTransform EvaluateUnitCore(HudUnit unit, HudPresentationContext context, out bool hidden)
    {
        hidden = false;
        if (unit.Animation is { } inline)
            return EvaluateStateful(inline, unit, context, out hidden);
        var clip = ResolveLegacyClip(unit);
        if (clip is null || clip.IsEmpty) return HudAnimationTransform.Identity;
        return EvaluateClip(clip, context, out hidden);
    }

    // ---- v1.0.3 trigger + multi-state playback ------------------------------------------------

    private sealed class PlaybackState
    {
        public string Run { get; set; } = "";
        public double Start { get; set; }
        public long LastSeenMs { get; set; }
    }

    private static readonly ConcurrentDictionary<string, PlaybackState> PlaybackStates = new();

    // Editor timeline preview state report: when WT_PREVIEW_ANIM_REPORT=1, each stateful preview
    // evaluation records "run\tname"; Program prints them as "ANIMSTATE\t..." for the editor.
    private static readonly List<string> PreviewStateReport = new();
    public const string PreviewReportEnv = "WT_PREVIEW_ANIM_REPORT";

    public static void BeginPreviewStateReport()
    {
        lock (PreviewStateReport) PreviewStateReport.Clear();
    }

    public static IReadOnlyList<string> TakePreviewStateReport()
    {
        lock (PreviewStateReport)
        {
            var copy = PreviewStateReport.ToArray();
            PreviewStateReport.Clear();
            return copy;
        }
    }

    private static void ReportPreviewState(string run, string displayName)
    {
        if (Environment.GetEnvironmentVariable(PreviewReportEnv) != "1") return;
        lock (PreviewStateReport) PreviewStateReport.Add(run + "\t" + displayName);
    }

    /// <summary>Clear trigger/state playback memory (tests or when reloading animation data).</summary>
    public static void ResetAnimationPlayback(string? scope = null)
    {
        if (scope is null) { PlaybackStates.Clear(); return; }
        var prefix = scope + "\u0001";
        foreach (var key in PlaybackStates.Keys)
            if (key.StartsWith(prefix, StringComparison.Ordinal)) PlaybackStates.TryRemove(key, out _);
    }

    /// <summary>
    /// Stateful evaluation for inline/inherited specs that have a default Trigger or conditional States.
    /// Preview/timeline mode (AnimationTimeSeconds set): playhead time is the local clip time; the state is
    /// forced by WT_PREVIEW_ANIM_STATE (or chosen by conditions), so scrub/play works deterministically.
    /// Live mode: wall-clock state machine keyed by the target's AnimationKey (module default units share one
    /// key). Entering a state / trigger rising edge resets that target's local clock to 0.
    /// </summary>
    private static HudAnimationTransform EvaluateStateful(HudAnimationSpec root, HudUnit unit,
        HudPresentationContext context, out bool hidden)
    {
        hidden = false;
        if (context.AnimationTimeSeconds is { } previewTime)
        {
            var chosenPreview = ChoosePreviewClip(root, context);
            if (chosenPreview is null) return HudAnimationTransform.Identity;
            var previewClip = HudAnimationClip.FromSpec(chosenPreview);
            if (previewClip.IsEmpty) return HudAnimationTransform.Identity;
            if (root.States is { Count: > 0 } || !string.IsNullOrWhiteSpace(root.Trigger))
            {
                var forced = context.PreviewAnimationState;
                if (string.Equals(forced, "@default", StringComparison.OrdinalIgnoreCase))
                {
                    ReportPreviewState("default", "默认 clip（强制）");
                }
                else if (!string.IsNullOrWhiteSpace(forced))
                {
                    var previewStateIndex = root.States?.FindIndex(s =>
                        string.Equals(s.Id, forced, StringComparison.OrdinalIgnoreCase)) ?? -1;
                    if (previewStateIndex >= 0)
                    {
                        var state = root.States![previewStateIndex];
                        ReportPreviewState($"state:{previewStateIndex}:{state.Id}", state.Name ?? state.Id ?? "状态");
                    }
                    else ReportPreviewState("default", "默认 clip（强制）");
                }
                else
                {
                    var matchedStateIndex = SelectState(root, context);
                    if (matchedStateIndex >= 0)
                    {
                        var state = root.States![matchedStateIndex];
                        ReportPreviewState($"state:{matchedStateIndex}:{state.Id}", state.Name ?? state.Id ?? "状态");
                    }
                    else if (root.States is { Count: > 0 })
                        ReportPreviewState("default", "未命中状态 → 默认 clip");
                    else
                        ReportPreviewState("trigger", "触发/默认 clip");
                }
            }
            return EvaluateClipAt(previewClip, previewTime, context, out hidden);
        }

        bool hasStates = root.States is { Count: > 0 };
        bool hasTrigger = !string.IsNullOrWhiteSpace(root.Trigger);
        double now = context.AnimationWallTimeSeconds ?? Environment.TickCount64 / 1000.0;
        if (!hasStates && !hasTrigger)
        {
            // Existing v1.0.3 inline clips without trigger/states keep the old global-clock behavior.
            var plain = HudAnimationClip.FromSpec(root);
            return plain.IsEmpty ? HudAnimationTransform.Identity : EvaluateClipAt(plain, now, context, out hidden);
        }

        var key = (context.AnimationScopeKey ?? "") + "\u0001"
                  + (string.IsNullOrWhiteSpace(unit.AnimationKey) ? "unit:" + unit.Id : unit.AnimationKey);
        var playback = PlaybackStates.GetOrAdd(key, _ => new PlaybackState());
        playback.LastSeenMs = Environment.TickCount64;

        int stateIndex = SelectState(root, context);
        HudAnimationSpec? active;
        string run;
        if (stateIndex >= 0)
        {
            var state = root.States![stateIndex];
            active = state.Animation;
            run = "state:" + stateIndex + ":" + (state.Id ?? "");
        }
        else
        {
            active = root;
            if (hasTrigger)
            {
                if (!EvalBool(root.Trigger!, context, false))
                {
                    if (playback.Run == "trigger") playback.Run = "base";
                    return HudAnimationTransform.Identity;
                }
                run = "trigger";
            }
            else
            {
                run = "default";
            }
        }

        if (!string.Equals(playback.Run, run, StringComparison.Ordinal))
        {
            playback.Run = run;
            playback.Start = now;
        }
        double local = Math.Max(0, now - playback.Start);
        var clip = HudAnimationClip.FromSpec(active);
        if (clip.IsEmpty) return HudAnimationTransform.Identity;
        return EvaluateClipAt(clip, local, context, out hidden);
    }

    private static HudAnimationSpec? ChoosePreviewClip(HudAnimationSpec root, HudPresentationContext context)
    {
        var forced = context.PreviewAnimationState;
        if (string.Equals(forced, "@default", StringComparison.OrdinalIgnoreCase)) return root;
        if (!string.IsNullOrWhiteSpace(forced))
        {
            var state = root.States?.FirstOrDefault(s =>
                string.Equals(s.Id, forced, StringComparison.OrdinalIgnoreCase));
            if (state is not null) return state.Animation;
        }
        int index = SelectState(root, context);
        return index >= 0 ? root.States![index].Animation : root;
    }

    private static int SelectState(HudAnimationSpec root, HudPresentationContext context)
    {
        if (root.States is not { Count: > 0 } states) return -1;
        for (var i = 0; i < states.Count; i++)
            if (!string.IsNullOrWhiteSpace(states[i].Condition) && EvalBool(states[i].Condition, context, false))
                return i;
        return -1;
    }

    private static bool EvalBool(string expression, HudPresentationContext context, bool fallback)
    {
        if (context.Eval is null) return fallback;
        try
        {
            return HudExpression.CompileCached(expression, context.Eval.Variables?.Keys)
                .Evaluate(context.Eval).AsBool();
        }
        catch (HudExpressionException) { return fallback; }
    }

    /// <summary>True when a unit already carries its own animation source; module default must not override it.</summary>
    public static bool HasAnimationSource(HudUnit unit)
    {
        if (unit.Animation is not null) return true;
        if (!string.IsNullOrWhiteSpace(unit.AnimationId)) return true;
        return unit.Data.TryGetValue("animationMode", out var mode) && !string.IsNullOrWhiteSpace(mode.AsText());
    }

    /// <summary>Resolve the effective clip for a unit: inline/inherited clip > AnimationId preset > legacy HUD-unit data.</summary>
    private static HudAnimationClip? ResolveLegacyClip(HudUnit unit)
    {
        HudAnimationSpec? spec = null;
        bool fromData = false;
        if (!string.IsNullOrWhiteSpace(unit.AnimationId))
        {
            spec = HudAnimationPresets.Create(unit.AnimationId);
            if (spec is null) return null;
        }
        else if (DataText(unit, "animationMode") is { Length: > 0 } mode)
        {
            fromData = true;
            spec = new HudAnimationSpec
            {
                Mode = mode,
                Speed = ParseNumber(DataText(unit, "animationSpeed"), 1.0),
                Min = ParseNumber(DataText(unit, "animationMin"), 0.2),
                Max = ParseNumber(DataText(unit, "animationMax"), 1.0),
                Condition = DataText(unit, "animationCondition"),
            };
        }
        if (spec is null) return null;

        var clip = HudAnimationClip.FromSpec(spec);
        if (clip.IsEmpty) return null;
        // Legacy HUD-unit data expressions: animationGate / animationSpeedExpression / animationSteadyExpression
        // historically applied to both presets and legacy data specs; animationCondition only to data specs.
        clip = clip.WithLegacyData(
            DataText(unit, "animationGate"),
            fromData ? DataText(unit, "animationCondition") : null,
            DataText(unit, "animationSpeedExpression"),
            DataText(unit, "animationSteadyExpression"));
        return clip;
    }

    private static HudAnimationTransform EvaluateClip(HudAnimationClip clip, HudPresentationContext context, out bool hidden)
        => EvaluateClipAt(clip, context.AnimationTimeSeconds ?? Environment.TickCount64 / 1000.0, context, out hidden);

    /// <summary>Evaluate a clip at an explicit base clock (global time, or a trigger/state-local time).</summary>
    private static HudAnimationTransform EvaluateClipAt(HudAnimationClip clip, double clock, HudPresentationContext context, out bool hidden)
    {
        hidden = false;

        // Legacy animationCondition: false hides (kept until the display-model round migrates it to visibility).
        if (!string.IsNullOrWhiteSpace(clip.HideCondition))
        {
            if (context.Eval is null) { hidden = true; return HudAnimationTransform.Identity; }
            try
            {
                if (!HudExpression.CompileCached(clip.HideCondition, context.Eval.Variables?.Keys)
                        .Evaluate(context.Eval).AsBool())
                {
                    hidden = true;
                    return HudAnimationTransform.Identity;
                }
            }
            catch (HudExpressionException)
            {
                hidden = true;
                return HudAnimationTransform.Identity;
            }
        }

        // gate: false = paused on static base (still visible).
        if (!string.IsNullOrWhiteSpace(clip.Gate))
        {
            if (context.Eval is null) return HudAnimationTransform.Identity;
            try
            {
                if (!HudExpression.CompileCached(clip.Gate, context.Eval.Variables?.Keys)
                        .Evaluate(context.Eval).AsBool())
                    return HudAnimationTransform.Identity;
            }
            catch (HudExpressionException) { return HudAnimationTransform.Identity; }
        }

        // freeze/steady: true = no animation, static base (fully lit; Cross uses this near impact).
        if (!string.IsNullOrWhiteSpace(clip.Freeze) && context.Eval is not null)
        {
            try
            {
                if (HudExpression.CompileCached(clip.Freeze, context.Eval.Variables?.Keys)
                        .Evaluate(context.Eval).AsBool())
                    return HudAnimationTransform.Identity;
            }
            catch (HudExpressionException) { }
        }

        double speed = 1.0;
        if (!string.IsNullOrWhiteSpace(clip.SpeedExpression) && context.Eval is not null)
        {
            try
            {
                double raw = HudExpression.CompileCached(clip.SpeedExpression, context.Eval.Variables?.Keys)
                    .Evaluate(context.Eval).AsNumber();
                if (double.IsFinite(raw) && raw > 0)
                {
                    double factor = clip.SpeedExpressionIsHz
                        ? raw / Math.Max(0.0001, clip.BaseSpeedHz)
                        : raw;
                    speed = Math.Clamp(factor, 0.01, 60.0);
                }
            }
            catch (HudExpressionException) { }
        }

        double tt = clock * speed;
        double duration = clip.Duration;
        if (duration <= 0.0001) return HudAnimationTransform.Identity;
        double t;
        if (clip.Loop == "once")
        {
            t = Math.Clamp(tt, 0.0, duration);
        }
        else
        {
            t = tt % duration;
            if (t < 0) t += duration;
        }

        double x = 0, y = 0, scale = 1, opacity = 1;
        foreach (var track in clip.Tracks)
        {
            if (track.Keys.Count == 0) continue;
            double value = EvaluateTrack(track, t);
            switch (track.Channel.Trim().ToLowerInvariant())
            {
                case "opacity": opacity *= value; break;
                case "offsetx": x += value; break;
                case "offsety": y += value; break;
                case "scale": scale *= value; break;
            }
        }
        opacity = Math.Clamp(opacity, 0, 1);
        if (!double.IsFinite(x)) x = 0;
        if (!double.IsFinite(y)) y = 0;
        if (!double.IsFinite(scale)) scale = 1;
        return new HudAnimationTransform(x, y, scale, opacity);
    }

    private static double EvaluateTrack(HudAnimationTrack track, double t)
    {
        var keys = track.Keys;
        if (keys.Count == 0) return 0;
        if (t <= keys[0].Time) return keys[0].Value;
        if (t >= keys[^1].Time) return keys[^1].Value;
        for (var i = 0; i < keys.Count - 1; i++)
        {
            var a = keys[i];
            var b = keys[i + 1];
            // At an exact key time, start the outgoing segment (k=0 -> b.Value at t==b.Time
            // would be wrong for hold easing, so the half-open interval [a, b) is used).
            if (t < a.Time || t >= b.Time) continue;
            double span = b.Time - a.Time;
            if (span <= 1e-9) return b.Value;
            double k = Math.Clamp((t - a.Time) / span, 0, 1);
            k = ApplyEasing(k, a.Easing);
            return a.Value + (b.Value - a.Value) * k;
        }
        return keys[^1].Value;
    }

    /// <summary>Sample one track at a time (used by the timeline curve preview). Keys must be ordered by Time.</summary>
    public static double SampleTrack(HudAnimationTrack track, double t) => EvaluateTrack(track, t);

    private static double ApplyEasing(double k, string? easing)
    {
        switch (HudAnimationClip.NormalizeEasing(easing))
        {
            case "hold": return 0;
            case "easeIn": return k * k;
            case "easeOut": return 1 - (1 - k) * (1 - k);
            case "easeInOut": return k * k * (3 - 2 * k);
            case "sineIn": return 1 - Math.Cos(Math.PI * k * 0.5);
            case "sineOut": return Math.Sin(Math.PI * k * 0.5);
            case "sineInOut": return 0.5 - 0.5 * Math.Cos(Math.PI * k);
            default: return k;
        }
    }

    private static string? DataText(HudUnit unit, string key) =>
        unit.Data.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value.AsText())
            ? value.AsText() : null;

    private static double ParseNumber(string? text, double fallback) =>
        text is not null && double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out var value)
        && double.IsFinite(value) ? value : fallback;
}
