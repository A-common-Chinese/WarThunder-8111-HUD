// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.UI.Mfd;

namespace WtHud;

public static partial class Program
{
    /// <summary>
    /// Wires the shared MFD pages back to runtime services. The editor uses the same pages
    /// with RuntimeAvailable=false, so runtime-only actions are marked unavailable there.
    /// </summary>
    private static void InitializeMfdRuntimeHost()
    {
        MfdRuntimeHost.MarkRuntimeAvailable();
        MfdRuntimeHost.CurrentCustomizationProvider = () => CurrentCustomization;
        MfdRuntimeHost.ShortVersionProvider = () => ShortVersion;
        MfdRuntimeHost.FormationLatencyProvider = () => FormationLatencyM;
        MfdRuntimeHost.ConfigActionTextProvider = () => ConfigActionText;
        MfdRuntimeHost.ApiHealthNowProvider = () => ApiHealthNow;
        MfdRuntimeHost.OpenCustomizationEditorHandler = c => OpenCustomizationEditor(c);
        MfdRuntimeHost.RequestPitchSignRedetectHandler = c => RequestPitchSignRedetect(c);
        MfdRuntimeHost.ApplyDataLinkPeersHandler = c => ApplyDataLinkPeers(c);
        MfdRuntimeHost.DataLinkLeadStateTextHandler = c => DataLinkLeadStateText(c);
        MfdRuntimeHost.DataLinkStateTextHandler = c => DataLinkStateText(c);
        MfdRuntimeHost.DataLinkWingTextHandler = () => DataLinkWingText();
        MfdRuntimeHost.DataLinkPeerTextHandler = () => DataLinkPeerText();
        MfdRuntimeHost.DataLinkStatusTextHandler = () => DataLinkStatusText();
        MfdRuntimeHost.DataLinkNodeTextHandler = () => DataLinkNodeText();
        MfdRuntimeHost.DataLinkTeamTextHandler = () => DataLinkTeamText();
        MfdRuntimeHost.BroadcastFormationConfigHandler = c => BroadcastFormationConfig(c);
        MfdRuntimeHost.ExportFormationConfigHandler = c => ExportFormationConfig(c);
        MfdRuntimeHost.ImportFormationConfigHandler = c => ImportFormationConfigFile(c);
        MfdRuntimeHost.ConfigOffersHandler = () => ConfigOffers();
        MfdRuntimeHost.ApplyConfigOfferHandler = (c, offer) => ApplyConfigOffer(c, offer);
        MfdRuntimeHost.ConfigInboxSummaryHandler = () => ConfigInboxSummary();
        MfdRuntimeHost.ApiHealthZhHandler = h => ApiHealthZh(h);
        MfdRuntimeHost.TurnAssistStatusTextHandler = () => TurnAssistStatusText();
        MfdRuntimeHost.PartnerTurnBankTextHandler = () => PartnerTurnBankText();
        MfdRuntimeHost.TurnAssistTargetsHandler = (g, tas) => TurnAssistTargets(g, tas);
        MfdRuntimeHost.ImportWtControlsHandler = c => WtHud.Input.WtControlsImport.PickAndApply(c);
        MfdRuntimeHost.WtImportSummaryProvider = () => WtHud.Input.WtControlsImport.LastSummary ?? "";
        MfdRuntimeHost.CleanCallsignHandler = v => WtHud.Telemetry.DataLink.CleanCallsign(v);
        MfdRuntimeHost.UserCommandHandler = id =>
        {
            if (id == "open.customization")
            {
                OpenCustomizationEditor(WtHud.Hud.HudConfig.Load());
                return true;
            }
            return false;
        };
        MfdRuntimeHost.UpdateCheckHandler = async (current, ct) =>
        {
            var r = await WtHud.Update.GitHubUpdater.CheckAsync(current, ct);
            return (r.Message, r.LatestTag);
        };
    }
}
