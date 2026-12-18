// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3.0 or later.

using System.Security.Cryptography;
using System.Text;
using WtHud.Hud;

namespace WtHud.Bus;

/// <summary>
/// 8-digit numeric device id used in MFD id segments. Assigned at install / first portable run,
/// stored at a fixed per-user location (%LocalAppData%\WtHud\device.id), never exposed for
/// editing and never exported with a project/data backup. Reused forever while the file is
/// present and valid; only a missing/invalid file is reissued.
/// </summary>
public static class DeviceId
{
    public const string FileName = "device.id";
    public const string EnvOverride = "WTHUD_DEVICE_ID_FILE";

    public static string FilePath
    {
        get
        {
            var env = Environment.GetEnvironmentVariable(EnvOverride);
            if (!string.IsNullOrWhiteSpace(env)) return Path.GetFullPath(env);
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WtHud", FileName);
        }
    }

    /// <summary>Read existing device id, or issue and persist a new 8-digit id if missing/invalid.</summary>
    public static string GetOrCreate()
    {
        var path = FilePath;
        var existing = TryRead(path);
        if (existing is not null) return existing;
        var issued = RandomDigits(8, 1); // 00000001..99999999; 00000000 reserved for the official segment
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, issued + Environment.NewLine, new UTF8Encoding(false));
            if (File.Exists(path)) File.Move(tmp, path, overwrite: true);
            else File.Move(tmp, path);
        }
        catch (Exception ex)
        {
            Log.Warn("设备号写入失败（本次使用内存中的临时设备号）", ("file", path), ("error", ex.Message));
        }
        return issued;
    }

    public static string? TryRead(string? path = null)
    {
        try
        {
            path ??= FilePath;
            if (!File.Exists(path)) return null;
            var text = File.ReadAllText(path).Trim();
            return IsValid(text) ? text : null;
        }
        catch
        {
            return null;
        }
    }

    public static bool IsValid(string? text) =>
        text is { Length: 8 } && text.All(char.IsAsciiDigit) && text != "00000000";

    internal static string RandomDigits(int count, int minInclusive = 0)
    {
        // Generate digit by digit to preserve leading zeroes (uniform 0..10^count-1).
        var bytes = new byte[count];
        RandomNumberGenerator.Fill(bytes);
        var chars = new char[count];
        for (var i = 0; i < count; i++) chars[i] = (char)('0' + (bytes[i] % 10));
        if (minInclusive > 0 && new string(chars).All(c => c == '0'))
            chars[count - 1] = (char)('0' + minInclusive);
        return new string(chars);
    }
}
