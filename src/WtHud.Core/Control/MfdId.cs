// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3.0 or later.

using System.Security.Cryptography;
using System.Text;

namespace WtHud.Bus;

public enum MfdIdRelation
{
    /// <summary>Same id: incremental merge.</summary>
    Equal,
    /// <summary>Incoming is a shorter strict ancestor prefix: merge as universal/incremental.</summary>
    IncomingAncestor,
    /// <summary>Longer, diverged or different root: replace only.</summary>
    Replace,
}

/// <summary>
/// Numeric, device-stamped MFD id path. Official root is 000000000000.00000000.
/// Each later segment is 12 random digits + "." + 8-digit device id. Only non-incremental
/// changes to existing control keys append a new segment; pure additions / presentation
/// changes keep the id. Compare by segment count + exact prefix only (never numeric order).
/// </summary>
public static class MfdId
{
    public const string OfficialRoot = "000000000000.00000000";
    public const string OfficialDevice = "00000000";
    public const int RandomDigits = 12;
    public const int DeviceDigits = 8;

    public static bool IsOfficialRoot(string? id) =>
        string.Equals(id, OfficialRoot, StringComparison.Ordinal);

    public static string[] Segments(string? id) =>
        string.IsNullOrWhiteSpace(id) ? Array.Empty<string>() : id.Split('-');

    public static bool IsValid(string? id, out string? error)
    {
        error = null;
        var segs = Segments(id);
        if (segs.Length == 0) { error = "id is empty"; return false; }
        for (var i = 0; i < segs.Length; i++)
        {
            var seg = segs[i];
            var dot = seg.IndexOf('.');
            if (dot <= 0 || dot != seg.Length - DeviceDigits - 1)
            {
                error = $"segment {i + 1} must be 12digits.8digits: {seg}";
                return false;
            }
            var rnd = seg[..dot];
            var dev = seg[(dot + 1)..];
            if (rnd.Length != RandomDigits || !rnd.All(char.IsAsciiDigit))
            {
                error = $"segment {i + 1} random part must be {RandomDigits} digits";
                return false;
            }
            if (dev.Length != DeviceDigits || !dev.All(char.IsAsciiDigit))
            {
                error = $"segment {i + 1} device part must be {DeviceDigits} digits";
                return false;
            }
            if (i == 0 && seg == OfficialRoot)
            {
                if (segs.Length > 1 && (rnd != new string('0', RandomDigits) || dev != OfficialDevice))
                { /* unreachable for exact match */ }
                continue;
            }
            if (rnd == new string('0', RandomDigits) || dev == OfficialDevice)
            {
                error = $"segment {i + 1} uses a reserved all-zero part: {seg}";
                return false;
            }
        }
        // A non-official root must be a single random.device segment; official root may be extended.
        if (segs.Length > 1 && segs[0] != OfficialRoot && !IsValid(segs[0], out _))
        {
            error = "invalid root segment";
            return false;
        }
        return true;
    }

    public static bool IsModified(string? id)
    {
        var segs = Segments(id);
        return segs.Length > 1;
    }

    public static MfdIdRelation Relate(string? incomingId, string? currentId)
    {
        var a = Segments(incomingId);
        var b = Segments(currentId);
        if (a.Length == 0 || b.Length == 0) return MfdIdRelation.Replace;
        if (a.Length == b.Length) return a.SequenceEqual(b, StringComparer.Ordinal)
            ? MfdIdRelation.Equal : MfdIdRelation.Replace;
        if (a.Length > b.Length) return MfdIdRelation.Replace;
        for (var i = 0; i < a.Length; i++)
            if (!string.Equals(a[i], b[i], StringComparison.Ordinal)) return MfdIdRelation.Replace;
        return MfdIdRelation.IncomingAncestor;
    }

    /// <summary>Collect every segment already used by known ids (current, backups, import history).</summary>
    public static HashSet<string> KnownSegments(IEnumerable<string>? ids)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        if (ids is null) return set;
        foreach (var id in ids)
            foreach (var seg in Segments(id)) set.Add(seg);
        return set;
    }

    /// <summary>Generate a fresh 12digit.8device segment not present in known ids (random part too).</summary>
    public static string NewSegment(string deviceId, IEnumerable<string>? knownIds = null)
    {
        if (!DeviceId.IsValid(deviceId)) deviceId = deviceId.PadLeft(8, '0');
        var known = KnownSegments(knownIds);
        var knownRandom = known.Select(s => s.Split('.')[0]).ToHashSet(StringComparer.Ordinal);
        for (var attempt = 0; attempt < 200; attempt++)
        {
            var rnd = DeviceId.RandomDigits(RandomDigits, 1);
            if (knownRandom.Contains(rnd)) continue;
            var seg = rnd + "." + deviceId;
            if (known.Contains(seg)) continue;
            return seg;
        }
        // Extremely unlikely fallback: time-derived numeric random, still 12 digits.
        var t = (ulong)DateTime.UtcNow.Ticks % 1_000_000_000_000UL;
        return t.ToString("D12") + "." + deviceId;
    }

    public static string NewRoot(string deviceId, IEnumerable<string>? knownIds = null) =>
        NewSegment(deviceId, knownIds);

    /// <summary>Append a fresh segment (only for non-incremental modifications of an existing id).</summary>
    public static string Append(string currentId, string deviceId, IEnumerable<string>? knownIds = null)
    {
        if (!IsValid(currentId, out _)) currentId = OfficialRoot;
        var known = new List<string>(knownIds ?? Array.Empty<string>()) { currentId };
        return currentId + "-" + NewSegment(deviceId, known);
    }

    /// <summary>Short display form: tail segment only when long, full id available separately.</summary>
    public static string Short(string? id)
    {
        var segs = Segments(id);
        if (segs.Length == 0) return "";
        if (segs.Length == 1) return segs[0];
        return segs[0][..4] + "…-" + segs[^1];
    }
}
