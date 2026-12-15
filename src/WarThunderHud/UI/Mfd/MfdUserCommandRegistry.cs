// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;

namespace WtHud.UI.Mfd;

/// <summary>Whitelisted built-in commands that user MFD actions may invoke.</summary>
internal static class MfdUserCommandRegistry
{
    public static IReadOnlyList<string> Names { get; } = new[]
    {
        "open.customization",
        "reload.config",
    };

    public static bool TryExecute(string id, HudVariableStore store, string dataDirectory)
    {
        switch (id)
        {
            case "open.customization":
                WtHud.Program.OpenCustomizationEditor(HudConfig.Load());
                return true;
            case "reload.config":
                HudReloadSignal.Notify();
                return true;
            default:
                return false;
        }
    }
}
