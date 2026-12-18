// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;
using WtHud.UI;

namespace WtHud;

/// <summary>
/// Formation guidance migrated to HudUnits: wingman turn/range/action/vertical cues and the
/// lead status rows, speed bars, target bank and turn-assist band.
/// </summary>
internal sealed class LegacyFormationGuidanceFeature : IHudFeature
{
    public FormationLead? Guide { get; set; }
    public VerticalCue? Vertical { get; set; }
    public string LeadStatusMain { get; set; } = "";
    public string LeadStatusSub { get; set; } = "";
    public bool LeadStatusWarn { get; set; }
    /// <summary>Shared core only: L/R direction, accel/decel/hold, range, warning, notice/hint.
    /// Layout-native target heading/speed/bank and lead/wing rows are drawn by the layout's own units.</summary>
    public bool CoreOnly { get; set; }
    public IReadOnlyList<(string Label, string State, bool Warn)> LeadWingRows { get; set; } =
        Array.Empty<(string, string, bool)>();
    public (double CurrentKmh, double TargetKmh, double DeltaKmh)? LeadSpeedBar { get; set; }
    public TurnAssistCue? TurnAssist { get; set; }
    public double AoaDeg { get; set; }
    public double FpmTrimDeg { get; set; }
    public double? LeadTargetBankDeg { get; set; }
    public string FormationNotice { get; set; } = "";
    public string FormationHint { get; set; } = "";
    public string FormationLinkText { get; set; } = "";
    public bool FormationLinkOk { get; set; }
    public double CenterOffsetXDeg { get; set; }
    public double CenterOffsetYDeg { get; set; }
    public LengthUnit LengthUnit { get; set; } = LengthUnit.Metric;
    public SpeedUnit SpeedUnit { get; set; } = SpeedUnit.Kmh;
    public HudColor Color { get; set; } = new(255, 255, 255);
    public HudColor WarnColor { get; set; } = new(255, 190, 60);
    public HudColor FriendlyColor { get; set; } = new(140, 200, 255);

    public string Id => "bottomAlerts";

    public void Collect(HudFeatureContext context, ICollection<HudUnit> output)
    {
        _px = context.PxPerDeg;
        _output = output;
        if (CoreOnly)
        {
            Core(output);
            return;
        }
        if (LeadStatusMain.Length > 0)
        {
            Lead(output);
            return;
        }
        if (Guide is not { } g) return;
        Wingman(output, g);
    }

    private void Core(ICollection<HudUnit> output)
    {
        var font = 0.72 * _px;
        var fontSmall = 0.55 * _px;
        var col = Color;
        if (!string.IsNullOrEmpty(FormationNotice))
            Text(output, "notice", 0, 2.85, FormationNotice, fontSmall * 1.35, col, "center");
        if (Guide is { } g)
        {
            if (Math.Abs(g.TurnDeg) >= 0.6)
            {
                var ox = Math.Clamp(g.TurnDeg, -60.0, 60.0);
                var oy = Math.Clamp(AoaDeg + FpmTrimDeg, -4.0, 6.0);
                output.Add(new HudUnit
                {
                    Id = "formation.core.circle", Source = Id, Role = HudUnitRole.Guidance,
                    Primitive = HudUnitPrimitive.Circle, Placement = Place(ox, oy, 0.55), Color = col,
                    Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["radiusDeg"] = HudValue.FromNumber(0.55),
                        ["lineWidth"] = HudValue.FromNumber(1.8),
                    },
                });
            }
            if (g.OverG)
                Text(output, "turnG", 0, 3.45,
                    string.Format(L10n.Get(LangScope.Alerts, "guide.turnGWarn"), g.TurnG),
                    fontSmall * 1.25, WarnColor, "center");
            else if (Math.Abs(g.LeadRateDeg) >= 1.5)
            {
                var rate = (int)Math.Round(Math.Abs(g.LeadRateDeg));
                var tpl = L10n.Get(LangScope.Alerts, g.LeadRateDeg > 0 ? "guide.leadTurnR" : "guide.leadTurnL");
                Text(output, "leadRate", 0, 3.45, string.Format(tpl, rate), fontSmall * 1.1,
                    Fade(col, g.LeadFromLink ? 0.85 : 0.55), "center");
            }
            var turn = g.TurnDeg;
            while (turn > 180) turn -= 360;
            while (turn < -180) turn += 360;
            var deg = (int)Math.Round(Math.Abs(turn));
            string dir;
            if (deg <= 3) dir = L10n.Get(LangScope.Alerts, "guide.aligned");
            else
            {
                var tpl = L10n.Get(LangScope.Alerts, turn > 0 ? "guide.right" : "guide.left");
                dir = string.Format(tpl, deg);
            }
            Text(output, "dir", 0, 7.2, dir, font * 1.55, col, "center");
            const double gap = 0.55;
            Text(output, "range", -gap, 10.4, Units.DistanceShort(g.RangeM, LengthUnit),
                fontSmall * 1.25, Fade(col, 0.85), "right");
            Text(output, "targetRange", gap, 10.4, "\u2192 " + Units.DistancePlain(g.TargetRangeM, LengthUnit),
                fontSmall * 1.25, Fade(col, 0.6), "left");
            if (g.Action != FormationAction.None)
            {
                var hold = g.Action == FormationAction.Hold;
                var act = L10n.Get(LangScope.Alerts, hold ? "guide.hold"
                    : g.Action == FormationAction.Accelerate ? "guide.accel" : "guide.decel");
                Text(output, "action", 0, 9.6, act, fontSmall * 1.15, hold ? col : WarnColor, "center");
            }
        }
        HintOrLink(output, font, fontSmall);
    }

    private ICollection<HudUnit> _output = Array.Empty<HudUnit>();
    private double _px;

    private void Lead(ICollection<HudUnit> output)
    {
        var px = _px;
        var font = 0.72 * px;
        var fontSmall = 0.55 * px;
        var col = Color;

        Text(output, "lead.main", 0, 7.4, LeadStatusMain, font * 1.45,
            LeadStatusWarn ? WarnColor : col, "center");
        if (LeadStatusSub.Length > 0)
            Text(output, "lead.sub", 0, 8.7, LeadStatusSub, fontSmall * 1.3, WarnColor, "center");

        var rowY = 8.0;
        foreach (var row in LeadWingRows)
        {
            Text(output, "lead.row.label." + rowY.ToString("0.##", CultureInfo.InvariantCulture),
                -10.6, rowY, row.Label, fontSmall * 0.95, Fade(col, 0.85), "right");
            Text(output, "lead.row.state." + rowY.ToString("0.##", CultureInfo.InvariantCulture),
                -10.2, rowY, row.State, fontSmall * 0.95,
                row.Warn ? WarnColor : Fade(col, 0.9), "left");
            rowY += 1.2;
        }

        if (LeadSpeedBar is (double cur, double tgt, double delta))
            SpeedBars(output, 10.1, cur, tgt, delta, Math.Abs(delta) >= 5, fontSmall);

        if (TurnAssist is { } cue)
            TurnAssistBand(output, -7.6, fontSmall, cue);
    }

    private void Wingman(ICollection<HudUnit> output, FormationLead g)
    {
        var px = _px;
        var font = 0.72 * px;
        var fontSmall = 0.55 * px;
        var col = Color;

        if (Math.Abs(g.TurnDeg) >= 0.6)
        {
            var ox = Math.Clamp(g.TurnDeg, -60.0, 60.0);
            var oy = Math.Clamp(AoaDeg + FpmTrimDeg, -4.0, 6.0);
            output.Add(new HudUnit
            {
                Id = "formation.guide.circle",
                Source = Id,
                Role = HudUnitRole.Guidance,
                Primitive = HudUnitPrimitive.Circle,
                Placement = Place(ox, oy, 0.55),
                Color = col,
                Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
                {
                    ["radiusDeg"] = HudValue.FromNumber(0.55),
                    ["lineWidth"] = HudValue.FromNumber(1.8),
                },
            });
        }

        if (!string.IsNullOrEmpty(FormationNotice))
            Text(output, "notice", 0, 2.85, FormationNotice, fontSmall * 1.35, col, "center");

        if (g.OverG)
        {
            Text(output, "turnG", 0, 3.45,
                string.Format(L10n.Get(LangScope.Alerts, "guide.turnGWarn"), g.TurnG),
                fontSmall * 1.25, WarnColor, "center");
        }
        else if (Math.Abs(g.LeadRateDeg) >= 1.5)
        {
            var rate = (int)Math.Round(Math.Abs(g.LeadRateDeg));
            var tpl = L10n.Get(LangScope.Alerts, g.LeadRateDeg > 0 ? "guide.leadTurnR" : "guide.leadTurnL");
            Text(output, "leadRate", 0, 3.45, string.Format(tpl, rate), fontSmall * 1.1,
                Fade(col, g.LeadFromLink ? 0.85 : 0.55), "center");
        }

        LeadBank(output);
        VerticalCue(output, fontSmall);
        HintOrLink(output, font, fontSmall);

        var turn = g.TurnDeg;
        while (turn > 180) turn -= 360;
        while (turn < -180) turn += 360;
        var deg = (int)Math.Round(Math.Abs(turn));
        string dir;
        if (deg <= 3) dir = L10n.Get(LangScope.Alerts, "guide.aligned");
        else
        {
            var tpl = L10n.Get(LangScope.Alerts, turn > 0 ? "guide.right" : "guide.left");
            dir = string.Format(tpl, deg);
        }
        Text(output, "dir", 0, 7.2, dir, font * 1.55, col, "center");

        var gap = 0.55;
        Text(output, "range", -gap, 10.4, Units.DistanceShort(g.RangeM, LengthUnit),
            fontSmall * 1.25, Fade(col, 0.85), "right");
        Text(output, "targetRange", gap, 10.4,
            "\u2192 " + Units.DistancePlain(g.TargetRangeM, LengthUnit),
            fontSmall * 1.25, Fade(col, 0.6), "left");

        if (g.Action != FormationAction.None)
        {
            var hold = g.Action == FormationAction.Hold;
            var act = L10n.Get(LangScope.Alerts, hold ? "guide.hold"
                : g.Action == FormationAction.Accelerate ? "guide.accel" : "guide.decel");
            Text(output, "action", 0, 9.6, act, fontSmall * 1.15, hold ? col : WarnColor, "center");
        }
    }

    private void LeadBank(ICollection<HudUnit> output)
    {
        if (LeadTargetBankDeg is not double leadBank) return;
        var bankDir = leadBank >= 0 ? "R" : "L";
        Text(output, "leadBank", 0, -7.6,
            string.Format(L10n.Get(LangScope.Alerts, "guide.leadBank"), bankDir,
                Math.Abs(leadBank).ToString("0", CultureInfo.InvariantCulture)),
            0.55 * _px, WarnColor, "center");
    }

    private void HintOrLink(ICollection<HudUnit> output, double font, double fontSmall)
    {
        if (!string.IsNullOrEmpty(FormationHint))
            Text(output, "hint", 0, 7.6, FormationHint, font * 1.15, WarnColor, "center");
        else if (!string.IsNullOrEmpty(FormationLinkText))
            Text(output, "link", 0, 4.9, FormationLinkText, font * 0.95,
                FormationLinkOk ? Color : WarnColor, "center");
    }

    private void VerticalCue(ICollection<HudUnit> output, double fontSmall)
    {
        if (Vertical is not { } v) return;
        string text;
        if (v.Priority)
            text = (v.ErrorM > 0 ? "\u2191 " : "\u2193 ")
                + Units.VerticalSpeedText(Math.Abs(v.RateMs), LengthUnit);
        else if (v.AtTarget)
            text = L10n.Get(LangScope.Alerts, "guide.altMatch");
        else
            text = (v.ErrorM > 0 ? "\u2191 " : "\u2193 ")
                + Units.AltitudeGapText(Math.Abs(v.ErrorM), LengthUnit) + "   "
                + Units.VerticalSpeedText(Math.Abs(v.RateMs), LengthUnit);
        if (v.Stale) text += "   " + L10n.Get(LangScope.Alerts, "guide.vertStale");
        var vertColor = v.Priority ? WarnColor
            : v.AtTarget ? Fade(Color, 0.7) : FriendlyColor;
        if (v.Stale) vertColor = Fade(vertColor, 0.55);
        Text(output, "vertical", 0, v.Priority ? 9.2 : 13.0, text,
            v.Priority ? fontSmall * 1.9 : fontSmall * 1.1, vertColor, "center");
        if (v.Priority && v.FarRangeM is double far)
        {
            const double farGap = 0.55;
            Text(output, "farRange", -farGap, 11.5, Units.DistanceShort(far, LengthUnit),
                fontSmall * 1.15, Fade(WarnColor, 0.85), "right");
            Text(output, "farTarget", farGap, 11.5,
                "\u2192 " + Units.DistancePlain(v.FarTargetM ?? far, LengthUnit),
                fontSmall * 1.15, Fade(WarnColor, 0.6), "left");
        }
    }

    private void SpeedBars(ICollection<HudUnit> output, double yTop, double currentKmh,
                           double targetKmh, double deltaKmh, bool showAccel, double fontSmall)
    {
        var px = _px;
        var col = Color;
        if (currentKmh > 1)
        {
            const double half = 2.2;
            var frac = FormationBarScale.SpeedFrac(currentKmh, targetKmh);
            output.Add(Line("bars.speed.axis", -half, yTop, half * 2, 0, 1.4, Fade(col, 0.55)));
            foreach (var endX in new[] { -half, half })
                output.Add(Line("bars.speed.end." + endX.ToString("0.##", CultureInfo.InvariantCulture),
                    endX, yTop - 0.20, 0, 0.40, 1.4, Fade(col, 0.75)));
            output.Add(Polyline("bars.speed.target", 0, yTop, new[]
            {
                "-0.34,-0.74", "0.34,-0.74", "0,-0.16", "-0.34,-0.74",
            }, 1.8, WarnColor));
            output.Add(Line("bars.speed.now", frac * half, yTop - 0.30, 0, 0.60, 0.44 * px, col));
            const double gapV = 0.55;
            Text(output, "bars.speed.current", -gapV, yTop + 0.9,
                Units.SpeedText(currentKmh, SpeedUnit), fontSmall * 1.25, Fade(col, 0.90), "right");
            Text(output, "bars.speed.targetText", gapV, yTop + 0.9,
                "\u2192 " + Units.SpeedText(targetKmh, SpeedUnit) + " " + Units.SpeedLabel(SpeedUnit),
                fontSmall * 1.25, Fade(col, 0.60), "left");
        }
        if (showAccel)
        {
            var frac = FormationBarScale.AccelFrac(deltaKmh);
            var ay = yTop + 2.0;
            const double half = 1.9;
            output.Add(Line("bars.accel.axis", -half, ay, half * 2, 0, 1.4, Fade(col, 0.55)));
            foreach (var endX in new[] { -half, half })
                output.Add(Line("bars.accel.end." + endX.ToString("0.##", CultureInfo.InvariantCulture),
                    endX, ay - 0.18, 0, 0.36, 1.4, Fade(col, 0.75)));
            output.Add(Line("bars.accel.mid", 0, ay - 0.22, 0, 0.44, 2.0, Fade(col, 0.70)));
            var tx = frac * half;
            output.Add(Polyline("bars.accel.pointer", 0, ay, new[]
            {
                $"{Fmt(tx - 0.34)},-0.74", $"{Fmt(tx + 0.34)},-0.74",
                $"{Fmt(tx)},-0.10", $"{Fmt(tx - 0.34)},-0.74",
            }, 1.8, WarnColor));
        }
    }

    private void TurnAssistBand(ICollection<HudUnit> output, double y, double fontSmall, TurnAssistCue cue)
    {
        const double half = 9.0;
        const double perDeg = half / 60.0;
        var dim = Fade(Color, 0.55);
        var amber = WarnColor;
        var green = Color;
        output.Add(Line("turn.axis", -half, y, half * 2, 0, 1.6, dim));
        for (var d = -60; d <= 60; d += 15)
        {
            var major = d % 30 == 0;
            var h = major ? 0.62 : 0.4;
            var x = d * perDeg;
            output.Add(Line("turn.tick." + d, x, y - h, 0, h * 2, 1.2, Fade(Color, major ? 0.75 : 0.45)));
        }
        var xNow = Math.Clamp(cue.BankNowDeg, -60, 60) * perDeg;
        var xTgt = Math.Clamp(cue.TargetBankDeg, -60, 60) * perDeg;
        output.Add(Polyline("turn.target", 0, y, new[]
        {
            $"{Fmt(xTgt)},0.9", $"{Fmt(xTgt - 0.55)},-0.45",
            $"{Fmt(xTgt + 0.55)},-0.45", $"{Fmt(xTgt)},0.9",
        }, 3.2, amber));
        output.Add(Line("turn.now", xNow, y - 1.05, 0, 2.10, 3.6, green));
        Text(output, "turn.targetG", -half, y - 1.35,
            cue.TargetG.ToString("F1", CultureInfo.InvariantCulture) + "G", fontSmall, amber, "left");
        Text(output, "turn.nowToTarget", half, y - 1.35,
            Math.Abs(cue.BankNowDeg).ToString("0", CultureInfo.InvariantCulture) + "\u00b0 \u2192 "
            + Math.Abs(cue.TargetBankDeg).ToString("0", CultureInfo.InvariantCulture) + "\u00b0",
            fontSmall, Fade(Color, 0.85), "right");
        var key = cue.Arming ? "guide.turnArming"
            : cue.Action == TurnAssistAction.Hold ? "guide.turnHold"
            : cue.Action == TurnAssistAction.BankMore ? "guide.turnMore" : "guide.turnLess";
        var cueColor = !cue.Arming && cue.Action == TurnAssistAction.Hold ? green : amber;
        Text(output, "turn.command", 0, y + 1.55, L10n.Get(LangScope.Alerts, key),
            fontSmall * 1.05, cueColor, "center");
    }

    private void Text(ICollection<HudUnit> output, string id, double x, double y, string text,
                      double fontPx, HudColor color, string align)
    {
        output.Add(new HudUnit
        {
            Id = "formation.guide." + id,
            Source = Id,
            Role = HudUnitRole.Guidance,
            Primitive = HudUnitPrimitive.Text,
            Text = text,
            Placement = Place(x, y),
            Color = color,
            Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["align"] = HudValue.FromText(align),
                ["fontScale"] = HudValue.FromNumber(fontPx / Math.Max(0.001, 0.72 * _px)),
            },
        });
    }

    private HudUnit Line(string id, double x, double y, double dx, double dy, double width, HudColor color) => new()
    {
        Id = "formation.guide." + id,
        Source = Id,
        Role = HudUnitRole.Guidance,
        Primitive = HudUnitPrimitive.Line,
        Placement = Place(x, y),
        Color = color,
        Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
        {
            ["dxDeg"] = HudValue.FromNumber(dx),
            ["dyDeg"] = HudValue.FromNumber(dy),
            ["lineWidth"] = HudValue.FromNumber(width),
        },
    };

    private HudUnit Polyline(string id, double x, double y, string[] points, double width, HudColor color) => new()
    {
        Id = "formation.guide." + id,
        Source = Id,
        Role = HudUnitRole.Guidance,
        Primitive = HudUnitPrimitive.Polyline,
        Placement = Place(x, y),
        Color = color,
        Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
        {
            ["points"] = HudValue.FromText(string.Join(";", points)),
            ["lineWidth"] = HudValue.FromNumber(width),
        },
    };

    private HudUnitPlacement Place(double x, double y, double widthDeg = 0) => new()
    {
        Anchor = HudAnchor.Center,
        OffsetXDeg = CenterOffsetXDeg + x,
        OffsetYDeg = CenterOffsetYDeg + y,
        WidthDeg = widthDeg,
        HeightDeg = widthDeg,
    };

    private static string Fmt(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private static HudColor Fade(HudColor color, double alpha) =>
        new(color.R, color.G, color.B,
            (byte)Math.Clamp((int)(color.A * Math.Clamp(alpha, 0, 1)), 0, 255));
}
