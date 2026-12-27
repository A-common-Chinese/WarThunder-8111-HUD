// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using System.Text.Json;
using WtHud.Hud;

namespace WtHud;

public static partial class Program
{
    /// <summary>
    /// Writes module bounding boxes for the preview frame so the editor canvas can draw real
    /// positions instead of a purely schematic anchor layout. Coordinates are in the preview
    /// image space (w x h); pixelsPerDegree converts pixel drags back to HUD offset degrees.
    /// </summary>
    private static void WritePreviewBoxes(string path,
        WtHud.Customization.HudCustomizationSet set,
        WtHud.Customization.HudEvalContext context,
        List<HudPrim> rawPrims, List<HudPrim> finalPrims,
        double pixelsPerDegree, int w, int h)
    {
        var raw = ModuleBounds(rawPrims);
        var final = ModuleBounds(finalPrims);
        var transforms = WtHud.Customization.HudLayoutResolver.Resolve(set.EffectiveLayout, context);

        var modules = new List<object>();
        foreach (var (id, module) in set.EffectiveLayout.Modules)
        {
            transforms.TryGetValue(id, out var transform);
            var visible = module.Enabled && (transform.Visible || !transforms.ContainsKey(id));
            (double X, double Y, double W, double H)? box = null;
            if (final.TryGetValue(id, out var f))
            {
                box = f;
            }
            else if (raw.TryGetValue(id, out var r))
            {
                var dx = transforms.ContainsKey(id) ? transform.OffsetXDeg * pixelsPerDegree : 0;
                var dy = transforms.ContainsKey(id) ? transform.OffsetYDeg * pixelsPerDegree : 0;
                box = (r.X + dx, r.Y + dy, r.W, r.H);
            }
            if (box is not { } b) continue;
            modules.Add(new
            {
                id,
                x = Math.Round(b.X, 2),
                y = Math.Round(b.Y, 2),
                w = Math.Round(b.W, 2),
                h = Math.Round(b.H, 2),
                visible,
            });
        }

        var json = JsonSerializer.Serialize(new
        {
            width = w,
            height = h,
            pixelsPerDegree = Math.Round(pixelsPerDegree, 4),
            modules,
        }, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(path, json);
        Console.WriteLine($"boxes {path}  modules={modules.Count}");
    }

    private static Dictionary<string, (double X, double Y, double W, double H)> ModuleBounds(
        IEnumerable<HudPrim> prims)
    {
        var raw = new Dictionary<string, (double MinX, double MinY, double MaxX, double MaxY)>(StringComparer.Ordinal);
        foreach (var prim in prims)
        {
            if (string.IsNullOrEmpty(prim.ModuleId)) continue;
            if (!raw.TryGetValue(prim.ModuleId, out var b))
                b = (double.MaxValue, double.MaxValue, double.MinValue, double.MinValue);
            foreach (var (x, y) in prim.Points)
            {
                b.MinX = Math.Min(b.MinX, x);
                b.MinY = Math.Min(b.MinY, y);
                b.MaxX = Math.Max(b.MaxX, x);
                b.MaxY = Math.Max(b.MaxY, y);
            }
            raw[prim.ModuleId] = b;
        }

        var result = new Dictionary<string, (double X, double Y, double W, double H)>(StringComparer.Ordinal);
        foreach (var (id, b) in raw)
        {
            if (b.MinX > b.MaxX || b.MinY > b.MaxY) continue;
            var w = Math.Max(24, b.MaxX - b.MinX);
            var h = Math.Max(14, b.MaxY - b.MinY);
            // Text prims often carry a single anchor point; grow a small readable box around it.
            var x = b.MaxX - b.MinX < 24 ? (b.MinX + b.MaxX) / 2 - w / 2 : b.MinX;
            var y = b.MaxY - b.MinY < 14 ? (b.MinY + b.MaxY) / 2 - h / 2 : b.MinY;
            result[id] = (x, y, w, h);
        }
        return result;
    }
}
