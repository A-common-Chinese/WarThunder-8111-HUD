// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Text.Json;

namespace WtHud.Telemetry;

/// <summary>
/// Current Point of Interest (POI / CCRP / GNSS aiming point) from <c>/map_obj.json</c>:
/// normalised map coordinates only (0..1).  The 8111 payload has no altitude and exposes only
/// the single currently-linked POI (multiple aiming points are not listed separately).
/// </summary>
public readonly record struct PoiMarker(double X, double Y);

/// <summary>
/// Shared whitelist reader for <c>type == "point_of_interest"</c>.  The object's colour is red
/// (same family as hostile / bombing_point), so classification is by <c>type</c> only.
/// </summary>
public static class PoiMarkers
{
    public const string ObjectType = "point_of_interest";

    /// <summary>Read one already-enumerated map object (from /map_obj.json array).</summary>
    public static bool TryRead(JsonElement e, out PoiMarker marker)
    {
        marker = default;
        if (e.ValueKind != JsonValueKind.Object) return false;
        if (!e.TryGetProperty("type", out var type) || type.ValueKind != JsonValueKind.String
            || !string.Equals(type.GetString(), ObjectType, StringComparison.Ordinal))
            return false;
        if (!TryNumber(e, "x", out double x) || !TryNumber(e, "y", out double y)) return false;
        marker = new PoiMarker(x, y);
        return true;
    }

    /// <summary>Read the first point_of_interest from a /map_obj.json array payload.</summary>
    public static bool TryParseMapObj(string? json, out PoiMarker marker)
    {
        marker = default;
        if (string.IsNullOrWhiteSpace(json)) return false;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return false;
            foreach (var e in doc.RootElement.EnumerateArray())
                if (TryRead(e, out marker)) return true;
        }
        catch (JsonException) { }
        return false;
    }

    /// <summary>Read a single raw object (or an array) — used by telemetry fixtures.</summary>
    public static bool TryParseObject(string? json, out PoiMarker marker)
    {
        marker = default;
        if (string.IsNullOrWhiteSpace(json)) return false;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind == JsonValueKind.Object) return TryRead(doc.RootElement, out marker);
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var e in doc.RootElement.EnumerateArray())
                    if (TryRead(e, out marker)) return true;
            }
        }
        catch (JsonException) { }
        return false;
    }

    private static bool TryNumber(JsonElement e, string name, out double value)
    {
        value = 0;
        if (!e.TryGetProperty(name, out var prop) || prop.ValueKind != JsonValueKind.Number
            || !prop.TryGetDouble(out value) || !double.IsFinite(value))
            return false;
        return true;
    }
}
