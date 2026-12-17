// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Customization;
using WtHud.Hud;

namespace WtHud.UI.Mfd;

/// <summary>8111 endpoint health snapshot, shared by the MFD page and diagnostics.</summary>
public enum ApiHealth
{
    Unknown,
    Ok,
    NotInBattle,
    HalfReady,
    NoIndicatorsOnly,
    NoMapOnly,
}

/// <summary>
/// Host boundary for MFD pages that need runtime state (telemetry, data link, Program actions).
/// The runtime app installs handlers at startup; without them (editor/tests) the pages stay
/// readable and runtime-only actions are marked unavailable instead of throwing.
/// </summary>
public static class MfdRuntimeHost
{
    /// <summary>True when the WarThunderHud runtime installed its handlers.</summary>
    public static bool RuntimeAvailable { get; private set; }

    public static Func<HudCustomizationSet?>? CurrentCustomizationProvider { get; set; }
    public static Func<string>? ShortVersionProvider { get; set; }
    public static Func<double>? FormationLatencyProvider { get; set; }
    public static Func<string?>? ConfigActionTextProvider { get; set; }
    public static Func<ApiHealth>? ApiHealthNowProvider { get; set; }

    public static Action<HudConfig>? OpenCustomizationEditorHandler { get; set; }
    public static Action<HudConfig>? RequestPitchSignRedetectHandler { get; set; }
    public static Action<HudConfig>? ApplyDataLinkPeersHandler { get; set; }
    public static Func<HudConfig, string>? DataLinkLeadStateTextHandler { get; set; }
    public static Func<HudConfig, string>? DataLinkStateTextHandler { get; set; }
    public static Func<string>? DataLinkWingTextHandler { get; set; }
    public static Func<string>? DataLinkPeerTextHandler { get; set; }
    public static Func<string>? DataLinkStatusTextHandler { get; set; }
    public static Func<string>? DataLinkNodeTextHandler { get; set; }
    public static Func<string>? DataLinkTeamTextHandler { get; set; }
    public static Action<HudConfig>? BroadcastFormationConfigHandler { get; set; }
    public static Action<HudConfig>? ExportFormationConfigHandler { get; set; }
    public static Action<HudConfig>? ImportFormationConfigHandler { get; set; }
    public static Func<WtHud.Telemetry.ConfigOffer[]>? ConfigOffersHandler { get; set; }
    public static Action<HudConfig, WtHud.Telemetry.ConfigOffer>? ApplyConfigOfferHandler { get; set; }
    public static Func<string>? ConfigInboxSummaryHandler { get; set; }
    public static Func<ApiHealth, string>? ApiHealthZhHandler { get; set; }
    public static Func<string>? TurnAssistStatusTextHandler { get; set; }
    public static Func<string>? PartnerTurnBankTextHandler { get; set; }
    public static Func<double, double, (double BankDeg, double RateDeg)>? TurnAssistTargetsHandler { get; set; }
    public static Action<HudConfig>? ImportWtControlsHandler { get; set; }
    public static Func<string>? WtImportSummaryProvider { get; set; }
    public static Func<string, string>? CleanCallsignHandler { get; set; }
    public static Func<string, CancellationToken, Task<(string Message, string LatestTag)>>? UpdateCheckHandler { get; set; }
    /// <summary>Runtime-owned user command handlers (e.g. open.customization).</summary>
    public static Func<string, bool>? UserCommandHandler { get; set; }

    public static void MarkRuntimeAvailable() => RuntimeAvailable = true;

    public static HudCustomizationSet? CurrentCustomization => CurrentCustomizationProvider?.Invoke();
    public static string ShortVersion => ShortVersionProvider?.Invoke() ?? "editor";
    public static double FormationLatencyM => FormationLatencyProvider?.Invoke() ?? 0;
    public static string? ConfigActionText => ConfigActionTextProvider?.Invoke();
    public static ApiHealth ApiHealthNow => ApiHealthNowProvider?.Invoke() ?? ApiHealth.Unknown;

    public static void OpenCustomizationEditor(HudConfig c) => OpenCustomizationEditorHandler?.Invoke(c);
    public static void RequestPitchSignRedetect(HudConfig c) => RequestPitchSignRedetectHandler?.Invoke(c);
    public static void ApplyDataLinkPeers(HudConfig c) => ApplyDataLinkPeersHandler?.Invoke(c);
    public static string DataLinkLeadStateText(HudConfig c) => DataLinkLeadStateTextHandler?.Invoke(c) ?? "";
    public static string DataLinkStateText(HudConfig c) => DataLinkStateTextHandler?.Invoke(c) ?? "";
    public static string DataLinkWingText() => DataLinkWingTextHandler?.Invoke() ?? "";
    public static string DataLinkPeerText() => DataLinkPeerTextHandler?.Invoke() ?? "";
    public static string DataLinkStatusText() => DataLinkStatusTextHandler?.Invoke() ?? "";
    public static string DataLinkNodeText() => DataLinkNodeTextHandler?.Invoke() ?? "";
    public static string DataLinkTeamText() => DataLinkTeamTextHandler?.Invoke() ?? "";
    public static void BroadcastFormationConfig(HudConfig c) => BroadcastFormationConfigHandler?.Invoke(c);
    public static void ExportFormationConfig(HudConfig c) => ExportFormationConfigHandler?.Invoke(c);
    public static void ImportFormationConfigFile(HudConfig c) => ImportFormationConfigHandler?.Invoke(c);
    public static WtHud.Telemetry.ConfigOffer[] ConfigOffers() => ConfigOffersHandler?.Invoke() ?? Array.Empty<WtHud.Telemetry.ConfigOffer>();
    public static void ApplyConfigOffer(HudConfig c, WtHud.Telemetry.ConfigOffer offer) => ApplyConfigOfferHandler?.Invoke(c, offer);
    public static string ConfigInboxSummary() => ConfigInboxSummaryHandler?.Invoke() ?? "0";
    public static string ApiHealthZh(ApiHealth h) => ApiHealthZhHandler?.Invoke(h) ?? h.ToString();
    public static string TurnAssistStatusText() => TurnAssistStatusTextHandler?.Invoke() ?? "";
    public static string PartnerTurnBankText() => PartnerTurnBankTextHandler?.Invoke() ?? "";
    public static (double BankDeg, double RateDeg) TurnAssistTargets(double targetG, double tasKmh) =>
        TurnAssistTargetsHandler?.Invoke(targetG, tasKmh) ?? (0, 0);
    public static void ImportWtControls(HudConfig c) => ImportWtControlsHandler?.Invoke(c);
    public static string WtImportSummary => WtImportSummaryProvider?.Invoke() ?? "";
    public static string CleanCallsign(string v) => CleanCallsignHandler?.Invoke(v) ?? v.Trim();
    public static bool RunUserCommand(string id) => UserCommandHandler?.Invoke(id) == true;

    public static Task<(string Message, string LatestTag)> CheckUpdateAsync(string current, CancellationToken ct) =>
        UpdateCheckHandler?.Invoke(current, ct) ?? Task.FromResult(("unavailable", ""));
}
