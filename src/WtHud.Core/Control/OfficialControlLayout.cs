// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Text.Json;
using System.Text.Json.Serialization;
using WtHud.Customization;
using WtHud.Hud;

namespace WtHud.Bus;

public sealed class OfficialControlDef
{
    public string Id { get; set; } = "";
    public string Type { get; set; } = HudControlTypes.Toggle;
    public bool Default { get; set; } = true;
    public string? Parent { get; set; }
    public string Scope { get; set; } = "global";
    public string Remark { get; set; } = "";
}

/// <summary>
/// Shared official Control Layout: one canonical set of HUD element controls and semantic
/// roles consumed by 布局1/布局2/FFR-41MR. View layouts only bind roles to their concrete
/// modules/units/legacy options; the official MFD page is generated from Controls.
/// </summary>
public sealed class OfficialControlLayout
{
    public int SchemaVersion { get; set; } = 1;
    public string Id { get; set; } = "official";
    public List<OfficialControlDef> Controls { get; set; } = new();
    /// <summary>role -> control id (e.g. "fpm" -> "show_fpm").</summary>
    public Dictionary<string, string> Roles { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    private static readonly object Gate = new();
    private static OfficialControlLayout? _current;
    private static string _stamp = "";
    public const string RelativeFile = "configs/control/official-control-layout.json";

    public static OfficialControlLayout Current
    {
        get
        {
            var path = FindPath();
            var stamp = path is not null && File.Exists(path) ? File.GetLastWriteTimeUtc(path).Ticks + ":" + new FileInfo(path).Length : "default";
            lock (Gate)
            {
                if (_current is not null && _stamp == stamp) return _current;
                OfficialControlLayout? loaded = null;
                if (path is not null && File.Exists(path))
                {
                    try
                    {
                        loaded = JsonSerializer.Deserialize<OfficialControlLayout>(File.ReadAllText(path),
                            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    }
                    catch { }
                }
                loaded ??= CreateDefault();
                // roles can be declared either in Roles map or per-control "roles" list (not serialized here).
                _current = loaded;
                _stamp = stamp;
                return loaded;
            }
        }
    }

    private static string? FindPath()
    {
        var candidates = new List<string>
        {
            Path.Combine(AppContext.BaseDirectory, RelativeFile),
            Path.Combine(WtHud.AppPaths.DataDirectory, "control", "official-control-layout.json"),
        };
        // dev fallbacks (repo build bin / editor)
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 6 && dir is not null; i++, dir = dir.Parent)
            candidates.Add(Path.Combine(dir.FullName, RelativeFile));
        return candidates.FirstOrDefault(File.Exists);
    }

    public string? ControlForRole(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return null;
        return Roles.TryGetValue(role, out var cid) ? cid : null;
    }

    public OfficialControlDef? Find(string id) => Controls.FirstOrDefault(c => string.Equals(c.Id, id, StringComparison.Ordinal));

    public static OfficialControlLayout CreateDefault()
    {
        static OfficialControlDef C(string id, string remark, string? parent = "show_hud") => new()
        {
            Id = id, Type = HudControlTypes.Toggle, Default = true, Parent = id == "show_hud" ? null : parent,
            Scope = "global", Remark = remark,
        };
        var controls = new List<OfficialControlDef>
        {
            C("show_hud", "HUD 总开关", null),
            C("show_fpm", "FPM 显示"),
            C("show_pitch_ladder", "俯仰梯"),
            C("show_horizon", "地平线", "show_pitch_ladder"),
            C("show_heading", "航向带/环"),
            C("show_speed", "速度带/环"),
            C("show_alt", "高度带/环"),
            C("show_fuel", "燃油/续航"),
            C("show_aoa", "AOA 指示"),
            C("show_bank_scale", "坡度盘"),
            C("show_w", "W 基准线"),
            C("show_data_block", "数据块"),
            C("show_g", "G 读数", "show_data_block"),
            C("show_mach", "马赫读数", "show_data_block"),
            C("show_tas", "TAS 读数", "show_data_block"),
            C("show_accel", "加速度读数", "show_data_block"),
            C("show_vy", "升降率读数", "show_data_block"),
            C("show_nose_ref", "机头基准线"),
            C("show_nav", "导航信息"),
            C("show_edge", "边界告警"),
            C("show_notice", "一次性提示"),
            C("show_splash", "击落播报"),
            C("show_formation", "编队辅助"),
            C("show_custom", "自定义单元"),
            C("show_alert_overspeed", "超速告警"),
            C("show_alert_aoa", "AOA 告警"),
            C("show_alert_stall", "失速告警"),
            C("show_alert_sinkrate", "下降率告警"),
            C("show_alert_pullup", "近地拉起告警"),
            C("show_alert_bingo", "低油量告警"),
            C("show_alert_status", "构型状态告警"),
        };
        var roles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["master"] = "show_hud", ["fpm"] = "show_fpm", ["pitch_ladder"] = "show_pitch_ladder",
            ["horizon"] = "show_horizon", ["heading"] = "show_heading", ["speed"] = "show_speed",
            ["alt"] = "show_alt", ["fuel"] = "show_fuel", ["aoa"] = "show_aoa",
            ["bank_scale"] = "show_bank_scale", ["w"] = "show_w", ["data_block"] = "show_data_block",
            ["g"] = "show_g", ["mach"] = "show_mach", ["tas"] = "show_tas", ["accel"] = "show_accel",
            ["vy"] = "show_vy", ["nose_ref"] = "show_nose_ref", ["nav"] = "show_nav", ["edge"] = "show_edge",
            ["notice"] = "show_notice", ["splash"] = "show_splash", ["formation"] = "show_formation",
            ["custom"] = "show_custom", ["alert_overspeed"] = "show_alert_overspeed",
            ["alert_aoa"] = "show_alert_aoa", ["alert_stall"] = "show_alert_stall",
            ["alert_sinkrate"] = "show_alert_sinkrate", ["alert_pullup"] = "show_alert_pullup",
            ["alert_bingo"] = "show_alert_bingo", ["alert_status"] = "show_alert_status",
        };
        return new OfficialControlLayout { Controls = controls, Roles = roles };
    }

    /// <summary>Write the current official layout JSON (used by tools/docs/tests).</summary>
    public string ToJson() => JsonSerializer.Serialize(this, new JsonSerializerOptions
    {
        WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    });
}
