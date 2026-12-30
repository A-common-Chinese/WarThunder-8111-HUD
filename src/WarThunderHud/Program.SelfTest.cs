// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

// 自检从 Program.cs 里拆出来：它是纯断言集合，不参与运行时，却占了主文件五分之一。
// 拆开之后 Program.cs 只剩「启动 / 命令行 / HUD 主循环」，改动时不用再滚过上千行断言。
// ★ 新增断言请写在这里；只增不改，别在它们中间删旧的（回归靠的就是这些名字）。

using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using WtHud.Telemetry;
using WtHud.Hud;
using WtHud.UI.Mfd;
using WtHud.Graphics;
using WtHud.Customization;
using WtHud.Overlay;
using WtHud.Engine;
using WtHud.Bus;

namespace WtHud;

public static partial class Program
{
    private static int SelfTest()
    {
        // Synthetic payloads exercising both vehicle capability profiles.
        string state = """
        {"valid":true,"IAS, km/h":1039,"TAS, km/h":1123,"M":0.92,"H, m":1590,"Vy, m/s":20.5,
         "AoA, deg":0.9,"AoS, deg":0.2,"Ny":1.02,"Wx, deg/s":0.4,"Mfuel, kg":540,"Mfuel0, kg":1800}
        """;
        string indFull = """
        {"valid":true,"army":"air","type":"mig-19j_6a","compass":263.5,"aviahorizon_pitch":-4.55,
         "aviahorizon_roll":-0.51,"bank":-0.70,"turn":-0.0014,"vario":8.19,"altitude_hour":1010.9,
         "ammo_counter1":120,"ammo_counter2":120,"ammo_counter3":60,"fuel":540}
        """;
        string indJet = """
        {"valid":true,"army":"air","type":"j_16","compass":304.1,"throttle":1.1}
        """;

        var a = TelemetryParser.Parse(state, indFull, TimeSpan.Zero, DateTime.UtcNow);
        var b = TelemetryParser.Parse(state, indJet, TimeSpan.Zero, DateTime.UtcNow);

        Check("early jet type", a.VehicleType == "mig-19j_6a");
        var pitchFusion = new WtHud.Telemetry.AttitudeFusion();
        for (var i = 0; i < 80; i++)
        {
            pitchFusion.Update(new WtHud.Telemetry.TelemetrySnapshot
            {
                Valid = true, InFlight = true, VehicleType = "dummy_plane",
                PitchDeg = 10, BankDeg = 0, TasKmh = 100, VyMs = 8.7, AoaDeg = 5,
                HeadingDeg = 180, ElapsedSeconds = i * 0.04,
            });
        }
        Check("dummy_plane does not poison pitch sign vote",
            !pitchFusion.SignDecided && pitchFusion.DetectedPitchSign == 1);
        for (var i = 0; i < 70; i++)
        {
            pitchFusion.Update(new WtHud.Telemetry.TelemetrySnapshot
            {
                Valid = true, InFlight = true, VehicleType = "test_plane",
                PitchDeg = 5, BankDeg = 0, TasKmh = 100, VyMs = 8.7, AoaDeg = 3,
                HeadingDeg = 180, ElapsedSeconds = i * 0.04,
            });
        }
        var estFusion = new WtHud.Telemetry.AttitudeFusion { ForcedPitchSign = -1 };
        WtHud.Telemetry.AttitudeSolution estAtt = default;
        for (var i = 0; i < 100; i++)
        {
            estAtt = estFusion.Update(new WtHud.Telemetry.TelemetrySnapshot
            {
                Valid = true, InFlight = true, VehicleType = "est_test",
                PitchDeg = null, BankDeg = null, TasKmh = 100, VyMs = 8.7, AoaDeg = 5,
                HeadingDeg = 180, ElapsedSeconds = i * 0.04,
            });
        }
        Check("estimated pitch respects forced sign", estAtt.PitchDeg < -1);
        // EST bank fusion: Wx drives short-term roll; a steady heading + Ny~1 level gate must
        // recover even from a >90 deg drift (the old |bank|<88 gate trapped post-loop errors).
        var hFusion = new WtHud.Telemetry.AttitudeFusion();
        WtHud.Telemetry.AttitudeSolution hAtt = default;
        for (int i = 0; i < 30; i++)
            hAtt = hFusion.Update(new WtHud.Telemetry.TelemetrySnapshot
            {
                Valid = true, InFlight = true, VehicleType = "est_fusion_heading",
                HasHeading = true, HeadingDeg = 90, TasKmh = 900, VyMs = 0, NyG = 1.0, RollRateDegS = 100,
                ElapsedSeconds = i * 0.04,
            });
        bool hRollBuilt = Math.Abs(hAtt.BankDeg) > 90;
        for (int i = 30; i < 280; i++)
            hAtt = hFusion.Update(new WtHud.Telemetry.TelemetrySnapshot
            {
                Valid = true, InFlight = true, VehicleType = "est_fusion_heading",
                HasHeading = true, HeadingDeg = 90, TasKmh = 900, VyMs = 0, NyG = 1.0, RollRateDegS = 0,
                ElapsedSeconds = i * 0.04,
            });
        Check("EST heading fusion: Wx integrates bank and level gate recovers from >90 drift",
            hRollBuilt && Math.Abs(hAtt.BankDeg) < 2.0 && hAtt.Source == AttitudeSource.Estimated);

        var tFusion = new WtHud.Telemetry.AttitudeFusion();
        WtHud.Telemetry.AttitudeSolution tAtt = default;
        for (int i = 0; i < 250; i++)
        {
            double ht = i * 0.04;
            tAtt = tFusion.Update(new WtHud.Telemetry.TelemetrySnapshot
            {
                Valid = true, InFlight = true, VehicleType = "est_fusion_turn",
                HasHeading = true, HeadingDeg = 90 + 3.0 * ht, TasKmh = 900, VyMs = 0, AoaDeg = 2.0, NyG = 1.55,
                RollRateDegS = 0, ElapsedSeconds = ht,
            });
        }
        Check("EST heading fusion: steady 3 deg/s turn converges to ~53 deg bank",
            Math.Abs(tAtt.BankDeg - 53.2) < 4.0 && tAtt.Source == AttitudeSource.Estimated);
        Check("pitch sign vote decides before reset", pitchFusion.SignDecided);
        pitchFusion.ResetPitchSignDetection();
        Check("pitch sign reset starts a new vote", !pitchFusion.SignDecided);
        Check("early jet attitude", a.PitchDeg.HasValue && a.BankDeg.HasValue);
        Check("early jet caps", a.Caps.HasNativeAttitude && a.Caps.HasAmmo);
        Check("early jet ammo", a.Ammo.Count == 3);
        Check("early jet inflight", a.InFlight);
        Check("top jet no attitude", b.PitchDeg == null && b.BankDeg == null);
        Check("top jet caps", !b.Caps.HasNativeAttitude);
        Check("heading from compass", Math.Abs(a.HeadingDeg - 263.5) < 0.01);
        Check("flight path angle", Math.Abs(a.FlightPathAngleDeg - 3.66) < 0.3);

        // Ground state: garbage AoA must be zeroed.
        string stateGround = state.Replace("\"valid\":true", "\"valid\":true").Replace("\"IAS, km/h\":1039", "\"IAS, km/h\":0")
                                  .Replace("\"AoA, deg\":0.9", "\"AoA, deg\":-28.9");
        var g = TelemetryParser.Parse(stateGround, indFull, TimeSpan.Zero, DateTime.UtcNow);
        Check("ground not inflight", !g.InFlight);
        Check("ground aoa zeroed", Math.Abs(g.AoaDeg) < 0.001);

        // 雷达高度：8111 原始值是座舱单位，解析层保留原值，按设置换算成米（默认米）。
        const string indRalt = """{"valid":true,"type":"f-4j","radio_altitude":1000,"compass":90}""";
        var ralt = TelemetryParser.Parse(state, indRalt, TimeSpan.Zero, DateTime.UtcNow);
        Check("radio altitude raw kept", ralt.RadioAltM is double rr && Math.Abs(rr - 1000) < 0.01);
        var raltCfgM = new HudConfig();
        var raltCfgFt = new HudConfig { RadarAltitudeUnit = 1 };
        Check("radio altitude metric",
            WtHud.Program.EffectiveRadioAltM(ralt, raltCfgM) is double rm && Math.Abs(rm - 1000) < 0.01);
        Check("radio altitude feet->m",
            WtHud.Program.EffectiveRadioAltM(ralt, raltCfgFt) is double rf && Math.Abs(rf - 304.8) < 0.01);

        // 舵面 / 配平：/state 给舵面实际偏转，/indicators 给 trimmer。
        // ★ 缺键必须是 null，不能是 0 —— 0 会被画成「舵面中立位」，那是编造数据。
        // ★ 不记 stick_*：实测（F-16C 地面配平实验）stick_elevator 已含配平，等于舵面 ÷ 100，
        //   记了是冗余；8111 不暴露原始杆量。
        const string stateSurf = """
        {"valid":true,"IAS, km/h":600,"TAS, km/h":620,"M":0.5,"H, m":1000,"Vy, m/s":1,
         "AoA, deg":2,"AoS, deg":0,"Ny":1,"Wx, deg/s":0,"Mfuel, kg":500,"Mfuel0, kg":900,
         "aileron, %":-12,"elevator, %":-20,"rudder, %":7}
        """;
        const string indSurf = """
        {"valid":true,"type":"f-16a","compass":90,"trimmer":0.0875,
         "stick_ailerons":-0.34,"stick_elevator":0.12,"pedals":-0.05}
        """;
        var surf = TelemetryParser.Parse(stateSurf, indSurf, TimeSpan.Zero, DateTime.UtcNow);
        Check("surface aileron parsed", surf.AileronPercent is double sa && Math.Abs(sa + 12) < 0.01);
        Check("surface elevator parsed", surf.ElevatorPercent is double se && Math.Abs(se + 20) < 0.01);
        Check("surface rudder parsed", surf.RudderPercent is double sr && Math.Abs(sr - 7) < 0.01);
        Check("trimmer parsed", surf.Trimmer is double strim && Math.Abs(strim - 0.0875) < 1e-9);
        Check("stick ailerons parsed", surf.StickAilerons is double sia && Math.Abs(sia + 0.34) < 1e-9);
        Check("stick elevator parsed", surf.StickElevator is double sie && Math.Abs(sie - 0.12) < 1e-9);
        Check("pedals parsed", surf.Pedals is double spd && Math.Abs(spd + 0.05) < 1e-9);
        // 不报这些键的机型：四个字段全为 null（不是 0）
        Check("surface absent stays null",
            a.AileronPercent == null && a.ElevatorPercent == null && a.RudderPercent == null);
        Check("trimmer absent stays null", a.Trimmer == null);
        Check("stick axes absent stay null",
            a.StickAilerons == null && a.StickElevator == null && a.Pedals == null);
        // 一边有一边没有，也不能互相顶替
        var surfOnly = TelemetryParser.Parse(stateSurf, indFull, TimeSpan.Zero, DateTime.UtcNow);
        Check("surface without indicators keeps halves apart",
            surfOnly.AileronPercent is double so1 && Math.Abs(so1 + 12) < 0.01
            && surfOnly.Trimmer == null && surfOnly.StickElevator == null);
        // ★ 键在、值是 null：必须是 null，不能借 GetDouble 的 0 兜底（那就成了「中立位」）
        const string stateNull = """
        {"valid":true,"IAS, km/h":600,"TAS, km/h":620,"H, m":1000,
         "aileron, %":null,"elevator, %":null,"rudder, %":null}
        """;
        const string indNull = """{"valid":true,"type":"f-16a","trimmer":null,"stick_ailerons":null,"stick_elevator":null,"pedals":null}""";
        var surfNull = TelemetryParser.Parse(stateNull, indNull, TimeSpan.Zero, DateTime.UtcNow);
        Check("nullable surface/trimmer/stick keys stay null when the value is null",
            surfNull.AileronPercent == null && surfNull.ElevatorPercent == null && surfNull.RudderPercent == null
            && surfNull.Trimmer == null && surfNull.StickAilerons == null && surfNull.StickElevator == null
            && surfNull.Pedals == null);

        // 战雷 controls .blk 导入：解析 + 组合键还原（减速板 H / 计分板 CTRL+N）
        const string blk = """
        ID_AIR_BRAKE { keyboardKey:i=35; }
        ID_MPSTATSCREEN { keyboardKey:i=29; keyboardKey:i=49; }
        """;
        var wt = WtHud.Input.WtControlsFile.Parse(blk);
        Check("blk airbrake parsed", wt.TryGetValue("ID_AIR_BRAKE", out var ab) && ab.Length == 1);
        Check("blk airbrake binding H", WtHud.Input.WtControlsFile.BuildBinding(new[] { 35 }) == "H");
        Check("blk scoreboard binding CTRL+N",
            WtHud.Input.WtControlsFile.BuildBinding(new[] { 29, 49 }) == "CTRL+N");
        // 没绑键盘键的动作也要留痕：只绑鼠标时要能和「文件里没有」区分开
        var wtMouse = WtHud.Input.WtControlsFile.Parse("ID_AIR_BRAKE { mouseKey:i=0; }");
        Check("blk keeps a mouse-only action as an empty entry",
            wtMouse.TryGetValue("ID_AIR_BRAKE", out var abMouse) && abMouse.Length == 0);

        // ---- 导入小结：三种结局必须说成三句不同的话 ----
        // 背景：以前「已经是这个键位」被并进「文件里没有键位」，重复导入同一份文件就会误报。
        var exported = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["ID_AIR_BRAKE"] = new[] { 48 },                     // B
            ["ID_MPSTATSCREEN"] = new[] { 29, 49 },              // CTRL+N
        };
        var imp1 = new HudConfig { AirbrakeKey = "H", ScoreboardKey = "TAB" };
        var sum1 = WtHud.Input.WtControlsImport.Apply(imp1, exported, WtHud.UI.Lang.Zh);
        Check("import writes both bindings",
            imp1.AirbrakeKey == "B" && imp1.ScoreboardKey == "CTRL+N" && sum1.StartsWith("已导入"));

        var imp2 = new HudConfig { AirbrakeKey = "B", ScoreboardKey = "CTRL+N" };
        var sum2 = WtHud.Input.WtControlsImport.Apply(imp2, exported, WtHud.UI.Lang.Zh);
        Check("re-importing the same file says no change needed",
            sum2.StartsWith("无需修改") && !sum2.Contains("文件里没有"));

        var imp3 = new HudConfig { AirbrakeKey = "H", ScoreboardKey = "TAB" };
        var sum3 = WtHud.Input.WtControlsImport.Apply(imp3,
            new Dictionary<string, int[]>(), WtHud.UI.Lang.Zh);
        Check("import of a non-controls file reports zero actions",
            sum3.Contains("0 个动作") && imp3.AirbrakeKey == "H");

        var imp4 = new HudConfig { AirbrakeKey = "H", ScoreboardKey = "TAB" };
        var sum4 = WtHud.Input.WtControlsImport.Apply(imp4,
            new Dictionary<string, int[]>
            {
                ["ID_AIR_BRAKE"] = Array.Empty<int>(),
                ["ID_MPSTATSCREEN"] = new[] { 29, 49 },
            }, WtHud.UI.Lang.Zh);
        Check("import reports a mouse-only airbrake and still takes the scoreboard",
            sum4.Contains("鼠标") && imp4.AirbrakeKey == "H" && imp4.ScoreboardKey == "CTRL+N");

        // 飞机和直升机两条都写了：取飞机那条，不能被后写的直升机覆盖
        var imp5 = new HudConfig { AirbrakeKey = "H" };
        WtHud.Input.WtControlsImport.Apply(imp5,
            new Dictionary<string, int[]>
            {
                ["ID_AIR_BRAKE"] = new[] { 48 },                 // B
                ["ID_AIR_BRAKE_HELICOPTER"] = new[] { 46 },      // C
            }, WtHud.UI.Lang.Zh);
        Check("airbrake takes the fixed-wing action first", imp5.AirbrakeKey == "B");

        // SPLASH 解析：只认「击落了」，剥掉联队/颜色标记（^DFCN^ 等）和零宽字符
        const string killLine = "^DFCN^ ACCvTARDISdevice (F/A-18A) 击\u200B落\u200B了 =FdX= The_Gho\u0161t (F-4S)";
        Check("killfeed parse own kill",
            HudKillFeed.TryParse(killLine, out var kActor, out var kType, out var kTarget)
            && kActor == "ACCvTARDISdevice" && kType == "F/A-18A"
            && kTarget == "=FdX= The_Gho\u0161t (F-4S)");
        Check("killfeed own name case-insensitive",
            HudKillFeed.IsOwnKill(killLine, "accvtardisdevice", out var kT2) && kT2.StartsWith("=FdX="));
        Check("killfeed ignores other players", !HudKillFeed.IsOwnKill(killLine, "someone_else", out _));
        Check("killfeed ignores AI destroy",
            !HudKillFeed.TryParse("^DFCN^ ACCvTARDISdevice (F/A-18A) 击\u200B毁\u200B了 AI\u96C5\u514B-38M", out _, out _, out _));
        Check("killfeed ignores awards",
            !HudKillFeed.TryParse("\u22C6 DFCN^ ACCvTARDISdevice (F/A-18A) \u83B7\u200B\u5F97\u200B\u5609\u200B\u5956", out _, out _, out _));
        Check("killfeed requires name", !HudKillFeed.IsOwnKill(killLine, "", out _));

        // 自己被击落/击毁：从 /hudmsg 识别（飞行记录的死亡事件优先用这个，其次才退回 valid）
        const string deathAir = "Malulu29 (\u82CF-25T) 击\u200B落\u200B了 ^DFCN^ ACCvTARDISdevice (F/A-18A)";
        Check("killfeed own death (air)",
            HudKillFeed.IsOwnDeath(deathAir, "ACCvTARDISdevice", out var dKiller) && dKiller == "Malulu29");
        Check("killfeed own death is not own kill", !HudKillFeed.IsOwnKill(deathAir, "ACCvTARDISdevice", out _));
        Check("killfeed own death ignores own kill line",
            !HudKillFeed.IsOwnDeath(killLine, "ACCvTARDISdevice", out _));
        Check("killfeed own death (ground destroy verb)",
            HudKillFeed.IsOwnDeath("Malulu29 (\u82CF-25T) 击\u200B毁\u200B了 ACCvTARDISdevice (F/A-18A)",
                "accvtardisdevice", out _));
        Check("killfeed own death needs the configured name",
            !HudKillFeed.IsOwnDeath(deathAir, "", out _)
            && !HudKillFeed.IsOwnDeath(deathAir, "someone_else", out _));
        // 8111 实测坠毁文案：「^DFCN^ 名字 (机型) 已坠毁。」（没有击杀者）
        const string crashLine = "^DFCN^ ACCvTARDISdevice (F-15A) 已\u200B坠\u200B毁。";
        Check("killfeed own crash",
            HudKillFeed.IsOwnDeath(crashLine, "ACCvTARDISdevice", out var cKiller) && cKiller == "");
        Check("killfeed own crash is not own kill", !HudKillFeed.IsOwnKill(crashLine, "ACCvTARDISdevice", out _));
        Check("killfeed own crash needs matching name",
            !HudKillFeed.IsOwnDeath(crashLine, "someone_else", out _));

        // Steam 覆盖层识别：不能把 NVIDIA Overlay 当成 Steam（否则 HUD 启动即隐藏）
        Check("steam overlay detection",
            WtHud.Program.LooksLikeSteamOverlay("gameoverlayui", "SDL_app")
            && !WtHud.Program.LooksLikeSteamOverlay("steamwebhelper", "Chrome_WidgetWin_1")
            && !WtHud.Program.LooksLikeSteamOverlay("steam", "SDL_app")
            && !WtHud.Program.LooksLikeSteamOverlay("NVIDIA Overlay", "CEF-OSC-WIDGET")
            && !WtHud.Program.LooksLikeSteamOverlay("nvcontainer", "CEF-OSC-WIDGET")
            && !WtHud.Program.LooksLikeSteamOverlay("chrome", "Chrome_WidgetWin_1"));

        // 光标启发式（无窗口的注入式覆盖层）：本次飞行曾连续隐藏 ≥2 s，之后可见 >900 ms 才认。
        Check("cursor overlay ignores a cursor that was always visible",
            !WtHud.Program.CursorOverlayReady(false, 100, 5000));
        Check("cursor overlay ignores a short visible blip",
            !WtHud.Program.CursorOverlayReady(true, 5000, 5400));
        Check("cursor overlay triggers after hidden then visible long enough",
            WtHud.Program.CursorOverlayReady(true, 5000, 6100));

        // 中文昵称 / 中文战队标签 / 昵称带括号：这三类以前都会让 actor 对不上设置里的名字
        const string zhLine = "^雄鹰^张三 (J-7E) 击落了 李四 (F-16)";
        Check("killfeed strips chinese squad tag",
            HudKillFeed.TryParse(zhLine, out var zhActor, out var zhType, out var zhTarget)
            && zhActor == "张三" && zhType == "J-7E" && zhTarget == "李四 (F-16)");
        Check("killfeed matches chinese player name", HudKillFeed.IsOwnKill(zhLine, "张三", out _));
        Check("killfeed chinese name is not split by zero-width",
            HudKillFeed.IsOwnKill("张\u200B三 (J-7E) 击落了 李四", "张三", out _));
        Check("killfeed nickname with parentheses",
            HudKillFeed.TryParse("张三(老阳) (J-7E) 击落了 李四 (F-16)", out var pnActor, out var pnType, out _)
            && pnActor == "张三(老阳)" && pnType == "J-7E");
        Check("killfeed english client",
            HudKillFeed.TryParse("Zhang San (J-7E) shot down Li Si (F-16)", out var enActor, out var enType, out var enTarget)
            && enActor == "Zhang San" && enType == "J-7E" && enTarget == "Li Si (F-16)");
        Check("killfeed still ignores ground destroy",
            !HudKillFeed.TryParse("张三 (J-7E) 击毁了 T-72", out _, out _, out _));

        // ---- 转弯提前量：asin(ω·R/V) 与守卫 ----
        // 400 m 间距、600 km/h、长机 10°/s 右转 → 提前 24.8°（这正是"±3° 算对准"盖不住的量）
        double lead = LeadPursuitDeg(10, 400, 600, 45);
        Check("lead pursuit 400m/600kmh/10degps", Math.Abs(lead - 24.77) < 0.1);
        Check("lead pursuit left turn negative", LeadPursuitDeg(-10, 400, 600, 45) < -24);
        Check("lead pursuit no turn", LeadPursuitDeg(0, 400, 600, 45) == 0);
        // 上限钳制：慢速 + 大转向率时 asin 会顶到 70° 以上，必须按配置砍到 45
        Check("lead pursuit clamped", Math.Abs(LeadPursuitDeg(30, 400, 180, 45) - 45) < 0.01);
        // 太慢时不给提前量：50 m/s 以下这个公式会被噪声主导
        Check("lead pursuit too slow", LeadPursuitDeg(10, 400, 170, 45) == 0);

        // ---- 固定站位：站位随长机航向转、左右镜像、居中时对准 ----
        Check("station aligned when centered", Math.Abs(WingAimDeg(0, 400, 0, 0, -400)) < 1e-9);
        Check("station responds to lead heading",
            Math.Abs(WingAimDeg(0, 400, 30, 150, -370) - WingAimDeg(0, 400, 0, 150, -370)) > 5);
        Check("station left/right mirror at zero delta",
            Math.Abs(WingAimDeg(0, 400, 0, -150, -370) + WingAimDeg(0, 400, 0, 150, -370)) < 1e-9);
        Check("station center shifts with rel",
            Math.Abs(WingAimDeg(30, 400, 0, 0, -400) - WingAimDeg(0, 400, 0, 0, -400)) > 5);
        // ---- 队形：预设只是「填数」，几何永远来自四个数值 ----
        var shapeCfg = new HudConfig();
        WtHud.Hud.FormationGeometry.ApplyPreset(shapeCfg, WtHud.Hud.FormationGeometry.ShapeEchelon, 0);
        var e1 = WtHud.Hud.FormationGeometry.Station(shapeCfg);
        Check("echelon preset slot1",
            e1.SideM == -250 && e1.BackM == -450 && Math.Abs(e1.RangeM - 514.78) < 0.1);
        WtHud.Hud.FormationGeometry.ApplyPreset(shapeCfg, WtHud.Hud.FormationGeometry.ShapeEchelon, 2);
        var e3 = WtHud.Hud.FormationGeometry.Station(shapeCfg);
        Check("echelon preset slot3",
            e3.SideM == -750 && e3.BackM == -1350 && Math.Abs(e3.RangeM - 1544.3) < 0.2);
        // 间距整体缩放：450 → 900，每个数都翻倍，形状不变
        shapeCfg.FormationEchelonSpacingM = 900;
        WtHud.Hud.FormationGeometry.ApplyPreset(shapeCfg, WtHud.Hud.FormationGeometry.ShapeEchelon, 0);
        var e1b = WtHud.Hud.FormationGeometry.Station(shapeCfg);
        Check("spacing scales the whole preset",
            e1b.SideM == -500 && e1b.BackM == -900 && Math.Abs(e1b.UpM - 50) < 1e-9);
        shapeCfg.FormationEchelonSpacingM = 450;
        WtHud.Hud.FormationGeometry.ApplyPreset(shapeCfg, WtHud.Hud.FormationGeometry.ShapeColumn, 1);
        var c2 = WtHud.Hud.FormationGeometry.Station(shapeCfg);
        Check("column preset slot2", c2.SideM == 0 && c2.BackM == -800 && Math.Abs(c2.RangeM - 800) < 0.01);
        WtHud.Hud.FormationGeometry.ApplyPreset(shapeCfg, WtHud.Hud.FormationGeometry.ShapeDiamond, 2);
        var d3 = WtHud.Hud.FormationGeometry.Station(shapeCfg);
        Check("diamond preset slot3", d3.SideM == 0 && d3.BackM == -600
            && Math.Abs(d3.RangeM - 600) < 0.01 && Math.Abs(d3.UpM - 30) < 1e-9);
        WtHud.Hud.FormationGeometry.ApplyPreset(shapeCfg, WtHud.Hud.FormationGeometry.ShapeDiamond, 0);
        Check("diamond preset slot1 is left",
            WtHud.Hud.FormationGeometry.Station(shapeCfg).SideM == -300);

        // 手工数值：侧位定左右，斜距按真实几何
        var manual = new HudConfig
        {
            FormationWingSide = -1, FormationWingOffsetM = 150, FormationStationBackM = 370,
        };
        var leg = WtHud.Hud.FormationGeometry.Station(manual);
        Check("manual side station uses true slant",
            leg.SideM == -150 && leg.BackM == -370 && Math.Abs(leg.RangeM - 399.25) < 0.01);
        manual.FormationWingOffsetM = 300;
        manual.FormationStationBackM = 400;
        Check("manual station follows the numbers given",
            Math.Abs(WtHud.Hud.FormationGeometry.Station(manual).RangeM - 500) < 0.001);
        Check("done band scales with the slant", Math.Abs(FormationRangeErrorPct(550, 500) - 10) < 1e-9);
        // 尾随位横偏乘 0：同一份配置换成正后，横向必须归零
        manual.FormationWingSide = 0;
        Check("trail side ignores the lateral offset",
            WtHud.Hud.FormationGeometry.Station(manual).SideM == 0);

        // 快照：套预设前存，切回自定义还原
        var snapCfg = new HudConfig { FormationWingSide = 0, FormationStationBackM = 820 };
        snapCfg.SnapshotCustom();
        WtHud.Hud.FormationGeometry.ApplyPreset(snapCfg, WtHud.Hud.FormationGeometry.ShapeColumn, 0);
        Check("preset overwrites the numbers", Math.Abs(snapCfg.FormationStationBackM - 400) < 0.01);
        snapCfg.RestoreCustom();
        Check("custom snapshot restores the numbers",
            snapCfg.FormationWingSide == 0 && Math.Abs(snapCfg.FormationStationBackM - 820) < 0.01);

        // 迁移：旧配置把「尾随距离」并进唯一的后距，只跑一次
        var oldCfg = new HudConfig
        {
            FormationModel = 0, FormationShape = "custom", FormationWingSide = 0,
            LegacyFormationRangeM = 620, FormationStationBackM = 370, FormationFarRangeM = 2000,
        };
        oldCfg.MigrateFormation();
        Check("legacy trail range becomes the back distance",
            Math.Abs(oldCfg.FormationStationBackM - 620) < 0.01 && oldCfg.FormationModel == 4
            && oldCfg.LegacyFormationRangeM is null);
        // 爬升阶段的远距提示：没动过的 2000 收到 0（严格两阶段），自己调过的不碰
        Check("untouched far range folds to zero",
            oldCfg.FormationFarRangeM == 0);
        var tunedFar = new HudConfig { FormationModel = 2, FormationFarRangeM = 2600 };
        tunedFar.MigrateFormation();
        Check("a hand-tuned far range survives the migration",
            Math.Abs(tunedFar.FormationFarRangeM - 2600) < 0.01 && tunedFar.FormationModel == 4);
        var oldNamed = new HudConfig { FormationModel = 0, FormationShape = "diamond", FormationSlot = 2 };
        oldNamed.MigrateFormation();
        Check("legacy named shape is rewritten from the preset",
            Math.Abs(oldNamed.FormationStationBackM - 600) < 0.01
            && Math.Abs(oldNamed.FormationUpM - 30) < 0.01);

        // ---- 长机转向辅助：目标坡度/转向率与「反向 1 s 才重锁」 ----
        var (bank3, rate3) = TurnAssistTargets(3.0, 800);
        Check("turn targets 3G bank", Math.Abs(bank3 - 70.53) < 0.05);
        Check("turn targets 3G rate at 800kmh", Math.Abs(rate3 - 7.15) < 0.05);
        var (bank6, _) = TurnAssistTargets(6.0, 800);
        Check("turn targets 6G bank", Math.Abs(bank6 - 80.41) < 0.05);
        Check("turn targets clamp low G", Math.Abs(TurnAssistTargets(0.5, 800).BankDeg - 33.56) < 0.05);

        var st = new TurnAssistState(TurnAssistStage.Off, 0, -1);
        // ---- 数据链目标坡度段：追加、可缺省、越界只丢自己 ----
        var pBank = WtHud.Telemetry.DataLink.BuildPayload(7, 3000, 0, 90, 0, 0.5, 0.5, -54.3);
        Check("datalink carries target bank", pBank.Split('|').Length == 9);
        Check("datalink parses target bank",
            WtHud.Telemetry.DataLink.TryParsePayload(pBank, out _, out _, out _, out _, out _,
                                                     out _, out _, out double? bankOut)
            && bankOut is double bb && Math.Abs(bb + 54.3) < 0.05);
        var pNoBank = WtHud.Telemetry.DataLink.BuildPayload(7, 3000, 0, 90, 0, 0.5, 0.5);
        Check("datalink 8-field has no bank",
            WtHud.Telemetry.DataLink.TryParsePayload(pNoBank, out _, out _, out _, out _, out _,
                                                     out _, out _, out double? bankNone)
            && bankNone is null);
        Check("datalink bad bank segment ignored",
            WtHud.Telemetry.DataLink.TryParsePayload(pNoBank + "|9999", out _, out _, out _, out _, out _,
                                                     out _, out _, out double? bankBad)
            && bankBad is null);

        // ---- 数据链角色（第 10 段）：只在坐标存在时追加，老读端照收 ----
        var pLead = WtHud.Telemetry.DataLink.BuildPayload(123456, 3000, 5, 90, 1.5, 0.5, 0.5, -30,
                                                          WtHud.Telemetry.DataLink.LinkRole.Lead);
        Check("role packet has 10 fields", pLead.Split('|').Length == 10);
        Check("role round-trips as lead",
            WtHud.Telemetry.DataLink.TryParsePayload(pLead, out _, out _, out _, out _, out _,
                                                     out _, out _, out _, out var roleOut)
            && roleOut == WtHud.Telemetry.DataLink.LinkRole.Lead);
        // 老签名（9 个 out）必须继续能用：漏了它等于把 selftest 自己搞崩
        Check("old 9-out parser still accepts role packet",
            WtHud.Telemetry.DataLink.TryParsePayload(pLead, out _, out _, out _, out _, out _,
                                                     out _, out _, out double? bankKeep)
            && bankKeep is double bk && Math.Abs(bk + 30) < 0.05);
        Check("no role keeps 9 fields",
            WtHud.Telemetry.DataLink.BuildPayload(1, 3000, 0, 90, 0, 0.5, 0.5, -30).Split('|').Length == 9);
        // 没有坡度但有角色：第 9 段留空占位，角色必须还在第 10 段
        var pWingNoBank = WtHud.Telemetry.DataLink.BuildPayload(1, 3000, 0, 90, 0, 0.5, 0.5, null,
                                                               WtHud.Telemetry.DataLink.LinkRole.Wing);
        var wParts = pWingNoBank.Split('|');
        Check("role keeps its slot when bank is absent",
            wParts.Length == 10 && wParts[8].Length == 0 && wParts[9] == "2");
        Check("role packet parses with null bank",
            WtHud.Telemetry.DataLink.TryParsePayload(pWingNoBank, out _, out _, out _, out _, out _,
                                                     out _, out _, out double? bankW, out var roleW)
            && bankW is null && roleW == WtHud.Telemetry.DataLink.LinkRole.Wing);

        // ---- 解析加固：ID 越界、空白、BOM ----
        Check("node id 0 rejected",
            !WtHud.Telemetry.DataLink.TryParsePayload("WTDL2|0|3000|0|90|0", out _, out _, out _, out _, out _));
        Check("node id 1000000 rejected",
            !WtHud.Telemetry.DataLink.TryParsePayload("WTDL2|1000000|3000|0|90|0", out _, out _, out _, out _, out _));
        Check("surrounding whitespace tolerated",
            WtHud.Telemetry.DataLink.TryParsePayload("  WTDL2|42|3000|0|90|0  \r\n", out _, out _, out _, out _, out _));
        Check("BOM tolerated",
            WtHud.Telemetry.DataLink.TryParsePayload("\uFEFFWTDL2|42|3000|0|90|0", out _, out _, out _, out _, out _));

        // ---- 长机选择：手填 ID → 唯一长机 → 单节点 → 最近活跃（歧义） ----
        long tn = 1_000_000;
        var nSolo = new (int Id, int Role, long TickAt)[] { (11, (int)WtHud.Telemetry.DataLink.LinkRole.Wing, tn - 100) };
        var sSolo = WtHud.Telemetry.DataLink.SelectLead(nSolo, 0, tn);
        Check("solo node is the lead", sSolo.Index == 0
            && sSolo.Source == WtHud.Telemetry.DataLink.LeadSource.SingleNode && !sSolo.Ambiguous);

        var nPair = new (int Id, int Role, long TickAt)[]
        {
            (11, (int)WtHud.Telemetry.DataLink.LinkRole.Wing, tn - 50),
            (22, (int)WtHud.Telemetry.DataLink.LinkRole.Lead, tn - 400),
        };
        var sPair = WtHud.Telemetry.DataLink.SelectLead(nPair, 0, tn);
        Check("unique lead wins over newer wing", sPair.Index == 1
            && sPair.Source == WtHud.Telemetry.DataLink.LeadSource.ByRole && !sPair.Ambiguous);

        var nBothLead = new (int Id, int Role, long TickAt)[]
        {
            (11, (int)WtHud.Telemetry.DataLink.LinkRole.Lead, tn - 500),
            (22, (int)WtHud.Telemetry.DataLink.LinkRole.Lead, tn - 50),
        };
        var sBoth = WtHud.Telemetry.DataLink.SelectLead(nBothLead, 0, tn);
        Check("two leads fall back to newest and flag it", sBoth.Index == 1 && sBoth.Ambiguous
            && sBoth.Source == WtHud.Telemetry.DataLink.LeadSource.Newest);

        var sById = WtHud.Telemetry.DataLink.SelectLead(nPair, 11, tn);
        Check("configured lead id wins", sById.Index == 0 && !sById.Ambiguous
            && sById.Source == WtHud.Telemetry.DataLink.LeadSource.ByConfig);
        var sBadId = WtHud.Telemetry.DataLink.SelectLead(nPair, 99, tn);
        Check("configured id that is absent means no lead", sBadId.Index == -1
            && sBadId.Source == WtHud.Telemetry.DataLink.LeadSource.None);

        var nStale = new (int Id, int Role, long TickAt)[]
        {
            (11, (int)WtHud.Telemetry.DataLink.LinkRole.Lead, tn - 5000),
        };
        Check("stale node is not a lead", WtHud.Telemetry.DataLink.SelectLead(nStale, 0, tn).Index == -1);
        Check("empty node list has no lead",
            WtHud.Telemetry.DataLink.SelectLead(Array.Empty<(int, int, long)>(), 0, tn).Index == -1);

        var nThree = new (int Id, int Role, long TickAt)[]
        {
            (11, (int)WtHud.Telemetry.DataLink.LinkRole.Wing, tn - 10),
            (22, (int)WtHud.Telemetry.DataLink.LinkRole.Lead, tn - 900),
            (33, (int)WtHud.Telemetry.DataLink.LinkRole.Wing, tn - 5),
        };
        Check("three-ship still finds the lead", WtHud.Telemetry.DataLink.SelectLead(nThree, 0, tn).Index == 1);

        // ---- 显示平滑：dt=0 不动、dt≫tau 到底、单调不过冲 ----
        Check("smooth snaps when dt is zero", Math.Abs(SmoothStep(10, 50, 0, 0.3) - 50) < 1e-9);
        Check("smooth reaches target after 10 tau", Math.Abs(SmoothStep(0, 100, 3.0, 0.3) - 100) < 0.1);
        double sm = 0;
        for (int i = 0; i < 20; i++) sm = SmoothStep(sm, 100, 0.05, 0.3);
        Check("smooth monotonic and no overshoot", sm > 0 && sm < 100);

        // ---- 垂直引导：增益、限幅、槽位高度的符号 ----
        Check("vert rate clamps at max", Math.Abs(VerticalRateCmd(300, 10) - 10) < 1e-9);
        Check("vert rate proportional", Math.Abs(VerticalRateCmd(20, 10) - 3.0) < 1e-9);
        Check("vert rate symmetric", Math.Abs(VerticalRateCmd(-20, 10) + 3.0) < 1e-9);
        Check("vert rate zero at target", VerticalRateCmd(0, 10) == 0);
        var vShape = new HudConfig();
        WtHud.Hud.FormationGeometry.ApplyPreset(vShape, WtHud.Hud.FormationGeometry.ShapeEchelon, 0);
        Check("echelon slot1 is 25 m up",
            WtHud.Hud.FormationGeometry.Station(vShape).UpM == 25
            && WtHud.Hud.FormationGeometry.Station(vShape).TargetDeltaHM == -25);
        WtHud.Hud.FormationGeometry.ApplyPreset(vShape, WtHud.Hud.FormationGeometry.ShapeDiamond, 2);
        Check("diamond rear slot is 30 m up", WtHud.Hud.FormationGeometry.Station(vShape).UpM == 30);
        vShape.FormationUpM = -40;
        Check("manual vertical offset flows into the station",
            WtHud.Hud.FormationGeometry.Station(vShape).UpM == -40
            && WtHud.Hud.FormationGeometry.Station(vShape).TargetDeltaHM == 40);

        // ---- 到位判定改百分比：同一套门限在 400 m 与 1545 m 的槽位上都成立 ----
        Check("range error pct at 10 percent", Math.Abs(FormationRangeErrorPct(440, 400) - 10.0) < 1e-9);
        Check("range error pct symmetric", Math.Abs(FormationRangeErrorPct(360, 400) - 10.0) < 1e-9);
        Check("range error pct scales with slot",
            Math.Abs(FormationRangeErrorPct(1545 * 1.1, 1545) - 10.0) < 1e-9);
        Check("range error pct guards zero target", FormationRangeErrorPct(500, 0) == 0);

        // ---- 主菜单侧键：注册名与按下时发出的名字必须是同一个（物理键 ↔ 格子两套编号）----
        bool menuSideOk = true;
        for (int cell = 0; cell < 10; cell++)
        {
            int key = WtHud.UI.Mfd.Controls.MfdPageLayout.SideKeyFromCell(cell);
            int back = WtHud.UI.Mfd.Controls.MfdPageLayout.CellFromSideKey(key);
            if (back != cell) menuSideOk = false;
            if (WtHud.UI.Mfd.MfdFrameForm.MenuSideSlotName(cell) != "SIDE" + back) menuSideOk = false;
        }
        Check("menu side key names round-trip", menuSideOk);
        // 格号 → 全局模块下标：菜单多页时不能把格号当模块号用
        Check("menu global index page 0", WtHud.UI.Mfd.MfdFrameForm.MenuGlobalIndex(0, 3) == 3);
        Check("menu global index page 1", WtHud.UI.Mfd.MfdFrameForm.MenuGlobalIndex(1, 3) == 13);
        Check("menu global index last cell of page 1",
            WtHud.UI.Mfd.MfdFrameForm.MenuGlobalIndex(2, 9) == 29);

        // ---- 键位捕获页：RESET 清除单个键位（只标记，CONFIRM 才落配置）----
        var capPage = new WtHud.UI.Mfd.Pages.KeyCapturePage(() => "x", null!);
        capPage.KeyDown(System.Windows.Forms.Keys.ControlKey);
        capPage.KeyDown(System.Windows.Forms.Keys.N);
        Check("key capture still records combos", capPage.Result == "CTRL+N");
        capPage.RequestClear();
        Check("key capture RESET marks clear (buffer empty, no result)",
            capPage.ClearRequested && capPage.Buffer == "" && capPage.Result == null);
        capPage.KeyDown(System.Windows.Forms.Keys.A);
        Check("key capture new key cancels clear request",
            !capPage.ClearRequested && capPage.Result == "A");
        capPage.RequestClear();
        capPage.Reset();
        Check("key capture reset drops clear request",
            !capPage.ClearRequested && capPage.Result == null);
        Check("key capture clear feedback strings exist",
            WtHud.UI.L10n.Get(WtHud.UI.LangScope.Screen, "capture.cleared").Length > 0
            && WtHud.UI.L10n.Get(WtHud.UI.LangScope.Screen, "capture.clearHint").Length > 0
            && WtHud.UI.L10n.Get(WtHud.UI.LangScope.Screen, "capture.none").Length > 0);

        // ---- 1.0.0: toggle/hold confirm labels, mouse capture, RequestDefault, modifier-only reject ----
        var capHold = new WtHud.UI.Mfd.Pages.KeyCapturePage(() => "aim", null!, "hold", "MOUSE2");
        Check("key capture: hold slot label + mouse capture",
            capHold.ConfirmLabelKey == "capture.saveHold"
            && capHold.CaptureMouse(System.Windows.Forms.MouseButtons.Left, System.Windows.Forms.Keys.None)
            && capHold.Result == "MOUSE1"
            && capHold.CaptureMouse(System.Windows.Forms.MouseButtons.Right, System.Windows.Forms.Keys.Control)
            && capHold.Result == "CTRL+MOUSE2"
            && capHold.CaptureMouse(System.Windows.Forms.MouseButtons.XButton1, System.Windows.Forms.Keys.None)
            && capHold.Result == "MOUSE4");
        capHold.RequestDefault();
        Check("key capture: RequestDefault fills default pending confirm",
            capHold.Buffer == "MOUSE2" && !capHold.ClearRequested && capHold.Result == "MOUSE2");
        var capTogglePad = new WtHud.UI.Mfd.Pages.KeyCapturePage(() => "x", null!, "toggle", "Z");
        Check("key capture: toggle slot label", capTogglePad.ConfirmLabelKey == "capture.saveToggle");
        var capEmptyDef = new WtHud.UI.Mfd.Pages.KeyCapturePage(() => "x", null!, "hold", "");
        capEmptyDef.RequestDefault();
        Check("key capture: empty default behaves as clear",
            capEmptyDef.Buffer == "" && capEmptyDef.ClearRequested);
        var capMods = new WtHud.UI.Mfd.Pages.KeyCapturePage(() => "x", null!);
        capMods.KeyDown(System.Windows.Forms.Keys.ControlKey);
        Check("key capture: modifier-only is not a valid result", capMods.Result is null);
        capMods.KeyDown(System.Windows.Forms.Keys.N);
        Check("key capture: modifier + key still records", capMods.Result == "CTRL+N");

        // ---- 面板分页：键漏了不会报错，屏幕上会直接印出键名（曾经出现过 val.roleWing）----
        var modules = WtHud.UI.Mfd.MfdPages.Build();
        Check("menu has 12 modules after adding the engine page", modules.Count == 12);
        bool menuTitlesOk = true, rowLabelsOk = true;
        foreach (var pg in modules)
        {
            if (WtHud.UI.L10n.Get(WtHud.UI.LangScope.Screen, pg.TitleKey) == pg.TitleKey) menuTitlesOk = false;
            if (WtHud.UI.L10n.Get(WtHud.UI.LangScope.Screen, pg.MenuKey) == pg.MenuKey) menuTitlesOk = false;
            if (WtHud.UI.L10n.Get(WtHud.UI.LangScope.Screen, pg.MenuHintKey) == pg.MenuHintKey) menuTitlesOk = false;
            // 行标签走 Screen 表（Panel 表只有面板按键那几个词）。
            // 机型页的标签就是机型 id 本身，没有对应文案，跳过。
            if (pg.TitleKey == "page.airframe") continue;
            foreach (var it in pg.Items)
                if (WtHud.UI.L10n.Get(WtHud.UI.LangScope.Screen, it.LabelKey) == it.LabelKey) rowLabelsOk = false;
        }
        Check("every module title resolves", menuTitlesOk);
        Check("every row label resolves", rowLabelsOk);

        // ---- 第 11 段：僚机自报站位 ----
        var pWingRep = WtHud.Telemetry.DataLink.BuildPayload(
            654321, 3000, 0, 90, 0, 0.5, 0.5, 0,
            WtHud.Telemetry.DataLink.LinkRole.Wing, 1,
            WtHud.Telemetry.DataLink.WingState.Behind, 480);
        Check("wing report has 12 fields", pWingRep.Split('|').Length == 12);
        Check("wing report round-trips",
            WtHud.Telemetry.DataLink.TryParsePayload(pWingRep, out _, out _, out _, out _, out _,
                                                     out _, out _, out _, out _,
                                                     out int slotOut, out var wingOut, out int errOut)
            && slotOut == 1 && wingOut == WtHud.Telemetry.DataLink.WingState.Behind && errOut == 480);
        // 老格式：没有第 11 段 → 状态未知，其余照旧
        var pNoWing = WtHud.Telemetry.DataLink.BuildPayload(
            654321, 3000, 0, 90, 0, 0.5, 0.5, 0, WtHud.Telemetry.DataLink.LinkRole.Wing);
        Check("no status keeps 10 fields", pNoWing.Split('|').Length == 10);
        Check("missing status parses as unknown",
            WtHud.Telemetry.DataLink.TryParsePayload(pNoWing, out _, out _, out _, out _, out _,
                                                     out _, out _, out _, out _,
                                                     out int slotNone, out var wingNone, out int errNone)
            && slotNone == -1 && wingNone == WtHud.Telemetry.DataLink.WingState.Unknown && errNone == 0);
        // 脏子段：整段作废，但**包不能丢** —— 高度和角色仍然有效
        Check("dirty status segment keeps the packet",
            WtHud.Telemetry.DataLink.TryParsePayload(
                "WTDL2|654321|3000|0|90|0|50000|50000|0|2|1,9,abc",
                out _, out _, out _, out _, out _, out _, out _, out _, out _,
                out _, out var wingDirty, out _)
            && wingDirty == WtHud.Telemetry.DataLink.WingState.Unknown);
        Check("status slot out of range rejected",
            WtHud.Telemetry.DataLink.TryParsePayload(
                "WTDL2|654321|3000|0|90|0|50000|50000|0|2|9,1,480",
                out _, out _, out _, out _, out _, out _, out _, out _, out _,
                out int slotBad, out var wingBad, out _)
            && slotBad == -1 && wingBad == WtHud.Telemetry.DataLink.WingState.Unknown);

        // ---- 没有坐标：身份和站位必须照发，段位不挪 ----
        // ★ 这是「长机显示数据错误」的前提：旧实现整包提前截断，长机连这架是僚机都认不出。
        var pNoPos = WtHud.Telemetry.DataLink.BuildPayload(
            654321, 3000, 0, 90, 0, null, null, 0,
            WtHud.Telemetry.DataLink.LinkRole.Wing, 2,
            WtHud.Telemetry.DataLink.WingState.Unknown, 0);
        var pnp = pNoPos.Split('|');
        Check("no position keeps the field layout", pnp.Length == 12
            && pnp[6] == "" && pnp[7] == "" && pnp[9] == "2" && pnp[10] == "2,-1,0"
            && pnp[11] == "0");
        Check("no position still parses role and slot",
            WtHud.Telemetry.DataLink.TryParsePayload(pNoPos, out _, out _, out _, out _, out _,
                                                     out var xNp, out var yNp, out _, out var roleNp,
                                                     out int slotNp, out var wingNp, out _)
            && xNp is null && yNp is null
            && roleNp == WtHud.Telemetry.DataLink.LinkRole.Wing
            && slotNp == 2 && wingNp == WtHud.Telemetry.DataLink.WingState.Unknown);
        // 既没坐标又没身份：回到 6 段纯高度包，老读端看到的和以前一样
        Check("no position and no role stays 6 fields",
            WtHud.Telemetry.DataLink.BuildPayload(1, 100, 0, 0, 0, null, null).Split('|').Length == 6);

        // ---- 跟随长机（第 12 段）：两家长机同时在线时靠它把两张表分开 ----
        var pLeadId = WtHud.Telemetry.DataLink.BuildPayload(
            654321, 3000, 0, 90, 0, 0.5, 0.5, 0,
            WtHud.Telemetry.DataLink.LinkRole.Wing, 1,
            WtHud.Telemetry.DataLink.WingState.InPosition, 0, 555001);
        Check("lead id is the 12th field",
            pLeadId.Split('|').Length == 12 && pLeadId.EndsWith("|555001", StringComparison.Ordinal));
        Check("lead id round-trips",
            WtHud.Telemetry.DataLink.TryParsePayload(pLeadId, out _, out _, out _, out _, out _,
                                                     out _, out _, out _, out _,
                                                     out _, out _, out _, out int leadOut)
            && leadOut == 555001);
        Check("old packet has no lead id",
            WtHud.Telemetry.DataLink.TryParsePayload(pWingRep, out _, out _, out _, out _, out _,
                                                     out _, out _, out _, out _,
                                                     out _, out _, out _, out int leadOld)
            && leadOld == 0);
        Check("lead id without a station segment stays 10 fields",
            WtHud.Telemetry.DataLink.BuildPayload(
                1, 3000, 0, 90, 0, 0.5, 0.5, 0,
                WtHud.Telemetry.DataLink.LinkRole.Wing, -1, WtHud.Telemetry.DataLink.WingState.Unknown, 0,
                555001).Split('|').Length == 10);

        // ---- 队标锚点（第 13 段）：机场坐标 + 我方视角的友军标志 ----
        var pAnchor = WtHud.Telemetry.DataLink.BuildPayload(
            7, 3000, 0, 90, 0, 0.5, 0.5, null,
            WtHud.Telemetry.DataLink.LinkRole.Lead, -1,
            WtHud.Telemetry.DataLink.WingState.Unknown, 0, 0,
            0.25, 0.75, true);
        Check("anchor is always the 13th field", pAnchor.Split('|').Length == 13);
        Check("anchor round-trips",
            WtHud.Telemetry.DataLink.TryParsePayload(pAnchor, out _, out _, out _, out _, out _,
                                                     out _, out _, out _, out _,
                                                     out _, out _, out _, out _, out var anchorOut)
            && anchorOut is { } an
            && Math.Abs(an.Xn - 0.25) < 1e-4 && Math.Abs(an.Yn - 0.75) < 1e-4 && an.Friendly);
        Check("packet without an anchor leaves it null",
            WtHud.Telemetry.DataLink.TryParsePayload(pLeadId, out _, out _, out _, out _, out _,
                                                     out _, out _, out _, out _,
                                                     out _, out _, out _, out _, out var noAnchor)
            && noAnchor is null);

        // ---- 队标校验：同一座机场，两队看到相反的颜色 ----
        var airfields = new[]
        {
            new WtHud.Telemetry.MapPoint(0.20, 0.20, true, 0),
            new WtHud.Telemetry.MapPoint(0.80, 0.80, false, 0),
        };
        Check("team check accepts the same side",
            VerifyTeam(airfields, 0.20, 0.20, true) == WtHud.Telemetry.DataLink.TeamVerdict.Same);
        Check("team check rejects the other side",
            VerifyTeam(airfields, 0.20, 0.20, false) == WtHud.Telemetry.DataLink.TeamVerdict.Other);
        Check("team check blocks an airfield it cannot find",
            VerifyTeam(airfields, 0.50, 0.50, true) == WtHud.Telemetry.DataLink.TeamVerdict.Other);
        Check("team check with no airfields is unknown",
            VerifyTeam(Array.Empty<WtHud.Telemetry.MapPoint>(), 0.2, 0.2, true)
            == WtHud.Telemetry.DataLink.TeamVerdict.Unknown);
        // 选锚点时只认友军机场、且不限距离：僚机飞在敌方机场旁边也不会锚错
        Check("anchor selection prefers a friendly field anywhere",
            TryNearestAirfield(airfields, 0.79, 0.79, out var picked, friendlyOnly: true, tolerance: 2.0)
            && Math.Abs(picked.X - 0.20) < 1e-9 && picked.Friendly);

        // 丢包决策：只有明确判成异队才丢，老包/不可判一律放行
        var anchorSame = new WtHud.Telemetry.DataLink.TeamAnchor(0.2, 0.2, true);
        var anchorOther = new WtHud.Telemetry.DataLink.TeamAnchor(0.8, 0.8, true);
        Check("anchor for the same side is kept",
            !WtHud.Telemetry.DataLink.RejectsAnchor(anchorSame, (x, y, f) => VerifyTeam(airfields, x, y, f)));
        Check("anchor for the other side is dropped",
            WtHud.Telemetry.DataLink.RejectsAnchor(anchorOther, (x, y, f) => VerifyTeam(airfields, x, y, f)));
        Check("packet without an anchor is never dropped",
            !WtHud.Telemetry.DataLink.RejectsAnchor(null, (_, _, _) => WtHud.Telemetry.DataLink.TeamVerdict.Other));
        Check("no checker means no filtering",
            !WtHud.Telemetry.DataLink.RejectsAnchor(anchorOther, null));

        // ---- 站位状态判定：固定门槛（水平 15 / 高度 10 m），长机只看到位/未到位 ----
        var wc = new HudConfig { FormationAlignDeg = 5 };
        Check("200 m over a 400 m slot is off station",
            WingStateFrom(200, 0, false, 0, wc) == WtHud.Telemetry.DataLink.WingState.OffStation);
        Check("10 m over is in position",
            WingStateFrom(10, 0, false, 0, wc) == WtHud.Telemetry.DataLink.WingState.InPosition);
        Check("200 m short is off station",
            WingStateFrom(-200, 0, false, 0, wc) == WtHud.Telemetry.DataLink.WingState.OffStation);
        Check("close but 20 deg off is off-station",
            WingStateFrom(10, 0, false, 20, wc) == WtHud.Telemetry.DataLink.WingState.OffStation);
        Check("close and 5 deg off is in position",
            WingStateFrom(10, 0, false, 5, wc) == WtHud.Telemetry.DataLink.WingState.InPosition);
        Check("vertical error beyond 10 m is off station",
            WingStateFrom(10, 25, true, 0, wc) == WtHud.Telemetry.DataLink.WingState.OffStation);
        Check("missing vertical data does not fail the station",
            WingStateFrom(10, 99, false, 0, wc) == WtHud.Telemetry.DataLink.WingState.InPosition);

        // ---- 长机侧：谁掉队，按偏离量从大到小 ----
        var nrOk = new WtHud.Telemetry.DataLink.LinkNode(11, 3000, 0, 0, 0, 0.5, 0.5, 0,
            0, WtHud.Telemetry.DataLink.LinkRole.Wing, 5,
            WtHud.Telemetry.DataLink.WingState.InPosition, 0, 0);
        var nrMid = new WtHud.Telemetry.DataLink.LinkNode(22, 3000, 0, 0, 0, 0.5, 0.5, 0,
            0, WtHud.Telemetry.DataLink.LinkRole.Wing, 5,
            WtHud.Telemetry.DataLink.WingState.Behind, 1, 320);
        var nrBad = new WtHud.Telemetry.DataLink.LinkNode(33, 3000, 0, 0, 0, 0.5, 0.5, 0,
            0, WtHud.Telemetry.DataLink.LinkRole.Wing, 5,
            WtHud.Telemetry.DataLink.WingState.Behind, 2, 880);
        var reports = WingReports(new[] { nrOk, nrMid, nrBad });
        Check("reports skip in-position wings", reports.Count == 2);
        Check("worst offender comes first", reports[0].Id == 33);
        Check("empty node list has no reports", WingReports(null).Count == 0);
        Check("wing label uses the slot", WingLabel(nrBad) == "W3");
        Check("wing label falls back to id",
            WingLabel(new WtHud.Telemetry.DataLink.LinkNode(424242, 0, 0, 0, 0, null, null, 0,
                0, WtHud.Telemetry.DataLink.LinkRole.Wing, 0,
                WtHud.Telemetry.DataLink.WingState.Behind, -1, 100)) == "#424242");

        // ---- 两条编队路径：几何算得一样，缺坐标时明确降级 ----
        var relEast = FormationResolver.Relative(0.5, 0.5, 0.6, 0.5, 100000, 100000, false, 90);
        Check("relative east: 10 km, zero offset",
            Math.Abs(relEast.RangeM - 10000) < 1 && Math.Abs(relEast.RelBearingDeg) < 0.01);
        var relNorth = FormationResolver.Relative(0.5, 0.5, 0.5, 0.6, 100000, 100000, false, 0);
        Check("relative north: 10 km, zero offset",
            Math.Abs(relNorth.RangeM - 10000) < 1 && Math.Abs(relNorth.RelBearingDeg) < 0.01);
        var relWest = FormationResolver.Relative(0.5, 0.5, 0.4, 0.5, 100000, 100000, false, 0);
        Check("relative west reads -90", Math.Abs(relWest.RelBearingDeg + 90) < 0.01);
        Check("normalize wraps 190 to -170", Math.Abs(FormationResolver.Normalize(190) + 170) < 1e-9);
        Check("normalize keeps 180", Math.Abs(FormationResolver.Normalize(180) - 180) < 1e-9);

        var linkWithPos = new WtHud.Telemetry.DataLink.LinkNode(77, 3000, 0, 90, 0, 0.6, 0.5, 0,
            0, WtHud.Telemetry.DataLink.LinkRole.Lead, 3);
        var tLink = FormationResolver.ByLink(linkWithPos, 0.5, 0.5, 100000, 100000, false, 90);
        Check("link target keeps horizontal when own position exists",
            tLink.Source == FormationSource.Link && tLink.HasHorizontal && tLink.RangeM > 9000);
        var tNoSelf = FormationResolver.ByLink(linkWithPos, null, null, 100000, 100000, false, 90);
        Check("link target degrades without own position",
            tNoSelf.Source == FormationSource.Link && !tNoSelf.HasHorizontal);
        var linkNoPos = new WtHud.Telemetry.DataLink.LinkNode(78, 3000, 0, 90, 0, null, null, 0,
            0, WtHud.Telemetry.DataLink.LinkRole.Lead, 3);
        Check("link target degrades when the lead sends no coordinates",
            !FormationResolver.ByLink(linkNoPos, 0.5, 0.5, 100000, 100000, false, 0).HasHorizontal);
        var tMap = FormationResolver.ByMap(400, 12);
        Check("map target passes values through",
            tMap.Source == FormationSource.Map && tMap.HasHorizontal
            && tMap.RangeM == 400 && tMap.RelBearingDeg == 12);

        // ---- 只跟地图可见：地图上没有这架友机就不给水平引导 ----
        var mapFr = new List<WtHud.Hud.FriendlyContact> { new(10, 400, "Fighter") };
        Check("map visibility matches range and bearing",
            WtHud.Hud.FormationResolver.VisibleOnMap(mapFr, 430, 12));
        Check("map visibility rejects an unshown lead",
            !WtHud.Hud.FormationResolver.VisibleOnMap(mapFr, 1200, 12));
        Check("map visibility rejects an empty list",
            !WtHud.Hud.FormationResolver.VisibleOnMap(
                Array.Empty<WtHud.Hud.FriendlyContact>(), 400, 10));
        Check("map visibility tolerance is bounded",
            !WtHud.Hud.FormationResolver.VisibleOnMap(mapFr, 400, 40));
        // ★ 实测反馈：两机贴在一起时提示一直闪。原因是判据只有固定角度（40 m 处 25° = 17 m），
        //   而 4 Hz 报文在 250 m/s 时就漂 60 m —— 近距离必然在边界上抖。
        Check("map visibility holds at close range even without a map icon",
            WtHud.Hud.FormationResolver.VisibleOnMap(
                Array.Empty<WtHud.Hud.FriendlyContact>(), 150, 10));
        var mapClose = new List<WtHud.Hud.FriendlyContact> { new(40, 60, "Fighter") };
        Check("map visibility tolerates close-range bearing jitter",
            WtHud.Hud.FormationResolver.VisibleOnMap(mapClose, 55, 5));
        var mapNear = new List<WtHud.Hud.FriendlyContact> { new(30, 210, "Fighter") };
        Check("map visibility uses metres, not a fixed 25 degrees",
            WtHud.Hud.FormationResolver.VisibleOnMap(mapNear, 210, 0));
        Check("map visibility still rejects a hidden lead when another wingman is near",
            !WtHud.Hud.FormationResolver.VisibleOnMap(
                new List<WtHud.Hud.FriendlyContact> { new(0, 400, "Fighter") }, 1200, 0));

        // 迟滞：命中后 0.8 s 内判不到也算可见，过了才放掉（压住边界闪烁）
        bool latch = false;
        double hitAt = double.NegativeInfinity;
        Check("map latch starts hidden",
            !WtHud.Hud.FormationResolver.LatchVisible(false, ref latch, ref hitAt, 0));
        Check("map latch holds through a miss",
            WtHud.Hud.FormationResolver.LatchVisible(true, ref latch, ref hitAt, 1.0)
            && WtHud.Hud.FormationResolver.LatchVisible(false, ref latch, ref hitAt, 1.5));
        Check("map latch releases after the hold window",
            !WtHud.Hud.FormationResolver.LatchVisible(false, ref latch, ref hitAt, 1.9));

        // ---- 延迟外推：链路一包比本机地图旧 250 ms，年龄差会直接变成距离误差 ----
        const double mapSize = 65000;
        double vEast = 500 / 3.6;                        // 500 km/h 向东
        double leadX = 0.5 + 400 / mapSize, leadY = 0.5;  // 长机在正东 400 m
        double staleLeadX = leadX - vEast * 0.25 / mapSize;   // 那一包是 250 ms 之前的

        var (rawRangeM, _) = WtHud.Hud.FormationResolver.Relative(
            0.5, 0.5, staleLeadX, leadY, mapSize, mapSize, false, 90);
        Check("one stale packet reads as a shorter range", Math.Abs(rawRangeM - 365) < 1.5);

        var (fixedX, fixedY) = WtHud.Hud.FormationResolver.Advance(
            staleLeadX, leadY, vEast / mapSize, 0, 0.25);
        var (fixedRangeM, _) = WtHud.Hud.FormationResolver.Relative(
            0.5, 0.5, fixedX, fixedY, mapSize, mapSize, false, 90);
        Check("advancing recovers the true range", Math.Abs(fixedRangeM - 400) < 0.5);

        // 没有年龄 / 没有速度（第一包）都不能动位置；外推封顶 1 s
        var (sameX, sameY) = WtHud.Hud.FormationResolver.Advance(0.5, 0.5, 1, 1, 0);
        Check("advance without age is a no-op", sameX == 0.5 && sameY == 0.5);
        var (noVelX, _) = WtHud.Hud.FormationResolver.Advance(0.5, 0.5, 0, 0, 0.25);
        Check("advance without velocity is a no-op", noVelX == 0.5);
        var (cappedX, _) = WtHud.Hud.FormationResolver.Advance(0.5, 0.5, 0.001, 0, 5.0);
        Check("advance caps at one second", Math.Abs(cappedX - 0.501) < 1e-9);
        var (nanX, _) = WtHud.Hud.FormationResolver.Advance(0.5, 0.5, double.NaN, 0, 0.25);
        Check("advance ignores a non-finite velocity", nanX == 0.5);

        // ---- 角色行：读推导值、只在角色变化时套队形 ----
        var roleCfg = new HudConfig { LeadMode = false, FormationSlot = 0 };
        roleCfg.FormationAssist = false;
        roleCfg.DataLinkEnabled = false;
        WtHud.UI.Mfd.MfdPages.SetRole(roleCfg, 2);                 // 僚机#2
        Check("role writes wing identity",
            !roleCfg.LeadMode && roleCfg.FormationSlot == 1);
        Check("role arms assist and the link",
            roleCfg.FormationAssist && roleCfg.DataLinkEnabled);
        Check("role applies the echelon preset for that number",
            roleCfg.FormationShape == WtHud.Hud.FormationGeometry.ShapeEchelon
            && Math.Abs(roleCfg.FormationWingOffsetM + 500) < 0.1
            && Math.Abs(roleCfg.FormationStationBackM - 900) < 0.1
            && Math.Abs(roleCfg.FormationUpM - 50) < 0.1);

        // 手改过之后重复点同一个角色：不能把手改重置成标准队形
        roleCfg.FormationWingOffsetM = 640;
        roleCfg.FormationShape = WtHud.Hud.FormationGeometry.ShapeCustom;
        WtHud.UI.Mfd.MfdPages.SetRole(roleCfg, 2);
        Check("re-selecting the same role keeps hand edits",
            Math.Abs(roleCfg.FormationWingOffsetM - 640) < 0.1);

        // 切长机：身份变了，但队形一个数都不许动
        double backBefore = roleCfg.FormationStationBackM;
        WtHud.UI.Mfd.MfdPages.SetRole(roleCfg, 0);
        Check("lead role leaves the formation alone",
            roleCfg.LeadMode && Math.Abs(roleCfg.FormationStationBackM - backBefore) < 0.1
            && Math.Abs(roleCfg.FormationWingOffsetM - 640) < 0.1);
        Check("role index reads back from the two fields",
            WtHud.UI.Mfd.MfdPages.RoleIndex(roleCfg) == 0);

        // ---- 判定余量：固定门槛 vs 链路一拍（只做参考，不再有 ✗）----
        var marginCfg = new HudConfig
        {
            FormationShape = WtHud.Hud.FormationGeometry.ShapeCustom,
            FormationStationBackM = 400,
        };
        string marginOk = WtHud.UI.Mfd.MfdPages.MarginText(marginCfg, 35);
        Check("margin shows only the link latency",
            marginOk.Contains("35") && !marginOk.Contains("✗"));

        // ---- 配置包：往返、清洗、应用范围 ----
        var profCfg = new HudConfig
        {
            LeadMode = false, FormationSlot = 1,
            FormationShape = WtHud.Hud.FormationGeometry.ShapeEchelon,
            FormationWingSide = -1, FormationWingOffsetM = 500, FormationStationBackM = 900,
            FormationUpM = 50, FormationDonePct = 8, FormationDoneHoldS = 2.5, FormationDropPct = 25,
            FormationMapOnly = false, FormationAssist = true, LeadIcon = "Fighter",
        };
        var prof = WtHud.Hud.FormationProfile.From(profCfg);
        string packet = WtHud.Telemetry.ConfigPacket.Build(prof, "48213", "老|阳", "f-4s", 0.31, 0.42, true);
        Check("config packet round-trips",
            WtHud.Telemetry.ConfigPacket.TryParse(packet, out var parsed)
            && parsed.NodeId == "48213" && parsed.Name == "老阳"      // 分隔符被清洗
            && parsed.Type == "f-4s"
            && parsed.Profile.Slot == 1 && parsed.Profile.Side == -1
            && Math.Abs(parsed.Profile.BackM - 900) < 0.001
            && Math.Abs(parsed.Profile.DonePct - 8) < 0.001
            && parsed.Profile.MapOnly == false && parsed.Profile.Assist
            && parsed.Profile.LeadIcon == "Fighter"
            && parsed.HasAnchor && Math.Abs(parsed.AnchorXn - 0.31) < 1e-6 && parsed.AnchorFriendly);
        Check("config packet rejects junk",
            !WtHud.Telemetry.ConfigPacket.TryParse("hello", out _)
            && !WtHud.Telemetry.ConfigPacket.TryParse("CFG0|1|2", out _));

        var applyTo = new HudConfig
        {
            FormationShape = WtHud.Hud.FormationGeometry.ShapeCustom,
            FormationWingOffsetM = 150, FormationStationBackM = 400,
        };
        parsed.Profile.ApplyTo(applyTo);
        Check("config apply writes the numbers",
            Math.Abs(applyTo.FormationWingOffsetM + 500) < 0.001
            && Math.Abs(applyTo.FormationStationBackM - 900) < 0.001
            && applyTo.FormationShape == WtHud.Hud.FormationGeometry.ShapeEchelon
            && applyTo.FormationSlot == 1);
        Check("config apply snapshots the old custom values",
            applyTo.FormationCustomSet && Math.Abs(applyTo.FormationCustomWingOffsetM - 150) < 0.001);
        Check("config diff is empty right after applying",
            WtHud.UI.Mfd.MfdPages.DiffKeys(applyTo, parsed.Profile).Count == 0);

        // 长机发来的配置不能把僚机的编号顶掉
        var leadProf = parsed.Profile with { SenderLead = true, Slot = 0 };
        var wingCfg = new HudConfig
        {
            FormationShape = WtHud.Hud.FormationGeometry.ShapeCustom, FormationSlot = 2,
        };
        leadProf.ApplyTo(wingCfg);
        Check("a lead profile does not overwrite the wing number", wingCfg.FormationSlot == 2);

        // 配置包走独立端口：对端地址只说明机器，端口固定 48018
        var cfgTargets = WtHud.Telemetry.ConfigLink.ResolveTargets(new[] { "192.168.1.7:48017" });
        Check("config targets switch to the config port",
            cfgTargets.Length == 1 && cfgTargets[0].Port == WtHud.Telemetry.ConfigPacket.Port);
        var cfgBroadcast = WtHud.Telemetry.ConfigLink.ResolveTargets(Array.Empty<string>());
        Check("config targets fall back to broadcast",
            cfgBroadcast.Length == 1 && cfgBroadcast[0].Address.Equals(System.Net.IPAddress.Broadcast));

        // ---- 动态页不进缓存（0.4.36）：摘要实时算、内容被冻住，两者会互相矛盾 ----
        var dlModule = WtHud.UI.Mfd.MfdPages.Build().First(p => p.MenuKey == "page.datalink");
        var cfgMenuPage = dlModule.Items.First(i => i.LabelKey == "row.cfgMenu").SubPage!();
        Check("config menu is a normal cached page", !cfgMenuPage.NoCache);
        var inboxPage = cfgMenuPage.Items.First(i => i.LabelKey == "row.cfgInbox").SubPage!();
        Check("config inbox rebuilds on every entry", inboxPage.NoCache);
        var confirmOffer = new WtHud.Telemetry.ConfigOffer
        {
            Address = "192.168.1.7", NodeId = "48213", Name = "test", Type = "F-4S",
            Profile = prof, HasAnchor = true, TeamVerified = true,
        };
        Check("config confirm rebuilds on every entry",
            WtHud.UI.Mfd.MfdPages.ConfigConfirmPage(confirmOffer).NoCache);

        // ---- 角色不再顺手把界面切成极简：两个概念一个开关是 0.4.35 之前的事 ----
        var roleLeadCfg = new HudConfig { LeadMode = true, FormationOnly = false };
        WtHud.UI.Mfd.MfdPages.SetRole(roleLeadCfg, 1);
        Check("role arms the assist but leaves the layout alone",
            roleLeadCfg.FormationAssist && !roleLeadCfg.FormationOnly);

        // ---- 「只显示编队」只在编队辅助打开时生效（辅助是总开关）----
        var fo = new HudConfig { FormationAssist = false, FormationOnly = true };
        Check("formation-only is inert while the assist is off", !EffectiveFormationOnly(fo));
        fo.FormationAssist = true;
        Check("formation-only applies once the assist is on", EffectiveFormationOnly(fo));
        fo.FormationOnly = false;
        Check("formation-only stays off when unchecked", !EffectiveFormationOnly(fo));
        fo.FormationAssist = false;
        fo.FormationOnly = true;   // 值保留，但不生效
        Check("formation-only keeps the stored value while inert",
            fo.FormationOnly && !EffectiveFormationOnly(fo));

        // ---- 间距也要进差异表：两个预设的四个数值碰巧相同时，只有间距不同 ----
        var spaceCfg = new HudConfig
        {
            FormationShape = WtHud.Hud.FormationGeometry.ShapeEchelon,
            FormationWingOffsetM = 500, FormationStationBackM = 900, FormationUpM = 50,
        };
        WtHud.Hud.FormationGeometry.SetSpacing(spaceCfg, WtHud.Hud.FormationGeometry.ShapeEchelon, 450);
        var spaceProf = WtHud.Hud.FormationProfile.From(spaceCfg);
        Check("same spacing reports no change",
            WtHud.UI.Mfd.MfdPages.DiffKeys(spaceCfg, spaceProf).Count == 0);
        Check("a different spacing is reported",
            WtHud.UI.Mfd.MfdPages.DiffKeys(spaceCfg, spaceProf with { SpacingM = 700 })
                .SequenceEqual(new[] { "row.fSpacing" }));

        // ---- 保存：原子写、失败要能报出来 ----
        string saveDir = Path.Combine(Path.GetTempPath(), "wthud-save-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(saveDir);
        string savePath = Path.Combine(saveDir, "hud-config.json");
        var saveCfg = new HudConfig { FormationStationBackM = 425 };
        var firstSave = saveCfg.SaveTo(savePath);
        Check("config save succeeds and leaves no temp file",
            firstSave.Ok && File.Exists(savePath) && !File.Exists(savePath + ".tmp"));
        saveCfg.FormationStationBackM = 640;
        var secondSave = saveCfg.SaveTo(savePath);
        Check("a second save replaces the file",
            secondSave.Ok && File.ReadAllText(savePath).Contains("640")
            && !File.Exists(savePath + ".tmp"));
        var badSave = saveCfg.SaveTo(Path.Combine(saveDir, "no-such-dir", "hud-config.json"));
        Check("a failed save reports instead of throwing",
            !badSave.Ok && badSave.Error != HudConfig.SaveError.None);

        // 单位开关：能存能读；老配置没有这两个键时必须还是公制
        saveCfg.SpeedUnit = 1;
        saveCfg.LengthUnit = 1;
        var unitSave = saveCfg.SaveTo(savePath);
        var reloadedCfg = System.Text.Json.JsonSerializer.Deserialize<HudConfig>(File.ReadAllText(savePath));
        Check("unit switches survive a save/load round trip",
            unitSave.Ok && reloadedCfg is { SpeedUnit: 1, LengthUnit: 1 }
            && reloadedCfg.SpeedUnits == SpeedUnit.Knots && reloadedCfg.LengthUnits == LengthUnit.Imperial);
        var legacyCfg = System.Text.Json.JsonSerializer.Deserialize<HudConfig>("{\"formationKp\":0.05}");
        Check("a legacy config without unit keys stays metric",
            legacyCfg is { SpeedUnit: 0, LengthUnit: 0 }
            && legacyCfg.SpeedUnits == SpeedUnit.Kmh && legacyCfg.LengthUnits == LengthUnit.Metric);

        // ---- 数据链开关：运行中改不了，值列必须说出来 ----
        Check("a matching link switch reads plain",
            WtHud.Program.DataLinkStateText(new HudConfig { DataLinkEnabled = false })
            == WtHud.UI.L10n.Get(WtHud.UI.LangScope.Screen, "off"));
        Check("a pending link switch says restart is needed",
            WtHud.Program.DataLinkStateText(new HudConfig { DataLinkEnabled = true })
                .Contains(WtHud.UI.L10n.Get(WtHud.UI.LangScope.Screen, "val.needRestart")));
        try { Directory.Delete(saveDir, true); } catch { }

        // ---- 长机僚机表：按槽位排序、含「数据错误」行、状态词带数字 ----
        var wt1 = new WtHud.Telemetry.DataLink.LinkNode(11, 3000, 0, 0, 0, null, null, 0,
            0, WtHud.Telemetry.DataLink.LinkRole.Wing, 5,
            WtHud.Telemetry.DataLink.WingState.Behind, 2, 480);
        var wt2 = new WtHud.Telemetry.DataLink.LinkNode(22, 3000, 0, 0, 0, null, null, 0,
            0, WtHud.Telemetry.DataLink.LinkRole.Wing, 5,
            WtHud.Telemetry.DataLink.WingState.InPosition, 0, 0);
        var wt3 = new WtHud.Telemetry.DataLink.LinkNode(33, 3000, 0, 0, 0, null, null, 0,
            0, WtHud.Telemetry.DataLink.LinkRole.Lead, 5,
            WtHud.Telemetry.DataLink.WingState.Unknown, -1, 0);
        // 在编队里、但没有坐标/判定：这一行必须还在，状态写「数据错误」
        var wt4 = new WtHud.Telemetry.DataLink.LinkNode(44, 3000, 0, 0, 0, null, null, 0,
            0, WtHud.Telemetry.DataLink.LinkRole.Wing, 5,
            WtHud.Telemetry.DataLink.WingState.Unknown, 3, 0);
        var tableRows = WingTable(new[] { wt1, wt2, wt3 });
        Check("wing table keeps only reporting wings", tableRows.Count == 2);
        Check("wing table sorts by slot", tableRows[0].Id == 22 && tableRows[1].Id == 11);
        Check("wing table tolerates null", WingTable(null).Count == 0);
        Check("data-error wing stays in the table",
            WingTable(new[] { wt1, wt2, wt3, wt4 }).Count == 3);
        Check("state text is binary: behind reads not-set",
            WingStateText(wt1) == WtHud.UI.L10n.Get(WtHud.UI.LangScope.Alerts, "guide.wing.notOk"));
        Check("state text says on station",
            WingStateText(wt2) == WtHud.UI.L10n.Get(WtHud.UI.LangScope.Alerts, "guide.wing.ok"));
        Check("unknown state also reads not-set",
            WingStateText(wt3) == WtHud.UI.L10n.Get(WtHud.UI.LangScope.Alerts, "guide.wing.notOk"));

        // ---- 主状态判定：数据错误/掉线不参与完整性，但没人判定时要说真话 ----
        Check("data-error wing does not break completeness",
            WingVerdict(new[] { wt2, wt4 }) == LeadWingVerdict.Complete);
        Check("all data-error is reported as data error",
            WingVerdict(new[] { wt4 }) == LeadWingVerdict.DataError);
        Check("a lagging wing still breaks completeness",
            WingVerdict(new[] { wt1, wt2 }) == LeadWingVerdict.Incomplete);
        Check("empty table cannot claim completeness",
            WingVerdict(null) == LeadWingVerdict.DataError);

        // 掉线：3 s 收不到包的那架要留在表里，状态从「到位」变成「掉线 12s」
        var wtOff = new WtHud.Telemetry.DataLink.LinkNode(55, 3000, 0, 0, 0, null, null, 12_000,
            0, WtHud.Telemetry.DataLink.LinkRole.Wing, 9,
            WtHud.Telemetry.DataLink.WingState.InPosition, 1, 0);
        Check("offline wing keeps its slot", WingTable(new[] { wt2, wtOff }).Count == 2);
        Check("offline wing also reads not-set",
            WingStateText(wtOff) == WtHud.UI.L10n.Get(WtHud.UI.LangScope.Alerts, "guide.wing.notOk"));
        Check("offline does not break completeness",
            WingVerdict(new[] { wt2, wtOff }) == LeadWingVerdict.Complete);
        Check("nobody judged and one offline says offline",
            WingVerdict(new[] { wtOff }) == LeadWingVerdict.Offline);
        Check("offline outranks data error when nobody judged",
            WingVerdict(new[] { wtOff, wt4 }) == LeadWingVerdict.Offline);

        // ---- 两家长机：只列跟我的那架（0 = 没指定，当"可能是我的人"留下）----
        var wtMine = wt4 with { LeadId = 555 };
        var wtOther = wt4 with { LeadId = 999 };
        Check("wing that follows another lead is filtered out", !IsMyWing(wtOther, 555));
        Check("wing that names me is kept", IsMyWing(wtMine, 555));
        Check("wing with no lead id is kept", IsMyWing(wt4, 555));
        Check("wing table drops the other formation",
            WingTable(new[] { wtMine, wtOther }, 555).Count == 1);
        Check("wing table keeps both when my id is unknown",
            WingTable(new[] { wtMine, wtOther }).Count == 2);

        // ---- 表不设行数上限：截断等于静默少报（四人以上 / 带数据错误行时正好踩到）----
        var leadOpt = new HudOptions { LeadStatusMain = "X", FormationOnly = true };
        for (int i = 0; i < 6; i++) leadOpt.LeadWingRows.Add(("W" + (i + 1), "到位", false));
        var leadPrims = new HudGeometry(leadOpt, new HudCalibration { VerticalFovDeg = 45 })
            .Build(new TelemetrySnapshot { Valid = true, InFlight = true }, default, 1920, 1080);
        int drawnLabels = leadPrims.Count(p => p.Text is "W1" or "W2" or "W3" or "W4" or "W5" or "W6");
        int drawnStates = leadPrims.Count(p => p.Text == "到位");
        Check("wing table draws every row", drawnLabels == 6 && drawnStates == 6);

        // ---- 站位偏差：站在槽位上指向角为 0，横向偏出去必须明显大于容差 ----
        Check("aim zero when parked in the slot", Math.Abs(WingAimDeg(180, 400, 0, 0, 400)) < 1.0);
        Check("aim grows when offset sideways", Math.Abs(WingAimDeg(180, 400, 0, 50, 400)) > 5.0);

        // ---- 远距例外：爬升阶段的距离行只看「够不够远」，门槛 0 = 关掉 ----
        Check("far range hidden just under gate", !RevealRangeWhileClimbing(1999.9, 2000));
        Check("far range shown at gate", RevealRangeWhileClimbing(2000, 2000));
        Check("far range shown beyond gate", RevealRangeWhileClimbing(5200, 2000));
        // ★ 0 = 任何距离都显示（距离恒 ≥ 0，门槛等于没有）；负数才是关闭
        Check("zero gate shows the range at any distance",
            RevealRangeWhileClimbing(1, 0) && RevealRangeWhileClimbing(99999, 0));
        Check("negative gate hides the range", !RevealRangeWhileClimbing(99999, -1));
        // 「只显示爬升率」默认关：爬升阶段照常给全套横向引导
        Check("climb-rate-only is off by default", !new HudConfig().FormationVerticalFirst);
        Check("climb-rate-only needs the switch",
            !VerticalFirstActive(new HudConfig(), true)
            && VerticalFirstActive(new HudConfig { FormationVerticalFirst = true }, true)
            && !VerticalFirstActive(new HudConfig { FormationVerticalFirst = true }, false));

        Check("turn assist off stays off",
            AdvanceTurnAssist(st, 9.0, 1.0).Stage == TurnAssistStage.Off);
        st = new TurnAssistState(TurnAssistStage.Arming, 0, -1);
        Check("arming needs a real turn", AdvanceTurnAssist(st, 0.8, 1.0).Stage == TurnAssistStage.Arming);
        var locked = AdvanceTurnAssist(st, 2.0, 1.0);
        Check("arming latches direction", locked.Stage == TurnAssistStage.Active && locked.Dir == 1);
        // 反向 0.5 s 不重锁，1.1 s 才重锁
        var rev1 = AdvanceTurnAssist(locked, -3.0, 10.0);
        Check("reversal records start", rev1.Dir == 1 && Math.Abs(rev1.ReverseSince - 10.0) < 1e-9);
        var rev2 = AdvanceTurnAssist(rev1, -3.0, 10.5);
        Check("reversal under 1s keeps direction", rev2.Dir == 1);
        var rev3 = AdvanceTurnAssist(rev2, -3.0, 11.1);
        Check("reversal over 1s relatches", rev3.Dir == -1 && rev3.ReverseSince < 0);
        // 反向中断就清零，不累计
        var cancel = AdvanceTurnAssist(rev1, 0.2, 10.4);
        Check("reversal cancelled resets timer", cancel.ReverseSince < 0 && cancel.Dir == 1);

        Check("inside turn right/right", IsInsideTurn(+1, +10));
        Check("outside turn right/left", !IsInsideTurn(-1, +10));
        Check("inside turn left/left", IsInsideTurn(-1, -10));
        Check("outside turn left/right", !IsInsideTurn(+1, -10));
        Check("C unset side keeps legacy lead",
            Math.Abs(FormationLeadAheadDeg(10, 400, 600, 45, 0) - 24.77) < 0.1);
        Check("C legacy lead mirrors turn direction",
            Math.Abs(FormationLeadAheadDeg(-10, 400, 600, 45, 0)
                     + FormationLeadAheadDeg(10, 400, 600, 45, 0)) < 0.1);
        Check("C station drops lead inner", FormationLeadAheadDeg(10, 400, 600, 45, +1) == 0);
        Check("C station drops lead outer", FormationLeadAheadDeg(10, 400, 600, 45, -1) == 0);
        Check("C station drops lead both turns", FormationLeadAheadDeg(-10, 400, 600, 45, +1) == 0);

        // ---- 僚机速度前馈：|ω|·(r_w−ρ)，外圈加速 / 内圈减速 / 上下限 ----
        Check("feed straight is zero", FormationFeedKmh(0, 400, 600, +1, -30, 0, 0.8, 1.3) == 0);
        Check("feed center wing is zero", FormationFeedKmh(10, 400, 600, 0, -30, 0, 0.8, 1.3) == 0);
        Check("feed outer wing accelerates", FormationFeedKmh(10, 400, 600, -1, 30, 0, 0.8, 1.3) > 0);
        Check("feed inner wing decelerates", FormationFeedKmh(10, 400, 600, +1, -30, 0, 0.8, 1.3) < 0);
        Check("feed mirrors turn direction",
            Math.Abs(FormationFeedKmh(-10, 400, 600, +1, -30, 0, 0.8, 1.3)
                     - FormationFeedKmh(10, 400, 600, -1, 30, 0, 0.8, 1.3)) < 1e-9);
        Check("feed clamped by max ratio",
            FormationFeedKmh(20, 1500, 600, -1, 30, 0, 0.8, 1.3) <= 600 * 0.3 + 1e-9);

        // ---- 数据链报文：新格式回环 + 老格式兼容 ----
        string wire = WtHud.Telemetry.DataLink.BuildPayload(123456, 1000, -2.5, 359.6, -12.34);
        Check("datalink payload shape", wire == "WTDL2|123456|1000|-25|0|-123");
        Check("datalink roundtrip",
            WtHud.Telemetry.DataLink.TryParsePayload(wire, out var dlId, out var dlAlt, out var dlVy,
                                                     out var dlTurn, out var dlHdg)
            && dlId == 123456 && dlAlt == 1000
            && Math.Abs(dlVy - (-2.5)) < 0.01
            && dlTurn is double t && Math.Abs(t - (-12.3)) < 0.01
            && dlHdg is double h && Math.Abs(h - 0) < 0.01);
        // 老版本只发 4 段：高度照收，航向/转向率都给 null（上层退化为本地近似）
        Check("datalink legacy 4 fields",
            WtHud.Telemetry.DataLink.TryParsePayload("WTDL2|999999|5000|-10",
                out _, out var oldAlt, out _, out var oldTurn, out var oldHdg)
            && oldAlt == 5000 && oldTurn == null && oldHdg == null);
        Check("datalink heading parsed",
            WtHud.Telemetry.DataLink.TryParsePayload("WTDL2|1|1000|0|275|-123",
                out _, out _, out _, out _, out var hdg275)
            && hdg275 is double hp && Math.Abs(hp - 275) < 0.01);
        Check("datalink rejects wrong magic",
            !WtHud.Telemetry.DataLink.TryParsePayload("WTDL3|1|2|3", out _, out _, out _, out _, out _));
        Check("datalink rejects garbage",
            !WtHud.Telemetry.DataLink.TryParsePayload("WTDL2|abc|1|2", out _, out _, out _, out _, out _));

        // ---- 坐标段（2026-11-12 追加）：唯一用途是把数据链节点和 map_obj 里的友机认成同一架 ----
        string wirePos = WtHud.Telemetry.DataLink.BuildPayload(123456, 1000, -2.5, 359.6, -12.34, 0.48213, 0.51234);
        Check("datalink payload carries position", wirePos == "WTDL2|123456|1000|-25|0|-123|48213|51234");
        Check("datalink position roundtrip",
            WtHud.Telemetry.DataLink.TryParsePayload(wirePos, out _, out _, out _, out _, out _,
                                                     out var dlX, out var dlY)
            && dlX is double px2 && Math.Abs(px2 - 0.48213) < 1e-6
            && dlY is double py2 && Math.Abs(py2 - 0.51234) < 1e-6);
        // 不带坐标时仍是 6 段：老读端只取前 6 段，所以这次扩展不需要两边同时升级
        Check("datalink without position stays 6 fields",
            WtHud.Telemetry.DataLink.BuildPayload(1, 100, 0, 0, 0, null, null).Split('|').Length == 6);
        // 坐标段坏了只丢坐标，高度照收
        Check("datalink bad position keeps altitude",
            WtHud.Telemetry.DataLink.TryParsePayload("WTDL2|7|1234|0|90|0|abc|5",
                out _, out var badPosAlt, out _, out _, out _, out var badX, out _)
            && badPosAlt == 1234 && badX == null);
        // 越界坐标当无效：一个手滑的 999 不该把配对带到地图外面
        Check("datalink out-of-range position dropped",
            WtHud.Telemetry.DataLink.TryParsePayload("WTDL2|7|1234|0|90|0|999999|5",
                out _, out _, out _, out _, out _, out var oorX, out _)
            && oorX == null);

        // ---- 单播目标：跨网段/内网穿透必须填，广播出不了路由器 ----
        Check("peer ip:port",
            WtHud.Telemetry.DataLink.TryParsePeer("192.168.16.7:48017", out var epA)
            && epA.Address.ToString() == "192.168.16.7" && epA.Port == 48017);
        Check("peer defaults to datalink port",
            WtHud.Telemetry.DataLink.TryParsePeer("10.0.0.5", out var epB)
            && epB.Port == WtHud.Telemetry.DataLink.Port);
        Check("peer rejects hostname", !WtHud.Telemetry.DataLink.TryParsePeer("example.com:48017", out _));
        Check("peer rejects bad port", !WtHud.Telemetry.DataLink.TryParsePeer("10.0.0.5:70000", out _));

        // ---- IPv6 目标：方括号带端口、裸地址、坏输入 ----
        Check("peer bracketed ipv6 with port",
            WtHud.Telemetry.DataLink.TryParsePeer("[2001:db8::1]:48017", out var ep6)
            && ep6.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6
            && ep6.Port == 48017 && ep6.Address.ToString() == "2001:db8::1");
        Check("peer bare ipv6 keeps default port",
            WtHud.Telemetry.DataLink.TryParsePeer("::1", out var ep6b)
            && ep6b.Address.ToString() == "::1" && ep6b.Port == WtHud.Telemetry.DataLink.Port);
        Check("peer bare ipv6 with many colons",
            WtHud.Telemetry.DataLink.TryParsePeer("fd00:1234::55", out var ep6c)
            && ep6c.Port == WtHud.Telemetry.DataLink.Port);
        Check("peer rejects unclosed bracket",
            !WtHud.Telemetry.DataLink.TryParsePeer("[::1:48017", out _));
        Check("peer rejects bracket without colon",
            !WtHud.Telemetry.DataLink.TryParsePeer("[::1]48017", out _));

        // ---- 按键名解析：OEM 符号键（` ~ [ ] 等）以前落进默认分支，静默退回默认键 ----
        Check("vk tilde by symbol", WtHud.Input.KeyBinding.NameToVk("~") == 0xC0);
        Check("vk tilde by wpf name", WtHud.Input.KeyBinding.NameToVk("OEM3") == 0xC0);
        Check("vk tilde by winforms name", WtHud.Input.KeyBinding.NameToVk("OEMTILDE") == 0xC0);
        Check("vk backtick alias", WtHud.Input.KeyBinding.NameToVk("`") == 0xC0);
        Check("vk oem symbols",
            WtHud.Input.KeyBinding.NameToVk("[") == 0xDB
            && WtHud.Input.KeyBinding.NameToVk("]") == 0xDD
            && WtHud.Input.KeyBinding.NameToVk("/") == 0xBF
            && WtHud.Input.KeyBinding.NameToVk(";") == 0xBA
            && WtHud.Input.KeyBinding.NameToVk("'") == 0xDE
            && WtHud.Input.KeyBinding.NameToVk(",") == 0xBC
            && WtHud.Input.KeyBinding.NameToVk(".") == 0xBE
            && WtHud.Input.KeyBinding.NameToVk("-") == 0xBD
            && WtHud.Input.KeyBinding.NameToVk("=") == 0xBB
            && WtHud.Input.KeyBinding.NameToVk("\\") == 0xDC);
        var kbTilde = WtHud.Input.KeyBinding.Parse("~", 0x70, "F1");
        Check("parse tilde keeps vk",
            kbTilde.VirtualKey == 0xC0 && kbTilde.Text == "~" && !kbTilde.Shift);
        var kbShiftTilde = WtHud.Input.KeyBinding.Parse("SHIFT+~", 0x70, "F1");
        Check("parse shift+tilde", kbShiftTilde.VirtualKey == 0xC0 && kbShiftTilde.Shift);
        Check("old saved oem name still works",
            WtHud.Input.KeyBinding.Parse("OEMTILDE", 0x70, "F1").VirtualKey == 0xC0);
        Check("unknown key falls back",
            WtHud.Input.KeyBinding.Parse("NOPE", 0x70, "F1").VirtualKey == 0x70);

        // ---- 1.0.0 keybinding overhaul: explicit empty, mouse buttons, fallback modifiers ----
        var kbCleared = WtHud.Input.KeyBinding.Parse("", 0x79, "F10");
        Check("keybinding: explicit empty is unbound, not fallback",
            kbCleared.VirtualKey == 0 && kbCleared.Text == "" && kbCleared.IsEmpty && !kbCleared.IsDown());
        var kbNullDefault = WtHud.Input.KeyBinding.Parse(null, 0x79, "F10");
        Check("keybinding: null still uses default", kbNullDefault.VirtualKey == 0x79 && kbNullDefault.Text == "F10");
        var kbNullCombo = WtHud.Input.KeyBinding.Parse(null, 0x26, "CTRL+ALT+UP");
        Check("keybinding: null fallback keeps modifiers",
            kbNullCombo.VirtualKey == 0x26 && kbNullCombo.Ctrl && kbNullCombo.Alt && !kbNullCombo.Shift);
        Check("keybinding: mouse VKs MOUSE1..5",
            WtHud.Input.KeyBinding.Parse("MOUSE1", 0, "").VirtualKey == 0x01
            && WtHud.Input.KeyBinding.Parse("MOUSE2", 0, "").VirtualKey == 0x02
            && WtHud.Input.KeyBinding.Parse("MOUSE3", 0, "").VirtualKey == 0x04
            && WtHud.Input.KeyBinding.Parse("MOUSE4", 0, "").VirtualKey == 0x05
            && WtHud.Input.KeyBinding.Parse("MOUSE5", 0, "").VirtualKey == 0x06);
        var kbMouse = WtHud.Input.KeyBinding.Parse("CTRL+MOUSE4", 0, "");
        Check("keybinding: mouse modifiers + aliases + IsMouse",
            kbMouse.VirtualKey == 0x05 && kbMouse.Ctrl && kbMouse.IsMouse
            && WtHud.Input.KeyBinding.Parse("XBUTTON1", 0, "").VirtualKey == 0x05
            && WtHud.Input.KeyBinding.Parse("LMB", 0, "").VirtualKey == 0x01
            && WtHud.Input.KeyBinding.Parse("RMB", 0, "").SameAs(WtHud.Input.KeyBinding.Parse("MOUSE2", 0, ""))
            && !WtHud.Input.KeyBinding.Parse("A", 0, "").IsMouse);
        Check("keybinding: numpad/back/prior aliases",
            WtHud.Input.KeyBinding.NameToVk("NUM0") == 0x60
            && WtHud.Input.KeyBinding.NameToVk("NUMPAD9") == 0x69
            && WtHud.Input.KeyBinding.NameToVk("BACK") == 0x08
            && WtHud.Input.KeyBinding.NameToVk("PRIOR") == 0x21
            && WtHud.Input.KeyBinding.NameToVk("EQUALS") == 0xBB);
        var kbCfgModes = new HudConfig();
        var kbSlots = WtHud.Input.KeyConflicts.Slots(kbCfgModes);
        Check("keyconflicts: toggle/hold slot metadata defaults",
            kbSlots.Count >= 33
            && WtHud.Input.KeyConflicts.ModeOfField("ZoomKey") == "toggle"
            && WtHud.Input.KeyConflicts.ModeOfField("AimHoldKey") == "hold"
            && WtHud.Input.KeyConflicts.ModeOfField("MapKey") == "hold"
            && WtHud.Input.KeyConflicts.ModeOfField("MapToggleKey") == "toggle"
            && WtHud.Input.KeyConflicts.ModeOfField("ShowKey") == "toggle"
            && WtHud.Input.KeyConflicts.ModeOfField("HoldHideKey") == "hold"
            && WtHud.Input.KeyConflicts.ModeOfLabelKey("row.keyAimHold") == "hold"
            && WtHud.Input.KeyConflicts.FieldOfLabelKey("row.turnKey") == "FormationTurnAssistKey"
            && WtHud.Input.KeyConflicts.DefaultOfField("AimHoldKey") == "MOUSE2"
            && WtHud.Input.KeyConflicts.DefaultOfField("MapToggleKey") == ""
            && WtHud.Input.KeyConflicts.DefaultOfField("LayoutUpKey") == "CTRL+ALT+UP"
            && WtHud.Input.KeyConflicts.DefaultOfField("FovNarrowKey") == "CTRL+ALT+PGUP");
        Check("keyconflicts: default aim-hold MOUSE2 conflicts with another action",
            WtHud.Input.KeyConflicts.FindConflict(kbCfgModes, "ZoomKey", "MOUSE2") is { Field: "AimHoldKey" }
            && WtHud.Input.KeyConflicts.FindConflict(kbCfgModes, "MapToggleKey", "M") is { Field: "MapKey" }
            && WtHud.Input.KeyConflicts.FindConflict(kbCfgModes, "ScoreboardHoldKey", "TAB") is { Field: "ScoreboardKey" }
            && WtHud.Input.KeyConflicts.FindConflict(kbCfgModes, "ViewKey", "") is null);
        var kbAliasCfg = new HudConfig { ManLoopKey = "MOUSE4" };
        Check("keyconflicts: mouse aliases compare by VK",
            WtHud.Input.KeyConflicts.FindConflict(kbAliasCfg, "ViewKey", "XBUTTON1") is { Field: "ManLoopKey" });
        Check("keyconflicts: default config has no duplicate bindings",
            WtHud.Input.KeyConflicts.All(new HudConfig()).Count == 0);
        var kbBuiltLabels = WtHud.UI.Mfd.MfdPages.Build()
            .SelectMany(p => p.Items)
            .Where(i => i.Kind == WtHud.UI.Mfd.ItemKind.KeyBinding)
            .Select(i => i.LabelKey).ToList();
        Check("keyconflicts: every built KeyBinding row has metadata",
            kbBuiltLabels.Count >= 30
            && kbBuiltLabels.All(l => WtHud.Input.KeyConflicts.FieldOfLabelKey(l) is not null));

        // ---- 面板那一行文本 ↔ 配置里的列表（F1 数据链模块里直接改地址） ----
        string peerText = HudConfig.PeersToText(new[] { "172.16.5.23:48017", "10.0.0.5" });
        Check("peers to text", peerText == "172.16.5.23:48017, 10.0.0.5");
        Check("peers text roundtrip",
            HudConfig.TextToPeers(peerText) is var backPeers && backPeers.Count == 2
            && backPeers[0] == "172.16.5.23:48017" && backPeers[1] == "10.0.0.5");
        Check("peers text accepts comma semicolon space",
            HudConfig.TextToPeers("1.1.1.1:48017; 2.2.2.2  3.3.3.3").Count == 3);
        Check("peers text drops duplicates",
            HudConfig.TextToPeers("1.1.1.1, 1.1.1.1 ,  2.2.2.2").Count == 2);
        Check("empty peer text means broadcast", HudConfig.TextToPeers("   ").Count == 0);

        // 面板上「发送目标」那行文字：三种状态各一条，免得只有真机才看得出对不对
        Check("peer note broadcast", PeerNote(0, 0) == "broadcast");
        Check("peer note single target", PeerNote(1, 0) == "1 target(s)");
        Check("peer note mixed", PeerNote(2, 1) == "1 ok / 1 bad");

        // ---- 面板草稿必须是深拷贝 ----
        // _work = _cfg.Clone() 之后两者若共用集合，SettingsRouter.Set 的就地写会绕过 SAVE，
        // 表现为「没点保存也生效了」，而 CANCEL 只能靠快照兜。
        var cloneSrc = new HudConfig();
        cloneSrc.PerVehicleOverrides["f16"] = new Dictionary<string, double> { ["AoaWarnDeg"] = 18 };
        cloneSrc.DataLinkPeers.Add("1.1.1.1:48017");
        var cloneCopy = cloneSrc.Clone();
        cloneCopy.PerVehicleOverrides["f16"]["AoaWarnDeg"] = 99;
        cloneCopy.DataLinkPeers.Add("2.2.2.2:48017");
        Check("clone deep-copies overrides", cloneSrc.PerVehicleOverrides["f16"]["AoaWarnDeg"] == 18);
        Check("clone deep-copies peers", cloneSrc.DataLinkPeers.Count == 1);

        // 兜底：任何引用类型属性都不能与源共用实例 —— 将来加集合忘了处理，这条会先红
        var refProps = typeof(HudConfig).GetProperties()
            .Where(p => p.CanRead && p.PropertyType != typeof(string) && !p.PropertyType.IsValueType)
            .ToArray();
        Check("clone shares no reference property",
            refProps.Length > 0
            && refProps.All(p => !ReferenceEquals(p.GetValue(cloneSrc), p.GetValue(cloneCopy))));

        // ---- 双击判定：区域 + 索引一起比，跨区域不算连击 ----
        var hitMenu3 = ("menu", 3);
        Check("repeat ignores other zone",
            !WtHud.UI.Mfd.MfdFrameForm.IsRepeat(hitMenu3, "confirm", 3, 100, 400));
        Check("repeat needs same index",
            !WtHud.UI.Mfd.MfdFrameForm.IsRepeat(hitMenu3, "menu", 4, 100, 400));
        Check("repeat inside window",
            WtHud.UI.Mfd.MfdFrameForm.IsRepeat(hitMenu3, "menu", 3, 100, 400));
        Check("repeat outside window",
            !WtHud.UI.Mfd.MfdFrameForm.IsRepeat(hitMenu3, "menu", 3, 500, 400));

        // ---- 侧键槽位名：只认 SIDE0..SIDE9（以前会抛异常） ----
        Check("side slot parses SIDE0",
            WtHud.UI.Mfd.Controls.MfdInputRouter.TryParseSideSlot("SIDE0", out var slot0) && slot0 == 0);
        Check("side slot parses SIDE9",
            WtHud.UI.Mfd.Controls.MfdInputRouter.TryParseSideSlot("SIDE9", out var slot9) && slot9 == 9);
        Check("side slot rejects SIDE", !WtHud.UI.Mfd.Controls.MfdInputRouter.TryParseSideSlot("SIDE", out _));
        Check("side slot rejects SIDE10", !WtHud.UI.Mfd.Controls.MfdInputRouter.TryParseSideSlot("SIDE10", out _));
        Check("side slot rejects SIDEX", !WtHud.UI.Mfd.Controls.MfdInputRouter.TryParseSideSlot("SIDEX", out _));
        Check("side slot rejects null", !WtHud.UI.Mfd.Controls.MfdInputRouter.TryParseSideSlot(null, out _));

        // ---- 行级联动：EnabledWhen 每次求值，不可用时激活路径全部无效 ----
        var gateCfg = new HudConfig { DataLinkEnabled = false };
        var gatedRow = new WtHud.UI.Mfd.MfdItem
        {
            LabelKey = "gated",
            Kind = WtHud.UI.Mfd.ItemKind.Toggle,
            GetBool = c => c.DataLinkEnabled,
            SetBool = (c, v) => c.DataLinkEnabled = v,
            EnabledWhen = c => c.DataLinkEnabled,
        };
        Check("gated row off while feature off", !gatedRow.IsEnabled(gateCfg));
        gateCfg.DataLinkEnabled = true;
        Check("gated row live once feature on", gatedRow.IsEnabled(gateCfg));

        var blockedRow = new WtHud.UI.Mfd.MfdItem
        {
            LabelKey = "blocked",
            Kind = WtHud.UI.Mfd.ItemKind.Toggle,
            GetBool = c => c.DataLinkEnabled,
            SetBool = (c, v) => c.DataLinkEnabled = v,
            EnabledWhen = _ => false,
        };
        blockedRow.Activate(gateCfg);
        Check("disabled row ignores activate", gateCfg.DataLinkEnabled);
        Check("row without gate stays enabled",
            new WtHud.UI.Mfd.MfdItem { LabelKey = "plain" }.IsEnabled(gateCfg));

        // ---- 节点 ↔ 地图友机配对：给每架友机各自的高度 ----
        var twoNodes = new[]
        {
            new WtHud.Telemetry.DataLink.LinkNode(111111, 3000, 0, 90, 0, 0.5000, 0.5000, 0),
            new WtHud.Telemetry.DataLink.LinkNode(222222, 5000, 0, 90, 0, 0.5010, 0.5010, 0),
        };
        var matchedAlt = WtHud.Telemetry.DataLink.MatchAltitudes(
            new (double X, double Y)[] { (0.50005, 0.50005), (0.50105, 0.50105) }, twoNodes, 8e-4);
        Check("pair gives each friendly its own altitude", matchedAlt[0] == 3000 && matchedAlt[1] == 5000);
        Check("pair leaves unmatched friendly null",
            WtHud.Telemetry.DataLink.MatchAltitudes(
                new (double X, double Y)[] { (0.9, 0.9) }, twoNodes, 8e-4)[0] == null);
        // 一个节点只能配一次：两架挨得近的友机不能共用同一个高度
        Check("pair never reuses a node",
            WtHud.Telemetry.DataLink.MatchAltitudes(
                new (double X, double Y)[] { (0.5000, 0.5000), (0.50001, 0.50001) },
                new[] { twoNodes[0] }, 8e-4) is var oneNode && oneNode[0] == 3000 && oneNode[1] == null);

        // ---- 多机：引导要锁「认出来的长机」，不是「最近的那架」 ----
        // 场景：三机编队。友机列表按距离排过序，僚机 2 号比长机近 —— 旧逻辑会锁错人。
        var pairIdx = WtHud.Telemetry.DataLink.MatchNodeIndex(
            new (double X, double Y)[] { (0.50005, 0.50005), (0.50105, 0.50105) }, twoNodes, 8e-4);
        Check("pair returns node indexes", pairIdx[0] == 0 && pairIdx[1] == 1);
        Check("lead friendly found by pair",
            LeadFriendlyIndex(pairIdx, 1, 9) == 1);      // 长机是节点 1 → 友机 1
        Check("lead friendly falls back when unmatched",
            LeadFriendlyIndex(pairIdx, 7, 0) == 0);      // 长机不在配对表里 → 退回最近
        Check("lead friendly falls back with no lead",
            LeadFriendlyIndex(pairIdx, -1, 0) == 0);
        Check("lead friendly survives empty pair",
            LeadFriendlyIndex(Array.Empty<int?>(), 0, 2) == 2);

        // ---- 8111 健康度：四种组合必须分得开，否则「请重启游戏」会误报 ----
        Check("api ok when everything present",
            ClassifyApiHealth(true, true, true, true) == ApiHealth.Ok);
        Check("api not-in-battle when state dead",
            ClassifyApiHealth(false, false, false, false) == ApiHealth.NotInBattle);
        // 机库里 state 是 valid、indicators 与 map 都空 —— 这是正常状态，不能喊重启
        Check("api hangar is not a fault",
            ClassifyApiHealth(true, false, false, false) == ApiHealth.NotInBattle);
        Check("api half-ready when flying with both empty",
            ClassifyApiHealth(true, true, false, false) == ApiHealth.HalfReady);
        Check("api airframe without avionics is not half-ready",
            ClassifyApiHealth(true, true, false, true) == ApiHealth.NoIndicatorsOnly);
        Check("api missing map only",
            ClassifyApiHealth(true, true, true, false) == ApiHealth.NoMapOnly);
        Check("api text mentions restart",
            ApiHealthText(ApiHealth.HalfReady).Contains("restart"));
        Check("api zh is readable",
            ApiHealthZh(ApiHealth.HalfReady).Contains("重启"));

        // ---- 回包：手填目标 + 来包来源合并（三人编队里长机只填一个地址也不会漏人） ----
        var noCompassSnap = new TelemetrySnapshot
        {
            Valid = true, InFlight = true, VehicleType = "saab_jas39e", IasKmh = 919, AltM = 746,
            HeadingDeg = 0, HasHeading = false, FuelKg = 1020, Fuel0Kg = 6072, AoaDeg = 0.9,
        };
        var fallbackSnap = ApplyHeadingFallback(noCompassSnap, 123.4);
        Check("heading fallback: missing compass uses map course over ground",
            fallbackSnap.HasHeading && Math.Abs(fallbackSnap.HeadingDeg - 123.4) < 0.001
            && fallbackSnap.VehicleType == "saab_jas39e" && Math.Abs(fallbackSnap.IasKmh - 919) < 0.001
            && Math.Abs(fallbackSnap.FuelKg - 1020) < 0.001 && Math.Abs(fallbackSnap.AoaDeg - 0.9) < 0.001);
        Check("heading fallback: no course leaves heading unavailable (no fake 0)",
            ReferenceEquals(ApplyHeadingFallback(noCompassSnap, null), noCompassSnap)
            && !ApplyHeadingFallback(noCompassSnap, null).HasHeading);
        var compassSnap = new TelemetrySnapshot
        {
            Valid = true, InFlight = true, HeadingDeg = 200, HasHeading = true,
        };
        Check("heading fallback: real compass always wins over course",
            ReferenceEquals(ApplyHeadingFallback(compassSnap, 50), compassSnap)
            && Math.Abs(ApplyHeadingFallback(compassSnap, 50).HeadingDeg - 200) < 0.001);

        var rtA = new System.Net.IPEndPoint(System.Net.IPAddress.Parse("26.1.1.1"), 48017);
        var rtB = new System.Net.IPEndPoint(System.Net.IPAddress.Parse("26.1.1.2"), 48017);
        var rtC = new System.Net.IPEndPoint(System.Net.IPAddress.Parse("26.1.1.3"), 48017);
        var rtNone = new List<System.Net.IPEndPoint?>();
        var rtStale = new List<System.Net.IPEndPoint?> { null, null };
        Check("reply adds unknown source",
            WtHud.Telemetry.DataLink.MergeTargets(new[] { rtA }, new List<System.Net.IPEndPoint?> { rtB }).Length == 2);
        Check("reply dedupes a known peer",
            WtHud.Telemetry.DataLink.MergeTargets(new[] { rtA }, new List<System.Net.IPEndPoint?> { rtA }).Length == 1);
        Check("reply keeps configured order and appends sources",
            WtHud.Telemetry.DataLink.MergeTargets(new[] { rtA, rtB }, new List<System.Net.IPEndPoint?> { rtC }).Length == 3);
        Check("reply skips stale (null) sources",
            WtHud.Telemetry.DataLink.MergeTargets(new[] { rtA }, rtStale).Length == 1);
        var rtFallback = WtHud.Telemetry.DataLink.MergeTargets(Array.Empty<System.Net.IPEndPoint>(), rtNone);
        Check("reply falls back to broadcast with nothing at all",
            rtFallback.Length == 1 && rtFallback[0].Address.Equals(System.Net.IPAddress.Broadcast));

        // ---- 长机专用项在长机模式 / 数据链生效时必须自动让位 ----
        Check("lead id forced to auto under lead mode", EffectiveLeadId(true, 872768) == 0);
        Check("lead id honoured for a wingman", EffectiveLeadId(false, 872768) == 872768);
        Check("lead icon dropped once the link is up", EffectiveLeadIcon(true, "Fighter").Length == 0);
        Check("lead icon kept without a link", EffectiveLeadIcon(false, "Fighter") == "Fighter");
        Check("lead icon null safe", EffectiveLeadIcon(false, null).Length == 0);

        // ---- 长机航向来源：有链路用自报值，没有用本机航向近似 ----
        Check("lead heading prefers link", ResolveLeadHeading(275, 10) == 275);
        Check("lead heading falls back to own", ResolveLeadHeading(null, 10) == 10);

        // ---- 转向率估计器：窗口首尾差 ----
        // 每 250 ms 涨 5° = 20°/s；窗口 1.0 s，所以稳态应读出 20
        ownHeadingHistory.Clear();
        double rateSeen = 0;
        for (int i = 0; i <= 5; i++) rateSeen = UpdateOwnTurnRate(true, i * 5.0, i * 0.25);
        Check("own turn rate 20degps", Math.Abs(rateSeen - 20) < 0.5);
        Check("own turn rate needs heading", UpdateOwnTurnRate(false, 0, 2.0) == 0);
        // 切图/重生：航向从 10 跳到 200，历史作废，这一帧不能算出 760°/s 那种鬼值
        ownHeadingHistory.Clear();
        UpdateOwnTurnRate(true, 10, 0);
        UpdateOwnTurnRate(true, 10, 0.25);
        Check("own turn rate ignores compass jump", Math.Abs(UpdateOwnTurnRate(true, 200, 0.5)) < 1e-9);

        // 无数据链时的反推：长机 10°/s、我不转 → 相对方位每秒涨 10° → 估出 10°/s
        leadRelHistory.Clear();
        double estRate = 0;
        for (int i = 0; i <= 4; i++) estRate = EstimateLeadTurnRate(i * 2.5, 0, i * 0.25);
        Check("lead turn rate from bearing", Math.Abs(estRate - 10) < 0.5);
        // 我也在同样右转 10°/s 时相对方位不变，靠 ownTurnRate 补回来，结果仍是 10
        leadRelHistory.Clear();
        for (int i = 0; i <= 4; i++) estRate = EstimateLeadTurnRate(0, 10, i * 0.25);
        Check("lead turn rate adds own rate", Math.Abs(estRate - 10) < 0.5);

        // ---- 超载提示：n = V·ω/g，600 km/h 下 10°/s ≈ 2.97 G（阈值默认 2.5 G）----
        Check("turn load 10degps at 600kmh is ~3G", Math.Abs(TurnLoadG(10, 600) - 2.97) < 0.05);
        Check("turn load scales with speed",
            Math.Abs(TurnLoadG(10, 400) - TurnLoadG(10, 600) * 400.0 / 600.0) < 0.01);
        Check("turn load zero when straight", TurnLoadG(0, 600) == 0);
        Check("turn load ignores turn direction",
            Math.Abs(TurnLoadG(-10, 600) - TurnLoadG(10, 600)) < 1e-9);
        // 阈值 1.5 G ≈ 5.1°/s @ 600 km/h：5.2°/s 越线，5°/s 还没到
        Check("turn load 5.2degps exceeds 1.5G warn", TurnLoadG(5.2, 600) > 1.5);
        Check("turn load 5degps below 1.5G warn", TurnLoadG(5, 600) < 1.5);
        // 1 G 对应的转弯率（600 km/h 下 3.37°/s），sim 用它做「标准转弯」基准
        Check("1G at 600kmh is ~3.37degps", Math.Abs(TurnLoadG(3.37, 600) - 1.0) < 0.02);

        // 速度条：轴心是目标速度，块偏在哪边 = 差在哪边
        Check("speed bar centred when on target",
            FormationBarScale.SpeedFrac(600, 600) == 0);
        Check("speed bar 100 slow is 5/6 left",
            Math.Abs(FormationBarScale.SpeedFrac(600, 700) + 100.0 / 120.0) < 1e-9);
        Check("speed bar right when fast",
            FormationBarScale.SpeedFrac(760, 700) > 0);
        Check("speed bar clamps past full scale",
            FormationBarScale.SpeedFrac(1200, 700) == 1.0
            && FormationBarScale.SpeedFrac(100, 700) == -1.0);
        // 加速度条：中点 = 不用动油门
        Check("accel bar centred at zero", FormationBarScale.AccelFrac(0) == 0);
        Check("accel bar half-right at half scale",
            Math.Abs(FormationBarScale.AccelFrac(60) - 0.5) < 1e-9);
        Check("accel bar clamps both ways",
            FormationBarScale.AccelFrac(999) == 1.0 && FormationBarScale.AccelFrac(-999) == -1.0);
        // 两条条共用同一个满量程（120 km/h）：这样"油门打满"和"速度条走到头"是同一个位置，
        // 飞行员不用记两套刻度
        Check("both bars share one full scale",
            FormationBarScale.SpeedHalfKmh == FormationBarScale.AccelHalfKmh);
        Check("speed bar hits the end at accel full scale",
            Math.Abs(FormationBarScale.SpeedFrac(600, 720) + 1.0) < 1e-9);

        // 长机挑选：同型多架时取最近的，而不是列表里第一个（列表顺序是分析顺序，不可依赖）
        var cand = new System.Collections.Generic.List<FriendlyContact>
        {
            new(0, 2400, "Fighter"), new(0, 900, "Fighter"), new(0, 1500, "Fighter"),
        };
        Check("nearest matching contact is the lead", NearestFriendlyIndex(cand) == 1);
        Check("nearest ignores bearing", NearestFriendlyIndex(
            new System.Collections.Generic.List<FriendlyContact>
            {
                new(-170, 500, "Fighter"), new(10, 700, "Fighter"),
            }) == 0);
        Check("no friendly means no lead",
            NearestFriendlyIndex(new System.Collections.Generic.List<FriendlyContact>()) == -1);

        // ---- 编队辅助横向分层（issue #2）：方位接近的两架友机必须画在不同行 ----
        // 纯逻辑：输入按显示 x 升序 + 各自估算半宽，贪心分配 lane。半宽 20px、中心距 3px → 必撞。
        var laneClose = HudGeometry.AssignFormationLanes(
            new[] { 100.0, 103.0 }, new[] { 20.0, 20.0 }, 4);
        Check("close friendly markers take different lanes",
            laneClose[0] == 0 && laneClose[1] == 1);
        var laneFar = HudGeometry.AssignFormationLanes(
            new[] { 100.0, 160.0 }, new[] { 20.0, 20.0 }, 4);
        Check("far friendly markers share the base lane",
            laneFar[0] == 0 && laneFar[1] == 0);
        // 4 架挤在一起：4 行全用上；第 5 架超过「最多 4 档」→ -1（调用方少画）
        var laneCrowd = HudGeometry.AssignFormationLanes(
            new[] { 100.0, 100.0, 100.0, 100.0 }, new[] { 20.0, 20.0, 20.0, 20.0 }, 4);
        Check("four stacked markers use four lanes",
            laneCrowd.SequenceEqual(new[] { 0, 1, 2, 3 }));
        var laneOverflow = HudGeometry.AssignFormationLanes(
            new[] { 100.0, 100.0, 100.0, 100.0, 100.0 },
            new[] { 20.0, 20.0, 20.0, 20.0, 20.0 }, 4);
        Check("fifth stacked marker is dropped", laneOverflow[3] == 3 && laneOverflow[4] == -1);

        // ================= 单位制（0.4.37）：内部永远公制，只有显示/输入换算 =================
        // 老配置缺这两个键时必须还是公制 —— 默认值就是兼容性本身
        Check("units default to metric",
            new HudConfig().SpeedUnits == SpeedUnit.Kmh && new HudConfig().LengthUnits == LengthUnit.Metric);

        // 换算常数
        Check("kt->kmh", Math.Abs(Units.SpeedToKmh(100, SpeedUnit.Knots) - 185.2) < 1e-9);
        Check("kmh->kt round trip", Math.Abs(Units.SpeedToKmh(Units.SpeedValue(930, SpeedUnit.Knots), SpeedUnit.Knots) - 930) < 1e-9);
        Check("ft->m", Math.Abs(Units.LengthToMetres(1000, LengthUnit.Imperial) - 304.8) < 1e-9);
        Check("NM is 1852 m", Math.Abs(Units.MetresPerNm - 1852.0) < 1e-12);

        // 公制路径必须逐字符沿用改造前的输出，否则「没开单位」的用户会看到画面变了
        Check("metric speed text", Units.SpeedText(1049.6, SpeedUnit.Kmh) == "1050");
        Check("metric range under 1km stays bare", Units.DistanceLong(830, LengthUnit.Metric) == "830");
        Check("metric range over 1km", Units.DistanceLong(1234, LengthUnit.Metric) == "1.2km");
        Check("metric short range", Units.DistanceShort(830, LengthUnit.Metric) == "830m");
        Check("metric alt text", Units.LengthText(3048, LengthUnit.Metric) == "3048");
        Check("metric vertical speed", Units.VerticalSpeedText(8.2, LengthUnit.Metric) == "8.2 m/s");
        // ★ 两种单位制都不标单位后缀：单位制是玩家自己设的，数字本身就是他的口径
        Check("metric vertical speed keeps its suffix", Units.VerticalSpeedText(8.2, LengthUnit.Metric).EndsWith(" m/s"));
        Check("metric nav distance keeps F1 km", Units.NavDistance(3100, LengthUnit.Metric) == "3.1km");
        Check("metric plain distance", Units.DistancePlain(400, LengthUnit.Metric) == "400m");

        // 英制
        Check("imperial speed text", Units.SpeedText(185.2, SpeedUnit.Knots) == "100");
        Check("imperial alt text", Units.LengthText(3048, LengthUnit.Imperial) == "10000");
        Check("imperial short range uses feet", Units.DistanceShort(304.8, LengthUnit.Imperial) == "1000ft");
        Check("imperial long range switches to NM", Units.DistanceLong(3704, LengthUnit.Imperial) == "2.0NM");
        Check("imperial under 1NM stays bare feet", Units.DistanceLong(304.8, LengthUnit.Imperial) == "1000");
        // 引导行（句子）两个单位制都带单位：公制原来就有 m/s，英制补 ft/min
        Check("imperial guidance rate carries ft/min",
            Units.VerticalSpeedText(5.1, LengthUnit.Imperial) == "1004 ft/min");
        Check("imperial nav distance uses NM", Units.NavDistance(3704, LengthUnit.Imperial) == "2.0NM");
        Check("imperial plain distance", Units.DistancePlain(400, LengthUnit.Imperial) == "1312ft");
        // 步长对齐：1 km→0.54 NM 要变成 0.5，10 m→32.8 ft 要变成 20，1 m/s→197 fpm 要变成 200
        Check("nice step 0.54 -> 0.5", Math.Abs(Units.NiceStep(0.54) - 0.5) < 1e-9);
        Check("nice step 32.8 -> 20", Math.Abs(Units.NiceStep(32.8) - 20) < 1e-9);
        Check("nice step 196.85 -> 200", Math.Abs(Units.NiceStep(196.85) - 200) < 1e-9);

        // ---- 面板数值行：值列、步进、手输三条路都要跟着单位走 ----
        var ucfg = new HudConfig();
        var wingRow = new WtHud.UI.Mfd.MfdItem
        {
            LabelKey = "row.fWingOffset", Kind = WtHud.UI.Mfd.ItemKind.Number,
            Step = 10, Min = 0, Max = 600, Unit = "m", Quantity = WtHud.UI.Mfd.MfdQuantity.LengthM,
            GetNumber = c => c.FormationWingOffsetM,
            SetNumber = (c, v) => c.FormationWingOffsetM = v,
        };
        Check("panel metric row is unchanged",
            wingRow.NumberText(ucfg) == "150" && wingRow.DisplayUnit(ucfg) == "m" && wingRow.DisplayStep(ucfg) == 10);
        ucfg.LengthUnit = 1;
        Check("panel imperial shows feet",
            wingRow.NumberText(ucfg) == "492" && wingRow.DisplayUnit(ucfg) == "ft");
        Check("panel imperial step is snapped to 20 ft", Math.Abs(wingRow.DisplayStep(ucfg) - 20) < 1e-9);
        wingRow.Activate(ucfg, +1);
        Check("panel stepping moves 20 ft, not 10 m",
            Math.Abs(Units.LengthValue(ucfg.FormationWingOffsetM, LengthUnit.Imperial) - 512.13) < 0.02);
        wingRow.Activate(ucfg, -1);
        Check("panel stepping returns to the original value",
            Math.Abs(ucfg.FormationWingOffsetM - 150) < 0.001);
        Check("panel typed feet convert to metres",
            wingRow.TryParseNumber(ucfg, "500", out var typedM) && Math.Abs(typedM - 152.4) < 0.001);
        Check("panel typed value still clamps in metric",
            wingRow.TryParseNumber(ucfg, "99999", out var clampM) && Math.Abs(clampM - 600) < 1e-9);
        Check("panel rejects non-numeric text", !wingRow.TryParseNumber(ucfg, "", out _));

        // 速度行：km/h ↔ kt，步长 5 km/h → 5 kt（对齐后不是 2.7）
        var speedRow = new WtHud.UI.Mfd.MfdItem
        {
            LabelKey = "row.fSteadyKmh", Kind = WtHud.UI.Mfd.ItemKind.Number,
            Step = 5, Min = 0, Max = 80, Unit = "km/h", Quantity = WtHud.UI.Mfd.MfdQuantity.SpeedKmh,
            GetNumber = c => c.FormationSteadyKmh,
            SetNumber = (c, v) => c.FormationSteadyKmh = v,
        };
        ucfg.SpeedUnit = 1;
        Check("panel speed row converts to knots",
            speedRow.NumberText(ucfg) == "11" && speedRow.DisplayUnit(ucfg) == "kt");
        // 5 km/h = 2.7 kt，对齐到 1/2/5 里最近的 2（宁可更细，不要更粗：粗步进在上下限附近够不着）
        Check("panel speed step in knots", Math.Abs(speedRow.DisplayStep(ucfg) - 2) < 1e-9);

        // ★ 回归：`G` 与 `%` 不在旧的 TrimEnd 白名单里，这两族行的手输一直是静默失败。
        //   现在初值直接取数字部分，不再从显示串上剥单位。
        var gRow = new WtHud.UI.Mfd.MfdItem
        {
            LabelKey = "row.turnG", Kind = WtHud.UI.Mfd.ItemKind.Number,
            Step = 0.1, Min = 1.2, Max = 9.0, Unit = "G",
            GetNumber = c => c.FormationTurnTargetG,
            SetNumber = (c, v) => c.FormationTurnTargetG = v,
        };
        Check("G row edit buffer has no unit letter", gRow.NumberText(ucfg) == "3.0");
        Check("G row accepts a typed value",
            gRow.TryParseNumber(ucfg, "3.0", out var gVal) && Math.Abs(gVal - 3.0) < 1e-9);
        // 到位/掉出门槛是开发者定死的米数（飞行员反馈：不该让用户调）
        var bandCfg = new HudConfig();
        Check("done band defaults in metres",
            Math.Abs(bandCfg.FormationDoneHorizM - 15) < 0.01 && FormationDoneVertM == 10
            && Math.Abs(bandCfg.FormationDropHorizM - 30) < 0.01 && FormationDropVertM == 20);

        // ---- HUD：真的画一次，看画出来的文本 ----
        var unitSnap = new TelemetrySnapshot
        {
            Valid = true, InFlight = true, IasKmh = 370.4, TasKmh = 370.4, VyMs = 5.1,
        };
        var metricUnitPrims = new HudGeometry(new HudOptions { AltTapeM = 3048 },
                new HudCalibration { VerticalFovDeg = 45 })
            .Build(unitSnap, default, 1920, 1080);
        Check("metric HUD keeps the KM/H caption", metricUnitPrims.Any(p => p.Text == "KM/H"));
        Check("metric HUD keeps the M caption", metricUnitPrims.Any(p => p.Text == "M"));
        Check("metric HUD speed box", metricUnitPrims.Any(p => p.Text == "370"));
        Check("metric HUD altitude box", metricUnitPrims.Any(p => p.Text == "3048"));
        Check("metric HUD vertical speed", metricUnitPrims.Any(p => p.Text == "V/S +5.1"));
        // 公制刻度：50/100 km/h —— 370 km/h 上下的带标是 200 与 500
        Check("metric HUD tape labels are km/h", metricUnitPrims.Any(p => p.Text == "200")
                                                && metricUnitPrims.Any(p => p.Text == "500"));

        var impUnitOpt = new HudOptions
        {
            AltTapeM = 3048, SpeedUnit = SpeedUnit.Knots, LengthUnit = LengthUnit.Imperial,
        };
        var impUnitPrims = new HudGeometry(impUnitOpt, new HudCalibration { VerticalFovDeg = 45 })
            .Build(unitSnap, default, 1920, 1080);
        Check("imperial HUD swaps the speed caption", impUnitPrims.Any(p => p.Text == "KT"));
        Check("imperial HUD swaps the altitude caption", impUnitPrims.Any(p => p.Text == "FT"));
        Check("imperial HUD speed box is knots", impUnitPrims.Any(p => p.Text == "200"));
        Check("imperial HUD altitude box is feet", impUnitPrims.Any(p => p.Text == "10000"));
        Check("imperial HUD vertical speed has no unit label", impUnitPrims.Any(p => p.Text == "V/S +1004")
                                                    && !impUnitPrims.Any(p => p.Text.Contains("fpm")));
        // 英制刻度：25/50 kt —— 200 kt 上下的带标是 100 与 300（不是 200/500）
        Check("imperial HUD tape labels snap to knots",
            impUnitPrims.Any(p => p.Text == "100") && impUnitPrims.Any(p => p.Text == "300")
            && !impUnitPrims.Any(p => p.Text == "500"));

        // ---- 引导模式（编队）要把单位写在读数旁边：那边屏幕上只剩几个数字，没上下文可猜 ----
        var guideOpt = new HudOptions { FormationOnly = true, AccelMs2 = 2.4, AltTapeM = 3048 };
        var guidePrims = new HudGeometry(guideOpt, new HudCalibration { VerticalFovDeg = 45 })
            .Build(unitSnap, default, 1920, 1080);
        Check("guidance mode labels ACC", guidePrims.Any(p => p.Text == "ACC +2.4 m/s\u00B2"));
        Check("guidance mode labels V/S in metric", guidePrims.Any(p => p.Text == "V/S +5.1 m/s"));

        var guideImpOpt = new HudOptions
        {
            FormationOnly = true, AccelMs2 = 2.4, AltTapeM = 3048,
            SpeedUnit = SpeedUnit.Knots, LengthUnit = LengthUnit.Imperial,
        };
        var guideImpPrims = new HudGeometry(guideImpOpt, new HudCalibration { VerticalFovDeg = 45 })
            .Build(unitSnap, default, 1920, 1080);
        // ACC 不换算，英制下仍是 m/s²；V/S 换 ft/min 并且标出来
        Check("guidance mode ACC stays m/s2 in imperial",
            guideImpPrims.Any(p => p.Text == "ACC +2.4 m/s\u00B2"));
        Check("guidance mode labels V/S in ft/min",
            guideImpPrims.Any(p => p.Text == "V/S +1004 ft/min"));

        // ---- 面板缩放：自动适配 × 用户档位，上限由底图分辨率决定 ----
        // 1080p 自动 = 0.92*1040/1064 ≈ 0.899；4K 自动 = 0.92*2080/1064 ≈ 1.798，但 1x 底图只能到 1.0
        Check("panel fit on 1080p is ~0.90",
            Math.Abs(WtHud.UI.Mfd.MfdFrameForm.ComputeFit(1920, 1040, 1330, 1.0) - 0.899) < 0.002);
        Check("1x bezel caps a 4K screen at 1.0",
            Math.Abs(WtHud.UI.Mfd.MfdFrameForm.ComputeFit(3840, 2080, 1330, 1.0) - 1.0) < 1e-9);
        Check("2x bezel unlocks the 4K screen",
            Math.Abs(WtHud.UI.Mfd.MfdFrameForm.ComputeFit(3840, 2080, 2660, 1.0) - 1.798) < 0.002);
        // ★ 缩放只往下：自动值已经铺满 92%，×1.2 会顶出屏幕（实测渲出 1920×1536），所以 >1 一律夹回 1
        Check("a smaller step shrinks the panel",
            Math.Abs(WtHud.UI.Mfd.MfdFrameForm.ComputeFit(1920, 1040, 1330, 0.9) - 0.809) < 0.002);
        Check("a hand-edited scale above 1 is clamped",
            Math.Abs(WtHud.UI.Mfd.MfdFrameForm.ComputeFit(1920, 1040, 1330, 3.0)
                     - WtHud.UI.Mfd.MfdFrameForm.ComputeFit(1920, 1040, 1330, 1.0)) < 1e-12);
        Check("a tiny screen keeps the 0.55 floor",
            Math.Abs(WtHud.UI.Mfd.MfdFrameForm.ComputeFit(1024, 600, 1330, 1.0) - 0.55) < 1e-9);
        Check("a broken scale value falls back to auto",
            Math.Abs(WtHud.UI.Mfd.MfdFrameForm.ComputeFit(1920, 1040, 1330, 0)
                     - WtHud.UI.Mfd.MfdFrameForm.ComputeFit(1920, 1040, 1330, 1.0)) < 1e-12);
        // 底图倍率就是「分辨率 / 设计宽度」，夹在 1..2：换 4K 图即解锁，不用改代码
        Check("bezel resolution drives the ceiling",
            Math.Abs(WtHud.UI.Mfd.MfdFrameForm.MaxFitFor(1330) - 1.0) < 1e-9
            && Math.Abs(WtHud.UI.Mfd.MfdFrameForm.MaxFitFor(2660) - 2.0) < 1e-9
            && Math.Abs(WtHud.UI.Mfd.MfdFrameForm.MaxFitFor(665) - 1.0) < 1e-9);

        // ---- 俯仰梯偏移：整块平移，机头基准线（固定水平短线）跟着走 ----
        // 平飞（pitch=0, bank=0）时机头基准线是两条水平线，y = cyLadder。偏移 +2° 应使它下移 2*pxDeg。
        var ladderAtt = new AttitudeSolution { PitchDeg = 0.0, BankDeg = 0.0, Source = AttitudeSource.Game, Confidence = 1 };
        double PxDeg(int h) => h / 45.0;   // EffectivePxPerDeg: height / max(5, VerticalFovDeg=45)

        double NoseRefY(List<HudPrim> prims, double cx)
        {
            // 机头基准线：w≈2.0（line*1.7）的两条水平短线，y 相同，分居中心两侧。
            // 地平线 w≈2.4（line*2.0），用宽度区分开，只取机头基准线。
            foreach (var p in prims)
            {
                if (p.Kind != HudPrimKind.Line || p.Points.Count != 2) continue;
                if (Math.Abs(p.Width - 2.0) > 0.3) continue;       // 只认机头基准线的宽度
                var (x1, y1) = p.Points[0];
                var (x2, y2) = p.Points[1];
                if (Math.Abs(y1 - y2) > 0.01) continue;             // 必须水平
                if (x1 < cx && x2 < cx) return y1;                  // 左半边那条
            }
            return double.NaN;
        }

        var lad0 = new HudGeometry(new HudOptions { LadderOffsetYDeg = 0 },
                new HudCalibration { VerticalFovDeg = 45 })
            .Build(new TelemetrySnapshot { Valid = true, InFlight = true }, ladderAtt, 1920, 1080);
        var lad2 = new HudGeometry(new HudOptions { LadderOffsetYDeg = 2 },
                new HudCalibration { VerticalFovDeg = 45 })
            .Build(new TelemetrySnapshot { Valid = true, InFlight = true }, ladderAtt, 1920, 1080);
        double y0 = NoseRefY(lad0, 960), y2 = NoseRefY(lad2, 960);
        Check("ladder offset shifts the nose reference by 2 deg",
            !double.IsNaN(y0) && !double.IsNaN(y2) && Math.Abs((y2 - y0) - 2 * PxDeg(1080)) < 0.5);
        // 默认偏移是 0（配置缺键时行为不变）
        Check("ladder offset defaults to zero", new HudConfig().LadderOffsetYDeg == 0);

        // ---- 编队辅助分层（issue #2）：真画一次，方位只差 1° 的两架友机必须落在不同行 ----
        // 距离用两组不同文字（"1.2km" / "570"）标记身份；1° ≈ 5.8px，远小于文字宽度 → 必分层。
        var laneOpt = new HudOptions { FormationOnly = true };
        laneOpt.Friendlies.Add(new FriendlyContact(10, 1234, "Fighter"));
        laneOpt.Friendlies.Add(new FriendlyContact(11, 567, "Fighter"));
        var lanePrims = new HudGeometry(laneOpt, new HudCalibration { VerticalFovDeg = 45 })
            .Build(new TelemetrySnapshot { Valid = true, InFlight = true, HeadingDeg = 0 }, default, 1920, 1080);
        double PrimTextY(List<HudPrim> prims, string text)
        {
            foreach (var p in prims)
                if (p.Kind == HudPrimKind.Text && p.Text == text) return p.Points[0].Y;
            return double.NaN;
        }
        double yTextBase = PrimTextY(lanePrims, "1.2km"), yTextLane = PrimTextY(lanePrims, "570");
        double laneStepPx = 2.6 * PxDeg(1080);
        Check("rendered close friendlies take different rows",
            !double.IsNaN(yTextBase) && !double.IsNaN(yTextLane)
            && Math.Abs((yTextBase - yTextLane) - laneStepPx) < 0.5);
        // 三角形必须和距离字同层移动：两个三角形顶点的 y 差 == 两行距离字的 y 差
        var laneTriY = lanePrims
            .Where(p => p.Kind == HudPrimKind.Polyline && p.Points.Count == 4
                        && Math.Abs(p.Points[0].X - p.Points[3].X) < 1e-9
                        && Math.Abs(p.Points[0].Y - p.Points[3].Y) < 1e-9)
            .Select(p => p.Points[0].Y).OrderBy(y => y).ToList();
        Check("formation triangle rides with its distance text",
            laneTriY.Count == 2
            && Math.Abs((laneTriY[1] - laneTriY[0]) - (yTextBase - yTextLane)) < 0.01);
        // 分层行不能跑出屏幕（1080p 下两行都还在画面上）
        Check("formation lanes stay on screen", laneTriY.Count == 2 && laneTriY[0] > 0 && yTextLane > 0);

        // 4 架全挤在 ±3°：放不下的行按「超界就少画」丢弃，但保留基准行、且不许把行画到屏幕外。
        // （45° FOV / 1080p 默认布局只放得下 3 行；这里只锁「不出屏 + 至少画基准行」，不锁具体行数。）
        var crowdOpt = new HudOptions { FormationOnly = true };
        crowdOpt.Friendlies.Add(new FriendlyContact(10, 1234, "Fighter"));
        crowdOpt.Friendlies.Add(new FriendlyContact(11, 567, "Fighter"));
        crowdOpt.Friendlies.Add(new FriendlyContact(12, 1800, "Fighter"));
        crowdOpt.Friendlies.Add(new FriendlyContact(13, 2400, "Fighter"));
        var crowdPrims = new HudGeometry(crowdOpt, new HudCalibration { VerticalFovDeg = 45 })
            .Build(new TelemetrySnapshot { Valid = true, InFlight = true, HeadingDeg = 0 }, default, 1920, 1080);
        string[] crowdTexts = { "1.2km", "570", "1.8km", "2.4km" };
        var crowdShown = crowdPrims
            .Where(p => p.Kind == HudPrimKind.Text && crowdTexts.Contains(p.Text))
            .Select(p => p.Points[0].Y).ToList();
        Check("crowded friendly rows stay on screen",
            crowdShown.Count >= 1 && crowdShown.Count <= 4
            && crowdShown.All(y => y > 8)
            && crowdPrims.Any(p => p.Kind == HudPrimKind.Text && p.Text == "1.2km"));

        // 带外箭头的距离字是「从带边缘向带内排」的单侧占位：贴近带边的带内标记必须和边缘箭头分层，
        // 否则箭头文字压到带内文字上（只看箭头锚点会漏判）。
        var edgeOpt = new HudOptions { FormationOnly = true };
        edgeOpt.Friendlies.Add(new FriendlyContact(17.9, 1800, "Fighter"));   // 带内、离右边缘约 41px
        edgeOpt.Friendlies.Add(new FriendlyContact(40, 567, "Fighter"));      // 带外 → 右端箭头
        var edgePrims = new HudGeometry(edgeOpt, new HudCalibration { VerticalFovDeg = 45 })
            .Build(new TelemetrySnapshot { Valid = true, InFlight = true, HeadingDeg = 0 }, default, 1920, 1080);
        double yEdgeInner = PrimTextY(edgePrims, "1.8km"), yEdgeArrow = PrimTextY(edgePrims, "570");
        Check("edge arrow lanes clear the near-edge marker",
            !double.IsNaN(yEdgeInner) && !double.IsNaN(yEdgeArrow)
            && Math.Abs(yEdgeInner - yEdgeArrow) > 0.5 * PxDeg(1080));

        // ---- 仪表块布局微调：默认全 0 / 1.0，clone 不共享 Layout 引用 ----
        Check("layout config defaults to no-op",
            new LayoutConfig().SpeedOffsetX == 0 && new LayoutConfig().SpeedScale == 1.0
            && new LayoutConfig().DataBlockOffsetY == 0 && new LayoutConfig().FormationScale == 1.0);
        var layoutCloneSrc = new HudConfig();
        layoutCloneSrc.Layout.SpeedOffsetX = 3.5;
        var layoutCloneCopy = layoutCloneSrc.Clone();
        layoutCloneCopy.Layout.SpeedOffsetX = -1;
        Check("layout clone is independent",
            layoutCloneSrc.Layout.SpeedOffsetX == 3.5 && layoutCloneCopy.Layout.SpeedOffsetX == -1);

        // 速度带水平偏移：偏移 +2° 时，速度带主轴线 x 应右移 2*pxDeg（在中心左侧，向右 = 靠近中心）
        // 高度带字号缩放：字号 1.3 时，读数框字号应放大（用 Text prim 的 FontSize 判断）。
        var spdAtt = new AttitudeSolution { PitchDeg = 5.0, BankDeg = 0.0, Source = AttitudeSource.Game, Confidence = 1 };
        var spdSnap = new TelemetrySnapshot { Valid = true, InFlight = true, IasKmh = 400, TasKmh = 400, VyMs = 5 };
        var spdBase = new HudGeometry(new HudOptions(), new HudCalibration { VerticalFovDeg = 45 })
            .Build(spdSnap, spdAtt, 1920, 1080);
        var spdOffX = new HudGeometry(new HudOptions { Layout = { SpeedOffsetX = 2 } },
                new HudCalibration { VerticalFovDeg = 45 })
            .Build(spdSnap, spdAtt, 1920, 1080);
        // 速度带主轴线：一条竖直长线，x 固定、y 跨度大（在屏幕左半）。取最长的竖直线。
        double SpeedTapeX(List<HudPrim> prims)
        {
            foreach (var p in prims)
            {
                if (p.Kind != HudPrimKind.Line || p.Points.Count != 2) continue;
                var (x1, y1) = p.Points[0];
                var (x2, y2) = p.Points[1];
                if (Math.Abs(x1 - x2) > 0.01) continue;          // 竖直线
                if (x1 > 900) continue;                           // 高度带在 1248，速度带在 672 附近
                if (Math.Abs(y1 - y2) > 250) return x1;           // 够长（带子跨 6.2°×2×24 ≈ 298px）
            }
            return double.NaN;
        }
        double sx0 = SpeedTapeX(spdBase), sx2 = SpeedTapeX(spdOffX);
        // 速度带在中心左侧，SpeedOffsetX 为正 = 往外（左）推，x 变小 2*pxDeg。
        Check("speed tape X offset moves the tape by 2 deg",
            !double.IsNaN(sx0) && !double.IsNaN(sx2) && Math.Abs((sx0 - sx2) - 2 * PxDeg(1080)) < 0.5);

        // 位置偏移现在两种模式都生效：瞄准模式下 SpeedOffsetX 仍然把带子外推。
        var spdZoomOff = new HudGeometry(new HudOptions { ZoomBlend = 1.0, Layout = { SpeedOffsetX = 2 } },
                new HudCalibration { VerticalFovDeg = 45 })
            .Build(spdSnap, spdAtt, 1920, 1080);
        var spdZoomBase = new HudGeometry(new HudOptions { ZoomBlend = 1.0 },
                new HudCalibration { VerticalFovDeg = 45 })
            .Build(spdSnap, spdAtt, 1920, 1080);
        double szOff = SpeedTapeX(spdZoomOff), szBase = SpeedTapeX(spdZoomBase);
        Check("aiming layout keeps the position offset",
            !double.IsNaN(szOff) && !double.IsNaN(szBase) && Math.Abs((szBase - szOff) - 2 * PxDeg(1080)) < 0.5);

        // ★ 字号缩放两种模式都生效：瞄准模式下字号 1.3× 仍然放大。
        // 速度带读数框是 Text prim，字号 = font（0.72*pxDeg）× scale。取带内字号最大的 Text。
        double SpeedFont(List<HudPrim> prims)
        {
            double m = 0;
            foreach (var p in prims)
                if (p.Kind == HudPrimKind.Text && p.FontSize > m) m = p.FontSize;
            return m;
        }
        var spdZoomScale = new HudGeometry(new HudOptions { ZoomBlend = 1.0, Layout = { SpeedScale = 1.3 } },
                new HudCalibration { VerticalFovDeg = 45 })
            .Build(spdSnap, spdAtt, 1920, 1080);
        double fBase = SpeedFont(spdZoomBase), fScale = SpeedFont(spdZoomScale);
        Check("aiming layout keeps the font scaling",
            fBase > 0 && Math.Abs(fScale / fBase - 1.3) < 0.05);

        // ---- 飞行数据记录：保留策略（文件名带时间戳，按名称排序；给新文件留一位） ----
        var recFiles = new[]
        {
            "wtlog-20260101-000001-a.jsonl", "wtlog-20260101-000002-b.jsonl",
            "wtlog-20260101-000003-c.jsonl", "wtlog-20260101-000004-d.jsonl",
        };
        Check("recorder deletes the oldest beyond the keep limit",
            WtHud.Telemetry.FlightRecorder.PlanDeletions(recFiles, 3).SequenceEqual(new[]
            {
                "wtlog-20260101-000001-a.jsonl", "wtlog-20260101-000002-b.jsonl",
            }));
        Check("recorder keeps everything below the limit",
            WtHud.Telemetry.FlightRecorder.PlanDeletions(recFiles, 10).Count == 0);
        Check("recorder folder is next to the exe",
            WtHud.Telemetry.FlightRecorder.Folder.EndsWith("recordings",
                StringComparison.OrdinalIgnoreCase));

        // ★ 旧记录清理不在 Start 同步路径上：删文件（目录 IO，可能被杀软/同步盘拖慢）不能卡住
        // 调用 Start 的轮询线程。这里用不常见的 keep=137 当探针，等后台清理真的跑过再断言
        // 「跑在别的线程上」—— 如果 Cleanup 还是同步的，它会在 Start 返回前用当前线程跑完，断言失败。
        var cleanupCfg = new HudConfig { RecordKeep = 137 };
        var cleanupSnap = new TelemetrySnapshot
        {
            Valid = true, InFlight = true, VehicleType = "selftest-cleanup",
            ElapsedSeconds = 1.0, TimestampUtc = DateTime.UtcNow,
        };
        var cleanupRec = WtHud.Telemetry.FlightRecorder.Start(cleanupCfg, cleanupSnap);
        bool cleanupRanOffStartThread = false;
        long cleanupWaitUntil = Environment.TickCount64 + 3000;
        while (Environment.TickCount64 < cleanupWaitUntil)
        {
            if (System.Threading.Volatile.Read(ref WtHud.Telemetry.FlightRecorder.LastCleanupKeep) == 137)
            {
                cleanupRanOffStartThread =
                    System.Threading.Volatile.Read(ref WtHud.Telemetry.FlightRecorder.LastCleanupThreadId)
                    != Environment.CurrentManagedThreadId;
                break;
            }
            Thread.Sleep(5);
        }
        string cleanupRecPath = cleanupRec.FilePath;
        cleanupRec.Stop();
        try { File.Delete(cleanupRecPath); } catch { }
        Check("recorder cleanup runs on a background thread, not inside Start", cleanupRanOffStartThread);

        // ★ AutoFlush=false 的补偿：写线程每 100 行 / 1 s 手动 Flush，飞行中的文件仍然每秒可见。
        // 不 Stop 也能读到样本 = 手动 Flush 没被关掉（崩溃时最多丢 ~1 s，不会丢整局）。
        string? liveRecPath = null;
        try
        {
            var liveCfg = new HudConfig { RecordEnabled = true, RecordKeep = 200 };
            var liveBase = DateTime.UtcNow;
            for (int i = 0; i < 15; i++)
            {
                UpdateFlightRecording(liveCfg, new TelemetrySnapshot
                {
                    Valid = true, InFlight = true, VehicleType = "selftest-flush",
                    ElapsedSeconds = i * 0.1, TimestampUtc = liveBase.AddSeconds(i * 0.1),
                    IasKmh = 600, TasKmh = 620, AltM = 2000, VyMs = 1, NyG = 1,
                }, true);
                liveRecPath ??= flightRecorder?.FilePath;
                Thread.Sleep(100);
            }
            bool liveSampleVisible = false;
            try
            {
                // 写线程还开着这个文件（FileShare.Read），读侧必须允许 Write 才能同时打开。
                if (liveRecPath is not null)
                {
                    using var liveStream = new FileStream(liveRecPath, FileMode.Open,
                        FileAccess.Read, FileShare.ReadWrite);
                    using var liveReader = new StreamReader(liveStream);
                    liveSampleVisible = liveReader.ReadToEnd().Contains("\"type\":\"sample\"");
                }
            }
            catch (IOException) { }
            Check("recorder flushes periodically while recording (AutoFlush is off)", liveSampleVisible);
        }
        finally
        {
            if (flightRecorder != null)
                UpdateFlightRecording(new HudConfig { RecordEnabled = false },
                    new TelemetrySnapshot { Valid = false }, false);
            if (liveRecPath != null) { try { File.Delete(liveRecPath); } catch { } }
        }

        // 记录器端到端：meta → sample → marker → end，读回来验证 JSONL 结构。
        string? recPath = null;
        try
        {
            var recCfg = new HudConfig { RecordKeep = 200 };
            var recSnap = new TelemetrySnapshot
            {
                Valid = true, InFlight = true, VehicleType = "selftest",
                ElapsedSeconds = 1.5, TimestampUtc = DateTime.UtcNow,
                IasKmh = 500, TasKmh = 520, AltM = 1000, VyMs = -2, NyG = 1.2,
                AileronPercent = -12, ElevatorPercent = -20, RudderPercent = 7, Trimmer = 0.125,
                StickAilerons = -0.34, StickElevator = 0.12, Pedals = -0.05,
            };
            var rec = WtHud.Telemetry.FlightRecorder.Start(recCfg, recSnap);
            recPath = rec.FilePath;
            rec.Add(recSnap, new AttitudeSolution
            {
                PitchDeg = 1, BankDeg = 2,
                Source = AttitudeSource.Estimated, Confidence = 0.9,
            });
            rec.Marker("selftest");
            // ★ 0.5.10 舵面/配平：不报这些字段的机型（坦克、直升机、旧机型）整条省略，
            // 而不是写 0 —— 写 0 会让下游读成「舵面在中立位」。
            var bareSnap = new TelemetrySnapshot
            {
                Valid = true, InFlight = true, VehicleType = "selftest",
                ElapsedSeconds = 1.6, TimestampUtc = DateTime.UtcNow, IasKmh = 500,
            };
            rec.Add(bareSnap, new AttitudeSolution
            {
                PitchDeg = 1, BankDeg = 2,
                Source = AttitudeSource.Estimated, Confidence = 0.9,
            });
            // 1.0.0 schema 3: native radio only + map coordinates/fingerprint (context on change).
            var mapSnap1 = new TelemetrySnapshot
            {
                Valid = true, InFlight = true, VehicleType = "selftest",
                ElapsedSeconds = 1.7, TimestampUtc = DateTime.UtcNow, IasKmh = 500, AltM = 1000,
                RadioAltM = 321.4, TerrainAglM = 999, EffectiveAglM = 999, AglSource = "terrain",
            };
            rec.Add(mapSnap1, new AttitudeSolution
            {
                PitchDeg = 1, BankDeg = 2, Source = AttitudeSource.Estimated, Confidence = 0.9,
            }, WtHud.Telemetry.FlightRecorder.NativeRadioAltM(mapSnap1), 0.123456, 0.654321,
                "air_test", "info=abc", "af:xyz");
            var mapSnap2 = new TelemetrySnapshot
            {
                Valid = true, InFlight = true, VehicleType = "selftest",
                ElapsedSeconds = 1.8, TimestampUtc = DateTime.UtcNow, IasKmh = 500, AltM = 1000,
                RadioAltM = null, TerrainAglM = 888, EffectiveAglM = 888, AglSource = "terrain",
            };
            rec.Add(mapSnap2, new AttitudeSolution
            {
                PitchDeg = 1, BankDeg = 2, Source = AttitudeSource.Estimated, Confidence = 0.9,
            }, WtHud.Telemetry.FlightRecorder.NativeRadioAltM(mapSnap2), 0.2, 0.3,
                "air_test", "info=abc", "af:xyz");
            rec.Event("death");
            // 击落事件：kind=kill + target（被击落目标名）
            rec.Event("kill", null, null, "=FdX= Target");
            rec.Event("spawn", "selftest");
            // 数据中断事件：kind=gap + gap 秒数
            rec.Event("gap", null, null, null, 2.66);
            rec.Stop();
            var lines = File.ReadAllLines(recPath);
            Check("recorder round-trips JSONL",
                lines.Length >= 5
                && lines[0].Contains("\"type\":\"meta\"")
                && lines[1].Contains("\"type\":\"sample\"")
                && lines[1].Contains("\"ias_kmh\":500")
                && lines[1].Contains("\"vehicle\":\"selftest\"")
                && lines.Any(l => l.Contains("\"type\":\"marker\""))
                && lines.Any(l => l.Contains("\"type\":\"event\"") && l.Contains("\"kind\":\"death\""))
                && lines[^1].Contains("\"type\":\"end\""));
            // ★ 0.5.2 击落事件：事件行带 kind=kill + target；target 为空的旧事件不写该字段。
            Check("recorder writes kill events with the shot-down target",
                lines.Any(l => l.Contains("\"type\":\"event\"")
                              && l.Contains("\"kind\":\"kill\"")
                              && l.Contains("\"target\":\"=FdX= Target\"")));
            Check("recorder keeps old event lines unchanged (no target field)",
                lines.Any(l => l.Contains("\"kind\":\"death\"") && !l.Contains("\"target\""))
                && lines.Any(l => l.Contains("\"kind\":\"spawn\"")
                                  && l.Contains("\"vehicle\":\"selftest\"")
                                  && !l.Contains("\"target\"")));
            // ★ 0.5.3 数据中断：kind=gap + gap 秒数；普通事件行不受影响（不出现 gap 字段）。
            Check("recorder writes gap events with the interruption seconds",
                lines.Any(l => l.Contains("\"type\":\"event\"")
                              && l.Contains("\"kind\":\"gap\"")
                              && l.Contains("\"gap\":2.66")));
            Check("recorder keeps old event lines without a gap field",
                lines.Where(l => l.Contains("\"type\":\"event\"") && !l.Contains("\"kind\":\"gap\""))
                     .All(l => !l.Contains("\"gap\"")));

            // ★ 0.5.10 舵面 / 配平：写盘格式与「缺字段就省略」的行为。
            var sampleLines = lines.Where(l => l.Contains("\"type\":\"sample\"")).ToArray();
            Check("recorder meta announces schema 3", lines[0].Contains("\"schema\":3"));
            Check("recorder writes surface + trimmer fields",
                sampleLines.Length >= 1
                && sampleLines[0].Contains("\"aileron_pct\":-12")
                && sampleLines[0].Contains("\"elevator_pct\":-20")
                && sampleLines[0].Contains("\"rudder_pct\":7")
                && sampleLines[0].Contains("\"trimmer\":0.125")
                && sampleLines[0].Contains("\"stick_ailerons\":-0.34")
                && sampleLines[0].Contains("\"stick_elevator\":0.12")
                && sampleLines[0].Contains("\"pedals\":-0.05"));
            Check("recorder omits surface fields the aircraft does not report",
                sampleLines.Length >= 2
                && !sampleLines[1].Contains("\"aileron_pct\"")
                && !sampleLines[1].Contains("\"elevator_pct\"")
                && !sampleLines[1].Contains("\"rudder_pct\"")
                && !sampleLines[1].Contains("\"trimmer\"")
                && !sampleLines[1].Contains("\"stick_ailerons\"")
                && !sampleLines[1].Contains("\"stick_elevator\"")
                && !sampleLines[1].Contains("\"pedals\""));
            var mapSampleLines = sampleLines.Skip(2).Take(2).ToArray();
            Check("recorder schema 3: ralt_m is native radio only, map coords + fingerprint written",
                mapSampleLines.Length == 2
                && mapSampleLines[0].Contains("\"ralt_m\":321.4")
                && mapSampleLines[0].Contains("\"map_x\":0.12346")
                && mapSampleLines[0].Contains("\"map_y\":0.65432")
                && mapSampleLines[0].Contains("\"map_id\":\"air_test\"")
                && mapSampleLines[0].Contains("\"map_info\":\"info=abc\"")
                && mapSampleLines[0].Contains("\"map_af\":\"af:xyz\""));
            Check("recorder schema 3: missing native radio stays absent (terrain not written by HUD)",
                mapSampleLines.Length == 2
                && !mapSampleLines[1].Contains("\"ralt_m\"")
                && mapSampleLines[1].Contains("\"map_x\":0.2")
                && mapSampleLines[1].Contains("\"map_y\":0.3"));
            Check("recorder schema 3: unchanged fingerprint is not repeated every sample",
                mapSampleLines.Length == 2
                && !mapSampleLines[1].Contains("\"map_info\"")
                && !mapSampleLines[1].Contains("\"map_af\"")
                && !mapSampleLines[1].Contains("\"map_id\""));
            Check("recorder: NativeRadioAltM ignores terrain/effective/hold values",
                WtHud.Telemetry.FlightRecorder.NativeRadioAltM(new TelemetrySnapshot { RadioAltM = 500 }) == 500
                && WtHud.Telemetry.FlightRecorder.NativeRadioAltM(
                    new TelemetrySnapshot { RadioAltM = null, TerrainAglM = 80, EffectiveAglM = 80, AglSource = "terrain" }) is null
                && WtHud.Telemetry.FlightRecorder.NativeRadioAltM(new TelemetrySnapshot { RadioAltM = -5 }) is null);
        }
        finally
        {
            if (recPath != null) { try { File.Delete(recPath); } catch { } }
        }

        // ---- 数据中断 gap：阈值纯函数 + 真实记录路径（不依赖游戏）----
        // 阈值是严格 > 1.0 s：正好 1 s 的间隔不算中断，避免和 1 Hz 采样互相误伤。
        // ★ 间隔用单调时间（快照 ElapsedSeconds，来自 Stopwatch），不用墙钟 DateTime。
        const double gapT0 = 10.0;
        Check("data gap threshold is strictly greater than 1 s",
            SampleGapSeconds(null, gapT0) is null
            && SampleGapSeconds(gapT0, gapT0 + 0.4) is null
            && SampleGapSeconds(gapT0, gapT0 + 1.0) is null
            && SampleGapSeconds(gapT0, gapT0 + 1.001) is double gEdge
            && Math.Abs(gEdge - 1.001) < 1e-6);
        Check("data gap log line keeps the documented shape",
            GapLogLine(2.66, 41.2) == "record gap 2.66s at sample t=41.20");

        // 走一遍 UpdateFlightRecording 的真实状态机：开始 → 1.3 s 中断 → 0.4 s 正常 → 收尾，
        // 断言文件里正好一条 gap 事件、样本一条不少。这就是「用假快照做短录制」的等价物；
        // 局限：没接真游戏，只验证记录器语义，不验证 8111 的实际负载。
        string? gapRecPath = null;
        try
        {
            var gapCfg = new HudConfig { RecordEnabled = true, RecordKeep = 200 };
            var gapBaseUtc = DateTime.UtcNow;
            TelemetrySnapshot GapSnap(double t) => new()
            {
                Valid = true, InFlight = true, VehicleType = "selftest-gap",
                ElapsedSeconds = t, TimestampUtc = gapBaseUtc.AddSeconds(t),
                IasKmh = 700, TasKmh = 720, AltM = 3000, VyMs = 1, NyG = 1.1,
            };
            UpdateFlightRecording(gapCfg, GapSnap(0), true);     // 开始记录 + 第一条样本
            gapRecPath = flightRecorder?.FilePath;
            UpdateFlightRecording(gapCfg, GapSnap(1.3), true);   // 距上一条 1.3 s → gap
            UpdateFlightRecording(gapCfg, GapSnap(1.7), true);   // 距上一条 0.4 s → 不写 gap
            UpdateFlightRecording(new HudConfig { RecordEnabled = false }, GapSnap(1.7), true);  // 收尾落盘
            var gapLines = gapRecPath is null ? Array.Empty<string>() : File.ReadAllLines(gapRecPath);
            var gapSamples = gapLines.Count(l => l.Contains("\"type\":\"sample\""));
            var gapEvents = gapLines.Where(l => l.Contains("\"type\":\"event\"")
                                                && l.Contains("\"kind\":\"gap\"")).ToArray();
            Check("recording writes one gap event for a >1 s interruption and keeps sampling",
                gapRecPath is not null && gapSamples == 3 && gapEvents.Length == 1
                && gapEvents[0].Contains("\"gap\":1.3"));
        }
        finally
        {
            // 断言失败也要把记录器收掉，别把半截文件留在 recordings/。
            if (flightRecorder != null)
                UpdateFlightRecording(new HudConfig { RecordEnabled = false },
                    new TelemetrySnapshot { Valid = false }, false);
            if (gapRecPath != null) { try { File.Delete(gapRecPath); } catch { } }
        }

        // ★ 时钟跳变不能误报 gap：墙钟回拨/前跳 1 小时、单调时间正常推进 → 一条 gap 都不写。
        // 反过来单调时间真的中断 2 s 时必须写 gap，而且事件 utc 仍然用这一帧的墙钟时间。
        string? jumpRecPath = null;
        try
        {
            var jumpCfg = new HudConfig { RecordEnabled = true, RecordKeep = 200 };
            var jumpBase = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
            TelemetrySnapshot JumpSnap(double t, DateTime utc) => new()
            {
                Valid = true, InFlight = true, VehicleType = "selftest-jump",
                ElapsedSeconds = t, TimestampUtc = utc,
                IasKmh = 700, TasKmh = 720, AltM = 3000, VyMs = 1, NyG = 1.1,
                HeadingDeg = 90, FuelKg = 900, Fuel0Kg = 1000,
            };
            UpdateFlightRecording(jumpCfg, JumpSnap(0.0, jumpBase), true);
            jumpRecPath = flightRecorder?.FilePath;
            UpdateFlightRecording(jumpCfg, JumpSnap(0.2, jumpBase.AddHours(-1)), true);   // 墙钟回拨 1 h
            UpdateFlightRecording(jumpCfg, JumpSnap(0.4, jumpBase.AddHours(1)), true);    // 墙钟前跳 1 h
            var jumpGapSnap = JumpSnap(2.4, jumpBase.AddSeconds(2.4));                    // 单调时间真的断了 2 s
            UpdateFlightRecording(jumpCfg, jumpGapSnap, true);
            UpdateFlightRecording(new HudConfig { RecordEnabled = false }, jumpGapSnap, true);
            var jumpLines = jumpRecPath is null ? Array.Empty<string>() : File.ReadAllLines(jumpRecPath);
            var jumpGaps = jumpLines
                .Where(l => l.Contains("\"type\":\"event\"") && l.Contains("\"kind\":\"gap\""))
                .ToArray();
            Check("gap uses monotonic time, wall-clock jumps do not create fake gaps",
                jumpRecPath is not null && jumpGaps.Length == 1 && jumpGaps[0].Contains("\"gap\":2"));
            Check("gap event keeps the snapshot wall-clock utc",
                jumpGaps.Length == 1
                && jumpGaps[0].Contains("\"utc\":\""
                    + jumpGapSnap.TimestampUtc.ToString("O", CultureInfo.InvariantCulture) + "\""));
        }
        finally
        {
            if (flightRecorder != null)
                UpdateFlightRecording(new HudConfig { RecordEnabled = false },
                    new TelemetrySnapshot { Valid = false }, false);
            if (jumpRecPath != null) { try { File.Delete(jumpRecPath); } catch { } }
        }

        // ★ 停录不在 recGate 里：Locked 只把 recorder 摘下来返回，Stop（Join 写线程最多 3 s）
        // 由 UpdateFlightRecording 在锁外执行。用钩子断言「Stop 前一刻没持有 recGate、字段已摘下」。
        string? stopProbePath = null;
        try
        {
            var stopCfgOn = new HudConfig { RecordEnabled = true, RecordKeep = 200 };
            var stopCfgOff = new HudConfig { RecordEnabled = false };
            var stopSnap = new TelemetrySnapshot
            {
                Valid = true, InFlight = true, VehicleType = "selftest-stop",
                ElapsedSeconds = 1.0, TimestampUtc = DateTime.UtcNow,
                IasKmh = 500, TasKmh = 520, AltM = 1000, NyG = 1,
            };
            int stopProbeCalls = 0;
            bool stopProbeHeldGate = false, stopProbeDetached = false;
            RecorderStopProbe = _ =>
            {
                stopProbeCalls++;
                if (Monitor.IsEntered(recGate)) stopProbeHeldGate = true;
                if (flightRecorder is null) stopProbeDetached = true;
            };
            UpdateFlightRecording(stopCfgOn, stopSnap, true);    // 开始记录
            stopProbePath = flightRecorder?.FilePath;
            UpdateFlightRecording(stopCfgOff, stopSnap, true);   // 停录（Stop 应在锁外）
            Check("recorder Stop runs outside recGate",
                stopProbeCalls == 1 && !stopProbeHeldGate && stopProbeDetached
                && flightRecorder is null);
        }
        finally
        {
            RecorderStopProbe = null;
            if (flightRecorder != null)
                UpdateFlightRecording(new HudConfig { RecordEnabled = false },
                    new TelemetrySnapshot { Valid = false }, false);
            if (stopProbePath != null) { try { File.Delete(stopProbePath); } catch { } }
        }

        // ---- 全 0 快照（8111 冻结帧）：判定纯函数 + 连续去抖 + 记录端真的跳过 ----
        // 背景：8111 掉线/冻结时会回 valid=true、inflight=false、数值全 0 的帧。写进 jsonl 后
        // FlightLog 报告里会出现冲向 0 的 V 形陡降（t≈31.8 s / 101.6 s）。以下断言覆盖：
        // 判定边界（防误杀）、单帧去抖（防误杀单帧抖动）、连续确认（跳过 + gap 照写）。
        var zeroT0 = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        TelemetrySnapshot FrozenSnap(double t) => new()
        {
            Valid = true, InFlight = false, VehicleType = "selftest-zero",
            ElapsedSeconds = t, TimestampUtc = zeroT0.AddSeconds(t),
        };
        // 真实停在地面：IAS/TAS/Mach/Vy/AoA 都是 0，但高度/油量/航向/Ny 是真实值。
        var groundSnap = new TelemetrySnapshot
        {
            Valid = true, InFlight = false, VehicleType = "selftest-zero",
            ElapsedSeconds = 10, TimestampUtc = zeroT0.AddSeconds(10),
            IasKmh = 0, TasKmh = 0, Mach = 0, AltM = 25, VyMs = 0, AoaDeg = 0, AosDeg = 0,
            NyG = 1.0, RollRateDegS = 0, HeadingDeg = 90, FuelKg = 480, Fuel0Kg = 500,
            PitchDeg = 0.5, BankDeg = 0, RadioAltM = 25,
        };
        Check("zero snapshot needs valid + on-ground + all key values zero",
            ZeroSnapshot.IsZeroSnapshot(FrozenSnap(0))
            // 空中全 0 不在判定范围（8111 冻结帧的签名是 inflight=false）
            && !ZeroSnapshot.IsZeroSnapshot(new TelemetrySnapshot { Valid = true, InFlight = true })
            // 无效帧本来就不写样本，不需要也不应该被判成「全 0」
            && !ZeroSnapshot.IsZeroSnapshot(new TelemetrySnapshot { Valid = false, InFlight = false })
            // 机型提供原生姿态时，显式 0 也算全 0
            && ZeroSnapshot.IsZeroSnapshot(new TelemetrySnapshot
            {
                Valid = true, InFlight = false, PitchDeg = 0, BankDeg = 0,
                TurnRateDegS = 0, RadioAltM = 0,
            }));
        Check("real on-ground sample is not a zero snapshot",
            !ZeroSnapshot.IsZeroSnapshot(groundSnap)
            && !ZeroSnapshot.IsZeroSnapshot(new TelemetrySnapshot
            {
                Valid = true, InFlight = false, AltM = 0, HeadingDeg = 90, FuelKg = 480,
            })
            && !ZeroSnapshot.IsZeroSnapshot(new TelemetrySnapshot
            {
                Valid = true, InFlight = false, NyG = 1.0,
            }));
        Check("zero snapshot log lines keep the documented shape",
            ZeroSnapshot.FirstSkipLogLine == "record: skip zero snapshot"
            && ZeroSnapshot.SkipSummaryLogLine(7) == "record: skip zero x7"
            && ZeroSnapshot.ConfirmAfter == 2);

        // 跳过日志去重 + 5 s 限流（用假 tick 驱动，不依赖真实时钟）：
        // 首条只打一次 → 窗口内静默 → 超过 5 s 打一条汇总，汇总数 = 窗口内累计跳过条数。
        ResetZeroSnapshotGuard();
        Check("zero snapshot skip log is deduped and throttled to one line per 5 s",
            ConsumeZeroSkipLog(2, 1000) == "record: skip zero snapshot"
            && ConsumeZeroSkipLog(1, 3000) is null                   // 5 s 窗口内不再打
            && ConsumeZeroSkipLog(3, 6000) == "record: skip zero x4" // 窗口累计 2+1+3 内已打 2
            && ConsumeZeroSkipLog(1, 7000) is null
            && ConsumeZeroSkipLog(2, 12000) == "record: skip zero x3");
        ResetZeroSnapshotGuard();

        // 连续去抖状态机：单帧全 0 只 Hold（调用方缓冲，正常帧来了补写），连续 2 帧才 Skip。
        var zeroFilter = new ZeroSnapshotFilter();
        Check("zero snapshot filter debounces a single all-zero frame",
            zeroFilter.Offer(groundSnap, out _) == ZeroSnapshotVerdict.Write
            && zeroFilter.Offer(FrozenSnap(0), out int heldSkipped) == ZeroSnapshotVerdict.Hold
            && heldSkipped == 0
            && zeroFilter.Streak == 1
            && zeroFilter.Offer(groundSnap, out int recoveredSkipped) == ZeroSnapshotVerdict.Write
            && recoveredSkipped == 0
            && zeroFilter.Streak == 0
            && zeroFilter.SkippedTotal == 0);
        var zeroFilter2 = new ZeroSnapshotFilter();
        Check("zero snapshot filter confirms consecutive all-zero frames",
            zeroFilter2.Offer(FrozenSnap(0), out _) == ZeroSnapshotVerdict.Hold
            // 确认的那一下把缓冲里的第一帧一起算掉
            && zeroFilter2.Offer(FrozenSnap(1), out int firstConfirm) == ZeroSnapshotVerdict.Skip
            && firstConfirm == 2
            && zeroFilter2.Offer(FrozenSnap(2), out int nextSkip) == ZeroSnapshotVerdict.Skip
            && nextSkip == 1
            && zeroFilter2.SkippedTotal == 3
            && zeroFilter2.Offer(groundSnap, out _) == ZeroSnapshotVerdict.Write
            && zeroFilter2.Streak == 0 && zeroFilter2.SkippedTotal == 3);

        // 记录端到端：真实 → 连续 3 帧全 0 → 真实。全 0 一帧都不进文件，gap 照写。
        string? zeroRecPath = null;
        try
        {
            var zeroCfg = new HudConfig { RecordEnabled = true, RecordKeep = 200 };
            var zeroBase = DateTime.UtcNow;
            TelemetrySnapshot RealSnap(double t) => new()
            {
                Valid = true, InFlight = true, VehicleType = "selftest-zero",
                ElapsedSeconds = t, TimestampUtc = zeroBase.AddSeconds(t),
                IasKmh = 700, TasKmh = 720, AltM = 3000, VyMs = 1, NyG = 1.1,
                HeadingDeg = 90, FuelKg = 900, Fuel0Kg = 1000,
            };
            TelemetrySnapshot FrozenSnapAt(double t) => new()
            {
                Valid = true, InFlight = false, VehicleType = "selftest-zero",
                ElapsedSeconds = t, TimestampUtc = zeroBase.AddSeconds(t),
            };
            UpdateFlightRecording(zeroCfg, RealSnap(0), true);
            zeroRecPath = flightRecorder?.FilePath;
            UpdateFlightRecording(zeroCfg, FrozenSnapAt(1.0), true);   // 全 0 #1 → 缓冲
            UpdateFlightRecording(zeroCfg, FrozenSnapAt(1.5), true);   // 全 0 #2 → 确认跳过
            UpdateFlightRecording(zeroCfg, FrozenSnapAt(2.0), true);   // 全 0 #3 → 跳过
            UpdateFlightRecording(zeroCfg, RealSnap(5.0), true);       // 距上一条已写样本 5 s → gap
            UpdateFlightRecording(new HudConfig { RecordEnabled = false }, RealSnap(5.0), true);
            var zeroLines = zeroRecPath is null ? Array.Empty<string>() : File.ReadAllLines(zeroRecPath);
            var zeroSamples = zeroLines.Where(l => l.Contains("\"type\":\"sample\"")).ToArray();
            var zeroGaps = zeroLines.Where(l => l.Contains("\"type\":\"event\"")
                                               && l.Contains("\"kind\":\"gap\"")).ToArray();
            Check("recording skips confirmed all-zero snapshots but still writes the gap",
                zeroRecPath is not null
                && zeroSamples.Length == 2
                && zeroSamples.All(l => !l.Contains("\"ias_kmh\":0"))
                && zeroGaps.Length == 1 && zeroGaps[0].Contains("\"gap\":5"));
        }
        finally
        {
            if (flightRecorder != null)
                UpdateFlightRecording(new HudConfig { RecordEnabled = false },
                    new TelemetrySnapshot { Valid = false }, false);
            if (zeroRecPath != null) { try { File.Delete(zeroRecPath); } catch { } }
        }

        // 单帧全 0 不能误杀：缓冲起来，下一帧正常就按原时间戳补写，样本一条不少、不写 gap。
        string? singleZeroPath = null;
        try
        {
            var singleCfg = new HudConfig { RecordEnabled = true, RecordKeep = 200 };
            var singleBase = DateTime.UtcNow;
            TelemetrySnapshot RealSnap2(double t) => new()
            {
                Valid = true, InFlight = true, VehicleType = "selftest-zero",
                ElapsedSeconds = t, TimestampUtc = singleBase.AddSeconds(t),
                IasKmh = 700, TasKmh = 720, AltM = 3000, VyMs = 1, NyG = 1.1,
                HeadingDeg = 90, FuelKg = 900, Fuel0Kg = 1000,
            };
            UpdateFlightRecording(singleCfg, RealSnap2(0), true);
            singleZeroPath = flightRecorder?.FilePath;
            UpdateFlightRecording(singleCfg, new TelemetrySnapshot
            {
                Valid = true, InFlight = false, VehicleType = "selftest-zero",
                ElapsedSeconds = 0.5, TimestampUtc = singleBase.AddSeconds(0.5),
            }, true);                                                    // 单帧全 0 → 缓冲
            UpdateFlightRecording(singleCfg, RealSnap2(1.0), true);      // 正常帧 → 补写缓冲帧
            UpdateFlightRecording(new HudConfig { RecordEnabled = false }, RealSnap2(1.0), true);
            var singleLines = singleZeroPath is null ? Array.Empty<string>() : File.ReadAllLines(singleZeroPath);
            var singleSamples = singleLines.Where(l => l.Contains("\"type\":\"sample\"")).ToArray();
            var singleGaps = singleLines.Count(l => l.Contains("\"type\":\"event\"")
                                                    && l.Contains("\"kind\":\"gap\""));
            Check("recording keeps a single all-zero frame (debounce, no data loss)",
                singleZeroPath is not null
                && singleSamples.Length == 3
                && singleSamples.Count(l => l.Contains("\"ias_kmh\":0")) == 1
                && singleGaps == 0);
        }
        finally
        {
            if (flightRecorder != null)
                UpdateFlightRecording(new HudConfig { RecordEnabled = false },
                    new TelemetrySnapshot { Valid = false }, false);
            if (singleZeroPath != null) { try { File.Delete(singleZeroPath); } catch { } }
        }

        // ---- 8111 轮询：专用线程 + 延迟汇总行（回环假 8111，不依赖游戏）----
        // 局限：这是最小的 HTTP/1.1 回环服务器，只证明「线程模型 + 计时 + 汇总行格式」；
        // 不覆盖游戏侧真实负载，也不覆盖 8111 单线程服务端的排队特性。
        Check("poll summary line keeps the documented shape",
            WtHud.Telemetry.TelemetryClient.FormatPollLine(29.4, 12, 48, 120, 2660, 0)
                == "poll: hz=29.4 p50=12ms p95=48ms p99=120ms max=2660ms errors=0");
        var latSamples = new double[100];
        for (int i = 0; i < latSamples.Length; i++) latSamples[i] = i + 1;
        var (latP50, latP95, latP99) = WtHud.Telemetry.TelemetryClient.Percentiles(latSamples, latSamples.Length);
        Check("poll percentiles use nearest rank",
            Math.Abs(latP50 - 50) < 1e-9 && Math.Abs(latP95 - 95) < 1e-9 && Math.Abs(latP99 - 99) < 1e-9);

        try
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int pollPort = ((IPEndPoint)listener.LocalEndpoint).Port;
            const string stateBody = """{"valid":true,"IAS, km/h":800,"TAS, km/h":820,"M":0.7,"H, m":3000,"Vy, m/s":2,"AoA, deg":3,"AoS, deg":0.5,"Ny":1.2,"Mfuel, kg":500,"Mfuel0, kg":1000}""";
            const string indBody = """{"valid":true,"type":"selftest-poll","compass":90,"vario":2}""";
            // 0 = 正常应答；1 = 全部回 500（验证 errors 计数与汇总行）；
            // 2 = 只有 /state 回 500（/indicators 正常，验证「state 失败整轮跳过」）
            var srvMode = new int[1];
            using var srvCts = new System.Threading.CancellationTokenSource();
            var srvThread = new Thread(() =>
            {
                while (!srvCts.IsCancellationRequested)
                {
                    TcpClient conn;
                    try { conn = listener.AcceptTcpClient(); }
                    catch { return; }
                    using (conn)
                    {
                        try
                        {
                            var stream = conn.GetStream();
                            var reader = new StreamReader(stream, Encoding.ASCII, false, 256, leaveOpen: true);
                            string? requestLine = reader.ReadLine();
                            string? header;
                            do { header = reader.ReadLine(); } while (!string.IsNullOrEmpty(header));
                            int mode = System.Threading.Volatile.Read(ref srvMode[0]);
                            bool isStateRequest = requestLine != null && requestLine.Contains("/state");
                            bool fail = mode == 1 || (mode == 2 && isStateRequest);
                            byte[] head;
                            if (fail)
                            {
                                head = Encoding.ASCII.GetBytes(
                                    "HTTP/1.1 500 Internal Server Error\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                                stream.Write(head, 0, head.Length);
                            }
                            else
                            {
                                string body = requestLine != null && requestLine.Contains("/indicators")
                                    ? indBody : stateBody;
                                var payload = Encoding.UTF8.GetBytes(body);
                                head = Encoding.ASCII.GetBytes(
                                    "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: " +
                                    payload.Length.ToString(CultureInfo.InvariantCulture) +
                                    "\r\nConnection: close\r\n\r\n");
                                stream.Write(head, 0, head.Length);
                                stream.Write(payload, 0, payload.Length);
                            }
                            stream.Flush();
                        }
                        catch { }
                    }
                }
            }) { IsBackground = true, Name = "selftest-fake-8111" };
            srvThread.Start();

            var pollSeqs = new List<long>();
            var pollOut = new StringWriter();
            var oldOut = Console.Out;
            int oldWindowMs = WtHud.Telemetry.TelemetryClient.StatsWindowMs;
            WtHud.Telemetry.TelemetryClient? poller = null;
            WtHud.Telemetry.TelemetryClient? pollerZero = null;
            bool pollThreadOk = false;
            int seqBeforeStateFail, seqAfterStateFail;
            int zeroPollCount = 0;
            long zeroPollElapsedMs = 1;
            try
            {
                WtHud.Telemetry.TelemetryClient.StatsWindowMs = 150;   // 自检不等 5 s
                Console.SetOut(pollOut);
                poller = new WtHud.Telemetry.TelemetryClient(5, "http://127.0.0.1:" + pollPort);
                poller.SnapshotReceived += s => { lock (pollSeqs) pollSeqs.Add(s.Seq); };
                poller.Start();
                Thread.Sleep(250);
                var pollThread = poller.PollThread;
                pollThreadOk = pollThread is { IsBackground: true }
                               && pollThread.Priority == ThreadPriority.AboveNormal
                               && pollThread.Name == "telemetry-poll";
                Thread.Sleep(250);
                System.Threading.Volatile.Write(ref srvMode[0], 1);   // 之后回 500 → errors 计数
                Thread.Sleep(500);

                // ★ /state 失败时整轮跳过：只让 /state 回 500、/indicators 正常。
                // 旧行为会拿上一次的 indicators 拼一帧 valid=false 发出来（seq 继续涨），
                // 新行为一帧都不发布。先等 100 ms 让切换前在飞的请求收尾，再取基准。
                System.Threading.Volatile.Write(ref srvMode[0], 2);
                Thread.Sleep(100);
                lock (pollSeqs) seqBeforeStateFail = pollSeqs.Count;
                Thread.Sleep(300);
                lock (pollSeqs) seqAfterStateFail = pollSeqs.Count;

                // ★ 最小轮询间隔：interval=0（overlay 传 0）时不能 100+ Hz 空转。
                // 用回环假 8111 计时：hz 上限 = 1000 / MinCycleMs，留一点调度余量。
                System.Threading.Volatile.Write(ref srvMode[0], 0);
                poller.Dispose();
                poller = null;
                var zeroSeqs = new List<long>();
                pollerZero = new WtHud.Telemetry.TelemetryClient(0, "http://127.0.0.1:" + pollPort);
                pollerZero.SnapshotReceived += s => { lock (zeroSeqs) zeroSeqs.Add(s.Seq); };
                long zeroStartTicks = Environment.TickCount64;
                pollerZero.Start();
                Thread.Sleep(450);
                zeroPollElapsedMs = Math.Max(1, Environment.TickCount64 - zeroStartTicks);
                lock (zeroSeqs) zeroPollCount = zeroSeqs.Count;
            }
            finally
            {
                Console.SetOut(oldOut);
                WtHud.Telemetry.TelemetryClient.StatsWindowMs = oldWindowMs;
                poller?.Dispose();
                pollerZero?.Dispose();
                try { listener.Stop(); } catch { }
                srvThread.Join(1000);
            }
            string pollLog = pollOut.ToString();
            Check("poller runs on its own above-normal background thread", pollThreadOk);
            Check("poller publishes monotonically increasing sequence numbers",
                pollSeqs.Count >= 3 && pollSeqs.Zip(pollSeqs.Skip(1), (x, y) => y > x).All(ok => ok));
            Check("poller logs a latency summary line every window",
                pollLog.Contains("poll: hz=") && pollLog.Contains(" p50=")
                && pollLog.Contains(" p95=") && pollLog.Contains(" errors="));
            Check("poller logs poll errors as a summary instead of spamming",
                pollLog.Contains("poll error:"));
            // /state 失败 → 不 Parse / 不发布 / 不触发 SnapshotReceived（否则会凭空造一帧掉线）
            Check("poller skips the frame when /state fails",
                seqAfterStateFail == seqBeforeStateFail);
            // interval=0 也必须补足最小轮询周期：hz 不超过 1000/MinCycleMs（+ 调度余量）
            double zeroHz = zeroPollCount * 1000.0 / zeroPollElapsedMs;
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"  poll interval=0: {zeroPollCount} frames in {zeroPollElapsedMs} ms -> hz={zeroHz:F1} " +
                $"(cap {1000.0 / WtHud.Telemetry.TelemetryClient.MinCycleMs:F1})"));
            Check("poller enforces the minimum cycle interval when interval is 0",
                zeroPollCount >= 5 && zeroHz <= 1000.0 / WtHud.Telemetry.TelemetryClient.MinCycleMs + 10);
        }
        catch (Exception ex)
        {
            // 受限环境（比如禁止监听回环）不算功能失败，跳过并注明，免得误报。
            Console.WriteLine("  SKIP  poll thread simulation: " + ex.Message);
        }

        // ================= MFD 内置飞行记录分析（0.4.41）=================
        // 契约：FlightLog.exe --mfd-json <log> --out <tmp>，schema=1；数据画在左侧折线图，
        // 右侧统计卡。这一组断言覆盖三层：JSON 解析/兼容性、像素映射、主题统计口径。

        const string mfdJson = """
        {"schema":1,"tool":"FlightLog","tool_version":"0.4.40","source":"selftest.jsonl",
         "meta":{"vehicle":"jh_7a","duration_s":2,"rate_hz":2,"samples":3},
         "flights":[{"index":1,"start_s":0,"end_s":2,"samples":3,"vehicle":"jh_7a",
           "stats":{"max_ias_kmh":1000,"max_tas_kmh":1100,"max_mach":0.9,"max_g":6.5,
             "max_alt_m":5000,"avg_ias_kmh":800,"avg_tas_kmh":880,"avg_mach":0.7,"avg_alt_m":4000,
             "es_range_m":[3000,6000],"es_delta_m":1200,
             "max_ias_filtered_kmh":950,"max_tas_filtered_kmh":1000,
             "avg_filter":{"death_window_s":10,"spike_window_s":30,"spike_sigma":3,
               "excluded_samples":1}},
           "series":{"t":[0,1,2],"ias_kmh":[700,800,900],"tas_kmh":[770,880,990],
             "mach":[0.6,0.7,0.8],"alt_m":[3500,4000,4500],"ralt_m":[null,null,4200],
             "es_m":[3000,4000,5000],"des_dt_ms":[10,null,20],"vy_ms":[5,6,7],
             "aoa_deg":[2,3,4],"ny_g":[1,2,3],"pitch_deg":[1,2,3],"bank_deg":[10,20,30]}}],
         "events":[{"kind":"death","t":1.5,"vehicle":null},
                   {"kind":"spawn","t":1.8,"vehicle":"jh_7a"}]}
        """;

        var mfd = WtHud.UI.Mfd.FlightLogBridge.Parse(mfdJson, out var mfdErr);
        Check("flightlog parses schema 1", mfd is not null && mfdErr is null
                                            && mfd.Flights is { Count: 1 }
                                            && mfd.Flights![0].Samples == 3);
        Check("flightlog keeps stats and null gaps",
            mfd!.Flights![0].Stats!.MaxIasKmh == 1000
            && mfd.Flights[0].Stats!.AvgIasKmh == 800
            && mfd.Flights[0].Stats!.EsRangeM is { Length: 2 }
            && mfd.Flights[0].Stats!.EsRangeM![1] == 6000
            && mfd.Flights[0].Stats!.AvgFilter!.SpikeWindowS == 30
            && mfd.Flights[0].Series!.RaltM![0] is null
            && mfd.Flights[0].Series!.DesDtMs![1] is null
            && mfd.Flights[0].Series!.T![2] == 2);
        Check("flightlog reads events", mfd.Events is { Count: 2 }
                                        && mfd.Events[0].Kind == "death"
                                        && mfd.Events[0].T == 1.5);
        // --mfd-json 的击落事件多一个可选 target 字段：MFD 解析忽略未知字段（schema 仍 1）。
        var mfdKill = WtHud.UI.Mfd.FlightLogBridge.Parse(
            mfdJson.Replace("\"kind\":\"death\",\"t\":1.5",
                "\"kind\":\"kill\",\"t\":1.5,\"target\":\"=FdX= Target\""), out _);
        Check("flightlog tolerates the optional event target field",
            mfdKill?.Events is { Count: 2 } && mfdKill.Events[0].Kind == "kill");

        // schema 版本不同 → 明确报「数据版本不兼容」，不能画出半残数据
        Check("flightlog rejects schema 2",
            WtHud.UI.Mfd.FlightLogBridge.Parse(mfdJson.Replace("\"schema\":1", "\"schema\":2"),
                out var badSchema) is null && badSchema?.Key == "flylog.errSchema");
        Check("flightlog rejects garbage json",
            WtHud.UI.Mfd.FlightLogBridge.Parse("{not json", out var garbage) is null
            && garbage?.Key == "flylog.errSchema");
        // 缺 stats / 各列与 t 不等长（数据被截断）都属于不兼容
        Check("flightlog rejects missing stats",
            WtHud.UI.Mfd.FlightLogBridge.Parse("""{"schema":1,"flights":[{"series":{"t":[0,1],"ias_kmh":[1,2]}}]}""",
                out var noStats) is null && noStats?.Key == "flylog.errSchema");
        Check("flightlog rejects short series",
            WtHud.UI.Mfd.FlightLogBridge.Parse(mfdJson.Replace("\"t\":[0,1,2]", "\"t\":[0,1]"),
                out var shortSeries) is null && shortSeries?.Key == "flylog.errSchema");
        // 错误文案要能查到 L10n（否则 toast 上会直接印出键名）
        Check("flightlog error text is localised",
            new WtHud.UI.Mfd.FlightLogBridge.FlightLogError("flylog.errTimeout").Text
                != "flylog.errTimeout"
            && new WtHud.UI.Mfd.FlightLogBridge.FlightLogError("flylog.errSchema").Text
                != "flylog.errSchema");

        // 进程参数：路径带空格必须原样成为一个参数（ArgumentList 负责转义，这里只锁顺序）
        var mfdArgs = WtHud.UI.Mfd.FlightLogBridge.BuildArguments(@"C:\a b\wtlog.jsonl", @"C:\tmp\mfd out.json");
        Check("flightlog argv keeps paths intact",
            mfdArgs.SequenceEqual(new[]
            {
                "--mfd-json", @"C:\a b\wtlog.jsonl", "--out", @"C:\tmp\mfd out.json",
            }));
        Check("flightlog working dir is the exe folder",
            WtHud.UI.Mfd.FlightLogBridge.WorkingDirectoryFor(@"C:\tools\FlightLog.exe") == @"C:\tools");
        var longErr = WtHud.UI.Mfd.FlightLogBridge.Tail(
            "line one\nline two " + new string('x', 400));
        Check("flightlog stderr tail is one short line",
            longErr.Length <= 184 && longErr.StartsWith("…") && !longErr.Contains('\n'));

        // 记录列表：只认 *.jsonl、按修改时间倒序、超过上限截断
        string? mfdDir = null;
        try
        {
            mfdDir = Path.Combine(Path.GetTempPath(), "wthud-mfd-selftest-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(mfdDir);
            for (var i = 0; i < 3; i++)
            {
                var f = Path.Combine(mfdDir, $"wtlog-2026010{i + 1}-00000{i}-a.jsonl");
                File.WriteAllText(f, "{}\n");
                File.SetLastWriteTimeUtc(f, new DateTime(2026, 1, i + 1, 0, 0, 0, DateTimeKind.Utc));
            }
            File.WriteAllText(Path.Combine(mfdDir, "notes.txt"), "not a log");
            var recs = WtHud.UI.Mfd.FlightLogBridge.ListRecordings(mfdDir, 2);
            Check("flightlog lists newest jsonl first",
                recs.Count == 2
                && recs[0].Name.StartsWith("wtlog-20260103", StringComparison.Ordinal)
                && recs[1].Name.StartsWith("wtlog-20260102", StringComparison.Ordinal));
            Check("flightlog recording row text",
                recs[0].TimeText.Length == 16 && recs[0].TimeText[4] == '-'
                && WtHud.UI.Mfd.FlightLogBridge.FormatSize(512) == "512 B"
                && WtHud.UI.Mfd.FlightLogBridge.FormatSize(1536) == "1.5 KB"
                && WtHud.UI.Mfd.FlightLogBridge.FormatSize(5L * 1024 * 1024) == "5.0 MB");
            Check("flightlog missing folder lists empty",
                WtHud.UI.Mfd.FlightLogBridge.ListRecordings(
                    Path.Combine(mfdDir, "nope"), 30).Count == 0);
        }
        finally
        {
            if (mfdDir != null) { try { Directory.Delete(mfdDir, true); } catch { } }
        }

        // 像素映射：时间 → 横轴、数值 → 纵轴（值越大越靠上），退化区间落中线
        var plotRect = new System.Drawing.RectangleF(100, 50, 400, 200);
        Check("flightlog maps time to x",
            Math.Abs(WtHud.UI.Mfd.FlightLogPlot.MapX(0, 0, 10, plotRect) - 100) < 1e-3
            && Math.Abs(WtHud.UI.Mfd.FlightLogPlot.MapX(10, 0, 10, plotRect) - 500) < 1e-3
            && Math.Abs(WtHud.UI.Mfd.FlightLogPlot.MapX(5, 0, 10, plotRect) - 300) < 1e-3);
        Check("flightlog maps value to y inverted",
            Math.Abs(WtHud.UI.Mfd.FlightLogPlot.MapY(0, 0, 100, plotRect) - 250) < 1e-3
            && Math.Abs(WtHud.UI.Mfd.FlightLogPlot.MapY(100, 0, 100, plotRect) - 50) < 1e-3);
        Check("flightlog degenerate spans sit on the centre line",
            Math.Abs(WtHud.UI.Mfd.FlightLogPlot.MapX(3, 5, 5, plotRect) - 300) < 1e-3
            && Math.Abs(WtHud.UI.Mfd.FlightLogPlot.MapY(3, 5, 5, plotRect) - 150) < 1e-3);
        Check("flightlog padded range encloses the data",
            WtHud.UI.Mfd.FlightLogPlot.PaddedRange(new double?[] { 10, 20 }) is var pr
            && pr.Min < 10 && pr.Max > 20);
        Check("flightlog range ignores nulls",
            WtHud.UI.Mfd.FlightLogPlot.Range(new double?[] { null, 4, double.NaN, 9 }) is { } selRange
            && selRange.Min == 4 && selRange.Max == 9
            && WtHud.UI.Mfd.FlightLogPlot.MaxOf(new double?[] { null, -5, 3 }) == 3);
        var ticks = WtHud.UI.Mfd.FlightLogPlot.NiceTicks(0, 100, 4, out var tickStep);
        Check("flightlog nice ticks are ordered and inside range",
            ticks.Count >= 2 && tickStep > 0
            && ticks.Zip(ticks.Skip(1), (a1, b1) => b1 > a1).All(x => x)
            && ticks[0] >= 0 && ticks[^1] <= 100);
        // 平均过滤：死亡前 10 秒的样本不参与平均（与 FlightLog 的 avg_filter 同口径）
        var deathEvents = mfd.Events!;
        Check("flightlog average drops the death window",
            WtHud.UI.Mfd.FlightLogPlot.MeanFiltered(
                new double?[] { 1, 2, 3, 1000 },
                new double[] { 0, 1, 2, 3 }, deathEvents, 10, 3) == 501.5
            && WtHud.UI.Mfd.FlightLogPlot.MeanFiltered(
                new double?[] { 1, 2, 3, 1000 },
                new double[] { 0, 1, 2, 3 }, null, 10, 3) == 251.5);

        // MAD 尖峰只在「死亡前 30 s 窗口」内生效：窗口内的孤立尖峰剔除，窗口外的机动峰值保留。
        // 100 个样本（t=0..49.5，步长 0.5），death=49：
        //   死亡窗口 [39,49] 去掉 21 个样本 → 79 个候选；
        //   尖峰窗口 [19,49] ∩ 候选 = t=19..38.5 共 40 个，t=25 的 1000 被剔除；
        //   t=5 的 500 在窗口外，必须保留 → 均值 = (77×1 + 500) / 78。
        var spikeTimes = new double[100];
        var spikeVals = new double?[100];
        for (var i = 0; i < 100; i++) { spikeTimes[i] = i * 0.5; spikeVals[i] = 1; }
        spikeVals[10] = 500;        // t = 5：窗口外
        spikeVals[50] = 1000;       // t = 25：窗口内
        var spikeEvents = new[]
        {
            new WtHud.UI.Mfd.FlightLogBridge.FlightLogEvent { Kind = "death", T = 49 },
        };
        Check("flightlog spike filter only runs inside the death window",
            WtHud.UI.Mfd.FlightLogPlot.MeanFiltered(spikeVals, spikeTimes, spikeEvents, 10, 3, 30)
                is double inside && Math.Abs(inside - 577.0 / 78.0) < 1e-9
            && WtHud.UI.Mfd.FlightLogPlot.MeanFiltered(spikeVals, spikeTimes, spikeEvents, 10, 3, 0)
                is double noSpike && Math.Abs(noSpike - 1577.0 / 79.0) < 1e-9
            && WtHud.UI.Mfd.FlightLogPlot.MeanFiltered(spikeVals, spikeTimes, null, 10, 3, 30)
                is double noDeath && Math.Abs(noDeath - 1598.0 / 100.0) < 1e-9);

        // 主题表：7 页、标题/统计标签全部有中英文案，统计卡用 JSON 的 avg_* 与过滤器
        var mfdCfg = new HudConfig();
        Check("flightlog has 7 chart themes", WtHud.UI.Mfd.FlightLogChart.Themes.Count == 7);
        bool mfdThemesOk = true, mfdStatsOk = true;
        foreach (var theme in WtHud.UI.Mfd.FlightLogChart.Themes)
        {
            if (WtHud.UI.L10n.Get(WtHud.UI.LangScope.Screen, theme.TitleKey) == theme.TitleKey)
                mfdThemesOk = false;
            if (theme.Curves().Length == 0) mfdThemesOk = false;
            foreach (var curve in theme.Curves())
                if (WtHud.UI.L10n.Get(WtHud.UI.LangScope.Screen, curve.LabelKey) == curve.LabelKey)
                    mfdThemesOk = false;
            var rows = theme.Stats(mfdCfg, mfd.Flights![0], mfd.Events);
            if (rows.Count == 0) mfdStatsOk = false;
            foreach (var row in rows)
                if (WtHud.UI.L10n.Get(WtHud.UI.LangScope.Screen, row.LabelKey) == row.LabelKey)
                    mfdStatsOk = false;
        }
        Check("every flightlog theme resolves", mfdThemesOk);
        Check("every flightlog stat row resolves", mfdStatsOk);

        var speedRows = WtHud.UI.Mfd.FlightLogChart.Themes[0].Stats(mfdCfg, mfd.Flights![0], mfd.Events);
        Check("flightlog speed stats come from json avg_*",
            speedRows.Count >= 5
            && speedRows[0].LabelKey == "flylog.st.maxIas" && speedRows[0].Value == "1000 km/h"
            && speedRows[1].LabelKey == "flylog.st.avgIas" && speedRows[1].Value == "800 km/h"
            && speedRows[4].LabelKey == "flylog.st.maxMach" && speedRows[4].Value == "0.900");
        var energyRows = WtHud.UI.Mfd.FlightLogChart.Themes[2].Stats(mfdCfg, mfd.Flights[0], mfd.Events);
        Check("flightlog energy stats use es range and filtered dEs",
            energyRows.Any(r => r.LabelKey == "flylog.st.esRange" && r.Value == "3000 m – 6000 m")
            && energyRows.Any(r => r.LabelKey == "flylog.st.esDelta" && r.Value == "+1200 m")
            // t=0/1 落在死亡前 10 s 内被剔除，只剩 des=20 的 t=2
            && energyRows.Any(r => r.LabelKey == "flylog.st.avgDes" && r.Value == "20.0 m/s"));
        // 单位跟随设置：英制/节只影响显示，不改变内部值
        var imperialCfg = new HudConfig { SpeedUnit = 1, LengthUnit = 1 };
        Check("flightlog stats follow the unit settings",
            WtHud.UI.Mfd.FlightLogChart.FmtSpeed(1000, imperialCfg) == "540 kt"
            && WtHud.UI.Mfd.FlightLogChart.FmtLength(1000, imperialCfg) == "3281 ft");

        // 布局：左图约 62%、右侧统计卡约 38%；有右轴时绘图区右侧留刻度位
        var content = new System.Drawing.RectangleF(0, 0, 1000, 500);
        var (chartCol, statsCol) = WtHud.UI.Mfd.FlightLogChart.SplitColumns(content, 1f);
        Check("flightlog layout is 62/38",
            Math.Abs(chartCol.Width / content.Width - 0.62) < 0.02
            && chartCol.Right < statsCol.Left
            && Math.Abs((chartCol.Width + statsCol.Width) / content.Width - 0.98) < 0.02);
        var noRight = WtHud.UI.Mfd.FlightLogChart.PlotRect(chartCol, 1f, false);
        var withRight = WtHud.UI.Mfd.FlightLogChart.PlotRect(chartCol, 1f, true);
        Check("flightlog plot leaves room for axes",
            noRight.Left > chartCol.Left && noRight.Top > chartCol.Top
            && withRight.Width < noRight.Width && noRight.Bottom < chartCol.Bottom);

        // 模块注册：主菜单多一个「记录」，数量取 recordings/ 文件数
        var mfdModule = modules.FirstOrDefault(p => p.TitleKey == "page.flightlog");
        Check("menu has the flight log module",
            mfdModule is not null && mfdModule.LiveCount is not null
            && mfdModule.MenuKey == "page.flightlog"
            && WtHud.UI.L10n.Get(WtHud.UI.LangScope.Screen, "page.flightlog") != "page.flightlog"
            && WtHud.UI.L10n.Get(WtHud.UI.LangScope.Screen, "menu.hint.flightlog") != "menu.hint.flightlog");
        Check("flightlog l10n keys resolve", new[]
        {
            "flylog.title", "flylog.hint.list", "flylog.hint.chart", "flylog.empty",
            "flylog.analyzing", "flylog.theme.speed", "flylog.st.avgIas", "flylog.errSchema",
            "flylog.event.death",
        }.All(k => WtHud.UI.L10n.Get(WtHud.UI.LangScope.Screen, k) != k));
        Check("flightlog help text is shipped",
            !string.IsNullOrWhiteSpace(WtHud.UI.Mfd.HelpDescriptions.Get("page.flightlog", true))
            && !string.IsNullOrWhiteSpace(WtHud.UI.Mfd.HelpDescriptions.Get("page.flightlog", false)));

        // ---- 端到端（默认跳过）：WT_FLIGHTLOG_E2E=1 时真跑一次 FlightLog.exe ----
        // 自检默认不依赖外部工具；回归发布前用这个开关确认「找 exe → 跑进程 → 解析」整条链。
        if (Environment.GetEnvironmentVariable("WT_FLIGHTLOG_E2E") == "1")
        {
            var e2eExe = WtHud.UI.Mfd.FlightLogBridge.FindExecutable();
            Check("flightlog finds FlightLog.exe", e2eExe is not null && File.Exists(e2eExe));
            var e2eLogs = WtHud.UI.Mfd.FlightLogBridge.ListRecordings(
                WtHud.UI.Mfd.FlightLogBridge.PreviewRecordingsFolder(), 5);
            Check("flightlog finds a real recording", e2eLogs.Count > 0);
            if (e2eLogs.Count > 0)
            {
                var e2eResult = WtHud.UI.Mfd.FlightLogBridge.Analyze(e2eLogs[0].Path, out var e2eError);
                Check("flightlog end-to-end analysis",
                    e2eResult is not null && e2eError is null
                    && e2eResult.Flights is { Count: > 0 }
                    && e2eResult.Flights[0].Series?.T is { Length: > 0 });
            }
        }

        // ---- HUD 隐藏状态机（issue #2）：每个来源独立、优先级、Esc/F5 语义、日志 ----
        // 纯逻辑测试：不依赖 Windows / 游戏 / 任何按键状态。
        var hide = new HudHideState();
        Check("hide state starts visible", !hide.IsHidden && hide.ActiveReasons().Count == 0);
        Check("hide reset key defaults to esc",
            new HudConfig().HideResetKey == "ESC"
            && WtHud.Input.KeyBinding.Parse(new HudConfig().HideResetKey, 0x74, "F5").VirtualKey == 0x1B);

        hide.Set(HideReason.Manual, true);
        Check("hide state manual hides", hide.IsHidden && hide.IsSet(HideReason.Manual));
        hide.Set(HideReason.Manual, true);   // 幂等：重复写同一个值不产生第二个来源
        Check("hide state set is idempotent", hide.ActiveReasons().Count == 1);
        hide.Set(HideReason.Manual, false);
        Check("hide state manual release shows", !hide.IsHidden);

        // 多原因叠加：地图 + 记分板同时隐藏时，松开一个不能误放行
        hide.Set(HideReason.Map, true);
        hide.Set(HideReason.Scoreboard, true);
        Check("hide state aggregates reasons",
            hide.IsHidden
            && hide.ActiveReasons().SequenceEqual(new[] { HideReason.Map, HideReason.Scoreboard })
            && hide.LogLine() == "hud hide -> on (map,scoreboard)");
        hide.Set(HideReason.Map, false);
        Check("releasing one reason keeps the other hidden", hide.IsHidden);

        Check("hide state priorities are p0<p1<p2",
            HudHideState.PriorityOf(HideReason.Manual) < HudHideState.PriorityOf(HideReason.View)
            && HudHideState.PriorityOf(HideReason.View) < HudHideState.PriorityOf(HideReason.Map)
            && HudHideState.PriorityOf(HideReason.Map) == HudHideState.PriorityOf(HideReason.Scoreboard));
        Check("hide log pure formatter",
            HudHideState.FormatLog(true, new[] { HideReason.Map, HideReason.Scoreboard })
                == "hud hide -> on (map,scoreboard)"
            && HudHideState.FormatLog(true, Array.Empty<HideReason>()) == "hud hide -> on"
            && HudHideState.FormatLog(false, new[] { HideReason.View }) == "hud hide -> off"
            && HudHideState.ActiveText(new[] { HideReason.View }) == "view");

        // 模拟：按住 M（地图）+ 记分板锁存 + 长按 U + 座舱视角同时生效 → Esc 只清 P2
        hide.Set(HideReason.Map, true);
        hide.Set(HideReason.Manual, true);
        hide.Set(HideReason.View, true);
        var clearedByEsc = hide.ClearAbovePriority(1);
        Check("esc clears only priority above 1",
            clearedByEsc.SequenceEqual(new[] { HideReason.Map, HideReason.Scoreboard })
            && !hide.IsSet(HideReason.Map) && !hide.IsSet(HideReason.Scoreboard)
            && hide.IsSet(HideReason.Manual) && hide.IsSet(HideReason.View) && hide.IsHidden);
        Check("esc is a no-op when only p0/p1 remain",
            hide.ClearAbovePriority(1).Count == 0 && hide.IsHidden);
        Check("hide state log lists the remaining reasons",
            hide.LogLine() == "hud hide -> on (manual,view)");

        var clearedAll = hide.ClearAll();
        Check("f5 clear-all clears p0 and p1 too",
            clearedAll.SequenceEqual(new[] { HideReason.Manual, HideReason.View })
            && !hide.IsHidden && hide.LogLine() == "hud hide -> off"
            && hide.ClearAll().Count == 0);

        // ---- 统一切换边沿（Z / V / TAB / 空速刹车）：一次真实按键只切换一次 ----
        // 背景：Z/V 原来有 180 ms 冷却，快速双击的第二下被吞掉 → 游戏内状态和 HUD 反过来。
        bool prevToggle = false;
        int toggles = 0;
        // 快速双击：按下 → 松开 → 按下 → 松开，必须得到 2 次切换
        if (ToggleEdge(true, false, ref prevToggle)) toggles++;
        if (ToggleEdge(false, false, ref prevToggle)) toggles++;
        if (ToggleEdge(true, false, ref prevToggle)) toggles++;
        if (ToggleEdge(false, false, ref prevToggle)) toggles++;
        Check("toggle edge double click toggles twice", toggles == 2 && !prevToggle);

        // 按住不放：只切一次（不会自动重复），prevDown 停在 true
        prevToggle = false;
        toggles = 0;
        for (var i = 0; i < 5; i++)
            if (ToggleEdge(true, i == 0, ref prevToggle)) toggles++;
        Check("toggle edge hold toggles once", toggles == 1 && prevToggle);
        if (ToggleEdge(false, false, ref prevToggle)) toggles++;
        Check("toggle edge release does not toggle", toggles == 1 && !prevToggle);

        // 两次轮询之间完成的超短按：nowDown=false + PressedSinceLastPoll=true → 一次切换
        prevToggle = false;
        int shortToggles = 0;
        if (ToggleEdge(false, true, ref prevToggle)) shortToggles++;
        if (ToggleEdge(false, false, ref prevToggle)) shortToggles++;
        Check("toggle edge catches a sub-poll tap", shortToggles == 1 && !prevToggle);

        // 按下边沿与短按标志同时为真时也只算一帧（不会按下瞬间切两次）
        prevToggle = false;
        Check("toggle edge press frame counts once",
            ToggleEdge(true, true, ref prevToggle) && prevToggle);

        // ---- 0.5.11 AOA 指示器量纲（自检纯函数 + 运行时映射 + 机型表 + 提示去重 + 日志格式）----
        // 背景：/indicators 的 aoa_indexer1 多数机型是 0–1 归一值，少数（su_34/su_25tm/su_27sm/
        // f_16c/f_5e）是迎角度数；旧代码假设归一，度数机型一动杆就点亮 STALL。
        // 产品决策：**不做系统自动判断**，只在用户按自检键时采样判定。
        static List<AoaIndexerSample> MkSamples(Func<double, double> idxOf, params double[] aoas) =>
            aoas.Select(a => new AoaIndexerSample(idxOf(a), a)).ToList();

        // 度数制：idx = AoA + 1.5° 固定偏置（偏置必须允许：su_34 实测差 1–3°）
        var degSamples = MkSamples(a => a + 1.5, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13);
        var deg = AoaIndexerCheck.Classify(degSamples, 25);
        Check("aoa check: degrees with 1.5deg bias", deg.Ok && deg.Verdict == AoaIndexerVerdict.Degrees);
        // 度数制 + 3° 偏置
        var deg3 = AoaIndexerCheck.Classify(MkSamples(a => a + 3, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12), 25);
        Check("aoa check: degrees with 3deg bias", deg3.Ok && deg3.Verdict == AoaIndexerVerdict.Degrees);
        // 度数制即使 stallAoa 无效（0）也必须能判成度数（归一假设不成立）
        var degNoStall = AoaIndexerCheck.Classify(degSamples, 0);
        Check("aoa check: degrees works without a valid stall aoa",
            degNoStall.Ok && degNoStall.Verdict == AoaIndexerVerdict.Degrees);
        // 归一制：idx = AoA / stallAoa
        var normSamples = MkSamples(a => a / 25.0, 2, 4, 6, 8, 10, 12, 14, 16, 18, 20);
        var norm = AoaIndexerCheck.Classify(normSamples, 25);
        Check("aoa check: normalized machine", norm.Ok && norm.Verdict == AoaIndexerVerdict.Normalized);
        // 噪声：±2° 抖动 → 两种假设都不成立 → 失败（不许乱改配置）
        var noiseSamples = MkSamples(a => a + (Math.Abs(a % 4 - 2) < 0.1 ? 2 : -2),
            2, 3, 4, 5, 6, 7, 8, 9, 10, 11);
        var noise = AoaIndexerCheck.Classify(noiseSamples, 25);
        Check("aoa check: noise fails instead of guessing",
            !noise.Ok && noise.Verdict == AoaIndexerVerdict.Failed);
        // 低迎角不足：跨度 <1.5° 且 |AoA|<3° → 失败
        var lowAoa = MkSamples(a => a, 0, 0.1, 0.2, 0.3, 0.4, 0.5, 0.6, 0.7, 0.8, 0.9);
        var low = AoaIndexerCheck.Classify(lowAoa, 25);
        Check("aoa check: low aoa is not enough", !low.Ok && low.Reason.Contains("迎角变化不足"));
        // 样本不足：9 个有效样本 → 失败
        var few = AoaIndexerCheck.Classify(degSamples.Take(9).ToList(), 25);
        Check("aoa check: too few samples fails", !few.Ok && few.Samples == 9);
        // 坏值（NaN/Inf）不参与计数
        var dirty = degSamples.ToList();
        dirty.Add(new AoaIndexerSample(double.NaN, 5));
        dirty.Add(new AoaIndexerSample(6, double.PositiveInfinity));
        Check("aoa check: non-finite samples ignored",
            AoaIndexerCheck.Classify(dirty, 25).Samples == degSamples.Count);

        // 地面判定：起落架放下 **且** 雷达高度 <30 m
        Check("aoa check ground rule: down and below 30 m",
            AoaIndexerCheck.IsGround(100, 10) && AoaIndexerCheck.IsGround(60, 29.9));
        Check("aoa check ground rule: high or gear up is not ground",
            !AoaIndexerCheck.IsGround(100, 30) && !AoaIndexerCheck.IsGround(0, 5)
            && !AoaIndexerCheck.IsGround(100, null));
        Check("aoa check should-sample matrix",
            AoaIndexerCheck.ShouldSample(true, "su_34", false, AoaIndexerUnit.Default)
            && !AoaIndexerCheck.ShouldSample(true, "su_34", true, AoaIndexerUnit.Default)
            && !AoaIndexerCheck.ShouldSample(false, "su_34", false, AoaIndexerUnit.Default)
            && !AoaIndexerCheck.ShouldSample(true, "", false, AoaIndexerUnit.Default)
            && !AoaIndexerCheck.ShouldSample(true, "su_34", false, AoaIndexerUnit.Degrees)
            && !AoaIndexerCheck.ShouldSample(true, "su_34", false, AoaIndexerUnit.Off));

        // 运行时映射：度数制 stallAoa=25 → AoA 24 报警 / AoA 5 不报警；默认=旧逻辑；关闭=跳过
        double? degNorm24 = AoaIndexerCheck.ToNormalized(24, AoaIndexerUnit.Degrees, 25);
        double? degNorm5 = AoaIndexerCheck.ToNormalized(5, AoaIndexerUnit.Degrees, 25);
        Check("aoa runtime: degrees 24 of 25 warns",
            degNorm24 is double n24 && Math.Abs(n24 - 0.96) < 1e-9
            && AoaIndexerCheck.LevelOf(n24) == 1);
        Check("aoa runtime: degrees 5 of 25 stays quiet",
            degNorm5 is double n5 && AoaIndexerCheck.LevelOf(n5) == 0);
        Check("aoa runtime: degrees 24.5 of 25 is level 2",
            AoaIndexerCheck.ToNormalized(24.5, AoaIndexerUnit.Degrees, 25) is double n245
            && AoaIndexerCheck.LevelOf(n245) == 2);
        Check("aoa runtime: default unit keeps the old thresholds",
            AoaIndexerCheck.ToNormalized(0.91, AoaIndexerUnit.Default, 25) == 0.91
            && AoaIndexerCheck.ToNormalized(0.5, AoaIndexerUnit.Default, 25) == 0.5
            && AoaIndexerCheck.LevelOf(0.9) == 0        // 旧逻辑是 >0.9，边界不算
            && AoaIndexerCheck.LevelOf(0.91) == 1
            && AoaIndexerCheck.LevelOf(0.98) == 2);
        Check("aoa runtime: off skips the indexer branch",
            AoaIndexerCheck.ToNormalized(24, AoaIndexerUnit.Off, 25) is null
            && AoaIndexerCheck.ToNormalized(0.95, AoaIndexerUnit.Off, 25) is null);
        Check("aoa runtime: degrees without a valid stall aoa falls back to raw value",
            AoaIndexerCheck.ToNormalized(1.2, AoaIndexerUnit.Degrees, 0) == 1.2);

        // 机型表：默认全 0（未自检 = 0.5.10 行为）、自检结果写 per-airframe、手动覆盖优先
        var aoaCfg = new HudConfig();
        Check("aoa indexer defaults to normalized and unbound key",
            aoaCfg.AoaIndexerUnit == 0 && aoaCfg.AoaIndexerCheckKey == ""
            && WtHud.Hud.EffectiveSettings.AoaIndexerUnit(aoaCfg, "su_34") == AoaIndexerUnit.Default
            && WtHud.Hud.EffectiveSettings.AoaIndexerUnit(aoaCfg, null) == AoaIndexerUnit.Default);
        // 模拟自检成功后的落盘动作：row.aoaIndexer=1 + row.aoaIndexerAuto=1
        WtHud.Hud.SettingsRouter.SetFor(aoaCfg, "su_34", "row.aoaIndexer", 1);
        WtHud.Hud.SettingsRouter.SetFor(aoaCfg, "su_34", "row.aoaIndexerAuto", 1);
        Check("aoa indexer self-check result reads back per airframe",
            WtHud.Hud.EffectiveSettings.AoaIndexerUnit(aoaCfg, "su_34") == AoaIndexerUnit.Degrees
            && WtHud.Hud.EffectiveSettings.AoaIndexerUnit(aoaCfg, "f_16c_block_52_aesa") == AoaIndexerUnit.Default
            && WtHud.Hud.SettingsRouter.GetFor(aoaCfg, "su_34", "row.aoaIndexerAuto", out var aoaAuto) && aoaAuto == 1);
        // JSON 往返：配置里的机型表真的是 "row.aoaIndexer": 1
        string? aoaJsonPath = null;
        try
        {
            aoaJsonPath = Path.Combine(Path.GetTempPath(), "wthud-aoa-selftest-" + Guid.NewGuid().ToString("N") + ".json");
            var aoaSave = aoaCfg.SaveTo(aoaJsonPath);
            var aoaJson = File.ReadAllText(aoaJsonPath);
            var aoaRound = System.Text.Json.JsonSerializer.Deserialize<HudConfig>(aoaJson);
            Check("aoa indexer airframe table round-trips through json",
                aoaSave.Ok && aoaJson.Contains("\"row.aoaIndexer\": 1")
                && aoaJson.Contains("\"row.aoaIndexerAuto\": 1")
                && aoaRound is not null
                && WtHud.Hud.EffectiveSettings.AoaIndexerUnit(aoaRound, "su_34") == AoaIndexerUnit.Degrees);
        }
        finally
        {
            if (aoaJsonPath != null) { try { File.Delete(aoaJsonPath); } catch { } }
        }
        // 手动覆盖优先：全局关闭也压不过该机型的自检结果；再手动改就把自检结果顶掉
        aoaCfg.AoaIndexerUnit = 2;
        Check("aoa indexer: global default never overrides the airframe result",
            WtHud.Hud.EffectiveSettings.AoaIndexerUnit(aoaCfg, "su_34") == AoaIndexerUnit.Degrees);
        WtHud.Hud.SettingsRouter.SetFor(aoaCfg, "su_34", "row.aoaIndexer", 2);
        Check("aoa indexer: manual airframe override wins",
            WtHud.Hud.EffectiveSettings.AoaIndexerUnit(aoaCfg, "su_34") == AoaIndexerUnit.Off);
        // 手改 json 写成 9：回落默认（旧行为），不是崩溃/乱选
        WtHud.Hud.SettingsRouter.SetFor(aoaCfg, "j_16", "row.aoaIndexer", 9);
        Check("aoa indexer: out-of-range value falls back to default",
            WtHud.Hud.EffectiveSettings.AoaIndexerUnit(aoaCfg, "j_16") == AoaIndexerUnit.Default);

        // 疑似度数制：只提示一次/机型，只提示不改配置
        Check("aoa suspected degrees fires once per airframe",
            TakeSuspectedDegreesHint("selftest-aoa-suspect-1", AoaIndexerUnit.Default, 4.41)
            && !TakeSuspectedDegreesHint("selftest-aoa-suspect-1", AoaIndexerUnit.Default, 4.41)
            && TakeSuspectedDegreesHint("selftest-aoa-suspect-2", AoaIndexerUnit.Default, 4.41));
        Check("aoa suspected degrees ignores normal readings and other units",
            !TakeSuspectedDegreesHint("selftest-aoa-suspect-3", AoaIndexerUnit.Default, 0.8)
            && !TakeSuspectedDegreesHint("selftest-aoa-suspect-4", AoaIndexerUnit.Degrees, 4.41));

        // 日志格式：LEVEL: [机型] HH:mm:ss.fff key=value… 中文内容
        var logStamp = new DateTime(2026, 11, 27, 19, 5, 12, 345);
        Check("log format: WARN row matches the spec",
            Log.Format(LogLevel.Warn, "su_34", logStamp, "疑似度数制", ("idx", "4.41"), ("AoA", "5.6"))
            == "WARN: [su_34] 19:05:12.345 idx=4.41 AoA=5.6 疑似度数制");
        Check("log format: empty vehicle is a dash",
            Log.Format(LogLevel.Error, "", logStamp, "配置加载失败")
            == "ERROR: [-] 19:05:12.345 配置加载失败"
            && Log.Format(LogLevel.Info, null, logStamp, "失速告警")
            == "INFO: [-] 19:05:12.345 失速告警");
        Check("log format: no fields leaves a single space",
            Log.Format(LogLevel.Info, "f-16a", logStamp, "超速告警") == "INFO: [f-16a] 19:05:12.345 超速告警"
            && Log.Format(LogLevel.Warn, "f-16a", logStamp, "热键注册失败", ("key", "F10"))
            == "WARN: [f-16a] 19:05:12.345 key=F10 热键注册失败");
        Check("log level text",
            Log.LevelText(LogLevel.Info) == "INFO" && Log.LevelText(LogLevel.Warn) == "WARN"
            && Log.LevelText(LogLevel.Error) == "ERROR");
        Check("log numbers are invariant", Log.Num(4.41) == "4.41" && Log.Num(-12.0, "F0") == "-12");

        // HUD 一次性提示：显示 / 到期不显示（AOA 自检结果与疑似度数制都走它）
        var noticeOpt = new HudOptions();
        noticeOpt.ShowNotice("AOA 指示器：度数（已保存）", warn: false);
        var noticePrims = new HudGeometry(noticeOpt, new HudCalibration { VerticalFovDeg = 45 })
            .Build(new TelemetrySnapshot { Valid = true, InFlight = true }, default, 1920, 1080);
        Check("hud notice draws its text",
            noticePrims.Any(p => p.Kind == HudPrimKind.Text && p.Text.Contains("AOA 指示器")));
        noticeOpt.NoticeUntilTicks = Environment.TickCount64 - 1;
        var expiredPrims = new HudGeometry(noticeOpt, new HudCalibration { VerticalFovDeg = 45 })
            .Build(new TelemetrySnapshot { Valid = true, InFlight = true }, default, 1920, 1080);
        Check("hud notice disappears after it expires",
            !expiredPrims.Any(p => p.Kind == HudPrimKind.Text && p.Text.Contains("AOA 指示器")));

        // ---- 0.5.11 第二批：导引头/瞄准吊舱视角、人在回路隐藏、blk 双套导入 ----
        // 视角状态机的真值表（纯函数，不依赖 Windows/游戏）。
        var third = new ViewState(ViewKind.Third, 1);
        var cockpit = new ViewState(ViewKind.Cockpit, 1);
        var nose = new ViewState(ViewKind.Nose, 1);
        var seeker = new ViewState(ViewKind.Seeker, 1);
        var pod1 = new ViewState(ViewKind.Pod, 1);
        var pod2 = new ViewState(ViewKind.Pod, 2);

        // V 序列：总开关关 = 旧序列（0.5.10 行为一字不差）
        Check("view next: pod views off keeps the old 3-step cycle",
            PodViewState.Next(third, false, true, 1) == cockpit
            && PodViewState.Next(cockpit, false, true, 1) == nose
            && PodViewState.Next(nose, false, true, 1) == third);
        // V 序列：seeker 开，N=1
        Check("view next: seeker on, one pod",
            PodViewState.Next(third, true, true, 1) == seeker
            && PodViewState.Next(seeker, true, true, 1) == pod1
            && PodViewState.Next(pod1, true, true, 1) == cockpit
            && PodViewState.Next(cockpit, true, true, 1) == nose
            && PodViewState.Next(nose, true, true, 1) == third);
        // V 序列：seeker 开，N=2
        Check("view next: seeker on, two pods",
            PodViewState.Next(pod1, true, true, 2) == pod2
            && PodViewState.Next(pod2, true, true, 2) == cockpit);
        // V 序列：seeker 关，N=2
        Check("view next: seeker off",
            PodViewState.Next(third, true, false, 2) == pod1
            && PodViewState.Next(pod1, true, false, 2) == pod2
            && PodViewState.Next(pod2, true, false, 2) == cockpit);
        // 吊舱数量越界/手改 0：夹到 1..2，不崩溃不跳视角
        Check("view next: pod count is clamped",
            PodViewState.Next(third, true, true, 0) == seeker
            && PodViewState.Next(pod1, true, true, 0) == cockpit
            && PodViewState.ClampPodCount(9) == PodViewState.MaxPods
            && PodViewState.ClampPodCount(-3) == 1);
        // 状态收敛：关总开关只收外部相机（座舱/机头保留），seeker 关闭时从导引头回第三人称
        Check("view normalize: disabling pods only drops pod cameras",
            PodViewState.Normalize(pod2, false, true, 2) == third
            && PodViewState.Normalize(seeker, false, true, 2) == third
            && PodViewState.Normalize(cockpit, false, true, 2) == cockpit
            && PodViewState.Normalize(nose, false, true, 2) == nose);
        Check("view normalize: seeker quick toggle falls back to third",
            PodViewState.Normalize(seeker, true, false, 2) == third
            && PodViewState.Normalize(pod1, true, false, 2) == pod1);
        Check("view normalize: pod index clamps to the configured count",
            PodViewState.Normalize(pod2, true, true, 1) == pod1);

        // 直键：幂等（再按不变化、不退出）
        Check("view direct: seeker key is idempotent",
            PodViewState.JumpSeeker(third, true, true) == seeker
            && PodViewState.JumpSeeker(seeker, true, true) == seeker
            && PodViewState.JumpSeeker(cockpit, true, true) == seeker);
        Check("view direct: seeker key inert when disabled",
            PodViewState.JumpSeeker(third, false, true) == third
            && PodViewState.JumpSeeker(third, true, false) == third);
        Check("view direct: pod key is idempotent",
            PodViewState.JumpPodFirst(third, true) == pod1
            && PodViewState.JumpPodFirst(pod2, true) == pod1
            && PodViewState.JumpPodFirst(third, false) == third);
        Check("view direct: third-person key always lands on third",
            PodViewState.JumpThird(seeker) == third && PodViewState.JumpThird(pod2) == third
            && PodViewState.JumpThird(nose) == third);

        // 吊舱/第三人称同键（Ctrl+V）四种状态
        Check("view combo: same key toggles pod <-> third",
            PodViewState.ApplyPodTps(pod1, true, true, true, false) == third
            && PodViewState.ApplyPodTps(pod2, true, true, false, true) == third
            && PodViewState.ApplyPodTps(third, true, true, true, false) == pod1
            && PodViewState.ApplyPodTps(seeker, true, true, true, false) == third
            && PodViewState.ApplyPodTps(cockpit, true, true, false, true) == third
            && PodViewState.ApplyPodTps(nose, true, true, true, false) == third);
        Check("view combo: no press is a no-op and disabled is inert",
            PodViewState.ApplyPodTps(pod1, true, true, false, false) == pod1
            && PodViewState.ApplyPodTps(third, false, true, true, false) == third);
        // 两键不同：各自直跳，互不影响
        Check("view direct keys differ: pod and tps are independent",
            PodViewState.ApplyPodTps(cockpit, true, false, true, false) == pod1
            && PodViewState.ApplyPodTps(pod1, true, false, false, true) == third
            && PodViewState.ApplyPodTps(third, true, false, false, false) == third);
        // 同帧主/备用键都按到（同键去重）：只 toggle 一次，不会互相抵消
        Check("view keys dedupe a same-frame double edge",
            PodViewState.Toggle(false, true, true) && !PodViewState.Toggle(true, true, true)
            && !PodViewState.Toggle(false, false, false));

        // 视角隐藏规则：外部相机总隐藏；座舱/机头看开关；第三人称显示
        Check("view hide: pod camera always hides the HUD",
            PodViewState.HidesHud(seeker, false, false) && PodViewState.HidesHud(pod2, false, false)
            && !PodViewState.HidesHud(third, true, true));
        Check("view hide: cockpit/nose follow their switches",
            PodViewState.HidesHud(cockpit, true, false) && !PodViewState.HidesHud(cockpit, false, false)
            && PodViewState.HidesHud(nose, false, true) && !PodViewState.HidesHud(nose, false, false));

        // 导引头快速开关：翻转 + 关闭时回第三人称
        Check("seeker quick toggle flips the state",
            PodViewState.ToggleSeeker(false) && !PodViewState.ToggleSeeker(true));
        Check("seeker quick toggle forces third person when it closes on the seeker view",
            PodViewState.Normalize(seeker, true, PodViewState.ToggleSeeker(true), 1) == third);

        // 人在回路隐藏：P1 独立锁存、Esc(P2 清理) 不清、F5/失焦(ClearAll) 清
        var manHide = new HudHideState();
        manHide.Set(HideReason.ManLoop, true);
        Check("manloop hide: latches and shows in the log",
            manHide.IsHidden && manHide.IsSet(HideReason.ManLoop)
            && manHide.LogLine() == "hud hide -> on (manloop)");
        Check("manloop hide: Esc cleanup (P2) keeps it",
            manHide.ClearAbovePriority(1).Count == 0 && manHide.IsSet(HideReason.ManLoop));
        Check("manloop hide: priority is P1 like the view reason",
            HudHideState.PriorityOf(HideReason.ManLoop) == HudHideState.PriorityOf(HideReason.View));
        var manCleared = manHide.ClearAll();
        Check("manloop hide: F5/focus-loss clear-all clears it",
            manCleared.Contains(HideReason.ManLoop) && !manHide.IsHidden);
        Check("manloop hide: idempotent set",
            SetAndCount(manHide, HideReason.ManLoop, true) == 1);
        static int SetAndCount(HudHideState state, HideReason reason, bool hidden)
        {
            state.Set(reason, hidden);
            state.Set(reason, hidden);
            return state.ActiveReasons().Count;
        }

        // 空字符串键 = 不绑定：VirtualKey 0，永不触发，也不会和别的空键「同键」
        var emptyKey = WtHud.Input.KeyBinding.Parse(null, 0, "");
        var emptyKey2 = WtHud.Input.KeyBinding.Parse("   ", 0, "");
        var vKey = WtHud.Input.KeyBinding.Parse("V", 0x56, "V");
        Check("empty key bindings never fire",
            emptyKey.VirtualKey == 0 && emptyKey2.VirtualKey == 0
            && !emptyKey.IsDown() && !emptyKey.PressedSinceLastPoll()
            && !emptyKey.SameAs(emptyKey2));
        Check("key same-as compares modifier state",
            vKey.SameAs(WtHud.Input.KeyBinding.Parse("V", 0x56, "V"))
            && !vKey.SameAs(WtHud.Input.KeyBinding.Parse("CTRL+V", 0x56, "CTRL+V"))
            && !vKey.SameAs(emptyKey2));

        // 键位冲突：同一组合键不能绑两个动作；吊舱/第三人称是同键组合，属白名单
        var conflictCfg = new HudConfig();                 // 默认 HoldHideKey = U
        Check("key conflict: U already used by hold-hide",
            WtHud.Input.KeyConflicts.FindConflict(conflictCfg, "ManLoopKey", "U") is { Field: "HoldHideKey" });
        Check("key conflict: same key different modifiers is fine",
            WtHud.Input.KeyConflicts.FindConflict(conflictCfg, "ManLoopKey", "CTRL+U") is null);
        conflictCfg.PodViewKey = "K";
        conflictCfg.TpsViewKey = "K";
        Check("key conflict: pod/tps same-key combo is allowed",
            WtHud.Input.KeyConflicts.FindConflict(conflictCfg, "TpsViewKey", "K") is null);
        conflictCfg.HoldHideKey = "H";
        conflictCfg.ManLoopKey = "H";
        Check("key conflict: duplicate pair is reported by All",
            WtHud.Input.KeyConflicts.All(conflictCfg).Any(p =>
                (p.A.Field == "HoldHideKey" && p.B.Field == "ManLoopKey")
                || (p.A.Field == "ManLoopKey" && p.B.Field == "HoldHideKey")));

        // blk 双套导入：主键 + 直升机键、导引头/吊舱/第三人称、Ctrl+E/U、同键去重
        const string blkPod = """
        ID_AIR_BRAKE { keyboardKey:i=35; }
        ID_AIR_BRAKE_HELICOPTER { keyboardKey:i=36; }
        ID_CAMERA_SEEKER { keyboardKey:i=29; keyboardKey:i=18; }
        ID_CAMERA_OPTICS { keyboardKey:i=29; keyboardKey:i=22; }
        ID_CAMERA_TPS { keyboardKey:i=16; }
        ID_CAMERA_SHELL_FPV { keyboardKey:i=47; }
        ID_CAMERA_SHELL_FPV_HELICOPTER { keyboardKey:i=47; }
        """;
        var blkMap = WtHud.Input.WtControlsFile.Parse(blkPod);
        var podCfg = new HudConfig();
        var podSum = WtHud.Input.WtControlsImport.Apply(podCfg, blkMap, WtHud.UI.Lang.Zh);
        Check("blk import: airbrake main and helicopter keys are separate",
            podCfg.AirbrakeKey == "H" && podCfg.AirbrakeKeyHeli == "J");
        Check("blk import: seeker/pod/tps actions map with modifiers",
            podCfg.SeekerViewKey == "CTRL+E" && podCfg.PodViewKey == "CTRL+U" && podCfg.TpsViewKey == "Q");
        Check("blk import: man-loop keys colliding with the view key are skipped",
            podCfg.ManLoopKey == "" && podCfg.ManLoopKeyHeli == "");
        Check("blk import: conflict is reported instead of silently binding",
            podSum.Contains("主键=H") && podSum.Contains("直升机键=J")
            && podSum.Contains("冲突未导入"));
        // 主动作没有、只有 _HELICOPTER 变体时兜底取变体，并在提示里说明
        var heliOnlyCfg = new HudConfig();
        var heliOnlySum = WtHud.Input.WtControlsImport.Apply(heliOnlyCfg,
            new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase)
            {
                ["ID_CAMERA_SEEKER_HELICOPTER"] = new[] { 18 },      // E
            }, WtHud.UI.Lang.Zh);
        Check("blk import: heli variant is used as a fallback",
            heliOnlyCfg.SeekerViewKey == "E" && heliOnlySum.Contains("直升机变体"));
        // 吊舱/第三人称同键：这是 Ctrl+V 组合模式，提示里要说清
        var comboSum = WtHud.Input.WtControlsImport.Apply(new HudConfig(),
            new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase)
            {
                ["ID_CAMERA_OPTICS"] = new[] { 29, 47 },             // CTRL+V
                ["ID_CAMERA_TPS"] = new[] { 29, 47 },                // CTRL+V
            }, WtHud.UI.Lang.Zh);
        Check("blk import: pod/tps sharing one key is reported as combo mode",
            comboSum.Contains("组合键"));

        // ---- 1.0.0 .blk import: mouseButton -> MOUSE1-5 (+ modifiers), ID_HIDE_HUD -> ShowKey,
        //      new-slot conflict detection (AimHoldKey=MOUSE2 default), wheel-only reporting ----
        Check("blk mouseButton names: 0/1/2/5/6 -> MOUSE1..5, wheel 3/4 unsupported",
            WtHud.Input.WtControlsFile.MouseButtonName(0) == "MOUSE1"
            && WtHud.Input.WtControlsFile.MouseButtonName(1) == "MOUSE2"
            && WtHud.Input.WtControlsFile.MouseButtonName(2) == "MOUSE3"
            && WtHud.Input.WtControlsFile.MouseButtonName(5) == "MOUSE4"
            && WtHud.Input.WtControlsFile.MouseButtonName(6) == "MOUSE5"
            && WtHud.Input.WtControlsFile.MouseButtonName(3) is null
            && WtHud.Input.WtControlsFile.MouseButtonName(4) is null);
        const string blkNew = """
        ID_HIDE_HUD { keyboardKey:i=199; }
        ID_AIR_BRAKE { mouseButton:i=5; }
        ID_AIR_BRAKE_HELICOPTER { keyboardKey:i=36; }
        ID_MPSTATSCREEN { keyboardKey:i=29; keyboardKey:i=49; }
        ID_CAMERA_SEEKER { mouseButton:i=3; }
        ID_CAMERA_OPTICS { keyboardKey:i=29; mouseButton:i=2; }
        ID_CAMERA_TPS { mouseButton:i=6; }
        ID_CAMERA_SHELL_FPV { keyboardKey:i=56; mouseButton:i=0; }
        ID_CAMERA_SHELL_FPV_HELICOPTER { keyboardKey:i=45; }
        """;
        var newCfg = new HudConfig();
        var newMap = WtHud.Input.WtControlsFile.ParseDetailed(blkNew);
        var newSum = WtHud.Input.WtControlsImport.Apply(newCfg, newMap, WtHud.UI.Lang.Zh);
        Check("blk import 1.0: HUD-only ID_HIDE_HUD must NOT be imported into ShowKey",
            newCfg.ShowKey == "F10" && !newSum.Contains("显示 HUD"));
        Check("blk import 1.0: mouse buttons import with modifiers into the right fields",
            newCfg.AirbrakeKey == "MOUSE4" && newCfg.AirbrakeKeyHeli == "J"
            && newCfg.PodViewKey == "CTRL+MOUSE3" && newCfg.TpsViewKey == "MOUSE5"
            && newCfg.ManLoopKey == "ALT+MOUSE1" && newCfg.ManLoopKeyHeli == "X"
            && newCfg.ScoreboardKey == "CTRL+N" && newCfg.SeekerViewKey == "");
        Check("blk import 1.0: wheel-only action is reported, others still imported",
            newSum.Contains("仅鼠标滚轮/手柄") && newSum.Contains("导引头视角")
            && newSum.Contains("减速板·主键=MOUSE4"));
        var mouseConflictCfg = new HudConfig();
        var mouseConflictSum = WtHud.Input.WtControlsImport.Apply(mouseConflictCfg,
            WtHud.Input.WtControlsFile.ParseDetailed("ID_AIR_BRAKE { mouseButton:i=1; }"), WtHud.UI.Lang.Zh);
        Check("blk import 1.0: mouse binding conflicting with AimHoldKey is skipped with a note",
            mouseConflictCfg.AirbrakeKey == "H" && mouseConflictSum.Contains("键位冲突")
            && mouseConflictSum.Contains("MOUSE2"));

        // PCv5.blk 的真实键盘值（减速板/计分板/导引头/吊舱/第三人称/人在回路；ID_HIDE_HUD 不导入）。
        // HoldHideKey 默认 U 与 PCv5 的 ManLoopKeyHeli=U 同键；这里清空它来单独核对全部映射，
        // 默认配置下的同键会被冲突检测拦下（见下一条）。
        const string blkPcv5 = """
        ID_HIDE_HUD { keyboardKey:i=199; }
        ID_AIR_BRAKE { keyboardKey:i=48; }
        ID_AIR_BRAKE_HELICOPTER { keyboardKey:i=48; }
        ID_MPSTATSCREEN { keyboardKey:i=29; keyboardKey:i=49; }
        ID_CAMERA_SEEKER { keyboardKey:i=29; keyboardKey:i=16; }
        ID_CAMERA_OPTICS { keyboardKey:i=29; keyboardKey:i=47; }
        ID_CAMERA_TPS { keyboardKey:i=29; keyboardKey:i=47; }
        ID_CAMERA_SHELL_FPV { keyboardKey:i=29; keyboardKey:i=18; }
        ID_CAMERA_SHELL_FPV_HELICOPTER { keyboardKey:i=22; }
        """;
        var pcv5Cfg = new HudConfig { HoldHideKey = "" };
        var pcv5Sum = WtHud.Input.WtControlsImport.Apply(pcv5Cfg,
            WtHud.Input.WtControlsFile.ParseDetailed(blkPcv5), WtHud.UI.Lang.Zh);
        Check("blk import PCv5: game actions only; ShowKey/HOME stays untouched and ManLoopHeli/U imports",
            pcv5Cfg.ShowKey == "F10" && !pcv5Sum.Contains("显示 HUD")
            && pcv5Cfg.AirbrakeKey == "B" && pcv5Cfg.AirbrakeKeyHeli == "B"
            && pcv5Cfg.ScoreboardKey == "CTRL+N" && pcv5Cfg.SeekerViewKey == "CTRL+Q"
            && pcv5Cfg.PodViewKey == "CTRL+V" && pcv5Cfg.TpsViewKey == "CTRL+V"
            && pcv5Cfg.ManLoopKey == "CTRL+E" && pcv5Cfg.ManLoopKeyHeli == "U"
            && pcv5Sum.Contains("主键与直升机键相同") && pcv5Sum.Contains("组合键"));
        var pcv5DefaultCfg = new HudConfig();
        var pcv5DefaultSum = WtHud.Input.WtControlsImport.Apply(pcv5DefaultCfg,
            WtHud.Input.WtControlsFile.ParseDetailed(blkPcv5), WtHud.UI.Lang.Zh);
        Check("blk import PCv5: default config keeps HoldHideKey=U and reports ManLoopKeyHeli conflict",
            pcv5DefaultCfg.ShowKey == "F10" && pcv5DefaultCfg.HoldHideKey == "U"
            && pcv5DefaultCfg.ManLoopKeyHeli == "" && pcv5DefaultSum.Contains("冲突未导入")
            && pcv5DefaultCfg.ManLoopKey == "CTRL+E");

        // 新配置项 JSON 往返（名称必须稳定，老配置缺键 = 默认值）
        var podJsonCfg = new HudConfig
        {
            PodViewEnabled = true,
            PodViewCount = 2,
            SeekerViewEnabled = false,
            SeekerViewKey = "CTRL+E",
            PodViewKey = "CTRL+U",
            TpsViewKey = "Q",
            SeekerToggleKey = "CTRL+SHIFT+S",
            ManLoopKey = "V",
            ManLoopKeyHeli = "B",
            AirbrakeKeyHeli = "J",
        };
        string? podJsonPath = null;
        try
        {
            podJsonPath = Path.Combine(Path.GetTempPath(), "wthud-pod-selftest-" + Guid.NewGuid().ToString("N") + ".json");
            var podSave = podJsonCfg.SaveTo(podJsonPath);
            var podJson = File.ReadAllText(podJsonPath);
            var podRound = System.Text.Json.JsonSerializer.Deserialize<HudConfig>(podJson);
            Check("pod view config round-trips through json",
                podSave.Ok && podRound is not null
                && podRound.PodViewEnabled && podRound.PodViewCount == 2 && !podRound.SeekerViewEnabled
                && podRound.SeekerViewKey == "CTRL+E" && podRound.PodViewKey == "CTRL+U"
                && podRound.TpsViewKey == "Q" && podRound.SeekerToggleKey == "CTRL+SHIFT+S"
                && podRound.ManLoopKey == "V" && podRound.ManLoopKeyHeli == "B"
                && podRound.AirbrakeKeyHeli == "J");
            Check("pod view defaults: disabled, one pod, seeker on, keys unbound",
                new HudConfig() is { PodViewEnabled: false, PodViewCount: 1, SeekerViewEnabled: true }
                && new HudConfig().SeekerViewKey == "" && new HudConfig().PodViewKey == ""
                && new HudConfig().TpsViewKey == "" && new HudConfig().SeekerToggleKey == ""
                && new HudConfig().ManLoopKey == "" && new HudConfig().ManLoopKeyHeli == "");
        }
        finally
        {
            if (podJsonPath != null) { try { File.Delete(podJsonPath); } catch { } }
        }

        // ---- 0.6 自定义骨架：表达式 / 分类 / 配置档 / 独立 JSON ----
        var exprSnap = new TelemetrySnapshot
        {
            IasKmh = 250, AltM = 1000, VyMs = 5, NyG = 7.5, AoaDeg = 8,
            Valid = true, InFlight = true, VehicleType = "f_16c_block_52_aesa",
            PitchDeg = 10, BankDeg = -20,
        };
        var exprCtx = new HudEvalContext { Snapshot = exprSnap };
        double EvalNum(string src) => HudExpression.Compile(src).Evaluate(exprCtx).AsNumber();
        string EvalText(string src) => HudExpression.Compile(src).Evaluate(exprCtx).AsText();

        Check("custom expr: field arithmetic and precedence", EvalNum("ias * 2 + 10") == 510);
        Check("custom expr: functions and rounding", Math.Abs(EvalNum("round(ias / 3.6, 1)") - 69.4) < 1e-9);
        Check("custom expr: string + fmt", EvalText("'IAS ' + fmt(ias, 0) + ' km/h'") == "IAS 250 km/h");
        Check("custom expr: ternary and boolean", EvalText("ny > 6 && inflight ? 'HIGH' : 'OK'") == "HIGH");
        Check("custom expr: nullable field falls back to 0", EvalNum("pitch + 5") == 15);
        Check("custom expr: division by zero is IEEE, not a crash",
            double.IsInfinity(EvalNum("ias / 0")));
        var badFieldThrew = false;
        try { HudExpression.Compile("nope + 1"); }
        catch (HudExpressionException) { badFieldThrew = true; }
        Check("custom expr: unknown field rejected at compile", badFieldThrew);
        Check("custom expr: compile cache returns same instance",
            ReferenceEquals(HudExpression.CompileCached("ias"), HudExpression.CompileCached("ias")));
        // FFR-31MR/D: no native attitude (f_15ex / top jets) — pitch ladder/horizon must follow the
        // fused Estimated attitude, not the snapshot's null pitch/bank (which froze the ladder at 0).
        var projEstSnap = new TelemetrySnapshot
        {
            Valid = true, InFlight = true, VehicleType = "f_15ex", PitchDeg = null, BankDeg = null,
        };
        var projEstAtt = new AttitudeSolution
        {
            PitchDeg = 7.25, BankDeg = -24.5, Source = AttitudeSource.Estimated, Confidence = 1,
        };
        var projEstCtx = HudProjectRenderer.WithAttitudeVariables(new HudEvalContext
        {
            Snapshot = projEstSnap,
            Variables = new Dictionary<string, WtHud.Customization.HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["customVar"] = WtHud.Customization.HudValue.FromNumber(3),
            },
        }, projEstSnap, projEstAtt);
        double Est(string src) => HudExpression.Compile(src, new[] { "customVar" }).Evaluate(projEstCtx).AsNumber();
        Check("project expr: estimated pitch/bank override missing native attitude",
            Math.Abs(Est("pitch") - 7.25) < 1e-9
            && Math.Abs(Est("pitchDeg") - 7.25) < 1e-9
            && Math.Abs(Est("bank") + 24.5) < 1e-9
            && Math.Abs(Est("bankDeg") + 24.5) < 1e-9
            && Math.Abs(Est("-bank") - 24.5) < 1e-9);
        Check("project expr: attitude injection keeps existing variables",
            Math.Abs(Est("customVar") - 3) < 1e-9);
        Check("custom kind: tapes numeric, attitude animated",
            HudModuleKind.ScaleTape.CategoryOf() == HudModuleCategory.Numeric
            && HudModuleKind.AttitudeReference.CategoryOf() == HudModuleCategory.Animated);

        var themeTokens = HudDefaults.CreateTheme().Themes["default"];
        var styled = HudStyleResolver.Resolve(themeTokens,
            new HudStyleOverride { FontSize = 20 },
            new HudStyleOverride { Color = "danger", Opacity = 0.5 });
        Check("custom style: four-layer override merge",
            styled.FontFamily == "Consolas" && styled.FontSize == 20
            && styled.Color.R == 255 && styled.Color.G == 90 && styled.Color.B == 60
            && Math.Abs(styled.Opacity - 0.5) < 1e-9);
        Check("custom text: literal wins over expression",
            HudTextResolver.Resolve(new HudTextSpec
            {
                Literal = "G", Expression = "'wrong'",
            }, exprCtx) == "G");
        Check("custom text: expression resolves with fields",
            HudTextResolver.Resolve(new HudTextSpec { Expression = "fmt(ias, 0)" }, exprCtx) == "250");
        Check("custom visibility: expression + global hide",
            HudVisibilityResolver.Resolve(new HudVisibilitySpec { Expression = "ny > 6" }, exprCtx)
            && !HudVisibilityResolver.Resolve(new HudVisibilitySpec { Expression = "ny > 6" }, exprCtx,
                globalVisible: false));
        Check("custom visibility: bad expression falls back to default",
            !HudVisibilityResolver.Resolve(new HudVisibilitySpec
            {
                Default = false, Expression = "unknown_field",
            }, exprCtx));

        var layoutForTransform = HudDefaults.CreateLayout();
        layoutForTransform.Modules["speedTape"].Offset = new HudOffset(2, -1);
        layoutForTransform.Modules["speedTape"].Scale = 2;
        var resolved = HudLayoutResolver.ResolveModule(
            layoutForTransform, layoutForTransform.Modules["speedTape"], exprCtx);
        Check("custom layout: group/region/module transform composition",
            Math.Abs(resolved.OffsetXDeg - 2) < 1e-9
            && Math.Abs(resolved.OffsetYDeg + 1) < 1e-9
            && Math.Abs(resolved.Scale - 2) < 1e-9 && resolved.Visible);

        var primsForTransform = new List<HudPrim>
        {
            new()
            {
                ModuleId = "speedTape", Kind = HudPrimKind.Line,
                Points = { (100, 100), (200, 200) },
            },
        };
        var customSet = new HudCustomizationSet
        {
            Layout = layoutForTransform,
            Text = HudDefaults.CreateText(),
            Theme = HudDefaults.CreateTheme(),
            BaseDirectory = "",
            EffectiveLayout = layoutForTransform,
        };
        var moved = HudCustomizationRenderer.Apply(primsForTransform, customSet, exprCtx, 10);
        Check("custom renderer: module offset and scale applied to prims",
            moved.Count == 1
            && Math.Abs(moved[0].Points[0].X - 70) < 1e-9
            && Math.Abs(moved[0].Points[0].Y - 40) < 1e-9
            && Math.Abs(moved[0].Points[1].X - 270) < 1e-9
            && Math.Abs(moved[0].Points[1].Y - 240) < 1e-9);

        layoutForTransform.Modules["speedTape"].Visibility =
            new HudVisibilitySpec { Expression = "false" };
        var hiddenPrims = HudCustomizationRenderer.Apply(primsForTransform, customSet, exprCtx, 10);
        Check("custom renderer: module visibility removes its prims", hiddenPrims.Count == 0);

        var slotLayout = HudDefaults.CreateLayout();
        var slotSet = new HudCustomizationSet
        {
            Layout = slotLayout,
            Text = HudDefaults.CreateText(),
            Theme = HudDefaults.CreateTheme(),
            BaseDirectory = "",
            EffectiveLayout = slotLayout,
        };
        var slotPrims = new List<HudPrim>
        {
            new() { ModuleId = "dataBlock", SlotId = "g.value", Kind = HudPrimKind.Text, Text = "7.5" },
        };
        var stockKept = HudCustomizationRenderer.Apply(slotPrims, slotSet, exprCtx, 10);
        Check("custom renderer: stock expression does not rewrite formatted text",
            stockKept.Count == 1 && stockKept[0].Text == "7.5");
        slotLayout.Modules["dataBlock"].Elements["g"].Slots["value"].Expression = "ny * 2";
        var rewritten = HudCustomizationRenderer.Apply(slotPrims, slotSet, exprCtx, 10);
        Check("custom renderer: slot expression rewrites text", rewritten[0].Text == "15");

        slotLayout.Modules["dataBlock"].Elements["g"].Text =
            new HudTextSpec { Literal = "载荷" };
        var labelPrims = new List<HudPrim>
        {
            new() { ModuleId = "dataBlock", SlotId = "g.label", Kind = HudPrimKind.Text, Text = "G" },
        };
        var labelOut = HudCustomizationRenderer.Apply(labelPrims, slotSet, exprCtx, 10);
        Check("custom renderer: element text label override", labelOut[0].Text == "载荷");

        slotSet.Text.Texts["dataBlock.g.label"] = "重量";
        var fileTextOut = HudCustomizationRenderer.Apply(labelPrims, slotSet, exprCtx, 10);
        Check("custom renderer: hud-text.json label override wins", fileTextOut[0].Text == "重量");

        slotLayout.Modules["dataBlock"].Style = new HudStyleOverride
        {
            FontSize = 22, Color = "danger", FontFamily = "Microsoft YaHei UI", FontWeight = "Bold",
        };
        var stylePrims = new List<HudPrim>
        {
            new() { ModuleId = "dataBlock", SlotId = "g.value", Kind = HudPrimKind.Text, Text = "7.5", FontSize = 16 },
        };
        var styleOut = HudCustomizationRenderer.Apply(stylePrims, slotSet, exprCtx, 10);
        Check("custom renderer: module style applies font/color",
            Math.Abs(styleOut[0].FontSize - 22) < 1e-9
            && styleOut[0].Color.R == 255 && styleOut[0].Color.G == 90
            && styleOut[0].FontFamily == "Microsoft YaHei UI"
            && styleOut[0].FontWeight == "Bold");

        slotLayout.Modules["dataBlock"].Style = null;
        slotSet.Theme.Themes["default"].FontFamily = "Microsoft YaHei UI";
        slotSet.Theme.Themes["default"].FontSize = 20;
        var themePrims = new List<HudPrim>
        {
            new() { ModuleId = "dataBlock", SlotId = "g.value", Kind = HudPrimKind.Text, Text = "7.5", FontSize = 16 },
        };
        var themeOut = HudCustomizationRenderer.Apply(themePrims, slotSet, exprCtx, 10);
        Check("custom theme: global font family and size scale",
            themeOut[0].FontFamily == "Microsoft YaHei UI"
            && Math.Abs(themeOut[0].FontSize - 20) < 1e-9);

        var attForCustom = new AttitudeSolution
        {
            PitchDeg = 10, BankDeg = 5, Source = AttitudeSource.Game, Confidence = 1,
        };
        var customSnap = new TelemetrySnapshot { PitchDeg = 10, BankDeg = 5, Valid = true };
        var customCtx = new HudEvalContext { Snapshot = customSnap };
        var baseGeo = new HudGeometry(new HudOptions(), new HudCalibration());
        var basePrims = baseGeo.Build(customSnap, attForCustom, 1920, 1080);
        var animLayout = HudDefaults.CreateLayout();
        animLayout.Modules["pitchLadder"].Slots["source"].Expression = "pitch + 5";
        var animSet = new HudCustomizationSet
        {
            Layout = animLayout,
            Text = HudDefaults.CreateText(),
            Theme = HudDefaults.CreateTheme(),
            BaseDirectory = "",
            EffectiveLayout = animLayout,
        };
        var animGeo = new HudGeometry(new HudOptions(), new HudCalibration())
        {
            Customization = animSet,
            CustomContext = customCtx,
        };
        var animPrims = animGeo.Build(customSnap, attForCustom, 1920, 1080);
        var baseLadder = basePrims.Where(p => p.ModuleId == "pitchLadder").ToList();
        var animLadder = animPrims.Where(p => p.ModuleId == "pitchLadder").ToList();
        var baseLadderText = string.Join("|", baseLadder.Where(p => p.Kind == HudPrimKind.Text).Select(p => p.Text));
        var animLadderText = string.Join("|", animLadder.Where(p => p.Kind == HudPrimKind.Text).Select(p => p.Text));
        Check("custom animated module: source/gain/offset changes pitch ladder",
            baseLadder.Count > 0 && animLadder.Count > 0 && baseLadderText != animLadderText);

        var navLayout = HudDefaults.CreateLayout();
        navLayout.Modules["navFriendly"].Slots["value"] = new HudSlotDef
        {
            Type = HudSlotType.Text, Expression = "'AF 12km'",
        };
        var navSet = new HudCustomizationSet
        {
            Layout = navLayout, Text = HudDefaults.CreateText(), Theme = HudDefaults.CreateTheme(),
            BaseDirectory = "", EffectiveLayout = navLayout,
        };
        var navPrims = new List<HudPrim>
        {
            new() { ModuleId = "navFriendly", SlotId = "value", Kind = HudPrimKind.Text, Text = "AF 8km" },
        };
        Check("custom renderer: navigation slot expression",
            HudCustomizationRenderer.Apply(navPrims, navSet, exprCtx, 10)[0].Text == "AF 12km");

        var defaults = HudDefaults.CreateLayout(new HudConfig());
        Check("custom defaults: top/middle/bottom with left/center/right",
            defaults.Groups.Count == 3
            && defaults.Groups["top"].Regions.Count == 3
            && defaults.Groups["middle"].Regions.Count == 3
            && defaults.Groups["bottom"].Regions.Count == 3);
        Check("custom defaults: leaf modules follow the agreed groups",
            defaults.Modules["speedTape"].Group == "middle.left"
            && defaults.Modules["altTape"].Group == "middle.right"
            && defaults.Modules["pitchLadder"].Group == "middle.center"
            && defaults.Modules["dataBlock"].Group == "bottom.left"
            && defaults.Modules["bankScale"].Group == "top.center"
            && defaults.Modules["heading"].Group == "top.center");
        Check("custom defaults: accel/climb rate are tape elements",
            defaults.Modules["speedTape"].Elements.ContainsKey("accel")
            && defaults.Modules["altTape"].Elements.ContainsKey("climbRate"));

        var profiles = new List<HudProfileDef>
        {
            new() { Id = "default", Match = { "*" } },
            new() { Id = "f16", Match = { "f_16c*" } },
            new() { Id = "exact", Match = { "f_16c_block_52_aesa" } },
        };
        Check("custom profile: exact beats wildcard",
            HudProfileMatcher.Select(profiles, "f_16c_block_52_aesa")?.Id == "exact");
        Check("custom profile: prefix wildcard matches",
            HudProfileMatcher.Select(profiles, "f_16c_other")?.Id == "f16");
        Check("custom profile: default fallback",
            HudProfileMatcher.Select(profiles, "su_27sm")?.Id == "default");

        var themedLayout = HudDefaults.CreateLayout();
        themedLayout.Profiles.Add(new HudProfileDef
        {
            Id = "f16dark", Match = { "f_16c*" }, Theme = "dark",
        });
        var themed = new HudCustomizationSet
        {
            Layout = themedLayout,
            Text = HudDefaults.CreateText(),
            Theme = HudDefaults.CreateTheme(),
            BaseDirectory = "",
        };
        themed.Theme.Themes["dark"] = new HudThemeTokens { FontFamily = "Microsoft YaHei UI" };
        themed.EffectiveLayout = themed.BuildEffectiveLayout("f_16c_block_52_aesa");
        Check("custom profile: theme id follows the aircraft profile",
            themed.ActiveProfileId == "f16dark"
            && themed.ActiveThemeId == "dark"
            && themed.ResolveTheme().FontFamily == "Microsoft YaHei UI");

        string? customDir = null;
        string? customSaveDir = null;
        try
        {
            customDir = Path.Combine(Path.GetTempPath(), "wthud-custom-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(customDir);
            var loaded = HudCustomizationLoader.Load(customDir, new HudConfig(), "f_16c_block_52_aesa");
            Check("custom files: three independent json files are created",
                File.Exists(Path.Combine(customDir, HudCustomizationLoader.LayoutFileName))
                && File.Exists(Path.Combine(customDir, HudCustomizationLoader.TextFileName))
                && File.Exists(Path.Combine(customDir, HudCustomizationLoader.ThemeFileName)));
            Check("custom files: layout/theme load with defaults",
                loaded.Layout.Modules.Count > 10 && loaded.Theme.Themes.ContainsKey("default")
                && loaded.ActiveProfileId == "default");
            Check("custom animation registry: all built-in modules registered",
                HudAnimationModuleRegistry.All.Count == 15
                && HudAnimationModuleRegistry.TryGet("pitchLadder", out _));
            var factoryData = HudDefaults.CreateModule("dataBlock");
            Check("custom animation factory: data block gets elements and parameters",
                factoryData is not null && factoryData.Elements.Count == 4
                && factoryData.Parameters.Count == 0);
            var badLayout = HudDefaults.CreateLayout();
            badLayout.Modules["badCustom"] = HudDefaults.CreateCustomModule("badCustom");
            badLayout.Modules["badCustom"].Slots["shape"].Text = new HudTextSpec { Literal = "bogus" };
            Check("layout validator: rejects unknown custom shape",
                HudLayoutValidator.Validate(badLayout).Any(e => e.Contains("未知图元")));
            var badAnimationLayout = HudDefaults.CreateLayout();
            badAnimationLayout.Modules["badAnimation"] = HudDefaults.CreateCustomModule("badAnimation");
            badAnimationLayout.Modules["badAnimation"].Animation = new HudAnimationSpec
            {
                Mode = "bogus",
                Speed = 0,
                Keyframes = { new HudKeyframe { Time = 1, Opacity = 2, Easing = "bogus" } },
            };
            Check("layout validator: rejects invalid animation spec",
                HudLayoutValidator.Validate(badAnimationLayout).Any(e => e.Contains("动画模式"))
                && HudLayoutValidator.Validate(badAnimationLayout).Any(e => e.Contains("透明度")));
            Check("layout validator: accepts generated defaults",
                HudLayoutValidator.Validate(HudDefaults.CreateLayout()).Count == 0);
            var textFile = new HudTextFile
            {
                Texts = { ["dataBlock.row0.label"] = "G" },
                Overrides =
                {
                    ["f16"] = new Dictionary<string, string> { ["dataBlock.row0.label"] = "载荷" },
                },
            };
            Check("custom text: profile override beats global",
                textFile.Resolve("dataBlock.row0.label", "f16") == "载荷"
                && textFile.Resolve("dataBlock.row0.label", "other") == "G");
            File.WriteAllText(Path.Combine(customDir, HudCustomizationLoader.TextFileName), "{ not json");
            var broken = HudCustomizationLoader.Load(customDir, null, "su_27sm", createIfMissing: false);
            Check("custom files: one bad file falls back without killing layout",
                broken.Layout.Modules.Count > 10
                && broken.Warnings.Any(w => w.Contains(HudCustomizationLoader.TextFileName)));

            var v1Dir = Path.Combine(customDir!, "v1");
            Directory.CreateDirectory(v1Dir);
            var v1Layout = HudDefaults.CreateLayout();
            v1Layout.SchemaVersion = 1;
            v1Layout.Modules.Remove("dataBlock");
            File.WriteAllText(Path.Combine(v1Dir, HudCustomizationLoader.LayoutFileName),
                System.Text.Json.JsonSerializer.Serialize(v1Layout));
            var v1Loaded = HudCustomizationLoader.Load(v1Dir, null, null, createIfMissing: false);
            Check("custom files: v1 layout gets missing built-in modules back",
                v1Loaded.Layout.SchemaVersion == 2 && v1Loaded.Layout.Modules.ContainsKey("dataBlock"));
            var v1Preset = new HudPresetFile
            {
                Name = "v1",
                Layout = v1Layout,
                Text = HudDefaults.CreateText(),
                Theme = HudDefaults.CreateTheme(),
            };
            var v1Target = new HudCustomizationSet
            {
                Layout = HudDefaults.CreateLayout(),
                Text = HudDefaults.CreateText(),
                Theme = HudDefaults.CreateTheme(),
                BaseDirectory = customDir!,
            };
            HudPresetStore.Apply(v1Preset, v1Target, null);
            Check("custom preset: v1 preset is migrated on apply",
                v1Target.Layout.SchemaVersion == 2 && v1Target.Layout.Modules.ContainsKey("dataBlock"));

            var v2Dir = Path.Combine(customDir!, "v2");
            Directory.CreateDirectory(v2Dir);
            var v2Layout = HudDefaults.CreateLayout();
            v2Layout.SchemaVersion = 2;
            v2Layout.Modules.Remove("dataBlock");
            File.WriteAllText(Path.Combine(v2Dir, HudCustomizationLoader.LayoutFileName),
                System.Text.Json.JsonSerializer.Serialize(v2Layout));
            var v2Loaded = HudCustomizationLoader.Load(v2Dir, null, null, createIfMissing: false);
            Check("custom files: v2 keeps intentional module removal",
                v2Loaded.Layout.SchemaVersion == 2 && !v2Loaded.Layout.Modules.ContainsKey("dataBlock"));

            customSaveDir = Path.Combine(Path.GetTempPath(), "wthud-custom-save-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(customSaveDir);
            var saveSet = HudCustomizationLoader.Load(customSaveDir, new HudConfig(), "f_16c_block_52_aesa");
            saveSet.Layout.Modules["speedTape"].Offset = new HudOffset(1.5, -2);
            saveSet.Layout.Modules["speedTape"].Style = new HudStyleOverride { Color = "#112233" };
            saveSet.Text.Texts["dataBlock.g.label"] = "重量";
            var presetCustom = HudCustomModuleTemplates.Create("presetCustom", "crosshair");
            presetCustom.Elements["ring"].Parameters["radiusDeg"] = 2.5;
            presetCustom.Animation = new HudAnimationSpec
            {
                Mode = "pulse",
                Keyframes = { new HudKeyframe { Time = 1, X = 2, Easing = "easeInOut" } },
            };
            presetCustom.Aim = new HudAimOverride { Offset = new HudOffset(1, 2) };
            saveSet.Layout.Modules["presetCustom"] = presetCustom;
            var saveError = saveSet.SaveAll();
            var reloaded = HudCustomizationLoader.Load(customSaveDir, null, "f_16c_block_52_aesa", createIfMissing: false);
            Check("custom files: SaveAll round-trips all three json files",
                saveError is null
                && Math.Abs(reloaded.Layout.Modules["speedTape"].Offset.X - 1.5) < 1e-9
                && reloaded.Text.Texts["dataBlock.g.label"] == "重量");
            Check("custom files: color and layout are stored separately",
                File.Exists(Path.Combine(customSaveDir!, HudCustomizationLoader.ColorFileName))
                && reloaded.Layout.Modules["speedTape"].Style?.Color == "#112233"
                && !File.ReadAllText(Path.Combine(customSaveDir!, HudCustomizationLoader.LayoutFileName))
                    .Contains("112233", StringComparison.Ordinal));
            var bundle = new HudConfigBundle
            {
                Layout = reloaded.Layout,
                Color = reloaded.Color,
                Text = reloaded.Text,
            };
            var bundleJson = System.Text.Json.JsonSerializer.Serialize(bundle, HudCustomizationLoader.JsonOptions);
            var bundleBack = System.Text.Json.JsonSerializer.Deserialize<HudConfigBundle>(
                bundleJson, HudCustomizationLoader.JsonOptions);
            Check("custom files: config bundle round-trips three domains",
                bundleBack?.Layout is not null && bundleBack.Color is not null && bundleBack.Text is not null);
            saveSet.Layout.Profiles.Add(new HudProfileDef { Id = "keep-global", Match = { "f_16c*" } });
            var presetInfo = HudPresetStore.Save(customSaveDir!, "F-16 深色", saveSet);
            var presetList = HudPresetStore.List(customSaveDir!);
            var loadedPreset = HudPresetStore.Load(presetInfo.FilePath);
            var targetSet = new HudCustomizationSet
            {
                Layout = HudDefaults.CreateLayout(),
                Text = HudDefaults.CreateText(),
                Theme = HudDefaults.CreateTheme(),
                BaseDirectory = customSaveDir!,
            };
            targetSet.Layout.Profiles.Add(new HudProfileDef { Id = "keep-target", Match = { "su_27*" } });
            HudPresetStore.Apply(loadedPreset, targetSet, "f_16c_block_52_aesa");
            Check("custom preset: save/list/load/apply round-trip",
                presetList.Count == 2 && presetList.Any(p => p.Name == "F-16 深色")
                && Math.Abs(targetSet.Layout.Modules["speedTape"].Offset.X - 1.5) < 1e-9
                && targetSet.Text.Texts["dataBlock.g.label"] == "重量");
            Check("custom preset: keeps custom modules, parts, animation and aim",
                targetSet.Layout.Modules.TryGetValue("presetCustom", out var presetCustomOut)
                && presetCustomOut.Elements.ContainsKey("ring")
                && Math.Abs(presetCustomOut.Elements["ring"].Parameters["radiusDeg"] - 2.5) < 1e-9
                && presetCustomOut.Animation?.Mode == "pulse"
                && presetCustomOut.Animation.Keyframes.Count == 1
                && presetCustomOut.Animation.Keyframes[0].Easing == "easeInOut"
                && Math.Abs((presetCustomOut.Aim?.Offset?.X ?? 0) - 1) < 1e-9);
            Check("custom preset: does not carry aircraft profiles",
                loadedPreset.Layout.Profiles.Count == 0
                && targetSet.Layout.Profiles.Any(p => p.Id == "keep-target"));
            HudPresetStore.Delete(presetInfo.FilePath);
            Check("custom preset: delete removes user preset but keeps default",
                HudPresetStore.List(customSaveDir!).Count == 1
                && HudPresetStore.List(customSaveDir!)[0].Name == HudPresetStore.StockName);
            Check("custom preset: default preset file is protected by name",
                HudPresetStore.IsStock(HudPresetStore.StockPath(customSaveDir!)));
        }
        finally
        {
            if (customDir != null) { try { Directory.Delete(customDir, recursive: true); } catch { } }
            if (customSaveDir != null) { try { Directory.Delete(customSaveDir, recursive: true); } catch { } }
        }

        Check("accel variable: injected value evaluates",
            WtHud.Customization.HudExpression.CompileCached("accel")
                .Evaluate(new WtHud.Customization.HudEvalContext
                {
                    Snapshot = new WtHud.Telemetry.TelemetrySnapshot(),
                    Variables = WtHud.Customization.HudClockVariables.Create(3.2),
                }).AsNumber() == 3.2);
        Check("clock variables: clock expression renders HH:mm:ss",
            WtHud.Customization.HudExpression.CompileCached("clock")
                .Evaluate(new WtHud.Customization.HudEvalContext { Snapshot = new WtHud.Telemetry.TelemetrySnapshot() })
                .AsText().Length == 8);
        Check("animation presets: warning flash maps to blink",
            WtHud.Customization.HudAnimationPresets.Create("warning-flash") is { Mode: "blink" });
        Check("animation presets: pulse preset round-trips",
            WtHud.Customization.HudAnimationPresets.Match(
                WtHud.Customization.HudAnimationPresets.Create("pulse-soft"))?.Id == "pulse-soft");
        Check("animation presets: breathe preset has keyframes",
            WtHud.Customization.HudAnimationPresets.Create("breathe")?.Keyframes.Count == 3);

        Check("update: stable newer versions are detected",
            WtHud.Update.UpdateVersion.IsNewer("0.7.1", "0.7.0")
            && WtHud.Update.UpdateVersion.IsNewer("0.7.0+local", "0.6.9"));
        Check("update: prerelease versions are ignored",
            !WtHud.Update.UpdateVersion.IsNewer("0.7.1-beta", "0.7.0")
            && !WtHud.Update.UpdateVersion.IsNewer("0.7.1-rc.1", "0.7.0"));
        Check("update: same-version stable supersedes local pre-release",
            WtHud.Update.UpdateVersion.IsNewer("1.0.0", "1.0.0-rc.1")
            && !WtHud.Update.UpdateVersion.IsNewer("1.0.0-rc.2", "1.0.0-rc.1")
            && !WtHud.Update.UpdateVersion.IsNewer("1.0.0", "1.0.0"));
        Check("update: invalid manifest signature is rejected",
            !WtHud.Update.UpdateVerifier.VerifyManifest(new byte[] { 1, 2, 3 }, new byte[64]));

        // ---- control layer: device id / numeric MFD id / bus migration / hierarchy / merge ----
        var busTemp = Path.Combine(Path.GetTempPath(), "wthud-bus-selftest-" + Guid.NewGuid().ToString("N")[..8]);
        var prevDeviceEnv = Environment.GetEnvironmentVariable(WtHud.Bus.DeviceId.EnvOverride);
        try
        {
            Directory.CreateDirectory(busTemp);
            Environment.SetEnvironmentVariable(WtHud.Bus.DeviceId.EnvOverride, Path.Combine(busTemp, "device.id"));
            var dev1 = WtHud.Bus.DeviceId.GetOrCreate();
            var dev2 = WtHud.Bus.DeviceId.GetOrCreate();
            Check("device id: issued 8 digits and reused from fixed file",
                dev1.Length == 8 && dev1.All(char.IsAsciiDigit) && dev1 != "00000000" && dev1 == dev2
                && File.Exists(Path.Combine(busTemp, "device.id")));
            File.WriteAllText(Path.Combine(busTemp, "device.id"), "bad");
            var dev3 = WtHud.Bus.DeviceId.GetOrCreate();
            Check("device id: invalid file is reissued", dev3.Length == 8 && dev3 != "00000000");

            var segA = WtHud.Bus.MfdId.NewSegment(dev3, Array.Empty<string>());
            var segB = WtHud.Bus.MfdId.NewSegment(dev3, new[] { segA });
            Check("mfd id: segment is 12 random digits + dot + 8 digit device",
                segA.Length == 21 && segA[12] == '.' && segA[13..] == dev3
                && segA[..12].All(char.IsAsciiDigit) && segA != segB);
            var rootId = WtHud.Bus.MfdId.NewRoot(dev3, new[] { segA, segB });
            var child1 = WtHud.Bus.MfdId.Append(WtHud.Bus.MfdId.OfficialRoot, dev3, new[] { rootId });
            var child2 = WtHud.Bus.MfdId.Append(child1, dev3, new[] { rootId });
            Check("mfd id: official root, append path, modified detection",
                WtHud.Bus.MfdId.IsOfficialRoot("000000000000.00000000")
                && WtHud.Bus.MfdId.IsValid("000000000000.00000000", out _)
                && WtHud.Bus.MfdId.IsValid(child2, out _)
                && WtHud.Bus.MfdId.Segments(child2).Length == 3
                && !WtHud.Bus.MfdId.IsModified("000000000000.00000000")
                && WtHud.Bus.MfdId.IsModified(child1)
                && WtHud.Bus.MfdId.Relate("000000000000.00000000", child1) == WtHud.Bus.MfdIdRelation.IncomingAncestor
                && WtHud.Bus.MfdId.Relate(child1, child1) == WtHud.Bus.MfdIdRelation.Equal
                && WtHud.Bus.MfdId.Relate(child2, child1) == WtHud.Bus.MfdIdRelation.Replace);
            Check("mfd id: rejects malformed / reserved all-zero random", // reserved random part must not be generated
                !WtHud.Bus.MfdId.IsValid("000000000000.00000000-000000000000." + dev3, out _)
                && !WtHud.Bus.MfdId.IsValid("123", out _));

            // legacy config + features -> new bus (with backup), old files not rewritten
            var legacy = new HudConfig { ShowFpm = false, ShowPitchLadder = true, SpeedUnit = 1 };
            File.WriteAllText(Path.Combine(busTemp, "hud-config.json"),
                System.Text.Json.JsonSerializer.Serialize(legacy, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
            File.WriteAllText(Path.Combine(busTemp, "hud-features.json"),
                "{\"schemaVersion\":1,\"features\":{\"fpm\":false}}");
            var migratedBus = WtHud.Bus.HudControlBus.LoadOrCreate(busTemp);
            Check("bus: migrates old config + features and backs them up",
                File.Exists(Path.Combine(busTemp, "hud-bus.json"))
                && Directory.EnumerateDirectories(busTemp, "backup-migrate-*").Any()
                && migratedBus.Controls.ContainsKey("show_fpm") && migratedBus.Controls.ContainsKey("show_pitch_ladder")
                && migratedBus.Controls.ContainsKey("speed_unit") && migratedBus.Controls.ContainsKey("fpm")
                && !WtHud.Bus.HudControlBus.GetLocalBool(migratedBus, "show_fpm")
                && WtHud.Bus.HudControlBus.GetLocalBool(migratedBus, "show_pitch_ladder")
                && !migratedBus.Controls["fpm"].Value!.GetValue<bool>());
            Check("bus: legacy config projection round-trips",
                !WtHud.Bus.HudControlBus.BuildConfig(migratedBus).ShowFpm
                && WtHud.Bus.HudControlBus.BuildConfig(migratedBus).ShowPitchLadder
                && WtHud.Bus.HudControlBus.BuildConfig(migratedBus).SpeedUnit == 1);

            // 1.0.0 keybinding migration: old aimOnRightMouse=false -> AimHoldKey="" (unbound);
            // old default/true -> MOUSE2; a later deliberate clear must survive reload.
            string aimTemp = Path.Combine(Path.GetTempPath(), "wthud-selftest-aim-" + Guid.NewGuid().ToString("N")[..8]);
            try
            {
                Directory.CreateDirectory(aimTemp);
                // Simulate a pre-1.0.0 config: no aimHoldKey field, only the legacy bool.
                var legacyAim = System.Text.Json.Nodes.JsonNode.Parse(
                    System.Text.Json.JsonSerializer.Serialize(new HudConfig { AimOnRightMouse = false }))!.AsObject();
                legacyAim.Remove("aimHoldKey");
                File.WriteAllText(Path.Combine(aimTemp, "hud-config.json"), legacyAim.ToJsonString());
                var aimMigBus = WtHud.Bus.HudControlBus.LoadOrCreate(aimTemp);
                var aimMigCfg = WtHud.Bus.HudControlBus.BuildConfig(aimMigBus);
                Check("key migration: aimOnRightMouse=false -> AimHoldKey unbound",
                    aimMigCfg.AimHoldKey == "" && aimMigBus.Controls.ContainsKey("aim_hold_key"));
                aimMigCfg.AimHoldKey = "MOUSE4";
                WtHud.Bus.HudControlBus.SyncFromConfig(aimMigBus, aimMigCfg);
                WtHud.Bus.HudControlBus.Save(aimMigBus, aimTemp);
                Check("key migration: rebind AimHoldKey round-trips through bus",
                    WtHud.Bus.HudControlBus.BuildConfig(WtHud.Bus.HudControlBus.LoadOrCreate(aimTemp)).AimHoldKey == "MOUSE4");
                string aimTemp2 = Path.Combine(Path.GetTempPath(), "wthud-selftest-aim2-" + Guid.NewGuid().ToString("N")[..8]);
                try
                {
                    Directory.CreateDirectory(aimTemp2);
                    var legacyAim2 = System.Text.Json.Nodes.JsonNode.Parse(
                        System.Text.Json.JsonSerializer.Serialize(new HudConfig { AimOnRightMouse = true }))!.AsObject();
                    legacyAim2.Remove("aimHoldKey");
                    File.WriteAllText(Path.Combine(aimTemp2, "hud-config.json"), legacyAim2.ToJsonString());
                    var aimMigBus2 = WtHud.Bus.HudControlBus.LoadOrCreate(aimTemp2);
                    Check("key migration: aimOnRightMouse=true -> MOUSE2",
                        WtHud.Bus.HudControlBus.BuildConfig(aimMigBus2).AimHoldKey == "MOUSE2");
                    var aimMigCfg2 = WtHud.Bus.HudControlBus.BuildConfig(aimMigBus2);
                    aimMigCfg2.AimHoldKey = "";
                    WtHud.Bus.HudControlBus.SyncFromConfig(aimMigBus2, aimMigCfg2);
                    WtHud.Bus.HudControlBus.Save(aimMigBus2, aimTemp2);
                    Check("key migration: explicit clear survives reload",
                        WtHud.Bus.HudControlBus.BuildConfig(WtHud.Bus.HudControlBus.LoadOrCreate(aimTemp2)).AimHoldKey == "");
                }
                finally { try { Directory.Delete(aimTemp2, recursive: true); } catch { } }
            }
            finally { try { Directory.Delete(aimTemp, recursive: true); } catch { } }
            migratedBus.Controls["hud_master"] = new WtHud.Bus.HudControlDef { Id = "hud_master", Type = "toggle", Value = true, Default = true, Source = "control" };
            migratedBus.Controls["show_fpm"].Parent = "hud_master";
            migratedBus.Controls["show_pitch_ladder"].Parent = "hud_master";
            WtHud.Bus.HudControlBus.SetBool(migratedBus, "hud_master", false);
            Check("bus: parent off gates child; child local state retained",
                !WtHud.Bus.HudControlBus.EffectiveBool(migratedBus, "show_fpm")
                && !WtHud.Bus.HudControlBus.EffectiveBool(migratedBus, "show_pitch_ladder")
                && WtHud.Bus.HudControlBus.GetLocalBool(migratedBus, "show_pitch_ladder"));
            WtHud.Bus.HudControlBus.SetBool(migratedBus, "hud_master", true);
            var layoutBus = new WtHud.Bus.HudLayoutBusConfig();
            layoutBus.Bindings.Add(new WtHud.Bus.HudLayoutBusBinding { Control = "show_fpm", Target = "module:sci.fpm" });
            layoutBus.Bindings.Add(new WtHud.Bus.HudLayoutBusBinding { Control = "show_pitch_ladder", Target = "module:sci.fpm" });
            var busErrors = WtHud.Bus.HudControlBus.Validate(migratedBus, layoutBus);
            Check("bus: sibling controls binding same target are rejected",
                busErrors.Any(e => e.Contains("target conflict")));
            layoutBus.Bindings.Clear();
            layoutBus.Bindings.Add(new WtHud.Bus.HudLayoutBusBinding { Control = "hud_master", Target = "layout" });
            layoutBus.Bindings.Add(new WtHud.Bus.HudLayoutBusBinding { Control = "show_fpm", Target = "module:sci.fpm" });
            Check("bus: ancestor chain targeting same subtree is valid",
                WtHud.Bus.HudControlBus.Validate(migratedBus, layoutBus).Count == 0);
            var remarked = WtHud.Bus.HudControlBus.LoadRemarks(busTemp);
            Check("bus: remarks map has defaults and file",
                remarked["show_fpm"] == "FPM 显示" && File.Exists(WtHud.Bus.HudControlBus.RemarksPathFor(busTemp)));

            // ---- variable remarks: edits must survive reload / restart, and follow into MFD labels ----
            var remarkTemp = Path.Combine(busTemp, "remarks-check");
            Directory.CreateDirectory(remarkTemp);
            var rbus = WtHud.Bus.HudControlBus.LoadOrCreate(remarkTemp);
            HudControlBus.SaveRemarks(new Dictionary<string, string>(HudControlBus.LoadRemarks(remarkTemp, persist: false), StringComparer.Ordinal)
            {
                ["show_nav"] = "导航信息（自定义备注）",
                ["show_fpm"] = "FPM（自定义）",
            }, remarkTemp);
            rbus.Controls["show_nav"].Remark = "导航信息（自定义备注）";
            rbus.Controls["show_fpm"].Remark = "FPM（自定义）";
            HudControlBus.Save(rbus, remarkTemp);
            var reloadedRemarkBus = HudControlBus.LoadOrCreate(remarkTemp);
            Check("bus remarks: edited official/config remarks survive reload",
                reloadedRemarkBus.Controls["show_nav"].Remark == "导航信息（自定义备注）"
                && reloadedRemarkBus.Controls["show_fpm"].Remark == "FPM（自定义）"
                && HudControlBus.RemarkFor("show_nav", remarkTemp) == "导航信息（自定义备注）"
                && reloadedRemarkBus.Controls["show_alert_overspeed"].Remark == "超速告警");
            var directRemarkMap = HudControlBus.LoadRemarks(remarkTemp, persist: false);
            directRemarkMap["show_alert_stall"] = "失速（文件直改）";
            HudControlBus.SaveRemarks(directRemarkMap, remarkTemp);
            var directRemarkBus = HudControlBus.LoadOrCreate(remarkTemp);
            Check("bus remarks: direct hud-bus-remarks.json edit is honoured by the next load",
                directRemarkBus.Controls["show_alert_stall"].Remark == "失速（文件直改）"
                && HudControlBus.RemarkFor("show_alert_stall", remarkTemp) == "失速（文件直改）");
            var stateRemarkDir = Path.Combine(busTemp, "state-remarks-check");
            Directory.CreateDirectory(stateRemarkDir);
            HudControlBus.SetVariableRemark("formation_maintain", "编队已保持（自定义说明）", stateRemarkDir);
            var stateRemarkMap = HudControlBus.LoadRemarks(stateRemarkDir, persist: false);
            var stateRemarkBus = HudControlBus.LoadOrCreate(stateRemarkDir);
            Check("state remarks: read-only state output custom note persists in remarks map without creating a control",
                stateRemarkMap.TryGetValue("formation_maintain", out var stateRemarkText)
                && stateRemarkText == "编队已保持（自定义说明）"
                && !stateRemarkBus.Controls.ContainsKey("formation_maintain")
                && HudControlBus.RemarkFor("formation_maintain", stateRemarkDir) == "编队已保持（自定义说明）");
            HudControlBus.SetVariableRemark("formation_maintain", "", stateRemarkDir);
            Check("state remarks: clearing the custom note removes the entry and leaves other state notes alone",
                !HudControlBus.LoadRemarks(stateRemarkDir, persist: false).ContainsKey("formation_maintain")
                && !HudControlBus.LoadOrCreate(stateRemarkDir).Controls.ContainsKey("formation_maintain"));
            var remarkDoc = WtHud.UI.Mfd.MfdDocumentService.OfficialDocument();
            var navRemarkItem = remarkDoc.FindPage("mfdp.display.nav")!.Items.First(i => i.ControlId == "show_nav");
            var oldNavLabel = navRemarkItem.LabelText;
            var remarkRows = WtHud.UI.Mfd.MfdDocumentService.SyncRemarkToPageLabels(remarkDoc, "show_nav",
                new[] { oldNavLabel }, "导航信息（自定义备注）");
            var edgeRemarkItem = remarkDoc.FindPage("mfdp.display.nav")!.Items.First(i => i.ControlId == "show_edge");
            edgeRemarkItem.LabelText = "我的边界开关";
            var customRemarkRows = WtHud.UI.Mfd.MfdDocumentService.SyncRemarkToPageLabels(remarkDoc, "show_edge",
                new[] { "边界告警" }, "新边界备注");
            var wRemarkItem = remarkDoc.Pages.SelectMany(p => p.Items).First(i => i.ControlId == "show_w");
            var wOldLabel = wRemarkItem.LabelText;
            var wRemarkRows = WtHud.UI.Mfd.MfdDocumentService.SyncRemarkToPageLabels(remarkDoc, "show_w",
                new string?[] { null }, "机头基准 W");
            Check("mfd remarks: remark edit follows old default label but not a custom label",
                remarkRows >= 1 && navRemarkItem.LabelText == "导航信息（自定义备注）"
                && customRemarkRows == 0 && edgeRemarkItem.LabelText == "我的边界开关"
                && wOldLabel is not null && wRemarkRows >= 1 && wRemarkItem.LabelText == "机头基准 W");

            // MFD single document: id policy, archive, merge / conflict / replace / restore
            var ctlMfdDir = Path.Combine(busTemp, "mfd");
            Directory.CreateDirectory(ctlMfdDir);
            var official = WtHud.UI.Mfd.MfdDocumentService.OfficialDocument();
            official.SaveRaw(WtHud.UI.Mfd.MfdDocumentService.PathFor(ctlMfdDir));
            Check("mfd doc: official baseline uses 12-zero root",
                official.Id == "000000000000.00000000"
                && WtHud.UI.Mfd.MfdDocumentService.OfficialDocument().Id == "000000000000.00000000");
            var docA = WtHud.UI.Mfd.MfdDocumentService.OfficialDocument();
            var cp = docA.AddPage("FFR Test");
            cp.Items.Add(new HudPageItemRecord
            {
                Id = cp.Id + ".row.ffr_fuel_show.0", LabelKey = "row.ffr_fuel_show", LabelText = "燃油环表",
                Kind = "Toggle", ControlId = "ffr_fuel_show", BindingKey = "ffr_fuel_show",
            });
            docA.Controls.Add(new HudMfdControlRecord
            {
                Id = "ffr_fuel_show", Type = "toggle", Default = System.Text.Json.Nodes.JsonValue.Create(true),
                Parent = "hud_master", Scope = "project", Remark = "燃油环表",
            });
            // pure addition: id stays official root
            WtHud.UI.Mfd.MfdDocumentService.SaveDocument(ctlMfdDir, docA);
            var savedA = HudPageDocument.Load(WtHud.UI.Mfd.MfdDocumentService.PathFor(ctlMfdDir))!;
            Check("mfd save: pure additions keep official-root id",
                savedA.Id == "000000000000.00000000" && WtHud.Bus.HudControlBus.LoadOrCreate(ctlMfdDir).Controls.ContainsKey("ffr_fuel_show"));
            // label-only change: id stays
            savedA.FindPage(cp.Id)!.Items[0].LabelText = "燃油表";
            WtHud.UI.Mfd.MfdDocumentService.SaveDocument(ctlMfdDir, savedA);
            var savedLabel = HudPageDocument.Load(WtHud.UI.Mfd.MfdDocumentService.PathFor(ctlMfdDir))!;
            Check("mfd save: label-only change keeps id", savedLabel.Id == "000000000000.00000000");
            // non-incremental control-key change -> append id and archive previous
            savedLabel.Controls[0].Default = System.Text.Json.Nodes.JsonValue.Create(false);
            WtHud.UI.Mfd.MfdDocumentService.SaveDocument(ctlMfdDir, savedLabel);
            var mod = HudPageDocument.Load(WtHud.UI.Mfd.MfdDocumentService.PathFor(ctlMfdDir))!;
            Check("mfd save: control-key change appends numeric id and archives old doc",
                WtHud.Bus.MfdId.IsModified(mod.Id) && mod.Id.StartsWith("000000000000.00000000-")
                && WtHud.UI.Mfd.MfdDocumentService.ListBackups(ctlMfdDir).Count >= 1);
            // second non-incremental -> 3 segments
            mod.Controls[0].Default = System.Text.Json.Nodes.JsonValue.Create(true);
            WtHud.UI.Mfd.MfdDocumentService.SaveDocument(ctlMfdDir, mod);
            var mod2 = HudPageDocument.Load(WtHud.UI.Mfd.MfdDocumentService.PathFor(ctlMfdDir))!;
            Check("mfd save: second control change extends id path", WtHud.Bus.MfdId.Segments(mod2.Id).Length == 3);
            // restore official archives current
            var restored = WtHud.UI.Mfd.MfdDocumentService.RestoreOfficial(ctlMfdDir);
            Check("mfd restore: official pages restored and current archived",
                restored.Ok && HudPageDocument.Load(WtHud.UI.Mfd.MfdDocumentService.PathFor(ctlMfdDir))!.Id == "000000000000.00000000"
                && WtHud.UI.Mfd.MfdDocumentService.ListBackups(ctlMfdDir).Count >= 3);
            // two universal docs same official id merge; control conflict requires choice
            var u1 = WtHud.UI.Mfd.MfdDocumentService.OfficialDocument();
            var p1 = u1.AddPage("Addon A");
            p1.Items.Add(new HudPageItemRecord { Id = p1.Id + ".a.0", LabelKey = "row.a", LabelText = "A 开关", Kind = "Toggle", ControlId = "addon_a", BindingKey = "addon_a" });
            u1.Controls.Add(new HudMfdControlRecord { Id = "addon_a", Type = "toggle", Default = System.Text.Json.Nodes.JsonValue.Create(true), Remark = "A 开关" });
            var r1 = WtHud.UI.Mfd.MfdDocumentService.Import(ctlMfdDir, u1);
            var u2 = WtHud.UI.Mfd.MfdDocumentService.OfficialDocument();
            var p2 = u2.AddPage("Addon B");
            p2.Items.Add(new HudPageItemRecord { Id = p2.Id + ".b.0", LabelKey = "row.b", LabelText = "B 开关", Kind = "Toggle", ControlId = "addon_b", BindingKey = "addon_b" });
            u2.Controls.Add(new HudMfdControlRecord { Id = "addon_b", Type = "toggle", Default = System.Text.Json.Nodes.JsonValue.Create(true), Remark = "B 开关" });
            var r2 = WtHud.UI.Mfd.MfdDocumentService.Import(ctlMfdDir, u2);
            var merged = HudPageDocument.Load(WtHud.UI.Mfd.MfdDocumentService.PathFor(ctlMfdDir))!;
            Check("mfd merge: two universal addons merge with same id",
                r1.Ok && r2.Ok && merged.FindPage(p1.Id) is not null && merged.FindPage(p2.Id) is not null
                && merged.Id == "000000000000.00000000");
            var u3 = WtHud.UI.Mfd.MfdDocumentService.OfficialDocument();
            var p3 = u3.AddPage("Addon C");
            p3.Items.Add(new HudPageItemRecord { Id = p3.Id + ".a.0", LabelKey = "row.a", LabelText = "A 开关", Kind = "Toggle", ControlId = "addon_a", BindingKey = "addon_a" });
            u3.Controls.Add(new HudMfdControlRecord { Id = "addon_a", Type = "toggle", Default = System.Text.Json.Nodes.JsonValue.Create(false), Remark = "A 开关" });
            var plan = WtHud.UI.Mfd.MfdDocumentService.Analyze(merged, u3);
            Check("mfd merge: same control id with different definition is listed as conflict",
                plan.CanMerge && plan.Conflicts.Any(c => c.Kind == "control" && c.Id == "addon_a"));
            var need = WtHud.UI.Mfd.MfdDocumentService.Import(ctlMfdDir, u3);
            Check("mfd merge: conflicts require explicit choice", need.NeedsChoices && !need.Ok);
            var r3 = WtHud.UI.Mfd.MfdDocumentService.Import(ctlMfdDir, u3, new Dictionary<string, bool> { ["control:addon_a"] = false });
            var merged3 = HudPageDocument.Load(WtHud.UI.Mfd.MfdDocumentService.PathFor(ctlMfdDir))!;
            var keptCtrl = merged3.Controls.FirstOrDefault(c => c.Id == "addon_a");
            Check("mfd merge: keep-current choice keeps one switch definition and id",
                r3.Ok && keptCtrl is not null && keptCtrl.Default!.GetValue<bool>() && merged3.Id == "000000000000.00000000");
            // replace: importing a longer/diverged id replaces current
            var scratch = WtHud.UI.Mfd.MfdDocumentService.NewScratch(ctlMfdDir);
            var scratch2 = HudPageDocument.Load(WtHud.UI.Mfd.MfdDocumentService.PathFor(ctlMfdDir))!;
            var officialRef = WtHud.UI.Mfd.MfdDocumentService.OfficialDocument();
            Check("mfd new: scratch doc gets a new random root and classic full-MFD placeholder pages/rows",
                !WtHud.Bus.MfdId.IsOfficialRoot(scratch2.Id) && WtHud.Bus.MfdId.Segments(scratch2.Id).Length == 1
                && WtHud.Bus.MfdId.IsValid(scratch2.Id, out _)
                && scratch2.Pages.Count == officialRef.Pages.Count
                && scratch2.Pages.Sum(p => p.Items.Count) == officialRef.Pages.Sum(p => p.Items.Count)
                && scratch2.Pages.Sum(p => p.Items.Count) > 200);
            var incomingNew = HudPageDocument.FromJson(scratch.ToJson())!;
            incomingNew.Id = WtHud.Bus.MfdId.Append(incomingNew.Id, dev3, new[] { incomingNew.Id });
            var rep = WtHud.UI.Mfd.MfdDocumentService.Import(ctlMfdDir, incomingNew);
            Check("mfd import: longer incoming id replaces current",
                rep.Ok && rep.Replaced && HudPageDocument.Load(WtHud.UI.Mfd.MfdDocumentService.PathFor(ctlMfdDir))!.Id == incomingNew.Id);

            // custom page row bound to a bus control: parent gates it, set updates hud-bus.json
            var pageDir = Path.Combine(busTemp, "mfdpage");
            Directory.CreateDirectory(pageDir);
            var pageBus = new WtHud.Bus.HudBusFile();
            pageBus.Controls["hud_master"] = new WtHud.Bus.HudControlDef { Id = "hud_master", Type = "toggle", Value = true, Default = true, Source = "control" };
            pageBus.Controls["addon_toggle"] = new WtHud.Bus.HudControlDef
            {
                Id = "addon_toggle", Type = "toggle", Value = true, Default = true, Parent = "hud_master", Source = "mfd",
            };
            WtHud.Bus.HudControlBus.Save(pageBus, pageDir);
            var pageDoc = new HudPageDocument { Id = WtHud.Bus.MfdId.OfficialRoot };
            pageDoc.Controls.Add(new HudMfdControlRecord { Id = "addon_toggle", Type = "toggle", Default = System.Text.Json.Nodes.JsonValue.Create(true), Parent = "hud_master" });
            var customPg = pageDoc.AddPage("Bus Test");
            customPg.Items.Add(new HudPageItemRecord { Id = customPg.Id + ".bus.addon_toggle.0", LabelKey = "row.addon_toggle", LabelText = "总线开关", Kind = "Toggle", ControlId = "addon_toggle" });
            pageDoc.SaveRaw(WtHud.UI.Mfd.MfdDocumentService.PathFor(pageDir));
            var effective = WtHud.UI.Mfd.MfdPageRenderer.BuildEffective(pageDir);
            var builtPg = effective.FirstOrDefault(p => p.Key == customPg.Id);
            var builtRow = builtPg?.Items.FirstOrDefault(i => i.LabelKey == "row.addon_toggle");
            Check("mfd bus row: custom page resolves a bus-bound toggle",
                builtRow?.GetBool is not null && builtRow.SetBool is not null && builtRow.GetBool(new HudConfig()));
            builtRow!.SetBool!(new HudConfig(), false);
            Check("mfd bus row: toggling writes hud-bus.json value",
                !WtHud.Bus.HudControlBus.GetLocalBool(WtHud.Bus.HudControlBus.LoadOrCreate(pageDir), "addon_toggle"));
            WtHud.Bus.HudControlBus.SetBool(pageBus, "addon_toggle", true);
            WtHud.Bus.HudControlBus.Save(pageBus, pageDir);
            var builtRow2 = WtHud.UI.Mfd.MfdPageRenderer.BuildEffective(pageDir).First(p => p.Key == customPg.Id)
                .Items.First(i => i.LabelKey == "row.addon_toggle");
            WtHud.Bus.HudControlBus.SetBool(pageBus, "hud_master", false);
            WtHud.Bus.HudControlBus.Save(pageBus, pageDir);
            Check("mfd bus row: disabled when parent switch is off, child local retained",
                builtRow2.EnabledWhen is not null && !builtRow2.EnabledWhen(new HudConfig())
                && WtHud.Bus.HudControlBus.GetLocalBool(pageBus, "addon_toggle"));

            // shared official control layout: one canonical set + semantic roles + official MFD page
            var officialLayout = WtHud.Bus.OfficialControlLayout.Current;
            Check("official controls: show_hud is master and all shared elements exist",
                officialLayout.Find("show_hud")?.Parent is null
                && officialLayout.Find("show_fpm")?.Parent == "show_hud"
                && officialLayout.Find("show_horizon")?.Parent == "show_pitch_ladder"
                && officialLayout.Find("show_g")?.Parent == "show_data_block"
                && officialLayout.Controls.Count == 29
                && officialLayout.Roles["master"] == "show_hud"
                && officialLayout.Roles["fpm"] == "show_fpm"
                && officialLayout.Roles["fuel"] == "show_fuel"
                && officialLayout.Roles["alert_overspeed"] == "show_alert_overspeed");
            var officialBus = new WtHud.Bus.HudBusFile();
            WtHud.Bus.HudControlBus.ApplyOfficialLayout(officialBus);
            Check("official controls: bus defaults seeded, show_hud master defaults on",
                WtHud.Bus.HudControlBus.EffectiveBool(officialBus, "show_hud")
                && WtHud.Bus.HudControlBus.EffectiveBool(officialBus, "show_fpm")
                && officialBus.Controls["show_fpm"].Parent == "show_hud"
                && officialBus.Controls["show_hud"].Source == "official");
            var roleOkBus = new WtHud.Bus.HudLayoutBusConfig();
            roleOkBus.Bindings.Add(new WtHud.Bus.HudLayoutBusBinding { Role = "fpm", Target = "module:x" });
            roleOkBus.Bindings.Add(new WtHud.Bus.HudLayoutBusBinding { Role = "fuel", Target = "module:fuel" });
            Check("official roles: valid role bindings validate", WtHud.Bus.HudControlBus.Validate(officialBus, roleOkBus).Count == 0);
            var roleBad = new WtHud.Bus.HudLayoutBusConfig();
            roleBad.Bindings.Add(new WtHud.Bus.HudLayoutBusBinding { Role = "no_such_role", Target = "module:x" });
            Check("official roles: unknown role rejected", WtHud.Bus.HudControlBus.Validate(officialBus, roleBad).Any(e => e.Contains("unknown role")));

            // 1.0 expression validation must accept the control-bus variables that
            // HudProjectRenderer injects at runtime (official FFR-31MR/D uses 7 of them).
            var ffrStyleDir = new[]
            {
                Path.Combine(Environment.CurrentDirectory, "configs", "styles", "FFR-31MR-D"),
                Path.Combine(AppContext.BaseDirectory, "configs", "styles", "FFR-31MR-D"),
            }.FirstOrDefault(d => File.Exists(Path.Combine(d, "hud-modules.hudmodules")));
            var officialFfr = ffrStyleDir is null ? null : HudProjectStore.Load(ffrStyleDir, persistConverted: false);
            var officialFfrErrors = officialFfr is null ? new List<string> { "FFR style dir not found" } : HudProjectStore.Validate(officialFfr);
            var expectedFfrErrors = officialFfr is null ? 1 : HudProjectStore.Validate(officialFfr).Count;
            var ffrSpeedExprMissing = officialFfr is null || !officialFfr.Modules.Modules.TryGetValue("sci.speed", out var ffrSpeedMod)
                || !ffrSpeedMod.Units.Any(u => u.Data.Values.Any(v => v.Contains("show_alert_overspeed")));
            Check("project validator: official FFR bus-gated expressions validate without unknown fields",
                officialFfrErrors.Count == 0 && expectedFfrErrors == 0 && !ffrSpeedExprMissing);

            // 1.0.0 feedback: FFR-31MR/D used bare/unknown placement groups and empty regions,
            // so the editor tree could not show or expand its modules. The bridge must normalise
            // any such flat layout into group.center paths with a region to select.
            if (ffrStyleDir is not null)
            {
                var flatProject = HudProjectStore.Load(ffrStyleDir, persistConverted: false);
                foreach (var flatGroup in flatProject.Layout.Groups.Values) flatGroup.Regions.Clear();
                foreach (var p in flatProject.Layout.Placements)
                {
                    var dot = p.Group.IndexOf('.');
                    if (dot > 0) p.Group = p.Group[..dot];
                }
                var flatIssues = HudProjectStore.GroupPathIssues(flatProject.Layout);
                var flatSet = HudProjectBridge.ToLegacySet(flatProject, WtHud.AppPaths.DataDirectory);
                var flatGroupsOk = flatSet.Layout.Groups.Values.All(flatGr => flatGr.Regions.Count > 0);
                var flatModulesOk = flatSet.Layout.Modules.Values.All(m =>
                {
                    var dot = m.Group.IndexOf('.');
                    if (dot <= 0 || dot >= m.Group.Length - 1) return false;
                    return flatSet.Layout.Groups.TryGetValue(m.Group[..dot], out var gr)
                           && gr.Regions.ContainsKey(m.Group[(dot + 1)..]);
                });
                Check("bridge normalizes flat FFR groups for the editor tree (group.center + regions, no orphan modules)",
                    flatGroupsOk && flatModulesOk && flatSet.Layout.Modules.Count == officialFfr!.Modules.Modules.Count);
                var normalizedProject = HudProjectBridge.ProjectFromSet(flatSet);
                Check("group path validation: flat legacy FFR reports issues before load-normalisation and none after bridge round-trip",
                    flatIssues.Count == flatProject.Layout.Placements.Count
                    && HudProjectStore.GroupPathIssues(normalizedProject.Layout).Count == 0
                    && normalizedProject.Layout.Groups.Values.All(flatGr => flatGr.Regions.Count > 0));

                // All three official styles: every placement resolves to group.region, every
                // module is placed, and bridge keeps 1:1 module coverage for the editor tree.
                var officialStyleRoots = new[]
                {
                    Path.Combine(Environment.CurrentDirectory, "configs", "styles"),
                    Path.Combine(AppContext.BaseDirectory, "configs", "styles"),
                };
                var officialRoot = officialStyleRoots.FirstOrDefault(r => File.Exists(Path.Combine(r, "FFR-31MR-D", "hud-modules.hudmodules")));
                var stylesOk = officialRoot is not null;
                if (officialRoot is not null)
                {
                    foreach (var styleName in new[] { "布局1", "布局2", "FFR-31MR-D" })
                    {
                        var styleDir = Path.Combine(officialRoot, styleName);
                        if (!File.Exists(Path.Combine(styleDir, "hud-layout.hudlayout"))) { stylesOk = false; continue; }
                        var styleProject = HudProjectStore.Load(styleDir, persistConverted: false);
                        var styleSet = HudProjectBridge.ToLegacySet(styleProject, WtHud.AppPaths.DataDirectory);
                        var allPlaced = styleProject.Layout.Placements
                            .Where(p => styleProject.Modules.Modules.ContainsKey(p.Module))
                            .Select(p => p.Module).Distinct().Count() == styleProject.Modules.Modules.Count;
                        stylesOk &= HudProjectStore.Validate(styleProject).Count == 0
                                    && HudProjectStore.GroupPathIssues(styleProject.Layout).Count == 0
                                    && styleProject.MissingModules.Count == 0
                                    && styleProject.Layout.Placements.Count == styleProject.Modules.Modules.Count
                                    && allPlaced
                                    && styleSet.Layout.Modules.Count == styleProject.Modules.Modules.Count;
                    }
                }
                Check("official styles: layout1/layout2/FFR all placements resolve to group.region and bridge keeps every module", stylesOk);
            }

            var controlVarsBus = new WtHud.Bus.HudBusFile();
            WtHud.Bus.HudControlBus.ApplyOfficialLayout(controlVarsBus);
            var controlVarsBase = HudRuntimeVariables.Create(HudClockVariables.Create(), new HudRuntimeState());
            var controlVars = WtHud.Bus.HudControlBus.AsVariables(controlVarsBus, controlVarsBase);
            Check("FFR alerts: all 7 bus-gated switches are injected as true runtime variables",
                new[] { "show_alert_overspeed", "show_alert_sinkrate", "show_alert_aoa", "show_alert_stall", "show_alert_bingo", "show_nav", "show_edge" }
                    .All(id => controlVars.TryGetValue(id, out var cv) && cv.AsBool())
                && HudRuntimeVariables.Contains("show_fpm") && HudRuntimeVariables.Contains("show_horizon"));
            WtHud.Bus.HudControlBus.SetBool(controlVarsBus, "show_alert_overspeed", false);
            WtHud.Bus.HudControlBus.SetBool(controlVarsBus, "show_nav", false);
            var controlVarsOff = WtHud.Bus.HudControlBus.AsVariables(controlVarsBus, controlVarsBase);
            Check("FFR alerts: bus switch off propagates to the expression variable (alert_* raw bool unchanged)",
                !controlVarsOff["show_alert_overspeed"].AsBool() && !controlVarsOff["show_nav"].AsBool()
                && controlVarsOff["show_edge"].AsBool() && controlVarsOff["show_alert_sinkrate"].AsBool()
                && controlVarsBase.ContainsKey("alert_overspeed") && !controlVarsBase["alert_overspeed"].AsBool());

            // State-machine variable layer: registry -> reserved runtime names -> expression evaluation.
            var stateIds = HudStateMachines.OutputIds.ToList();
            Check("state machines: registry outputs are reserved runtime names and do not shadow telemetry",
                HudStateMachines.All.Count == 6 && stateIds.Count == 32
                && stateIds.Distinct(StringComparer.OrdinalIgnoreCase).Count() == stateIds.Count
                && stateIds.All(id => HudRuntimeVariables.Contains(id))
                && stateIds.All(id => !HudFields.Names.Contains(id, StringComparer.OrdinalIgnoreCase))
                && stateIds.All(id => !HudClockVariables.Contains(id))
                && stateIds.All(id => !WtHud.Bus.HudControlBus.IsValidControlId(id))
                && WtHud.Bus.HudControlBus.IsValidControlId("show_alert_overspeed"));
            var stateDefaults = HudStateMachines.AsVariables(new HudRuntimeState());
            Check("state machines: defaults — view_third/turn_assist_off on, phases/hide off",
                stateDefaults["view_third"].AsBool() && stateDefaults["turn_assist_off"].AsBool()
                && !stateDefaults["formation_converge"].AsBool() && !stateDefaults["formation_maintain"].AsBool()
                && !stateDefaults["formation_disabled"].AsBool() && !stateDefaults["hud_hidden"].AsBool()
                && stateDefaults["view_nose"].AsBool() == false && !stateDefaults.ContainsKey("aim_blend"));
            var stateOn = HudStateMachines.AsVariables(new HudRuntimeState
            {
                FormationMaintain = true, TurnAssistArming = true, HudHidden = true, HudHiddenMap = true,
                ViewCockpit = true, ViewThird = false, TurnAssistOff = false,
            });
            Check("state machines: phase/hide/view outputs follow snapshot and stay mutually exclusive",
                stateOn["formation_maintain"].AsBool() && !stateOn["formation_converge"].AsBool()
                && stateOn["turn_assist_arming"].AsBool() && !stateOn["turn_assist_off"].AsBool()
                && stateOn["hud_hidden"].AsBool() && stateOn["hud_hidden_map"].AsBool() && !stateOn["hud_hidden_manual"].AsBool()
                && stateOn["view_cockpit"].AsBool() && !stateOn["view_third"].AsBool());
            var stateDoc = HudUnitDocument.FromJson("""
            {"schemaVersion":1,"id":"state.test","units":[{"id":"state.test.cue","primitive":"Cross",
             "placement":{"anchor":"Center","offsetXDeg":0,"offsetYDeg":0},
             "visibleExpression":"show_nav && (formation_maintain || turn_assist_active)",
             "colorExpression":"hud_hidden_map ? '#FFFF3B3B' : '#F8D6FCF4'","data":{"sizeDeg":"3"}}]}
            """);
            var stateAllowed = new HashSet<string>(HudRuntimeVariables.Names, StringComparer.OrdinalIgnoreCase);
            Check("state machines: units can reference phase/hide/view outputs in expressions",
                stateDoc is not null && stateDoc.Validate(stateAllowed).Count == 0);
            var savedFormationStage = formationStage;
            formationStage = FormationStage.Maintain;
            var builtWingState = BuildRuntimeState(new HudOptions { FormationAssist = true });
            formationStage = savedFormationStage;
            var builtWingVars = HudRuntimeVariables.Create(null, builtWingState);
            Check("state wiring: BuildRuntimeState maps wing formation Maintain + off/third defaults into variables",
                builtWingState.FormationMaintain && !builtWingState.FormationConverge && !builtWingState.FormationDisabled
                && builtWingState.TurnAssistOff && builtWingState.ViewThird
                && builtWingVars["formation_maintain"].AsBool() && builtWingVars["turn_assist_off"].AsBool()
                && builtWingVars["view_third"].AsBool() && !builtWingVars["hud_hidden"].AsBool());
            var officialDoc = WtHud.UI.Mfd.MfdDocumentService.OfficialDocument();
            var sharedRows = officialDoc.Pages.SelectMany(p => p.Items).Where(i => !string.IsNullOrWhiteSpace(i.ControlId)).ToList();
            Check("official mfd: six top-level pages in order quick/display/values/functions/records/keys",
                officialDoc.Pages.Where(p => string.IsNullOrEmpty(p.ParentTitleKey)).Select(p => p.Id).SequenceEqual(WtHud.UI.Mfd.MfdOfficialLayout.TopIds)
                && officialDoc.Pages.Where(p => string.IsNullOrEmpty(p.ParentTitleKey)).Select(p => p.MenuText).SequenceEqual(new[] { "快捷", "显示", "数值", "功能", "记录", "键位" }));
            Check("official mfd: every shared control lives in the display subpages with ControlId rows",
                sharedRows.Count == officialLayout.Controls.Count
                && officialLayout.Controls.All(c => sharedRows.Any(i => i.ControlId == c.Id && i.Kind == "Toggle"))
                && officialDoc.FindPage("page.elements") is null
                && officialDoc.FindPage("mfdp.display.switches")!.Items.Any(i => i.ControlId == "show_hud")
                && officialDoc.FindPage("mfdp.display.pod")!.Items.Any(i => i.LabelKey == "row.podViewEnabled")
                && officialDoc.FindPage("mfdp.values.classic") is null
                && officialDoc.FindPage("mfdp.functions.engine") is null && officialDoc.FindPage("mfdp.functions.custom") is null
                && officialDoc.Pages.SelectMany(p => p.Items).All(i => i.ControlId is not ("show_formation" or "show_custom")));
            Check("official mfd: ensure is idempotent on new tree", !WtHud.UI.Mfd.MfdOfficialControls.EnsureOfficialControlsPage(officialDoc)
                && officialDoc.FindPage("page.elements") is null);
            var unusedBefore = WtHud.Bus.HudControlBus.EffectiveBool(officialBus, "show_fpm");
            WtHud.Bus.HudControlBus.SetBool(officialBus, "show_splash", false);
            Check("official controls: toggling an unused switch does not affect other elements",
                WtHud.Bus.HudControlBus.EffectiveBool(officialBus, "show_fpm") == unusedBefore
                && WtHud.Bus.HudControlBus.EffectiveBool(officialBus, "show_hud"));
            Check("official mfd: display entries are second-level submenus; shared switches live inside",
                officialDoc.FindPage("page.display")!.Items.Count == 13
                && officialDoc.FindPage("page.display")!.Items.All(i => i.Kind == "Submenu" && !string.IsNullOrWhiteSpace(i.SubPageId))
                && officialDoc.FindPage("mfdp.display.switches")!.Items.Any(i => i.ControlId == "show_hud")
                && officialDoc.FindPage("mfdp.display.attitude")!.Items.Any(i => i.ControlId == "show_fpm")
                && officialDoc.FindPage("mfdp.display.attitude")!.Items.Any(i => i.ControlId == "show_pitch_ladder")
                && officialDoc.FindPage("mfdp.display.nav")!.Items.Any(i => i.ControlId == "show_splash")
                && officialDoc.FindPage("mfdp.display.units")!.Items.Any(i => i.LabelKey == "row.speedUnit")
                && officialDoc.FindPage("mfdp.display.params")!.Items.Any(i => i.LabelKey == "row.fov")
                && officialDoc.FindPage("mfdp.display.params")!.Items.All(i => i.LabelKey != "row.endurance")
                && officialDoc.FindPage("mfdp.values.endurance")!.Items.Any(i => i.LabelKey == "row.endurance")
                && officialDoc.FindPage("mfdp.display.calibration")!.Items.Any(i => i.LabelKey == "row.rollCoupleMode")
                && officialDoc.FindPage("mfdp.keys.state")!.Items.Any(i => i.LabelKey == "row.keyAimHold")
                && officialDoc.FindPage("mfdp.keys.state")!.Items.Any(i => i.LabelKey == "row.keyBodyFixedHold")
                && officialDoc.FindPage("mfdp.keys.attitude")!.Items.Any(i => i.LabelKey == "row.keyLayoutUp")
                && officialDoc.FindPage("mfdp.display.heading")!.Items.Any(i => i.LabelKey == "row.tapeRadar")
                && officialDoc.FindPage("mfdp.display.nav")!.Items.Any(i => i.LabelKey == "row.mapFlip")
                && officialDoc.FindPage("mfdp.records.settings")!.Items.Any(i => i.LabelKey == "row.recEnabled")
                && officialDoc.FindPage("mfdp.functions.datalink")!.Items.Any(i => i.LabelKey == "row.dataLinkLeadId")
                && officialDoc.FindPage("mfdp.values.units") is null
                && officialDoc.FindPage("mfdp.values.display") is null
                && officialDoc.FindPage("mfdp.values.attitude") is null
                && officialDoc.FindPage("mfdp.values.formation") is null
                && officialDoc.FindPage("mfdp.values.wing") is null
                && officialDoc.FindPage("mfdp.values.lead") is null
                && officialDoc.FindPage("mfdp.display.formation") is null
                && officialDoc.FindPage("mfdp.functions.other") is null
                && officialDoc.Pages.Where(p => !string.IsNullOrEmpty(p.ParentTitleKey)).All(p => p.ParentTitleKey is not null && officialDoc.FindPage(p.ParentTitleKey) is not null));
            var formMainPage = officialDoc.FindPage("mfdp.functions.formation")!;
            var formShapePage = officialDoc.FindPage("mfdp.functions.formation.shape");
            var formWingPage = officialDoc.FindPage("mfdp.functions.formation.wing");
            var formLeadPage = officialDoc.FindPage("mfdp.functions.formation.lead");
            var formTurnPage = officialDoc.FindPage("mfdp.functions.formation.lead.turn");
            Check("official mfd formation: all formation tuning lives under 功能→编队辅助 (nested like old page)",
                formMainPage.Items.Any(i => i.LabelKey == "row.role")
                && formMainPage.Items.Any(i => i.LabelKey == "row.formation")
                && formMainPage.Items.Any(i => i.LabelKey == "row.formationOnly")
                && formMainPage.Items.Any(i => i.Kind == "Submenu" && i.SubPageId == "mfdp.functions.formation.shape")
                && formMainPage.Items.Any(i => i.Kind == "Submenu" && i.SubPageId == "mfdp.functions.formation.wing")
                && formMainPage.Items.Any(i => i.Kind == "Submenu" && i.SubPageId == "mfdp.functions.formation.lead")
                && formShapePage is not null && formShapePage.Items.Any(i => i.LabelKey == "row.fWingOffset")
                && formWingPage is not null && formWingPage.Items.Any(i => i.LabelKey == "row.leadIcon")
                && formWingPage.Items.Any(i => i.LabelKey == "row.fCallsign")
                && formWingPage.Items.Any(i => i.LabelKey == "row.fLeadFeed")
                && formLeadPage is not null && formLeadPage.Items.Any(i => i.LabelKey == "row.formationOmni")
                && formLeadPage.Items.Any(i => i.Kind == "Submenu" && i.SubPageId == "mfdp.functions.formation.lead.turn")
                && formTurnPage is not null && formTurnPage.Items.Any(i => i.LabelKey == "row.turnKey")
                && formTurnPage.Items.Any(i => i.LabelKey == "row.turnBcast")
                && formTurnPage.Items.Any(i => i.LabelKey == "row.turnG")
                && officialDoc.FindPage("mfdp.display.switches")!.Items.All(i => i.LabelKey != "row.formationOnly")
                && officialDoc.FindPage("mfdp.values.alerts") is not null
                && officialDoc.FindPage("page.values")!.Items.Count == 2);
            var oldIa = new HudPageDocument { Id = "000000000000.00000000" };
            oldIa.Pages.Add(new HudPageRecord { Id = "page.quick", TitleKey = "page.quick", TitleText = "快捷", MenuKey = "page.quick" });
            oldIa.Pages.Add(new HudPageRecord
            {
                Id = "page.values", TitleKey = "page.values", TitleText = "数值", MenuKey = "page.values",
                Items = { new HudPageItemRecord { Id = "page.values.menu", LabelKey = "menu.mfdp.values.units", Kind = "Submenu", SubPageId = "mfdp.values.units" } },
            });
            oldIa.Pages.Add(new HudPageRecord
            {
                Id = "page.functions", TitleKey = "page.functions", TitleText = "功能", MenuKey = "page.functions",
                Items = { new HudPageItemRecord { Id = "page.functions.menu", LabelKey = "menu.mfdp.functions.other", Kind = "Submenu", SubPageId = "mfdp.functions.other" } },
            });
            oldIa.Pages.Add(new HudPageRecord
            {
                Id = "mfdp.values.units", TitleKey = "mfdp.values.units", TitleText = "单位制", ParentTitleKey = "page.values",
                Items =
                {
                    new HudPageItemRecord
                    {
                        Id = "mfdp.values.units.row.speedUnit", LabelKey = "row.speedUnit", LabelText = "我的速度单位",
                        Kind = "Enum", ControlId = "speed_unit", BindingKey = "row.speedUnit", Choices = new[] { "unit.kmh", "unit.kt" },
                    },
                },
            });
            oldIa.Pages.Add(new HudPageRecord { Id = "mfdp.functions.other", TitleKey = "mfdp.functions.other", TitleText = "其他功能", ParentTitleKey = "page.functions" });
            oldIa.Pages.Add(new HudPageRecord
            {
                Id = "custom.mine", TitleKey = "custom.mine", TitleText = "我的页面", MenuText = "我的页面", MenuKey = "custom.mine",
                Items = { new HudPageItemRecord { Id = "custom.mine.row", LabelKey = "row.custom", LabelText = "我的行", Kind = "ReadOnly" } },
            });
            var iaMigrated = WtHud.UI.Mfd.MfdOfficialLayout.UpgradeNewTree(oldIa);
            var iaUnitRow = oldIa.FindPage("mfdp.display.units")?.Items.FirstOrDefault(i => i.LabelKey == "row.speedUnit");
            Check("official mfd IA migration: old six-page doc moves rows, keeps overrides and custom pages",
                iaMigrated
                && iaUnitRow is not null && iaUnitRow.LabelText == "我的速度单位" && iaUnitRow.ControlId == "speed_unit"
                && oldIa.FindPage("mfdp.values.units") is null && oldIa.FindPage("mfdp.functions.other") is null
                && oldIa.FindPage("mfdp.functions.formation.shape") is not null
                && oldIa.FindPage("custom.mine")?.Items.Any(i => i.LabelKey == "row.custom") == true
                && !WtHud.UI.Mfd.MfdOfficialLayout.UpgradeNewTree(oldIa));
            // MFD SAVE copies the working HudConfig and calls Save(): a stale legacy field must not
            // overwrite a shared bus control that was toggled through a bus-bound MFD row.
            var syncBus = new WtHud.Bus.HudBusFile();
            WtHud.Bus.HudControlBus.ApplyOfficialLayout(syncBus);
            var staleCfg = new HudConfig { ShowFpm = true, ShowPitchLadder = true, HudVisible = true };
            WtHud.Bus.HudControlBus.SetBool(syncBus, "show_fpm", false);
            WtHud.Bus.HudControlBus.SetBool(syncBus, "show_hud", false);
            WtHud.Bus.HudControlBus.SyncFromConfig(syncBus, staleCfg);
            var rebuiltCfg = WtHud.Bus.HudControlBus.BuildConfig(syncBus);
            Check("official controls: bus-authoritative on config save (stale _work cannot clobber)",
                !WtHud.Bus.HudControlBus.EffectiveBool(syncBus, "show_fpm")
                && !WtHud.Bus.HudControlBus.GetLocalBool(syncBus, "show_fpm")
                && !WtHud.Bus.HudControlBus.EffectiveBool(syncBus, "show_hud")
                && !rebuiltCfg.ShowFpm && !rebuiltCfg.HudVisible);

            // New six-page MFD tree: second-level entries, quick page (hud-quick.json), view gating.
            var treeDir = Path.Combine(busTemp, "mfdnew");
            Directory.CreateDirectory(treeDir);
            HudProjectStore.Save(new HudProject
            {
                Layout = new HudProjectLayoutFile { ViewId = WtHud.UI.Mfd.MfdViewContext.Classic },
            }, treeDir);
            WtHud.UI.Mfd.MfdDocumentService.OfficialDocument().SaveRaw(WtHud.UI.Mfd.MfdDocumentService.PathFor(treeDir));
            WtHud.UI.Mfd.MfdQuickOptions.Save(treeDir, new WtHud.UI.Mfd.MfdQuickFile
            {
                Items =
                {
                    new WtHud.UI.Mfd.MfdQuickEntry { Key = "row.show_hud" },
                    new WtHud.UI.Mfd.MfdQuickEntry { Key = "row.fov" },
                    new WtHud.UI.Mfd.MfdQuickEntry { Key = "row.tapeRadar" },
                    new WtHud.UI.Mfd.MfdQuickEntry { Key = "row.diagState" },
                },
            });
            var treeEff = WtHud.UI.Mfd.MfdPageRenderer.BuildEffective(treeDir);
            Check("mfd tree: quick is first page and follows hud-quick.json order",
                treeEff.Count == WtHud.UI.Mfd.MfdOfficialLayout.TopLevelCount
                && treeEff[0].Key == "page.quick"
                && treeEff[0].Items.Select(i => i.LabelKey).SequenceEqual(new[] { "row.show_hud", "row.fov", "row.tapeRadar", "row.diagState" }));
            var treeDisplay = treeEff.First(p => p.Key == "page.display");
            var treeSwitches = treeDisplay.Items.First(i => i.LabelKey == "menu.mfdp.display.switches").SubPage!.Invoke();
            var quickHud = treeEff[0].Items[0];
            quickHud.SetBool!(new HudConfig(), false);
            Check("mfd tree: second-level display entry resolves switches and quick toggle shares bus state",
                treeSwitches.Items.Count == 8 && treeSwitches.Items[0].LabelKey == "row.show_hud"
                && !WtHud.Bus.HudControlBus.EffectiveBool(WtHud.Bus.HudControlBus.LoadOrCreate(treeDir), "show_hud")
                && !treeSwitches.Items[0].GetBool!(new HudConfig()));
            var quickClassic = treeEff[0].Items[2];
            var quickRead = treeEff[0].Items[3];
            Check("mfd tree: quick supports number/readonly and classic calibration is enabled on classic view",
                quickClassic.LabelKey == "row.tapeRadar" && quickClassic.IsEnabled(new HudConfig())
                && quickRead.LabelKey == "row.diagState" && quickRead.Kind == WtHud.UI.Mfd.ItemKind.ReadOnly && quickRead.GetText is not null);
            HudProjectStore.Save(new HudProject
            {
                Layout = new HudProjectLayoutFile { ViewId = WtHud.UI.Mfd.MfdViewContext.Ffr },
            }, treeDir);
            var treeFfr = WtHud.UI.Mfd.MfdPageRenderer.BuildEffective(treeDir);
            var quickClassicOff = treeFfr[0].Items.First(i => i.LabelKey == "row.tapeRadar");
            var fovFfr = treeFfr[0].Items.First(i => i.LabelKey == "row.fov");
            Check("mfd tree: view-specific row is greyed out on another layout, shared row stays enabled",
                !quickClassicOff.IsEnabled(new HudConfig())
                && quickClassicOff.DisabledText?.Invoke(new HudConfig()) == "当前布局未使用"
                && fovFfr.IsEnabled(new HudConfig()));
            var secondLevelCount = 0;
            var emptySecondLevel = new List<string>();
            foreach (var top in treeFfr)
                foreach (var entry in top.Items.Where(i => i.Kind == WtHud.UI.Mfd.ItemKind.Submenu))
                {
                    secondLevelCount++;
                    var sub = entry.SubPage?.Invoke();
                    var special = sub is not null && (sub.TitleKey == "page.snapshots" || sub.TitleKey == "page.flightlog");
                    if (sub is null || (sub.Items.Count == 0 && !special)) emptySecondLevel.Add(entry.LabelKey);
                }
            Check("mfd tree: every second-level entry resolves to rows (动态快照/记录页除外)",
                secondLevelCount >= 29 && emptySecondLevel.Count == 0);
            var nestedForm = treeFfr.First(p => p.Key == "page.functions").Items
                .First(i => i.LabelKey == "menu.mfdp.functions.formation").SubPage!.Invoke();
            var nestedFormWing = nestedForm.Items.First(i => i.LabelKey == "menu.mfdp.functions.formation.wing").SubPage!.Invoke();
            var nestedFormTurn = nestedForm.Items.First(i => i.LabelKey == "menu.mfdp.functions.formation.lead").SubPage!.Invoke()
                .Items.First(i => i.LabelKey == "menu.mfdp.functions.formation.lead.turn").SubPage!.Invoke();
            Check("mfd tree: nested formation pages resolve (wing rows, turn key, key page no longer duplicates turn key)",
                nestedFormWing.Items.Any(i => i.LabelKey == "row.leadIcon")
                && nestedFormTurn.Items.Any(i => i.LabelKey == "row.turnKey")
                && treeFfr.First(p => p.Key == "page.keys").Items
                    .First(i => i.LabelKey == "menu.mfdp.keys.attitude").SubPage!.Invoke()
                    .Items.All(i => i.LabelKey != "row.turnKey"));
        }
        finally
        {
            Environment.SetEnvironmentVariable(WtHud.Bus.DeviceId.EnvOverride, prevDeviceEnv);
            try { Directory.Delete(busTemp, recursive: true); } catch { }
        }

        var engineTape = new List<HudPrim>();
        HudDraw.Tape(engineTape, new HudTapeSpec
        {
            Value = 1500,
            Min = 0,
            Max = 3000,
            TickStep = 100,
            HalfTickCount = 4,
            Orientation = HudTapeOrientation.Horizontal,
            CenterX = 500,
            CenterY = 300,
            HalfLengthPx = 80,
        });
        Check("engine: horizontal tape emits ticks and labels",
            engineTape.Count >= 2 && engineTape.Any(p => p.Kind == HudPrimKind.Text));

        var engineUnits = new List<HudUnit>();
        var registry = new HudFeatureRegistry().Register(new SelfTestHudFeature());
        registry.CollectAll(new HudFeatureContext
        {
            Snapshot = new TelemetrySnapshot { Valid = true, IasKmh = 500 },
            Config = new HudConfig(),
        }, engineUnits);
        Check("engine: feature registry collects semantic units",
            engineUnits.Count == 1 && engineUnits[0].Role == HudUnitRole.Readout);

        var formationFeature = new FormationUnitFeature
        {
            Contacts = new[]
            {
                new FriendlyContact(-8.0, 820, "wing"),
                new FriendlyContact(14.0, 2400, "wing"),
            },
        };
        var formationUnits = new List<HudUnit>();
        formationFeature.Collect(new HudFeatureContext
        {
            Snapshot = new TelemetrySnapshot { Valid = true },
            Config = new HudConfig(),
        }, formationUnits);
        Check("engine: formation feature emits marker and guidance units",
            formationUnits.Count == 3
            && formationUnits.Count(u => u.Role == HudUnitRole.Marker) == 2
            && formationUnits.Any(u => u.Role == HudUnitRole.Guidance)
            && formationUnits[0].Children.Count == 1
            && formationUnits[0].Primitive == HudUnitPrimitive.Marker);

        var placed = new List<HudPrim>();
        new HudPresentationLayer().Present(engineUnits, new HudPresentationContext
        {
            WidthPx = 1000,
            HeightPx = 600,
            PxPerDeg = 10,
        }, placed);
        Check("engine: presentation layer turns units into prims",
            placed.Count == 1 && placed[0].Kind == HudPrimKind.Text);

        var tapeUnit = new HudUnit
        {
            Id = "tape.test",
            Source = "selftest.tape",
            Role = HudUnitRole.Readout,
            Primitive = HudUnitPrimitive.Tape,
            Placement = new HudUnitPlacement { Anchor = HudAnchor.MiddleLeft, HeightDeg = 12 },
            Data = new Dictionary<string, HudValue>
            {
                ["value"] = HudValue.FromNumber(450),
                ["min"] = HudValue.FromNumber(0),
                ["max"] = HudValue.FromNumber(1000),
                ["tickStep"] = HudValue.FromNumber(50),
            },
        };
        var tapePrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { tapeUnit }, new HudPresentationContext
        {
            WidthPx = 1280,
            HeightPx = 720,
            PxPerDeg = 16,
        }, tapePrims);
        Check("engine: presentation layer renders tape units",
            tapePrims.Count > 2 && tapePrims.Any(p => p.Kind == HudPrimKind.Text));
        Check("engine: tape golden geometry",
            HudPrimSnapshot.Compute(tapePrims)
            == "9d9e19fb6794b55251fc4186398aebff15808d0641a48212c5a03b0fcf853793");

        // 3D plane arrow: cursor-dart on a tilted HUD-fixed plane, direction expression + tail label.
        HudUnit MakePlaneArrow(double tiltX, bool inward, double rollMultiplier = 1.0) => new()
        {
            Id = "arrow.test", Source = "selftest.arrow", Role = HudUnitRole.Guidance,
            Primitive = HudUnitPrimitive.PlaneArrow,
            Placement = new HudUnitPlacement { Anchor = HudAnchor.Center, Scale = 1.0 },
            Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["distanceDeg"] = HudValue.FromText("6"),
                ["directionExpression"] = HudValue.FromText("dir"),
                ["tiltXDeg"] = HudValue.FromText(tiltX.ToString(CultureInfo.InvariantCulture)),
                ["tiltYDeg"] = HudValue.FromText("0"), ["tiltZDeg"] = HudValue.FromText("0"),
                ["tiltRollMultiplier"] = HudValue.FromText(rollMultiplier.ToString(CultureInfo.InvariantCulture)),
                ["lengthDeg"] = HudValue.FromText("3"), ["widthDeg"] = HudValue.FromText("1"),
                ["notch"] = HudValue.FromText("0.28"), ["inward"] = HudValue.FromBool(inward),
                ["labelExpression"] = HudValue.FromText("disttext"),
                ["labelFontScale"] = HudValue.FromText("0.8"), ["labelGapDeg"] = HudValue.FromText("0.1"),
                ["labelBackDeg"] = HudValue.FromText("0.3"), ["lineWidth"] = HudValue.FromText("2"),
            },
        };
        List<HudPrim> RenderArrow(double tiltX, bool inward, double direction = 90, double rollMultiplier = 1.0)
        {
            var eval = new HudEvalContext
            {
                Snapshot = new TelemetrySnapshot { Valid = true },
                Variables = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
                {
                    ["dir"] = HudValue.FromNumber(direction), ["disttext"] = HudValue.FromText("9km"),
                },
            };
            var prims = new List<HudPrim>();
            new HudPresentationLayer().Present(new[] { MakePlaneArrow(tiltX, inward, rollMultiplier) }, new HudPresentationContext
            {
                WidthPx = 1280, HeightPx = 720, PxPerDeg = 16, FontSize = 16, Eval = eval,
            }, prims);
            return prims;
        }
        var arrowFlat = RenderArrow(0, false);
        var arrowTilt = RenderArrow(60, false);
        var arrowIn = RenderArrow(0, true);
        HudPrim? Dart(List<HudPrim> list) => list.FirstOrDefault(p => p.Kind == HudPrimKind.Polyline && p.Closed && p.Points.Count == 4);
        var flatDart = Dart(arrowFlat); var tiltDart = Dart(arrowTilt); var inDart = Dart(arrowIn);
        Check("engine: 3D plane arrow renders cursor dart + tail label, points along direction",
            flatDart is not null && flatDart.Points[0].Y < flatDart.Points[1].Y
            && arrowFlat.Any(p => p.Kind == HudPrimKind.Text && p.Text == "9km")
            && Math.Abs(flatDart.Points[1].X - 640) < 20);
        Check("engine: 3D plane arrow tilt foreshortens; inward flips tip vs base",
            flatDart is not null && tiltDart is not null && inDart is not null
            && Math.Abs(tiltDart.Points[0].Y - tiltDart.Points[1].Y) < Math.Abs(flatDart.Points[0].Y - flatDart.Points[1].Y) * 0.75
            && inDart.Points[0].Y > inDart.Points[1].Y);
        double ScreenArea(HudPrim? p)
        {
            if (p is null) return 0;
            double sum = 0;
            for (var i = 0; i < p.Points.Count; i++)
            {
                var a = p.Points[i]; var b = p.Points[(i + 1) % p.Points.Count];
                sum += a.X * b.Y - b.X * a.Y;
            }
            return Math.Abs(sum) * 0.5;
        }
        var sideNoRoll = Dart(RenderArrow(85, false, 0, 0));
        var sideRoll = Dart(RenderArrow(85, false, 0, 1.2));
        Check("engine: tilt-angle multiplier rolls sideways dart about heading axis, restoring screen area at 85° tilt",
            sideNoRoll is not null && sideRoll is not null
            && ScreenArea(sideRoll) > ScreenArea(sideNoRoll) * 2.0);
        var blinkUnit = MakePlaneArrow(0, false, 0);
        blinkUnit.Data["directionExpression"] = HudValue.FromText("dir");
        blinkUnit.Data["animationMode"] = HudValue.FromText("blink");
        blinkUnit.Data["animationSpeed"] = HudValue.FromText("5");
        blinkUnit.Data["animationMin"] = HudValue.FromText("0");
        blinkUnit.Data["animationMax"] = HudValue.FromText("1");
        blinkUnit.Data["animationGate"] = HudValue.FromText("gate");
        List<HudPrim> RenderBlink(double time, bool gate)
        {
            var eval = new HudEvalContext
            {
                Snapshot = new TelemetrySnapshot { Valid = true },
                Variables = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
                {
                    ["dir"] = HudValue.FromNumber(0), ["disttext"] = HudValue.FromText("9km"),
                    ["gate"] = HudValue.FromBool(gate),
                },
            };
            var prims = new List<HudPrim>();
            new HudPresentationLayer().Present(new[] { blinkUnit }, new HudPresentationContext
            {
                WidthPx = 1280, HeightPx = 720, PxPerDeg = 16, FontSize = 16, Eval = eval,
                AnimationTimeSeconds = time,
            }, prims);
            return prims;
        }
        Check("animation gate: high-frequency blink only while gate true; steady when gate false",
            Dart(RenderBlink(0.1, true)) is not null && Dart(RenderBlink(0.3, true)) is null
            && Dart(RenderBlink(0.3, false)) is not null);

        // ---- v1.0.3 unified animation clip: per-property tracks / easing / loop+once / gate+freeze+speed ----
        HudPresentationContext AnimCtx(double time, Dictionary<string, HudValue>? vars = null) => new()
        {
            WidthPx = 1000, HeightPx = 600, PxPerDeg = 10, AnimationTimeSeconds = time,
            Eval = vars is null ? null : new HudEvalContext
            {
                Snapshot = new TelemetrySnapshot { Valid = true }, Variables = vars,
            },
        };
        bool NearAnim(double x, double y, double eps = 1e-6) => Math.Abs(x - y) <= eps;
        var clipUnit = new HudUnit
        {
            Id = "anim.clip", Source = "selftest.anim", Primitive = HudUnitPrimitive.Text, Text = "CLIP",
            Animation = new HudAnimationSpec
            {
                Loop = "loop",
                Tracks = new List<HudAnimationTrack>
                {
                    new() { Channel = "opacity", Keys = { new() { Time = 0, Value = 1, Easing = "linear" }, new() { Time = 1, Value = 0, Easing = "linear" } } },
                    new() { Channel = "offsetX", Keys = { new() { Time = 0, Value = 0, Easing = "linear" }, new() { Time = 1, Value = 10, Easing = "linear" } } },
                    new() { Channel = "offsetY", Keys = { new() { Time = 0, Value = 0, Easing = "linear" }, new() { Time = 1, Value = -10, Easing = "linear" } } },
                    new() { Channel = "scale", Keys = { new() { Time = 0, Value = 1, Easing = "linear" }, new() { Time = 1, Value = 2, Easing = "linear" } } },
                },
            },
        };
        var clipMid = HudAnimate.EvaluateUnit(clipUnit, AnimCtx(0.5), out var clipHidden);
        Check("animation clip v1: per-property tracks combine opacity/offsetX/offsetY/scale",
            !clipHidden && NearAnim(clipMid.Opacity, 0.5) && NearAnim(clipMid.OffsetXDeg, 5)
            && NearAnim(clipMid.OffsetYDeg, -5) && NearAnim(clipMid.Scale, 1.5));
        var clipLoop = HudAnimate.EvaluateUnit(clipUnit, AnimCtx(1.5), out _);
        clipUnit.Animation!.Loop = "once";
        var clipOnceEnd = HudAnimate.EvaluateUnit(clipUnit, AnimCtx(1.5), out _);
        var clipOnceMid = HudAnimate.EvaluateUnit(clipUnit, AnimCtx(0.5), out _);
        Check("animation clip v1: loop wraps; once clamps to last keyframe",
            NearAnim(clipLoop.Opacity, 0.5) && NearAnim(clipOnceEnd.Opacity, 0) && NearAnim(clipOnceMid.Opacity, 0.5));
        var holdUnit = new HudUnit
        {
            Id = "anim.hold", Source = "selftest.anim", Primitive = HudUnitPrimitive.Text, Text = "HOLD",
            Animation = new HudAnimationSpec
            {
                Tracks = new List<HudAnimationTrack>
                {
                    new() { Channel = "opacity", Keys =
                    {
                        new() { Time = 0, Value = 1, Easing = "hold" },
                        new() { Time = 0.25, Value = 0, Easing = "hold" },
                        new() { Time = 0.5, Value = 1, Easing = "hold" },
                    } },
                },
            },
        };
        Check("animation clip v1: hold easing is a true step (no mid-fade)",
            NearAnim(HudAnimate.EvaluateUnit(holdUnit, AnimCtx(0.24), out _).Opacity, 1)
            && NearAnim(HudAnimate.EvaluateUnit(holdUnit, AnimCtx(0.25), out _).Opacity, 0)
            && NearAnim(HudAnimate.EvaluateUnit(holdUnit, AnimCtx(0.49), out _).Opacity, 0)
            && NearAnim(HudAnimate.EvaluateUnit(holdUnit, AnimCtx(0.5), out _).Opacity, 1));
        HudUnit SineUnit(string easing) => new()
        {
            Id = "anim." + easing, Source = "selftest.anim", Primitive = HudUnitPrimitive.Text, Text = "SINE",
            Animation = new HudAnimationSpec
            {
                Tracks = new List<HudAnimationTrack>
                {
                    new() { Channel = "opacity", Keys = { new() { Time = 0, Value = 0, Easing = easing }, new() { Time = 1, Value = 1, Easing = "linear" } } },
                },
            },
        };
        Check("animation clip v1: sineIn/sineOut/sineInOut easing curves",
            NearAnim(HudAnimate.EvaluateUnit(SineUnit("sineIn"), AnimCtx(0.5), out _).Opacity, 1 - Math.Cos(Math.PI * 0.25), 1e-6)
            && NearAnim(HudAnimate.EvaluateUnit(SineUnit("sineOut"), AnimCtx(0.5), out _).Opacity, Math.Sin(Math.PI * 0.25), 1e-6)
            && NearAnim(HudAnimate.EvaluateUnit(SineUnit("sineInOut"), AnimCtx(0.5), out _).Opacity, 0.5, 1e-6));
        var gateVars = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
        {
            ["gate"] = HudValue.FromBool(true), ["freeze"] = HudValue.FromBool(false), ["speed"] = HudValue.FromNumber(2),
        };
        var gateFreezeUnit = new HudUnit
        {
            Id = "anim.gate", Source = "selftest.anim", Primitive = HudUnitPrimitive.Text, Text = "GF",
            Animation = new HudAnimationSpec
            {
                Gate = "gate", Freeze = "freeze", SpeedExpression = "speed",
                Tracks = new List<HudAnimationTrack>
                {
                    new() { Channel = "opacity", Keys = { new() { Time = 0, Value = 0, Easing = "linear" }, new() { Time = 1, Value = 1, Easing = "linear" } } },
                },
            },
        };
        var gfOn = HudAnimate.EvaluateUnit(gateFreezeUnit, AnimCtx(0.25, gateVars), out _);
        gateVars["gate"] = HudValue.FromBool(false);
        var gfGateOff = HudAnimate.EvaluateUnit(gateFreezeUnit, AnimCtx(0.25, gateVars), out _);
        gateVars["gate"] = HudValue.FromBool(true); gateVars["freeze"] = HudValue.FromBool(true);
        var gfFreeze = HudAnimate.EvaluateUnit(gateFreezeUnit, AnimCtx(0.25, gateVars), out _);
        gateVars["freeze"] = HudValue.FromBool(false); gateVars["speed"] = HudValue.FromNumber(0.5);
        var gfSlow = HudAnimate.EvaluateUnit(gateFreezeUnit, AnimCtx(0.5, gateVars), out _);
        Check("animation clip v1: speed is a playback multiplier; gate/freeze keep static base pose",
            NearAnim(gfOn.Opacity, 0.5) && NearAnim(gfGateOff.Opacity, 1) && NearAnim(gfFreeze.Opacity, 1) && NearAnim(gfSlow.Opacity, 0.25));
        const string inlineClipJson = """
            {"schemaVersion":1,"units":[{"id":"u.inline","source":"test","primitive":"Text","text":"INLINE",
              "animation":{"loop":"once","tracks":[{"channel":"opacity","keys":[
                {"time":0,"value":0,"easing":"hold"},{"time":1,"value":1,"easing":"linear"}]}]}}]}
            """;
        var inlineDoc = HudUnitDocument.FromJson(inlineClipJson);
        var inlineUnit = inlineDoc?.ToUnits().FirstOrDefault();
        var inlineRound = inlineDoc is null ? null : HudUnitDocument.FromUnits(inlineDoc.ToUnits());
        Check("animation clip v1: HUD unit inline clip survives hud-units JSON round-trip and evaluates",
            inlineUnit is not null && inlineRound is not null
            && inlineRound.Units[0].Animation?.Loop == "once"
            && inlineRound.Units[0].Animation?.Tracks.Count == 1
            && NearAnim(HudAnimate.EvaluateUnit(inlineUnit!, AnimCtx(0.5), out _).Opacity, 0)
            && NearAnim(HudAnimate.EvaluateUnit(inlineUnit!, AnimCtx(1.0), out _).Opacity, 1));

        // ---- v1.0.3 trigger (edge one-shot) + multi-state switching ----
        HudPresentationContext StateCtx(double wall, Dictionary<string, HudValue> vars,
            string? forcedState = null, double? previewTime = null) => new()
        {
            WidthPx = 1000, HeightPx = 600, PxPerDeg = 10,
            AnimationWallTimeSeconds = previewTime is null ? wall : null,
            AnimationTimeSeconds = previewTime,
            PreviewAnimationState = forcedState,
            AnimationScopeKey = "selftest.states",
            Eval = new HudEvalContext { Snapshot = new TelemetrySnapshot { Valid = true }, Variables = vars },
        };
        HudUnit MakeStateUnit(string id, string key, HudAnimationSpec spec) => new()
        {
            Id = id, AnimationKey = key, Source = "selftest.anim", Primitive = HudUnitPrimitive.Text, Text = "ST", Animation = spec,
        };
        HudAnimate.ResetAnimationPlayback("selftest.states");
        var trigVars = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase) { ["go"] = HudValue.FromBool(false) };
        var triggerUnit = MakeStateUnit("trig.unit", "module:trig", new HudAnimationSpec
        {
            Trigger = "go", Loop = "once",
            Tracks = new List<HudAnimationTrack>
            {
                new() { Channel = "opacity", Keys =
                {
                    new() { Time = 0, Value = 0, Easing = "linear" },
                    new() { Time = 1, Value = 0.8, Easing = "linear" },
                } },
            },
        });
        var trigIdle = HudAnimate.EvaluateUnit(triggerUnit, StateCtx(10.0, trigVars), out _);
        trigVars["go"] = HudValue.FromBool(true);
        var trigStart = HudAnimate.EvaluateUnit(triggerUnit, StateCtx(10.0, trigVars), out _);
        var trigQuarter = HudAnimate.EvaluateUnit(triggerUnit, StateCtx(10.25, trigVars), out _);
        var trigHeld = HudAnimate.EvaluateUnit(triggerUnit, StateCtx(11.5, trigVars), out _);
        trigVars["go"] = HudValue.FromBool(false);
        var trigReleased = HudAnimate.EvaluateUnit(triggerUnit, StateCtx(12.0, trigVars), out _);
        trigVars["go"] = HudValue.FromBool(true);
        var trigAgain = HudAnimate.EvaluateUnit(triggerUnit, StateCtx(13.0, trigVars), out _);
        Check("animation trigger v1: rising edge restarts once-clip from 0, holds last, release->base, next edge restarts",
            NearAnim(trigIdle.Opacity, 1) && NearAnim(trigStart.Opacity, 0) && NearAnim(trigQuarter.Opacity, 0.2)
            && NearAnim(trigHeld.Opacity, 0.8) && NearAnim(trigReleased.Opacity, 1) && NearAnim(trigAgain.Opacity, 0));
        // Units inheriting the same module default share the trigger clock.
        var sharedOther = MakeStateUnit("trig.other", "module:trig", triggerUnit.Animation!);
        trigVars["go"] = HudValue.FromBool(true);
        var sharedAfter = HudAnimate.EvaluateUnit(sharedOther, StateCtx(13.1, trigVars), out _);
        Check("animation trigger v1: shared module AnimationKey keeps multiple units in sync",
            NearAnim(sharedAfter.Opacity, 0.08));

        HudAnimate.ResetAnimationPlayback("selftest.states");
        var stateVars = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
        {
            ["alarm"] = HudValue.FromBool(false), ["calm"] = HudValue.FromBool(false),
        };
        var stateUnit = MakeStateUnit("state.unit", "module:states", new HudAnimationSpec
        {
            Loop = "loop",
            Tracks = new List<HudAnimationTrack>
            {
                new() { Channel = "opacity", Keys = { new() { Time = 0, Value = 1 }, new() { Time = 1, Value = 1 } } },
            },
            States = new List<HudAnimationState>
            {
                new()
                {
                    Id = "alarm", Name = "告警", Condition = "alarm",
                    Animation = new HudAnimationSpec
                    {
                        Loop = "once",
                        Tracks = new List<HudAnimationTrack>
                        {
                            new() { Channel = "opacity", Keys =
                            {
                                new() { Time = 0, Value = 0.2, Easing = "linear" },
                                new() { Time = 1, Value = 0.6, Easing = "linear" },
                            } },
                        },
                    },
                },
                new()
                {
                    Id = "calm", Name = "巡航", Condition = "calm",
                    Animation = new HudAnimationSpec
                    {
                        Loop = "loop",
                        Tracks = new List<HudAnimationTrack>
                        {
                            new() { Channel = "opacity", Keys =
                            {
                                new() { Time = 0, Value = 0.3, Easing = "linear" },
                                new() { Time = 0.5, Value = 0.7, Easing = "linear" },
                                new() { Time = 1, Value = 0.3, Easing = "linear" },
                            } },
                        },
                    },
                },
            },
        });
        var stDefault = HudAnimate.EvaluateUnit(stateUnit, StateCtx(20.0, stateVars), out _);
        stateVars["alarm"] = HudValue.FromBool(true);
        var stEnter = HudAnimate.EvaluateUnit(stateUnit, StateCtx(20.0, stateVars), out _);
        var stMid = HudAnimate.EvaluateUnit(stateUnit, StateCtx(20.5, stateVars), out _);
        var stEnd = HudAnimate.EvaluateUnit(stateUnit, StateCtx(22.0, stateVars), out _);
        stateVars["calm"] = HudValue.FromBool(true);
        var stPriority = HudAnimate.EvaluateUnit(stateUnit, StateCtx(22.5, stateVars), out _);
        stateVars["alarm"] = HudValue.FromBool(false);
        var stCalmEnter = HudAnimate.EvaluateUnit(stateUnit, StateCtx(23.0, stateVars), out _);
        var stCalmHalf = HudAnimate.EvaluateUnit(stateUnit, StateCtx(23.5, stateVars), out _);
        stateVars["alarm"] = HudValue.FromBool(true);
        var stRetrigger = HudAnimate.EvaluateUnit(stateUnit, StateCtx(24.0, stateVars), out _);
        stateVars["alarm"] = HudValue.FromBool(false);
        stateVars["calm"] = HudValue.FromBool(false);
        var stBackDefault = HudAnimate.EvaluateUnit(stateUnit, StateCtx(24.5, stateVars), out _);
        Check("animation states v1: first matching state wins; enter resets local clock; once holds; switching resets; none -> default",
            NearAnim(stDefault.Opacity, 1) && NearAnim(stEnter.Opacity, 0.2) && NearAnim(stMid.Opacity, 0.4)
            && NearAnim(stEnd.Opacity, 0.6) && NearAnim(stPriority.Opacity, 0.6)
            && NearAnim(stCalmEnter.Opacity, 0.3) && NearAnim(stCalmHalf.Opacity, 0.7)
            && NearAnim(stRetrigger.Opacity, 0.2) && NearAnim(stBackDefault.Opacity, 1));

        // Timeline preview: forced state at playhead; trigger is ignored while scrubbing (playhead = local time).
        var previewAlarm = HudAnimate.EvaluateUnit(stateUnit, StateCtx(0, stateVars, forcedState: "alarm", previewTime: 0.5), out _);
        var previewDefault = HudAnimate.EvaluateUnit(stateUnit, StateCtx(0, stateVars, forcedState: "@default", previewTime: 0.5), out _);
        var previewTrigger = HudAnimate.EvaluateUnit(triggerUnit, StateCtx(0, trigVars, forcedState: "@default", previewTime: 0.25), out _);
        Check("animation states v1: timeline preview forces selected state / default at playhead local time",
            NearAnim(previewAlarm.Opacity, 0.4) && NearAnim(previewDefault.Opacity, 1) && NearAnim(previewTrigger.Opacity, 0.2));
        HudAnimate.ResetAnimationPlayback("selftest.states");

        // Cross migration equivalence: legacy AnimationId+data (warning-flash + speed/steady expressions)
        // vs the inline clip produced by the HUD-unit timeline (hold keyframes, speed = expr/3.2, freeze).
        var crossVars = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
        {
            ["terrain_impact_blink_speed"] = HudValue.FromNumber(7.6),
            ["terrain_impact_steady"] = HudValue.FromBool(false),
        };
        var legacyCross = new HudUnit
        {
            Id = "cross.legacy", Source = "selftest.anim", Primitive = HudUnitPrimitive.Text, Text = "X",
            AnimationId = "warning-flash",
            Data =
            {
                ["animationSpeedExpression"] = HudValue.FromText("terrain_impact_blink_speed"),
                ["animationSteadyExpression"] = HudValue.FromText("terrain_impact_steady"),
            },
        };
        var migratedCross = new HudUnit
        {
            Id = "cross.migrated", Source = "selftest.anim", Primitive = HudUnitPrimitive.Text, Text = "X",
            Animation = new HudAnimationSpec
            {
                Loop = "loop",
                Freeze = "terrain_impact_steady",
                SpeedExpression = "(terrain_impact_blink_speed) / 3.2",
                Tracks = new List<HudAnimationTrack>
                {
                    new() { Channel = "opacity", Keys =
                    {
                        new() { Time = 0, Value = 1, Easing = "hold" },
                        new() { Time = 0.3125, Value = 0, Easing = "hold" },
                        new() { Time = 0.625, Value = 1, Easing = "hold" },
                    } },
                },
            },
        };
        bool crossEquivalent = true;
        foreach (var tt in new[] { 0.0, 0.05, 0.1, 0.15, 0.2, 0.25, 0.3, 0.4, 0.55, 0.62 })
        {
            var l = HudAnimate.EvaluateUnit(legacyCross, AnimCtx(tt, crossVars), out var lh);
            var m = HudAnimate.EvaluateUnit(migratedCross, AnimCtx(tt, crossVars), out var mh);
            if (lh != mh || Math.Abs(l.Opacity - m.Opacity) > 1e-6) crossEquivalent = false;
        }
        crossVars["terrain_impact_steady"] = HudValue.FromBool(true);
        var steadyLegacy = HudAnimate.EvaluateUnit(legacyCross, AnimCtx(0.35, crossVars), out _);
        var steadyMigrated = HudAnimate.EvaluateUnit(migratedCross, AnimCtx(0.35, crossVars), out _);
        crossVars["terrain_impact_steady"] = HudValue.FromBool(false);
        // At 0.2s with 7.6 Hz blink, phase 1.52 → dark phase (0.35s lands in a bright phase at this speed).
        var blinkLegacy = HudAnimate.EvaluateUnit(legacyCross, AnimCtx(0.20, crossVars), out _);
        Check("animation migration v1: Cross legacy warning-flash+speed/steady == converted inline clip (blink + steady)",
            crossEquivalent && NearAnim(steadyLegacy.Opacity, 1) && NearAnim(steadyMigrated.Opacity, 1)
            && NearAnim(blinkLegacy.Opacity, 0));

        var lowRadarUnits = new List<HudUnit>();
        new EngineTapeFeature
        {
            ShowSpeed = false,
            AltitudeM = 8,
            AltitudeIsRadar = true,
            DangerColor = new HudColor(255, 0, 0),
        }.Collect(new HudFeatureContext
        {
            Snapshot = new TelemetrySnapshot { Valid = true, AltM = 1200 },
            Config = new HudConfig(),
        }, lowRadarUnits);
        Check("engine: low radar altitude uses danger color",
            lowRadarUnits.Count == 1
            && lowRadarUnits[0].Color is { R: 255, G: 0, B: 0 });
        var radarPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(lowRadarUnits, new HudPresentationContext
        {
            WidthPx = 1280,
            HeightPx = 720,
            PxPerDeg = 16,
            Color = new HudColor(80, 255, 120),
        }, radarPrims);
        Check("engine: radar altitude tape adds RA label",
            radarPrims.Any(p => p.Text == "RA"));

        var visLayout = WtHud.Customization.HudDefaults.CreateLayout();
        visLayout.Modules["edgeReturn"].Visibility = new WtHud.Customization.HudVisibilitySpec
        {
            Expression = "false", Default = true,
        };
        var visSet = new WtHud.Customization.HudCustomizationSet
        {
            Layout = visLayout,
            Text = WtHud.Customization.HudDefaults.CreateText(),
            Theme = WtHud.Customization.HudDefaults.CreateTheme(),
            BaseDirectory = "",
            EffectiveLayout = visLayout,
        };
        var visPrims = new List<HudPrim>
        {
            new() { ModuleId = "edgeReturn", Kind = HudPrimKind.Text, Text = "RETURN" },
            new() { ModuleId = "navFriendly", Kind = HudPrimKind.Text, Text = "AF" },
        };
        var visiblePrims = WtHud.Customization.HudCustomizationRenderer.FilterVisible(
            visPrims, visSet, new WtHud.Customization.HudEvalContext { Snapshot = new TelemetrySnapshot { Valid = true } });
        Check("engine: FilterVisible hides modules disabled by layout visibility",
            visiblePrims.Count == 1 && visiblePrims[0].ModuleId == "navFriendly");

        var legacyFormationUnits = new List<HudUnit>();
        new LegacyFormationFeature
        {
            Contacts = new[]
            {
                new FriendlyContact(12, 420, "Fighter"),
                new FriendlyContact(-38, 1800, "Fighter"),
                new FriendlyContact(150, 5200, "Bomber"),
            },
        }.Collect(new HudFeatureContext
        {
            Snapshot = new TelemetrySnapshot { Valid = true },
            Config = new HudConfig(),
            WidthPx = 1280,
            HeightPx = 720,
            PxPerDeg = 16,
        }, legacyFormationUnits);
        Check("engine: legacy formation markers emit arrows and ranges",
            legacyFormationUnits.Count == 6
            && legacyFormationUnits.Count(u => u.Primitive == HudUnitPrimitive.Polyline) == 3
            && legacyFormationUnits.Any(u => u.Text == "420")
            && legacyFormationUnits.Any(u => u.Text == "1.8km")
            && legacyFormationUnits.Any(u => u.Text == "5.2km"));

        var leadGuideUnits = new List<HudUnit>();
        new LegacyFormationGuidanceFeature
        {
            LeadStatusMain = "FORMATION",
            LeadStatusSub = "SET MACH 0.70",
            LeadSpeedBar = (1044, 1099, 55),
            TurnAssist = new TurnAssistCue(0, 35, 54, 12, 0.7, TurnAssistAction.BankMore, false),
        }.Collect(new HudFeatureContext
        {
            Snapshot = new TelemetrySnapshot { Valid = true },
            Config = new HudConfig(),
            PxPerDeg = 16,
        }, leadGuideUnits);
        Check("engine: lead guidance emits status, speed bars and turn assist",
            leadGuideUnits.Any(u => u.Text == "FORMATION")
            && leadGuideUnits.Any(u => u.Text == "SET MACH 0.70")
            && leadGuideUnits.Any(u => u.Text == "BANK MORE")
            && leadGuideUnits.Any(u => u.Text != null && u.Text.StartsWith("\u2192 ", StringComparison.Ordinal))
            && leadGuideUnits.Count(u => u.Primitive == HudUnitPrimitive.Line) >= 12);

        var guideUnits = new List<HudUnit>();
        new LegacyFormationGuidanceFeature
        {
            Guide = new FormationLead(12, 820, 400, FormationAction.Decelerate, -90, CurrentKmh: 640),
            AoaDeg = 5.2,
        }.Collect(new HudFeatureContext
        {
            Snapshot = new TelemetrySnapshot { Valid = true },
            Config = new HudConfig(),
            PxPerDeg = 16,
        }, guideUnits);
        Check("engine: wingman guidance emits turn/range/action",
            guideUnits.Any(u => u.Text != null && u.Text.StartsWith("TURN R 12", StringComparison.Ordinal))
            && guideUnits.Any(u => u.Text != null && u.Text.StartsWith("\u2192 "))
            && guideUnits.Any(u => u.Text == "SLOW DOWN")
            && guideUnits.Any(u => u.Primitive == HudUnitPrimitive.Circle));

        var legacyTapeUnits = new List<HudUnit>();
        new EngineLegacyTapeFeature
        {
            IasKmh = 912, Mach = 0.87, AltitudeM = 3520, VyMs = 12.4, AccelMs2 = 0,
        }.Collect(new HudFeatureContext
        {
            Snapshot = new TelemetrySnapshot { Valid = true },
            Config = new HudConfig(),
            PxPerDeg = 16,
        }, legacyTapeUnits);
        Check("engine: legacy tape mirrors speed/alt readouts and ticks",
            legacyTapeUnits.Any(u => u.Id == "engine.speed.value.text" && u.Text == "912")
            && legacyTapeUnits.Any(u => u.Id == "engine.alt.value.text" && u.Text == "3520")
            && legacyTapeUnits.Any(u => u.Id == "engine.speed.label.800")
            && legacyTapeUnits.Any(u => u.Id == "engine.speed.acc" && u.Text == "ACC +0.0")
            && legacyTapeUnits.Any(u => u.Id == "engine.alt.vs" && u.Text == "V/S +12.4")
            && legacyTapeUnits.Any(u => u.Id == "engine.speed.unit" && u.Text == "KM/H"));

        var trendTapeUnits = new List<HudUnit>();
        new EngineTapeFeature
        {
            SpeedTrendMs2 = 4,
            VerticalSpeedMs = 12,
        }.Collect(new HudFeatureContext
        {
            Snapshot = new TelemetrySnapshot { Valid = true, IasKmh = 450, AltM = 1200 },
            Config = new HudConfig(),
        }, trendTapeUnits);
        Check("engine: tapes carry trend values",
            Math.Abs(trendTapeUnits[0].Data["trendValue"].AsNumber() - 4) < 0.01
            && Math.Abs(trendTapeUnits[1].Data["trendValue"].AsNumber() - 12) < 0.01);
        var trendPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(trendTapeUnits, new HudPresentationContext
        {
            WidthPx = 1280,
            HeightPx = 720,
            PxPerDeg = 16,
        }, trendPrims);
        Check("engine: tape trend renders prims",
            trendPrims.Count(p => p.Kind == HudPrimKind.Line) >= 2);

        var imperialTapeUnits = new List<HudUnit>();
        new EngineTapeFeature
        {
            DisplaySpeedUnit = SpeedUnit.Knots,
            DisplayLengthUnit = LengthUnit.Imperial,
        }.Collect(new HudFeatureContext
        {
            Snapshot = new TelemetrySnapshot { Valid = true, IasKmh = 450, AltM = 1200 },
            Config = new HudConfig(),
        }, imperialTapeUnits);
        Check("engine: tape units follow knots/feet display units",
            Math.Abs(imperialTapeUnits.First(u => u.Id == "engine.speedTape").Data["value"].AsNumber() - 242.98) < 0.2
            && Math.Abs(imperialTapeUnits.First(u => u.Id == "engine.altTape").Data["value"].AsNumber() - 3937.0) < 2.0);

        var radarTapeUnits = new List<HudUnit>();
        new EngineTapeFeature { ShowSpeed = false, AltitudeM = 80, AltitudeIsRadar = true }
            .Collect(new HudFeatureContext
            {
                Snapshot = new TelemetrySnapshot { Valid = true, AltM = 1200 },
                Config = new HudConfig(),
            }, radarTapeUnits);
        Check("engine: altitude tape uses radar altitude",
            radarTapeUnits.Count == 1
            && Math.Abs(radarTapeUnits[0].Data["value"].AsNumber() - 80) < 0.01
            && radarTapeUnits[0].Data["altIsRadar"].AsBool());

        var tasTapeUnits = new List<HudUnit>();
        new EngineTapeFeature { UseTas = true, ShowAltitude = false }.Collect(new HudFeatureContext
        {
            Snapshot = new TelemetrySnapshot { Valid = true, IasKmh = 450, TasKmh = 500 },
            Config = new HudConfig(),
        }, tasTapeUnits);
        Check("engine: formation-only tape uses TAS",
            tasTapeUnits.Count == 1 && Math.Abs(tasTapeUnits[0].Data["value"].AsNumber() - 500) < 0.01);

        var builtinTapeUnits = new List<HudUnit>();
        new EngineTapeFeature().Collect(new HudFeatureContext
        {
            Snapshot = new TelemetrySnapshot { Valid = true, IasKmh = 450, AltM = 1200 },
            Config = new HudConfig(),
        }, builtinTapeUnits);
        Check("engine: built-in speed/altitude tapes become units",
            builtinTapeUnits.Count == 2
            && builtinTapeUnits.All(u => u.Primitive == HudUnitPrimitive.Tape)
            && builtinTapeUnits.Any(u => u.Id == "engine.speedTape")
            && builtinTapeUnits.Any(u => u.Id == "engine.altTape")
            && builtinTapeUnits[0].Data["showValueBox"].AsBool()
            && builtinTapeUnits[0].Data["valueText"].AsText() == "450");

        var guidedUnits = new List<HudUnit>();
        new FormationUnitFeature
        {
            Contacts = new[] { new FriendlyContact(-8, 820, "wing") },
            GuidanceText = "TURN R",
            ReadoutMain = "FORMATION",
            ReadoutSub = "ADD POWER",
        }.Collect(new HudFeatureContext
        {
            Snapshot = new TelemetrySnapshot { Valid = true },
            Config = new HudConfig(),
        }, guidedUnits);
        Check("engine: formation guidance/readout units",
            guidedUnits.Any(u => u.Id == "formation.readout.main")
            && guidedUnits.Any(u => u.Id == "formation.readout.sub")
            && guidedUnits.Any(u => u.Text == "TURN R"));

        var edgeUnits = new List<HudUnit>();
        new FormationUnitFeature { Contacts = new[] { new FriendlyContact(80, 1200, "wing") } }
            .Collect(new HudFeatureContext
            {
                Snapshot = new TelemetrySnapshot { Valid = true },
                Config = new HudConfig(),
            }, edgeUnits);
        Check("engine: off-tape formation marker pins to heading edge",
            edgeUnits[0].Data["onTape"].AsBool() == false
            && Math.Abs(edgeUnits[0].Placement.OffsetXDeg - 6.0) < 0.01);

        var markerPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(formationUnits, new HudPresentationContext
        {
            WidthPx = 1280,
            HeightPx = 720,
            PxPerDeg = 16,
            Color = new HudColor(120, 200, 255),
        }, markerPrims);
        Check("engine: formation markers render as marker polylines",
            markerPrims.Any(p => p.Kind == HudPrimKind.Polyline)
            && markerPrims.Any(p => p.Kind == HudPrimKind.Text));
        Check("engine: formation golden geometry",
            HudPrimSnapshot.Compute(markerPrims)
            == "50a9becca24f0145b4610b6e617e883cc4fc73b853fa9b6b4b36bf5eb15066b9");

        var boundUnit = new HudUnit
        {
            Id = "expr.placement",
            Source = "selftest.expr",
            Primitive = HudUnitPrimitive.Text,
            Text = "BOUND",
            Data = new Dictionary<string, HudValue>
            {
                ["offsetXExpression"] = HudValue.FromText("ias / 100"),
            },
        };
        var boundPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { boundUnit }, new HudPresentationContext
        {
            WidthPx = 1000,
            HeightPx = 600,
            PxPerDeg = 10,
            Eval = new HudEvalContext
            {
                Snapshot = new TelemetrySnapshot { Valid = true, IasKmh = 500 },
            },
        }, boundPrims);
        Check("engine: unit placement expression moves unit",
            boundPrims.Count == 1 && Math.Abs(boundPrims[0].Points[0].X - 550) < 0.01);

        var hiddenExprUnit = new HudUnit
        {
            Id = "expr.hidden",
            Source = "selftest.expr",
            Primitive = HudUnitPrimitive.Text,
            Text = "HIDDEN",
            Data = new Dictionary<string, HudValue>
            {
                ["visibleExpression"] = HudValue.FromText("ias > 1000"),
            },
        };
        var hiddenExprPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { hiddenExprUnit }, new HudPresentationContext
        {
            WidthPx = 1000,
            HeightPx = 600,
            PxPerDeg = 10,
            Eval = new HudEvalContext
            {
                Snapshot = new TelemetrySnapshot { Valid = true, IasKmh = 500 },
            },
        }, hiddenExprPrims);
        Check("engine: unit visibility expression hides unit", hiddenExprPrims.Count == 0);

        var colorUnit = new HudUnit
        {
            Id = "expr.color",
            Source = "selftest.expr",
            Primitive = HudUnitPrimitive.Text,
            Text = "COLOR",
            Data = new Dictionary<string, HudValue>
            {
                ["colorExpression"] = HudValue.FromText("\"#FF0000\""),
            },
        };
        var colorPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { colorUnit }, new HudPresentationContext
        {
            WidthPx = 1000,
            HeightPx = 600,
            PxPerDeg = 10,
            Eval = new HudEvalContext { Snapshot = new TelemetrySnapshot { Valid = true } },
        }, colorPrims);
        Check("engine: unit color expression overrides color",
            colorPrims.Count == 1 && colorPrims[0].Color.R == 255 && colorPrims[0].Color.G == 0);

        var gaugePrimsDirect = new List<HudPrim>();
        HudDraw.Gauge(gaugePrimsDirect, new HudGaugeSpec
        {
            Value = 7,
            Min = 0,
            Max = 12,
            CenterX = 200,
            CenterY = 200,
            RadiusPx = 40,
        });
        Check("engine: gauge draws arc and value",
            gaugePrimsDirect.Any(p => p.Kind == HudPrimKind.Arc)
            && gaugePrimsDirect.Any(p => p.Kind == HudPrimKind.Text));
        Check("engine: gauge golden geometry",
            HudPrimSnapshot.Compute(gaugePrimsDirect)
            == "65a674af4316919ea7efff4284a17be1309cc4662ef50391d2998a856fc909f7");

        var animatedUnit = new HudUnit
        {
            Id = "anim.blink", Source = "selftest.anim", Primitive = HudUnitPrimitive.Text,
            Text = "BLINK", AnimationId = "blink-slow",
        };
        var animatedPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { animatedUnit }, new HudPresentationContext
        {
            WidthPx = 1000, HeightPx = 600, PxPerDeg = 10, AnimationTimeSeconds = 1.25,
        }, animatedPrims);
        Check("engine: blink animation fades unit prims",
            animatedPrims.Count == 1 && animatedPrims[0].Color.A == 38);
        var slideUnit = new HudUnit
        {
            Id = "anim.slide", Source = "selftest.anim", Primitive = HudUnitPrimitive.Text,
            Text = "SLIDE", AnimationId = "slide-in",
        };
        var slideStart = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { slideUnit }, new HudPresentationContext
        {
            WidthPx = 1000, HeightPx = 600, PxPerDeg = 10, AnimationTimeSeconds = 0.0,
        }, slideStart);
        var slideMid = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { slideUnit }, new HudPresentationContext
        {
            WidthPx = 1000, HeightPx = 600, PxPerDeg = 10, AnimationTimeSeconds = 0.35,
        }, slideMid);
        Check("engine: keyframe animation hides at start and restores at keyframe",
            slideStart.Count == 0 && slideMid.Count == 1);

        var groupUnit = new HudUnit
        {
            Id = "group.test", Source = "selftest.group", Primitive = HudUnitPrimitive.Group,
            Children =
            {
                new HudUnit { Id = "group.child1", Source = "selftest.group", Primitive = HudUnitPrimitive.Text, Text = "A" },
                new HudUnit { Id = "group.child2", Source = "selftest.group", Primitive = HudUnitPrimitive.Text, Text = "B" },
            },
        };
        var groupPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { groupUnit }, new HudPresentationContext
        {
            WidthPx = 1000,
            HeightPx = 600,
            PxPerDeg = 10,
        }, groupPrims);
        Check("engine: group presents children once", groupPrims.Count == 2);
        groupUnit.AnimationId = "pulse-soft";
        var groupAnimatedPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { groupUnit }, new HudPresentationContext
        {
            WidthPx = 1000, HeightPx = 600, PxPerDeg = 10, AnimationTimeSeconds = 0.25,
        }, groupAnimatedPrims);
        Check("engine: animated group presents children once", groupAnimatedPrims.Count == 2);

        var statusUnits = new List<HudUnit>();
        new EngineStatusFeature
        {
            GearDownSteady = true, FlapsDeployed = true, FlapsSteadyText = "50",
            AirbrakeDeployed = true, AirbrakeSteadyText = "BRAKE",
            BingoFuelAlert = true, AoaWarnAlert = true, ForceTransitVisible = true,
            ConfigDebug = true, ConfigDebugLines = new[] { "LINE A", "LINE B" },
            NoticeText = "NOTICE", NoticeUntilTicks = long.MaxValue, NoticeWarn = true,
            NowTicks = 1000,
        }.Collect(new HudFeatureContext
        {
            Snapshot = new TelemetrySnapshot { Valid = true },
            Config = new HudConfig(),
            PxPerDeg = 16,
        }, statusUnits);
        Check("engine: status feature emits boxes, notice and config lines",
            statusUnits.Count >= 16
            && statusUnits.Any(u => u.Text == "GEAR DOWN")
            && statusUnits.Any(u => u.Text == "NOTICE")
            && statusUnits.Any(u => u.Text == "LINE A")
            && statusUnits.Count(u => u.Primitive == HudUnitPrimitive.Box) >= 7);

        var attitudeUnits = new List<HudUnit>();
        new EngineAttitudeFeature { PitchDeg = 8, BankDeg = 24, AttAlpha = 1 }.Collect(new HudFeatureContext
        {
            Snapshot = new TelemetrySnapshot { Valid = true },
            Config = new HudConfig(),
            PxPerDeg = 16,
        }, attitudeUnits);
        var attitudePrims = new List<HudPrim>();
        new HudPresentationLayer().Present(attitudeUnits, new HudPresentationContext
        {
            WidthPx = 1280, HeightPx = 720, PxPerDeg = 16, LineWidth = 1.0, FontSize = 11.52,
        }, attitudePrims);
        var hiddenAttitude = new List<HudUnit>();
        new EngineAttitudeFeature { AttAlpha = 0 }.Collect(new HudFeatureContext
        {
            Snapshot = new TelemetrySnapshot { Valid = true },
            Config = new HudConfig(),
        }, hiddenAttitude);
        Check("engine: attitude feature emits ladder/horizon and honors alpha",
            attitudeUnits.Count > 20
            && attitudePrims.Any(p => p.Kind == HudPrimKind.Line)
            && attitudePrims.Any(p => p.Kind == HudPrimKind.Text)
            && attitudePrims.Any(p => Math.Abs(p.Width - 1.7) < 0.01)
            && attitudePrims.Any(p => Math.Abs(p.Width - 2.0) < 0.01)
            && hiddenAttitude.Count == 0);

        var bankUnits = new List<HudUnit>();
        new EngineBankScaleFeature { BankDeg = 0, AttAlpha = 1 }.Collect(new HudFeatureContext
        {
            Snapshot = new TelemetrySnapshot { Valid = true },
            Config = new HudConfig(),
        }, bankUnits);
        var bankPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(bankUnits, new HudPresentationContext
        {
            WidthPx = 1280, HeightPx = 720, PxPerDeg = 16, LineWidth = 1.0, FontSize = 8.8,
        }, bankPrims);
        Check("engine: bank scale emits ticks, labels and pointer",
            bankUnits.Count >= 18
            && bankPrims.Any(p => p.Kind == HudPrimKind.Polyline)
            && bankPrims.Count(p => p.Kind == HudPrimKind.Text) >= 6);

        var fpmUnits = new List<HudUnit>();
        new EngineFpmFeature { AoaDeg = 5.2, AosDeg = 1.1, TrimDeg = 0 }.Collect(new HudFeatureContext
        {
            Snapshot = new TelemetrySnapshot { Valid = true },
            Config = new HudConfig(),
        }, fpmUnits);
        var fpmPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(fpmUnits, new HudPresentationContext
        {
            WidthPx = 1280, HeightPx = 720, PxPerDeg = 16, LineWidth = 1.0,
        }, fpmPrims);
        Check("engine: fpm feature emits circle and lines",
            fpmUnits.Count == 4
            && fpmPrims.Count == 4
            && fpmPrims.Any(p => p.Kind == HudPrimKind.Circle)
            && fpmPrims.Count(p => p.Kind == HudPrimKind.Line) == 3);

        var wrapPrims = new List<HudPrim>();
        HudDraw.Tape(wrapPrims, new HudTapeSpec
        {
            Value = 355, Min = 0, Max = 360, Wrap = 360,
            TickStep = 5, HalfTickCount = 3, MajorEvery = 1,
            Orientation = HudTapeOrientation.Horizontal,
            CenterX = 200, CenterY = 100, HalfLengthPx = 100,
        });
        Check("engine: heading tape wraps labels at 360",
            wrapPrims.Any(p => p.Kind == HudPrimKind.Text && p.Text == "0")
            && wrapPrims.Any(p => p.Kind == HudPrimKind.Text && p.Text == "5"));
        var headingUnits = new List<HudUnit>();
        new EngineHeadingFeature { HeadingDeg = 355 }.Collect(new HudFeatureContext
        {
            Snapshot = new TelemetrySnapshot { Valid = true, HeadingDeg = 355 },
            Config = new HudConfig(),
        }, headingUnits);
        var headingPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(headingUnits, new HudPresentationContext
        {
            WidthPx = 1280, HeightPx = 720, PxPerDeg = 16, LineWidth = 1.0, FontSize = 11.52,
        }, headingPrims);
        Check("engine: heading feature emits tape, ticks, mark and value",
            headingUnits.Count >= 6
            && headingUnits.Any(u => u.Id == "engine.heading.axis")
            && headingUnits.Any(u => u.Id == "engine.heading.currentMark")
            && headingUnits.Any(u => u.Id == "engine.heading.value" && u.Text == "355")
            && headingPrims.Any(p => p.Text == "355" && Math.Abs(p.FontSize - 11.52) < 0.01)
            && headingPrims.Any(p => p.Text == "00" && Math.Abs(p.FontSize - 8.8) < 0.01));

        var gaugeUnit = new HudUnit
        {
            Id = "gauge.test",
            Source = "selftest.gauge",
            Primitive = HudUnitPrimitive.Gauge,
            Placement = new HudUnitPlacement { WidthDeg = 8, HeightDeg = 8 },
            Data = new Dictionary<string, HudValue>
            {
                ["value"] = HudValue.FromNumber(5),
                ["min"] = HudValue.FromNumber(0),
                ["max"] = HudValue.FromNumber(10),
            },
        };
        var gaugePrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { gaugeUnit }, new HudPresentationContext
        {
            WidthPx = 1000,
            HeightPx = 600,
            PxPerDeg = 10,
        }, gaugePrims);
        Check("engine: presentation renders gauge units",
            gaugePrims.Any(p => p.Kind == HudPrimKind.Arc));

        var exprUnit = new HudUnit
        {
            Id = "expr.test",
            Source = "selftest.expr",
            Primitive = HudUnitPrimitive.Text,
            Data = new Dictionary<string, HudValue>
            {
                ["textExpression"] = HudValue.FromText("ias"),
            },
        };
        var exprPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { exprUnit }, new HudPresentationContext
        {
            WidthPx = 1280,
            HeightPx = 720,
            PxPerDeg = 10,
            Eval = new HudEvalContext
            {
                Snapshot = new TelemetrySnapshot { Valid = true, IasKmh = 500 },
            },
        }, exprPrims);
        Check("engine: unit text expression resolves live data",
            exprPrims.Count == 1 && exprPrims[0].Text == "500");

        var aimUnit = new HudUnit
        {
            Id = "aim.test",
            Source = "selftest.aim",
            Primitive = HudUnitPrimitive.Text,
            Text = "AIM",
            Placement = new HudUnitPlacement
            {
                Anchor = HudAnchor.Center,
                AimOffsetXDeg = 4,
            },
        };
        var normalAim = new List<HudPrim>();
        var aimContext = new HudPresentationContext
        {
            WidthPx = 1280,
            HeightPx = 720,
            PxPerDeg = 10,
            AimMode = true,
        };
        new HudPresentationLayer().Present(new[] { aimUnit }, aimContext, normalAim);
        Check("engine: aim offset moves unit",
            normalAim.Count == 1
            && Math.Abs(normalAim[0].Points[0].X - (640 + 40)) < 0.01);
        Check("engine: aim golden geometry",
            HudPrimSnapshot.Compute(normalAim)
            == "30359f2a2f6dc7791a6031e3d7d391ab8cf903c64ff4edbaca2ddf4bdbea5907");

        var hiddenAimUnit = new HudUnit
        {
            Id = "aim.hidden",
            Source = "selftest.aim",
            Primitive = HudUnitPrimitive.Text,
            Text = "HIDDEN",
            Placement = new HudUnitPlacement { VisibleInAim = false },
        };
        var hiddenAim = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { hiddenAimUnit }, aimContext, hiddenAim);
        Check("engine: aim visibility hides unit", hiddenAim.Count == 0);

        var navUnits = new List<HudUnit>();
        new EngineNavigationFeature
        {
            FriendlyText = "AF 12 km",
            EdgeWarning = true,
            EdgeArrow = "↑",
            ForceTransitVisible = true,
            NowTicks = 1000,
        }.Collect(new HudFeatureContext
        {
            Snapshot = new TelemetrySnapshot { Valid = true },
            Config = new HudConfig(),
        }, navUnits);
        Check("engine: navigation feature emits friendly/edge units",
            navUnits.Any(u => u.Text == "AF 12 km")
            && navUnits.Any(u => u.Primitive == HudUnitPrimitive.Box)
            && navUnits.Any(u => u.Text != null && u.Text.Contains("↑", StringComparison.Ordinal)));

        // Unified calibration variables consumed by both engine features and custom units (FFR/target).
        var fvarsSnap = new TelemetrySnapshot
        {
            Valid = true, InFlight = true, IasKmh = 370.4, TasKmh = 740.8, AltM = 1000, RadioAltM = 100,
            AoaDeg = 5.2, AosDeg = 1.1,
        };
        var fvarsAtt = new AttitudeSolution { PitchDeg = 8, BankDeg = 20, Source = AttitudeSource.Estimated, Confidence = 1 };
        var fvarsOpt = new HudOptions
        {
            SpeedUnit = SpeedUnit.Knots, LengthUnit = LengthUnit.Imperial, FpmTrimDeg = 1.5, FpmAosSign = -1,
        };
        var fvarsCal = new HudCalibration { RollCoupling = 0.5 };
        var fvarsCfg = new HudConfig { PitchSign = -1, FpmAosSign = -1, LadderOffsetYDeg = 2, TapeRadarAltitude = true };
        var fvars = HudProjectRenderer.WithFlightVariables(new HudEvalContext { Snapshot = fvarsSnap },
            fvarsSnap, fvarsAtt, fvarsOpt, fvarsCal, fvarsCfg).Variables;
        double FV(string k) => fvars.TryGetValue(k, out var v) ? v.AsNumber() : double.NaN;
        Check("calibration: shared flight vars roll coupling / FPM trim / units / radar alt / ladder offset",
            Math.Abs(FV("roll_coupling") - 0.5) < 1e-9
            && Math.Abs(FV("bank_coupled") - 10.0) < 1e-9
            && Math.Abs(FV("fpm_trim") - 1.5) < 1e-9 && Math.Abs(FV("fpm_aos_sign") + 1.0) < 1e-9
            && Math.Abs(FV("ladder_offset_ydg") - 2.0) < 1e-9
            && Math.Abs(FV("speed_value") - 200.0) < 1e-6
            && Math.Abs(FV("alt_value") - 1000.0 * 3.280839895) < 1e-6
            && Math.Abs(FV("alt_tape_value") - 100.0 * 3.280839895) < 1e-6
            && Math.Abs(FV("radio_alt_value") - 100.0 * 3.280839895) < 1e-6);
        var signFusion = new WtHud.Telemetry.AttitudeFusion { ForcedPitchSign = -1 };
        var fusedNeg = signFusion.Update(new TelemetrySnapshot
        {
            Valid = true, InFlight = true, PitchDeg = 12, BankDeg = 5, ElapsedSeconds = 1,
        });
        Check("calibration: pitch sign inversion feeds the shared fused attitude (all layouts)",
            fusedNeg.PitchDeg < -11.0 && Math.Abs(fusedNeg.BankDeg - 5) < 1e-6);
        var formOpt = new HudOptions
        {
            FormationAssist = true, FormationOnly = true, TargetHeadingDeg = 287,
            SpeedUnit = SpeedUnit.Kmh, LengthUnit = LengthUnit.Metric, ZoomBlend = 1.0,
            Guide = new WtHud.Hud.FormationLead(12, 820, 400, WtHud.Hud.FormationAction.Decelerate, -90,
                CurrentKmh: 640),
            TurnAssist = new WtHud.Hud.TurnAssistCue(1, 24, 54, 7.2, 3.0, WtHud.Hud.TurnAssistAction.Hold, false),
            LeadStatusMain = "LEAD 275",
        };
        formOpt.LeadWingRows.AddRange(new[] { ("W1", "820m", false), ("W2", "1.2km", true) });
        var fvarsForm = HudProjectRenderer.WithFlightVariables(new HudEvalContext { Snapshot = fvarsSnap },
            fvarsSnap, fvarsAtt, formOpt, new HudCalibration(), new HudConfig()).Variables;
        bool FB(string k) => fvarsForm.TryGetValue(k, out var v) && v.AsBool();
        string FS(string k) => fvarsForm.TryGetValue(k, out var v) && v.Kind == HudValueKind.Text ? v.AsText() : "";
        double FV2(string k) => fvarsForm.TryGetValue(k, out var v) ? v.AsNumber() : double.NaN;
        Check("formation/aim: shared state exposes target cues, lead/wing rows and aim blend",
            FB("formation_active") && FB("formation_only") && FB("formation_has_guide")
            && FB("formation_target_heading_ok") && Math.Abs(FV2("formation_target_heading") - 287) < 1e-9
            && FB("formation_target_bank_ok") && Math.Abs(FV2("formation_target_bank_deg") - 54) < 1e-9
            && FB("formation_target_speed_ok") && Math.Abs(FV2("formation_speed_target") - 550) < 1e-9
            && FS("formation_lead_status") == "LEAD 275" && FS("formation_wing_status").Contains("W1 820m")
            && Math.Abs(FV2("aim_blend") - 1.0) < 1e-9 && FB("aim_active")
            && Math.Abs(FV2("layout_offset_ydg") - fvarsCal.LayoutOffsetYDeg) < 1e-9);
        var afOpt = new HudOptions
        {
            LengthUnit = LengthUnit.Metric,
            AirfieldFriendlyDistM = 4200, AirfieldFriendlyRelDeg = 0,
            AirfieldEnemyDistM = 850, AirfieldEnemyRelDeg = 90,
            EnemyAirfieldAlert = true, EdgeWarning = true, EdgeRelativeDeg = 90,
        };
        var afVars = HudProjectRenderer.WithFlightVariables(new HudEvalContext { Snapshot = fvarsSnap },
            fvarsSnap, fvarsAtt, afOpt, new HudCalibration(), new HudConfig()).Variables;
        string AFT(string k) => afVars.TryGetValue(k, out var v) ? v.AsText() : "";
        double AFN(string k) => afVars.TryGetValue(k, out var v) ? v.AsNumber() : double.NaN;
        bool AFB(string k) => afVars.TryGetValue(k, out var v) && v.AsBool();
        afOpt.AirfieldFriendlyRelDeg = null;
        var afNoHeading = HudProjectRenderer.WithFlightVariables(new HudEvalContext { Snapshot = fvarsSnap },
            fvarsSnap, fvarsAtt, afOpt, new HudCalibration(), new HudConfig()).Variables;
        Check("airfield: direction (up=forward), integer distance label and no-heading hide",
            AFB("airfield_friendly_ok") && AFB("airfield_enemy_ok")
            && Math.Abs(AFN("airfield_friendly_dir") - 90) < 1e-9
            && Math.Abs(AFN("airfield_enemy_dir") - 0) < 1e-9
            && AFT("airfield_friendly_dist_text") == "4km"
            && AFT("airfield_enemy_dist_text") == "850m"
            && AFB("airfield_enemy_alert") && AFB("edge_ok") && Math.Abs(AFN("edge_dir") - 0) < 1e-9
            && afNoHeading.TryGetValue("airfield_friendly_ok", out var nhOk) && !nhOk.AsBool());

        var alertUnits = new List<HudUnit>();
        new EngineAlertFeature
        {
            Overspeed = true,
            StallLevel = 2,
            ForceTransitVisible = true,
            NowTicks = 1000,
        }.Collect(new HudFeatureContext
        {
            Snapshot = new TelemetrySnapshot { Valid = true },
            Config = new HudConfig(),
            PxPerDeg = 16,
        }, alertUnits);
        Check("engine: alert feature emits speed warning boxes",
            alertUnits.Count == 8
            && alertUnits.Count(u => u.Primitive == HudUnitPrimitive.Box) == 4
            && alertUnits.Count(u => u.Primitive == HudUnitPrimitive.Text) == 4);

        var dataBlockUnits = new List<HudUnit>();
        new EngineDataBlockFeature().Collect(new HudFeatureContext
        {
            Snapshot = new TelemetrySnapshot { Valid = true, NyG = 4.2, AoaDeg = 7.5, FuelKg = 1200, AltM = 3500 },
            Config = new HudConfig(),
        }, dataBlockUnits);
        Check("engine: data block becomes readout units",
            dataBlockUnits.Count == 8
            && dataBlockUnits.Any(u => u.Id == "engine.dataBlock.g.label")
            && dataBlockUnits.Any(u => u.Id == "engine.dataBlock.g.value")
            && dataBlockUnits[0].Placement.Anchor == HudAnchor.Center);

        var staticUnits = new List<HudUnit>();
        new StaticHudUnitFeature { Units = formationUnits }.Collect(new HudFeatureContext
        {
            Snapshot = new TelemetrySnapshot { Valid = true },
            Config = new HudConfig(),
        }, staticUnits);
        Check("engine: static user feature emits document units",
            staticUnits.Count == formationUnits.Count);

        var invalidDocument = HudUnitDocument.FromUnits(new[]
        {
            new HudUnit { Id = "dup", Source = "selftest.invalid", Primitive = HudUnitPrimitive.Text },
            new HudUnit
            {
                Id = "dup",
                Source = "selftest.invalid",
                Primitive = HudUnitPrimitive.Text,
                Data = { ["textExpression"] = HudValue.FromText("ias +") },
            },
        });
        Check("engine: invalid unit document reports errors", invalidDocument.Validate().Count >= 2);

        var legacyOpenDir = Path.Combine(Path.GetTempPath(), "wthud-editor-legacy-open-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(legacyOpenDir);
        try
        {
            File.WriteAllText(Path.Combine(legacyOpenDir, "hud-layout.json"),
                System.Text.Json.JsonSerializer.Serialize(HudDefaults.CreateLayout(), HudCustomizationLoader.JsonOptions));
            File.WriteAllText(Path.Combine(legacyOpenDir, "hud-theme.json"),
                System.Text.Json.JsonSerializer.Serialize(HudDefaults.CreateTheme(), HudCustomizationLoader.JsonOptions));
            File.WriteAllText(Path.Combine(legacyOpenDir, "hud-text.json"),
                System.Text.Json.JsonSerializer.Serialize(HudDefaults.CreateText(), HudCustomizationLoader.JsonOptions));
            var openedSet = HudProjectBridge.LoadEditorSet(legacyOpenDir);
            var openKeptLegacy = File.Exists(Path.Combine(legacyOpenDir, "hud-layout.json"))
                && !File.Exists(Path.Combine(legacyOpenDir, "hud-layout.hudlayout"));
            HudProjectStore.Save(HudProjectBridge.ProjectFromSet(openedSet), legacyOpenDir);
            var saveMigrated = File.Exists(Path.Combine(legacyOpenDir, "hud-layout.hudlayout"))
                && !File.Exists(Path.Combine(legacyOpenDir, "hud-layout.json"))
                && File.Exists(Path.Combine(legacyOpenDir, "legacy-v1", "hud-layout.json"));
            Check("engine project: editor open keeps legacy files; save migrates with backup",
                openKeptLegacy && saveMigrated);
        }
        finally
        {
            Directory.Delete(legacyOpenDir, true);
        }

        var pageDocument = WtHud.UI.Mfd.MfdPageDocumentAdapter.Export(WtHud.UI.Mfd.MfdPages.Build());
        Check("engine: mfd page document exports cleanly",
            pageDocument.Pages.Count >= 20
            && pageDocument.Validate().Count == 0
            && pageDocument.Pages.Any(p => p.Id == "engine")
            && pageDocument.Pages.Any(p => !string.IsNullOrEmpty(p.ParentTitleKey))
            && pageDocument.Pages.Any(p => !string.IsNullOrEmpty(p.BuilderKey)));
        var overlayDir = Path.Combine(Path.GetTempPath(), "wthud-mfd-overlay-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(overlayDir);
        try
        {
            var overlayDocument = WtHud.UI.Mfd.MfdDocumentService.OfficialDocument();
            var firstPage = overlayDocument.FindPage("mfdp.display.switches")!;
            var originalItemCount = firstPage.Items.Count;
            firstPage.Items[0].LabelText = "OVERLAY";
            firstPage.Items.RemoveAt(firstPage.Items.Count - 1);
            overlayDocument.Save(Path.Combine(overlayDir, "mfd-pages.json"));
            var effective = WtHud.UI.Mfd.MfdPageRenderer.BuildEffective(overlayDir);
            var effSwitches = effective.First(p => p.Key == "page.display").Items
                .First(i => i.LabelKey == "menu.mfdp.display.switches").SubPage!.Invoke();
            Check("engine: mfd page overlay applies labels and order",
                effective.Count == WtHud.UI.Mfd.MfdOfficialLayout.TopLevelCount
                && effSwitches.Items[0].Label == "OVERLAY"
                && effSwitches.Items.Count == originalItemCount - 1);
        }
        finally
        {
            Directory.Delete(overlayDir, true);
        }
        Check("engine: mfd page overlay falls back without file",
            WtHud.UI.Mfd.MfdPageRenderer.BuildEffective(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).Count
            == WtHud.UI.Mfd.MfdOfficialLayout.TopLevelCount);

        var editDoc = WtHud.UI.Mfd.MfdPageDocumentAdapter.Export(WtHud.UI.Mfd.MfdPages.Build());
        var editPage = editDoc.Pages[0];
        var firstId = editPage.Items[0].Id;
        var secondId = editPage.Items[1].Id;
        var pageMoved = editDoc.MoveItem(editPage.Id, secondId, -1);
        var pageDuplicated = editDoc.DuplicateItem(editPage.Id, firstId);
        var pageRemoved = editDoc.RemoveItem(editPage.Id, secondId);
        Check("engine: mfd page document edits preserve validation",
            pageMoved && pageDuplicated is not null && pageRemoved
            && editPage.Items[0].Id.StartsWith(firstId, StringComparison.Ordinal)
            && editDoc.Validate().Count == 0);

        var duplicateDir = Path.Combine(Path.GetTempPath(), "wthud-mfd-dup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(duplicateDir);
        try
        {
            var duplicateDocument = WtHud.UI.Mfd.MfdDocumentService.OfficialDocument();
            var duplicatePage = duplicateDocument.FindPage("mfdp.display.switches")!;
            var sourceId = duplicatePage.Items[0].Id;
            var copy = duplicateDocument.DuplicateItem(duplicatePage.Id, sourceId);
            copy!.LabelText = "COPY-ROW";
            duplicateDocument.Save(Path.Combine(duplicateDir, "mfd-pages.json"));
            var duplicateEffective = WtHud.UI.Mfd.MfdPageRenderer.BuildEffective(duplicateDir);
            var dupSub = duplicateEffective.First(p => p.Key == "page.display").Items
                .First(i => i.LabelKey == "menu.mfdp.display.switches").SubPage!.Invoke();
            Check("engine: mfd duplicate row resolves binding key",
                dupSub.Items.Any(i => i.Label == "COPY-ROW")
                && dupSub.Items.Count == duplicatePage.Items.Count);
        }
        finally
        {
            Directory.Delete(duplicateDir, true);
        }

        var catalogDir = Path.Combine(Path.GetTempPath(), "wthud-mfd-catalog-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(catalogDir);
        try
        {
            var catalogDocument = WtHud.UI.Mfd.MfdDocumentService.OfficialDocument();
            var targetPage = catalogDocument.FindPage("mfdp.display.switches")!;
            var sourceRow = catalogDocument.Pages
                .SelectMany(p => p.Items)
                .First(i => (i.BindingKey is not null || i.ActionId is not null)
                            && i.LabelKey == "row.fov");
            var added = catalogDocument.AddItemFrom(targetPage.Id, sourceRow.Id);
            added!.LabelText = "ADDED-ROW";
            catalogDocument.Save(Path.Combine(catalogDir, "mfd-pages.json"));
            var catalogEffective = WtHud.UI.Mfd.MfdPageRenderer.BuildEffective(catalogDir);
            var addedSub = catalogEffective.First(p => p.Key == "page.display").Items
                .First(i => i.LabelKey == "menu.mfdp.display.switches").SubPage!.Invoke();
            Check("engine: mfd added row reuses binding from another page",
                added is not null
                && catalogDocument.Validate().Count == 0
                && addedSub.Items.Any(i => i.Label == "ADDED-ROW"));
        }
        finally
        {
            Directory.Delete(catalogDir, true);
        }

        var customPageDir = Path.Combine(Path.GetTempPath(), "wthud-mfd-custompage-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(customPageDir);
        try
        {
            var customDocument = WtHud.UI.Mfd.MfdPageDocumentAdapter.Export(WtHud.UI.Mfd.MfdPages.Build());
            var newPage = customDocument.AddPage("CUSTOM PAGE");
            var source = customDocument.Pages[0].Items.First(i => i.BindingKey is not null);
            var newRow = customDocument.AddItemFrom(newPage.Id, source.Id);
            newRow!.LabelText = "CUSTOM ROW";
            customDocument.Save(Path.Combine(customPageDir, "mfd-pages.json"));
            var customEffective = WtHud.UI.Mfd.MfdPageRenderer.BuildEffective(customPageDir);
            var rendered = customEffective.FirstOrDefault(p => p.Key == newPage.Id);
            Check("engine: mfd custom page renders from document",
                rendered is not null
                && rendered.TitleText == "CUSTOM PAGE"
                && rendered.Items.Any(i => i.Label == "CUSTOM ROW")
                && customDocument.Validate().Count == 0);
            var removedPage = customDocument.RemovePage(newPage.Id);
            Check("engine: mfd custom page can be removed", removedPage && customDocument.FindPage(newPage.Id) is null);
        }
        finally
        {
            Directory.Delete(customPageDir, true);
        }

        var bindingCatalog = WtHud.UI.Mfd.MfdBindingCatalogAdapter.Export(WtHud.UI.Mfd.MfdPages.Build());
        var catalogRoundTrip = HudBindingCatalog.FromJson(bindingCatalog.ToJson());
        Check("engine: mfd binding catalog exports and validates",
            bindingCatalog.Entries.Count > 100
            && bindingCatalog.Validate().Count == 0
            && catalogRoundTrip is not null
            && catalogRoundTrip.Entries.Count == bindingCatalog.Entries.Count
            && bindingCatalog.Entries.Any(e => e.Kind == "Toggle" && e.BindingKey is not null));

        Check("engine: mfd page validates against binding catalog",
            pageDocument.Validate(bindingCatalog.KnownKeys).Count == 0);
        var invalidPage = new HudPageDocument
        {
            Pages =
            {
                new HudPageRecord
                {
                    Id = "bad.page",
                    TitleKey = "page.bad",
                    MenuKey = "page.bad",
                    MenuHintKey = "page.bad",
                    Items =
                    {
                        new HudPageItemRecord { Id = "i1", LabelKey = "row.bad1", Kind = "Toggle" },
                        new HudPageItemRecord { Id = "i2", LabelKey = "row.bad2", Kind = "Number", Step = 0 },
                        new HudPageItemRecord { Id = "i3", LabelKey = "row.bad3", Kind = "Enum" },
                        new HudPageItemRecord { Id = "i4", LabelKey = "row.bad4", Kind = "Action" },
                        new HudPageItemRecord { Id = "i5", LabelKey = "row.bad5", Kind = "UnknownKind" },
                    },
                },
            },
        };
        var invalidPageErrors = invalidPage.Validate();
        Check("engine: mfd page validates kind parameters",
            invalidPageErrors.Any(e => e.Contains("Toggle requires bindingKey", StringComparison.Ordinal))
            && invalidPageErrors.Any(e => e.Contains("Number step", StringComparison.Ordinal))
            && invalidPageErrors.Any(e => e.Contains("Enum requires choices", StringComparison.Ordinal))
            && invalidPageErrors.Any(e => e.Contains("Action requires actionId", StringComparison.Ordinal))
            && invalidPageErrors.Any(e => e.Contains("unknown kind", StringComparison.Ordinal)));
        var unknownBindingPage = new HudPageDocument
        {
            Pages =
            {
                new HudPageRecord
                {
                    Id = "p", TitleKey = "t", MenuKey = "m", MenuHintKey = "h",
                    Items =
                    {
                        new HudPageItemRecord
                        {
                            Id = "i", LabelKey = "row.x", Kind = "Toggle", BindingKey = "missing.binding",
                        },
                    },
                },
            },
        };
        Check("engine: mfd page validates binding references",
            unknownBindingPage.Validate(new[] { "known.binding" })
                .Any(e => e.Contains("unknown bindingKey", StringComparison.Ordinal)));

        var catalogDoc = new HudPageDocument();
        var catalogPage = catalogDoc.AddPage("CATALOG TARGET");
        var toggleEntry = bindingCatalog.Entries.First(e => e.Kind == "Toggle" && e.BindingKey is not null);
        var catalogAdded = catalogDoc.AddItemFromCatalog(catalogPage.Id, toggleEntry);
        var invalidEntry = new HudBindingEntry
        {
            Key = "bad.toggle", PageId = "p", LabelKey = "row.bad", Kind = "Toggle", BindingKey = null,
        };
        Check("engine: add row from catalog enforces kind constraints",
            catalogAdded is not null
            && catalogDoc.Validate().Count == 0
            && catalogDoc.AddItemFromCatalog(catalogPage.Id, invalidEntry) is null);

        var stampDir = Path.Combine(Path.GetTempPath(), "wthud-mfd-stamp-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stampDir);
        try
        {
            var stampBefore = WtHud.UI.Mfd.MfdPageRenderer.GetStamp(stampDir);
            var stampDoc = WtHud.UI.Mfd.MfdPageDocumentAdapter.Export(WtHud.UI.Mfd.MfdPages.Build());
            stampDoc.Save(Path.Combine(stampDir, "mfd-pages.json"));
            var stampAfter = WtHud.UI.Mfd.MfdPageRenderer.GetStamp(stampDir);
            Thread.Sleep(20);
            stampDoc.Pages[0].Items[0].LabelText = "CHANGED";
            stampDoc.Save(Path.Combine(stampDir, "mfd-pages.json"));
            var stampChanged = WtHud.UI.Mfd.MfdPageRenderer.GetStamp(stampDir);
            Check("engine: mfd page document stamp detects changes",
                stampBefore.All(c => c == '|') && stampAfter != stampBefore && stampChanged != stampAfter);
        }
        finally
        {
            Directory.Delete(stampDir, true);
        }

        var userDir = Path.Combine(Path.GetTempPath(), "wthud-mfd-userbind-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(userDir);
        try
        {
            var userStore = new HudVariableStore();
            userStore.SetValue("myFlag", HudValue.FromBool(false));
            userStore.SetValue("count", HudValue.FromNumber(0));
            userStore.Save(userDir);
            var userDoc = new HudPageDocument();
            var userPage = userDoc.AddPage("USER PAGE");
            userPage.Items.Add(new HudPageItemRecord
            {
                Id = "user.toggle", LabelKey = "row.userToggle", LabelText = "User Toggle",
                Kind = "Toggle", BindingKey = "user.flag",
            });
            userPage.Items.Add(new HudPageItemRecord
            {
                Id = "user.action", LabelKey = "row.userAction", LabelText = "Add One",
                Kind = "Action", ActionId = "user.inc",
            });
            userDoc.Bindings.Add(new HudUserBindingRecord
            {
                Key = "user.flag", Variable = "myFlag", Kind = "Toggle",
            });
            userDoc.Actions.Add(new HudUserActionRecord
            {
                Key = "user.inc", Variable = "count", Kind = "Increment", Value = "1",
            });
            userDoc.Save(Path.Combine(userDir, "mfd-pages.json"));
            var userEffective = WtHud.UI.Mfd.MfdPageRenderer.BuildEffective(userDir);
            var renderedUserPage = userEffective.First(p => p.Key == userPage.Id);
            var toggleItem = renderedUserPage.Items[0];
            var actionItem = renderedUserPage.Items[1];
            var before = toggleItem.GetBool!(new HudConfig());
            toggleItem.SetBool!(new HudConfig(), true);
            actionItem.Run!(new HudConfig());
            var afterStore = HudVariableStore.Load(userDir);
            Check("engine: mfd user binding/action writes variables",
                userDoc.Validate().Count == 0
                && !before
                && afterStore.GetValue("myFlag").AsBool()
                && Math.Abs(afterStore.GetValue("count").AsNumber() - 1) < 1e-9);
        }
        finally
        {
            Directory.Delete(userDir, true);
        }

        var exprDir = Path.Combine(Path.GetTempPath(), "wthud-mfd-exprbind-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(exprDir);
        try
        {
            var exprStore = new HudVariableStore();
            exprStore.SetValue("myFlag", HudValue.FromBool(false));
            exprStore.SetValue("count", HudValue.FromNumber(5));
            exprStore.Save(exprDir);
            var exprDoc = new HudPageDocument();
            var target = exprDoc.AddPage("TARGET");
            var exprPage = exprDoc.AddPage("EXPR PAGE");
            exprPage.Items.Add(new HudPageItemRecord
            {
                Id = "expr.inv", LabelKey = "row.inv", LabelText = "Invert", Kind = "Toggle",
                BindingKey = "user.inv",
            });
            exprPage.Items.Add(new HudPageItemRecord
            {
                Id = "expr.read", LabelKey = "row.read", LabelText = "Read", Kind = "ReadOnly",
                BindingKey = "user.read",
            });
            exprPage.Items.Add(new HudPageItemRecord
            {
                Id = "expr.set", LabelKey = "row.set", LabelText = "Set", Kind = "Action",
                ActionId = "user.set",
            });
            exprPage.Items.Add(new HudPageItemRecord
            {
                Id = "expr.open", LabelKey = "row.open", LabelText = "Open", Kind = "Action",
                ActionId = "user.open",
            });
            exprDoc.Bindings.Add(new HudUserBindingRecord
            {
                Key = "user.inv", Variable = "myFlag", Kind = "Toggle", Invert = true,
                Condition = "count >= 3",
            });
            exprDoc.Bindings.Add(new HudUserBindingRecord
            {
                Key = "user.read", Kind = "ReadOnly", Expression = "count * 2",
            });
            exprDoc.Actions.Add(new HudUserActionRecord
            {
                Key = "user.set", Variable = "count", Kind = "Set", ValueExpression = "count + 2",
            });
            exprDoc.Actions.Add(new HudUserActionRecord
            {
                Key = "user.open", Kind = "OpenPage", Value = target.Id,
            });
            exprDoc.Actions.Add(new HudUserActionRecord
            {
                Key = "user.gated", Variable = "count", Kind = "Increment", Value = "100",
                Condition = "count > 100",
            });
            exprDoc.Save(Path.Combine(exprDir, "mfd-pages.json"));
            var exprEffective = WtHud.UI.Mfd.MfdPageRenderer.BuildEffective(exprDir);
            var exprPageEff = exprEffective.First(p => p.Key == exprPage.Id);
            var invItem = exprPageEff.Items[0];
            var readItem = exprPageEff.Items[1];
            var setItem = exprPageEff.Items[2];
            var openItem = exprPageEff.Items[3];
            Check("engine: binding expression supports invert/condition/readonly",
                exprDoc.Validate().Count == 0
                && invItem.GetBool!(new HudConfig())
                && invItem.IsEnabled(new HudConfig())
                && readItem.GetText!(new HudConfig()) == "10");
            setItem.Run!(new HudConfig());
            var afterSet = HudVariableStore.Load(exprDir).GetValue("count").AsNumber();
            var opened = openItem.SubPage?.Invoke();
            Check("engine: action expression and open-page work",
                Math.Abs(afterSet - 7) < 1e-9 && opened is not null && opened.Key == target.Id);
            var badActionDoc = new HudPageDocument();
            badActionDoc.Actions.Add(new HudUserActionRecord
            {
                Key = "cmd.bad", Kind = "Command", Value = "evil.exec",
            });
            Check("engine: command action whitelist rejects unknown command",
                badActionDoc.Validate().Any(e => e.Contains("unsupported command", StringComparison.Ordinal)));
        }
        finally
        {
            Directory.Delete(exprDir, true);
        }

        var pageRegistry = WtHud.UI.Mfd.MfdPageRegistry.Build(WtHud.UI.Mfd.MfdPages.Build());
        var unresolved = pageDocument.Pages
            .SelectMany(page => page.Items)
            .Where(item => item.BindingKey is not null || item.ActionId is not null)
            .Count(item => !pageRegistry.TryGetItem(item.Id, out _));
        Check("engine: mfd page ids resolve through registry",
            unresolved == 0
            && pageRegistry.SubPageCount >= 14
            && pageRegistry.ItemCount >= pageDocument.Pages.Sum(p => p.Items.Count));

        var effectiveFull = WtHud.UI.Mfd.MfdPageRenderer.BuildEffective(
            Path.Combine(Path.GetTempPath(), "wthud-mfd-full-" + Guid.NewGuid().ToString("N")));
        var funcPage = effectiveFull.FirstOrDefault(p => p.Key == "page.functions");
        var docInboxPage = funcPage?.Items.FirstOrDefault(i => i.LabelKey == "menu.mfdp.functions.dlinbox")?.SubPage?.Invoke();
        var cfgPage = funcPage?.Items.FirstOrDefault(i => i.LabelKey == "menu.mfdp.functions.dlcfg")?.SubPage?.Invoke();
        Check("engine: mfd runtime pages come from the full document including dynamic subpages",
            effectiveFull.Count == WtHud.UI.Mfd.MfdOfficialLayout.TopLevelCount
            && cfgPage is not null && cfgPage.Items.Any(i => i.LabelKey == "row.cfgBroadcast")
            && docInboxPage is not null && docInboxPage.Items.Count > 0
            && WtHud.UI.Mfd.MfdDocumentService.OfficialDocument().Pages.Any(p => p.BuilderKey == "datalink.conn.row.cfgMenu.6.sub.row.cfgInbox.1.sub"));
        var partialDir = Path.Combine(Path.GetTempPath(), "wthud-mfd-partial-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(partialDir);
        try
        {
            var partialDoc = WtHud.UI.Mfd.MfdPageDocumentAdapter.Export(WtHud.UI.Mfd.MfdPages.Build());
            partialDoc.Pages.RemoveAll(p => !string.IsNullOrEmpty(p.ParentTitleKey) || !string.IsNullOrEmpty(p.BuilderKey));
            partialDoc.Save(Path.Combine(partialDir, "mfd-pages.json"));
            var partialEffective = WtHud.UI.Mfd.MfdPageRenderer.BuildEffective(partialDir);
            var migratedDoc = HudPageDocument.Load(Path.Combine(partialDir, "mfd-pages.json"));
            var migratedInbox = partialEffective.FirstOrDefault(p => p.Key == "page.functions")?.Items
                .FirstOrDefault(i => i.LabelKey == "menu.mfdp.functions.dlinbox")?.SubPage?.Invoke();
            Check("engine: old partial mfd document migrates to full document with subpages",
                migratedDoc is not null && migratedDoc.Pages.Count >= 20
                && WtHud.UI.Mfd.MfdOfficialLayout.IsNewLayout(migratedDoc)
                && migratedDoc.Pages.Any(p => p.BuilderKey == "datalink.conn.row.cfgMenu.6.sub.row.cfgInbox.1.sub")
                && partialEffective.Count == WtHud.UI.Mfd.MfdOfficialLayout.TopLevelCount
                && migratedInbox is not null);
        }
        finally
        {
            Directory.Delete(partialDir, true);
        }
        var pageRoundTrip = HudPageDocument.FromJson(pageDocument.ToJson());
        Check("engine: mfd page document round-trip",
            pageRoundTrip is { SchemaVersion: 1 }
            && pageRoundTrip.Pages.Count == pageDocument.Pages.Count
            && pageRoundTrip.Pages[0].Items.Count == pageDocument.Pages[0].Items.Count);

        var variableStore = new HudVariableStore();
        variableStore.SetValue("myGain", HudValue.FromNumber(2.5));
        variableStore.SetValue("showExtra", HudValue.FromBool(true));
        var variableRoundTrip = HudVariableStore.FromJson(variableStore.ToJson());
        Check("engine: user variable store round-trip",
            variableRoundTrip is not null
            && Math.Abs(variableRoundTrip.GetValue("myGain").AsNumber() - 2.5) < 1e-9
            && variableRoundTrip.GetValue("showExtra").AsBool()
            && variableStore.Validate().Count == 0);
        // Remarks are personal/local only: data variable notes live in hud-bus-remarks.json and
        // must never leak into hud-variables.json or the portable project extras.
        var dataRemarkDir = Path.Combine(busTemp, "data-remark-local-check");
        Directory.CreateDirectory(dataRemarkDir);
        var localVarStore = new HudVariableStore();
        localVarStore.SetValue("terrain_map", HudValue.FromText("auto"));
        localVarStore.Save(dataRemarkDir);
        var varJsonBefore = File.ReadAllText(Path.Combine(dataRemarkDir, HudVariableStore.FileName));
        var remarkExtrasBefore = HudProjectStore.CollectExtraFiles(dataRemarkDir);
        HudControlBus.SetVariableRemark("terrain_map", "地形图备注（个人）", dataRemarkDir);
        var varJsonAfter = File.ReadAllText(Path.Combine(dataRemarkDir, HudVariableStore.FileName));
        var remarkExtrasAfter = HudProjectStore.CollectExtraFiles(dataRemarkDir);
        Check("data variable remarks: local-only — never in hud-variables.json or package extras",
            varJsonBefore == varJsonAfter && !varJsonAfter.Contains("个人")
            && !remarkExtrasBefore.ContainsKey(HudControlBus.RemarksFileName)
            && !remarkExtrasAfter.ContainsKey(HudControlBus.RemarksFileName)
            && HudControlBus.LoadRemarks(dataRemarkDir, persist: false).TryGetValue("terrain_map", out var localRemarkText)
            && localRemarkText == "地形图备注（个人）"
            && HudControlBus.RemarkFor("terrain_map", dataRemarkDir) == "地形图备注（个人）");
        var variableEval = new HudEvalContext
        {
            Snapshot = new TelemetrySnapshot { Valid = true },
            Variables = variableStore.Merge(WtHud.Customization.HudClockVariables.Create()),
        };
        var variableUnit = new HudUnit
        {
            Id = "expr.variable",
            Source = "selftest.variable",
            Primitive = HudUnitPrimitive.Text,
            Text = "--",
            Data = { ["textExpression"] = HudValue.FromText("myGain * 2") },
        };
        var variablePrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { variableUnit }, new HudPresentationContext
        {
            WidthPx = 1000,
            HeightPx = 600,
            PxPerDeg = 10,
            Eval = variableEval,
        }, variablePrims);
        Check("engine: unit expression reads user variable",
            variablePrims.Count == 1 && variablePrims[0].Text == "5");
        var coloredUnit = new HudUnit
        {
            Id = "color.unit", Source = "selftest.color", Primitive = HudUnitPrimitive.Text,
            Text = "C", Visible = true, Color = new HudColor(255, 0, 0),
            StyleId = "style.test", AnimationId = "anim.test",
        };
        var coloredDoc = HudUnitDocument.FromUnits(new[] { coloredUnit });
        var coloredDocRound = HudUnitDocument.FromJson(coloredDoc.ToJson());
        Check("engine: unit color/style/animation round-trip",
            coloredDocRound is not null
            && coloredDocRound.Units[0].Color == "#FF0000"
            && coloredDocRound.Units[0].StyleId == "style.test"
            && coloredDocRound.Units[0].AnimationId == "anim.test"
            && coloredDocRound.ToUnits()[0].Color is { R: 255, G: 0, B: 0 });
        var badColorDoc = HudUnitDocument.FromUnits(new[]
        {
            new HudUnit
            {
                Id = "bad.color", Source = "selftest.color", Primitive = HudUnitPrimitive.Text,
                Color = new HudColor(1, 2, 3),
            },
        });
        badColorDoc.Units[0].Color = "#XYZ";
        Check("engine: invalid unit color is rejected",
            badColorDoc.Validate().Any(e => e.Contains("invalid color", StringComparison.Ordinal)));
        var forbiddenFields = new[] { "enemy", "enemyPos", "target", "targetLock", "contact", "friendly", "hostile" };
        Check("boundary: enemy position/target fields are not expression fields",
            forbiddenFields.All(f => !WtHud.Customization.HudFields.Names.Contains(f, StringComparer.OrdinalIgnoreCase))
            && forbiddenFields.All(f => !WtHud.Customization.HudClockVariables.Contains(f)));

        var variableDocument = HudUnitDocument.FromUnits(new[]
        {
            new HudUnit
            {
                Id = "var.doc", Source = "selftest.var", Primitive = HudUnitPrimitive.Text,
                Data = { ["textExpression"] = HudValue.FromText("myGain * 2") },
            },
        });
        Check("engine: unit document validates user variables",
            variableDocument.Validate().Count > 0
            && variableDocument.Validate(new[] { "myGain" }).Count == 0);

        var badVariableStore = new HudVariableStore();
        badVariableStore.SetValue("ias", HudValue.FromNumber(1));
        badVariableStore.SetValue("bad name", HudValue.FromText("x"));
        Check("engine: variable validation rejects shadow/invalid names",
            badVariableStore.Validate().Any(e => e.Contains("shadows", StringComparison.Ordinal))
            && badVariableStore.Validate().Any(e => e.Contains("invalid variable name", StringComparison.Ordinal)));

        var packageDir = Path.Combine(Path.GetTempPath(), "wthud-custom-packages-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(packageDir);
        try
        {
            HudUnitDocument.FromUnits(new[]
            {
                new HudUnit { Id = "pkg.legacy", Source = "pkg", Primitive = HudUnitPrimitive.Text, Text = "LEGACY" },
            }).Save(Path.Combine(packageDir, "hud-units.json"));
            HudUnitDocument.FromUnits(new[]
            {
                new HudUnit { Id = "pkg.a", Source = "pkg", Primitive = HudUnitPrimitive.Text, Text = "A" },
            }).Save(Path.Combine(packageDir, "a.json"));
            HudUnitDocument.FromUnits(new[]
            {
                new HudUnit { Id = "pkg.b", Source = "pkg", Primitive = HudUnitPrimitive.Text, Text = "B" },
            }).Save(Path.Combine(packageDir, "b.json"));
            var packageFeatures = new HudFeatureFile();
            packageFeatures.Set("custom", true);
            packageFeatures.CustomFeatures.Add(new HudCustomFeatureRecord
            {
                Id = "a", Name = "A", File = "a.json", Enabled = true,
            });
            packageFeatures.CustomFeatures.Add(new HudCustomFeatureRecord
            {
                Id = "b", Name = "B", File = "b.json", Enabled = true,
            });
            packageFeatures.CustomFeatures.Add(new HudCustomFeatureRecord
            {
                Id = "escape", Name = "Escape", File = "../outside.json", Enabled = true,
            });
            packageFeatures.CustomFeatures.Add(new HudCustomFeatureRecord
            {
                Id = "disabled", Name = "Disabled", File = "missing.json", Enabled = false,
            });
            var packages = HudCustomFeatureLoader.Load(packageFeatures, packageDir, out var packageErrors);
            var packageUnits = HudCustomFeatureLoader.Units(packages);
            Check("engine: multiple custom feature packages load",
                packages.Count == 3
                && packageUnits.Count == 3
                && packageUnits.Any(u => u.Text == "LEGACY")
                && packageUnits.Any(u => u.Text == "A")
                && packageUnits.Any(u => u.Text == "B")
                && packageErrors.Any(e => e.Contains("escapes", StringComparison.OrdinalIgnoreCase)));
        }
        finally
        {
            Directory.Delete(packageDir, true);
        }

        // Project identity survives the editor-model bridge; target text overrides are literal.
        var nameDir = Path.Combine(Path.GetTempPath(), "wthud-name-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(nameDir);
        try
        {
            var namedSet = new HudCustomizationSet
            {
                Layout = HudDefaults.CreateLayout(),
                Text = HudDefaults.CreateText(),
                Theme = HudDefaults.CreateTheme(),
                Color = new HudColorFile { Themes = HudDefaults.CreateTheme().Themes },
                BaseDirectory = nameDir,
                ProjectMode = true,
                UiScale = 0.65,
                LayoutName = "我的HUD",
                LayoutDescription = "bridge identity",
            };
            var namedProject = HudProjectBridge.ProjectFromSet(namedSet);
            var namedBack = HudProjectBridge.ToLegacySet(namedProject, nameDir);
            Check("engine: layout name/description survive bridge roundtrip",
                namedProject.Layout.Name == "我的HUD"
                && namedProject.Layout.Description == "bridge identity"
                && namedBack.LayoutName == "我的HUD"
                && namedBack.LayoutDescription == "bridge identity"
                && namedBack.UiScale == 0.65);
        }
        finally
        {
            Directory.Delete(nameDir, true);
        }

        // A portable package carries engine extras (MFD, variables, units, features) with its three parts.
        var bundleDir = Path.Combine(Path.GetTempPath(), "wthud-bundle-" + Guid.NewGuid().ToString("N"));
        var bundleOut = Path.Combine(Path.GetTempPath(), "wthud-bundle-out-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(bundleDir);
        Directory.CreateDirectory(bundleOut);
        try
        {
            var bundleSet = new HudCustomizationSet
            {
                Layout = HudDefaults.CreateLayout(),
                Text = HudDefaults.CreateText(),
                Theme = HudDefaults.CreateTheme(),
                Color = new HudColorFile { Themes = HudDefaults.CreateTheme().Themes },
                BaseDirectory = bundleDir,
                ProjectMode = true,
            };
            var bundleProject = HudProjectBridge.ProjectFromSet(bundleSet);
            bundleProject.Name = "bundle";
            bundleProject.Description = "bundle desc";
            var bundleFeatures = new HudFeatureFile();
            bundleFeatures.Set("custom", true);
            bundleFeatures.CustomFeatures.Add(new HudCustomFeatureRecord { Id = "my", Name = "My", File = "my-feature.json", Enabled = true });
            File.WriteAllText(Path.Combine(bundleDir, "hud-features.json"), bundleFeatures.ToJson());
            File.WriteAllText(Path.Combine(bundleDir, "my-feature.json"), "{\"units\":[]}");
            var variableDoc = new HudVariableStore();
            variableDoc.SetValue("myGain", HudValue.FromNumber(2));
            variableDoc.Save(bundleDir);
            File.WriteAllText(Path.Combine(bundleDir, "mfd-pages.json"), "{\"schemaVersion\":1,\"pages\":[]}");
            File.WriteAllText(Path.Combine(bundleDir, "mfd-catalog.json"), "{\"bindings\":[]}");
            bundleProject.ExtraFiles = HudProjectStore.CollectExtraFiles(bundleDir);
            var bundlePackagePath = Path.Combine(bundleOut, "bundle.wthudpkg");
            HudProjectStore.SavePackage(bundleProject, bundlePackagePath);
            var loadedBundle = HudProjectStore.LoadPackage(bundlePackagePath);
            var writtenExtras = HudProjectStore.WriteExtraFiles(bundleOut, loadedBundle.ExtraFiles);
            Check("engine: package carries MFD/variables/units/features extras",
                loadedBundle.Name == "bundle"
                && loadedBundle.Description == "bundle desc"
                && loadedBundle.ExtraFiles.ContainsKey("hud-features.json")
                && loadedBundle.ExtraFiles.ContainsKey("hud-variables.json")
                && loadedBundle.ExtraFiles.ContainsKey("my-feature.json")
                && loadedBundle.ExtraFiles.ContainsKey("mfd-pages.json")
                && loadedBundle.ExtraFiles.ContainsKey("mfd-catalog.json")
                && writtenExtras.Count == loadedBundle.ExtraFiles.Count
                && File.Exists(Path.Combine(bundleOut, "my-feature.json")));
        }
        finally
        {
            try { Directory.Delete(bundleDir, true); } catch { }
            try { Directory.Delete(bundleOut, true); } catch { }
        }

        // Target unit text overrides: literal override wins over textExpression; no override keeps old behavior.
        var textUnit = new HudUnit
        {
            Id = "unit.label",
            Source = "unit",
            Role = HudUnitRole.Readout,
            Primitive = HudUnitPrimitive.Text,
            Text = "FALLBACK",
        };
        textUnit.Data["textExpression"] = HudValue.FromText("\"IAS\"");
        var textContext = new HudPresentationContext
        {
            Eval = new HudEvalContext { Snapshot = new TelemetrySnapshot() },
            TextOverrides = new Dictionary<string, string>(StringComparer.Ordinal) { ["unit.label"] = "SPD" },
        };
        var overridePrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { textUnit }, textContext, overridePrims);
        var originalPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { textUnit }, new HudPresentationContext
        {
            Eval = new HudEvalContext { Snapshot = new TelemetrySnapshot() },
        }, originalPrims);
        Check("engine: literal unit text override wins over textExpression",
            overridePrims.Any(p => p.Kind == HudPrimKind.Text && p.Text == "SPD")
            && originalPrims.Any(p => p.Kind == HudPrimKind.Text && p.Text == "IAS"));

        // Migrated old-layout engine features must animate with the aim blend (not only legacy geometry).
        var aimCal = new HudCalibration { VerticalFovDeg = 45 };
        var aimSnap = new TelemetrySnapshot { Valid = true, IasKmh = 900, AltM = 3000, HeadingDeg = 120 };
        var aimCfg = new HudConfig();
        var aimOff = new HudOptions { ZoomBlend = 0 };
        var aimOn = new HudOptions { ZoomBlend = 1 };
        static double AxisY(List<HudPrim> prims, string slot) =>
            prims.First(p => p.SlotId == slot).Points[0].Y;
        static double AxisX(List<HudPrim> prims, string slot) =>
            prims.First(p => p.SlotId == slot).Points[0].X;
        var headOff = BuildEngineHeadingPrims(aimOff, aimSnap, aimCal, aimCfg, 1280, 720, 16);
        var headOn = BuildEngineHeadingPrims(aimOn, aimSnap, aimCal, aimCfg, 1280, 720, 16);
        var tapeOff = BuildEngineTapePrims(aimOff, aimSnap, aimCal, aimCfg, 1280, 720, 16);
        var tapeOn = BuildEngineTapePrims(aimOn, aimSnap, aimCal, aimCfg, 1280, 720, 16);
        var dataOff = BuildEngineDataBlockPrims(aimOff, aimSnap, aimCal, aimCfg, 1280, 720, 16);
        var dataOn = BuildEngineDataBlockPrims(aimOn, aimSnap, aimCal, aimCfg, 1280, 720, 16);
        Check("engine: old-layout aim animation moves heading, tapes and data block",
            Math.Abs((AxisY(headOff, "engine.heading.axis") - AxisY(headOn, "engine.heading.axis")) - 112.0) < 2.0
            && AxisX(tapeOff, "engine.speed.axis") - AxisX(tapeOn, "engine.speed.axis") > 100.0
            && AxisY(dataOn, "engine.dataBlock.g.label") - AxisY(dataOff, "engine.dataBlock.g.label") > 25.0);

        // Curved primitives: Arc (free arc + glow) and ArcTape (arc + ticks + labels + glow/caret).
        var arcCtx = new HudPresentationContext { WidthPx = 1280, HeightPx = 720, PxPerDeg = 16, LineWidth = 1.0, FontSize = 14 };
        var arcUnit = new HudUnit
        {
            Id = "selftest.arc", Source = "selftest.arc", Primitive = HudUnitPrimitive.Arc,
            Color = new HudColor(174, 248, 241, 216),
            Placement = new HudUnitPlacement { Anchor = HudAnchor.Center, OffsetXDeg = 10, OffsetYDeg = -5 },
            Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["radiusDeg"] = HudValue.FromNumber(10), ["startAngle"] = HudValue.FromNumber(-90),
                ["sweepAngle"] = HudValue.FromNumber(120), ["lineWidth"] = HudValue.FromNumber(2),
                ["glow"] = HudValue.FromBool(true), ["glowWidth"] = HudValue.FromNumber(4), ["glowAlpha"] = HudValue.FromNumber(0.18),
            },
        };
        var arcPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { arcUnit }, arcCtx, arcPrims);
        var arcMain = arcPrims.FirstOrDefault(p => p.Kind == HudPrimKind.Arc && p.Color.A == 216);
        Check("curves: Arc primitive emits radius/angles and glow halo",
            arcMain is not null && Math.Abs(arcMain.Radius - 160) < 0.01 && Math.Abs(arcMain.StartDeg + 90) < 0.01
            && Math.Abs(arcMain.SweepDeg - 120) < 0.01
            && arcPrims.Any(p => p.Kind == HudPrimKind.Arc && p.Width > arcMain.Width && p.Color.A < 216));

        var arcTapeUnit = new HudUnit
        {
            Id = "selftest.arctape", Source = "selftest.arctape", Primitive = HudUnitPrimitive.ArcTape,
            Color = new HudColor(174, 248, 241, 216),
            Placement = new HudUnitPlacement { Anchor = HudAnchor.Center, OffsetYDeg = 28 },
            Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["radiusDeg"] = HudValue.FromNumber(46), ["centerAngleDeg"] = HudValue.FromNumber(-90),
                ["sweepAngleDeg"] = HudValue.FromNumber(56), ["anglePerUnitDeg"] = HudValue.FromNumber(3.5),
                ["anglePower"] = HudValue.FromNumber(0.72), ["value"] = HudValue.FromNumber(21),
                ["wrap"] = HudValue.FromNumber(36), ["tickStep"] = HudValue.FromNumber(0.25),
                ["labelStep"] = HudValue.FromNumber(3), ["majorTickStep"] = HudValue.FromNumber(3),
                ["tickLenDeg"] = HudValue.FromNumber(0.55), ["majorTickLenDeg"] = HudValue.FromNumber(1.1),
                ["tickDirection"] = HudValue.FromNumber(-1), ["labelDirection"] = HudValue.FromNumber(1),
                ["labelGapDeg"] = HudValue.FromNumber(0.9), ["fontScale"] = HudValue.FromNumber(1.15),
                ["lineWidth"] = HudValue.FromNumber(2.4), ["tickLineWidth"] = HudValue.FromNumber(1.5),
                ["showArc"] = HudValue.FromBool(false), ["showValue"] = HudValue.FromBool(false),
                ["showCenterMarker"] = HudValue.FromBool(true), ["centerMarkerDirection"] = HudValue.FromNumber(-1),
                ["centerMarkerGapDeg"] = HudValue.FromNumber(0.3), ["fadeEnds"] = HudValue.FromNumber(0.65),
                ["glow"] = HudValue.FromBool(true), ["glowWidth"] = HudValue.FromNumber(4.2), ["glowAlpha"] = HudValue.FromNumber(0.18),
            },
        };
        var arcTapePrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { arcTapeUnit }, arcCtx, arcTapePrims);
        var labelTexts = arcTapePrims.Where(p => p.Kind == HudPrimKind.Text).Select(p => p.Text).ToHashSet();
        Check("curves: ArcTape emits ticks, labels 15..27, inward caret and no spine",
            new[] { "15", "18", "21", "24", "27" }.All(labelTexts.Contains)
            && arcTapePrims.Count(p => p.Kind == HudPrimKind.Line) >= 20
            && arcTapePrims.Any(p => p.Kind == HudPrimKind.Polyline && !p.Closed)
            && !arcTapePrims.Any(p => p.Kind == HudPrimKind.Arc && p.Color.A == 216)
            && arcTapePrims.Where(p => p.Kind == HudPrimKind.Line).Any(p => p.Width > 2.4));

        var speedUnit = new HudUnit
        {
            Id = "selftest.speedarc", Source = "selftest.speedarc", Primitive = HudUnitPrimitive.ArcTape,
            Color = new HudColor(174, 248, 241, 216),
            Placement = new HudUnitPlacement { Anchor = HudAnchor.Center, OffsetXDeg = 23, OffsetYDeg = 0.4 },
            Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["radiusDeg"] = HudValue.FromNumber(45.6), ["centerAngleDeg"] = HudValue.FromNumber(180),
                ["sweepAngleDeg"] = HudValue.FromNumber(40), ["anglePerUnitDeg"] = HudValue.FromNumber(0.8),
                ["value"] = HudValue.FromNumber(912), ["tickStep"] = HudValue.FromNumber(1),
                ["labelStep"] = HudValue.FromNumber(10), ["majorTickStep"] = HudValue.FromNumber(10),
                ["tickDirection"] = HudValue.FromNumber(-1), ["labelDirection"] = HudValue.FromNumber(1),
                ["valueDirection"] = HudValue.FromNumber(1), ["valueGapDeg"] = HudValue.FromNumber(3.2),
                ["showValue"] = HudValue.FromBool(true), ["valueBox"] = HudValue.FromBool(true),
                ["lineWidth"] = HudValue.FromNumber(2.4), ["tickLineWidth"] = HudValue.FromNumber(1.5),
            },
        };
        var speedPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { speedUnit }, arcCtx, speedPrims);
        Check("curves: ArcTape value box and inward ticks on side arc",
            speedPrims.Any(p => p.Kind == HudPrimKind.Text && p.Text == "912")
            && speedPrims.Any(p => p.Kind == HudPrimKind.Text && p.Text == "900")
            && speedPrims.Any(p => p.Kind == HudPrimKind.Polyline && p.Closed)
            && speedPrims.Where(p => p.Kind == HudPrimKind.Line).All(p => Math.Abs(p.Width - 1.5) < 0.01));

        // Upright pseudo-3D ring tape: angle convention, signed visible range, depth→X deflection
        // and the editor template↔project round-trip.
        var ringSpecBase = new HudRingTapeSpec
        {
            CenterX = 640, CenterY = 360, RadiusPx = 160, DeflectionPx = 40,
            VisibleStartDeg = 0, VisibleEndDeg = 360, CurrentAngleDeg = 30,
            Value = 0, Wrap = 360, TickStep = 10, LabelStep = 30, MajorTickStep = 30,
            Glow = false, TickLineWidth = 1.2, LineWidth = 1.6, FontSize = 14, ValueFontSize = 18,
        };
        var ringMain = new List<HudPrim>();
        HudDraw.RingTape(ringMain, ringSpecBase);
        var ringSpine = ringMain.Where(p => p.SlotId.EndsWith(".spine", StringComparison.Ordinal)).ToList();
        static (double MinX, double MaxX, double MinY, double MaxY) Bounds(IEnumerable<HudPrim> prims)
        {
            var pts = prims.SelectMany(p => p.Points).ToList();
            return (pts.Min(p => p.X), pts.Max(p => p.X), pts.Min(p => p.Y), pts.Max(p => p.Y));
        }
        var ringBounds = Bounds(ringSpine);
        var ringValueBox = ringMain.FirstOrDefault(p => p.Kind == HudPrimKind.Polyline && p.SlotId.EndsWith(".valuebox", StringComparison.Ordinal));
        var ringValueText = ringMain.FirstOrDefault(p => p.Kind == HudPrimKind.Text && p.SlotId.EndsWith(".value", StringComparison.Ordinal));
        Check("ringTape: full ring projects deflection span and current value at 30°",
            ringSpine.Count > 20
            && Math.Abs((ringBounds.MaxX - ringBounds.MinX) - 40) < 0.6
            && Math.Abs(ringBounds.MinY - 200) < 1.0 && Math.Abs(ringBounds.MaxY - 520) < 1.0
            && ringValueBox is not null && ringValueText?.Text == "0"
            && ringValueBox.Points.Average(p => p.X) > 640 + 10
            && ringValueBox.Points.Average(p => p.Y) < 360 - 40);

        var ringFlat = new List<HudPrim>();
        HudDraw.RingTape(ringFlat, new HudRingTapeSpec
        {
            CenterX = 640, CenterY = 360, RadiusPx = 100, DeflectionPx = 0,
            CurrentAngleDeg = 30, Value = 0, Wrap = 360, Glow = false, ShowValue = false,
        });
        var flatBounds = Bounds(ringFlat.Where(p => p.SlotId.EndsWith(".spine", StringComparison.Ordinal)));
        Check("ringTape: deflection 0 is upright edge-on (vertical line)",
            Math.Abs(flatBounds.MaxX - flatBounds.MinX) < 0.01 && Math.Abs(flatBounds.MaxX - 640) < 0.01
            && flatBounds.MaxY - flatBounds.MinY > 199);

        var ringBackHalf = new List<HudPrim>();
        HudDraw.RingTape(ringBackHalf, new HudRingTapeSpec
        {
            CenterX = 640, CenterY = 360, RadiusPx = 160, DeflectionPx = 40,
            VisibleStartDeg = 270, VisibleEndDeg = 90, Glow = false, ShowValue = false,
        });
        var backSpine = ringBackHalf.Where(p => p.SlotId.EndsWith(".spine", StringComparison.Ordinal)).ToList();
        var backBounds = Bounds(backSpine);
        var ringLongBack = new List<HudPrim>();
        HudDraw.RingTape(ringLongBack, new HudRingTapeSpec
        {
            CenterX = 640, CenterY = 360, RadiusPx = 160, DeflectionPx = 40,
            VisibleStartDeg = 300, VisibleEndDeg = 60, Glow = false, ShowValue = false,
        });
        var longBackBounds = Bounds(ringLongBack.Where(p => p.SlotId.EndsWith(".spine", StringComparison.Ordinal)));
        Check("ringTape: start > end draws the long/back arc (270→90; 300→60)",
            backBounds.MinX < 640 - 15 && backBounds.MaxX < 640 + 0.1
            && backBounds.MinY < 205 && backBounds.MaxY > 515
            && Math.Abs((longBackBounds.MaxX - 640) - 10) < 0.8
            && longBackBounds.MinX < 640 - 15
            && longBackBounds.MinY < 205 && longBackBounds.MaxY > 515);

        var ringLabels = ringMain.Where(p => p.SlotId.EndsWith(".label", StringComparison.Ordinal)).Select(p => p.Text).ToHashSet();
        Check("ringTape: labels around ring, current label hidden, value text present",
            ringLabels.Contains("90") && ringLabels.Contains("270") && !ringLabels.Contains("0")
            && ringMain.Any(p => p.SlotId.EndsWith(".value", StringComparison.Ordinal) && p.Text == "0"));

        var ringTicks = ringMain.Where(p => p.SlotId.EndsWith(".tick", StringComparison.Ordinal)).ToList();
        var radialTicks = new List<HudPrim>();
        HudDraw.RingTape(radialTicks, new HudRingTapeSpec
        {
            CenterX = 640, CenterY = 360, RadiusPx = 160, DeflectionPx = 64,
            TickHorizontal = false, ValueAngleDeg = 180, Glow = false,
        });
        Check("ringTape: preset ticks are horizontal (not rotated with the ring); radial remains optional",
            ringTicks.Count > 20
            && ringTicks.All(p => p.Points.Count == 2 && Math.Abs(p.Points[0].Y - p.Points[1].Y) < 0.01
                                 && Math.Abs(p.Points[1].X - p.Points[0].X) > 2)
            && radialTicks.Where(p => p.SlotId.EndsWith(".tick", StringComparison.Ordinal))
                .Any(p => Math.Abs(p.Points[0].Y - p.Points[1].Y) > 2));

        var leftBoxSpec = new HudRingTapeSpec
        {
            CenterX = 640, CenterY = 360, RadiusPx = 160, DeflectionPx = 64,
            CurrentAngleDeg = 30, ValueAngleDeg = 180, Value = 123,
            Glow = false, ShowSpine = false, ShowTicks = false, ShowLabels = false,
            ValueFontSize = 18,
        };
        var leftBoxPrims = new List<HudPrim>();
        HudDraw.RingTape(leftBoxPrims, leftBoxSpec);
        var leftValueBox = leftBoxPrims.FirstOrDefault(p => p.SlotId.EndsWith(".valuebox", StringComparison.Ordinal));
        var leftValueText = leftBoxPrims.FirstOrDefault(p => p.Kind == HudPrimKind.Text && p.SlotId.EndsWith(".value", StringComparison.Ordinal));
        Check("ringTape: fixed value box at 180° sits at far-left of ring, full size/alpha",
            leftValueBox is not null && leftValueText is not null && leftValueText.Text == "123"
            && leftValueBox.Points.Average(p => p.X) < 640 - 32 - 10
            && Math.Abs((leftValueBox.Points.Min(p => p.Y) + leftValueBox.Points.Max(p => p.Y)) * 0.5 - 360) < 1.0
            && Math.Abs(leftValueText.FontSize - 18) < 0.01
            && leftValueText.Color.A == leftBoxSpec.Color.A);
        var shiftedPrims = new List<HudPrim>();
        HudDraw.RingTape(shiftedPrims, new HudRingTapeSpec
        {
            CenterX = 640, CenterY = 360, RadiusPx = 160, DeflectionPx = 64,
            CurrentAngleDeg = 30, ValueAngleDeg = 180, Value = 123,
            ValueOffsetXPx = -10, ValueOffsetYPx = 15,
            Glow = false, ShowSpine = false, ShowTicks = false, ShowLabels = false,
        });
        var shiftedText = shiftedPrims.First(p => p.Kind == HudPrimKind.Text);
        Check("ringTape: value box position is editable via angle + X/Y pixel offsets",
            leftValueText is not null && Math.Abs((shiftedText.Points[0].X - leftValueText.Points[0].X) + 10) < 0.01
            && Math.Abs((shiftedText.Points[0].Y - leftValueText.Points[0].Y) - 15) < 0.01);

        HudUnit RollRingUnit(string rotation) => new()
        {
            Id = "selftest.rollring", Source = "selftest.rollring", Primitive = HudUnitPrimitive.RingTape,
            Color = new HudColor(240, 240, 240, 255),
            Data = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            {
                ["radiusDeg"] = HudValue.FromNumber(10), ["deflectionPx"] = HudValue.FromNumber(40),
                ["visibleStartDeg"] = HudValue.FromNumber(0), ["visibleEndDeg"] = HudValue.FromNumber(360),
                ["currentAngleDeg"] = HudValue.FromNumber(30), ["valueAngleDeg"] = HudValue.FromNumber(180),
                ["value"] = HudValue.FromNumber(123), ["rotationExpression"] = HudValue.FromText(rotation),
                ["showSpine"] = HudValue.FromBool(false), ["showTicks"] = HudValue.FromBool(false),
                ["showLabels"] = HudValue.FromBool(false), ["showValue"] = HudValue.FromBool(true),
                ["glow"] = HudValue.FromBool(false), ["perspective"] = HudValue.FromNumber(0), ["farFade"] = HudValue.FromNumber(0),
            },
        };
        var rollRingCtx = new HudPresentationContext
        {
            WidthPx = 1280, HeightPx = 720, PxPerDeg = 16, FontSize = 16,
            Eval = new HudEvalContext { Snapshot = new TelemetrySnapshot { Valid = true, BankDeg = 20 } },
        };
        var flatRingPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { RollRingUnit("0") }, rollRingCtx, flatRingPrims);
        var rolledRingPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { RollRingUnit("-bank") }, rollRingCtx, rolledRingPrims);
        var flatValue = flatRingPrims.First(p => p.Kind == HudPrimKind.Text);
        var rolledValue = rolledRingPrims.First(p => p.Kind == HudPrimKind.Text);
        var rollRad = -20.0 * Math.PI / 180.0;
        var rdx = flatValue.Points[0].X - 640;
        var rdy = flatValue.Points[0].Y - 360;
        var expectX = 640 + rdx * Math.Cos(rollRad) - rdy * Math.Sin(rollRad);
        var expectY = 360 + rdx * Math.Sin(rollRad) + rdy * Math.Cos(rollRad);
        Check("ringTape: rotationExpression rolls ladder around centre (bank → -bank)",
            Math.Abs(rolledValue.Points[0].X - expectX) < 0.05
            && Math.Abs(rolledValue.Points[0].Y - expectY) < 0.05
            && Math.Abs(rolledValue.FontSize - flatValue.FontSize) < 0.01);

        // A non-wrapping tape (speed/alt style) must only draw the single visible
        // angle window; values 360°/anglePerUnit away must NOT alias into the arc.
        var speedRingPrims = new List<HudPrim>();
        HudDraw.RingTape(speedRingPrims, new HudRingTapeSpec
        {
            CenterX = 1008, CenterY = 366, RadiusPx = 45.6 * 16, DeflectionPx = 45.6 * 32,
            VisibleStartDeg = 160, VisibleEndDeg = 200, CurrentAngleDeg = 180,
            AnglePerUnitDeg = -0.8, Value = 912, Wrap = 0, Min = 0, Max = 2000,
            TickStep = 1, LabelStep = 10, MajorTickStep = 10,
            TickLenPx = 0.9 * 16, MajorTickLenPx = 1.25 * 16,
            TickHorizontal = false, TickDirection = -1, LabelDirection = 1,
            LabelGapPx = 0.7 * 16, LabelAlign = HudAlign.Right,
            ShowSpine = false, ShowValue = false, HideCurrentLabel = false, Glow = false,
            Perspective = 0, FarFade = 0, FontSize = 20,
        });
        var speedRingLabels = speedRingPrims.Where(p => p.Kind == HudPrimKind.Text).Select(p => p.Text).ToList();
        Check("ringTape: non-wrapping tape does not alias values every 360°/anglePerUnit",
            speedRingLabels.Count >= 4 && speedRingLabels.Count <= 6
            && speedRingLabels.Contains("910") && speedRingLabels.Contains("930")
            && !speedRingLabels.Contains("1080") && !speedRingLabels.Contains("10")
            && speedRingPrims.Count(p => p.Kind == HudPrimKind.Line) < 90);

        List<HudPrim> OrientationTicks(string orientation, double angle = 0)
        {
            var list = new List<HudPrim>();
            HudDraw.RingTape(list, new HudRingTapeSpec
            {
                CenterX = 640, CenterY = 360, RadiusPx = 100, DeflectionPx = 40,
                CurrentAngleDeg = 0, Value = 0, TickStep = 90, LabelStep = 90, MajorTickStep = 90,
                TickHorizontal = false, TickOrientation = orientation, TickAngleDeg = angle,
                TickDirection = -1, LabelDirection = 1, TickLenPx = 12, MajorTickLenPx = 12,
                ShowSpine = false, ShowLabels = false, ShowValue = false, Glow = false,
                Perspective = 0, FarFade = 0,
            });
            return list.Where(p => p.SlotId.EndsWith(".tick", StringComparison.Ordinal)).ToList();
        }
        var ticksHorizontal = OrientationTicks("horizontal");
        var ticksRadial = OrientationTicks("radial");
        var ticksTangent = OrientationTicks("tangent");
        var ticksAngle = OrientationTicks("angle", 30);
        static (double Dx, double Dy) TickDelta(HudPrim p) => (p.Points[1].X - p.Points[0].X, p.Points[1].Y - p.Points[0].Y);
        Check("ringTape: tickOrientation controls horizontal / radial / tangent / fixed-angle ticks",
            ticksHorizontal.Count == 4 && ticksHorizontal.All(p => Math.Abs(TickDelta(p).Dy) < 0.01)
            && ticksRadial.Any(p => Math.Abs(TickDelta(p).Dx) < 0.01 && Math.Abs(TickDelta(p).Dy) > 2)
            && ticksTangent.Any(p => Math.Abs(TickDelta(p).Dy) < 0.01 && Math.Abs(TickDelta(p).Dx) > 2)
            && ticksAngle.Count == 4 && ticksAngle.All(p =>
            {
                var d = TickDelta(p);
                return Math.Abs(d.Dy / d.Dx - Math.Tan(30 * Math.PI / 180)) < 0.01;
            }));

        // Dense horizontal ticks on a tall narrow ring: minor ticks too close to a
        // same-side neighbour at the top/bottom apex are thinned automatically.
        var denseRingPrims = new List<HudPrim>();
        HudDraw.RingTape(denseRingPrims, new HudRingTapeSpec
        {
            CenterX = 337, CenterY = 348, RadiusPx = 192, DeflectionPx = 64,
            VisibleStartDeg = 45, VisibleEndDeg = 315, CurrentAngleDeg = 180,
            AnglePerUnitDeg = -6, Value = 912, Min = 0, Max = 2000, Wrap = 0,
            TickStep = 1, LabelStep = 10, MajorTickStep = 10,
            TickLenPx = 0.9 * 16, MajorTickLenPx = 1.25 * 16,
            TickHorizontal = true, TickOrientation = "horizontal", TickDirection = 1,
            LabelDirection = 1, LabelGapPx = 0.7 * 16, FontSize = 20,
            TickLineWidth = 1.6, ShowSpine = false, ShowValue = false,
            HideCurrentLabel = false, Glow = false, Perspective = 0, FarFade = 0,
        });
        var denseTickLines = denseRingPrims
            .Where(p => p.SlotId.EndsWith(".tick", StringComparison.Ordinal)).ToList();
        var sameSideTooClose = false;
        for (var ia = 0; ia < denseTickLines.Count; ia++)
        for (var ib = ia + 1; ib < denseTickLines.Count; ib++)
        {
            var pa = denseTickLines[ia];
            var pb = denseTickLines[ib];
            var da = TickDelta(pa);
            var db = TickDelta(pb);
            if (da.Dx * db.Dx > 0 && Math.Abs(pa.Points[0].Y - pb.Points[0].Y) < 2.9)
                sameSideTooClose = true;
        }
        Check("ringTape: dense horizontal ticks are thinned at the ring apex (no same-side overlap)",
            denseTickLines.Count >= 30 && denseTickLines.Count < 45 && !sameSideTooClose
            && denseTickLines.Any(p => Math.Abs(p.Points[0].Y - 155.5) < 2)
            && denseTickLines.Any(p => Math.Abs(p.Points[0].Y - 540) < 2));

        // Resolution independence: RingTape pixel values (deflectionPx, tick widths, glow) are
        // authored on the 1280x720 design canvas and must scale with PxPerDeg/ReferencePxPerDeg.
        // Before the fix deflectionPx stayed absolute (64px) while radiusDeg scaled, so at
        // 2560x1440 / the live overlay the rings became tall, narrow combs.
        HudUnit ScaledRingUnit(bool glow = false)
        {
            var data = new Dictionary<string, HudValue>
            {
                ["radiusDeg"] = HudValue.FromNumber(12), ["deflectionPx"] = HudValue.FromNumber(64),
                ["visibleStartDeg"] = HudValue.FromNumber(0), ["visibleEndDeg"] = HudValue.FromNumber(360),
                ["currentAngleDeg"] = HudValue.FromNumber(0), ["value"] = HudValue.FromNumber(0),
                ["tickStep"] = HudValue.FromNumber(90), ["labelStep"] = HudValue.FromNumber(90),
                ["majorTickStep"] = HudValue.FromNumber(90), ["tickLenDeg"] = HudValue.FromNumber(0.9),
                ["majorTickLenDeg"] = HudValue.FromNumber(1.25), ["tickHorizontal"] = HudValue.FromBool(false),
                ["tickOrientation"] = HudValue.FromText("radial"), ["tickDirection"] = HudValue.FromNumber(1),
                ["labelDirection"] = HudValue.FromNumber(1), ["showSpine"] = HudValue.FromBool(true),
                ["showTicks"] = HudValue.FromBool(true), ["showLabels"] = HudValue.FromBool(false),
                ["showValue"] = HudValue.FromBool(false), ["hideCurrentLabel"] = HudValue.FromBool(false),
                ["glow"] = HudValue.FromBool(false), ["lineWidth"] = HudValue.FromNumber(2.2),
                ["tickLineWidth"] = HudValue.FromNumber(1.6),
            };
            if (glow)
            {
                data["glow"] = HudValue.FromBool(true);
                data["glowWidth"] = HudValue.FromNumber(2.0);
                data["glowAlpha"] = HudValue.FromNumber(0.2);
                data["glowLayers"] = HudValue.FromNumber(1);
            }
            return new HudUnit
            {
                Id = "ring.scale.test", Source = "selftest.ring", Role = HudUnitRole.Readout,
                Primitive = HudUnitPrimitive.RingTape,
                Placement = new HudUnitPlacement { Anchor = HudAnchor.Center },
                Data = data,
            };
        }
        HudPresentationContext ScaleCtx(double w, double h, double px) => new()
        {
            WidthPx = w, HeightPx = h, PxPerDeg = px, ReferencePxPerDeg = 16,
            FontSize = 16 * px / 16, LineWidth = 2.2, Color = new HudColor(255, 255, 255),
        };
        var previewScalePrims = new List<HudPrim>();
        var hiScalePrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { ScaledRingUnit() }, ScaleCtx(1280, 720, 16), previewScalePrims);
        new HudPresentationLayer().Present(new[] { ScaledRingUnit() }, ScaleCtx(2560, 1440, 32), hiScalePrims);
        static (double MinX, double MaxX, double MinY, double MaxY) PrimBounds(List<HudPrim> ps)
        {
            var xs = ps.SelectMany(p => p.Points).Select(q => q.X).ToList();
            var ys = ps.SelectMany(p => p.Points).Select(q => q.Y).ToList();
            return (xs.Min(), xs.Max(), ys.Min(), ys.Max());
        }
        var pBounds = PrimBounds(previewScalePrims);
        var hBounds = PrimBounds(hiScalePrims);
        var previewTick = previewScalePrims.First(p => p.SlotId.EndsWith(".tick", StringComparison.Ordinal));
        var hiTick = hiScalePrims.First(p => p.SlotId.EndsWith(".tick", StringComparison.Ordinal));
        double PreviewLen() => Math.Sqrt(Math.Pow(previewTick.Points[1].X - previewTick.Points[0].X, 2) + Math.Pow(previewTick.Points[1].Y - previewTick.Points[0].Y, 2));
        double HiLen() => Math.Sqrt(Math.Pow(hiTick.Points[1].X - hiTick.Points[0].X, 2) + Math.Pow(hiTick.Points[1].Y - hiTick.Points[0].Y, 2));
        Check("ringTape: pixel geometry scales with resolution (1280×720 design canvas → 2560×1440)",
            Math.Abs((hBounds.MaxX - hBounds.MinX) / (pBounds.MaxX - pBounds.MinX) - 2) < 0.02
            && Math.Abs((hBounds.MaxY - hBounds.MinY) / (pBounds.MaxY - pBounds.MinY) - 2) < 0.02
            && Math.Abs(hiTick.Width / previewTick.Width - 2) < 0.02
            && Math.Abs(HiLen() / PreviewLen() - 2) < 0.02
            && Math.Abs((hBounds.MinX + hBounds.MaxX) / 2 - 2 * (pBounds.MinX + pBounds.MaxX) / 2) < 0.1
            && Math.Abs((hBounds.MinY + hBounds.MaxY) / 2 - 2 * (pBounds.MinY + pBounds.MaxY) / 2) < 0.1);

        // glowWidth is a multiplier, not a pixel size: scaling it again with designScale made
        // the halo 2×/3× too wide at high resolution (blocky edges in the live overlay).
        var glowPreviewPrims = new List<HudPrim>();
        var glowHiPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { ScaledRingUnit(true) }, ScaleCtx(1280, 720, 16), glowPreviewPrims);
        new HudPresentationLayer().Present(new[] { ScaledRingUnit(true) }, ScaleCtx(2560, 1440, 32), glowHiPrims);
        double GlowRatio(List<HudPrim> ps)
        {
            var ticks = ps.Where(p => p.SlotId.EndsWith(".tick", StringComparison.Ordinal)).ToList();
            var coreMax = ticks.Where(p => p.Color.A >= 200).Max(p => p.Width);
            var glowMax = ticks.Where(p => p.Color.A < 200).Max(p => p.Width);
            return glowMax / coreMax;
        }
        Check("ringTape: glowWidth stays a line-width multiplier at every resolution (no double scaling)",
            Math.Abs(GlowRatio(glowPreviewPrims) - 2.0) < 0.05
            && Math.Abs(GlowRatio(glowHiPrims) - 2.0) < 0.05);

        var leftLabelPrims = new List<HudPrim>();
        HudDraw.RingTape(leftLabelPrims, new HudRingTapeSpec
        {
            CenterX = 640, CenterY = 360, RadiusPx = 160, DeflectionPx = 64,
            CurrentAngleDeg = 30, ValueAngleDeg = 180, Value = 0, Glow = false,
            TickStep = 10, LabelStep = 30, MajorTickStep = 30, ShowValue = true,
        });
        Check("ringTape: labels under the fixed value box are hidden",
            !leftLabelPrims.Any(p => p.SlotId.EndsWith(".label", StringComparison.Ordinal) && p.Text == "150")
            && !leftLabelPrims.Any(p => p.SlotId.EndsWith(".label", StringComparison.Ordinal) && p.Text == "0"));

        // Pitch ladder composite: two mirrored RingTape halves, radial inward rungs,
        // emphasis clusters around ±20, labels on both sides at equal heights.
        HudRingTapeSpec LadderHalf(bool leftHalf) => new()
        {
            CenterX = 640, CenterY = 360, RadiusPx = 384, DeflectionPx = 360,
            VisibleStartDeg = leftHalf ? 155 : -25,
            VisibleEndDeg = leftHalf ? 205 : 25,
            CurrentAngleDeg = leftHalf ? 180 : 0,
            AnglePerUnitDeg = leftHalf ? -1 : 1,
            Value = 0, Wrap = 0, Min = -90, Max = 90,
            TickStep = 5, LabelStep = 10, MajorTickStep = 10,
            EmphasisTickStep = 20, EmphasisCount = 4, EmphasisGapDeg = 2.2,
            TickLenPx = 1.7 * 16, MajorTickLenPx = 2.8 * 16, EmphasisTickLenPx = 4.6 * 16,
            TickHorizontal = false, TickDirection = -1, LabelDirection = 1,
            TickLineWidth = 1.2, MajorTickLineWidth = 1.5, EmphasisTickLineWidth = 2.0,
            ShowSpine = false, ShowValue = false, HideCurrentLabel = false, Glow = false,
            Perspective = 0, FarFade = 0, FontSize = 16, LabelFormat = "0",
        };
        var rightLadder = new List<HudPrim>();
        var leftLadder = new List<HudPrim>();
        HudDraw.RingTape(rightLadder, LadderHalf(false));
        HudDraw.RingTape(leftLadder, LadderHalf(true));
        var right20 = rightLadder.FirstOrDefault(p => p.SlotId.EndsWith(".label", StringComparison.Ordinal) && p.Text == "20");
        var left20 = leftLadder.FirstOrDefault(p => p.SlotId.EndsWith(".label", StringComparison.Ordinal) && p.Text == "20");
        var rightM20 = rightLadder.FirstOrDefault(p => p.SlotId.EndsWith(".label", StringComparison.Ordinal) && p.Text == "-20");
        var leftM20 = leftLadder.FirstOrDefault(p => p.SlotId.EndsWith(".label", StringComparison.Ordinal) && p.Text == "-20");
        Check("ringLadder: mirrored halves put same pitch at same height on both sides",
            right20 is not null && left20 is not null && rightM20 is not null && leftM20 is not null
            && Math.Abs(right20.Points[0].Y - left20.Points[0].Y) < 0.05
            && Math.Abs(rightM20.Points[0].Y - leftM20.Points[0].Y) < 0.05
            && right20.Points[0].X > 640 + 100 && left20.Points[0].X < 640 - 100
            && right20.Points[0].Y < 360 && rightM20.Points[0].Y > 360);
        var rightEmphasis = rightLadder.Where(p => p.SlotId.EndsWith(".emphasis", StringComparison.Ordinal)).ToList();
        var leftEmphasis = leftLadder.Where(p => p.SlotId.EndsWith(".emphasis", StringComparison.Ordinal)).ToList();
        var rightLabels = rightLadder.Where(p => p.SlotId.EndsWith(".label", StringComparison.Ordinal)).Select(p => p.Text).ToHashSet();
        Check("ringLadder: ±20 emphasis groups have 4 radial rungs per side; labels 20..-20 visible",
            rightEmphasis.Count == 8 && leftEmphasis.Count == 8
            && new[] { "20", "10", "0", "-10", "-20" }.All(rightLabels.Contains)
            && new[] { "20", "10", "0", "-10", "-20" }.All(leftLadder.Where(p => p.SlotId.EndsWith(".label", StringComparison.Ordinal)).Select(p => p.Text).Contains)
            && rightEmphasis.Any(p => p.Width >= 1.9)
            && rightLadder.Where(p => p.SlotId.EndsWith(".tick", StringComparison.Ordinal)).All(p =>
                Math.Abs(p.Points[0].Y - p.Points[1].Y) > 0.01 || Math.Abs(p.Points[0].X - p.Points[1].X) > 0.01));

        var ringTemplate = HudCustomModuleTemplates.Create("selftest.ring", "verticalRing");
        var ringPreset = HudCustomModuleTemplates.All.FirstOrDefault(t => t.Id == "verticalRing");
        Check("ringTape: editor preset '纵向立体圆环' exists with ringTape part",
            ringPreset?.Name == "纵向立体圆环"
            && ringTemplate.Elements.TryGetValue("ring", out var ringPart)
            && ringPart.Slots["shape"].Text?.Literal == "ringTape"
            && ringPart.Slots["value"].Text?.Expression == ""
            && ringPart.Parameters.GetValueOrDefault("currentAngleDeg") == 30
            && ringPart.Parameters.GetValueOrDefault("valueAngleDeg") == 180
            && ringPart.Parameters.GetValueOrDefault("tickHorizontal") == 1
            && ringPart.Parameters.GetValueOrDefault("tickDirection") == 1
            && Math.Abs(ringPart.Parameters.GetValueOrDefault("deflectionPx")) > 0.01);
        var ringLayout = WtHud.Customization.HudDefaults.CreateLayout();
        ringLayout.Modules["selftest.ring"] = ringTemplate;
        var ringErrors = WtHud.Customization.HudLayoutValidator.Validate(ringLayout);
        Check("ringTape: legacy layout validation accepts ringTape shape",
            ringErrors.All(e => !e.Contains("未知图元") && !e.Contains("selftest.ring")));
        var ringWarnings = new List<string>();
        var ringProject = WtHud.Engine.HudLegacyProjectConverter.Convert(ringLayout, null, null, null, ringWarnings);
        var ringUnit = ringProject.Modules.Modules.GetValueOrDefault("selftest.ring")?.Units.FirstOrDefault();
        Check("ringTape: legacy template converts to 1.0 RingTape unit + placeholder expression",
            ringUnit is { Primitive: HudUnitPrimitive.RingTape }
            && ringUnit.Data.TryGetValue("valueExpression", out var ringExpr) && ringExpr == ""
            && ringUnit.Data.GetValueOrDefault("visibleStartDeg") == "0"
            && ringUnit.Data.GetValueOrDefault("visibleEndDeg") == "360"
            && ringUnit.Data.GetValueOrDefault("currentAngleDeg") == "30"
            && ringUnit.Data.GetValueOrDefault("valueAngleDeg") == "180"
            && ringUnit.Data.GetValueOrDefault("valueOffsetX") == "0"
            && ringUnit.Data.GetValueOrDefault("tickHorizontal") == "true"
            && ringUnit.Data.GetValueOrDefault("tickDirection") == "1"
            && ringUnit.Data.GetValueOrDefault("deflectionPx") == "64"
            && !ringWarnings.Any(w => w.Contains("selftest.ring")));
        var ringBack = WtHud.Engine.HudProjectBridge.ToLegacySet(ringProject, Path.Combine(Path.GetTempPath(), "wthud-ring-selftest"));
        var ringBackModule = ringBack.Layout.Modules.GetValueOrDefault("selftest.ring");
        Check("ringTape: project→editor bridge restores ringTape shape and parameters",
            ringBackModule is not null
            && ringBackModule.Elements.TryGetValue("ring", out var ringBackPart)
            && ringBackPart.Slots["shape"].Text?.Literal == "ringTape"
            && ringBackPart.Parameters.GetValueOrDefault("currentAngleDeg") == 30
            && ringBackPart.Parameters.GetValueOrDefault("visibleEndDeg") == 360
            && ringBackPart.Parameters.GetValueOrDefault("valueAngleDeg") == 180
            && ringBackPart.Parameters.GetValueOrDefault("tickHorizontal") == 1
            && ringBackPart.Parameters.GetValueOrDefault("deflectionPx") == 64);
        var ringProject2 = WtHud.Engine.HudProjectBridge.ProjectFromSet(ringBack);
        var ringUnit2 = ringProject2.Modules.Modules.GetValueOrDefault("selftest.ring")?.Units.FirstOrDefault();
        Check("ringTape: editor save round-trip keeps RingTape unit and data",
            ringUnit2 is { Primitive: HudUnitPrimitive.RingTape }
            && ringUnit2.Data.GetValueOrDefault("currentAngleDeg") == "30"
            && ringUnit2.Data.GetValueOrDefault("visibleEndDeg") == "360"
            && ringUnit2.Data.GetValueOrDefault("valueAngleDeg") == "180"
            && ringUnit2.Data.GetValueOrDefault("tickHorizontal") == "true"
            && ringUnit2.Data.GetValueOrDefault("deflectionPx") == "64");

        // 3D plane arrow preset: cursor-dart primitive available as editor template and convertible both ways.
        var arrowTemplate = HudCustomModuleTemplates.Create("selftest.planeArrow", "planeArrow");
        var arrowPreset = HudCustomModuleTemplates.All.FirstOrDefault(t => t.Id == "planeArrow");
        var arrowLayout = WtHud.Customization.HudDefaults.CreateLayout();
        arrowLayout.Modules["selftest.planeArrow"] = arrowTemplate;
        var arrowErrors = WtHud.Customization.HudLayoutValidator.Validate(arrowLayout);
        var arrowWarnings = new List<string>();
        var arrowProject = WtHud.Engine.HudLegacyProjectConverter.Convert(arrowLayout, null, null, null, arrowWarnings);
        var arrowUnit = arrowProject.Modules.Modules.GetValueOrDefault("selftest.planeArrow")?.Units.FirstOrDefault();
        Check("planeArrow: editor preset '3D 平面箭头（光标形）' exists and converts to 1.0 PlaneArrow unit",
            arrowPreset?.Name == "3D 平面箭头（光标形）"
            && arrowTemplate.Elements.TryGetValue("arrow", out var arrowPart)
            && arrowPart.Slots["shape"].Text?.Literal == "planeArrow"
            && arrowPart.Parameters.GetValueOrDefault("tiltXDeg") == 35
            && arrowPart.Parameters.GetValueOrDefault("distanceDeg") == 4
            && arrowPart.Parameters.GetValueOrDefault("lengthDeg") == 3.2
            && arrowPart.Parameters.GetValueOrDefault("widthDeg") == 1.05
            && arrowPart.Parameters.GetValueOrDefault("notch") == 0.28
            && arrowPart.Parameters.GetValueOrDefault("tiltRollMultiplier") == 1.0
            && arrowErrors.All(e => !e.Contains("未知图元") && !e.Contains("selftest.planeArrow"))
            && arrowUnit is { Primitive: HudUnitPrimitive.PlaneArrow }
            && arrowUnit.Data.GetValueOrDefault("directionExpression") == "0"
            && arrowUnit.Data.GetValueOrDefault("tiltXDeg") == "35"
            && arrowUnit.Data.GetValueOrDefault("distanceDeg") == "4"
            && arrowUnit.Data.GetValueOrDefault("inward") == "false"
            && arrowUnit.Data.GetValueOrDefault("glow") == "true"
            && arrowUnit.Data.GetValueOrDefault("tiltRollMultiplier") == "1"
            && !arrowWarnings.Any(w => w.Contains("selftest.planeArrow")));
        var arrowBack = WtHud.Engine.HudProjectBridge.ToLegacySet(arrowProject, Path.Combine(Path.GetTempPath(), "wthud-arrow-selftest"));
        var arrowBackPart = arrowBack.Layout.Modules.GetValueOrDefault("selftest.planeArrow")?.Elements.GetValueOrDefault("arrow");
        var arrowRound = WtHud.Engine.HudProjectBridge.ProjectFromSet(arrowBack)
            .Modules.Modules.GetValueOrDefault("selftest.planeArrow")?.Units.FirstOrDefault();
        Check("planeArrow: project→editor bridge round-trip keeps shape, tilt, distance and label config",
            arrowBackPart is not null && arrowBackPart.Slots["shape"].Text?.Literal == "planeArrow"
            && arrowBackPart.Parameters.GetValueOrDefault("tiltXDeg") == 35
            && arrowBackPart.Parameters.GetValueOrDefault("distanceDeg") == 4
            && arrowBackPart.Parameters.GetValueOrDefault("labelBackDeg") == 0.35
            && arrowBackPart.Parameters.GetValueOrDefault("tiltRollMultiplier") == 1.0
            && arrowRound is { Primitive: HudUnitPrimitive.PlaneArrow }
            && arrowRound.Data.GetValueOrDefault("distanceDeg") == "4"
            && arrowRound.Data.GetValueOrDefault("labelBackDeg") == "0.35");

        var ladderTemplate = HudCustomModuleTemplates.Create("selftest.ladder", "verticalRingLadder");
        var ladderPreset = HudCustomModuleTemplates.All.FirstOrDefault(t => t.Id == "verticalRingLadder");
        Check("ringLadder: composite preset exists with mirrored left/right RingTape halves",
            ladderPreset?.Name == "纵向圆环俯仰梯"
            && ladderTemplate.Elements.Count == 2
            && ladderTemplate.Elements.TryGetValue("left", out var ladderLeft) && ladderLeft.Slots["shape"].Text?.Literal == "ringTape"
            && ladderTemplate.Elements.TryGetValue("right", out var ladderRight) && ladderRight.Slots["shape"].Text?.Literal == "ringTape"
            && ladderLeft.Slots["value"].Text?.Expression == "pitch"
            && ladderRight.Slots["value"].Text?.Expression == "pitch"
            && ladderLeft.Parameters.GetValueOrDefault("currentAngleDeg") == 180
            && ladderLeft.Parameters.GetValueOrDefault("anglePerUnitDeg") == -1
            && ladderRight.Parameters.GetValueOrDefault("currentAngleDeg") == 0
            && ladderRight.Parameters.GetValueOrDefault("anglePerUnitDeg") == 1
            && ladderRight.Parameters.GetValueOrDefault("visibleStartDeg") == -25
            && ladderRight.Parameters.GetValueOrDefault("visibleEndDeg") == 25
            && ladderLeft.Parameters.GetValueOrDefault("visibleStartDeg") == 155
            && ladderLeft.Parameters.GetValueOrDefault("visibleEndDeg") == 205
            && ladderLeft.Parameters.GetValueOrDefault("tickHorizontal") == 0
            && ladderLeft.Parameters.GetValueOrDefault("tickDirection") == -1
            && ladderLeft.Parameters.GetValueOrDefault("showValue") == 0
            && ladderLeft.Parameters.GetValueOrDefault("showSpine") == 0
            && ladderLeft.Parameters.GetValueOrDefault("emphasisTickStep") == 20
            && ladderLeft.Parameters.GetValueOrDefault("emphasisCount") == 4);
        var ladderLayout = WtHud.Customization.HudDefaults.CreateLayout();
        ladderLayout.Modules["selftest.ladder"] = ladderTemplate;
        var ladderErrors = WtHud.Customization.HudLayoutValidator.Validate(ladderLayout);
        Check("ringLadder: legacy layout validation accepts composite ladder",
            ladderErrors.All(e => !e.Contains("未知图元") && !e.Contains("selftest.ladder")));
        var ladderWarnings = new List<string>();
        var ladderProject = WtHud.Engine.HudLegacyProjectConverter.Convert(ladderLayout, null, null, null, ladderWarnings);
        var ladderUnits = ladderProject.Modules.Modules.GetValueOrDefault("selftest.ladder")?.Units ?? new List<HudUnitRecord>();
        var ladderUnitLeft = ladderUnits.FirstOrDefault(u => u.Id.EndsWith(".left", StringComparison.Ordinal));
        var ladderUnitRight = ladderUnits.FirstOrDefault(u => u.Id.EndsWith(".right", StringComparison.Ordinal));
        Check("ringLadder: converts to two RingTape units sharing pitch, mirrored mapping preserved",
            ladderUnits.Count == 2 && ladderUnitLeft is { Primitive: HudUnitPrimitive.RingTape }
            && ladderUnitRight is { Primitive: HudUnitPrimitive.RingTape }
            && ladderUnitLeft.Data.GetValueOrDefault("valueExpression") == "pitch"
            && ladderUnitRight.Data.GetValueOrDefault("valueExpression") == "pitch"
            && ladderUnitLeft.Data.GetValueOrDefault("currentAngleDeg") == "180"
            && ladderUnitRight.Data.GetValueOrDefault("currentAngleDeg") == "0"
            && ladderUnitLeft.Data.GetValueOrDefault("anglePerUnitDeg") == "-1"
            && ladderUnitRight.Data.GetValueOrDefault("anglePerUnitDeg") == "1"
            && ladderUnitLeft.Data.GetValueOrDefault("tickHorizontal") == "false"
            && ladderUnitLeft.Data.GetValueOrDefault("emphasisCount") == "4"
            && ladderUnitLeft.Data.GetValueOrDefault("emphasisTickStep") == "20"
            && !ladderWarnings.Any(w => w.Contains("selftest.ladder")));
        var ladderBack = WtHud.Engine.HudProjectBridge.ToLegacySet(ladderProject, Path.Combine(Path.GetTempPath(), "wthud-ladder-selftest"));
        var ladderBackModule = ladderBack.Layout.Modules.GetValueOrDefault("selftest.ladder");
        var ladderBackParts = ladderBackModule?.Elements.Values
            .Where(e => e.Slots.TryGetValue("shape", out var sh) && sh.Text?.Literal == "ringTape").ToList() ?? new List<HudElementDef>();
        Check("ringLadder: project→editor bridge restores both halves with emphasis/tick lengths",
            ladderBackParts.Count == 2
            && ladderBackParts.Any(p => p.Parameters.GetValueOrDefault("currentAngleDeg") == 180 && p.Parameters.GetValueOrDefault("anglePerUnitDeg") == -1)
            && ladderBackParts.Any(p => p.Parameters.GetValueOrDefault("currentAngleDeg") == 0 && p.Parameters.GetValueOrDefault("anglePerUnitDeg") == 1)
            && ladderBackParts.All(p => p.Parameters.GetValueOrDefault("emphasisTickLenDeg") == 4.6
                && p.Parameters.GetValueOrDefault("majorTickLineWidth") == 1.5));
        var ladderProject2 = WtHud.Engine.HudProjectBridge.ProjectFromSet(ladderBack);
        var ladderUnits2 = ladderProject2.Modules.Modules.GetValueOrDefault("selftest.ladder")?.Units ?? new List<HudUnitRecord>();
        Check("ringLadder: editor save round-trip keeps two mirrored RingTape units",
            ladderUnits2.Count == 2
            && ladderUnits2.Any(u => u.Data.GetValueOrDefault("anglePerUnitDeg") == "-1" && u.Data.GetValueOrDefault("emphasisTickLenDeg") == "4.6")
            && ladderUnits2.Any(u => u.Data.GetValueOrDefault("anglePerUnitDeg") == "1" && u.Data.GetValueOrDefault("majorTickLineWidth") == "1.5"));

        // Tape tick lengths: explicit tickLenDeg / majorTickLenDeg now drive the drawn ticks
        // (previously the Tape primitive ignored them and always used ratio 4/8 × lineWidth).
        var tapeSpec = new HudTapeSpec
        {
            Value = 0, TickStep = 10, HalfTickCount = 2, MajorEvery = 2, HalfLengthPx = 100,
            CenterX = 640, CenterY = 360, TickLenPx = 20, MajorTickLenPx = 30, LineWidth = 2,
            ShowValueBox = false, ShowTrend = false, FontSize = 12,
        };
        var tapeLenPrims = new List<HudPrim>();
        HudDraw.Tape(tapeLenPrims, tapeSpec);
        var horizontalTicks = tapeLenPrims.Where(p => p.Kind == HudPrimKind.Line && p.SlotId == "").ToList();
        var spans = horizontalTicks.Where(p => Math.Abs(p.Points[0].Y - p.Points[1].Y) < 0.01 && Math.Abs(p.Points[0].X - p.Points[1].X) > 1)
            .Select(p => Math.Abs(p.Points[1].X - p.Points[0].X)).ToList();
        Check("tape: explicit tickLenDeg / majorTickLenDeg change minor and major tick lengths",
            spans.Count >= 4 && spans.Count(s => Math.Abs(s - 40) < 0.01) >= 2 && spans.Count(s => Math.Abs(s - 60) < 0.01) >= 2);

        // Filled surfaces: Filled reaches the renderer for Circle / Box / closed Polyline.
        var fillCtx = new HudPresentationContext { WidthPx = 1280, HeightPx = 720, PxPerDeg = 16, LineWidth = 1.4, FontSize = 14 };
        HudUnit FillUnit(HudUnitPrimitive primitive, Dictionary<string, HudValue> data) => new()
        {
            Id = "selftest.fill." + primitive, Source = "selftest.fill", Primitive = primitive,
            Color = new HudColor(240, 180, 60, 160),
            Data = new Dictionary<string, HudValue>(data, StringComparer.OrdinalIgnoreCase),
        };
        var fillCirclePrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[]
        {
            FillUnit(HudUnitPrimitive.Circle, new() { ["radiusDeg"] = HudValue.FromNumber(3), ["filled"] = HudValue.FromBool(true) }),
        }, fillCtx, fillCirclePrims);
        var fillBoxPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[]
        {
            FillUnit(HudUnitPrimitive.Box, new() { ["halfWidthDeg"] = HudValue.FromNumber(5), ["halfHeightDeg"] = HudValue.FromNumber(2), ["filled"] = HudValue.FromBool(true) }),
        }, fillCtx, fillBoxPrims);
        var fillPolyPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[]
        {
            FillUnit(HudUnitPrimitive.Polyline, new()
            {
                ["points"] = HudValue.FromText("0,0; 4,0; 2,3"), ["closed"] = HudValue.FromBool(true), ["filled"] = HudValue.FromBool(true),
            }),
        }, fillCtx, fillPolyPrims);
        var openPolyPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[]
        {
            FillUnit(HudUnitPrimitive.Polyline, new()
            {
                ["points"] = HudValue.FromText("0,0; 4,0; 2,3"), ["closed"] = HudValue.FromBool(false), ["filled"] = HudValue.FromBool(true),
            }),
        }, fillCtx, openPolyPrims);
        Check("fill: Circle/Box/closed Polyline expose Filled=true; open path is not filled",
            fillCirclePrims.Any(p => p.Kind == HudPrimKind.Circle && p.Filled)
            && fillBoxPrims.Any(p => p.Kind == HudPrimKind.Polyline && p.Filled && p.Closed)
            && fillPolyPrims.Any(p => p.Kind == HudPrimKind.Polyline && p.Filled && p.Closed)
            && openPolyPrims.Any(p => p.Kind == HudPrimKind.Polyline && !p.Filled && !p.Closed)
            && !fillCirclePrims.Any(p => p.Filled && p.Width > 0 && p.Kind != HudPrimKind.Circle));

        // Threshold primitives: hollow Bar fill/zones/thresholds, ArcBand progress, Cross arms.
        HudUnit ThresholdUnit(HudUnitPrimitive primitive, HudColor color, Dictionary<string, HudValue> data,
            HudUnitPlacement? placement = null) => new()
        {
            Id = "selftest.threshold." + primitive, Source = "selftest.threshold", Primitive = primitive,
            Color = color,
            Placement = placement ?? new HudUnitPlacement { Anchor = HudAnchor.Center },
            Data = new Dictionary<string, HudValue>(data, StringComparer.OrdinalIgnoreCase),
        };
        var barPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[]
        {
            ThresholdUnit(HudUnitPrimitive.Bar, new HudColor(240, 180, 60), new()
            {
                ["orientation"] = HudValue.FromText("vertical"),
                ["lengthDeg"] = HudValue.FromNumber(20), ["thicknessDeg"] = HudValue.FromNumber(2),
                ["value"] = HudValue.FromNumber(25), ["min"] = HudValue.FromNumber(0), ["max"] = HudValue.FromNumber(100),
                ["thresholds"] = HudValue.FromText("50:#ff0000:HALF;100::MAX"),
                ["zones"] = HudValue.FromText("0:25:#00ff00:0.2;75:100:#ff0000:0.3"),
                ["ticks"] = HudValue.FromText("0;25;50;75;100"),
                ["showValue"] = HudValue.FromBool(true), ["valueFormat"] = HudValue.FromText("0"),
                ["unit"] = HudValue.FromText("%"), ["valueAt"] = HudValue.FromText("marker"),
            }),
        }, fillCtx, barPrims);
        var barFilled = barPrims.Where(p => p.Kind == HudPrimKind.Polyline && p.Filled && p.Closed).ToList();
        var barOutline = barPrims.Where(p => p.Kind == HudPrimKind.Polyline && !p.Filled && p.Closed).ToList();
        var barFill = barFilled.FirstOrDefault(p => p.Color.A == 255);
        bool barVerticalOk = barFill is not null
            && Math.Abs(barFill.Points.Min(q => q.X) - 624) < 0.01 && Math.Abs(barFill.Points.Max(q => q.X) - 656) < 0.01
            && Math.Abs(barFill.Points.Min(q => q.Y) - 440) < 0.01 && Math.Abs(barFill.Points.Max(q => q.Y) - 520) < 0.01
            && barFilled.Any(p => p.Color.A < 255 && p.Color.G > 200 && Math.Abs(p.Points.Min(q => q.Y) - 440) < 0.01)
            && barFilled.Any(p => p.Color.A < 255 && p.Color.R > 200 && Math.Abs(p.Points.Min(q => q.Y) - 200) < 0.01)
            && barOutline.Count == 1 && barOutline[0].Color.A == 255
            && barPrims.Any(p => p.Kind == HudPrimKind.Line && p.Color.R > 200 && p.Color.G < 40
                && Math.Abs(p.Points[0].Y - 360) < 0.01)
            && barPrims.Any(p => p.Kind == HudPrimKind.Text && p.Text == "HALF" && p.Color.R > 200)
            && barPrims.Any(p => p.Kind == HudPrimKind.Text && p.Text == "25%" && p.Align == HudAlign.Left)
            && barPrims.Any(p => p.Kind == HudPrimKind.Line && p.Width > 1.8 && Math.Abs(p.Points[0].Y - 440) < 0.01);
        Check("bar: vertical hollow track fills 25% from bottom, keeps zones/thresholds/ticks/readout", barVerticalOk);

        var barHData = new Dictionary<string, HudValue>
        {
            ["orientation"] = HudValue.FromText("horizontal"),
            ["lengthDeg"] = HudValue.FromNumber(20), ["thicknessDeg"] = HudValue.FromNumber(1),
            ["value"] = HudValue.FromNumber(30), ["min"] = HudValue.FromNumber(0), ["max"] = HudValue.FromNumber(100),
            ["fillFrom"] = HudValue.FromText("end"), ["showTrack"] = HudValue.FromBool(false),
            ["showValueMarker"] = HudValue.FromBool(false), ["showValue"] = HudValue.FromBool(false),
        };
        var barHPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[]
        {
            ThresholdUnit(HudUnitPrimitive.Bar, new HudColor(120, 220, 150), barHData),
        }, fillCtx, barHPrims);
        var barHFill = barHPrims.FirstOrDefault(p => p.Kind == HudPrimKind.Polyline && p.Filled);
        Check("bar: horizontal fillFrom=end fills from the right and stays hollow when showTrack=false",
            barHPrims.Count == 1 && barHFill is not null
            && Math.Abs(barHFill.Points.Min(q => q.X) - 704) < 0.01 && Math.Abs(barHFill.Points.Max(q => q.X) - 800) < 0.01
            && Math.Abs(barHFill.Points.Min(q => q.Y) - 352) < 0.01 && Math.Abs(barHFill.Points.Max(q => q.Y) - 368) < 0.01);

        var bandPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[]
        {
            ThresholdUnit(HudUnitPrimitive.ArcBand, new HudColor(250, 204, 21), new()
            {
                ["radiusDeg"] = HudValue.FromNumber(10), ["thicknessDeg"] = HudValue.FromNumber(2),
                ["startAngle"] = HudValue.FromNumber(0), ["sweepAngle"] = HudValue.FromNumber(180),
                ["value"] = HudValue.FromNumber(50), ["min"] = HudValue.FromNumber(0), ["max"] = HudValue.FromNumber(100),
                ["thresholds"] = HudValue.FromText("50:#00ff00:MID"), ["ticks"] = HudValue.FromText("0;100"),
                ["showValue"] = HudValue.FromBool(true), ["valueFormat"] = HudValue.FromText("0"),
                ["unit"] = HudValue.FromText("%"),
            }),
        }, fillCtx, bandPrims);
        var bandTrack = bandPrims.FirstOrDefault(p => p.Kind == HudPrimKind.Arc && Math.Abs(p.SweepDeg - 180) < 0.01);
        var bandFill = bandPrims.FirstOrDefault(p => p.Kind == HudPrimKind.Arc && Math.Abs(p.SweepDeg - 90) < 0.01);
        Check("arcBand: track/fill bands are thick Arc prims and radial threshold/value readout exist",
            bandTrack is not null && bandFill is not null
            && Math.Abs(bandTrack.Width - 32) < 0.01 && Math.Abs(bandFill.Width - 32) < 0.01
            && bandTrack.Color.A < 255 && bandFill.Color.R == 250 && bandFill.Color.B == 21
            && bandPrims.Any(p => p.Kind == HudPrimKind.Line && p.Color.G > 200 && p.Color.R < 40
                && Math.Abs(p.Points[0].X - 640) < 0.01 && Math.Abs(p.Points[0].Y - 502.08) < 0.05)
            && bandPrims.Any(p => p.Kind == HudPrimKind.Text && p.Text == "50%" && p.Align == HudAlign.Center)
            && bandPrims.Any(p => p.Kind == HudPrimKind.Text && p.Text == "MID"));

        var crossPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[]
        {
            ThresholdUnit(HudUnitPrimitive.Cross, new HudColor(248, 113, 113), new()
            {
                ["sizeDeg"] = HudValue.FromNumber(2), ["style"] = HudValue.FromText("x"),
                ["gapDeg"] = HudValue.FromNumber(0.5), ["lineWidth"] = HudValue.FromNumber(2),
                ["showRing"] = HudValue.FromBool(true), ["ringRadiusDeg"] = HudValue.FromNumber(3),
            }),
        }, fillCtx, crossPrims);
        var crossLines = crossPrims.Where(p => p.Kind == HudPrimKind.Line).ToList();
        var crossRing = crossPrims.FirstOrDefault(p => p.Kind == HudPrimKind.Circle);
        Check("cross: X = four gapped arms + ring; plus style = axis-aligned arms",
            crossLines.Count == 4 && crossRing is not null && !crossRing.Filled
            && Math.Abs(crossRing.Radius - 48) < 0.01
            && crossLines.All(p => Math.Abs(p.Points[0].X - 640) > 1 || Math.Abs(p.Points[0].Y - 360) > 1)
            && crossLines.Any(p => Math.Abs(p.Points[1].X - 672) < 0.01 && Math.Abs(p.Points[1].Y - 392) < 0.01));

        // Per-part colours (editor "分部件颜色"): complex primitives accept independent keys,
        // all falling back to the unit's main colour when omitted.
        HudUnit ColorUnit(HudUnitPrimitive prim, Dictionary<string, HudValue> data) => new()
        {
            Id = "selftest.color." + prim, Source = "selftest.color", Primitive = prim,
            Color = new HudColor(16, 32, 48),
            Placement = new HudUnitPlacement { Anchor = HudAnchor.Center },
            Data = new Dictionary<string, HudValue>(data, StringComparer.OrdinalIgnoreCase),
        };
        bool IsRgb(HudColor c, byte r, byte g, byte b) => c.R == r && c.G == g && c.B == b && c.A == 255;
        bool IsRgbAnyAlpha(HudColor c, byte r, byte g, byte b) => c.R == r && c.G == g && c.B == b;
        var gColorPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[]
        {
            ColorUnit(HudUnitPrimitive.Gauge, new()
            {
                ["value"] = HudValue.FromNumber(50), ["min"] = HudValue.FromNumber(0), ["max"] = HudValue.FromNumber(100),
                ["ticks"] = HudValue.FromNumber(10), ["radiusDeg"] = HudValue.FromNumber(5),
                ["arcColor"] = HudValue.FromText("#ff0000"), ["tickColor"] = HudValue.FromText("#00ff00"),
                ["needleColor"] = HudValue.FromText("#0000ff"), ["valueColor"] = HudValue.FromText("#ffff00"),
            }),
        }, fillCtx, gColorPrims);
        Check("colors: Gauge arc/ticks/needle/value accept independent colours",
            gColorPrims.Any(p => p.Kind == HudPrimKind.Arc && IsRgb(p.Color, 255, 0, 0))
            && gColorPrims.Any(p => p.Kind == HudPrimKind.Line && IsRgb(p.Color, 0, 255, 0))
            && gColorPrims.Any(p => p.Kind == HudPrimKind.Line && IsRgb(p.Color, 0, 0, 255))
            && gColorPrims.Any(p => p.Kind == HudPrimKind.Text && IsRgb(p.Color, 255, 255, 0)));

        var tapeColorPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[]
        {
            ColorUnit(HudUnitPrimitive.Tape, new()
            {
                ["value"] = HudValue.FromNumber(50), ["min"] = HudValue.FromNumber(0), ["max"] = HudValue.FromNumber(100),
                ["tickStep"] = HudValue.FromNumber(10), ["labelStep"] = HudValue.FromNumber(20),
                ["halfLengthPx"] = HudValue.FromNumber(80), ["halfTickCount"] = HudValue.FromNumber(4),
                ["majorEvery"] = HudValue.FromNumber(2), ["showValueBox"] = HudValue.FromBool(true),
                ["valueText"] = HudValue.FromText("50"), ["showTrend"] = HudValue.FromBool(true),
                ["trendValue"] = HudValue.FromNumber(5), ["trendPxPerUnit"] = HudValue.FromNumber(2),
                ["showPointer"] = HudValue.FromBool(true),
                ["axisColor"] = HudValue.FromText("#ff0000"), ["tickColor"] = HudValue.FromText("#00ff00"),
                ["labelColor"] = HudValue.FromText("#0000ff"), ["valueBoxColor"] = HudValue.FromText("#00ffff"),
                ["valueColor"] = HudValue.FromText("#ffff00"), ["trendColor"] = HudValue.FromText("#ff00ff"),
                ["pointerColor"] = HudValue.FromText("#ffffff"),
            }),
        }, fillCtx, tapeColorPrims);
        Check("colors: Tape axis/tick/label/valueBox/value/trend/pointer accept independent colours",
            tapeColorPrims.Any(p => p.Kind == HudPrimKind.Line && IsRgb(p.Color, 255, 0, 0))
            && tapeColorPrims.Any(p => p.Kind == HudPrimKind.Line && IsRgb(p.Color, 0, 255, 0))
            && tapeColorPrims.Any(p => p.Kind == HudPrimKind.Text && IsRgb(p.Color, 0, 0, 255))
            && tapeColorPrims.Any(p => p.Kind == HudPrimKind.Polyline && !p.Filled && IsRgb(p.Color, 0, 255, 255))
            && tapeColorPrims.Any(p => p.Kind == HudPrimKind.Text && IsRgb(p.Color, 255, 255, 0))
            && tapeColorPrims.Any(p => p.Kind == HudPrimKind.Line && IsRgb(p.Color, 255, 0, 255))
            && tapeColorPrims.Any(p => p.Kind == HudPrimKind.Polyline && p.Filled && IsRgb(p.Color, 255, 255, 255)));

        var arcTapeColorPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[]
        {
            ColorUnit(HudUnitPrimitive.ArcTape, new()
            {
                ["radiusDeg"] = HudValue.FromNumber(10), ["centerAngleDeg"] = HudValue.FromNumber(-90),
                ["sweepAngleDeg"] = HudValue.FromNumber(120), ["anglePerUnitDeg"] = HudValue.FromNumber(4),
                ["value"] = HudValue.FromNumber(50), ["min"] = HudValue.FromNumber(0), ["max"] = HudValue.FromNumber(100),
                ["tickStep"] = HudValue.FromNumber(10), ["labelStep"] = HudValue.FromNumber(20),
                ["majorTickStep"] = HudValue.FromNumber(20), ["showCenterMarker"] = HudValue.FromBool(true),
                ["arcColor"] = HudValue.FromText("#ff0000"), ["tickColor"] = HudValue.FromText("#00ff00"),
                ["majorTickColor"] = HudValue.FromText("#00ffff"), ["labelColor"] = HudValue.FromText("#0000ff"),
                ["valueColor"] = HudValue.FromText("#ffff00"), ["valueBoxColor"] = HudValue.FromText("#ff00ff"),
                ["centerMarkerColor"] = HudValue.FromText("#ffffff"),
            }),
        }, fillCtx, arcTapeColorPrims);
        Check("colors: ArcTape arc/tick/major/label/value/valueBox/caret accept independent colours",
            arcTapeColorPrims.Any(p => p.Kind == HudPrimKind.Arc && IsRgb(p.Color, 255, 0, 0))
            && arcTapeColorPrims.Any(p => p.Kind == HudPrimKind.Line && IsRgb(p.Color, 0, 255, 0))
            && arcTapeColorPrims.Any(p => p.Kind == HudPrimKind.Line && IsRgb(p.Color, 0, 255, 255))
            && arcTapeColorPrims.Any(p => p.Kind == HudPrimKind.Text && IsRgb(p.Color, 0, 0, 255))
            && arcTapeColorPrims.Any(p => p.Kind == HudPrimKind.Text && IsRgb(p.Color, 255, 255, 0))
            && arcTapeColorPrims.Any(p => p.Kind == HudPrimKind.Polyline && !p.Filled && IsRgb(p.Color, 255, 0, 255))
            && arcTapeColorPrims.Any(p => p.Kind == HudPrimKind.Polyline && !p.Filled && IsRgb(p.Color, 255, 255, 255)));

        var ringColorPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[]
        {
            ColorUnit(HudUnitPrimitive.RingTape, new()
            {
                ["radiusDeg"] = HudValue.FromNumber(10), ["deflectionPx"] = HudValue.FromNumber(64),
                ["visibleStartDeg"] = HudValue.FromNumber(0), ["visibleEndDeg"] = HudValue.FromNumber(360),
                ["currentAngleDeg"] = HudValue.FromNumber(30), ["value"] = HudValue.FromNumber(50),
                ["min"] = HudValue.FromNumber(0), ["max"] = HudValue.FromNumber(360),
                ["tickStep"] = HudValue.FromNumber(15), ["labelStep"] = HudValue.FromNumber(45),
                ["majorTickStep"] = HudValue.FromNumber(45), ["emphasisTickStep"] = HudValue.FromNumber(90),
                ["emphasisCount"] = HudValue.FromNumber(1), ["showValue"] = HudValue.FromBool(true),
                ["spineColor"] = HudValue.FromText("#ff0000"), ["tickColor"] = HudValue.FromText("#00ff00"),
                ["majorTickColor"] = HudValue.FromText("#00ffff"), ["emphasisTickColor"] = HudValue.FromText("#ffa500"),
                ["labelColor"] = HudValue.FromText("#0000ff"), ["markerColor"] = HudValue.FromText("#ffffff"),
                ["valueColor"] = HudValue.FromText("#ffff00"), ["valueBoxColor"] = HudValue.FromText("#ff00ff"),
            }),
        }, fillCtx, ringColorPrims);
        Check("colors: RingTape spine/tick/major/emphasis/label/marker/value/valueBox accept independent colours",
            ringColorPrims.Any(p => p.SlotId.EndsWith(".spine") && IsRgbAnyAlpha(p.Color, 255, 0, 0))
            && ringColorPrims.Any(p => p.SlotId.EndsWith(".tick") && IsRgbAnyAlpha(p.Color, 0, 255, 0))
            && ringColorPrims.Any(p => p.SlotId.EndsWith(".tick") && IsRgbAnyAlpha(p.Color, 0, 255, 255))
            && ringColorPrims.Any(p => p.SlotId.EndsWith(".emphasis") && IsRgbAnyAlpha(p.Color, 255, 165, 0))
            && ringColorPrims.Any(p => p.SlotId.EndsWith(".label") && IsRgbAnyAlpha(p.Color, 0, 0, 255))
            && ringColorPrims.Any(p => p.SlotId.EndsWith(".marker") && IsRgbAnyAlpha(p.Color, 255, 255, 255))
            && ringColorPrims.Any(p => p.SlotId.EndsWith(".value") && IsRgbAnyAlpha(p.Color, 255, 255, 0))
            && ringColorPrims.Any(p => p.SlotId.EndsWith(".valuebox") && IsRgbAnyAlpha(p.Color, 255, 0, 255)));

        var arrowColorPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[]
        {
            ColorUnit(HudUnitPrimitive.PlaneArrow, new()
            {
                ["distanceDeg"] = HudValue.FromNumber(0), ["lengthDeg"] = HudValue.FromNumber(3),
                ["widthDeg"] = HudValue.FromNumber(1), ["arrowColor"] = HudValue.FromText("#ff0000"),
                ["labelColor"] = HudValue.FromText("#00ff00"), ["labelText"] = HudValue.FromText("LBL"),
            }),
        }, fillCtx, arrowColorPrims);
        var ringedCrossPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[]
        {
            ColorUnit(HudUnitPrimitive.Cross, new()
            {
                ["sizeDeg"] = HudValue.FromNumber(2), ["showRing"] = HudValue.FromBool(true),
                ["ringColor"] = HudValue.FromText("#00ff00"),
            }),
        }, fillCtx, ringedCrossPrims);
        Check("colors: PlaneArrow arrow/label and Cross arms/ring accept independent colours",
            arrowColorPrims.Any(p => p.Kind == HudPrimKind.Polyline && IsRgb(p.Color, 255, 0, 0))
            && arrowColorPrims.Any(p => p.Kind == HudPrimKind.Text && p.Text == "LBL" && IsRgb(p.Color, 0, 255, 0))
            && ringedCrossPrims.Any(p => p.Kind == HudPrimKind.Line && IsRgb(p.Color, 16, 32, 48))
            && ringedCrossPrims.Any(p => p.Kind == HudPrimKind.Circle && IsRgb(p.Color, 0, 255, 0))
            && HudColorParts.For(HudUnitPrimitive.Tape).Count == 7
            && HudColorParts.For(HudUnitPrimitive.RingTape).Count == 8
            && HudColorParts.For(HudUnitPrimitive.Bar).Count == 7);

        var shapeLayout = WtHud.Customization.HudDefaults.CreateLayout();
        shapeLayout.Modules["test.poly"] = WtHud.Customization.HudCustomModuleTemplates.Create("test.poly", "polyline");
        shapeLayout.Modules["test.tape"] = WtHud.Customization.HudCustomModuleTemplates.Create("test.tape", "tape");
        var shapeErrors = WtHud.Customization.HudLayoutValidator.Validate(shapeLayout);
        Check("custom shapes: polyline and tape accepted",
            shapeErrors.All(e => !e.Contains("未知图元")));

        // Roll scale: the linear roll dial slides with bank while the index stays fixed.
        var rollLayout = WtHud.Customization.HudDefaults.CreateLayout();
        var rollModule = rollLayout.Modules["bankScale"];
        rollModule.Enabled = true;
        rollModule.Offset = new WtHud.Customization.HudOffset(0, -14.9);
        rollModule.Parameters["linear"] = 1;
        rollModule.Parameters["rotateWithBank"] = 1;
        rollModule.Parameters["tickSpanDeg"] = 15;
        rollModule.Parameters["tickEveryDeg"] = 5;
        rollModule.Parameters["labelEveryDeg"] = 15;
        rollModule.Parameters["showPointer"] = 0;
        rollModule.Parameters["showReadout"] = 0;
        // W is part of the roll indicator: its polyline rotation is driven by the bank expression.
        var wModule = WtHud.Customization.HudCustomModuleTemplates.Create("test.w", "polyline");
        wModule.Space = "screen";
        wModule.Anchor = WtHud.Customization.HudAnchor.Center;
        wModule.Offset = new WtHud.Customization.HudOffset(0, -11.0);
        wModule.Slots["rotation"] = new WtHud.Customization.HudSlotDef
        {
            Type = WtHud.Customization.HudSlotType.Text,
            Text = new WtHud.Customization.HudTextSpec { Expression = "bank" },
        };
        rollLayout.Modules["test.w"] = wModule;
        var rollSet = new WtHud.Customization.HudCustomizationSet
        {
            Layout = rollLayout,
            Text = WtHud.Customization.HudDefaults.CreateText(),
            Theme = WtHud.Customization.HudDefaults.CreateTheme(),
            BaseDirectory = Environment.CurrentDirectory,
            EffectiveLayout = rollLayout,
        };
        var rollSnap = new TelemetrySnapshot
        {
            Valid = true, InFlight = true, HeadingDeg = 230, IasKmh = 1050, TasKmh = 1360,
            Mach = 1.1, AltM = 5250, NyG = 1.1, AoaDeg = 0,
        };
        var rollGeo = new HudGeometry(new HudOptions(), new HudCalibration { VerticalFovDeg = 45 })
        {
            Customization = rollSet,
            CustomContext = new WtHud.Customization.HudEvalContext { Snapshot = rollSnap },
        };
        List<HudPrim> RollPrims(double bank)
        {
            var snap = new TelemetrySnapshot
            {
                Valid = true, InFlight = true, HeadingDeg = 230, IasKmh = 1050, TasKmh = 1360,
                Mach = 1.1, AltM = 5250, NyG = 1.1, AoaDeg = 0, PitchDeg = 8, BankDeg = bank,
            };
            rollGeo.CustomContext = new WtHud.Customization.HudEvalContext { Snapshot = snap };
            return rollGeo.Build(snap,
                new AttitudeSolution { PitchDeg = 8, BankDeg = bank, Source = AttitudeSource.Estimated, Confidence = 1 },
                1280, 720);
        }
        static List<double> RollLabelX(List<HudPrim> prims) => prims
            .Where(p => p.ModuleId == "bankScale" && p.Kind == HudPrimKind.Text && p.Text == "15")
            .Select(p => p.Points[0].X).ToList();
        var rollAt0 = RollLabelX(RollPrims(0));
        var rollAt15 = RollLabelX(RollPrims(15));
        var wAt0 = RollPrims(0).First(p => p.ModuleId == "test.w" && p.Kind == HudPrimKind.Polyline);
        var wAt15 = RollPrims(15).First(p => p.ModuleId == "test.w" && p.Kind == HudPrimKind.Polyline);
        Check("roll dial: W polyline rotation follows bank expression",
            Math.Abs(wAt0.Points[0].X - wAt15.Points[0].X) + Math.Abs(wAt0.Points[0].Y - wAt15.Points[0].Y) > 10);
        Check("roll dial: W polyline stays open (no closing diagonal)", !wAt0.Closed && !wAt15.Closed);
        Check("roll dial: bank 15 aligns the 15 mark with the center index",
            rollAt15.Any(x => Math.Abs(x - 640) < 2)
            && rollAt0.Any(x => Math.Abs(x - 400) < 2)
            && rollAt0.Any(x => Math.Abs(x - 880) < 2)
            && rollAt0.All(x => Math.Abs(x - 640) > 100));

        // Historical recording (schema 2 per-sample) parses into telemetry + attitude for replay.
        var replayTmp = Path.Combine(Path.GetTempPath(), "wthud-replay-" + Guid.NewGuid().ToString("N") + ".jsonl");
        try
        {
            File.WriteAllLines(replayTmp, new[]
            {
                "{\"type\":\"meta\",\"schema\":2,\"vehicle\":\"j_11b\"}",
                "{\"type\":\"sample\",\"t\":10.5,\"valid\":true,\"inflight\":true,\"vehicle\":\"j_11b\",\"ias_kmh\":973,\"tas_kmh\":1050,\"mach\":0.87,\"alt_m\":1572,\"vy_ms\":0.5,\"aoa_deg\":-0.3,\"aos_deg\":-0.7,\"ny_g\":0.98,\"roll_rate_dps\":-3,\"hdg_deg\":201.8,\"has_hdg\":true,\"pitch_deg\":-0.17,\"bank_deg\":-0.13,\"att_src\":\"Game\",\"att_conf\":1,\"fuel_kg\":6582,\"fuel0_kg\":9400}",
            });
            var replayFrames = ReplaySource.ReadFrames(replayTmp).ToList();
            Check("replay parser: sample schema yields telemetry + attitude",
                replayFrames.Count == 1 && replayFrames[0].Snap.Valid && replayFrames[0].Snap.InFlight
                && Math.Abs(replayFrames[0].Snap.IasKmh - 973) < 0.01
                && Math.Abs(replayFrames[0].Snap.AltM - 1572) < 0.01
                && Math.Abs(replayFrames[0].Att.BankDeg + 0.13) < 0.01
                && replayFrames[0].Att.Source == AttitudeSource.Game);
        }
        finally
        {
            if (File.Exists(replayTmp)) File.Delete(replayTmp);
        }

        // 2-digit heading labels at 349.5 deg must show 34 / 35 / 36, never a wrapped "00".
        var headLayout = WtHud.Customization.HudDefaults.CreateLayout();
        var headModule = headLayout.Modules["heading"];
        headModule.Enabled = true;
        headModule.Parameters["labelEveryDeg"] = 10;
        headModule.Parameters["tickEveryDeg"] = 5;
        headModule.Parameters["showValue"] = 0;
        headModule.Parameters["showCurrentMark"] = 0;
        headModule.Parameters["spanDeg"] = 14;
        headModule.Parameters["pixelsPer10Deg"] = 10;
        var headSet = new WtHud.Customization.HudCustomizationSet
        {
            Layout = headLayout,
            Text = WtHud.Customization.HudDefaults.CreateText(),
            Theme = WtHud.Customization.HudDefaults.CreateTheme(),
            BaseDirectory = Environment.CurrentDirectory,
            EffectiveLayout = headLayout,
        };
        var headSnap = new TelemetrySnapshot { Valid = true, InFlight = true, HeadingDeg = 349.5, AltM = 5000, IasKmh = 900 };
        var headGeo = new HudGeometry(new HudOptions(), new HudCalibration { VerticalFovDeg = 45 })
        {
            Customization = headSet,
            CustomContext = new WtHud.Customization.HudEvalContext { Snapshot = headSnap },
        };
        var headPrims = headGeo.Build(headSnap,
            new AttitudeSolution { PitchDeg = 8, BankDeg = 0, Source = AttitudeSource.Estimated, Confidence = 1 }, 1280, 720);
        var headLabels = headPrims.Where(p => p.ModuleId == "heading" && p.Kind == HudPrimKind.Text)
            .Select(p => p.Text).ToList();
        Check("heading 349.5 shows 34/35/36 (no 00 wrap)",
            headLabels.Contains("34") && headLabels.Contains("35") && headLabels.Contains("36")
            && !headLabels.Contains("00"));

        // New 1.0 project format: old package auto-converts into layout/modules/color, and a
        // layout reference to a missing module only warns + skips (never fails validation).
        var projectDir = Path.Combine(Path.GetTempPath(), "wthud-project-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(projectDir);
        var oldProjectLayout = new HudLayoutFile
        {
            Modules =
            {
                ["heading"] = new HudModuleDef
                {
                    Id = "heading", Kind = HudModuleKind.ScaleTape, Group = "top.center",
                    Offset = new HudOffset(0, -3.3), Order = 100,
                    Parameters = new Dictionary<string, double> { ["labelEveryDeg"] = 10, ["tickEveryDeg"] = 5 },
                },
                ["demo.text"] = new HudModuleDef
                {
                    Id = "demo.text", Kind = HudModuleKind.Custom, Group = "middle.center", Space = "screen",
                    Anchor = HudAnchor.TopLeft, Order = 301,
                    Parameters = new Dictionary<string, double> { ["fontSize"] = 20, ["xDeg"] = 1, ["yDeg"] = 2 },
                    Slots =
                    {
                        ["shape"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Literal = "text" } },
                        ["value"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Expression = "\"G\" + fmt(ny,1)" } },
                    },
                    Visibility = new HudVisibilitySpec { Default = false, Expression = "inflight" },
                },
                ["demo.w"] = new HudModuleDef
                {
                    Id = "demo.w", Kind = HudModuleKind.Custom, Group = "middle.center", Space = "screen",
                    Anchor = HudAnchor.Center, Order = 302,
                    Parameters = new Dictionary<string, double> { ["xDeg"] = -0.3, ["yDeg"] = -13.5, ["lineWidth"] = 2.6 },
                    Slots =
                    {
                        ["shape"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Literal = "polyline" } },
                        ["points"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Literal = "-5.2,0; 0,2.4; 5.2,0" } },
                        ["rotation"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Expression = "bank" } },
                    },
                },
            },
        };
        File.WriteAllText(Path.Combine(projectDir, HudProjectFiles.LegacyLayoutFileName),
            System.Text.Json.JsonSerializer.Serialize(oldProjectLayout, HudProjectFiles.JsonOptions));
        File.WriteAllText(Path.Combine(projectDir, "hud-theme.json"),
            System.Text.Json.JsonSerializer.Serialize(new HudThemeFile
            {
                Themes = { ["default"] = new HudThemeTokens { FontFamily = "Consolas", FontSize = 16 } },
            }, HudProjectFiles.JsonOptions));
        File.WriteAllText(Path.Combine(projectDir, "hud-text.json"),
            System.Text.Json.JsonSerializer.Serialize(new HudTextFile { Texts = { ["demo.label"] = "TEXT" } }, HudProjectFiles.JsonOptions));
        var convertedProject = HudProjectStore.Load(projectDir, persistConverted: true);
        bool convertedFiles = File.Exists(Path.Combine(projectDir, HudProjectFiles.ModulesFileName))
            && File.Exists(Path.Combine(projectDir, HudProjectFiles.ColorFileName))
            && File.Exists(Path.Combine(projectDir, HudProjectFiles.LegacyBackupDirectory, "hud-layout.json"));
        Check("engine project: legacy package converts into layout/modules/color",
            convertedProject.ConvertedFromLegacy
            && HudProjectStore.IsNewPackage(projectDir)
            && convertedProject.Layout.Kind == HudProjectFiles.LayoutKind
            && convertedProject.Layout.SchemaVersion == 2
            && convertedProject.Modules.Modules["heading"].Kind == HudModuleKinds.Feature
            && Math.Abs(convertedProject.Modules.Modules["heading"].Parameters["labelEveryDeg"] - 10) < 1e-9
            && convertedProject.Modules.Modules["demo.text"].Units.Count == 1
            && convertedProject.Modules.Modules["demo.text"].Units[0].Data["textExpression"].Contains("fmt(ny,1)")
            && convertedProject.Modules.Modules["demo.text"].Units[0].Data["visibleExpression"] == "inflight"
            && convertedProject.Modules.Modules["demo.w"].Units[0].Primitive == HudUnitPrimitive.Polyline
            && convertedProject.Modules.Modules["demo.w"].Units[0].Data["rotationExpression"] == "bank"
            && convertedFiles
            && File.ReadAllText(Path.Combine(projectDir, HudProjectFiles.LayoutFileName)).Contains("\"wthud\"")
            && File.ReadAllText(Path.Combine(projectDir, HudProjectFiles.ModulesFileName)).Contains("\"format\": \"modules\"")
            && File.ReadAllText(Path.Combine(projectDir, HudProjectFiles.ColorFileName)).Contains("\"format\": \"color\"")
            && !File.ReadAllText(Path.Combine(projectDir, HudProjectFiles.ColorFileName)).Contains("demo.label")
            && convertedProject.Modules.Texts.TryGetValue("demo.label", out var movedText) && movedText == "TEXT"
            && convertedProject.Modules.SchemaVersion == HudModulesFile.CurrentSchemaVersion
            && HudProjectStore.Validate(convertedProject).Count == 0);
        // Remove one referenced module; loading must warn + skip, never error.
        var modulesPath = Path.Combine(projectDir, HudProjectFiles.ModulesFileName);
        HudModulesFile modulesDoc;
        using (var shellDoc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(modulesPath)))
        {
            var payload = shellDoc.RootElement.TryGetProperty("wthud", out var shell)
                ? shell.GetProperty("data") : shellDoc.RootElement;
            modulesDoc = System.Text.Json.JsonSerializer.Deserialize<HudModulesFile>(payload.GetRawText(), HudProjectFiles.JsonOptions)!;
        }
        modulesDoc.Modules.Remove("heading");
        File.WriteAllText(modulesPath, System.Text.Json.JsonSerializer.Serialize(modulesDoc, HudProjectFiles.JsonOptions));
        var partialProject = HudProjectStore.Load(projectDir, persistConverted: false);
        Check("engine project: missing module warns and is ignored (no error)",
            partialProject.MissingModules.Contains("heading")
            && partialProject.Warnings.Any(w => w.Contains("不存在") && w.Contains("heading"))
            && partialProject.ResolvePlacements().All(p => p.Module != "heading")
            && partialProject.Layout.Placements.Any(p => p.Module == "heading")
            && HudProjectStore.Validate(partialProject).Count == 0);

        // Editor bridge: new project -> legacy editor model -> new project; saves use the three
        // files and old packages auto-convert on load.
        var bridgeDir = Path.Combine(Path.GetTempPath(), "wthud-bridge-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(bridgeDir);
        File.WriteAllText(Path.Combine(bridgeDir, HudProjectFiles.LegacyLayoutFileName),
            System.Text.Json.JsonSerializer.Serialize(oldProjectLayout, HudProjectFiles.JsonOptions));
        File.WriteAllText(Path.Combine(bridgeDir, "hud-theme.json"),
            System.Text.Json.JsonSerializer.Serialize(new HudThemeFile
            {
                Themes = { ["default"] = new HudThemeTokens { FontFamily = "Consolas", FontSize = 16 } },
            }, HudProjectFiles.JsonOptions));
        File.WriteAllText(Path.Combine(bridgeDir, "hud-text.json"),
            System.Text.Json.JsonSerializer.Serialize(new HudTextFile { Texts = { ["demo.label"] = "TEXT" } }, HudProjectFiles.JsonOptions));
        var bridgeSet = HudProjectBridge.LoadEditorSet(bridgeDir);
        bridgeSet.Layout.Modules["heading"].Parameters["labelEveryDeg"] = 12;
        bridgeSet.UiScale = 0.65;
        bridgeSet.Layout.Modules["demo.w"].Aim = new HudAimOverride { Offset = new HudOffset(1, 2), Scale = 1.2 };
        var bridgeSaveError = bridgeSet.SaveAll();
        var bridgeReloaded = HudProjectStore.Load(bridgeDir, persistConverted: false);
        var reloadedAim = bridgeReloaded.Layout.Placements.First(p => p.Id == "demo.w").Aim;
        Check("engine project: editor bridge round-trips through legacy model",
            bridgeSaveError is null
            && bridgeSet.ProjectMode
            && bridgeSet.Layout.Modules.ContainsKey("demo.w")
            && Math.Abs(bridgeReloaded.Modules.Modules["heading"].Parameters["labelEveryDeg"] - 12) < 1e-9
            && bridgeReloaded.Modules.Modules["demo.w"].Units[0].Data["rotationExpression"] == "bank"
            && File.Exists(Path.Combine(bridgeDir, HudProjectFiles.LayoutFileName))
            && File.Exists(Path.Combine(bridgeDir, HudProjectFiles.ModulesFileName))
            && File.Exists(Path.Combine(bridgeDir, HudProjectFiles.ColorFileName))
            && !File.Exists(Path.Combine(bridgeDir, "hud-theme.json"))
            && !File.Exists(Path.Combine(bridgeDir, "hud-text.json"))
            && !File.Exists(Path.Combine(bridgeDir, HudProjectFiles.LegacyLayoutFileName))
            && HudProjectStore.Validate(bridgeReloaded).Count == 0);

        // Single-file package: one .wthudpkg keeps layout + modules (with texts) + color.
        var packagePath = Path.Combine(bridgeDir, "demo" + HudProjectFiles.PackageExtension);
        HudProjectStore.SavePackage(HudProjectBridge.ProjectFromSet(bridgeSet), packagePath);
        var packageProject = HudProjectStore.LoadPackage(packagePath);
        Check("engine project: single-file .wthudpkg package round-trips",
            File.ReadAllText(packagePath).Contains("\"format\": \"package\"")
            && packageProject.Layout.Placements.Count == bridgeReloaded.Layout.Placements.Count
            && packageProject.Modules.Modules.ContainsKey("demo.w")
            && packageProject.Modules.Texts.TryGetValue("demo.label", out var packageText) && packageText == "TEXT"
            && HudProjectStore.Validate(packageProject).Count == 0
            && HudProjectStore.DetectFileKind(packagePath) == "package"
            && HudProjectStore.DetectFileKind(Path.Combine(bridgeDir, HudProjectFiles.LayoutFileName)) == "layout"
            && HudProjectStore.DetectFileKind(Path.Combine(bridgeDir, HudProjectFiles.ModulesFileName)) == "modules"
            && HudProjectStore.DetectFileKind(Path.Combine(bridgeDir, HudProjectFiles.ColorFileName)) == "color"
            && HudProjectBridge.ToLegacySet(new HudProject { Modules = bridgeReloaded.Modules }, bridgeDir)
                .Layout.Modules.ContainsKey("demo.w"));
        var customNamePath = Path.Combine(bridgeDir, "布局1.hudlayout");
        HudProjectStore.SaveLayoutFile(customNamePath, bridgeReloaded.Layout);
        Check("engine project: custom base name + dedicated suffix identifies layout",
            HudProjectStore.DetectFileKind(customNamePath) == "layout"
            && HudProjectStore.LoadLayoutFile(customNamePath)?.Placements.Count == bridgeReloaded.Layout.Placements.Count);

        // Target pitch ladder pivots on the fixed nose datum: the nose-ref bars must not be
        // dragged by rung bbox changes, and rung spacing must stay linear with pitch.
        List<HudUnit> LadderUnits(double pitch, double bank)
        {
            var list = new List<HudUnit>();
            new EngineAttitudeFeature
            {
                PitchDeg = pitch, BankDeg = bank, AttAlpha = 1.0, RollCoupling = 0.0,
                CenterOffsetXDeg = 0, CenterOffsetYDeg = 4.8,
                BaseCenterYDeg = 1.235 - 4.8,
                TargetStyle = true, GeometryScale = 3.6, TargetLineWidth = 3.6,
                ShowHorizon = false, ShowNoseRef = true, MaxRungDeg = 30, RungClipDeg = 6.5,
                LadderStepDeg = 5, PresentationFontSize = 16,
                Color = new HudColor(60, 255, 110, 255),
            }.Collect(new HudFeatureContext { Snapshot = new TelemetrySnapshot { Valid = true }, Config = new HudConfig(), PxPerDeg = 16 }, list);
            return list;
        }
        double UnitY(List<HudUnit> units, string id) => units.First(u => u.Id == id).Placement.OffsetYDeg;
        var ladder2 = LadderUnits(2, 0);
        var ladder8 = LadderUnits(8, 0);
        var ladder10 = LadderUnits(10, 0);
        var ladderBank = LadderUnits(8, 15);
        var noseY = UnitY(ladder8, "engine.attitude.noseRef.l");
        var rung5At2 = UnitY(ladder2, "engine.attitude.ladder.5.0");
        var rung5At8 = UnitY(ladder8, "engine.attitude.ladder.5.0");
        Check("engine: target pitch ladder pivots on fixed nose datum (no bbox jump)",
            Math.Abs(UnitY(ladder2, "engine.attitude.noseRef.l") - noseY) < 1e-9
            && Math.Abs(UnitY(ladder10, "engine.attitude.noseRef.l") - noseY) < 1e-9
            && Math.Abs(UnitY(ladderBank, "engine.attitude.noseRef.l") - noseY) < 1e-9
            && Math.Abs((rung5At8 - rung5At2) - 6.0 * 3.6) < 1e-6
            && Math.Abs(UnitY(ladder8, "engine.attitude.ladder.10.0") - (noseY - 2.0 * 3.6)) < 1e-6);

        // A-10 deceleron airbrake follows the key, shows steady "AIR BRAKE", never transit/blink.
        var a10Options = new HudOptions
        {
            DeceleronAirbrake = true,
            AirbrakeSteadyText = "AIR BRAKE",
            AirbrakeDeployed = true,
            AirbrakeTransitActive = false,
        };
        var a10State = BuildRuntimeState(a10Options);
        Check("A-10 deceleron: key state -> steady AIR BRAKE, no transit",
            a10State.AirbrakeOut && !a10State.AirbrakeTransit
            && a10State.AirbrakeSteadyText == "AIR BRAKE" && a10State.AirbrakeTransitText == "");
        var abTransit = BuildRuntimeState(new HudOptions
        {
            AirbrakeTransitActive = true,
            AirbrakeTransitText = "AIR BRAKE OUT",
            AirbrakeSteadyText = "AIRBRAKE",
        });
        Check("airbrake transit: direction text and transit flag reach runtime variables",
            abTransit.AirbrakeTransit && !abTransit.AirbrakeOut
            && abTransit.AirbrakeTransitText == "AIR BRAKE OUT");

        // Runtime variables bridge alert/nav state into custom-module expressions.
        var runtimeState = new WtHud.Customization.HudRuntimeState
        {
            Overspeed = true,
            GearDown = true,
            NavFriendly = "AF 4.2km",
            NoticeWarn = true,
            Notice = "TEST",
            AirbrakeSteadyText = "AIR BRAKE",
            AirbrakeTransitText = "AIR BRAKE OUT",
        };
        var runtimeVars = WtHud.Customization.HudRuntimeVariables.Create(
            WtHud.Customization.HudClockVariables.Create(), runtimeState);
        var runtimeCtx = new WtHud.Customization.HudEvalContext
        {
            Snapshot = new TelemetrySnapshot { Valid = true },
            Variables = runtimeVars,
        };
        bool RuntimeVisible(string expr) => WtHud.Customization.HudVisibilityResolver.Resolve(
            new WtHud.Customization.HudVisibilitySpec { Expression = expr }, runtimeCtx);
        Check("runtime variables: alert/nav flags drive custom visibility",
            RuntimeVisible("alert_overspeed && gear_down && len(nav_friendly) > 0")
            && !RuntimeVisible("alert_stall")
            && WtHud.Customization.HudTextResolver.Resolve(
                new WtHud.Customization.HudTextSpec { Expression = "nav_friendly" }, runtimeCtx) == "AF 4.2km"
            && WtHud.Customization.HudTextResolver.Resolve(
                new WtHud.Customization.HudTextSpec { Expression = "airbrake_text" }, runtimeCtx) == "AIR BRAKE"
            && WtHud.Customization.HudTextResolver.Resolve(
                new WtHud.Customization.HudTextSpec { Expression = "airbrake_transit_text" }, runtimeCtx) == "AIR BRAKE OUT");

        List<HudUnit> LadderClipUnits(double pitch, bool aim = false)
        {
            var list = new List<HudUnit>();
            var originY = aim ? 9.8 : 4.8;
            new EngineAttitudeFeature
            {
                PitchDeg = pitch, BankDeg = 0, AttAlpha = 1.0, RollCoupling = 0.0,
                CenterOffsetXDeg = 0, CenterOffsetYDeg = originY,
                BaseCenterYDeg = 1.235 - 4.8,
                TargetStyle = true, GeometryScale = 3.6, TargetLineWidth = 3.6,
                ShowHorizon = false, ShowNoseRef = true, MaxRungDeg = 90, RungClipDeg = 6.5,
                LadderStepDeg = 5, PresentationFontSize = 16,
                NoseRefInnerDeg = 3.5, NoseRefOuterDeg = 5.1,
                ClipTopYDeg = -15.87, ClipBottomYDeg = 18.37,
                Color = new HudColor(60, 255, 110, 255),
            }.Collect(new HudFeatureContext
            {
                Snapshot = new TelemetrySnapshot { Valid = true }, Config = new HudConfig(), PxPerDeg = 16,
            }, list);
            return list;
        }
        var clip0 = LadderClipUnits(0);
        var clip8 = LadderClipUnits(8);
        var clip88 = LadderClipUnits(88);
        var clipAim0 = LadderClipUnits(0, aim: true);
        var ladderLineUnits = clip8.Where(u => u.Primitive == HudUnitPrimitive.Line
            && u.Id.StartsWith("engine.attitude.ladder.", StringComparison.Ordinal)).ToList();
        Check("engine: target ladder clips to the red band and covers up to 90 degrees",
            !clip0.Any(u => u.Id.StartsWith("engine.attitude.ladder.", StringComparison.Ordinal))
            && clip8.Any(u => u.Id == "engine.attitude.ladder.10.0")
            && clip8.Any(u => u.Id == "engine.attitude.ladder.5.0")
            && clip88.Any(u => u.Id == "engine.attitude.ladder.90.0")
            && clip88.Any(u => u.Id == "engine.attitude.ladder.85.0")
            && ladderLineUnits.Count > 0
            && ladderLineUnits.All(u => u.Placement.OffsetYDeg >= -15.87 - 1e-6
                && u.Placement.OffsetYDeg <= 18.37 + 1e-6
                && u.Placement.OffsetYDeg + u.Data["dyDeg"].AsNumber() >= -15.87 - 1e-6
                && u.Placement.OffsetYDeg + u.Data["dyDeg"].AsNumber() <= 18.37 + 1e-6)
            && clipAim0.Any(u => u.Id == "engine.attitude.ladder.5.0"));

        var fuelState = new WtHud.Customization.HudRuntimeState
        {
            FuelTimeSeconds = 1439,
            FuelTimeText = "23:59",
        };
        var fuelVars = WtHud.Customization.HudRuntimeVariables.Create(
            WtHud.Customization.HudClockVariables.Create(), fuelState);
        var fuelCtx = new WtHud.Customization.HudEvalContext
        {
            Snapshot = new TelemetrySnapshot { Valid = true, FuelKg = 6300, Fuel0Kg = 9400, AoaDeg = 5.2, IasKmh = 934 },
            Variables = fuelVars,
        };
        Check("runtime variables: fuel clock exposes fuel time, fraction, AoA and IAS",
            Math.Abs(fuelCtx.Variables["fuel_time"].AsNumber() - 1439) < 1e-9
            && fuelCtx.Variables["fuel_time_text"].AsText() == "23:59"
            && WtHud.Customization.HudTextResolver.Resolve(
                new WtHud.Customization.HudTextSpec { Expression = "fuel_time_text" }, fuelCtx) == "23:59"
            && WtHud.Customization.HudTextResolver.Resolve(
                new WtHud.Customization.HudTextSpec { Expression = "if(fuel0 > 0, fuel / fuel0 * 100, 0)" }, fuelCtx)
                .StartsWith("67", StringComparison.Ordinal));

        var featureDefaults = new HudFeatureFile();
        var mfdEnginePage = WtHud.UI.Mfd.MfdPages.Build().First(p => p.Key == "engine");
        Check("engine: shared feature switches match feature file and MFD quick subset",
            HudFeatureSwitches.All.Count == 12
            && HudFeatureSwitches.All.All(s => featureDefaults.Features.ContainsKey(s.Id))
            && HudFeatureSwitches.Quick.Count() == 6
            && mfdEnginePage.Items.Count == 8);

        var featureFile = new HudFeatureFile();
        featureFile.Set("tapes", true);
        featureFile.Set("formation", false);
        var parsedFeatures = HudFeatureFile.FromJson(featureFile.ToJson());
        Check("engine: feature file round-trip",
            parsedFeatures.IsEnabled("tapes")
            && !parsedFeatures.IsEnabled("formation")
            && parsedFeatures.IsEnabled("legacyEngine")
            && parsedFeatures.SchemaVersion == 1);

        var metadataDocument = HudUnitDocument.FromUnits(formationUnits);
        metadataDocument.Name = "test package";
        metadataDocument.Author = "selftest";
        metadataDocument.Version = "2.0";
        var metadataRoundTrip = HudUnitDocument.FromJson(metadataDocument.ToJson());
        Check("engine: unit document metadata round-trip",
            metadataRoundTrip is { Name: "test package", Author: "selftest", Version: "2.0" });

        var unitDocument = HudUnitDocument.FromUnits(formationUnits);
        var roundTrip = HudUnitDocument.FromJson(unitDocument.ToJson());
        Check("engine: unit document JSON round-trip",
            roundTrip is { SchemaVersion: 1 }
            && roundTrip.Units.Count == formationUnits.Count
            && roundTrip.Units[0].Id == formationUnits[0].Id
            && roundTrip.Units[0].Children.Count == formationUnits[0].Children.Count);

        var adaptedLayout = HudLegacyModuleAdapter.AdaptAll(HudDefaults.CreateLayout());
        var adaptedSpeed = adaptedLayout.FirstOrDefault(u => u.Id == "speedTape");
        var adaptedAlt = adaptedLayout.FirstOrDefault(u => u.Id == "altTape");
        Check("engine: legacy adapter maps known screen placements and slot data",
            adaptedSpeed is not null && adaptedSpeed.Placement.Anchor == HudAnchor.MiddleLeft
            && adaptedAlt is not null && adaptedAlt.Placement.Anchor == HudAnchor.MiddleRight
            && adaptedSpeed.Data.ContainsKey("slot.value.expression")
            && adaptedSpeed.Text.Length > 0);

        var legacyUnits = HudLegacyModuleAdapter.AdaptAll(HudDefaults.CreateLayout());
        Check("engine: legacy layout modules adapt to units",
            legacyUnits.Count > 0
            && legacyUnits.Any(u => u.Id == "speedTape" && u.Primitive == HudUnitPrimitive.Tape)
            && legacyUnits.Any(u => u.Id == "pitchLadder" && u.Primitive == HudUnitPrimitive.Group));

        // ---- 1.0 telemetry field exposure: /state + /indicators, source suffix, catalog ----
        var fieldSnap = TelemetryParser.Parse("""
        {"valid":true,"M":0.87,"IAS, km/h":912,"throttle 1, %":95,"throttle 2, %":97,
         "RPM 1":12000,"RPM 2":12100,"thrust 1, kgs":100,"thrust 2, kgs":150,
         "gear, %":100,"flaps, %":20,"airbrake, %":0,"aileron, %":-3,
         "Mfuel, kg":5000,"Mfuel0, kg":9000,"water temp 1, C":90}
        """, """
        {"valid":true,"army":"tank","type":"j_16","compass":270,"mach":0.86,
         "gears":1.0,"gears1":0.0,"flaps":0.2,"flaps1":0.2,"airbrake_indicator":0.25,
         "throttle":0.95,"throttle1":0.96,"throttle2":0.97,
         "g_meter":1.1,"g_meter_max":6.5,"g_meter_min":-1.2,"blister3":1,
         "ammo_counter1":50,"ammo_counter2":-1,"wing_sweep_lever":"40",
         "speed":250,"rpm":12000,"rpm1":12100,"altitude_hour":3520,"vario":12.4,
         "fuel":5000,"crew_total":3,"stabilizer":1}
        """, TimeSpan.Zero, DateTime.UtcNow);
        bool F(string name, out HudValue val) => HudFields.TryGet(name, fieldSnap, out val);
        Check("fields: /state and /indicators share a base name with .state / .indicators suffix",
            F("mach.state", out var fsMachState) && Math.Abs(fsMachState.AsNumber() - 0.87) < 1e-9
            && F("mach.indicators", out var fsMachInd) && Math.Abs(fsMachInd.AsNumber() - 0.86) < 1e-9);
        Check("fields: indicator ratios normalised to % (gear/flaps/airbrake/throttle)",
            F("gear.indicators", out var fsGear) && Math.Abs(fsGear.AsNumber() - 100) < 1e-9
            && F("flaps.indicators", out var fsFlaps) && Math.Abs(fsFlaps.AsNumber() - 20) < 1e-9
            && F("airbrake.indicators", out var fsBrake) && Math.Abs(fsBrake.AsNumber() - 25) < 1e-9
            && F("throttle1.indicators", out var fsThrInd) && Math.Abs(fsThrInd.AsNumber() - 96) < 1e-9
            && F("throttle1.state", out var fsThrState) && Math.Abs(fsThrState.AsNumber() - 95) < 1e-9);
        Check("fields: engine families & aggregates from /state",
            F("throttleMax", out var fsThrMax) && Math.Abs(fsThrMax.AsNumber() - 97) < 1e-9
            && F("rpmMax", out var fsRpmMax) && Math.Abs(fsRpmMax.AsNumber() - 12100) < 1e-9
            && F("thrustTotal", out var fsThrust) && Math.Abs(fsThrust.AsNumber() - 250) < 1e-9
            && F("engineCount", out var fsEng) && Math.Abs(fsEng.AsNumber() - 2) < 1e-9
            && F("waterTemp1.state", out var fsWater) && Math.Abs(fsWater.AsNumber() - 90) < 1e-9);
        Check("fields: G meter, lamps, ammo, wing sweep, surface deflection",
            F("gMeterMax.indicators", out var fsGmax) && Math.Abs(fsGmax.AsNumber() - 6.5) < 1e-9
            && F("blister3.indicators", out var fsBlist) && Math.Abs(fsBlist.AsNumber() - 1) < 1e-9
            && F("ammo1.indicators", out var fsAmmo1) && Math.Abs(fsAmmo1.AsNumber() - 50) < 1e-9
            && F("ammo2.indicators", out var fsAmmo2) && fsAmmo2.Kind == HudValueKind.Missing
            && F("wingSweep.indicators", out var fsSweep) && Math.Abs(fsSweep.AsNumber() - 40) < 1e-9
            && F("aileron.state", out var fsAil) && Math.Abs(fsAil.AsNumber() + 3) < 1e-9);
        Check("fields: army and ground-only fields are filtered from the workbench catalog",
            !HudFields.Names.Contains("army") && !HudFields.Names.Contains("crew_total")
            && !HudFields.Names.Contains("stabilizer") && !HudFieldCatalog.ByName.ContainsKey("army")
            && HudFieldCatalog.ByName.Values.All(f => !f.Raw.Contains("crew_") && !f.Raw.Contains("stabilizer")));
        Check("fields: catalog and expression map are in sync",
            HudFields.Names.Count >= 200
            && HudFields.Names.All(n => HudFieldCatalog.ByName.ContainsKey(n))
            && HudFieldCatalog.Fields.All(f => HudFields.Contains(f.Name))
            && HudFieldCatalog.Fields.Select(f => f.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()
                == HudFieldCatalog.Fields.Count);
        var dottedCtx = new HudEvalContext { Snapshot = fieldSnap };
        double dottedVal = HudExpression.Compile("mach.state * 100 + mach.indicators * 100").Evaluate(dottedCtx).AsNumber();
        Check("fields: dotted identifiers compile and evaluate", Math.Abs(dottedVal - 173) < 1e-6);
        var badDottedThrew = false;
        try { HudExpression.Compile("mach.nope + 1"); }
        catch (HudExpressionException) { badDottedThrew = true; }
        Check("fields: unknown dotted suffix is rejected", badDottedThrew);
        Check("fields: legacy names stay compatible",
            F("mach", out var fsLegacyMach) && Math.Abs(fsLegacyMach.AsNumber() - 0.87) < 1e-9
            && F("gear", out var fsLegacyGear) && Math.Abs(fsLegacyGear.AsNumber() - 100) < 1e-9
            && F("ias", out var fsLegacyIas) && Math.Abs(fsLegacyIas.AsNumber() - 912) < 1e-9);

        // ---- map_obj point_of_interest -> poiX / poiY / poiValid ----
        var poiMapJson = """
        [{"type":"aircraft","color":"#faC81E","icon":"Player","x":0.390121,"y":0.59871,"dx":0.952,"dy":-0.306},
         {"type":"point_of_interest","color":"#fa0C00","color[]":[250,12,0],"blink":0,"icon":"point_of_interest","icon_bg":"none","x":0.540877,"y":0.5965},
         {"type":"bombing_point","color":"#fa0C00","icon":"bombing_point","x":0.427345,"y":0.506830}]
        """;
        Check("map: point_of_interest parsed from map_obj array",
            PoiMarkers.TryParseMapObj(poiMapJson, out var poiParsed)
            && Math.Abs(poiParsed.X - 0.540877) < 1e-9 && Math.Abs(poiParsed.Y - 0.5965) < 1e-9);
        Check("map: red bombing_point / enemy-like objects are not treated as POI",
            !PoiMarkers.TryParseMapObj("""[{"type":"bombing_point","color":"#fa0C00","icon":"bombing_point","x":0.4,"y":0.5}]""", out _)
            && !PoiMarkers.TryParseMapObj("""[{"type":"aircraft","color":"#fa0C00","icon":"Fighter","x":0.4,"y":0.5}]""", out _)
            && !PoiMarkers.TryParseMapObj("", out _));
        var poiSnap = fieldSnap.WithPoi(0.540877, 0.5965);
        Check("fields: POI coordinates exposed as poiX / poiY / poiValid",
            HudFields.TryGet("poiX", poiSnap, out var fsPoiX) && Math.Abs(fsPoiX.AsNumber() - 0.540877) < 1e-9
            && HudFields.TryGet("poiY", poiSnap, out var fsPoiY) && Math.Abs(fsPoiY.AsNumber() - 0.5965) < 1e-9
            && HudFields.TryGet("poiValid", poiSnap, out var fsPoiOk) && fsPoiOk.AsBool()
            && HudFieldCatalog.ByName.TryGetValue("poiX", out var poiInfo)
            && poiInfo.Raw == "/map_obj.json point_of_interest.x" && poiInfo.Group == "map");
        Check("fields: POI coordinates are Missing/false without point_of_interest",
            F("poiX", out var fsNoPoiX) && fsNoPoiX.Kind == HudValueKind.Missing
            && F("poiY", out var fsNoPoiY) && fsNoPoiY.Kind == HudValueKind.Missing
            && F("poiValid", out var fsNoPoiOk) && !fsNoPoiOk.AsBool());

        // ---- optional offline-map module feed -> terrainElevation / terrainAgl / agl / aglSource ----
        var terrainSnap = fieldSnap.WithTerrain(1606.7, 3153.3, "air_afghan");
        var aglCtx = new HudEvalContext { Snapshot = terrainSnap };
        Check("fields: terrainElevation / terrainAgl / agl / aglSource from module feed",
            HudFields.TryGet("terrainElevation", terrainSnap, out var fsTerr) && Math.Abs(fsTerr.AsNumber() - 1606.7) < 1e-9
            && HudFields.TryGet("terrainAgl", terrainSnap, out var fsTagl) && Math.Abs(fsTagl.AsNumber() - 3153.3) < 1e-9
            && HudFields.TryGet("agl", terrainSnap, out var fsAgl) && Math.Abs(fsAgl.AsNumber() - 3153.3) < 1e-9
            && HudFields.TryGet("aglSource", terrainSnap, out var fsAglSrc) && fsAglSrc.AsText() == "terrain"
            && Math.Abs(HudExpression.Compile("agl").Evaluate(aglCtx).AsNumber() - 3153.3) < 1e-9);
        Check("fields: real radio altitude wins over terrain AGL; no terrain -> agl Missing",
            HudFields.TryGet("agl", fieldSnap, out var fsNoAgl) && fsNoAgl.Kind == HudValueKind.Missing
            && HudFields.TryGet("aglSource", fieldSnap, out var fsNoSrc) && fsNoSrc.Kind == HudValueKind.Missing
            && HudFields.TryGet("terrainAgl", fieldSnap, out var fsNoTerr) && fsNoTerr.Kind == HudValueKind.Missing
            && new TelemetrySnapshot { Valid = true, RadioAltM = 1000, TerrainElevationM = 1600, TerrainAglM = 2000 }
                is var mixed && HudFields.TryGet("agl", mixed, out var fsMixAgl) && Math.Abs(fsMixAgl.AsNumber() - 1000) < 1e-9
                && HudFields.TryGet("aglSource", mixed, out var fsMixSrc) && fsMixSrc.AsText() == "radio");
        var aglCfg = new HudConfig();
        Check("terrain AGL is used only as effective-AGL fallback (radio priority kept)",
            WtHud.Program.EffectiveRadioAltM(terrainSnap, aglCfg) is double effTerrain && Math.Abs(effTerrain - 3153.3) < 0.01
            && WtHud.Program.EffectiveRadioAltM(new TelemetrySnapshot { Valid = true, RadioAltM = 1000, TerrainAglM = 2000 }, aglCfg)
                is double effRadio && Math.Abs(effRadio - 1000) < 0.01
            && WtHud.Program.EffectiveRadioAltM(fieldSnap, aglCfg) is null);
        var feedParsed = AglFeedReader.ParseSample("""
        {"schema":1,"valid":true,"updatedUtc":"2026-12-22T12:00:17.0182777Z","mapId":"air_afghan",
         "aircraft":"f_16c_block_52_aesa","x":0.466594,"y":0.753252,"heightM":1540,
         "terrainElevationM":1537.9,"terrainAglM":2.1,"radioAltM":null,"source":"terrain",
         "infoSig":"map_min=-1;grid_size=10","afSig":"af:1,2,3,4;bp:5,6"}
        """);
        Check("offline-map feed: camelCase sample parsed; invalid feed rejected",
            feedParsed is { Valid: true } fp && fp.MapId == "air_afghan" && fp.Aircraft == "f_16c_block_52_aesa"
            && fp.TerrainElevationM is double fe && Math.Abs(fe - 1537.9) < 1e-9
            && fp.TerrainAglM is double fa && Math.Abs(fa - 2.1) < 1e-9
            && fp.X is double fx && Math.Abs(fx - 0.466594) < 1e-9
            && fp.Y is double fy && Math.Abs(fy - 0.753252) < 1e-9
            && fp.InfoSignature == "map_min=-1;grid_size=10"
            && fp.AirfieldSignature == "af:1,2,3,4;bp:5,6"
            && AglFeedReader.ParseSample("""{"valid":false,"updatedUtc":"2026-12-22T12:00:17Z"}""") is { Valid: false });

        // ---- single effective AGL data flow: radio → 400 ms hold → terrain, consumed by alerts/fields ----
        var aglFlow = new EffectiveAglResolver();
        var a0 = aglFlow.Resolve(1000, 800, "mig_23ml", 1000, true);
        var a1 = aglFlow.Resolve(null, 800, "mig_23ml", 1399, true);   // 399 ms after last radio: still held
        var a2 = aglFlow.Resolve(null, 800, "mig_23ml", 1401, true);   // 401 ms: terrain takes over
        var a3 = aglFlow.Resolve(null, 800, "mig_23ml", 1500, true);
        var a4 = aglFlow.Resolve(950, 800, "mig_23ml", 1600, true);    // radio back
        var a5 = aglFlow.Resolve(null, 800, "f_16c_block_52_aesa", 1650, true); // vehicle switch: no hold leak
        var a6 = aglFlow.Resolve(null, 800, "f_16c_block_52_aesa", 1700, false); // invalid frame resets
        var a7 = aglFlow.Resolve(null, 800, "f_16c_block_52_aesa", 1750, true);
        bool SameAgl((double? ValueM, string? Source) r, double v, string s)
            => r.ValueM is double rv && Math.Abs(rv - v) < 0.01 && r.Source == s;
        Check("effective AGL resolver: radio priority, 400 ms hold, terrain fallback, vehicle reset",
            SameAgl(a0, 1000, "radio") && SameAgl(a1, 1000, "radio") && SameAgl(a2, 800, "terrain")
            && SameAgl(a3, 800, "terrain") && SameAgl(a4, 950, "radio") && SameAgl(a5, 800, "terrain")
            && a6.ValueM is null && a6.Source is null && SameAgl(a7, 800, "terrain"));
        // Invalid terrain samples: negative AGL (wrong map) must never become radar height / PULL UP.
        var feedNegative = AglFeedReader.ParseSample("""
        {"schema":1,"valid":true,"updatedUtc":"2026-12-25T05:10:00Z","mapId":"air_afghan",
         "aircraft":"j_35","x":0.44,"y":0.14,"heightM":617,"terrainElevationM":2651,
         "terrainAglM":-2034,"radioAltM":null,"source":"terrain"}
        """);
        var aglNeg = new EffectiveAglResolver();
        var neg1 = aglNeg.Resolve(-200, 800, "j_35", 2000, true);       // negative radio ignored -> terrain
        var neg2 = aglNeg.Resolve(-200, -2045, "j_35", 2100, true);     // both negative -> Missing
        Check("negative terrain AGL rejected: feed invalid, resolver falls back/Missing, no PULL UP",
            feedNegative is { Valid: false }
            && SameAgl(neg1, 800, "terrain") && neg2.ValueM is null && neg2.Source is null
            && !WtHud.Program.PullUpShouldAlert(new TelemetrySnapshot { Valid = true, InFlight = true, EffectiveAglM = -2034, VyMs = -10 }, 5.0)
            && WtHud.Program.EffectiveRadioAltM(new TelemetrySnapshot { Valid = true, RadioAltM = -5, TerrainAglM = -2045 }, aglCfg) is null);
        var effSnap = new TelemetrySnapshot
        {
            Valid = true, InFlight = true, RadioAltM = null, TerrainElevationM = 1600, TerrainAglM = 800,
            EffectiveAglM = 1000, AglSource = "radio",
        };
        Check("fields: single effective AGL variable feeds agl/aglSource/EffectiveRadioAltM",
            HudFields.TryGet("agl", effSnap, out var fsEffAgl) && Math.Abs(fsEffAgl.AsNumber() - 1000) < 1e-9
            && HudFields.TryGet("aglSource", effSnap, out var fsEffSrc) && fsEffSrc.AsText() == "radio"
            && WtHud.Program.EffectiveRadioAltM(effSnap, aglCfg) is double effVal && Math.Abs(effVal - 1000) < 0.01);
        var terrainAglSnap = new TelemetrySnapshot { Valid = true, InFlight = true, EffectiveAglM = 80, AglSource = "terrain", VyMs = -20 };
        var radioAglSnap = new TelemetrySnapshot { Valid = true, InFlight = true, EffectiveAglM = 80, AglSource = "radio", VyMs = -20 };
        Check("alerts: PULL UP reads effective AGL with same thresholds; SINK RATE is high-sink only",
            WtHud.Program.PullUpShouldAlert(terrainAglSnap, 5.0) && WtHud.Program.PullUpShouldAlert(radioAglSnap, 5.0)
            && !WtHud.Program.PullUpShouldAlert(new TelemetrySnapshot { Valid = true, InFlight = true, EffectiveAglM = 1200, VyMs = -20 }, 5.0)
            && !WtHud.Program.PullUpShouldAlert(new TelemetrySnapshot { Valid = true, InFlight = true, EffectiveAglM = 80, VyMs = -5 }, 5.0)
            && !WtHud.Program.PullUpShouldAlert(new TelemetrySnapshot { Valid = true, InFlight = true, VyMs = -50 }, 5.0)
            && WtHud.Program.SinkRateShouldAlert(new TelemetrySnapshot { Valid = true, InFlight = true, AltM = 5000, VyMs = -50 }, 40)
            && !WtHud.Program.SinkRateShouldAlert(new TelemetrySnapshot { Valid = true, InFlight = true, AltM = 100, VyMs = -30 }, 40)
            && !WtHud.Program.SinkRateShouldAlert(new TelemetrySnapshot { Valid = true, InFlight = false, AltM = 100, VyMs = -50 }, 40));

        // ---- layout1 classic parity: PULL UP font = old 0.72*px base (theme×DPI), and aim animation ----
        var l1Ctx = new HudFeatureContext { Snapshot = new TelemetrySnapshot { Valid = true }, Config = new HudConfig(), PxPerDeg = 48 };
        var l1StatusUnits = new List<HudUnit>();
        new EngineStatusFeature { PullUpAlert = true, SinkRateAlert = true, ForceTransitVisible = true }
            .Collect(l1Ctx, l1StatusUnits);
        bool FontScaleIs(List<HudUnit> us, string id, double expected) =>
            us.FirstOrDefault(u => u.Id == id) is { } u && u.Data.TryGetValue("fontScale", out var fv)
            && Math.Abs(fv.AsNumber() - expected) < 1e-6;
        Check("layout1: PULL UP / SINK RATE font uses old classic 0.72 base, not theme×1.0",
            FontScaleIs(l1StatusUnits, "engine.status.pullup.text", 0.72)
            && FontScaleIs(l1StatusUnits, "engine.status.sinkrate.text", 0.72));

        var l1TapeStatic = new List<HudUnit>();
        new EngineLegacyTapeFeature { ShowSpeed = true, ShowAltitude = true, Blend = 0 }
            .Collect(new HudFeatureContext { Snapshot = new TelemetrySnapshot { Valid = true }, Config = new HudConfig(), PxPerDeg = 16 }, l1TapeStatic);
        var l1TapeAim = new List<HudUnit>();
        new EngineLegacyTapeFeature
        {
            ShowSpeed = true, ShowAltitude = true, Blend = 1,
            AimSpeedOffsetDeg = 19.0, AimAltOffsetDeg = 19.0,
        }.Collect(new HudFeatureContext { Snapshot = new TelemetrySnapshot { Valid = true }, Config = new HudConfig(), PxPerDeg = 16 }, l1TapeAim);
        double L1AxisX(List<HudUnit> us, string id) => us.First(u => u.Id == id).Placement.OffsetXDeg;
        Check("layout1: aim blend moves speed/alt tapes outward 12° → 19°",
            Math.Abs(L1AxisX(l1TapeStatic, "engine.speed.axis") + 12.0) < 0.01
            && Math.Abs(L1AxisX(l1TapeAim, "engine.speed.axis") + 19.0) < 0.01
            && Math.Abs(L1AxisX(l1TapeStatic, "engine.alt.axis") - 12.0) < 0.01
            && Math.Abs(L1AxisX(l1TapeAim, "engine.alt.axis") - 19.0) < 0.01);

        var l1BankStatic = new List<HudUnit>();
        new EngineBankScaleFeature { AttAlpha = 1, Blend = 0 }
            .Collect(new HudFeatureContext { Snapshot = new TelemetrySnapshot { Valid = true }, Config = new HudConfig(), PxPerDeg = 16 }, l1BankStatic);
        var l1BankAim = new List<HudUnit>();
        new EngineBankScaleFeature { AttAlpha = 1, Blend = 1, AimRadiusDeg = 17.2, AimCenterUpDeg = 0.5 }
            .Collect(new HudFeatureContext { Snapshot = new TelemetrySnapshot { Valid = true }, Config = new HudConfig(), PxPerDeg = 16 }, l1BankAim);
        var bankTick0 = l1BankStatic.First(u => u.Id == "engine.bankScale.tick.90"); // a = 0 → top tick
        var bankTick1 = l1BankAim.First(u => u.Id == "engine.bankScale.tick.90");
        Check("layout1: aim blend grows bank scale 8.6° → 17.2° and lifts it 0.5°",
            Math.Abs(bankTick0.Placement.OffsetYDeg + 8.6) < 0.01
            && Math.Abs(bankTick1.Placement.OffsetYDeg + 17.2 + 0.5) < 0.01);

        // layout1 aim drop: ladder rungs, horizon bars and the two nose-ref bars (the short
        // "two horizontal bars") must all move down by aimDropDeg together; previously the
        // nose-ref bars were left fixed while the ladder dropped 5°.
        List<HudUnit> L1Attitude(bool showLadder, bool showHorizon, bool showNoseRef, double aimDrop)
        {
            var us = new List<HudUnit>();
            new EngineAttitudeFeature
            {
                PitchDeg = 8, BankDeg = 24, RollCoupling = 1, AttAlpha = 1,
                ShowLadder = showLadder, ShowHorizon = showHorizon, ShowNoseRef = showNoseRef,
                LadderAimOffsetYDeg = aimDrop,
            }.Collect(new HudFeatureContext
            {
                Snapshot = new TelemetrySnapshot { Valid = true }, Config = new HudConfig(), PxPerDeg = 16,
            }, us);
            return us;
        }
        double L1Y(List<HudUnit> us, string id) => us.First(u => u.Id == id).Placement.OffsetYDeg;
        var l1AttStatic = L1Attitude(true, false, true, 0);
        var l1AttAim = L1Attitude(true, false, true, 5.0);
        bool noseRefMoves = Math.Abs(L1Y(l1AttAim, "engine.attitude.noseRef.0.0.0")
                                     - L1Y(l1AttStatic, "engine.attitude.noseRef.0.0.0") - 5.0) < 0.01
                            && Math.Abs(L1Y(l1AttAim, "engine.attitude.noseRef.0.1.0")
                                     - L1Y(l1AttStatic, "engine.attitude.noseRef.0.1.0") - 5.0) < 0.01;
        bool ladderMoves = Math.Abs(L1Y(l1AttAim, "engine.attitude.ladder.5.0.0")
                                    - L1Y(l1AttStatic, "engine.attitude.ladder.5.0.0") - 5.0) < 0.01;
        var l1HorStatic = L1Attitude(false, true, false, 0);
        var l1HorAim = L1Attitude(false, true, false, 5.0);
        bool horizonMoves = Math.Abs(L1Y(l1HorAim, "engine.attitude.horizon.0.0.0")
                                     - L1Y(l1HorStatic, "engine.attitude.horizon.0.0.0") - 5.0) < 0.01;
        Check("layout1 aim: nose-ref two bars drop with ladder rungs and horizon (5°)",
            noseRefMoves && ladderMoves && horizonMoves);

        // ---- new-game custom view switches: third/cockpit/nose toggles are like podViewEnabled ----
        Check("view switches: defaults keep old cycle and allow skipping cockpit/nose/third",
            new HudConfig() is { ViewThirdEnabled: true, ViewCockpitEnabled: true, ViewNoseEnabled: true, HideInThird: false }
            && PodViewState.Next(third, false, true, 1, true, false, true) == nose
            && PodViewState.Next(nose, false, true, 1, true, false, true) == third
            && PodViewState.Next(cockpit, false, true, 1, true, true, false) == third
            && PodViewState.Next(nose, false, true, 1, false, true, true) == cockpit
            && PodViewState.Next(seeker, true, true, 1, false, true, true) == pod1
            && PodViewState.Next(pod1, true, true, 1, false, false, true) == nose
            && PodViewState.Next(nose, true, false, 1, false, false, true) == pod1);
        Check("view switches: normalize leaves a disabled view for the next allowed one",
            PodViewState.Normalize(cockpit, false, true, 1, true, false, true) == nose
            && PodViewState.Normalize(third, false, true, 1, false, true, true) == cockpit
            && PodViewState.Normalize(seeker, false, true, 1, false, true, true) == cockpit
            && PodViewState.Normalize(nose, false, true, 1, true, true, false) == third
            && PodViewState.Normalize(seeker, false, true, 1, false, false, false) == third
            && PodViewState.Next(third, false, false, 1, false, false, false) == third);
        Check("view switches: disabling a classic view falls back to another HUD view, not pod/seeker",
            PodViewState.Normalize(third, true, true, 2, false, true, false) == cockpit
            && PodViewState.Normalize(nose, true, true, 2, true, true, false) == third
            && PodViewState.Normalize(cockpit, true, true, 2, true, false, false) == third
            && PodViewState.Normalize(third, true, false, 2, false, true, false) == cockpit);
        Check("view switches: direct third key inert when third is disabled",
            PodViewState.JumpThird(cockpit, false) == cockpit && PodViewState.JumpThird(third, false) == third
            && PodViewState.JumpThird(cockpit, true) == third
            && PodViewState.ApplyPodTps(cockpit, true, false, false, true, false) == cockpit);
        Check("view hide: hideInThird hides only third-person; cockpit/nose/pod unchanged",
            PodViewState.HidesHud(third, false, false) == false
            && PodViewState.HidesHud(third, false, false, true) == true
            && PodViewState.HidesHud(cockpit, true, false, true) == true
            && PodViewState.HidesHud(cockpit, false, false, true) == false
            && PodViewState.HidesHud(nose, false, true, false) == true
            && PodViewState.HidesHud(seeker, false, false, false) == true);
        Check("roll coupling auto is view-based: cockpit/nose on, third/pod off; on/off unchanged",
            Math.Abs(WtHud.Program.RollCouplingFor(new HudConfig { RollCouplingMode = "auto" }, cockpit) - 1.0) < 1e-9
            && Math.Abs(WtHud.Program.RollCouplingFor(new HudConfig { RollCouplingMode = "auto" }, nose) - 1.0) < 1e-9
            && Math.Abs(WtHud.Program.RollCouplingFor(new HudConfig { RollCouplingMode = "auto" }, third)) < 1e-9
            && Math.Abs(WtHud.Program.RollCouplingFor(new HudConfig { RollCouplingMode = "auto" }, pod1)) < 1e-9
            && Math.Abs(WtHud.Program.RollCouplingFor(new HudConfig { RollCouplingMode = "auto" }, seeker)) < 1e-9
            && Math.Abs(WtHud.Program.RollCouplingFor(new HudConfig { RollCouplingMode = "on" }, third) - 1.0) < 1e-9
            && Math.Abs(WtHud.Program.RollCouplingFor(new HudConfig { RollCouplingMode = "off" }, cockpit)) < 1e-9
            && Math.Abs(WtHud.Program.RollCouplingFor(new HudConfig { RollCouplingMode = "manual", RollCoupling = 0.35 }, cockpit) - 0.35) < 1e-9);

        Check("perf: hudFps defaults to 30 and caps idle loop; aim transition keeps >=60 Hz",
            new HudConfig().HudFps == 30
            && Math.Abs(WtHud.Program.HudFrameBudget(new HudConfig(), false) - 1.0 / 30.0) < 1e-9
            && Math.Abs(WtHud.Program.HudFrameBudget(new HudConfig { HudFps = 20 }, false) - 1.0 / 20.0) < 1e-9
            && Math.Abs(WtHud.Program.HudFrameBudget(new HudConfig { HudFps = 20 }, true) - 1.0 / 60.0) < 1e-9
            && Math.Abs(WtHud.Program.HudFrameBudget(new HudConfig { HudFps = 60 }, true) - 1.0 / 60.0) < 1e-9
            && Math.Abs(WtHud.Program.HudFrameBudget(new HudConfig { HudFps = 5 }, false) - 1.0 / 10.0) < 1e-9);

        Check("defaults: pitch sign auto (0), sink-rate threshold 250 m/s, bingo fuel 60 s",
            new HudConfig().PitchSign == 0
            && Math.Abs(new HudConfig().SinkRateMs - 250) < 1e-9
            && Math.Abs(new HudConfig().BingoFuelSeconds - 60) < 1e-9);

        WtHud.Program.ResetAimStateForTest();
        var aimResetProbe = WtHud.Program.AimResetStateForTest;
        Check("reset: F5 aim reset clears aim latch/preview, suppresses held RMB aim until release and snaps zoom blend",
            !aimResetProbe.Latched && aimResetProbe.Suppressed && !aimResetProbe.Preview && aimResetProbe.Pending);

        // 1.0.1: the aim-preview listener used `using var` handles that were disposed when
        // StartListening returned; WaitAny threw ObjectDisposedException in a tight loop and
        // burned a full core for the whole overlay session. Handles must stay alive, and a
        // second StartListening call must not spawn another listener.
        WtHud.Customization.HudAimPreviewSignal.StartListening(_ => { });
        WtHud.Customization.HudAimPreviewSignal.StartListening(_ => { });
        Thread.Sleep(60);
        Check("aim preview listener handles stay alive and listener is idempotent (no ObjectDisposedException spin)",
            WtHud.Customization.HudAimPreviewSignal.ListenerCount == 1
            && WtHud.Customization.HudAimPreviewSignal.ListenerHandlesAlive);

        // ---- layout1 POI direction indicator: relative bearing from map coords + vertical line ----
        Check("poi bearing: north/east/south/west and heading-relative (0 = nose on POI)",
            WtHud.Program.PoiRelativeBearingDeg(0.5, 0.5, 0.5, 0.4, 0) is double pbn && Math.Abs(pbn) < 0.01
            && WtHud.Program.PoiRelativeBearingDeg(0.5, 0.5, 0.6, 0.5, 0) is double pbe && Math.Abs(pbe - 90) < 0.01
            && WtHud.Program.PoiRelativeBearingDeg(0.5, 0.5, 0.5, 0.6, 0) is double pbs && Math.Abs(Math.Abs(pbs) - 180) < 0.01
            && WtHud.Program.PoiRelativeBearingDeg(0.5, 0.5, 0.4, 0.5, 0) is double pbw && Math.Abs(pbw + 90) < 0.01
            && WtHud.Program.PoiRelativeBearingDeg(0.5, 0.5, 0.6, 0.5, 90) is double pba && Math.Abs(pba) < 0.01
            && WtHud.Program.PoiRelativeBearingDeg(0.5, 0.5, 0.5, 0.4, 30) is double pbr && Math.Abs(pbr + 30) < 0.01
            && WtHud.Program.PoiRelativeBearingDeg(0.5, 0.5, 0.5, 0.5, 0) is null
            && WtHud.Program.PoiRelativeBearingDeg(0.5, 0.5, 0.6, 0.5, 0, 20000, 10000) is double pbas
            && Math.Abs(pbas - Math.Atan2(0.1 * 20000, 0) * 180 / Math.PI) < 0.01);
        var poiLineCtx = new HudFeatureContext { Snapshot = new TelemetrySnapshot { Valid = true }, Config = new HudConfig(), PxPerDeg = 16 };
        var poiZero = new List<HudUnit>();
        new EnginePoiIndicatorFeature { RelativeBearingDeg = 0 }.Collect(poiLineCtx, poiZero);
        var poiRight = new List<HudUnit>();
        new EnginePoiIndicatorFeature { RelativeBearingDeg = 12 }.Collect(poiLineCtx, poiRight);
        var poiClamped = new List<HudUnit>();
        new EnginePoiIndicatorFeature { RelativeBearingDeg = 50 }.Collect(poiLineCtx, poiClamped);
        var poiNone = new List<HudUnit>();
        new EnginePoiIndicatorFeature { RelativeBearingDeg = null }.Collect(poiLineCtx, poiNone);
        var poiLine0 = poiZero.First(u => u.Id == "engine.poiIndicator.line");
        var poiArrow50 = poiClamped.First(u => u.Id == "engine.poiIndicator.arrow");
        Check("layout1 POI indicator: vertical line at bearing; 0 = centre, off-range clamps + arrow, no POI = hidden",
            Math.Abs(poiLine0.Placement.OffsetXDeg) < 0.01
            && Math.Abs(poiLine0.Placement.OffsetYDeg + 5.5) < 0.01
            && poiLine0.Data.TryGetValue("dyDeg", out var poiDy) && Math.Abs(poiDy.AsNumber() - 11.0) < 0.01
            && poiRight.First(u => u.Id == "engine.poiIndicator.line").Placement.OffsetXDeg is double prx && Math.Abs(prx - 12.0) < 0.01
            && !poiRight.Any(u => u.Id == "engine.poiIndicator.arrow")
            && poiClamped.First(u => u.Id == "engine.poiIndicator.line").Placement.OffsetXDeg is double pcx && Math.Abs(pcx - 35.0) < 0.01
            && poiClamped.Any(u => u.Id == "engine.poiIndicator.arrow")
            && poiArrow50.Placement.OffsetXDeg is double pax && Math.Abs(pax - 35.0) < 0.01
            && Math.Abs(poiArrow50.Placement.OffsetYDeg + 6.3) < 0.01
            && poiNone.Count == 0);

        // ---- layout1 edge RETURN: centred text must align with its centred box (was left-aligned) ----
        var navEdgeUnits = new List<HudUnit>();
        new EngineNavigationFeature { EdgeWarning = true, ForceTransitVisible = true, EdgeArrow = "↗" }
            .Collect(new HudFeatureContext { Snapshot = new TelemetrySnapshot { Valid = true }, Config = new HudConfig(), PxPerDeg = 16 }, navEdgeUnits);
        var edgeText = navEdgeUnits.First(u => u.Id == "engine.nav.edge.text");
        var edgeBox = navEdgeUnits.First(u => u.Id == "engine.nav.edge.box");
        Check("layout1 edge RETURN: text align=center and shares the centred box position",
            edgeText.Data.TryGetValue("align", out var edgeAlign) && edgeAlign.AsText() == "center"
            && Math.Abs(edgeText.Placement.OffsetXDeg - edgeBox.Placement.OffsetXDeg) < 1e-9
            && Math.Abs(edgeText.Placement.OffsetYDeg - edgeBox.Placement.OffsetYDeg) < 1e-9);

        // ---- layout1 enemy airfield readout: must actually be emitted by the engine nav feature ----
        var navEnemyCtx = new HudFeatureContext { Snapshot = new TelemetrySnapshot { Valid = true }, Config = new HudConfig(), PxPerDeg = 16 };
        var navEnemyUnits = new List<HudUnit>();
        new EngineNavigationFeature { FriendlyText = "AF ↘ 4.0km", EnemyText = "AF! ↗ 8.0km", Unit1Text = "U1", NowTicks = 0 }
            .Collect(navEnemyCtx, navEnemyUnits);
        var nf = navEnemyUnits.First(u => u.Id == "engine.nav.friendly");
        var ne = navEnemyUnits.FirstOrDefault(u => u.Id == "engine.nav.enemy.text");
        var nu = navEnemyUnits.FirstOrDefault(u => u.Text == "U1");
        Check("layout1 enemy airfield: amber left-aligned text below friendly; nav units keep their row",
            ne is not null && ne.Text == "AF! ↗ 8.0km" && ne.Source == "navEnemy"
            && ne.Data.TryGetValue("align", out var neAlign) && neAlign.AsText() == "left"
            && Math.Abs(ne.Placement.OffsetXDeg - nf.Placement.OffsetXDeg) < 1e-9
            && Math.Abs(ne.Placement.OffsetYDeg - nf.Placement.OffsetYDeg - 1.55) < 1e-9
            && nu is not null && Math.Abs(nu.Placement.OffsetYDeg - ne.Placement.OffsetYDeg - 1.55) < 1e-9);
        var navAlert = new List<HudUnit>();
        new EngineNavigationFeature { EnemyText = "AF! ↗ 8.0km", EnemyAirfieldAlert = true, NowTicks = 0 }
            .Collect(navEnemyCtx, navAlert);
        var navAlertText = navAlert.FirstOrDefault(u => u.Id == "engine.nav.enemy.text");
        var navAlertBox = navAlert.FirstOrDefault(u => u.Id == "engine.nav.enemy.box");
        var navAlertOff = new List<HudUnit>();
        new EngineNavigationFeature { EnemyText = "AF! ↗ 8.0km", EnemyAirfieldAlert = true, NowTicks = 300 }
            .Collect(navEnemyCtx, navAlertOff);
        Check("layout1 enemy airfield alert: blinking boxed text, centred in box; hidden phase emits no enemy unit",
            navAlertText is not null && navAlertBox is not null
            && navAlertText.Data.TryGetValue("align", out var naAlign) && naAlign.AsText() == "center"
            && Math.Abs(navAlertText.Placement.OffsetXDeg - navAlertBox.Placement.OffsetXDeg) < 1e-9
            && Math.Abs(navAlertText.Placement.OffsetYDeg - navAlertBox.Placement.OffsetYDeg) < 1e-9
            && !navAlertOff.Any(u => u.Id == "engine.nav.enemy.text" || u.Id == "engine.nav.enemy.box"));

        // ---- optional incremental MFD: merge bindings/actions, then exercise the map-selection action ----
        string mfdTmp = Path.Combine(Path.GetTempPath(), "wthud-selftest-mfd-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            Directory.CreateDirectory(mfdTmp);
            var incomingMfd = new HudPageDocument
            {
                Id = WtHud.UI.Mfd.MfdDocumentService.OfficialDocument().Id,
            };
            incomingMfd.Pages.Add(new HudPageRecord
            {
                Id = "terrain.menu", TitleKey = "page.terrain", MenuKey = "page.terrain",
                MenuHintKey = "menu.hint.custompage", TitleText = "地形地图", MenuText = "地形地图",
                Items =
                {
                    new HudPageItemRecord
                    {
                        Id = "terrain.menu.select", LabelKey = "row.terrain.select", LabelText = "选择地图",
                        Kind = "Submenu", SubPageId = "terrain.select",
                    },
                    new HudPageItemRecord
                    {
                        Id = "terrain.menu.current", LabelKey = "row.terrain.current", LabelText = "当前选择",
                        Kind = "ReadOnly", BindingKey = "terrain.current",
                    },
                    new HudPageItemRecord
                    {
                        Id = "terrain.menu.hotkey", LabelKey = "row.terrain.hotkey", LabelText = "离线地图快捷键",
                        Kind = "KeyBinding", BindingKey = "terrain.hotkey",
                    },
                },
            });
            incomingMfd.Pages.Add(new HudPageRecord
            {
                Id = "terrain.select", TitleKey = "page.terrain.select", MenuKey = "page.terrain.select",
                MenuHintKey = "menu.hint.custompage", TitleText = "选择地图", ParentTitleKey = "地形地图",
                Items =
                {
                    new HudPageItemRecord
                    {
                        Id = "terrain.select.falklands", LabelKey = "row.terrain.map.air_falklands",
                        LabelText = "air_falklands", Kind = "Action", ActionId = "terrain.set.air_falklands",
                    },
                },
            });
            incomingMfd.Bindings.Add(new HudUserBindingRecord
            {
                Key = "terrain.current", Variable = "terrain_map", Kind = "ReadOnly", Expression = "terrain_map",
            });
            incomingMfd.Bindings.Add(new HudUserBindingRecord
            {
                Key = "terrain.hotkey", Variable = "offline_map_hotkey", Kind = "KeyBinding", Value = "Ctrl+Alt+M",
            });
            incomingMfd.Actions.Add(new HudUserActionRecord
            {
                Key = "terrain.set.air_falklands", Variable = "terrain_map", Kind = "Set", Value = "air_falklands",
            });
            var importRes = WtHud.UI.Mfd.MfdDocumentService.Import(mfdTmp, incomingMfd);
            var mergedDoc = HudPageDocument.Load(Path.Combine(mfdTmp, "mfd-pages.json"));
            var vs = new HudVariableStore();
            vs.SetValue("terrain_map", HudValue.FromText("auto"));
            vs.Save(mfdTmp);
            var eff = WtHud.UI.Mfd.MfdPageRenderer.BuildEffective(mfdTmp);
            var menuPage = eff.FirstOrDefault(p => p.Key == "terrain.menu");
            var selPage = menuPage?.Items.FirstOrDefault(mi => mi.LabelText == "选择地图")?.SubPage?.Invoke();
            var falkItem = selPage?.Items.FirstOrDefault(mi => mi.LabelText == "air_falklands");
            falkItem?.Run?.Invoke(new HudConfig());
            var afterVar = HudVariableStore.Load(mfdTmp).GetValue("terrain_map").AsText();
            var eff2 = WtHud.UI.Mfd.MfdPageRenderer.BuildEffective(mfdTmp);
            var curItem = eff2.FirstOrDefault(p => p.Key == "terrain.menu")?.Items.FirstOrDefault(mi => mi.LabelText == "当前选择");
            Check("incremental MFD: bindings/actions survive merge; action sets terrain_map and read-only row reflects it",
                importRes.Ok && mergedDoc is not null
                && mergedDoc.Bindings.Any(b => b.Key == "terrain.current")
                && mergedDoc.Actions.Any(a => a.Key == "terrain.set.air_falklands")
                && mergedDoc.Pages.Any(p => p.Id == "terrain.select")
                && afterVar == "air_falklands"
                && curItem?.GetText?.Invoke(new HudConfig()) == "air_falklands");
            var hotKeyItem = menuPage?.Items.FirstOrDefault(mi => mi.LabelKey == "row.terrain.hotkey");
            Check("incremental MFD: KeyBinding row validates, merges and shows the default hotkey",
                incomingMfd.Validate().Count == 0
                && importRes.Ok && mergedDoc is not null
                && mergedDoc.Bindings.Any(b => b.Key == "terrain.hotkey" && b.Kind == "KeyBinding")
                && hotKeyItem is { Kind: ItemKind.KeyBinding }
                && hotKeyItem.KeyDefault == "Ctrl+Alt+M"
                && hotKeyItem.GetText?.Invoke(new HudConfig()) == "Ctrl+Alt+M");
            hotKeyItem?.SetText2?.Invoke(new HudConfig(), "MOUSE4");
            var hotAfter = HudVariableStore.Load(mfdTmp).GetValue("offline_map_hotkey").AsText();
            var effHot = WtHud.UI.Mfd.MfdPageRenderer.BuildEffective(mfdTmp)
                .FirstOrDefault(p => p.Key == "terrain.menu")?.Items.FirstOrDefault(mi => mi.LabelKey == "row.terrain.hotkey");
            hotKeyItem?.SetText2?.Invoke(new HudConfig(), "");
            var hotCleared = HudVariableStore.Load(mfdTmp).GetValue("offline_map_hotkey").AsText();
            var effHotCleared = WtHud.UI.Mfd.MfdPageRenderer.BuildEffective(mfdTmp)
                .FirstOrDefault(p => p.Key == "terrain.menu")?.Items.FirstOrDefault(mi => mi.LabelKey == "row.terrain.hotkey");
            Check("incremental MFD: KeyBinding row writes/clears offline_map_hotkey variable",
                hotAfter == "MOUSE4" && effHot?.GetText?.Invoke(new HudConfig()) == "MOUSE4"
                && hotCleared == "" && effHotCleared?.GetText?.Invoke(new HudConfig()) == "");
        }
        finally
        {
            try { Directory.Delete(mfdTmp, recursive: true); } catch { }
        }

        // ---- composite primitives: definition, expanded group, whole-instance transform, packaging ----
        var officialComposites = HudCompositeStore.OfficialDefinitions();
        var officialErrors = HudCompositeStore.Validate(new HudCompositeFile { Composites = officialComposites.ToList() }, allowOfficial: true);
        Check("composites: official definitions validate and carry user-editable parts",
            officialErrors.Count == 0 && officialComposites.Count >= 2
            && officialComposites.All(d => d.IsOfficial && (d.Parts.Count >= 2 || d.Generator.Length > 0))
            && officialComposites.Any(d => d.Id == "official.warning-x")
            && officialComposites.Any(d => d.Id == "official.value-tag")
            && officialComposites.Any(d => d.Id == "official.tick-ruler" && d.Generator == HudCompositeGenerators.TickRuler));
        var badComposite = new HudCompositeFile
        {
            Composites =
            {
                new HudCompositeDef
                {
                    Id = "user.bad", Namespace = "user", Name = "bad",
                    Parts = { new HudCompositePart { Id = "inner", Primitive = HudUnitPrimitive.Group } },
                },
            },
        };
        Check("composites: validation rejects nested Group parts",
            HudCompositeStore.Validate(badComposite, allowOfficial: false).Any(e => e.Contains("嵌套")));

        var compositeTmp = Path.Combine(Path.GetTempPath(), "wthud-composites-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(compositeTmp);
        try
        {
            var userDef = new HudCompositeDef
            {
                Id = "user.selftest", Namespace = "user", Name = "Selftest", Version = "1.2", Author = "test",
                Parts =
                {
                    new HudCompositePart
                    {
                        Id = "line", Primitive = HudUnitPrimitive.Line, OffsetXDeg = 0, OffsetYDeg = 2,
                        Color = "#FF0000", Data = { ["dxDeg"] = "0", ["dyDeg"] = "1" },
                    },
                    new HudCompositePart
                    {
                        Id = "label", Primitive = HudUnitPrimitive.Text, Text = "HI",
                        OffsetXDeg = 1, OffsetYDeg = 0, Color = "#00FF00",
                        Data = { ["fontScale"] = "1.0" },
                    },
                },
            };
            HudCompositeStore.Save(compositeTmp, new HudCompositeFile { Composites = { userDef } });
            File.WriteAllText(Path.Combine(compositeTmp, "hud-units.json"),
                "{\"schemaVersion\":1,\"units\":[{\"id\":\"u\",\"primitive\":\"Group\",\"data\":{\"compositeId\":\"user.selftest\"}}]}");
            var reloadedComposites = HudCompositeStore.Load(compositeTmp);
            Check("composites: hud-composites.json round-trips and joins project extras/packages",
                reloadedComposites.Composites.Count == 1
                && reloadedComposites.Composites[0].Parts.Count == 2
                && reloadedComposites.Composites[0].Parts[0].Data["dxDeg"] == "0"
                && HudProjectStore.ExtraFileNames.Contains(HudCompositeStore.FileName)
                && HudProjectStore.CollectExtraFiles(compositeTmp).ContainsKey(HudCompositeStore.FileName));

            var instance = HudCompositeStore.CreateInstance(userDef, "comp.test",
                new HudUnitPlacement { Anchor = HudAnchor.Center, OffsetXDeg = 2, OffsetYDeg = 1, Scale = 2.0 }, "selftest");
            Check("composites: create instance expands children with local anchors + composite metadata",
                HudCompositeStore.IsComposite(instance)
                && HudCompositeStore.GetCompositeId(instance) == "user.selftest"
                && instance.Children.Count == 2
                && instance.Children.All(c => c.Placement.Anchor == HudAnchor.Center)
                && instance.Children[0].Id == "comp.test.line"
                && instance.Children[1].Color is { R: 0, G: 255, B: 0 });

            var compPrims = new List<HudPrim>();
            new HudPresentationLayer().Present(new[] { instance }, fillCtx, compPrims);
            var compLine = compPrims.FirstOrDefault(p => p.Kind == HudPrimKind.Line);
            var compText = compPrims.FirstOrDefault(p => p.Kind == HudPrimKind.Text && p.Text == "HI");
            Check("composites: whole-instance offset + scale transform every part (origin 672,376; scale 2)",
                compLine is not null && compText is not null
                && Math.Abs(compLine.Points[0].X - 672) < 0.01 && Math.Abs(compLine.Points[0].Y - 440) < 0.01
                && Math.Abs(compLine.Points[1].X - 672) < 0.01 && Math.Abs(compLine.Points[1].Y - 456) < 0.01
                && compLine.Color.R == 255 && compLine.Color.G == 0
                && Math.Abs(compText.Points[0].X - 704) < 0.01 && Math.Abs(compText.Points[0].Y - 376) < 0.01
                && compText.Color.G == 255 && compText.Color.R == 0);

            var hiddenComposite = HudCompositeStore.CreateInstance(userDef, "comp.hidden",
                new HudUnitPlacement { Anchor = HudAnchor.Center }, "selftest");
            hiddenComposite.Visible = false;
            var hiddenCompPrims = new List<HudPrim>();
            new HudPresentationLayer().Present(new[] { hiddenComposite }, fillCtx, hiddenCompPrims);
            Check("composites: hiding the instance hides all expanded parts", hiddenCompPrims.Count == 0);

            var plainGroup = new HudUnit
            {
                Id = "grp", Source = "selftest", Primitive = HudUnitPrimitive.Group,
                Placement = new HudUnitPlacement { Anchor = HudAnchor.Center, OffsetXDeg = 3, OffsetYDeg = -2 },
                Children =
                {
                    new HudUnit
                    {
                        Id = "grp.a", Source = "selftest", Primitive = HudUnitPrimitive.Line,
                        Placement = new HudUnitPlacement { Anchor = HudAnchor.Center, OffsetXDeg = 1, OffsetYDeg = 2 },
                        Data = { ["dxDeg"] = HudValue.FromNumber(0), ["dyDeg"] = HudValue.FromNumber(1) },
                    },
                    new HudUnit
                    {
                        Id = "grp.b", Source = "selftest", Primitive = HudUnitPrimitive.Text, Text = "B",
                        Placement = new HudUnitPlacement { Anchor = HudAnchor.Center, OffsetXDeg = -1, OffsetYDeg = 0 },
                    },
                },
            };
            var captured = HudCompositeStore.CaptureDefinition(plainGroup, "user.captured", "Captured", "1.0", "", "");
            var roundTripGroup = HudCompositeStore.CreateInstance(captured, "comp.captured", plainGroup.Placement, "selftest");
            var capturedPrims = new List<HudPrim>();
            new HudPresentationLayer().Present(new[] { roundTripGroup }, fillCtx, capturedPrims);
            Check("composites: capture from a plain Group uses local offsets and round-trips to the same screen positions",
                captured.Parts.Count == 2
                && Math.Abs(captured.Parts[0].OffsetXDeg - (-2)) < 0.001 && Math.Abs(captured.Parts[0].OffsetYDeg - 4) < 0.001
                && Math.Abs(captured.Parts[1].OffsetXDeg - (-4)) < 0.001 && Math.Abs(captured.Parts[1].OffsetYDeg - 2) < 0.001
                && capturedPrims.Any(p => p.Kind == HudPrimKind.Line
                    && Math.Abs(p.Points[0].X - 656) < 0.01 && Math.Abs(p.Points[0].Y - 392) < 0.01)
                && capturedPrims.Any(p => p.Kind == HudPrimKind.Text && p.Text == "B"
                    && Math.Abs(p.Points[0].X - 624) < 0.01 && Math.Abs(p.Points[0].Y - 360) < 0.01));

            var compDoc = HudUnitDocument.FromUnits(new[] { instance });
            var compDocErrors = compDoc.Validate();
            Check("composites: expanded instance is a valid HudUnit document with unique part ids",
                compDocErrors.Count == 0 && compDoc.Units[0].Children.Count == 2
                && HudCompositeStore.IsComposite(compDoc.ToUnits()[0]));
        }
        finally
        {
            try { Directory.Delete(compositeTmp, recursive: true); } catch { }
        }

        // ---- composite params + instance-level overrides ----
        var paramDef = new HudCompositeDef
        {
            Id = "user.paramtest", Namespace = "user", Name = "ParamTest", Version = "1.0",
            Params =
            {
                new HudCompositeParam { Key = "label", Label = "标签", Default = "DEF" },
                new HudCompositeParam { Key = "tint", Label = "颜色", Type = "color", Default = "#00ff00" },
                new HudCompositeParam { Key = "expr", Label = "字段", Type = "expression", Default = "ias" },
            },
            Parts =
            {
                new HudCompositePart
                {
                    Id = "txt", Primitive = HudUnitPrimitive.Text, Text = "{{label}}", OffsetXDeg = 0, OffsetYDeg = 0,
                    Data = { ["fontScale"] = "1.0", ["color"] = "{{tint}}" },
                },
                new HudCompositePart
                {
                    Id = "expr", Primitive = HudUnitPrimitive.Text, Text = "X", OffsetXDeg = 0, OffsetYDeg = 2,
                    Data = { ["textExpression"] = "{{expr}}" },
                },
            },
        };
        Check("composites: params validate and undefined {{refs}} are rejected",
            HudCompositeStore.Validate(new HudCompositeFile { Composites = { paramDef } }, allowOfficial: false).Count == 0
            && HudCompositeStore.Validate(new HudCompositeFile
            {
                Composites =
                {
                    new HudCompositeDef
                    {
                        Id = "user.badparam", Namespace = "user", Name = "bad",
                        Parts = { new HudCompositePart { Id = "t", Primitive = HudUnitPrimitive.Text, Text = "{{nope}}" } },
                    },
                },
            }, allowOfficial: false).Any(e => e.Contains("未定义参数")));

        var pCustom = HudCompositeStore.CreateInstance(paramDef, "comp.param.custom",
            new HudUnitPlacement { Anchor = HudAnchor.Center, OffsetXDeg = 1, OffsetYDeg = 0 }, "selftest",
            new Dictionary<string, string> { ["label"] = "CUSTOM", ["tint"] = "#ff8800" });
        var pDefault = HudCompositeStore.CreateInstance(paramDef, "comp.param.default",
            new HudUnitPlacement { Anchor = HudAnchor.Center }, "selftest");
        var pPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { pCustom }, fillCtx, pPrims);
        var pText = pPrims.FirstOrDefault(p => p.Kind == HudPrimKind.Text && p.Text == "CUSTOM");
        Check("composites: params substitute into part text and data color at runtime",
            pCustom.Children[0].Text == "{{label}}" && pCustom.Children[0].Data["color"].AsText() == "{{tint}}"
            && pCustom.Data[HudCompositeStore.ParamsKey].AsText().Contains("CUSTOM")
            && pCustom.Data[HudCompositeStore.ParamOverridesKey].AsText().Contains("CUSTOM")
            && pText is not null && pText.Color.R == 255 && pText.Color.G == 136 && pText.Color.B == 0
            && Math.Abs(pText.Points[0].X - 656) < 0.01
            && HudUnitDocument.FromUnits(new[] { pCustom }).Validate().Count == 0);
        var pDefaultPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { pDefault }, fillCtx, pDefaultPrims);
        Check("composites: non-overridden params use definition defaults",
            pDefaultPrims.Any(p => p.Kind == HudPrimKind.Text && p.Text == "DEF" && p.Color.G == 255 && p.Color.R == 0)
            && pDefault.Data[HudCompositeStore.ParamOverridesKey].AsText() == "{}");

        // Change default for 'label'; instances that overrode it keep CUSTOM; others get NEW.
        var paramDef2 = new HudCompositeDef
        {
            Id = paramDef.Id, Namespace = "user", Name = paramDef.Name, Version = "1.1",
            Params = { new HudCompositeParam { Key = "label", Default = "NEW" }, new HudCompositeParam { Key = "tint", Type = "color", Default = "#00ff00" }, new HudCompositeParam { Key = "expr", Default = "ias" } },
            Parts = paramDef.Parts,
        };
        HudCompositeStore.ApplyDefinition(paramDef2, pCustom);
        HudCompositeStore.ApplyDefinition(paramDef2, pDefault);
        var p2Prims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { pCustom, pDefault }, fillCtx, p2Prims);
        Check("composites: explicit instance params survive definition default changes",
            pCustom.Data[HudCompositeStore.ParamsKey].AsText().Contains("CUSTOM")
            && pDefault.Data[HudCompositeStore.ParamsKey].AsText().Contains("NEW")
            && p2Prims.Any(p => p.Kind == HudPrimKind.Text && p.Text == "CUSTOM")
            && p2Prims.Any(p => p.Kind == HudPrimKind.Text && p.Text == "NEW"));

        // Per-part edit on pDefault → captured as overrides → survives definition refresh of another instance.
        var pDefaultText = pDefault.Children.First(c => c.Id.EndsWith(".txt", StringComparison.Ordinal));
        pDefaultText.Text = "EDITED";
        pDefaultText.Data["color"] = HudValue.FromText("#112233");
        pDefaultText.Placement = new HudUnitPlacement
        {
            Anchor = HudAnchor.Center, OffsetXDeg = pDefaultText.Placement.OffsetXDeg + 1.5,
            OffsetYDeg = pDefaultText.Placement.OffsetYDeg, Scale = pDefaultText.Placement.Scale,
        };
        var capturedOverrides = HudCompositeStore.CaptureOverrides(paramDef2, pDefault);
        Check("composites: instance part edits are captured as overrides (text/color/offset)",
            capturedOverrides is not null && capturedOverrides.Contains("EDITED") && capturedOverrides.Contains("#112233")
            && capturedOverrides.Contains("offsetXDeg"));
        HudCompositeStore.ApplyDefinition(paramDef2, pDefault);
        HudCompositeStore.ApplyOverrides(pDefault, capturedOverrides);
        var compOverridePrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { pDefault }, fillCtx, compOverridePrims);
        Check("composites: overrides re-apply after definition refresh",
            pDefault.Children.First(c => c.Id.EndsWith(".txt", StringComparison.Ordinal)).Text == "EDITED"
            && compOverridePrims.Any(p => p.Kind == HudPrimKind.Text && p.Text == "EDITED" && p.Color.R == 17 && p.Color.G == 34 && p.Color.B == 51
                && Math.Abs(p.Points[0].X - (640 + 1.5 * 16)) < 0.01));

        // ---- nested composites + dependency-closure packaging ----
        var leafDef = new HudCompositeDef
        {
            Id = "user.leaf", Namespace = "user", Name = "Leaf", Version = "1.0",
            Params = { new HudCompositeParam { Key = "label", Default = "LEAF" } },
            Parts =
            {
                new HudCompositePart
                {
                    Id = "txt", Primitive = HudUnitPrimitive.Text, Text = "{{label}}",
                    OffsetXDeg = 0, OffsetYDeg = 0, Data = { ["fontScale"] = "1.0" },
                },
            },
        };
        var parentDef = new HudCompositeDef
        {
            Id = "user.parent", Namespace = "user", Name = "Parent", Version = "1.0",
            Params = { new HudCompositeParam { Key = "prefix", Default = "P" } },
            Parts =
            {
                new HudCompositePart
                {
                    Id = "inner", Primitive = HudUnitPrimitive.Group, CompositeId = "user.leaf",
                    ParamOverrides = new Dictionary<string, string> { ["label"] = "INSIDE" },
                    OffsetXDeg = 2, OffsetYDeg = 1, Scale = 1,
                },
                new HudCompositePart
                {
                    Id = "outer", Primitive = HudUnitPrimitive.Text, Text = "{{prefix}}",
                    OffsetXDeg = 0, OffsetYDeg = -2, Data = { ["fontScale"] = "1.0" },
                },
            },
        };
        var unusedDef = new HudCompositeDef
        {
            Id = "user.unused", Namespace = "user", Name = "Unused",
            Parts = { new HudCompositePart { Id = "t", Primitive = HudUnitPrimitive.Text, Text = "U" } },
        };
        var nestedCatalog = new List<HudCompositeDef> { leafDef, parentDef };
        Check("composites: nested definitions validate; missing refs and cycles are rejected",
            HudCompositeStore.Validate(new HudCompositeFile { Composites = { leafDef, parentDef } }, allowOfficial: false, catalog: nestedCatalog).Count == 0
            && HudCompositeStore.Validate(new HudCompositeFile
            {
                Composites =
                {
                    new HudCompositeDef
                    {
                        Id = "user.missingref", Namespace = "user", Name = "m",
                        Parts = { new HudCompositePart { Id = "n", Primitive = HudUnitPrimitive.Group, CompositeId = "user.nope" } },
                    },
                },
            }, allowOfficial: false).Any(e => e.Contains("不存在的组合"))
            && HudCompositeStore.Validate(new HudCompositeFile
            {
                Composites =
                {
                    new HudCompositeDef
                    {
                        Id = "user.cycleA", Namespace = "user", Name = "a",
                        Parts = { new HudCompositePart { Id = "n", Primitive = HudUnitPrimitive.Group, CompositeId = "user.cycleB" } },
                    },
                    new HudCompositeDef
                    {
                        Id = "user.cycleB", Namespace = "user", Name = "b",
                        Parts = { new HudCompositePart { Id = "n", Primitive = HudUnitPrimitive.Group, CompositeId = "user.cycleA" } },
                    },
                },
            }, allowOfficial: false).Any(e => e.Contains("循环引用")));

        var nestedInstance = HudCompositeStore.CreateInstance(parentDef, "comp.parent",
            new HudUnitPlacement { Anchor = HudAnchor.Center, OffsetXDeg = 3, OffsetYDeg = 0 }, "selftest", null, nestedCatalog);
        var nestedPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { nestedInstance }, fillCtx, nestedPrims);
        Check("composites: nested composite expands recursively with param overrides + whole transform",
            nestedInstance.Children.Count == 2
            && nestedInstance.Children[0] is { Primitive: HudUnitPrimitive.Group } nestedChild
            && HudCompositeStore.GetCompositeId(nestedChild) == "user.leaf"
            && nestedChild.Children.Count == 1
            && nestedPrims.Any(p => p.Kind == HudPrimKind.Text && p.Text == "P"
                && Math.Abs(p.Points[0].X - 688) < 0.01 && Math.Abs(p.Points[0].Y - 328) < 0.01)
            && nestedPrims.Any(p => p.Kind == HudPrimKind.Text && p.Text == "INSIDE"
                && Math.Abs(p.Points[0].X - 720) < 0.01 && Math.Abs(p.Points[0].Y - 376) < 0.01));

        var closureFile = new HudCompositeFile { Composites = { leafDef, parentDef, unusedDef } };
        var closureJson = HudCompositeStore.BuildClosureJson(closureFile,
            new[] { "{\"x\":{\"compositeId\":\"user.parent\"}}" });
        var closureParsed = closureJson is null ? null : HudCompositeFile.FromJson(closureJson);
        var closureTmp = Path.Combine(Path.GetTempPath(), "wthud-composite-closure-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(closureTmp);
        try
        {
            HudCompositeStore.Save(closureTmp, closureFile);
            File.WriteAllText(Path.Combine(closureTmp, "hud-units.json"),
                "{\"schemaVersion\":1,\"units\":[{\"id\":\"u\",\"primitive\":\"Group\",\"data\":{\"compositeId\":\"user.parent\"}}]}");
            var collected = HudProjectStore.CollectExtraFiles(closureTmp);
            var packaged = collected.TryGetValue(HudCompositeStore.FileName, out var packedRaw)
                ? HudCompositeFile.FromJson(packedRaw) : null;
            Check("composites: packaging closure carries referenced + nested user defs, drops unused/official",
                closureParsed is not null && closureParsed.Composites.Select(d => d.Id).OrderBy(x => x).SequenceEqual(new[] { "user.leaf", "user.parent" })
                && packaged is not null && packaged.Composites.Select(d => d.Id).OrderBy(x => x).SequenceEqual(new[] { "user.leaf", "user.parent" })
                && !packaged.Composites.Any(d => d.IsOfficial || d.Id == "user.unused")
                && HudCompositeStore.BuildClosureJson(closureFile, new[] { "{\"nothing\":true}" }) is null);
        }
        finally
        {
            try { Directory.Delete(closureTmp, recursive: true); } catch { }
        }

        // ---- composite import merge: analyze conflicts, keep/local/incoming/rename + rewrite refs ----
        HudCompositeDef MergeDef(string id, string version, string text) => new()
        {
            Id = id, Namespace = "user", Name = "M-" + id, Version = version,
            Parts = { new HudCompositePart { Id = "t", Primitive = HudUnitPrimitive.Text, Text = text } },
        };
        var mergeLocalA = MergeDef("user.mergeA", "1.0", "LOCAL");
        var mergeLocalB = MergeDef("user.mergeB", "1.0", "B");
        var mergeIncA = MergeDef("user.mergeA", "2.0", "INCOMING");
        var mergeIncC = MergeDef("user.mergeC", "1.0", "C");
        var localMergeFile = new HudCompositeFile { Composites = { mergeLocalA, mergeLocalB } };
        var incMergeFile = new HudCompositeFile { Composites = { mergeIncA, mergeIncC } };
        var mergeConflicts = HudCompositeMerge.Analyze(localMergeFile, incMergeFile);
        var renamedMerge = HudCompositeMerge.Build(localMergeFile, incMergeFile,
            new Dictionary<string, CompositeResolution> { ["user.mergeA"] = CompositeResolution.RenameIncoming },
            _ => "user.renamedA");
        var useIncomingMerge = HudCompositeMerge.Build(localMergeFile, incMergeFile,
            new Dictionary<string, CompositeResolution> { ["user.mergeA"] = CompositeResolution.UseIncoming });
        var keepLocalMerge = HudCompositeMerge.Build(localMergeFile, incMergeFile,
            new Dictionary<string, CompositeResolution> { ["user.mergeA"] = CompositeResolution.KeepLocal });
        Check("composite merge: conflict detection + keep-local / use-incoming / rename-incoming",
            mergeConflicts.Count == 1 && mergeConflicts[0].Id == "user.mergeA"
            && mergeConflicts[0].LocalVersion == "1.0" && mergeConflicts[0].IncomingVersion == "2.0"
            && renamedMerge.RenameMap["user.mergeA"] == "user.renamedA"
            && renamedMerge.Merged.Composites.Select(d => d.Id).OrderBy(x => x).SequenceEqual(
                new[] { "user.mergeA", "user.mergeB", "user.mergeC", "user.renamedA" })
            && renamedMerge.Merged.Composites.First(d => d.Id == "user.mergeA").Parts[0].Text == "LOCAL"
            && renamedMerge.Merged.Composites.First(d => d.Id == "user.renamedA").Parts[0].Text == "INCOMING"
            && useIncomingMerge.Merged.Composites.First(d => d.Id == "user.mergeA").Parts[0].Text == "INCOMING"
            && !useIncomingMerge.RenameMap.ContainsKey("user.mergeA")
            && keepLocalMerge.Merged.Composites.First(d => d.Id == "user.mergeA").Parts[0].Text == "LOCAL"
            && !keepLocalMerge.Merged.Composites.Any(d => d.Id == "user.renamedA")
            && HudCompositeMerge.RewriteText("{\"data\":{\"compositeId\":\"user.mergeA\"}}", renamedMerge.RenameMap)
                == "{\"data\":{\"compositeId\":\"user.renamedA\"}}");

        var localMergeP = new HudCompositeDef
        {
            Id = "user.mergeP", Namespace = "user", Name = "P", Version = "1.0",
            Parts = { new HudCompositePart { Id = "t", Primitive = HudUnitPrimitive.Text, Text = "LOCAL-P" } },
        };
        var incMergeP = new HudCompositeDef
        {
            Id = "user.mergeP", Namespace = "user", Name = "P", Version = "2.0",
            Parts =
            {
                new HudCompositePart { Id = "n", Primitive = HudUnitPrimitive.Group, CompositeId = "user.mergeA" },
            },
        };
        var nestedMerge = HudCompositeMerge.Build(
            new HudCompositeFile { Composites = { mergeLocalA, localMergeP } },
            new HudCompositeFile { Composites = { mergeIncA, incMergeP } },
            new Dictionary<string, CompositeResolution>
            {
                ["user.mergeA"] = CompositeResolution.RenameIncoming,
                ["user.mergeP"] = CompositeResolution.RenameIncoming,
            },
            oldId => oldId + ".imp");
        Check("composite merge: renaming rewrites nested compositeId refs inside incoming defs",
            nestedMerge.RenameMap["user.mergeA"] == "user.mergeA.imp"
            && nestedMerge.RenameMap["user.mergeP"] == "user.mergeP.imp"
            && nestedMerge.Merged.Composites.First(d => d.Id == "user.mergeP.imp").Parts[0].CompositeId == "user.mergeA.imp");

        // ---- composite generator: official.tick-ruler expands computed parts from params ----
        var genDef = officialComposites.First(d => d.Id == "official.tick-ruler");
        var genCatalog = officialComposites.ToList();
        var genRuler = HudCompositeStore.CreateInstance(genDef, "comp.ruler", new HudUnitPlacement { Anchor = HudAnchor.Center }, "selftest", null, genCatalog);
        var genPrims = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { genRuler }, fillCtx, genPrims);
        Check("generator: tick-ruler computes axis/ticks/labels from params and renders them",
            genRuler.Children.Count >= 20
            && genRuler.Children.Any(c => c.Id == "comp.ruler.axis" && c.Data["dxDeg"].AsText() == "8")
            && genRuler.Children.Any(c => c.Primitive == HudUnitPrimitive.Text && c.Text == "0")
            && genRuler.Children.Any(c => c.Primitive == HudUnitPrimitive.Text && c.Text == "8")
            && genPrims.Any(p => p.Kind == HudPrimKind.Text && p.Text == "0" && p.Color.R == 0xC8 && p.Color.G == 0xE6)
            && genPrims.Count(p => p.Kind == HudPrimKind.Line) >= 30);
        var genVertical = HudCompositeStore.CreateInstance(genDef, "comp.ruler.v", new HudUnitPlacement { Anchor = HudAnchor.Center },
            "selftest", new Dictionary<string, string>
            {
                ["lengthDeg"] = "4", ["start"] = "10", ["majorStep"] = "2", ["minorPerMajor"] = "2",
                ["labelEvery"] = "1", ["orientation"] = "v",
            }, genCatalog);
        var genVPrimes = new List<HudPrim>();
        new HudPresentationLayer().Present(new[] { genVertical }, fillCtx, genVPrimes);
        Check("generator: instance param overrides regenerate geometry (vertical 4deg, start 10, step 2)",
            genVertical.Children.Count == 9
            && genVPrimes.Any(p => p.Kind == HudPrimKind.Line
                && Math.Abs(p.Points[0].X - 640) < 0.01 && Math.Abs(p.Points[0].Y - 328) < 0.01
                && Math.Abs(p.Points[1].X - 640) < 0.01 && Math.Abs(p.Points[1].Y - 392) < 0.01)
            && genVPrimes.Any(p => p.Kind == HudPrimKind.Text && p.Text == "10")
            && genVPrimes.Any(p => p.Kind == HudPrimKind.Text && p.Text == "14"));
        var genCopy = HudCompositeStore.CloneDefinition(genDef, "user.ruler.copy", "我的刻度尺");
        HudCompositeStore.MaterializeGenerator(genCopy);
        Check("generator: copy-as-user materializes editable static parts (no generator)",
            genCopy.Generator == "" && genCopy.Parts.Count >= 20
            && HudCompositeStore.Validate(new HudCompositeFile { Composites = { genCopy } }, allowOfficial: false).Count == 0);

        // ---- dynamic-widget generator wrappers (Bar/Tape/Gauge/ArcTape/RingTape/ArcBand/Cross) ----
        var dynamicIds = new[] { "official.bar", "official.arc-band", "official.tape", "official.gauge", "official.arc-tape", "official.ring-tape", "official.cross-mark" };
        var barDef = officialComposites.FirstOrDefault(d => d.Id == "official.bar");
        var barInst = barDef is null ? null : HudCompositeStore.CreateInstance(barDef, "comp.bar",
            new HudUnitPlacement { Anchor = HudAnchor.Center }, "selftest",
            new Dictionary<string, string>
            {
                ["valueExpression"] = "ias*2", ["lengthDeg"] = "10", ["thresholds"] = "50:#FF0000", ["caption"] = "IAS",
            }, genCatalog);
        var barResolved = barInst is null ? null : HudCompositeStore.ResolveChild(barInst.Children[0], HudCompositeStore.ReadEffectiveParams(barInst));
        Check("generator: dynamic widgets are exposed as parameterised official composites (Bar/Tape/Gauge/ArcTape/RingTape/ArcBand/Cross)",
            dynamicIds.All(id => officialComposites.Any(d => d.Id == id && d.Generator.Length > 0 && d.Params.Count > 0))
            && barInst is { Children.Count: 2 }
            && barInst.Children[0].Primitive == HudUnitPrimitive.Bar
            && barInst.Children[0].Data["lengthDeg"].AsText() == "{{lengthDeg}}"
            && barInst.Children[1].Primitive == HudUnitPrimitive.Text && barInst.Children[1].Text == "{{caption}}"
            && barResolved is not null && barResolved.Data["valueExpression"].AsText() == "ias*2"
            && barResolved.Data["lengthDeg"].AsText() == "10"
            && barResolved.Data["thresholds"].AsText() == "50:#FF0000"
            && barInst.Children.Count > 0
            && HudCompositeStore.Validate(new HudCompositeFile { Composites = officialComposites.ToList() }, allowOfficial: true).Count == 0);

        // ---- legacy custom module -> composite migration: element-local offsets/scale ----
        var legacyGroup = new HudUnit
        {
            Id = "legacy.mod", Source = "legacy.Custom", Role = HudUnitRole.Decoration, Primitive = HudUnitPrimitive.Group,
            Placement = new HudUnitPlacement { Anchor = HudAnchor.MiddleRight, OffsetXDeg = 12, OffsetYDeg = 0 },
            Data = { ["kind"] = HudValue.FromText("Custom"), ["moduleId"] = HudValue.FromText("legacy.mod") },
            Children =
            {
                new HudUnit
                {
                    Id = "legacy.mod.a", Source = "legacy.element", Primitive = HudUnitPrimitive.Line,
                    Placement = new HudUnitPlacement { Anchor = HudAnchor.MiddleRight, OffsetXDeg = 12, OffsetYDeg = 0 },
                    Data =
                    {
                        ["element.offsetX"] = HudValue.FromNumber(2), ["element.offsetY"] = HudValue.FromNumber(-1),
                        ["element.scale"] = HudValue.FromNumber(1.5),
                    },
                },
                new HudUnit
                {
                    Id = "legacy.mod.b", Source = "legacy.element", Primitive = HudUnitPrimitive.Text, Text = "B",
                    Placement = new HudUnitPlacement { Anchor = HudAnchor.MiddleRight, OffsetXDeg = 12, OffsetYDeg = 0 },
                    Data = { ["element.offsetX"] = HudValue.FromNumber(-1), ["element.offsetY"] = HudValue.FromNumber(3) },
                },
            },
        };
        var legacyDef = HudCompositeStore.CaptureDefinition(legacyGroup, "user.legacy.mod", "Legacy Mod", "1.0", "", "",
            HudCompositeStore.NamespaceUser, genCatalog);
        Check("composite migration: legacy element offsets/scale become local part offsets",
            legacyDef.Parts.Count == 2
            && Math.Abs(legacyDef.Parts[0].OffsetXDeg - 2) < 0.001 && Math.Abs(legacyDef.Parts[0].OffsetYDeg - (-1)) < 0.001
            && Math.Abs(legacyDef.Parts[0].Scale - 1.5) < 0.001
            && Math.Abs(legacyDef.Parts[1].OffsetXDeg - (-1)) < 0.001 && Math.Abs(legacyDef.Parts[1].OffsetYDeg - 3) < 0.001
            && HudCompositeStore.Validate(new HudCompositeFile { Composites = { legacyDef } }, allowOfficial: false, catalog: genCatalog).Count == 0);

        // ---- extras merge: units by id, variables by key, features by key (incoming wins, local-only kept) ----
        var extrasTmp = Path.Combine(Path.GetTempPath(), "wthud-extras-merge-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(extrasTmp);
        try
        {
            File.WriteAllText(Path.Combine(extrasTmp, "hud-units.json"), "{\"schemaVersion\":1,\"units\":[{\"id\":\"u1\",\"v\":\"a\"},{\"id\":\"u2\",\"v\":\"old\"}]}");
            File.WriteAllText(Path.Combine(extrasTmp, "hud-variables.json"), "{\"schemaVersion\":1,\"variables\":{\"a\":{\"value\":\"old\"},\"b\":{\"value\":\"B\"}}}");
            File.WriteAllText(Path.Combine(extrasTmp, "hud-features.json"), "{\"schemaVersion\":1,\"features\":{\"f1\":true,\"f2\":true}}");
            var incomingExtras = new Dictionary<string, string>
            {
                ["hud-units.json"] = "{\"schemaVersion\":1,\"units\":[{\"id\":\"u2\",\"v\":\"new\"},{\"id\":\"u3\",\"v\":\"c\"}]}",
                ["hud-variables.json"] = "{\"schemaVersion\":1,\"variables\":{\"a\":{\"value\":\"new\"},\"c\":{\"value\":\"C\"}}}",
                ["hud-features.json"] = "{\"schemaVersion\":1,\"features\":{\"f2\":false,\"f3\":true}}",
            };
            HudProjectStore.WriteExtraFiles(extrasTmp, incomingExtras, mergeCollections: true);
            var mu = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(extrasTmp, "hud-units.json")))!;
            var mv = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(extrasTmp, "hud-variables.json")))!;
            var mf = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(extrasTmp, "hud-features.json")))!;
            var unitArr = mu["units"]!.AsArray();
            var varMap = mv["variables"]!.AsObject();
            var featMap = mf["features"]!.AsObject();
            Check("extras merge: units by id + variables/features by key keep local-only and let incoming win",
                unitArr.Count == 3
                && unitArr.Any(n => n!["id"]!.GetValue<string>() == "u1")
                && unitArr.Any(n => n!["id"]!.GetValue<string>() == "u2" && n!["v"]!.GetValue<string>() == "new")
                && unitArr.Any(n => n!["id"]!.GetValue<string>() == "u3")
                && varMap["a"]!["value"]!.GetValue<string>() == "new"
                && varMap["b"]!["value"]!.GetValue<string>() == "B"
                && varMap["c"]!["value"]!.GetValue<string>() == "C"
                && featMap["f1"]!.GetValue<bool>() && !featMap["f2"]!.GetValue<bool>() && featMap["f3"]!.GetValue<bool>());
        }
        finally
        {
            try { Directory.Delete(extrasTmp, recursive: true); } catch { }
        }

        // ---- optional offline-map companion auto-start detection ----
        var autoTmp = Path.Combine(Path.GetTempPath(), "wthud-autostart-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(autoTmp, "maps", "empty"));
            Directory.CreateDirectory(Path.Combine(autoTmp, "maps", "metaonly"));
            File.WriteAllText(Path.Combine(autoTmp, "maps", "metaonly", "metadata.json"),
                "{\"output\":{\"data_file\":\"metaonly.data\"}}");
            bool noMaps = !WtHud.OfflineMapLauncher.HasCachedTerrain(autoTmp);
            Directory.CreateDirectory(Path.Combine(autoTmp, "maps", "air_test"));
            File.WriteAllText(Path.Combine(autoTmp, "maps", "air_test", "metadata.json"),
                "{\"output\":{\"data_file\":\"air_test.data\"}}");
            bool metaNoRaster = !WtHud.OfflineMapLauncher.HasCachedTerrain(autoTmp);
            File.WriteAllBytes(Path.Combine(autoTmp, "maps", "air_test", "air_test.data"), new byte[4]);
            bool withMap = WtHud.OfflineMapLauncher.HasCachedTerrain(autoTmp);
            var fakeApp = Path.Combine(autoTmp, "app");
            Directory.CreateDirectory(fakeApp);
            File.WriteAllBytes(Path.Combine(fakeApp, "WtHud.OfflineMap.exe"), new byte[1]);
            bool exeFound = WtHud.OfflineMapLauncher.FindExe(fakeApp) is not null;
            Check("offline-map auto-start: only complete cached maps trigger it; companion exe lookup works",
                noMaps && metaNoRaster && withMap && exeFound);
        }
        finally
        {
            try { Directory.Delete(autoTmp, recursive: true); } catch { }
        }

        // ---- view switches hidden in old documents: MFD rows + hud-bus controls migration ----
        var viewTmp = Path.Combine(Path.GetTempPath(), "wthud-viewmig-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(viewTmp);
        try
        {
            var viewDoc = WtHud.UI.Mfd.MfdDocumentService.OfficialDocument();
            var addedRows = new HashSet<string>(StringComparer.Ordinal)
            {
                "row.hideThird", "row.hudFps", "row.viewThirdEnabled", "row.viewCockpitEnabled", "row.viewNoseEnabled",
            };
            foreach (var pg in viewDoc.Pages)
                pg.Items.RemoveAll(i => i.Kind != "Submenu" && i.LabelKey is { } k && addedRows.Contains(k));
            if (viewDoc.FindPage("mfdp.display.pod") is { } oldPod)
            {
                oldPod.TitleText = "吊舱 / 导引头";
                oldPod.MenuText = "吊舱 / 导引头";
            }
            viewDoc.Save(Path.Combine(viewTmp, "mfd-pages.json"));
            WtHud.UI.Mfd.MfdPageRenderer.BuildEffective(viewTmp);
            var migratedViewDoc = HudPageDocument.Load(Path.Combine(viewTmp, "mfd-pages.json"));
            bool viewRowsMigrated = migratedViewDoc.FindPage("mfdp.display.pod") is { } pod
                && pod.TitleText == "吊舱 / 导引头 / 视角"
                && new[] { "row.viewThirdEnabled", "row.viewCockpitEnabled", "row.viewNoseEnabled" }
                    .All(k => pod.Items.Any(i => i.LabelKey == k))
                && migratedViewDoc.FindPage("mfdp.display.switches") is { } sw
                && sw.Items.Any(i => i.LabelKey == "row.hideThird")
                && migratedViewDoc.FindPage("mfdp.display.params") is { } dp
                && dp.Items.Any(i => i.LabelKey == "row.hudFps");

            var viewBus = new WtHud.Bus.HudBusFile();
            bool viewBusChanged = WtHud.Bus.HudControlBus.SyncFromConfig(viewBus, new HudConfig
            {
                ViewThirdEnabled = false, ViewCockpitEnabled = false, ViewNoseEnabled = false,
                HideInThird = true, HudFps = 45,
            });
            string VBus(string id) => viewBus.Controls.TryGetValue(id, out var c) ? c.Value?.ToJsonString() ?? "null" : "<absent>";
            bool viewControlsMigrated = viewBusChanged
                && VBus("view_third_enabled") == "false" && VBus("view_cockpit_enabled") == "false"
                && VBus("view_nose_enabled") == "false" && VBus("hide_in_third") == "true" && VBus("hud_fps") == "45";
            Check("view switches: old MFD docs get new rows and old hud-bus gets new controls",
                viewRowsMigrated && viewControlsMigrated);
        }
        finally
        {
            try { Directory.Delete(viewTmp, recursive: true); } catch { }
        }

        // ---- editor fix: "HUD 单元 → 编辑选中…" on an existing layout unit ----
        // The base-unit edit must reach the layout module so preview/save/export see it.
        {
            var module = new HudModuleDef
            {
                Id = "selftest.baseUnit", Kind = HudModuleKind.Custom, Group = "bottom.center",
                Offset = new HudOffset(1, 2), Scale = 0.9, Enabled = true,
                Style = new HudStyleOverride { FontSize = 12, Color = "#112233" },
            };
            HudLegacyModuleAdapter.ApplyBaseUnitEdits(module, -4.5, 6.25, 1.35, false, "#AABBCC");
            var legacy = new HudLayoutFile { Modules = new() { ["selftest.baseUnit"] = module } };
            var project = HudLegacyProjectConverter.Convert(legacy, null, null, null);
            var placement = project.Layout.Placements.Single(p => p.Id == "selftest.baseUnit");
            var unit = project.Modules.Modules["selftest.baseUnit"].Units.Single();
            bool editOk = placement.Offset.X == -4.5 && placement.Offset.Y == 6.25
                && Math.Abs(placement.Scale - 1.35) < 1e-9 && placement.Enabled == false
                && module.Style!.Color == "#AABBCC" && module.Style.FontSize == 12
                && unit.Data.TryGetValue("color", out var color) && color == "#AABBCC";
            Check("editor base unit edit: offset/scale/color/enabled write back to layout module and project", editOk);
            HudLegacyModuleAdapter.ApplyBaseUnitEdits(module, -4.5, 6.25, 1.35, true, "  ");
            Check("editor base unit edit: clearing colour keeps other module style fields",
                module.Style!.Color is null && module.Style.FontSize == 12 && module.Enabled);
        }

        // ---- rebuild hot path: cached hud-variables.json load ----
        {
            var varTmp = Path.Combine(Path.GetTempPath(), "wthud-var-cache-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(varTmp);
            try
            {
                var varPath = Path.Combine(varTmp, "hud-variables.json");
                File.WriteAllText(varPath, "{\"variables\":{\"selftest_var\":{\"type\":\"number\",\"value\":\"1\"}}}");
                var first = HudVariableStore.LoadCached(varTmp);
                var second = HudVariableStore.LoadCached(varTmp);
                var cacheOk = ReferenceEquals(first, second) && first.GetValue("selftest_var").AsNumber() == 1;
                File.WriteAllText(varPath, "{\"variables\":{\"selftest_var\":{\"type\":\"number\",\"value\":\"2\"}}}");
                File.SetLastWriteTimeUtc(varPath, DateTime.UtcNow.AddSeconds(2));
                var changed = HudVariableStore.LoadCached(varTmp);
                cacheOk &= !ReferenceEquals(first, changed) && changed.GetValue("selftest_var").AsNumber() == 2;
                File.Delete(varPath);
                var missing = HudVariableStore.LoadCached(varTmp);
                cacheOk &= missing.Variables.Count == 0;
                Check("variable store cache: hit, mtime/size invalidation and delete invalidation", cacheOk);
            }
            finally
            {
                try { Directory.Delete(varTmp, recursive: true); } catch { }
            }
        }

        // ---- POI indicator: bearing math + frame key invalidation ----
        {
            var east = PoiRelativeBearingDeg(0.5, 0.5, 0.6, 0.5, 0);
            var north = PoiRelativeBearingDeg(0.5, 0.5, 0.5, 0.4, 0);
            var northeast = PoiRelativeBearingDeg(0.5, 0.5, 0.6, 0.4, 0, 2000, 1000);
            var wrap = PoiRelativeBearingDeg(0.5, 0.5, 0.5, 0.4, 350);
            var same = PoiRelativeBearingDeg(0.5, 0.5, 0.5, 0.5, 0);
            var invalid = PoiRelativeBearingDeg(0.5, 0.5, 0.6, 0.5, double.NaN);
            Check("POI bearing math: east=+90, north=0, NE aspect 63.43, heading wrap +10, same/NaN null",
                east is double e && Math.Abs(e - 90) < 1e-6
                && north is double n && Math.Abs(n) < 1e-6
                && northeast is double neRel && Math.Abs(neRel - Math.Atan2(200, 100) * 180.0 / Math.PI) < 1e-6
                && wrap is double w && Math.Abs(w - 10) < 1e-6
                && same is null && invalid is null);
            var fkSnap = new TelemetrySnapshot { Valid = true };
            var fkAtt = default(AttitudeSolution);
            var fkOpt = new HudOptions();
            var fkCal = new HudCalibration();
            var kNone = FrameKey(fkSnap, fkAtt, fkOpt, fkCal, true, false);
            fkOpt.PoiRelBearingDeg = 0;
            var kZero = FrameKey(fkSnap, fkAtt, fkOpt, fkCal, true, false);
            fkOpt.PoiRelBearingDeg = 12;
            var k12 = FrameKey(fkSnap, fkAtt, fkOpt, fkCal, true, false);
            fkOpt.PoiRelBearingDeg = null;
            var kNoneAgain = FrameKey(fkSnap, fkAtt, fkOpt, fkCal, true, false);
            Check("frame key includes POI bearing appear/change/clear", kNone != kZero && kZero != k12 && kNone == kNoneAgain);
        }

        RunOverspeedWarningSelfTests();
        RunTerrainImpactSelfTests();
        Console.WriteLine("selftest done");
        return Environment.ExitCode;
    }

    /// <summary>
    /// VNE/MNE predictive overspeed warning + aircraft-limits table + iasAccel workbench field.
    /// Kept in SelfTest.cs so the old ScopeTest assertions above stay untouched.
    /// </summary>
    private static void RunOverspeedWarningSelfTests()
    {
        static bool Near(double a, double b, double eps = 1e-6) => Math.Abs(a - b) < eps;

        // ---- aircraft-limits.json (embedded VNE/MNE defaults from the WTSpeeder FM snapshot) ----
        AircraftLimitDb.Reload();
        Check("vne-db: embedded limits table has >1200 normalized keys", AircraftLimitDb.Count > 1200);
        Check("vne-db: f_16a_block_10 VNE=1555 MNE=2.2",
            AircraftLimitDb.TryGet("f_16a_block_10", out var limF16)
            && Near(limF16.VneIasKmh, 1555) && Near(limF16.VneMach, 2.2));
        Check("vne-db: a_10a alias resolves to a_10a_early (874 / 0.8)",
            AircraftLimitDb.TryGet("a_10a", out var limA10)
            && Near(limA10.VneIasKmh, 874) && Near(limA10.VneMach, 0.8));
        Check("vne-db: f_15ex VNE=1629 MNE=2.55 (not the generic 1400 / 1.80 fallback)",
            AircraftLimitDb.TryGet("f_15ex", out var limF15ex)
            && Near(limF15ex.VneIasKmh, 1629) && Near(limF15ex.VneMach, 2.55));
        Check("vne-db: hyphen/underscore spelling is normalized",
            AircraftLimitDb.TryGet("fa-18e-block-2", out var limHornet)
            && Near(limHornet.VneIasKmh, 1497) && Near(limHornet.VneMach, 2.1));
        Check("vne-db: source commit is recorded", AircraftLimitDb.UpstreamCommit.StartsWith("c135d6f7"));

        // ---- EffectiveSettings: VNE/MNE resolution order + defaults ----
        var limCfg = new HudConfig();
        limCfg.PerVehicleOverrides.Clear();
        var emptyProfile = new AirframeProfile();
        Check("vne-settings: default lookahead t = 5 s", Near(EffectiveSettings.OverspeedLookaheadS(limCfg, "f_16a_block_10"), 5.0));
        Check("vne-settings: default IAS margin = 15 km/h", Near(EffectiveSettings.OverspeedMarginKmh(limCfg, "f_16a_block_10"), 15.0));
        Check("vne-settings: default Mach margin = 0.02", Near(EffectiveSettings.OverspeedMarginMach(limCfg, "f_16a_block_10"), 0.02));
        Check("vne-settings: table VNE 1555 / MNE 2.2",
            Near(EffectiveSettings.VneIasKmh(limCfg, "f_16a_block_10", emptyProfile), 1555)
            && Near(EffectiveSettings.VneMach(limCfg, "f_16a_block_10", emptyProfile), 2.2));
        Check("vne-settings: cockpit VNE (m/s) wins over table",
            Near(EffectiveSettings.VneIasKmh(limCfg, "f_16a_block_10", emptyProfile, 400), 1440));
        Check("vne-settings: cockpit VNE does not overwrite MNE",
            Near(EffectiveSettings.VneMach(limCfg, "f_16a_block_10", emptyProfile), 2.2));
        var manualProfile = new AirframeProfile { VneIas = 1500, VneMach = 2.5 };
        Check("vne-settings: manual airframe vneIas/vneMach override table",
            Near(EffectiveSettings.VneIasKmh(limCfg, "f_16a_block_10", manualProfile), 1500)
            && Near(EffectiveSettings.VneMach(limCfg, "f_16a_block_10", manualProfile), 2.5));
        Check("vne-settings: cockpit VNE is highest priority over manual airframe vneIas",
            Near(EffectiveSettings.VneIasKmh(limCfg, "f_16a_block_10", manualProfile, 400), 1440));
        Check("vne-settings: cockpit VNE leaves manual airframe vneMach untouched",
            Near(EffectiveSettings.VneMach(limCfg, "f_16a_block_10", manualProfile), 2.5));
        Check("vne-settings: cockpit-only VNE never synthesizes MNE",
            Near(EffectiveSettings.VneIasKmh(limCfg, "zzz_none", emptyProfile, 400), 1440)
            && EffectiveSettings.VneMach(limCfg, "zzz_none", emptyProfile) == 0);
        Check("vne-settings: manual MNE does not invent a VNE",
            EffectiveSettings.VneIasKmh(limCfg, "zzz_none", new AirframeProfile { VneMach = 2.5 }) == 0
            && Near(EffectiveSettings.VneMach(limCfg, "zzz_none", new AirframeProfile { VneMach = 2.5 }), 2.5));
        limCfg.PerVehicleOverrides["f_16a_block_10"] = new Dictionary<string, double>
        {
            ["row.overspeedLookahead"] = 3.0,
            ["row.overspeedMarginIas"] = 10,
            ["row.overspeedMarginMach"] = 0.01,
        };
        Check("vne-settings: per-airframe t/Δ overrides",
            Near(EffectiveSettings.OverspeedLookaheadS(limCfg, "f_16a_block_10"), 3.0)
            && Near(EffectiveSettings.OverspeedMarginKmh(limCfg, "f_16a_block_10"), 10)
            && Near(EffectiveSettings.OverspeedMarginMach(limCfg, "f_16a_block_10"), 0.01));
        Check("vne-settings: unknown vehicle has no VNE/MNE",
            EffectiveSettings.VneIasKmh(limCfg, "zzz_none", emptyProfile) == 0
            && EffectiveSettings.VneMach(limCfg, "zzz_none", emptyProfile) == 0);

        // 1.0.2: the global default fixed floor 1400/1.80 must not clamp a real VNE/MNE
        // (F-15EX was alerting at Mach 2.03 although its table says 1629 km/h / 2.55).
        var fallbackCfg = new HudConfig();
        fallbackCfg.PerVehicleOverrides.Clear();
        Check("vne-fallback: F-15EX table 1629/2.55 ignores the 1400/1.80 global default",
            Near(EffectiveSettings.OverspeedFallbackIas(fallbackCfg, "f_15ex", emptyProfile, 1629), 0)
            && Near(EffectiveSettings.OverspeedFallbackMach(fallbackCfg, "f_15ex", emptyProfile, 2.55), 0));
        Check("vne-fallback: global 1400/1.80 still applies when VNE/MNE are missing",
            Near(EffectiveSettings.OverspeedFallbackIas(fallbackCfg, "zzz_none", emptyProfile, 0), 1400)
            && Near(EffectiveSettings.OverspeedFallbackMach(fallbackCfg, "zzz_none", emptyProfile, 0), 1.8));
        var explicitFixed = new AirframeProfile { OverspeedIas = 1300, OverspeedMach = 1.9 };
        Check("vne-fallback: explicit per-aircraft fixed thresholds still participate with VNE/MNE",
            Near(EffectiveSettings.OverspeedFallbackIas(fallbackCfg, "f_15ex", explicitFixed, 1629), 1300)
            && Near(EffectiveSettings.OverspeedFallbackMach(fallbackCfg, "f_15ex", explicitFixed, 2.55), 1.9));
        fallbackCfg.PerVehicleOverrides["f_15ex"] = new Dictionary<string, double> { ["row.overspeedMach"] = 2.0 };
        Check("vne-fallback: per-vehicle row.overspeedMach override participates with MNE",
            Near(EffectiveSettings.OverspeedFallbackMach(fallbackCfg, "f_15ex", emptyProfile, 2.55), 2.0));
        fallbackCfg.PerVehicleOverrides.Clear();

        // ---- pure trigger math ----
        OverspeedInput In(double ias, double mach, double aIas, double aMach,
            double vne = 1555, double mne = 2.2, double fixedIas = 1400, double fixedMach = 1.8,
            double t = 5, double marginIas = 15, double marginMach = 0.02) =>
            new(ias, mach, aIas, aMach, vne, mne, fixedIas, fixedMach, t, marginIas, marginMach);

        var dDyn = OverspeedWarning.Evaluate(In(1345, 0, 40, 0));
        Check("vne-math: dynamic IAS threshold 1340 fires before fixed 1400",
            dDyn.RawAlert && dDyn.IasDynamic && !dDyn.IasFixed
            && Near(dDyn.IasDynamicThreshold, 1340) && Near(dDyn.IasFixedThreshold, 1400)
            && Near(dDyn.IasEffectiveThreshold, 1340) && dDyn.Rules == "ias-dyn");

        var dFixed = OverspeedWarning.Evaluate(In(1410, 0, 5, 0));
        Check("vne-math: low accel -> fixed IAS 1400 fires first (dyn 1515)",
            dFixed.RawAlert && dFixed.IasFixed && !dFixed.IasDynamic
            && Near(dFixed.IasDynamicThreshold, 1515) && Near(dFixed.IasEffectiveThreshold, 1400)
            && dFixed.Rules == "ias-fixed");

        Check("vne-math: just below both thresholds is safe",
            !OverspeedWarning.Evaluate(In(1339, 0, 40, 0)).RawAlert);
        var dNeg = OverspeedWarning.Evaluate(In(1545, 0, -50, 0));
        Check("vne-math: negative acceleration clamps to 0 (dyn = VNE - Δ = 1540, not >VNE)",
            Near(dNeg.IasDynamicThreshold, 1540) && dNeg.RawAlert);
        var dCap = OverspeedWarning.Evaluate(In(1245, 0, 500, 0));
        Check("vne-math: acceleration is capped at 60 km/h/s (dyn 1240)",
            Near(dCap.IasDynamicThreshold, 1240) && dCap.IasDynamic);

        var dClamp = OverspeedWarning.Evaluate(In(860, 0, 0, 0, vne: 874, mne: 0.8, fixedIas: 1400, fixedMach: 1.8));
        Check("vne-math: fixed fallback above VNE is clamped to VNE (874), dyn 859 wins",
            Near(dClamp.IasFixedThreshold, 874) && Near(dClamp.IasDynamicThreshold, 859)
            && dClamp.IasDynamic && !dClamp.IasFixed && Near(dClamp.IasEffectiveThreshold, 859));

        var dMachDyn = OverspeedWarning.Evaluate(In(0, 1.94, 0, 0.05, fixedMach: 2.0));
        Check("vne-math: Mach dynamic 1.93 fires before fixed 2.0",
            dMachDyn.RawAlert && dMachDyn.MachDynamic && !dMachDyn.MachFixed
            && Near(dMachDyn.MachDynamicThreshold, 1.93) && Near(dMachDyn.MachEffectiveThreshold, 1.93)
            && dMachDyn.Rules == "mach-dyn");
        var dMachFix = OverspeedWarning.Evaluate(In(0, 1.81, 0, 0.05, fixedMach: 1.8));
        Check("vne-math: low accel -> fixed Mach 1.8 fires first (dyn 1.93)",
            dMachFix.RawAlert && dMachFix.MachFixed && !dMachFix.MachDynamic
            && Near(dMachFix.MachEffectiveThreshold, 1.8));

        var dNoLimits = OverspeedWarning.Evaluate(In(1500, 2.0, 0, 0, vne: 0, mne: 0, fixedIas: 0, fixedMach: 0));
        Check("vne-math: no VNE/MNE/fixed data -> no alert, both axes unavailable",
            !dNoLimits.RawAlert && !dNoLimits.HasIas && !dNoLimits.HasMach);
        var dVneOnly = OverspeedWarning.Evaluate(In(500, 0.9, 0, 0, vne: 1440, mne: 0, fixedIas: 1400, fixedMach: 0));
        Check("vne-math: VNE alone never enables the Mach dynamic path (no reverse-derived MNE)",
            dVneOnly.HasIas && !dVneOnly.HasMach && !dVneOnly.MachDynamic && !dVneOnly.MachFixed
            && !dVneOnly.RawAlert);
        var dFixedOnly = OverspeedWarning.Evaluate(In(1400, 1.81, 0, 0, vne: 0, mne: 0, fixedIas: 1400, fixedMach: 1.8));
        Check("vne-math: missing VNE/MNE falls back to absolute fixed thresholds only",
            dFixedOnly.RawAlert && dFixedOnly.IasFixed && dFixedOnly.MachFixed
            && !dFixedOnly.IasDynamic && !dFixedOnly.MachDynamic
            && dFixedOnly.Rules == "ias-fixed+mach-fixed");
        var f15Safe = OverspeedWarning.Evaluate(new OverspeedInput(1253, 2.03, 0, 0, 1629, 2.55, 0, 0, 5, 15, 0.02));
        var f15Hot = OverspeedWarning.Evaluate(new OverspeedInput(1500, 2.54, 0, 0, 1629, 2.55, 0, 0, 5, 15, 0.02));
        Check("vne-math: F-15EX safe at Mach 2.03; Mach 2.54 triggers Mach-dyn 2.53 (no fixed clamp)",
            !f15Safe.RawAlert && f15Hot.RawAlert && f15Hot.MachDynamic && !f15Hot.MachFixed
            && Near(f15Hot.MachDynamicThreshold, 2.53) && f15Hot.Rules == "mach-dyn");
        Check("vne-math: t=0 still keeps VNE-Δ and fixed floor",
            OverspeedWarning.Evaluate(In(1541, 0, 40, 0, t: 0)).IasDynamic
            && Near(OverspeedWarning.Evaluate(In(1541, 0, 40, 0, t: 0)).IasDynamicThreshold, 1540));

        // ---- state machine: on-delay, release hysteresis, off-delay, vehicle reset ----
        var mon = new OverspeedMonitor();
        var hot = In(1345, 0, 40, 0);
        Check("overspeed-monitor: short spike below on-delay does not alert", !mon.Update(hot, 0.05, "f_16a_block_10"));
        Check("overspeed-monitor: sustained 0.12 s lights alert", mon.Update(hot, 0.08, "f_16a_block_10"));
        var edge = hot with { IasKmh = 1335 }; // below alert 1340 but above release 1330
        Check("overspeed-monitor: hysteresis holds alert at 1335", mon.Update(edge, 0.5, "f_16a_block_10"));
        Check("overspeed-monitor: clears after 0.30 s below release threshold", !mon.Update(hot with { IasKmh = 1300 }, 0.31, "f_16a_block_10"));
        mon.Update(hot, 0.2, "f_16a_block_10");
        Check("overspeed-monitor: vehicle change resets alert", !mon.Update(hot, 0.1, "other_plane"));
        Check("overspeed-monitor: new vehicle can alert after on-delay", mon.Update(hot, 0.05, "other_plane"));
        mon.Reset();
        Check("overspeed-monitor: Reset clears state", !mon.Alert);

        // ---- iasAccel exposed to workbench ----
        Check("iasAccel: catalog entry exists", HudFieldCatalog.ByName.ContainsKey("iasAccel")
            && HudFieldCatalog.ByName["iasAccel"].Unit == "m/s²");
        Check("iasAccel: HudFields maps TelemetrySnapshot.IasAccelMs2",
            HudFields.TryGet("iasAccel", new TelemetrySnapshot { IasAccelMs2 = 2.5 }, out var iv)
            && iv.Kind == HudValueKind.Number && Near(iv.Number, 2.5));
        // ---- 4K overlay render gear (MFD Enum row; auto 0.0 default / native 1.0 / balanced 0.75 / performance 0.5) ----
        var gearCfg = new WtHud.Hud.HudConfig();
        Check("overlay gear: default is AUTO (0.0)", Near(gearCfg.OverlayRenderScale, 0.0));
        var gearRow = WtHud.UI.Mfd.MfdPages.Build().SelectMany(p => p.Items)
            .FirstOrDefault(i => i.LabelKey == "row.overlayScale");
        Check("overlay gear: MFD row is a 4-choice Enum (native/auto/balanced/performance)",
            gearRow is { Kind: WtHud.UI.Mfd.ItemKind.Enum } && gearRow.Choices is { Length: 4 }
            && gearRow.Choices[0] == "overlay.scale.native"
            && gearRow.Choices[1] == "overlay.scale.auto"
            && gearRow.Choices[2] == "overlay.scale.balanced"
            && gearRow.Choices[3] == "overlay.scale.performance"
            && gearRow.GetChoice is not null && gearRow.SetChoice is not null);
        bool gearMapOk = gearRow?.SetChoice is not null;
        if (gearRow?.SetChoice is not null)
        {
            gearRow.SetChoice(gearCfg, 0); bool gNative = Near(gearCfg.OverlayRenderScale, 1.0) && gearRow.GetChoice!(gearCfg) == 0;
            gearRow.SetChoice(gearCfg, 1); bool gAuto = Near(gearCfg.OverlayRenderScale, 0.0) && gearRow.GetChoice!(gearCfg) == 1;
            gearRow.SetChoice(gearCfg, 2); bool gBalanced = Near(gearCfg.OverlayRenderScale, 0.75) && gearRow.GetChoice!(gearCfg) == 2;
            gearRow.SetChoice(gearCfg, 3); bool gPerf = Near(gearCfg.OverlayRenderScale, 0.5) && gearRow.GetChoice!(gearCfg) == 3;
            gearMapOk &= gNative && gAuto && gBalanced && gPerf;
        }
        Check("overlay gear: 原生=1.0 / 自动=0.0 / 平衡=0.75 / 性能=0.5 round-trip through Enum choices", gearMapOk);
        Check("overlay auto gear: native stays native when light; steps down under Present pressure and recovers",
            Near(WtHud.Overlay.OverlayWindow.NextAutoGear(1.0f, 0.1, 0.2), 1.0f)
            && Near(WtHud.Overlay.OverlayWindow.NextAutoGear(1.0f, 30.0, 60.0), 0.75f)
            && Near(WtHud.Overlay.OverlayWindow.NextAutoGear(0.75f, 30.0, 60.0), 0.5f)
            && Near(WtHud.Overlay.OverlayWindow.NextAutoGear(1.0f, 100.0, 200.0), 0.5f)
            && Near(WtHud.Overlay.OverlayWindow.NextAutoGear(0.5f, 3.0, 8.0), 0.75f)
            && Near(WtHud.Overlay.OverlayWindow.NextAutoGear(0.75f, 3.0, 8.0), 1.0f)
            && Near(WtHud.Overlay.OverlayWindow.NextAutoGear(1.0f, 12.0, 20.0), 1.0f));
        Check("iasAccel: expression evaluates from snapshot",
            Near(HudExpression.CompileCached("iasAccel * 3.6")
                .Evaluate(new HudEvalContext { Snapshot = new TelemetrySnapshot { IasAccelMs2 = 2.5 } }).AsNumber(), 9.0));
    }

    /// <summary>
    /// Terrain-impact prediction feed / decision / monitor / official incremental Cross overlay.
    /// </summary>
    private static void RunTerrainImpactSelfTests()
    {
        static bool Near(double a, double b, double eps = 1e-6) => Math.Abs(a - b) < eps;
        static TerrainImpactProfile Profile(double[] agl, double dt = 0.25) => new()
        {
            Valid = true, DtS = dt, HorizonS = (agl.Length - 1) * dt, AglM = agl,
        };
        static double[] Curve(Func<double, double> f, int n = 81, double dt = 0.25)
        {
            var a = new double[n];
            for (int i = 0; i < n; i++) a[i] = f(i * dt);
            return a;
        }

        // ---- feed parsing: optional "impact" object ----
        var feedImpact = AglFeedReader.ParseSample("""
        {"schema":1,"valid":true,"updatedUtc":"2026-12-26T02:00:00Z","mapId":"air_afghan",
         "aircraft":"f_16c_block_52_aesa","x":0.5,"y":0.5,"heightM":600,
         "terrainElevationM":300,"terrainAglM":300,"radioAltM":null,"source":"terrain",
         "impact":{"valid":true,"method":"straight-vector","dtS":0.25,"horizonS":20,"trackDeg":275,
                   "groundSpeedMs":250,"tasKmh":720,"aglM":[300,290,280,270,260,250,240,230,220,210]}}
        """);
        Check("impact-feed: impact profile parsed with AGL curve",
            feedImpact is { Valid: true, Impact: { Valid: true } } fif && fif.Impact!.AglM.Length == 10
            && Near(fif.Impact.AglM[0], 300) && Near(fif.Impact.DtS, 0.25)
            && fif.Impact.TrackDeg is double td && Near(td, 275)
            && fif.Impact.TasKmh is double ftk && Near(ftk, 720));
        var feedImpactBad = AglFeedReader.ParseSample("""
        {"valid":true,"updatedUtc":"2026-12-26T02:00:00Z","mapId":"air_afghan","terrainAglM":300,
         "impact":{"valid":false,"error":"no heading"}}
        """);
        Check("impact-feed: invalid prediction is carried as invalid, never an alert",
            feedImpactBad is { Impact: { Valid: false } } && feedImpactBad.Impact!.Error == "no heading");
        var feedOld = AglFeedReader.ParseSample("""
        {"valid":true,"updatedUtc":"2026-12-26T02:00:00Z","mapId":"air_afghan","terrainAglM":300}
        """);
        Check("impact-feed: old feed without impact still parses (Impact null)", feedOld is { Valid: true, Impact: null });

        // ---- settings from hud-variables.json (defaults / overrides / clamps / switch) ----
        string tmp = Path.Combine(Path.GetTempPath(), "wthud-impact-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(tmp);
            TerrainImpactSettings.ResetCache();
            var dflt = TerrainImpactSettings.Load(tmp);
            Check("impact-settings: defaults on / lead 5 / clearance 50",
                dflt.Enabled && Near(dflt.LeadS, 5) && Near(dflt.ClearanceM, 50));
            File.WriteAllText(Path.Combine(tmp, "hud-variables.json"),
                """{"schemaVersion":1,"variables":{"terrain_impact_enabled":{"type":"bool","value":"false"},"terrain_impact_lead_s":{"type":"number","value":"12"},"terrain_impact_clearance_m":{"type":"number","value":"35"}}}""");
            TerrainImpactSettings.ResetCache();
            var custom = TerrainImpactSettings.Load(tmp);
            Check("impact-settings: MFD variables override defaults",
                !custom.Enabled && Near(custom.LeadS, 12) && Near(custom.ClearanceM, 35));
            File.WriteAllText(Path.Combine(tmp, "hud-variables.json"),
                """{"schemaVersion":1,"variables":{"terrain_impact_lead_s":{"type":"number","value":"99"},"terrain_impact_clearance_m":{"type":"number","value":"999"}}}""");
            TerrainImpactSettings.ResetCache();
            var clamped = TerrainImpactSettings.Load(tmp);
            Check("impact-settings: n clamped to 20 s, clearance to 300 m",
                clamped.Enabled && Near(clamped.LeadS, 20) && Near(clamped.ClearanceM, 300));
            File.WriteAllText(Path.Combine(tmp, "hud-variables.json"),
                """{"schemaVersion":1,"variables":{"terrain_impact_lead_s":{"type":"number","value":"2"}}}""");
            TerrainImpactSettings.ResetCache();
            var lowN = TerrainImpactSettings.Load(tmp);
            Check("impact-settings: n=2 allowed (range 2–20; no forced floor)", Near(lowN.LeadS, 2.0));
        }
        finally
        {
            try { Directory.Delete(tmp, recursive: true); } catch { }
            TerrainImpactSettings.ResetCache();
        }

        // ---- pure decision ----
        var s8 = new TerrainImpactSettings(true, 8, 50);
        var flatDown = Profile(Curve(t => 100 - 10 * t));          // AGL reaches 50 at t=5 s
        var flat6 = Profile(Curve(t => 100 - (50.0 / 6.0) * t));    // AGL 100→50 at t=6 s
        var d5 = TerrainImpactWarning.Evaluate(flatDown, s8);
        Check("impact-math: AGL 100→50 across 5 s => TTI 5.0, alert with lead 8",
            d5.Valid && d5.RawAlert && Near(d5.TtiS, 5.0) && Near(d5.ThresholdM, 50) && Near(d5.CurrentAglM, 100));
        var dLead45 = TerrainImpactWarning.Evaluate(flatDown, new TerrainImpactSettings(true, 4.5, 50));
        Check("impact-math: TTI 5 > lead 4.5 => no alert (no 5 s floor; TTI still reported for hysteresis)",
            dLead45.Valid && !dLead45.RawAlert && Near(dLead45.TtiS, 5.0) && Near(dLead45.LeadS, 4.5));
        var flatLow = Profile(Curve(_ => 20, 33));
        Check("impact-math: already below clearance on flat terrain => no permanent alert",
            !TerrainImpactWarning.Evaluate(flatLow, s8).RawAlert);
        var lowDown = Profile(Curve(t => 20 - 10 * t, 33));        // low-level descent, hits 0 at t=2 s
        var dLow = TerrainImpactWarning.Evaluate(lowDown, s8);
        Check("impact-math: already low + descending => physical-contact TTI 2.0 s",
            dLow.Valid && dLow.RawAlert && Near(dLow.TtiS, 2.0) && Near(dLow.ThresholdM, 0));
        var lowClimb = Profile(Curve(t => 20 + 5 * t, 33));
        Check("impact-math: already low but climbing away => no alert",
            !TerrainImpactWarning.Evaluate(lowClimb, s8).RawAlert);
        Check("impact-math: high flat terrain => no alert",
            !TerrainImpactWarning.Evaluate(Profile(Curve(_ => 300, 33)), s8).RawAlert);
        // Speed-dependent effective lead with the new default n=5: TTI 5.5 s is clear at 450 km/h
        // (lead 5 s) but alerts at 900 km/h (lead 5 + 1.05 = 6.05 s).
        var s5 = new TerrainImpactSettings(true, 5, 50);
        var slowTti = Profile(Curve(t => 100 - (50.0 / 5.5) * t)); slowTti.TasKmh = 450;
        var fastTti = Profile(Curve(t => 100 - (50.0 / 5.5) * t)); fastTti.TasKmh = 900;
        var dSlow10 = TerrainImpactWarning.Evaluate(slowTti, s5);
        var dFast10 = TerrainImpactWarning.Evaluate(fastTti, s5);
        Check("impact-speed: default n=5: TAS 900 raises effective lead 5→6.05 s, so TTI 5.5 s alerts (450 km/h stays clear)",
            dSlow10.Valid && !dSlow10.RawAlert && Near(dSlow10.LeadS, 5.0) && Near(dSlow10.SpeedBonusS, 0.0)
            && dFast10.Valid && dFast10.RawAlert && Near(dFast10.TtiS, 5.5)
            && Near(dFast10.LeadS, 6.05) && Near(dFast10.BaseLeadS, 5.0)
            && Near(dFast10.SpeedKmh, 900.0) && Near(dFast10.SpeedBonusS, 1.05)
            && Near(TerrainImpactWarning.BlinkSpeed(5.5, 6.05), 3.2 + 8.8 * 0.55 / 4.05, 1e-6));
        var fallbackSpeed = Profile(Curve(_ => 300, 33)); fallbackSpeed.GroundSpeedMs = 250; fallbackSpeed.TasKmh = null;
        var dFallback = TerrainImpactWarning.Evaluate(fallbackSpeed, s8);
        Check("impact-speed: gentler bonus 0.35 s / 100 km/h above 600 (900→+1.05, 1200→+2.1, 1500→+3.15); ground-speed fallback",
            Near(TerrainImpactWarning.SpeedBonusFor(600), 0) && Near(TerrainImpactWarning.SpeedBonusFor(450), 0)
            && Near(TerrainImpactWarning.SpeedBonusFor(900), 1.05) && Near(TerrainImpactWarning.SpeedBonusFor(1200), 2.1)
            && Near(TerrainImpactWarning.SpeedBonusFor(1500), 3.15)
            && Near(dFallback.SpeedKmh, 900.0) && Near(dFallback.SpeedBonusS, 1.05));
        Check("impact-math: disabled switch / null / invalid profile => no alert",
            !TerrainImpactWarning.Evaluate(flatDown, new TerrainImpactSettings(false, 8, 50)).RawAlert
            && !TerrainImpactWarning.Evaluate(null, s8).RawAlert
            && !TerrainImpactWarning.Evaluate(new TerrainImpactProfile { Valid = false }, s8).RawAlert);

        // ---- monitor: 0.15 s on-delay, +1 s release hysteresis, 0.35 s off-delay, immediate off ----
        var mon = new TerrainImpactMonitor();
        Check("impact-monitor: 0.10 s below on-delay does not alert", !mon.Update(flatDown, s8, 0.10));
        Check("impact-monitor: sustained 0.15 s alerts", mon.Update(flatDown, s8, 0.10));
        var sLead4 = new TerrainImpactSettings(true, 4, 50);
        Check("impact-monitor: +1 s hysteresis keeps alert at TTI 5 with lead 4", mon.Update(flatDown, sLead4, 0.5));
        Check("impact-monitor: TTI 6 with lead 4 stays for 0.30 s off-delay", mon.Update(flat6, sLead4, 0.30));
        Check("impact-monitor: clears after 0.35 s beyond hysteresis", !mon.Update(flat6, sLead4, 0.10));
        mon.Update(flatDown, s8, 0.5);
        Check("impact-monitor: switch off clears immediately", !mon.Update(flatDown, new TerrainImpactSettings(false, 8, 50), 0.1));

        // ---- runtime variable separate from PULL UP ----
        var rtImpact = HudRuntimeVariables.Create(HudClockVariables.Create(), new HudRuntimeState { TerrainImpact = true });
        var rtPull = HudRuntimeVariables.Create(HudClockVariables.Create(), new HudRuntimeState { PullUp = true });
        Check("runtime: alert_terrain_impact is a separate runtime bool from alert_pullup",
            HudRuntimeVariables.Contains("alert_terrain_impact")
            && rtImpact["alert_terrain_impact"].AsBool() && !rtImpact["alert_pullup"].AsBool()
            && rtPull["alert_pullup"].AsBool() && !rtPull["alert_terrain_impact"].AsBool());

        // ---- official incremental Cross overlay: X, big, ringless, centered, blinking, gated ----
        string? overlayPath = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "configs", "incremental", "terrain-impact", "hud-units.json"),
            Path.Combine(Environment.CurrentDirectory, "configs", "incremental", "terrain-impact", "hud-units.json"),
        }.FirstOrDefault(File.Exists);
        HudUnitDocument? overlayDoc = overlayPath is not null ? HudUnitDocument.Load(overlayPath) : null;
        if (overlayDoc is null)
        {
            overlayDoc = HudUnitDocument.FromJson("""
            {"schemaVersion":1,"id":"official.terrain-impact","units":[{"id":"official.terrain-impact.cross",
             "source":"official.terrain-impact","role":"Alert","primitive":"Cross","placement":{"anchor":"Center","offsetYDeg":-4.0,"aimOffsetYDeg":0.0,"visibleInAim":true},
             "animationId":"warning-flash","visible":true,"color":"#70FF88",
             "data":{"sizeDeg":"10.5","style":"x","gapDeg":"1.2","lineWidth":"5.5","showRing":"false","visibleExpression":"alert_terrain_impact",
                     "animationSpeedExpression":"terrain_impact_blink_speed","animationSteadyExpression":"terrain_impact_steady"}}]}
            """);
        }
        var extra = new HashSet<string>(HudRuntimeVariables.Names, StringComparer.OrdinalIgnoreCase);
        var overlayErrors = overlayDoc!.Validate(extra);
        var unitRec = overlayDoc.Units.FirstOrDefault(u => u.Id == "official.terrain-impact.cross");
        Check("overlay: official unit validates (Cross, x, ring off, big, warning-flash, runtime-gated)",
            overlayErrors.Count == 0 && unitRec is not null
            && overlayDoc.Validate().Count == 0
            && unitRec.Primitive == HudUnitPrimitive.Cross && unitRec.AnimationId == "warning-flash"
            && unitRec.Data.TryGetValue("showRing", out var ring) && ring == "false"
            && unitRec.Data.TryGetValue("style", out var st) && st == "x"
            && unitRec.Data.TryGetValue("sizeDeg", out var sd) && double.TryParse(sd, NumberStyles.Any, CultureInfo.InvariantCulture, out var sizeV) && sizeV >= 9.0
            && unitRec.Data.TryGetValue("visibleExpression", out var ve) && ve == "alert_terrain_impact"
            && unitRec.Data.TryGetValue("animationSpeedExpression", out var ase) && ase == "terrain_impact_blink_speed"
            && unitRec.Data.TryGetValue("animationSteadyExpression", out var ast) && ast == "terrain_impact_steady");

        List<HudPrim> PresentCross(bool impact, bool pullUp, double t, bool aim = false,
            double tti = double.NaN, double blinkSpeed = 3.2, bool steady = false)
        {
            var prims = new List<HudPrim>();
            new HudPresentationLayer().Present(overlayDoc!.Units.Select(u => u.ToUnit()), new HudPresentationContext
            {
                WidthPx = 1280, HeightPx = 720, PxPerDeg = 16,
                AimMode = aim,
                AnimationTimeSeconds = t,
                Eval = new HudEvalContext
                {
                    Snapshot = new TelemetrySnapshot { Valid = true },
                    Variables = HudRuntimeVariables.Create(HudClockVariables.Create(),
                        new HudRuntimeState
                        {
                            TerrainImpact = impact, PullUp = pullUp,
                            TerrainImpactTtiS = tti, TerrainImpactBlinkSpeed = blinkSpeed, TerrainImpactSteady = steady,
                        }),
                },
            }, prims);
            return prims;
        }
        var on = PresentCross(true, false, 0.1);    // warning-flash speed 3.2: t=0.1 -> on
        var off = PresentCross(true, false, 0.4);   // t=0.4 -> off
        var pullOnly = PresentCross(false, true, 0.1);
        var idle = PresentCross(false, false, 0.1);
        double minX = on.Count > 0 ? on.Min(p => p.Points.Min(pt => pt.X)) : 0;
        double maxX = on.Count > 0 ? on.Max(p => p.Points.Max(pt => pt.X)) : 0;
        double minY = on.Count > 0 ? on.Min(p => p.Points.Min(pt => pt.Y)) : 0;
        double maxY = on.Count > 0 ? on.Max(p => p.Points.Max(pt => pt.Y)) : 0;
        double cx = (minX + maxX) * 0.5, cy = (minY + maxY) * 0.5;
        Check("overlay: Cross = 4 X arms, NO ring/circle, big & centered; blinking & gated by alert_terrain_impact",
            on.Count == 4 && on.All(p => p.Kind == HudPrimKind.Line && p.Color.A > 200)
            && off.Count == 0 && pullOnly.Count == 0 && idle.Count == 0
            && (maxX - minX) > 280 && (maxY - minY) > 280
            && Near(cx, 640.0, 0.05) && Near(cy, 296.0, 0.05));
        // User screenshot (2730x1536): game mouse-aim reticle centre ≈ (1358, 631.5) → 1280x720
        // equivalent y≈296.0.  offsetYDeg=-4.0 → 360-64=296.0.  aimOffsetYDeg=0 keeps that height
        // when zoomed (game reticle stays at the cursor's screen position; noseRef moves instead).
        var aimCross = PresentCross(true, false, 0.1, aim: true);
        double aimMinY = aimCross.Count > 0 ? aimCross.Min(p => p.Points.Min(pt => pt.Y)) : 0;
        double aimMaxY = aimCross.Count > 0 ? aimCross.Max(p => p.Points.Max(pt => pt.Y)) : 0;
        double aimCy = (aimMinY + aimMaxY) * 0.5;
        Check("overlay: Cross centre at game-reticle height (y≈296, est & aim)",
            aimCross.Count == 4 && Near(aimCy, 296.0, 0.05));

        // ---- dynamic blink: faster as TTI approaches; solid when TTI <= 2 s ----
        Check("impact-blink: steady only within 2 s; speed ramps 3.2@lead → 12@2s",
            TerrainImpactWarning.ShouldSteady(1.5) && TerrainImpactWarning.ShouldSteady(2.0)
            && !TerrainImpactWarning.ShouldSteady(2.01) && !TerrainImpactWarning.ShouldSteady(double.NaN)
            && Near(TerrainImpactWarning.BlinkSpeed(8.0, 8.0), 3.2, 1e-9)
            && Near(TerrainImpactWarning.BlinkSpeed(5.0, 8.0), 7.6, 1e-9)
            && Near(TerrainImpactWarning.BlinkSpeed(3.0, 8.0), 3.2 + 8.8 * 5.0 / 6.0, 1e-9)
            && Near(TerrainImpactWarning.BlinkSpeed(2.0, 8.0), 12.0, 1e-9)
            && Near(TerrainImpactWarning.BlinkSpeed(1.0, 8.0), 12.0, 1e-9)
            && Near(TerrainImpactWarning.BlinkSpeed(9.5, 8.0), 3.2, 1e-9));
        // At t=0.15 s: Speed 3.2 → phase 0.48 (ON); Speed 7.6 (TTI 5 s, lead 8) → phase 1.14 (OFF).
        var slowOn = PresentCross(true, false, 0.15, tti: 8.0, blinkSpeed: 3.2, steady: false);
        var fastOff = PresentCross(true, false, 0.15, tti: 5.0, blinkSpeed: 7.6, steady: false);
        Check("impact-blink: Cross blinks faster as TTI decreases (HudAnimate speed expression)",
            slowOn.Count == 4 && fastOff.Count == 0);
        var st1 = PresentCross(true, false, 0.15, tti: 1.5, blinkSpeed: 12.0, steady: true);
        var st2 = PresentCross(true, false, 0.40, tti: 1.5, blinkSpeed: 12.0, steady: true);
        var st3 = PresentCross(true, false, 0.55, tti: 1.5, blinkSpeed: 12.0, steady: true);
        var offIfNotSteady = PresentCross(true, false, 0.15, tti: 1.5, blinkSpeed: 12.0, steady: false);
        Check("impact-blink: very close (TTI≤2 s) Cross stays solid at all phases",
            st1.Count == 4 && st2.Count == 4 && st3.Count == 4 && offIfNotSteady.Count == 0);
        var rtBlink = HudRuntimeVariables.Create(HudClockVariables.Create(), new HudRuntimeState
        {
            TerrainImpact = true, TerrainImpactTtiS = 3.0, TerrainImpactBlinkSpeed = 10.533333, TerrainImpactSteady = false,
        });
        var rtOff = HudRuntimeVariables.Create(HudClockVariables.Create(), new HudRuntimeState { TerrainImpact = false });
        Check("runtime: terrain_impact_tti / _blink_speed / _steady exposed; -1/3.2/false when not alerting",
            Near(rtBlink["terrain_impact_tti"].AsNumber(), 3.0)
            && Near(rtBlink["terrain_impact_blink_speed"].AsNumber(), 10.533333, 1e-5)
            && !rtBlink["terrain_impact_steady"].AsBool()
            && Near(rtOff["terrain_impact_tti"].AsNumber(), -1.0)
            && Near(rtOff["terrain_impact_blink_speed"].AsNumber(), 3.2)
            && !rtOff["terrain_impact_steady"].AsBool()
            && HudRuntimeVariables.Contains("terrain_impact_tti")
            && HudRuntimeVariables.Contains("terrain_impact_blink_speed")
            && HudRuntimeVariables.Contains("terrain_impact_steady"));
        var rtMidOpt = new HudOptions { TerrainImpactAlert = true, TerrainImpactTtiS = 5.0, TerrainImpactLeadS = 8.0 };
        var rtMid = HudRuntimeVariables.Create(HudClockVariables.Create(), BuildRuntimeState(rtMidOpt));
        var rtNearOpt = new HudOptions { TerrainImpactAlert = true, TerrainImpactTtiS = 1.5, TerrainImpactLeadS = 8.0 };
        var rtNear = HudRuntimeVariables.Create(HudClockVariables.Create(), BuildRuntimeState(rtNearOpt));
        Check("runtime wiring: BuildRuntimeState TTI 5→speed 7.6 blink; TTI 1.5→speed 12.0 steady",
            Near(rtMid["terrain_impact_tti"].AsNumber(), 5.0)
            && Near(rtMid["terrain_impact_blink_speed"].AsNumber(), 7.6)
            && !rtMid["terrain_impact_steady"].AsBool()
            && Near(rtNear["terrain_impact_tti"].AsNumber(), 1.5)
            && Near(rtNear["terrain_impact_blink_speed"].AsNumber(), 12.0)
            && rtNear["terrain_impact_steady"].AsBool());

        // ---- official incremental overlay merge: extras-only, by ID, local-first variables, idempotent ----
        string mergeTmp = Path.Combine(Path.GetTempPath(), "wthud-overlay-" + Guid.NewGuid().ToString("N"));
        try
        {
            string src = Path.Combine(mergeTmp, "src");
            string data = Path.Combine(mergeTmp, "data");
            Directory.CreateDirectory(src);
            Directory.CreateDirectory(data);
            File.WriteAllText(Path.Combine(src, "hud-units.json"), overlayDoc!.ToJson());
            File.WriteAllText(Path.Combine(src, "hud-variables.json"),
                """{"schemaVersion":1,"variables":{"terrain_impact_enabled":{"type":"bool","value":"true"},"terrain_impact_lead_s":{"type":"number","value":"8"},"terrain_impact_clearance_m":{"type":"number","value":"50"}}}""");
            File.WriteAllText(Path.Combine(src, "hud-features.json"), """{"schemaVersion":1,"features":{"custom":true}}""");
            File.WriteAllText(Path.Combine(data, "hud-units.json"),
                """{"schemaVersion":1,"id":"user.custom","units":[{"id":"user.keep","source":"user","role":"Marker","primitive":"Cross","placement":{"anchor":"Center"},"visible":true,"data":{"sizeDeg":"1","style":"x"}}]}""");
            File.WriteAllText(Path.Combine(data, "hud-variables.json"),
                """{"schemaVersion":1,"variables":{"terrain_impact_lead_s":{"type":"number","value":"12"},"user_keep":{"type":"text","value":"keep"}}}""");
            File.WriteAllText(Path.Combine(data, "hud-layout.hudlayout"), "{ \"sentinel\": \"layout untouched\" }");
            string layoutBefore = File.ReadAllText(Path.Combine(data, "hud-layout.hudlayout"));
            int orc1 = OverlayImport(new[] { "overlayimport", src, data });
            int orc2 = OverlayImport(new[] { "overlayimport", src, data });
            var ou = HudUnitDocument.Load(Path.Combine(data, "hud-units.json"));
            var ov = HudVariableStore.Load(data);
            var ob = WtHud.Bus.HudControlBus.LoadOrCreate(data);
            bool customOn = ob.Controls.TryGetValue("custom", out var cc) && cc.Value?.GetValue<bool>() == true;
            Check("overlay merge: units by id (local kept, official added once), vars local-first, custom on, layout untouched",
                orc1 == 0 && orc2 == 0 && ou is not null
                && ou.Units.Select(u => u.Id).OrderBy(x => x).SequenceEqual(new[] { "official.terrain-impact.cross", "user.keep" })
                && ov.GetValue("terrain_impact_lead_s").AsNumber() == 12
                && ov.GetValue("user_keep").AsText() == "keep"
                && ov.GetValue("terrain_impact_clearance_m").AsNumber() == 50
                && customOn
                && File.ReadAllText(Path.Combine(data, "hud-layout.hudlayout")) == layoutBefore
                && Directory.GetDirectories(data, "backup-overlay-*").Length >= 1);
        }
        finally
        {
            try { Directory.Delete(mergeTmp, recursive: true); } catch { }
        }
    }

    private sealed class SelfTestHudFeature : IHudFeature
    {
        public string Id => "selftest.feature";

        public void Collect(HudFeatureContext context, ICollection<HudUnit> output)
        {
            output.Add(new HudUnit
            {
                Id = "selftest.readout",
                Source = Id,
                Role = HudUnitRole.Readout,
                Primitive = HudUnitPrimitive.Text,
                Text = "OK",
            });
        }
    }

}
