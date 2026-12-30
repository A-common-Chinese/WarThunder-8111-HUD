// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

namespace WtHud.Customization;

/// <summary>
/// Per-frame runtime state made available to custom-module expressions. The overlay's alert /
/// navigation evaluator fills this from HudOptions; preview variants and historical replay fill
/// it from their own state. Custom modules can then rebuild the alert/nav/edge areas in a new
/// visual style without touching the legacy built-in modules.
/// </summary>
public sealed class HudRuntimeState
{
    public bool Overspeed { get; init; }
    public bool Stall { get; init; }
    public double StallLevel { get; init; }
    public bool PullUp { get; init; }
    public bool SinkRate { get; init; }
    /// <summary>Terrain-impact prediction alert (OfflineMap forward AGL curve; separate from PullUp).</summary>
    public bool TerrainImpact { get; init; }
    /// <summary>Predicted seconds to impact when alerting (NaN / -1 runtime value = unavailable).</summary>
    public double TerrainImpactTtiS { get; init; } = double.NaN;
    /// <summary>HudAnimate Speed for the terrain-impact Cross; ramps up as TTI decreases.</summary>
    public double TerrainImpactBlinkSpeed { get; init; } = 3.2;
    /// <summary>True when TTI is very small: Cross stays fully lit instead of blinking.</summary>
    public bool TerrainImpactSteady { get; init; }
    public bool Bingo { get; init; }
    public bool AoaWarn { get; init; }
    public bool GearDown { get; init; }
    public bool GearTransit { get; init; }
    public bool FlapsDown { get; init; }
    public bool FlapsTransit { get; init; }
    public bool AirbrakeOut { get; init; }
    public bool AirbrakeTransit { get; init; }
    public bool EdgeWarning { get; init; }
    public bool NoticeWarn { get; init; }
    // ---- Read-only state-machine outputs (see HudStateMachines registry) ----
    public bool FormationConverge { get; init; }
    public bool FormationMaintain { get; init; }
    public bool FormationDisabled { get; init; }
    public bool TurnAssistOff { get; init; } = true;
    public bool TurnAssistArming { get; init; }
    public bool TurnAssistActive { get; init; }
    public bool HudHidden { get; init; }
    public bool HudHiddenManual { get; init; }
    public bool HudHiddenView { get; init; }
    public bool HudHiddenManLoop { get; init; }
    public bool HudHiddenMap { get; init; }
    public bool HudHiddenScoreboard { get; init; }
    public bool ViewThird { get; init; } = true;
    public bool ViewSeeker { get; init; }
    public bool ViewPod { get; init; }
    public bool ViewCockpit { get; init; }
    public bool ViewNose { get; init; }
    public string Notice { get; init; } = "";
    public string AirbrakeSteadyText { get; init; } = "";
    public string AirbrakeTransitText { get; init; } = "";
    public string EdgeArrow { get; init; } = "";
    public string NavFriendly { get; init; } = "";
    public string NavEnemy { get; init; } = "";
    public string NavUnits { get; init; } = "";
    /// <summary>Estimated remaining fuel time in seconds (-1 = unknown).</summary>
    public double FuelTimeSeconds { get; init; } = -1;
    public string FuelTimeText { get; init; } = "--:--";
    /// <summary>MFD HUD-display switches: let 1.0 project layouts hide/show their own units.</summary>
    public bool ShowFpm { get; init; } = true;
    public bool ShowPitchLadder { get; init; } = true;
    public bool ShowHorizon { get; init; } = true;
}

public static class HudRuntimeVariables
{
    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "alert_overspeed", "alert_stall", "alert_stall_level", "alert_pullup", "alert_sinkrate",
        "alert_terrain_impact", "terrain_impact_tti", "terrain_impact_blink_speed", "terrain_impact_steady",
        "alert_bingo", "alert_aoa", "alert_edge", "alert_notice_warn",
        "gear_down", "gear_transit", "flaps_down", "flaps_transit",
        "airbrake_out", "airbrake_transit",
        "nav_friendly", "nav_enemy", "nav_units", "edge_arrow", "notice_text",
        "airbrake_text", "airbrake_transit_text",
        "fuel_time", "fuel_time_text",
        "show_fpm", "show_pitch_ladder", "show_horizon",
        // Shared 1.0 flight/display variables (WithFlightVariables): used by target/FFR units.
        "roll_coupling", "bank_coupled", "fpm_trim", "fpm_aos_sign", "ladder_offset_ydg",
        "speed_value", "tas_value", "speed_unit_label", "alt_value", "alt_unit_label",
        "radio_alt_value", "alt_tape_value",
        "formation_active", "formation_only", "formation_has_guide",
        "formation_target_heading_ok", "formation_target_heading",
        "formation_target_bank_ok", "formation_target_bank_deg",
        "formation_target_speed_ok", "formation_speed_target", "formation_speed_current",
        "formation_lead_status", "formation_wing_status",
        "aim_blend", "aim_active",
        "layout_offset_ydg",
        "airfield_friendly_ok", "airfield_friendly_dir", "airfield_friendly_dist_text",
        "airfield_enemy_ok", "airfield_enemy_dir", "airfield_enemy_dist_text",
        "airfield_enemy_alert", "edge_ok", "edge_dir",
        // State-machine outputs (HudStateMachines.cs). Read-only / ephemeral; never saved to hud-bus.json.
        "formation_converge", "formation_maintain", "formation_disabled",
        "turn_assist_off", "turn_assist_arming", "turn_assist_active",
        "hud_hidden", "hud_hidden_manual", "hud_hidden_view", "hud_hidden_manloop",
        "hud_hidden_map", "hud_hidden_scoreboard",
        "view_third", "view_seeker", "view_pod", "view_cockpit", "view_nose",
    };

    public static bool Contains(string name) => ReservedNames.Contains(name);

    public static IReadOnlyCollection<string> Names => ReservedNames;

    public static IReadOnlyDictionary<string, HudValue> Create(
        IReadOnlyDictionary<string, HudValue>? baseVariables, HudRuntimeState? state)
    {
        var result = baseVariables is null
            ? new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, HudValue>(baseVariables, StringComparer.OrdinalIgnoreCase);
        if (state is null) return result;

        void Bool(string key, bool value) => result[key] = HudValue.FromBool(value);
        void Text(string key, string value) => result[key] = HudValue.FromText(value ?? "");

        Bool("alert_overspeed", state.Overspeed);
        Bool("alert_stall", state.Stall);
        result["alert_stall_level"] = HudValue.FromNumber(state.StallLevel);
        result["fuel_time"] = HudValue.FromNumber(state.FuelTimeSeconds);
        Text("fuel_time_text", state.FuelTimeText);
        Bool("alert_pullup", state.PullUp);
        Bool("alert_sinkrate", state.SinkRate);
        Bool("alert_terrain_impact", state.TerrainImpact);
        result["terrain_impact_tti"] = HudValue.FromNumber(
            state.TerrainImpact && double.IsFinite(state.TerrainImpactTtiS) ? state.TerrainImpactTtiS : -1);
        result["terrain_impact_blink_speed"] = HudValue.FromNumber(
            state.TerrainImpact && state.TerrainImpactBlinkSpeed > 0 ? state.TerrainImpactBlinkSpeed : 3.2);
        Bool("terrain_impact_steady", state.TerrainImpact && state.TerrainImpactSteady);
        Bool("alert_bingo", state.Bingo);
        Bool("alert_aoa", state.AoaWarn);
        Bool("alert_edge", state.EdgeWarning);
        Bool("alert_notice_warn", state.NoticeWarn);
        Bool("formation_converge", state.FormationConverge);
        Bool("formation_maintain", state.FormationMaintain);
        Bool("formation_disabled", state.FormationDisabled);
        Bool("turn_assist_off", state.TurnAssistOff);
        Bool("turn_assist_arming", state.TurnAssistArming);
        Bool("turn_assist_active", state.TurnAssistActive);
        Bool("hud_hidden", state.HudHidden);
        Bool("hud_hidden_manual", state.HudHiddenManual);
        Bool("hud_hidden_view", state.HudHiddenView);
        Bool("hud_hidden_manloop", state.HudHiddenManLoop);
        Bool("hud_hidden_map", state.HudHiddenMap);
        Bool("hud_hidden_scoreboard", state.HudHiddenScoreboard);
        Bool("view_third", state.ViewThird);
        Bool("view_seeker", state.ViewSeeker);
        Bool("view_pod", state.ViewPod);
        Bool("view_cockpit", state.ViewCockpit);
        Bool("view_nose", state.ViewNose);
        Bool("gear_down", state.GearDown);
        Bool("gear_transit", state.GearTransit);
        Bool("flaps_down", state.FlapsDown);
        Bool("flaps_transit", state.FlapsTransit);
        Bool("airbrake_out", state.AirbrakeOut);
        Bool("airbrake_transit", state.AirbrakeTransit);
        Text("nav_friendly", state.NavFriendly);
        Text("nav_enemy", state.NavEnemy);
        Text("nav_units", state.NavUnits);
        Text("edge_arrow", state.EdgeArrow);
        Text("notice_text", state.Notice);
        Text("airbrake_text", state.AirbrakeSteadyText);
        Text("airbrake_transit_text", state.AirbrakeTransitText);
        Bool("show_fpm", state.ShowFpm);
        Bool("show_pitch_ladder", state.ShowPitchLadder);
        Bool("show_horizon", state.ShowHorizon);
        return result;
    }
}
