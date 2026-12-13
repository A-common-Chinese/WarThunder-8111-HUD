// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using WtHud.Hud;

namespace WtHud.Engine;

/// <summary>
/// Deterministic fingerprint of a HudPrim list. Used as a golden-geometry regression so an
/// engine migration cannot silently move or resize symbology.
/// </summary>
public static class HudPrimSnapshot
{
    public static string Compute(IEnumerable<HudPrim> prims)
    {
        var sb = new StringBuilder(4096);
        foreach (var prim in prims)
        {
            sb.Append((int)prim.Kind).Append('|')
              .Append(Round(prim.Width)).Append('|')
              .Append(prim.Color.R).Append(',').Append(prim.Color.G).Append(',')
              .Append(prim.Color.B).Append(',').Append(prim.Color.A).Append('|')
              .Append((int)prim.Align).Append('|')
              .Append(Round(prim.FontSize)).Append('|')
              .Append(Round(prim.Radius)).Append('|')
              .Append(Round(prim.StartDeg)).Append('|')
              .Append(Round(prim.SweepDeg)).Append('|')
              .Append(prim.Filled ? '1' : '0').Append('|')
              .Append(prim.Text).Append('|')
              .Append(prim.ModuleId).Append('|')
              .Append(prim.SlotId).Append('|');
            foreach (var (x, y) in prim.Points)
                sb.Append(Round(x)).Append(',').Append(Round(y)).Append(';');
            sb.Append('\n');
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static string Round(double value) =>
        Math.Round(value, 3).ToString("0.###", CultureInfo.InvariantCulture);
}
