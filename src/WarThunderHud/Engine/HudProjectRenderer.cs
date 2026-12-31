// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;
using WtHud.Telemetry;
using WtHud.Bus;

namespace WtHud;

/// <summary>
/// Renders a three-part 1.0 project (layout/modules/color) through the engine presentation layer.
/// Feature modules use the engine feature classes (heading/attitude/bank/fpm) and unit modules
/// use HudUnit primitives. Placement anchors/offsets live in the layout; missing modules are
/// skipped with a warning by the loader before this point.
/// </summary>
internal static class HudProjectRenderer
{
    public static List<HudPrim> Render(HudProject project, HudOptions opt, TelemetrySnapshot snap,
        AttitudeSolution att, HudCalibration cal, HudConfig cfg, HudEvalContext? eval,
        int w, int h, string? profileId = null)
    {
        long profStart = HudBuildProfile.Enabled ? HudBuildProfile.Now() : 0;
        void Mark(string name)
        {
            if (!HudBuildProfile.Enabled) return;
            HudBuildProfile.AddStage(name, HudBuildProfile.MsSince(profStart));
            profStart = HudBuildProfile.Now();
        }
        // FFR-31MR/D 的俯仰梯/地平线用表达式 pitch / bank。8111 对部分现代战机不提供原生姿态
        // （snapshot.PitchDeg/BankDeg = null），HUD 的融合层却已经给出 Estimated 的 att。若表达式
        // 直接读 snapshot，pitch/bank 为 Missing → 0，俯仰梯就“冻住”。这里把融合后的姿态注入
        // 表达式变量（变量优先于 snapshot 字段），让 pitch/bank 始终跟随实际显示的 att。
        eval = WithFlightVariables(eval, snap, att, opt, cal, cfg);
        Mark("WithFlightVariables");
        // Merge attitude + control-bus variables into the dictionary WithFlightVariables just
        // created for us. Previously the same variable map was copied three times per build
        // (attitude → flight → controls); now it is copied once and then filled in place.
        if (eval?.Variables is Dictionary<string, HudValue> mergedVars)
        {
            mergedVars["pitch"] = HudValue.FromNumber(att.PitchDeg);
            mergedVars["pitchDeg"] = HudValue.FromNumber(att.PitchDeg);
            mergedVars["bank"] = HudValue.FromNumber(att.BankDeg);
            mergedVars["bankDeg"] = HudValue.FromNumber(att.BankDeg);
        }
        else
        {
            eval = WithAttitudeVariables(eval, snap, att);
        }
        // Control bus: layout bus definitions (scope/parents) + all control values as expression
        // variables; layout bus bindings gate modules/units below.
        Mark("vars-attitude");
        var controlBus = HudControlBus.LoadOrCreate(WtHud.AppPaths.DataDirectory);
        Mark("bus-load");
        HudControlBus.ApplyLayoutBus(controlBus, project.Layout.Bus);
        Mark("bus-apply");
        if (eval?.Variables is Dictionary<string, HudValue> controlVars)
            HudControlBus.AddVariables(controlBus, controlVars);
        else
            eval = WithControlVariables(eval, controlBus);
        Mark("bus-addvars");
        var busBindings = project.Layout.Bus?.Bindings ?? new List<HudLayoutBusBinding>();
        var busGate = BuildBusGate(controlBus, busBindings);
        Mark("bus-gate");
        var theme = project.ResolveTheme(profileId);
        var hudColor = HudStyleResolver.ResolveColor("hud", theme);
        var warnColor = HudStyleResolver.ResolveColor("warn", theme);
        var dangerColor = HudStyleResolver.ResolveColor("danger", theme);
        // Optional per-theme POI token. FFR-31MR/D aliases it to "accent" (cyan); layout1/2 themes
        // do not define "poi" and keep the previous warning/amber color.
        var poiColor = theme.Colors.ContainsKey("poi") ? HudStyleResolver.ResolveColor("poi", theme) : warnColor;
        opt.PoiColor = poiColor;
        Mark("theme");
        var px = cal.EffectivePxPerDeg(h);
        // 1.0 projects are designed against a 1280x720 reference. Scale all pixel-valued
        // content (unit fonts, tape spacing, line widths) with the screen height so custom
        // units follow the feature modules instead of staying at 720p pixel sizes.
        // Reference is the 1280x720 design canvas; derive it from the FOV directly because
        // live overlay calibration carries PxReferenceHeight = screen height.
        var referencePx = Math.Max(1e-6, 720.0 / Math.Max(5.0, cal.VerticalFovDeg));
        var resolutionScale = px / referencePx;
        var lineScale = Math.Max(1.0, 0.05 * px);
        var uiScale = project.Layout.UiScale > 0 ? project.Layout.UiScale : 1.0;
        var aimRaw = Math.Clamp(opt.ZoomBlend, 0.0, 1.0);
        var aimBlend = aimRaw * aimRaw * (3.0 - 2.0 * aimRaw);
        var fontSize = (theme.FontSize > 0 ? theme.FontSize : 16) * resolutionScale;
        var context = new HudPresentationContext
        {
            WidthPx = w,
            HeightPx = h,
            PxPerDeg = px,
            ReferencePxPerDeg = referencePx,
            Color = hudColor,
            LineWidth = lineScale,
            FontSize = fontSize,
            FontFamily = theme.FontFamily,
            Theme = theme,
              Eval = eval,
              TextOverrides = project.Modules.Texts,
              AnimationTimeSeconds = double.TryParse(Environment.GetEnvironmentVariable("WT_PREVIEW_ANIM_TIME"),
                  System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var previewAnimTime)
                  ? previewAnimTime : null,
              PreviewAnimationState = Environment.GetEnvironmentVariable("WT_PREVIEW_ANIM_STATE"),
              AnimationScopeKey = WtHud.AppPaths.DataDirectory,
          };

        Mark("context");
        var units = new List<HudUnit>();
        HudPlacementDef? splashPlacement = null;
        HudModuleDefinition? splashModule = null;
        var ordered = project.Layout.Placements
            .Select((placement, index) => (placement, index))
            .Where(x => x.placement.Enabled)
            .OrderBy(x => x.placement.Order)
            .ThenBy(x => x.index)
            .ToList();
        // Classic layout1 features: grouped engine builders (tapes/alerts/nav) draw once per frame.
        var renderedEngineGroups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var formationOnly = opt.FormationAssist && opt.FormationOnly;
        var formationKeep = project.Layout.Formation?.Only?.Keep;
        foreach (var (placement, _) in ordered)
        {
            if (string.IsNullOrWhiteSpace(placement.Module)) continue;
            if (!project.Modules.Modules.TryGetValue(placement.Module, out var module)) continue;
            if (!ModuleVisible(module, eval)) continue;
            if (busGate.IsHidden(placement.Module, null)) continue;
            if (placement.Aim?.Visible == false && aimBlend > 0.5) continue;
            var origin = OriginDeg(placement, w, h, px, aimBlend);
            if (formationOnly && !FormationKeepModule(module, formationKeep))
                continue;
            if (IsSplashFeature(module))
            {
                splashPlacement = placement;
                splashModule = module;
                continue;
            }
            if (module.Kind == HudModuleKinds.Feature)
            {
                int firstFeatureUnit = units.Count;
                BuildFeature(module, placement, origin, opt, snap, att, cal, cfg, eval, px, fontSize,
                    hudColor, warnColor, units, renderedEngineGroups, (placement.Aim?.Offset?.Y ?? 0) * aimBlend);
                // v1.0.3: module-level animation is the default clip for feature units too (feature
                // builders bypass ApplyPlacement). Units with their own animation source keep it.
                if (module.Animation is { } featureAnimation)
                    for (var i = firstFeatureUnit; i < units.Count; i++)
                        if (!HudAnimate.HasAnimationSource(units[i]))
                        {
                            units[i].Animation = featureAnimation;
                            units[i].AnimationKey = "module:" + PlacementKey(placement);
                        }
            }
            else
            {
                // yoff (LayoutOffsetYDeg) is a global vertical shift: features already subtract it
                // inside BuildFeature, custom units/FFR get the same shift on their origin here.
                var unitOrigin = (X: origin.X, Y: origin.Y - cal.LayoutOffsetYDeg);
                foreach (var record in module.Units)
                {
                    if (busGate.IsHidden(placement.Module, record.Id)) continue;
                    var unit = record.ToUnit();
                    ApplyUnitDisplayAdaptation(unit, opt);
                    units.Add(ApplyPlacement(unit, placement, unitOrigin, module, resolutionScale, lineScale, aimBlend));
                }
            }
        }

        Mark("unitsBuild");
        var prims = new List<HudPrim>();
        new HudPresentationLayer().Present(units, context, prims);
        Mark("present");
        if (splashPlacement is not null && splashModule is not null
            && !string.IsNullOrWhiteSpace(opt.SplashMain) && opt.SplashAlpha > 0.02)
        {
            var oRaw = OriginDeg(splashPlacement, w, h, px, aimBlend);
            var o = (X: oRaw.X, Y: oRaw.Y - cal.LayoutOffsetYDeg);
            var splashFontScale = splashModule.Parameters.TryGetValue("fontScale", out var sfs) ? sfs : 1.0;
            AddSplashPrims(prims, opt, w * 0.5 + o.X * px, h * 0.5 + o.Y * px,
                0.72 * px * splashFontScale, lineScale, hudColor, theme.FontFamily);
        }
        if (opt.ShowSourceLabel)
        {
            var sourceText = att.Source switch
            {
                AttitudeSource.Game => "AHRS GAME",
                AttitudeSource.Estimated => "AHRS EST",
                _ => "AHRS N/A",
            };
            var sourceColor = att.Source == AttitudeSource.Estimated
                ? warnColor
                : new HudColor(hudColor.R, hudColor.G, hudColor.B, (byte)(hudColor.A * 0.55));
            var sourceLabel = project.Layout.SourceLabel;
            var sourceX = sourceLabel?.OffsetX ?? 9.0;
            var sourceY = sourceLabel?.OffsetY ?? 7.8;
            prims.Add(new HudPrim
            {
                ModuleId = "sourceLabel",
                Kind = HudPrimKind.Text,
                Text = sourceText,
                Align = HudAlign.Left,
                FontSize = 0.72 * px,
                FontFamily = theme.FontFamily,
                Color = sourceColor,
                Points = { (w * 0.5 + sourceX * px, h * 0.5 - cal.LayoutOffsetYDeg * px + sourceY * px) },
            });
        }
        if (Math.Abs(uiScale - 1.0) > 1e-9)
        {
            // Uniform global HUD scale around the screen centre: keeps the target composition
            // (including mixed edge-anchored modules) intact while making the HUD usable at 4K.
            foreach (var prim in prims)
            {
                for (var i = 0; i < prim.Points.Count; i++)
                    prim.Points[i] = (w * 0.5 + (prim.Points[i].X - w * 0.5) * uiScale,
                                      h * 0.5 + (prim.Points[i].Y - h * 0.5) * uiScale);
                prim.FontSize *= uiScale;
                prim.Width *= uiScale;
                prim.Radius *= uiScale;
            }
        }
        Mark("post");
        return prims;
    }

    /// <summary>
    /// 为项目表达式注入统一姿态变量（pitch/pitchDeg/bank/bankDeg），优先于 snapshot 的原生姿态
    /// （后者在无原生姿态机型上为 null）。不修改调用方的 eval 字典，返回新上下文。
    /// </summary>
    internal static HudEvalContext WithAttitudeVariables(HudEvalContext? eval, TelemetrySnapshot snap, AttitudeSolution att)
    {
        var vars = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase);
        if (eval?.Variables is not null)
        {
            foreach (var pair in eval.Variables) vars[pair.Key] = pair.Value;
        }
        vars["pitch"] = HudValue.FromNumber(att.PitchDeg);
        vars["pitchDeg"] = HudValue.FromNumber(att.PitchDeg);
        vars["bank"] = HudValue.FromNumber(att.BankDeg);
        vars["bankDeg"] = HudValue.FromNumber(att.BankDeg);
        return new HudEvalContext
        {
            Snapshot = eval?.Snapshot ?? snap,
            Variables = vars,
        };
    }

    /// <summary>Shared flight/display variables: roll-coupled bank, FPM calibration, ladder offset,
    /// display units and radar-altitude selection. Engine features and custom units (FFR/target)
    /// consume the same variables so one MFD setting behaves the same in all layouts.</summary>
    internal static HudEvalContext WithFlightVariables(HudEvalContext? eval, TelemetrySnapshot snap, AttitudeSolution att,
        HudOptions opt, HudCalibration cal, HudConfig cfg)
    {
        var vars = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase);
        if (eval?.Variables is not null)
            foreach (var pair in eval.Variables) vars[pair.Key] = pair.Value;
        var knots = opt.SpeedUnit == SpeedUnit.Knots;
        var imperial = opt.LengthUnit == LengthUnit.Imperial;
        const double kmhPerKnot = 1.852;
        const double feetPerMeter = 3.280839895;
        var speedFactor = knots ? kmhPerKnot : 1.0;
        var lenFactor = imperial ? feetPerMeter : 1.0;
        vars["roll_coupling"] = HudValue.FromNumber(cal.RollCoupling);
        vars["bank_coupled"] = HudValue.FromNumber(att.BankDeg * cal.RollCoupling);
        vars["fpm_trim"] = HudValue.FromNumber(opt.FpmTrimDeg);
        vars["fpm_aos_sign"] = HudValue.FromNumber(cfg.FpmAosSign == 0 ? -1 : cfg.FpmAosSign);
        vars["ladder_offset_ydg"] = HudValue.FromNumber(Math.Clamp(cfg.LadderOffsetYDeg, -8.0, 8.0));
        vars["speed_value"] = HudValue.FromNumber(snap.IasKmh / speedFactor);
        vars["tas_value"] = HudValue.FromNumber(snap.TasKmh / speedFactor);
        vars["speed_unit_label"] = HudValue.FromText(knots ? "KT" : "KM/H");
        vars["alt_value"] = HudValue.FromNumber(snap.AltM * lenFactor);
        vars["alt_unit_label"] = HudValue.FromText(imperial ? "FT" : "M");
        var radioAltM = Program.EffectiveRadioAltM(snap, cfg);
        vars["radio_alt_value"] = radioAltM is double ra ? HudValue.FromNumber(ra * lenFactor) : HudValue.Missing;
        var altTapeM = cfg.TapeRadarAltitude && radioAltM is double ralt ? ralt : snap.AltM;
        vars["alt_tape_value"] = HudValue.FromNumber(altTapeM * lenFactor);
        vars["layout_offset_ydg"] = HudValue.FromNumber(cal.LayoutOffsetYDeg);
        // Formation state (layout-independent data; each layout's own units/style render the cues).
        var guide = opt.Guide;
        var targetBank = opt.TurnAssist?.TargetBankDeg ?? opt.LeadTargetBankDeg;
        double? targetKmh = opt.LeadSpeedBar?.TargetKmh
                            ?? (guide is { CurrentKmh: > 1 } g ? g.CurrentKmh + g.DeltaKmh : null);
        vars["formation_active"] = HudValue.FromBool(opt.FormationAssist);
        vars["formation_only"] = HudValue.FromBool(opt.FormationAssist && opt.FormationOnly);
        vars["formation_has_guide"] = HudValue.FromBool(guide is not null);
        vars["formation_target_heading_ok"] = HudValue.FromBool(opt.TargetHeadingDeg.HasValue);
        vars["formation_target_heading"] = opt.TargetHeadingDeg is double th ? HudValue.FromNumber(th) : HudValue.Missing;
        vars["formation_target_bank_ok"] = HudValue.FromBool(targetBank.HasValue);
        vars["formation_target_bank_deg"] = targetBank is double tb ? HudValue.FromNumber(tb) : HudValue.Missing;
        vars["formation_target_speed_ok"] = HudValue.FromBool(targetKmh.HasValue);
        vars["formation_speed_target"] = targetKmh is double tk ? HudValue.FromNumber(tk / speedFactor) : HudValue.Missing;
        vars["formation_speed_current"] = guide is { CurrentKmh: > 1 } gc ? HudValue.FromNumber(gc.CurrentKmh / speedFactor) : HudValue.Missing;
        vars["formation_lead_status"] = HudValue.FromText(opt.LeadStatusMain ?? "");
        vars["formation_wing_status"] = HudValue.FromText(string.Join("  ", opt.LeadWingRows.Take(3).Select(r => r.Label + " " + r.State)));
        // Nearest airfield direction/distance for the FFR 3D plane-arrow indicators.
        string IntDist(double metres)
        {
            if (opt.LengthUnit == LengthUnit.Imperial)
                return Math.Round(metres / Units.MetresPerNm).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "NM";
            return metres < 1000.0
                ? Math.Round(metres).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "m"
                : Math.Round(metres / 1000.0).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "km";
        }
        var friendlyAirfieldOk = opt.AirfieldFriendlyDistM.HasValue && opt.AirfieldFriendlyRelDeg.HasValue;
        vars["airfield_friendly_ok"] = HudValue.FromBool(friendlyAirfieldOk);
        vars["airfield_friendly_dir"] = friendlyAirfieldOk ? HudValue.FromNumber(90.0 - opt.AirfieldFriendlyRelDeg!.Value) : HudValue.Missing;
        vars["airfield_friendly_dist_text"] = HudValue.FromText(friendlyAirfieldOk ? IntDist(opt.AirfieldFriendlyDistM!.Value) : "");
        var enemyAirfieldOk = opt.AirfieldEnemyDistM.HasValue && opt.AirfieldEnemyRelDeg.HasValue;
        vars["airfield_enemy_ok"] = HudValue.FromBool(enemyAirfieldOk);
        vars["airfield_enemy_dir"] = enemyAirfieldOk ? HudValue.FromNumber(90.0 - opt.AirfieldEnemyRelDeg!.Value) : HudValue.Missing;
        vars["airfield_enemy_dist_text"] = HudValue.FromText(enemyAirfieldOk ? IntDist(opt.AirfieldEnemyDistM!.Value) : "");
        vars["airfield_enemy_alert"] = HudValue.FromBool(opt.EnemyAirfieldAlert);
        var edgeOk = opt.EdgeWarning && opt.EdgeRelativeDeg.HasValue;
        vars["edge_ok"] = HudValue.FromBool(edgeOk);
        vars["edge_dir"] = edgeOk ? HudValue.FromNumber(90.0 - opt.EdgeRelativeDeg!.Value) : HudValue.Missing;
        // Aim/zoom blend (0 = normal HUD, 1 = full aim layout): used by layout units that shift in aim mode.
        var aimRaw = Math.Clamp(opt.ZoomBlend, 0.0, 1.0);
        vars["aim_blend"] = HudValue.FromNumber(aimRaw * aimRaw * (3.0 - 2.0 * aimRaw));
        // v1.0.3 display model: boolean companion of aim_blend for readable display conditions
        // (aim_active / !aim_active); same threshold as the aim_blend > 0.5 template.
        vars["aim_active"] = HudValue.FromBool(aimRaw * aimRaw * (3.0 - 2.0 * aimRaw) > 0.5);
        // Editor preview overrides (timeline 预览变量): applied last so they win over derived values.
        HudPreviewVariables.Apply(vars);
        return new HudEvalContext { Snapshot = eval?.Snapshot ?? snap, Variables = vars };
    }

    /// <summary>"只显示编队" keeps formation guidance and alert/status rows, hides instruments.</summary>
    private static bool FormationKeepModule(HudModuleDefinition module, List<string>? keep)
    {
        var f = module.Feature ?? "";
        if (f.Equals("formation", StringComparison.OrdinalIgnoreCase)) return true;
        if (keep is { Count: > 0 })
            return keep.Any(k => string.Equals(k, module.Id, StringComparison.OrdinalIgnoreCase)
                                 || string.Equals(k, f, StringComparison.OrdinalIgnoreCase));
        if (f.Equals("speedAlerts", StringComparison.OrdinalIgnoreCase) ||
            f.Equals("bottomAlerts", StringComparison.OrdinalIgnoreCase)) return true;
        return module.Id is "target.alerts" or "target.notice" or "target.edge";
    }

    /// <summary>Unit-aware geometry for custom ring/tape units whose tick ranges are fixed in their
    /// module data (FFR speed/alt rings, target IAS dial). Value/text expressions use runtime
    /// speed_value / alt_value; this adjusts range/tick density so metric and knots/feet rings look
    /// identical in physical scale.</summary>
    private static void ApplyUnitDisplayAdaptation(HudUnit unit, HudOptions opt)
    {
        var knots = opt.SpeedUnit == SpeedUnit.Knots;
        var imperial = opt.LengthUnit == LengthUnit.Imperial;
        if (knots && unit.Primitive == HudUnitPrimitive.RingTape && unit.Source == "sci.speed")
        {
            unit.Data["anglePerUnitDeg"] = HudValue.FromNumber(-2.25 * 1.852);
            unit.Data["tickStep"] = HudValue.FromNumber(1);
            unit.Data["labelStep"] = HudValue.FromNumber(10);
            unit.Data["majorTickStep"] = HudValue.FromNumber(10);
            unit.Data["max"] = HudValue.FromNumber(3000 / 1.852);
        }
        else if (imperial && unit.Primitive == HudUnitPrimitive.RingTape && unit.Source == "sci.alt")
        {
            unit.Data["anglePerUnitDeg"] = HudValue.FromNumber(0.45 * 0.3048);
            unit.Data["tickStep"] = HudValue.FromNumber(25);
            unit.Data["labelStep"] = HudValue.FromNumber(250);
            unit.Data["majorTickStep"] = HudValue.FromNumber(250);
            unit.Data["max"] = HudValue.FromNumber(30000 * 3.280839895);
        }
        else if (knots && unit.Id == "target.gauges.ias.dial")
        {
            unit.Data["max"] = HudValue.FromNumber(1600 / 1.852);
        }
    }

    /// <summary>Merge control-bus variables (already effective for toggles) over the eval context.</summary>
    internal static HudEvalContext WithControlVariables(HudEvalContext? eval, HudBusFile bus)
    {
        var vars = HudControlBus.AsVariables(bus, eval?.Variables);
        return new HudEvalContext
        {
            Snapshot = eval?.Snapshot ?? new WtHud.Telemetry.TelemetrySnapshot { Valid = false },
            Variables = vars,
        };
    }

    /// <summary>Layout bus binding check: target layout / module:&lt;id&gt; / unit:&lt;prefix&gt;.</summary>
    internal static bool BusHidden(HudBusFile bus, IReadOnlyList<HudLayoutBusBinding>? bindings,
        string? moduleId, string? unitId)
    {
        return BuildBusGate(bus, bindings).IsHidden(moduleId, unitId);
    }

    /// <summary>
    /// Resolve all "visible" bus bindings once per build instead of walking the binding list (and
    /// allocating an EffectiveBool HashSet) for every placement and every unit record. Costs are
    /// paid once per render even for layouts with dozens of bindings and units.
    /// </summary>
    private sealed class BusGate
    {
        public bool HideAll;
        public readonly HashSet<string> HiddenModules = new(StringComparer.Ordinal);
        public readonly List<string> HiddenUnitPrefixes = new();

        public bool IsHidden(string? moduleId, string? unitId)
        {
            if (HideAll) return true;
            if (moduleId is not null && HiddenModules.Contains(moduleId)) return true;
            if (unitId is not null)
                foreach (var prefix in HiddenUnitPrefixes)
                    if (unitId.StartsWith(prefix, StringComparison.Ordinal)) return true;
            return false;
        }
    }

    private static BusGate BuildBusGate(HudBusFile bus, IReadOnlyList<HudLayoutBusBinding>? bindings)
    {
        var gate = new BusGate();
        if (bindings is null || bindings.Count == 0) return gate;
        // OfficialControlLayout.Current stats the config file on every getter call; doing that
        // per binding was ~3.4ms on layout2 (46 bindings). Resolve roles from one snapshot.
        var official = WtHud.Bus.OfficialControlLayout.Current;
        foreach (var binding in bindings)
        {
            if (!binding.Enabled || !string.Equals(binding.Effect, "visible", StringComparison.OrdinalIgnoreCase)) continue;
            var controlId = !string.IsNullOrWhiteSpace(binding.Control)
                ? binding.Control
                : official.ControlForRole(binding.Role);
            if (string.IsNullOrWhiteSpace(controlId) || string.IsNullOrWhiteSpace(binding.Target)) continue;
            var target = binding.Target.Trim();
            if (target is "layout" or "*")
            {
                if (!HudControlBus.EffectiveBool(bus, controlId!)) gate.HideAll = true;
            }
            else if (target.StartsWith("module:", StringComparison.OrdinalIgnoreCase))
            {
                if (!HudControlBus.EffectiveBool(bus, controlId!)) gate.HiddenModules.Add(target["module:".Length..]);
            }
            else if (target.StartsWith("unit:", StringComparison.OrdinalIgnoreCase))
            {
                if (!HudControlBus.EffectiveBool(bus, controlId!)) gate.HiddenUnitPrefixes.Add(target["unit:".Length..]);
            }
        }
        return gate;
    }

    private static bool IsSplashFeature(HudModuleDefinition module) =>
        string.Equals(module.Feature, "splash", StringComparison.OrdinalIgnoreCase)
        || string.Equals(module.Feature, "target.splash", StringComparison.OrdinalIgnoreCase)
        || string.Equals(module.Id, "target.splash", StringComparison.OrdinalIgnoreCase);

    /// <summary>Old SPLASH look: solid green box + dark main text + green target name below.</summary>
    private static void AddSplashPrims(ICollection<HudPrim> prims, HudOptions opt, double cx, double cy,
        double font, double line, HudColor color, string family)
    {
        var alpha = Math.Clamp(opt.SplashAlpha, 0, 1);
        var big = font * 2.6;
        var y = cy;
        var main = opt.SplashMain;
        var cjkPair = main.Length == 2 && main[0] >= 0x2E80 && main[1] >= 0x2E80;
        var glyphW = big;
        var charGap = big * 0.28;
        var textW = cjkPair ? glyphW * 2 + charGap : TextWidthEm(main) * big;
        var w = Math.Max(big * 2.0, textW + big * 0.55);
        var h = big * 1.10;
        var left = cx - w / 2;
        var top = y - h / 2;
        var fill = FadeColor(color, alpha * 0.92);
        const int rows = 18;
        var rh = h / rows;
        for (var i = 0; i < rows; i++)
        {
            var ly = top + rh * (i + 0.5);
            prims.Add(new HudPrim
            {
                ModuleId = "target.splash",
                SlotId = "splash.fill",
                Kind = HudPrimKind.Line,
                Width = rh + 0.6,
                Color = fill,
                Points = { (left, ly), (left + w, ly) },
            });
        }
        var dark = new HudColor(2, 20, 10, 255);
        if (cjkPair)
        {
            var dx = (glyphW + charGap) / 2;
            prims.Add(new HudPrim
            {
                ModuleId = "target.splash", SlotId = "splash.main",
                Kind = HudPrimKind.Text, Text = main[0].ToString(), Align = HudAlign.Center,
                FontSize = big, FontFamily = family, Color = FadeColor(dark, alpha),
                Points = { (cx - dx, y) },
            });
            prims.Add(new HudPrim
            {
                ModuleId = "target.splash", SlotId = "splash.main",
                Kind = HudPrimKind.Text, Text = main[1].ToString(), Align = HudAlign.Center,
                FontSize = big, FontFamily = family, Color = FadeColor(dark, alpha),
                Points = { (cx + dx, y) },
            });
        }
        else
        {
            prims.Add(new HudPrim
            {
                ModuleId = "target.splash", SlotId = "splash.main",
                Kind = HudPrimKind.Text, Text = main, Align = HudAlign.Center,
                FontSize = big, FontFamily = family, Color = FadeColor(dark, alpha),
                Points = { (cx, y) },
            });
        }
        if (!string.IsNullOrWhiteSpace(opt.SplashSub))
        {
            prims.Add(new HudPrim
            {
                ModuleId = "target.splash", SlotId = "splash.sub",
                Kind = HudPrimKind.Text, Text = opt.SplashSub, Align = HudAlign.Center,
                FontSize = font * 1.15, FontFamily = family,
                Color = FadeColor(color, alpha * 0.95),
                Points = { (cx, y + h / 2 + font * 1.35) },
            });
        }
    }

    private static HudColor FadeColor(HudColor c, double alpha) =>
        new(c.R, c.G, c.B, (byte)Math.Clamp(c.A * alpha, 0, 255));

    private static double TextWidthEm(string text)
    {
        double w = 0;
        foreach (var ch in text) w += ch < 0x80 ? 0.62 : 1.0;
        return w;
    }

    private static string PlacementKey(HudPlacementDef placement) =>
        string.IsNullOrWhiteSpace(placement.Id) ? placement.Module : placement.Id;

    private static bool ModuleVisible(HudModuleDefinition module, HudEvalContext? eval)
    {
        if (module.Visibility is null) return true;
        if (string.IsNullOrWhiteSpace(module.Visibility.Expression)) return module.Visibility.Default;
        if (eval is null) return module.Visibility.Default;
        return HudVisibilityResolver.Resolve(module.Visibility, eval);
    }

    private static (double X, double Y) OriginDeg(HudPlacementDef placement, int w, int h, double px,
        double aimBlend = 0.0)
    {
        var aim = placement.Aim;
        var offsetX = placement.Offset.X + (aim?.Offset?.X ?? 0) * aimBlend;
        var offsetY = placement.Offset.Y + (aim?.Offset?.Y ?? 0) * aimBlend;
        var wp = placement.WidthDeg * px;
        var hp = placement.HeightDeg * px;
        var ax = placement.Anchor switch
        {
            HudAnchor.TopLeft or HudAnchor.MiddleLeft or HudAnchor.BottomLeft => wp * 0.5,
            HudAnchor.TopRight or HudAnchor.MiddleRight or HudAnchor.BottomRight => w - wp * 0.5,
            _ => w * 0.5,
        };
        var ay = placement.Anchor switch
        {
            HudAnchor.TopLeft or HudAnchor.TopCenter or HudAnchor.TopRight => hp * 0.5,
            HudAnchor.BottomLeft or HudAnchor.BottomCenter or HudAnchor.BottomRight => h - hp * 0.5,
            _ => h * 0.5,
        };
        return ((ax + offsetX * px - w * 0.5) / px,
                (ay + offsetY * px - h * 0.5) / px);
    }

    private static HudUnit ApplyPlacement(HudUnit unit, HudPlacementDef placement,
        (double X, double Y) origin, HudModuleDefinition module, double resolutionScale, double lineScale,
        double aimBlend = 0.0)
    {
        // The units handed to ApplyPlacement are freshly created by HudUnitRecord.ToUnit() or by
        // a feature Collect() call, so their Data dictionary and Children list are not shared.
        // Mutate them in place instead of cloning the dictionary/list for every unit on every
        // build (FFR/layout2 have dozens of units; child lists were allocated even when empty).
        var data = unit.Data;
        // Module-level style / animation are inherited when the unit has no own value.
        if (module.Style is { } style)
        {
            if (!data.ContainsKey("color") && !string.IsNullOrWhiteSpace(style.Color))
                data["color"] = HudValue.FromText(style.Color!);
            if (!data.ContainsKey("opacity") && style.Opacity is { } opacity)
                data["opacity"] = HudValue.FromNumber(opacity);
            if (!data.ContainsKey("fontWeight") && !string.IsNullOrWhiteSpace(style.FontWeight))
                data["fontWeight"] = HudValue.FromText(style.FontWeight!);
        }
        // v1.0.3: module animation is an inherited default clip for units without their own animation
        // source. The unified evaluator consumes the clip directly; there is no legacy data copy path.
        if (module.Animation is { } inheritedAnimation && !HudAnimate.HasAnimationSource(unit))
        {
            unit.Animation = inheritedAnimation;
            unit.AnimationKey = "module:" + PlacementKey(placement);
        }
        else if (HudAnimate.HasAnimationSource(unit))
        {
            // Element overrides / HUD units get their own playback state; units inheriting a module
            // default share one key so multi-unit trigger/state animations stay in sync.
            unit.AnimationKey = "unit:" + PlacementKey(placement) + "/" + unit.Id;
        }
        // Pixel-valued unit data must follow the screen resolution; degree-valued data is
        // already multiplied by PxPerDeg in the presentation layer.
        MultiplyData(data, "lineWidth", lineScale);
        MultiplyData(data, "pixelsPerUnit", resolutionScale);
        MultiplyData(data, "halfLengthPx", resolutionScale);
        MultiplyData(data, "trendPxPerUnit", resolutionScale);
        MultiplyData(data, "trendMaxPx", resolutionScale);
        var aimScale = placement.Aim?.Scale ?? 1.0;
        var placementScale = Math.Max(0.05, placement.Scale * (1.0 + (aimScale - 1.0) * aimBlend));
        foreach (var child in unit.Children)
            ApplyPlacement(child, placement, origin, module, resolutionScale, lineScale, aimBlend);
        var baseP = unit.Placement;
        unit.Placement = new HudUnitPlacement
        {
            Anchor = HudAnchor.Center,
            OffsetXDeg = origin.X + baseP.OffsetXDeg * placementScale,
            OffsetYDeg = origin.Y + baseP.OffsetYDeg * placementScale,
            Scale = baseP.Scale * placementScale,
            WidthDeg = baseP.WidthDeg * placementScale,
            HeightDeg = baseP.HeightDeg * placementScale,
            VisibleInAim = baseP.VisibleInAim,
            AimOffsetXDeg = baseP.AimOffsetXDeg,
            AimOffsetYDeg = baseP.AimOffsetYDeg,
            AimScale = baseP.AimScale,
        };
        return unit;
    }

    private static void MultiplyData(Dictionary<string, HudValue> data, string key, double factor)
    {
        if (Math.Abs(factor - 1.0) < 1e-9) return;
        if (data.TryGetValue(key, out var value))
            data[key] = HudValue.FromNumber(value.AsNumber() * factor);
    }

    private static void BuildFeature(HudModuleDefinition module, HudPlacementDef placement,
        (double X, double Y) origin, HudOptions opt, TelemetrySnapshot snap, AttitudeSolution att,
        HudCalibration cal, HudConfig cfg, HudEvalContext? eval, double px, double fontSize,
        HudColor hudColor, HudColor warnColor, List<HudUnit> units, HashSet<string> renderedEngineGroups, double aimOffsetY = 0)
    {
        bool On(string controlId, bool fallback = true) =>
            eval?.Variables is not null && eval.Variables.TryGetValue(controlId, out var cv)
                ? cv.AsBool() : fallback;
        var aimBlend = opt.ZoomBlend <= 0 ? 0 : opt.ZoomBlend >= 1 ? 1 : opt.ZoomBlend * opt.ZoomBlend * (3 - 2 * opt.ZoomBlend);
        var ladderOffset = Math.Clamp(cfg.LadderOffsetYDeg, -8.0, 8.0);
        double P(string key, double fallback) =>
            module.Parameters.TryGetValue(key, out var value) ? value : fallback;
        var feature = module.Feature;
        if (string.Equals(feature, "pitchLadder", StringComparison.OrdinalIgnoreCase) && !opt.ShowPitchLadder) return;
        if (string.Equals(feature, "fpm", StringComparison.OrdinalIgnoreCase) && !opt.ShowFpm) return;
        if (string.Equals(feature, "heading", StringComparison.OrdinalIgnoreCase))
        {
            new EngineHeadingFeature
            {
                HeadingDeg = snap.HeadingDeg,
                TargetHeadingDeg = opt.TargetHeadingDeg,
                CenterOffsetXDeg = origin.X,
                // Old classic aim layout: heading lifts 12.5° → 19.5° above the boresight.
                CenterOffsetYDeg = origin.Y - (P("offsetDeg", 12.5)
                    + (P("aimOffsetDeg", 19.5) - P("offsetDeg", 12.5)) * aimBlend) - cal.LayoutOffsetYDeg,
                HeadingScale = placement.Scale,
                HeadingHalfSpanDeg = P("spanDeg", 6.0),
                PixelsPer10Deg = P("pixelsPer10Deg", 2.4),
                LabelEveryDeg = P("labelEveryDeg", 30.0),
                TickEveryDeg = P("tickEveryDeg", 10.0),
                ShowValue = P("showValue", 1.0) > 0.5,
                ValueTens = P("valueTens", 0.0) > 0.5,
                ShowCurrentMark = P("showCurrentMark", 1.0) > 0.5,
                LabelFontScale = P("labelFontScale", 1.0),
                TickLenScale = P("tickLenScale", 1.0),
                PresentationFontSize = fontSize,
                Color = hudColor,
                WarnColor = warnColor,
            }.Collect(new HudFeatureContext
            {
                Snapshot = snap, Config = cfg, Eval = eval,
                WidthPx = 0, HeightPx = 0, PxPerDeg = px,
            }, units);
            return;
        }
        if (string.Equals(feature, "poiIndicator", StringComparison.OrdinalIgnoreCase))
        {
            // Layout1 POI direction bar: vertical line at the POI's relative azimuth; centre = nose on POI.
            new EnginePoiIndicatorFeature
            {
                RelativeBearingDeg = opt.PoiRelBearingDeg,
                CenterOffsetXDeg = origin.X,
                CenterOffsetYDeg = origin.Y - cal.LayoutOffsetYDeg,
                HalfHeightDeg = P("halfHeightDeg", 5.5),
                MaxOffsetDeg = P("maxOffsetDeg", 35.0),
                LineWidth = P("lineWidth", 1.3),
                Color = opt.PoiColor,
            }.Collect(new HudFeatureContext { Snapshot = snap, Config = cfg, Eval = eval, PxPerDeg = px }, units);
            return;
        }
        if (string.Equals(feature, "pitchLadder", StringComparison.OrdinalIgnoreCase))
        {
            var alpha = att.Source == AttitudeSource.Unavailable ? 0.0 : Math.Clamp(att.Confidence, 0, 1);
            // Classic converted layout1 has no noseOffsetDeg parameter → old ladder style
            // (separate horizon/noseRef modules). Target layout carries noseOffsetDeg → target ladder.
            var isTargetLadder = module.Parameters.ContainsKey("noseOffsetDeg");
            if (!isTargetLadder)
            {
                new EngineAttitudeFeature
                {
                    PitchDeg = att.PitchDeg, BankDeg = att.BankDeg, AttAlpha = alpha, RollCoupling = cal.RollCoupling,
                    CenterOffsetXDeg = origin.X, CenterOffsetYDeg = origin.Y - cal.LayoutOffsetYDeg + ladderOffset,
                    ShowLadder = true, ShowHorizon = false, ShowNoseRef = On("show_nose_ref", true), TargetStyle = false,
                    GeometryScale = placement.Scale, LadderStepDeg = 5.0,
                    PresentationFontSize = fontSize, Color = hudColor,
                    // Old classic aim layout drops ladder + horizon + nose-ref bars 5° together
                    // (aimDropDeg); the two nose-ref bars must not be left behind above the ladder.
                    LadderAimOffsetYDeg = P("aimDropDeg", 5.0) * aimBlend,
                }.Collect(new HudFeatureContext { Snapshot = snap, Config = cfg, Eval = eval, PxPerDeg = px },
                    units);
                return;
            }
            new EngineAttitudeFeature
            {
                PitchDeg = att.PitchDeg,
                BankDeg = att.BankDeg,
                AttAlpha = alpha,
                RollCoupling = cal.RollCoupling,
                CenterOffsetXDeg = origin.X,
                CenterOffsetYDeg = origin.Y,
                // Nose datum offset (deg from screen centre). Default keeps the old formula
                // origin.Y - LayoutOffset; the target layout stores 1.235 deg, which is the
                // reference nose-ref position with a stable pivot instead of the bbox shift.
                // BaseCenter is relative to the *normal* origin so the aim offset really moves
                // the ladder (nose absolute = noseOffset + aimOffsetY).
                BaseCenterYDeg = P("noseOffsetDeg", origin.Y - aimOffsetY) + aimOffsetY
                                 - cal.LayoutOffsetYDeg + ladderOffset - origin.Y,
                TargetStyle = true,
                GeometryScale = placement.Scale,
                BracketScale = P("bracketScale", 1.0),
                GapScale = P("gapScale", 1.0),
                LabelGapScale = P("labelGapScale", 1.0),
                HookScale = P("hookScale", 1.0),
                LabelFontScale = P("labelFontScale", 1.0),
                MaxRungDeg = P("maxRungDeg", 90.0),
                RungClipDeg = P("rungClipDeg", 7.0),
                TargetLineWidth = 3.6 * Math.Max(1.0, 0.05 * px),
                ShowHorizon = false,
                ShowNoseRef = true,
                NoseRefInnerDeg = P("noseRefInnerDeg", 7.4),
                NoseRefOuterDeg = P("noseRefOuterDeg", 8.8),
                ClipTopYDeg = P("clipTopDeg", double.NaN),
                ClipBottomYDeg = P("clipBottomDeg", double.NaN),
                LadderStepDeg = P("rungStepDeg", 5.0),
                PresentationFontSize = fontSize,
                Color = hudColor,
            }.Collect(new HudFeatureContext
            {
                Snapshot = snap, Config = cfg, Eval = eval,
                WidthPx = 0, HeightPx = 0, PxPerDeg = px,
            }, units);
            return;
        }
        if (string.Equals(feature, "noseRef", StringComparison.OrdinalIgnoreCase))
        {
            // Classic nose-ref bars are drawn together with the ladder (see pitchLadder branch);
            // a separate module would duplicate them. show_nose_ref gates them inside the ladder.
            return;
        }
        if (string.Equals(feature, "horizon", StringComparison.OrdinalIgnoreCase))
        {
            var alpha = att.Source == AttitudeSource.Unavailable ? 0.0 : Math.Clamp(att.Confidence, 0, 1);
            new EngineAttitudeFeature
            {
                PitchDeg = att.PitchDeg, BankDeg = att.BankDeg, AttAlpha = alpha, RollCoupling = cal.RollCoupling,
                CenterOffsetXDeg = origin.X, CenterOffsetYDeg = origin.Y - cal.LayoutOffsetYDeg,
                ShowLadder = false, ShowHorizon = true, ShowNoseRef = false, TargetStyle = false,
                GeometryScale = placement.Scale, LadderStepDeg = 5.0,
                PresentationFontSize = fontSize, Color = hudColor,
                LadderAimOffsetYDeg = P("aimDropDeg", 5.0) * aimBlend,
            }.Collect(new HudFeatureContext { Snapshot = snap, Config = cfg, Eval = eval, PxPerDeg = px }, units);
            return;
        }
        if (string.Equals(feature, "speedTape", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(feature, "altTape", StringComparison.OrdinalIgnoreCase))
        {
            if (!renderedEngineGroups.Add("legacy.tapes")) return;
            new EngineLegacyTapeFeature
            {
                ShowSpeed = On("show_speed", opt.ShowSpeedTape),
                ShowAltitude = On("show_alt", opt.ShowAltTape),
                UseTas = opt.FormationOnly, FormationOnly = opt.FormationOnly,
                Overspeed = On("show_alert_overspeed", true) && opt.OverspeedAlert,
                AmberAccelZero = opt.FormationOnly, AccelScale = opt.FormationOnly ? 2.4 : 1.0,
                TargetSpeedKmh = opt.FormationOnly && opt.Guide is { } guide ? guide.CurrentKmh + guide.DeltaKmh : opt.FormationTargetKmh,
                IasKmh = snap.IasKmh, TasKmh = snap.TasKmh, Mach = snap.Mach, AccelMs2 = opt.AccelMs2,
                AltitudeM = opt.AltTapeM, AltitudeIsRadar = opt.AltTapeIsRadar, VyMs = snap.VyMs,
                DisplaySpeedUnit = opt.SpeedUnit, DisplayLengthUnit = opt.LengthUnit,
                SpeedOffsetDeg = P("offsetDeg", 12.0), AltOffsetDeg = P("offsetDeg", 12.0),
                AimSpeedOffsetDeg = P("aimOffsetDeg", 19.0), AimAltOffsetDeg = P("aimOffsetDeg", 19.0),
                Blend = aimBlend,
                SpeedOffsetX = opt.Layout.SpeedOffsetX, SpeedOffsetY = opt.Layout.SpeedOffsetY,
                AltOffsetX = opt.Layout.AltOffsetX, AltOffsetY = opt.Layout.AltOffsetY,
                SpeedScale = opt.Layout.SpeedScale, AltScale = opt.Layout.AltScale,
                CenterOffsetXDeg = origin.X, CenterOffsetYDeg = origin.Y - cal.LayoutOffsetYDeg,
                Color = opt.Color, WarnColor = opt.WarnColor, DangerColor = opt.DangerColor,
            }.Collect(new HudFeatureContext { Snapshot = snap, Config = cfg, Eval = eval, PxPerDeg = px }, units);
            return;
        }
        if (string.Equals(feature, "dataBlock", StringComparison.OrdinalIgnoreCase))
        {
            new EngineDataBlockFeature
            {
                NyG = snap.NyG, AoaDeg = snap.AoaDeg, AltM = snap.AltM,
                EnduranceSeconds = opt.EnduranceSeconds, GridText = opt.GridText, LengthUnit = opt.LengthUnit,
                DataBlockScale = opt.Layout.DataBlockScale, DataBlockOffsetY = opt.Layout.DataBlockOffsetY,
                Blend = aimBlend,
                CenterOffsetXDeg = origin.X, CenterOffsetYDeg = origin.Y - cal.LayoutOffsetYDeg,
                Color = opt.Color, WarnColor = opt.WarnColor, DangerColor = opt.DangerColor,
            }.Collect(new HudFeatureContext { Snapshot = snap, Config = cfg, Eval = eval, PxPerDeg = px }, units);
            return;
        }
        if (string.Equals(feature, "speedAlerts", StringComparison.OrdinalIgnoreCase))
        {
            if (!renderedEngineGroups.Add("legacy.speedAlerts")) return;
            new EngineAlertFeature
            {
                Overspeed = On("show_alert_overspeed", true) && opt.OverspeedAlert,
                StallLevel = On("show_alert_stall", true) ? opt.StallWarnLevel : 0,
                ForceTransitVisible = opt.ForceTransitVisible,
                TapeOffsetDeg = P("offsetDeg", 12.0), AimTapeOffsetDeg = P("aimOffsetDeg", 19.0),
                Blend = aimBlend,
                CenterOffsetXDeg = origin.X, CenterOffsetYDeg = origin.Y - cal.LayoutOffsetYDeg,
                WarnColor = opt.WarnColor, DangerColor = opt.DangerColor,
            }.Collect(new HudFeatureContext
            {
                Snapshot = new TelemetrySnapshot { Valid = true }, Config = cfg, PxPerDeg = px,
            }, units);
            return;
        }
        if (string.Equals(feature, "formation", StringComparison.OrdinalIgnoreCase))
        {
            // 1.0 formation guidance (wingman cues, lead status, turn assist, notices).
            if (!opt.FormationAssist) return;
            new LegacyFormationGuidanceFeature
            {
                CoreOnly = true,
                Guide = opt.Guide, Vertical = opt.Vertical,
                LeadStatusMain = opt.LeadStatusMain, LeadStatusSub = opt.LeadStatusSub, LeadStatusWarn = opt.LeadStatusWarn,
                LeadWingRows = opt.LeadWingRows, LeadSpeedBar = opt.LeadSpeedBar, TurnAssist = opt.TurnAssist,
                SpeedUnit = opt.SpeedUnit, AoaDeg = snap.AoaDeg, FpmTrimDeg = opt.FpmTrimDeg,
                LeadTargetBankDeg = opt.LeadTargetBankDeg,
                FormationNotice = opt.FormationNotice, FormationHint = opt.FormationHint,
                FormationLinkText = opt.FormationLinkText, FormationLinkOk = opt.FormationLinkOk,
                CenterOffsetXDeg = origin.X, CenterOffsetYDeg = origin.Y - cal.LayoutOffsetYDeg,
                LengthUnit = opt.LengthUnit, Color = opt.Color, WarnColor = opt.WarnColor, FriendlyColor = opt.FriendlyColor,
            }.Collect(new HudFeatureContext { Snapshot = snap, Config = cfg, Eval = eval, PxPerDeg = px, AimMode = opt.ZoomLayout }, units);
            return;
        }
        if (string.Equals(feature, "bottomAlerts", StringComparison.OrdinalIgnoreCase))
        {
            if (!renderedEngineGroups.Add("legacy.bottomAlerts")) return;
            new EngineStatusFeature
            {
                GearTransitActive = opt.GearTransitActive, GearTransitText = opt.GearTransitText,
                GearConfirmActive = opt.GearConfirmActive, GearConfirmText = opt.GearConfirmText, GearDownSteady = opt.GearDownSteady,
                FlapsTransitActive = opt.FlapsTransitActive, FlapsTransitText = opt.FlapsTransitText,
                FlapsDeployed = opt.FlapsDeployed, FlapsSteadyText = opt.FlapsSteadyText,
                AirbrakeTransitActive = opt.AirbrakeTransitActive, AirbrakeTransitText = opt.AirbrakeTransitText,
                AirbrakeDeployed = opt.AirbrakeDeployed, AirbrakeSteadyText = opt.AirbrakeSteadyText,
                DeceleronAirbrake = opt.DeceleronAirbrake,
                BingoFuelAlert = On("show_alert_bingo", true) && opt.BingoFuelAlert,
                AoaWarnAlert = On("show_alert_aoa", true) && opt.AoaWarnAlert,
                PullUpAlert = On("show_alert_pullup", true) && opt.PullUpAlert,
                SinkRateAlert = On("show_alert_sinkrate", true) && opt.SinkRateAlert,
                ForceTransitVisible = opt.ForceTransitVisible,
                NoticeText = opt.NoticeText, NoticeUntilTicks = opt.NoticeUntilTicks, NoticeWarn = opt.NoticeWarn,
                ConfigDebug = opt.ConfigDebug, ConfigDebugLines = opt.ConfigDebugLines,
                TransitScale = opt.Layout.TransitScale, TransitOffsetY = opt.Layout.TransitOffsetY,
                Blend = aimBlend,
                CenterOffsetXDeg = origin.X, CenterOffsetYDeg = origin.Y - cal.LayoutOffsetYDeg,
                Color = opt.Color, WarnColor = opt.WarnColor, DangerColor = opt.DangerColor,
            }.Collect(new HudFeatureContext
            {
                Snapshot = new TelemetrySnapshot { Valid = true }, Config = cfg, PxPerDeg = px,
            }, units);
            return;
        }
        if (feature is "navFriendly" or "navEnemy" or "navUnits" or "edgeReturn")
        {
            if (!renderedEngineGroups.Add("legacy.nav")) return;
            var showNav = On("show_nav", true);
            var showEdge = On("show_edge", true);
            new EngineNavigationFeature
            {
                FriendlyText = showNav ? opt.NavFriendly : "",
                EnemyText = showNav ? opt.NavEnemy : "",
                Unit1Text = showNav ? opt.NavUnit1 : "",
                Unit2Text = showNav ? opt.NavUnit2 : "",
                EnemyLinePresent = showNav && !string.IsNullOrEmpty(opt.NavEnemy),
                EnemyAirfieldAlert = opt.EnemyAirfieldAlert,
                EdgeWarning = showEdge && opt.EdgeWarning,
                EdgeArrow = showEdge ? opt.EdgeArrow : "",
                ForceTransitVisible = opt.ForceTransitVisible,
                CenterOffsetXDeg = origin.X, CenterOffsetYDeg = origin.Y - cal.LayoutOffsetYDeg,
                NavScale = opt.Layout.NavScale, NavOffsetY = opt.Layout.NavOffsetY,
                Blend = aimBlend,
                Color = opt.Color, DangerColor = opt.DangerColor,
                WarnColor = opt.WarnColor,
            }.Collect(new HudFeatureContext
            {
                Snapshot = new TelemetrySnapshot { Valid = true }, Config = cfg, PxPerDeg = px,
            }, units);
            return;
        }
        if (string.Equals(feature, "bankScale", StringComparison.OrdinalIgnoreCase))
        {
            var alpha = att.Source == AttitudeSource.Unavailable ? 0.0 : Math.Clamp(att.Confidence, 0, 1);
            new EngineBankScaleFeature
            {
                BankDeg = att.BankDeg,
                AttAlpha = alpha,
                CenterOffsetXDeg = origin.X,
                CenterOffsetYDeg = origin.Y - cal.LayoutOffsetYDeg,
                TargetStyle = true,
                RadiusDeg = P("radiusDeg", 8.6), AimRadiusDeg = P("aimRadiusDeg", 17.2),
                AimCenterUpDeg = P("aimCenterUpDeg", 0.5), Blend = aimBlend,
                Linear = P("linear", 0.0) > 0.5,
                TickSpanDeg = P("tickSpanDeg", 60.0),
                TickEveryDeg = P("tickEveryDeg", 10.0),
                LabelEveryDeg = P("labelEveryDeg", 30.0),
                TickLenScale = P("tickLenScale", 1.0),
                LabelFontScale = P("labelFontScale", 1.0),
                HorizontalScale = P("horizontalScale", 1.0),
                RotateWithBank = P("rotateWithBank", 0.0) > 0.5,
                ShowPointer = P("showPointer", 1.0) > 0.5,
                ShowReadout = P("showReadout", 1.0) > 0.5,
                TargetLineWidth = 1.0 * Math.Max(1.0, 0.05 * px),
                PresentationFontSize = fontSize,
                Color = hudColor,
                WarnColor = warnColor,
            }.Collect(new HudFeatureContext
            {
                Snapshot = snap, Config = cfg, Eval = eval,
                WidthPx = 0, HeightPx = 0, PxPerDeg = px,
            }, units);
            return;
        }
        if (string.Equals(feature, "fpm", StringComparison.OrdinalIgnoreCase))
        {
            new EngineFpmFeature
            {
                AoaDeg = snap.AoaDeg,
                AosDeg = snap.AosDeg,
                AosSign = opt.FpmAosSign,
                TrimDeg = opt.FpmTrimDeg,
                CenterOffsetXDeg = origin.X,
                CenterOffsetYDeg = origin.Y - cal.LayoutOffsetYDeg,
            }.Collect(new HudFeatureContext
            {
                Snapshot = snap, Config = cfg, Eval = eval,
                WidthPx = 0, HeightPx = 0, PxPerDeg = px,
            }, units);
            return;
        }
        // Other legacy feature modules are disabled in the target project; if a converted
        // project enables one, it is skipped rather than drawing something wrong.
    }
}
