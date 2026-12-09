// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;

namespace WtHud.Customization;

/// <summary>每帧注入的时间变量，供自定义模块文字表达式使用。</summary>
public static class HudClockVariables
{
    private static readonly HashSet<string> KnownNames = new(StringComparer.OrdinalIgnoreCase)
        { "clock", "time", "seconds", "date", "utc" };

    public static bool Contains(string name) => KnownNames.Contains(name);

    public static IReadOnlyDictionary<string, HudValue> Create(double? accelMs2 = null)
    {
        var now = DateTime.Now;
        var variables = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
        {
            ["clock"] = HudValue.FromText(now.ToString("HH:mm:ss", CultureInfo.InvariantCulture)),
            ["time"] = HudValue.FromText(now.ToString("HH:mm", CultureInfo.InvariantCulture)),
            ["seconds"] = HudValue.FromText(now.ToString("ss", CultureInfo.InvariantCulture)),
            ["date"] = HudValue.FromText(now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            ["utc"] = HudValue.FromText(now.ToUniversalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture)),
        };
        if (accelMs2.HasValue) variables["accel"] = HudValue.FromNumber(accelMs2.Value);
        return variables;
    }
}
