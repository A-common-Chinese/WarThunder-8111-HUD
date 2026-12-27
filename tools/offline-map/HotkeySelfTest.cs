// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3.0 or later.

using System.Text.Json;
using System.Text.Json.Nodes;

namespace WtHud.OfflineMap;

/// <summary>--hotkey-selftest: effective-hotkey policy, variable bridge and watcher parser.</summary>
internal static class HotkeySelfTest
{
    public static int Run()
    {
        int fail = 0;
        void Check(string name, bool ok)
        {
            Console.WriteLine((ok ? "PASS  " : "FAIL  ") + name);
            if (!ok) fail++;
        }

        Check("policy: MFD variable wins over file",
            HotkeyPolicy.Effective(false, false, "Ctrl+Alt+M", (true, "MOUSE4")) == "MOUSE4");
        Check("policy: empty/off/none variable disables even when file set",
            HotkeyPolicy.Effective(false, false, "Ctrl+Alt+M", (true, "")) == ""
            && HotkeyPolicy.Effective(false, false, "Ctrl+Alt+M", (true, "none")) == ""
            && HotkeyPolicy.Effective(false, false, "Ctrl+Alt+M", (true, "off")) == "");
        Check("policy: absent variable falls back to offline-map.json",
            HotkeyPolicy.Effective(false, false, "Ctrl+Alt+K", (false, "")) == "Ctrl+Alt+K");
        Check("policy: forced/no-hotkey disable",
            HotkeyPolicy.Effective(true, false, "Ctrl+Alt+M", (true, "MOUSE4")) == ""
            && HotkeyPolicy.Effective(false, true, "Ctrl+Alt+M", (true, "MOUSE4")) == "");

        string tmp = Path.Combine(Path.GetTempPath(), "wthud-hotkey-selftest-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            Directory.CreateDirectory(tmp);
            var log = new Log(Path.Combine(tmp, "test.log"), false);
            string? Spec(string spec)
            {
                var w = HotkeyWatcher.Create(spec, log);
                return w?.Spec;
            }
            Check("watcher: keyboard, mouse, arrows, symbols accepted",
                Spec("CTRL+ALT+M") == "CTRL+ALT+M"
                && Spec("MOUSE4") == "MOUSE4"
                && Spec("CTRL+MOUSE2") == "CTRL+MOUSE2"
                && Spec("SPACE") == "SPACE"
                && Spec("CTRL+ALT+PGUP") == "CTRL+ALT+PGUP"
                && Spec("~") == "~");
            Check("watcher: empty/none/off disabled; unsupported rejected",
                Spec("") is null && Spec("none") is null && Spec("off") is null
                && Spec("NOPE+NOPE") is null && Spec("MOUSE9") is null);

            // Variable bridge: write/read hotkey without disturbing terrain_map; explicit empty is present.
            Check("mfd variable: missing hotkey -> absent",
                MfdSelection.ReadHotkey(tmp) == (false, ""));
            Check("mfd variable: write hotkey + terrain_map preserved",
                MfdSelection.Write(tmp, "auto", log)
                && MfdSelection.WriteHotkey(tmp, "MOUSE4", log)
                && MfdSelection.ReadHotkey(tmp) == (true, "MOUSE4")
                && MfdSelection.Read(tmp) == (true, "auto"));
            var vars = JsonNode.Parse(File.ReadAllText(Path.Combine(tmp, "hud-variables.json")));
            Check("mfd variable: JSON has offline_map_hotkey + terrain_map",
                vars?["variables"]?["offline_map_hotkey"]?["value"]?.GetValue<string>() == "MOUSE4"
                && vars?["variables"]?["terrain_map"]?["value"]?.GetValue<string>() == "auto");
            Check("mfd variable: explicit empty stays present (disabled, no fallback)",
                MfdSelection.WriteHotkey(tmp, "", log)
                && MfdSelection.ReadHotkey(tmp) == (true, "")
                && HotkeyPolicy.Effective(false, false, "Ctrl+Alt+M", MfdSelection.ReadHotkey(tmp)) == "");

            // FlightLog terrain-ralt bridge: the valid feed must carry the live fingerprint + position
            // with exactly the camelCase names WtHud's AglFeedReader reads (x/y/infoSig/afSig).
            var feedSample = new AglSample
            {
                Valid = true, MapId = "air_x", X = 0.375, Y = 0.625,
                InfoSig = "map_min=-1,-1;grid_size=10", AfSig = "af:1,2,3,4;bp:5,6",
            };
            var feedJson = JsonSerializer.Serialize(feedSample,
                new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            Check("agl-feed JSON carries x/y/infoSig/afSig for FlightLog terrain ralt",
                feedJson.Contains("\"x\":0.375") && feedJson.Contains("\"y\":0.625")
                && feedJson.Contains("\"infoSig\":\"map_min=-1,-1;grid_size=10\"")
                && feedJson.Contains("\"afSig\":\"af:1,2,3,4;bp:5,6\""));
        }
        catch (Exception ex)
        {
            Console.WriteLine("FAIL  exception: " + ex.Message);
            fail++;
        }
        finally
        {
            try { Directory.Delete(tmp, recursive: true); } catch { }
        }
        Console.WriteLine(fail == 0 ? "hotkey-selftest passed" : $"hotkey-selftest FAILED ({fail})");
        return fail == 0 ? 0 : 1;
    }
}
