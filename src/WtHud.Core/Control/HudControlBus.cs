// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3.0 or later.

using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;

namespace WtHud.Bus;

public static class HudControlTypes
{
    public const string Toggle = "toggle";
    public const string Number = "number";
    public const string Text = "text";
    public const string Enum = "enum";
}

/// <summary>One control in the HUD↔MFD adapter layer. Ids are flat (existing runtime names).</summary>
public sealed class HudControlDef
{
    public string Id { get; set; } = "";
    public string Type { get; set; } = HudControlTypes.Toggle;
    public JsonNode? Value { get; set; }
    public JsonNode? Default { get; set; }
    public string? Parent { get; set; }
    public string Scope { get; set; } = "global";
    /// <summary>config | feature | control | layout | mfd.</summary>
    public string Source { get; set; } = "control";
    /// <summary>For legacy config/feature controls: JSON path inside settings/features (e.g. showFpm, layout.SpeedOffsetX).</summary>
    public string? SourcePath { get; set; }
    public double? Min { get; set; }
    public double? Max { get; set; }
    public double? Step { get; set; }
    public string[]? Choices { get; set; }
    public string? Remark { get; set; }
}

public sealed class HudBusFile
{
    public int SchemaVersion { get; set; } = 1;
    public Dictionary<string, HudControlDef> Controls { get; set; } = new(StringComparer.Ordinal);
    /// <summary>Full legacy HudConfig JSON projection (non-scalar fields live here unchanged).</summary>
    public JsonObject? Settings { get; set; }
    public string CreatedUtc { get; set; } = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
    public string UpdatedUtc { get; set; } = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
}

/// <summary>
/// The control adapter layer. hud-bus.json is the single authoritative store after migration:
/// old hud-config.json / hud-features.json are converted once (backed up) and never read/written
/// by 1.0 code again. All runtime snapshots and layout/MFD bindings read from here.
/// </summary>
public static class HudControlBus
{
    public const string FileName = "hud-bus.json";
    public const string RemarksFileName = "hud-bus-remarks.json";
    private static readonly JsonSerializerOptions Opts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private static readonly object Gate = new();
    private static string _cacheDir = "";
    private static string _cacheStamp = "";
    private static HudBusFile? _cache;

    /// <summary>Default remarks (global); stored in hud-bus-remarks.json and editable there.</summary>
    public static readonly IReadOnlyDictionary<string, string> DefaultRemarks = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["hud_master"] = "FFR 总开关",
        ["show_fpm"] = "FPM 显示",
        ["show_pitch_ladder"] = "俯仰梯",
        ["show_horizon"] = "地平线",
        ["hud_visible"] = "HUD 总开关",
        ["show_hud"] = "HUD 总开关",
        ["speed_unit"] = "速度单位",
        ["length_unit"] = "长度单位",
        ["vertical_fov_deg"] = "垂直视场",
        ["overlay_render_scale"] = "HUD 渲染挡位（原生 1.0 / 平衡 0.75 / 性能 0.5）",
        ["layout_offset_y_deg"] = "整体上下偏移",
        ["ladder_offset_y_deg"] = "俯仰梯偏移",
        ["endurance_scale"] = "续航时间倍率",
        ["ffr_fuel_show"] = "燃油环表",
        ["ffr_heading_show"] = "航向环",
        ["ffr_alerts_show"] = "告警变色",
        ["fpm"] = "旧引擎 FPM",
        ["attitude"] = "旧引擎姿态梯",
        ["heading"] = "旧引擎航向带",
        ["tapes"] = "旧引擎速度/高度带",
        ["dataBlock"] = "旧引擎数据块",
        ["alerts"] = "旧引擎告警",
        ["navigation"] = "旧引擎导航",
        ["formation"] = "旧引擎编队",
        ["custom"] = "旧引擎用户单元",
        ["status"] = "旧引擎状态栏",
        ["bankScale"] = "旧引擎坡度盘",
        ["legacyEngine"] = "旧 HUD 全量引擎",
    };

    public static string PathFor(string dataDir) => Path.Combine(dataDir, FileName);
    public static string RemarksPathFor(string dataDir) => Path.Combine(dataDir, RemarksFileName);

    public static string[] KnownControlIds => DefaultRemarks.Keys.Concat(HudFeatureSwitches.All.Select(s => s.Id))
        .Distinct(StringComparer.Ordinal).ToArray();

    // ---------------------------------------------------------------- load / migrate / save
    public static HudBusFile LoadOrCreate(string? dataDir = null)
    {
        dataDir = dataDir ?? WtHud.AppPaths.DataDirectory;
        var path = PathFor(dataDir);
        if (File.Exists(path))
        {
            var stamp = CacheStamp(path, dataDir);
            lock (Gate)
            {
                if (_cache is not null && _cacheDir == dataDir && _cacheStamp == stamp) return _cache;
            }
            try
            {
                var bus = JsonSerializer.Deserialize<HudBusFile>(File.ReadAllText(path), Opts) ?? new HudBusFile();
                Normalize(bus);
                ApplyOfficialLayout(bus);
                ApplyRemarkOverrides(bus, dataDir);
                bool dirty = ApplyRevisedDefaults(bus);
                dirty |= ApplyKeyBindingMigrations(bus);
                // Existing buses migrated before newer HudConfig fields (e.g. viewThirdEnabled /
                // hideInThird) were added: create the missing config controls from current values
                // so MFD toggles persist and BuildConfig sees them on the next load.
                dirty |= SyncFromConfig(bus, BuildConfig(bus));
                if (dirty)
                {
                    try { Save(bus, dataDir); } catch (Exception ex) { Log.Warn("hud-bus.json 新默认值写入失败", ("error", ex.Message)); }
                }
                lock (Gate) { _cache = bus; _cacheDir = dataDir; _cacheStamp = CacheStamp(path, dataDir); }
                return bus;
            }
            catch (Exception ex)
            {
                Log.Warn("hud-bus.json 解析失败，尝试从旧配置恢复", ("error", ex.Message));
            }
        }
        var migrated = Migrate(dataDir, out var hadOld);
        ApplyOfficialLayout(migrated);
        ApplyRemarkOverrides(migrated, dataDir);
        ApplyRevisedDefaults(migrated);
        ApplyKeyBindingMigrations(migrated);
        SyncFromConfig(migrated, BuildConfig(migrated));
        lock (Gate) { _cache = migrated; _cacheDir = dataDir; _cacheStamp = ""; }
        if (hadOld || File.Exists(path))
        {
            try { Save(migrated, dataDir); } catch (Exception ex) { Log.Warn("hud-bus.json 写入失败", ("error", ex.Message)); }
        }
        return migrated;
    }

    private static string Stamp(string path)
    {
        try { var fi = new FileInfo(path); return fi.Length + ":" + fi.LastWriteTimeUtc.Ticks; }
        catch { return ""; }
    }

    /// <summary>Cache key covers both the bus and the global remarks file so direct edits to
    /// hud-bus-remarks.json are picked up without restarting the editor/full process.</summary>
    private static string CacheStamp(string busPath, string dataDir) =>
        Stamp(busPath) + "|" + Stamp(RemarksPathFor(dataDir));

    /// <summary>
    /// Post-rc.4 default revisions (from hands-on tuning): these four values became defaults.
    /// Existing buses keep user-customised values; only a value that still equals the old default
    /// adopts the new default, and the stored default is updated.
    /// </summary>
    private static bool ApplyRevisedDefaults(HudBusFile bus)
    {
        var changed = false;
        void RevNumber(string id, string settingsKey, double oldDefault, double newDefault)
        {
            if (!bus.Controls.TryGetValue(id, out var c)) return;
            bool old = c.Default is JsonValue dv && dv.TryGetValue<double>(out var d) && Math.Abs(d - oldDefault) < 1e-9;
            if (!old) return;
            c.Default = JsonValue.Create(newDefault);
            bool valueOld = c.Value is JsonValue vv && vv.TryGetValue<double>(out var v) && Math.Abs(v - oldDefault) < 1e-9;
            if (valueOld) c.Value = JsonValue.Create(newDefault);
            if (bus.Settings is not null && bus.Settings.ContainsKey(settingsKey))
                bus.Settings[settingsKey] = JsonValue.Create(newDefault);
            changed = true;
        }
        void RevBool(string id, string settingsKey, bool oldDefault, bool newDefault)
        {
            if (!bus.Controls.TryGetValue(id, out var c)) return;
            bool old = c.Default is JsonValue dv && dv.TryGetValue<bool>(out var d) && d == oldDefault;
            if (!old) return;
            c.Default = JsonValue.Create(newDefault);
            bool valueOld = c.Value is JsonValue vv && vv.TryGetValue<bool>(out var v) && v == oldDefault;
            if (valueOld) c.Value = JsonValue.Create(newDefault);
            if (bus.Settings is not null && bus.Settings.ContainsKey(settingsKey))
                bus.Settings[settingsKey] = JsonValue.Create(newDefault);
            changed = true;
        }
        // Some buses got their control `default` refreshed by an earlier revision while the
        // actual value stayed at the old default (seen in the wild: sink_rate_ms default 200
        // but value 40; bingo default 60 but value 180). Migrate those stale old-default
        // values too; explicit non-legacy values are left alone.
        void RevStaleNumber(string id, string settingsKey, double oldValue, double newValue)
        {
            if (!bus.Controls.TryGetValue(id, out var c)) return;
            bool valueOld = c.Value is JsonValue vv && vv.TryGetValue<double>(out var v) && Math.Abs(v - oldValue) < 1e-9;
            if (!valueOld) return;
            c.Value = JsonValue.Create(newValue);
            if (c.Default is JsonValue dv && dv.TryGetValue<double>(out var d) && Math.Abs(d - oldValue) < 1e-9)
                c.Default = JsonValue.Create(newValue);
            if (bus.Settings is not null && bus.Settings.ContainsKey(settingsKey))
                bus.Settings[settingsKey] = JsonValue.Create(newValue);
            changed = true;
        }
        RevNumber("bingo_fuel_seconds", "bingoFuelSeconds", 180, 60);
        RevStaleNumber("bingo_fuel_seconds", "bingoFuelSeconds", 180, 60);
        RevNumber("sink_rate_ms", "sinkRateMs", 40, 200);
        RevNumber("sink_rate_ms", "sinkRateMs", 200, 250);
        RevStaleNumber("sink_rate_ms", "sinkRateMs", 40, 250);
        RevNumber("cursor_hole_half_px", "cursorHoleHalfPx", 16, 8);
        RevBool("hide_in_cockpit", "hideInCockpit", false, true);
        // 1.0.2 release: default HUD render gear switched from native 1.0 to AUTO (0.0).
        // Buses written by earlier 1.0.2 test builds carry control default/value = 1.0 (old
        // default); migrate those to AUTO. Explicit balanced (0.75) / performance (0.5) stay.
        RevNumber("overlay_render_scale", "overlayRenderScale", 1.0, 0.0);
        RevStaleNumber("overlay_render_scale", "overlayRenderScale", 1.0, 0.0);
        return changed;
    }

    /// <summary>
    /// One-time keybinding migrations.  1.0.0 turned the hard-coded "hold right mouse = aiming
    /// layout" bool into the configurable <c>AimHoldKey</c> slot:
    /// <c>aimOnRightMouse=true</c> → MOUSE2, <c>false</c> → explicitly unbound ("").  Only runs
    /// while the new control is absent, so a later deliberate clear is never overwritten.
    /// </summary>
    private static bool ApplyKeyBindingMigrations(HudBusFile bus)
    {
        if (bus.Controls.ContainsKey("aim_hold_key")) return false;
        bool rmb = true;
        if (bus.Settings is not null
            && bus.Settings.TryGetPropertyValue("aimOnRightMouse", out var node)
            && node is JsonValue jv && jv.TryGetValue<bool>(out var b))
            rmb = b;
        if (rmb) return false;          // SyncFromConfig adds aim_hold_key = "MOUSE2"
        var cfg = BuildConfig(bus);
        cfg.AimHoldKey = "";
        return SyncFromConfig(bus, cfg);
    }

    public static void Save(HudBusFile bus, string? dataDir = null)
    {
        dataDir = dataDir ?? WtHud.AppPaths.DataDirectory;
        Normalize(bus);
        bus.UpdatedUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        Directory.CreateDirectory(dataDir);
        var path = PathFor(dataDir);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(bus, Opts), new UTF8Encoding(false));
        if (File.Exists(path))
        {
            try { File.Replace(tmp, path, null); } catch (PlatformNotSupportedException) { File.Move(tmp, path, overwrite: true); }
        }
        else File.Move(tmp, path);
        EnsureRemarks(dataDir);
        lock (Gate) { _cache = bus; _cacheDir = dataDir; _cacheStamp = CacheStamp(path, dataDir); }
    }

    public static void InvalidateCache()
    {
        lock (Gate) { _cache = null; _cacheDir = ""; _cacheStamp = ""; }
    }

    private static void Normalize(HudBusFile bus)
    {
        var controls = new Dictionary<string, HudControlDef>(StringComparer.Ordinal);
        foreach (var (key, def) in bus.Controls)
        {
            def.Id = key;
            if (string.IsNullOrWhiteSpace(def.Type)) def.Type = HudControlTypes.Toggle;
            if (string.IsNullOrWhiteSpace(def.Scope)) def.Scope = "global";
            controls[key] = def;
        }
        bus.Controls = controls;
    }

    /// <summary>Merge the shared official control set (ids, parents, defaults, remarks) into the bus.
    /// Existing user values are preserved; official parent hierarchy is authoritative for shared ids.</summary>
    public static void ApplyOfficialLayout(HudBusFile bus)
    {
        var layout = OfficialControlLayout.Current;
        foreach (var def in layout.Controls)
        {
            if (bus.Controls.TryGetValue(def.Id, out var c))
            {
                c.Parent = def.Parent;
                // Only seed a missing remark. Never clobber a user-edited remark (global
                // remarks are overlaid again in ApplyRemarkOverrides after this call).
                if (string.IsNullOrWhiteSpace(c.Remark)) c.Remark = def.Remark;
                if (c.Value is null) c.Value = JsonValue.Create(def.Default);
                c.Default ??= JsonValue.Create(def.Default);
                if (string.IsNullOrWhiteSpace(c.Type)) c.Type = def.Type;
                if (c.Scope is "project" or null or "") c.Scope = def.Scope;
            }
            else
            {
                bool? Alias(params string[] ids)
                {
                    foreach (var id in ids)
                        if (bus.Controls.TryGetValue(id, out var old) && old.Value is not null
                            && old.Value.GetValueKind() is JsonValueKind.True or JsonValueKind.False)
                            return old.Value.GetValue<bool>();
                    return null;
                }
                var seeded = def.Id switch
                {
                    "show_heading" => Alias("feature_heading", "heading"),
                    "show_speed" or "show_alt" => Alias("tapes"),
                    "show_data_block" => Alias("dataBlock"),
                    "show_bank_scale" => Alias("bankScale"),
                    "show_nav" => Alias("navigation"),
                    "show_formation" => Alias("formation"),
                    "show_splash" => Alias("splash_enabled"),
                    "show_alert_overspeed" or "show_alert_aoa" or "show_alert_stall"
                        or "show_alert_sinkrate" or "show_alert_pullup" or "show_alert_bingo"
                        or "show_alert_status" => Alias("alerts"),
                    _ => null,
                } ?? def.Default;
                bus.Controls[def.Id] = new HudControlDef
                {
                    Id = def.Id, Type = def.Type, Value = JsonValue.Create(seeded), Default = JsonValue.Create(def.Default),
                    Parent = def.Parent, Scope = def.Scope, Source = "official", Remark = def.Remark,
                };
            }
        }
    }

    /// <summary>
    /// Overlay explicit user remarks from hud-bus-remarks.json onto the loaded bus. The global
    /// remarks file is the durable home for notes edited in the workbench; official defaults
    /// only seed controls that have no entry there. Keeps bus.Remark / RemarkFor consistent.
    /// </summary>
    private static void ApplyRemarkOverrides(HudBusFile bus, string dataDir)
    {
        try
        {
            var path = RemarksPathFor(dataDir);
            if (!File.Exists(path)) return;
            var raw = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path));
            if (raw is null) return;
            foreach (var (id, remark) in raw)
            {
                if (string.IsNullOrWhiteSpace(id) || !bus.Controls.TryGetValue(id, out var c)) continue;
                c.Remark = string.IsNullOrWhiteSpace(remark) ? null : remark.Trim();
            }
        }
        catch
        {
            // A malformed remarks file must never prevent loading hud-bus.json.
        }
    }

    public static HudBusFile Migrate(string dataDir, out bool hadOld)
    {
        var bus = new HudBusFile();
        var oldCfgPath = Path.Combine(dataDir, "hud-config.json");
        var oldFeatPath = Path.Combine(dataDir, "hud-features.json");
        hadOld = File.Exists(oldCfgPath) || File.Exists(oldFeatPath);
        JsonObject settings;
        if (File.Exists(oldCfgPath))
        {
            try { settings = JsonNode.Parse(File.ReadAllText(oldCfgPath)) as JsonObject ?? new JsonObject(); }
            catch { settings = SerializeConfig(new HudConfig()); }
        }
        else settings = SerializeConfig(new HudConfig());

        // Backup old files before they stop being authoritative.
        if (hadOld)
        {
            try
            {
                var backup = Path.Combine(dataDir, "backup-migrate-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
                Directory.CreateDirectory(backup);
                if (File.Exists(oldCfgPath)) File.Copy(oldCfgPath, Path.Combine(backup, "hud-config.json"), overwrite: true);
                if (File.Exists(oldFeatPath)) File.Copy(oldFeatPath, Path.Combine(backup, "hud-features.json"), overwrite: true);
            }
            catch (Exception ex) { Log.Warn("旧配置备份失败", ("error", ex.Message)); }
        }

        var defaults = SerializeConfig(new HudConfig());
        // 1) flatten old config scalars (top-level + layout.*) into controls.
        foreach (var (path, node) in FlattenScalars(settings))
        {
            var id = ControlIdForPath(path);
            if (id is null) continue;
            var type = node is JsonValue v
                ? (v.TryGetValue<bool>(out _) ? HudControlTypes.Toggle
                    : v.TryGetValue<double>(out _) ? HudControlTypes.Number : HudControlTypes.Text)
                : HudControlTypes.Text;
            JsonNode? dflt = null;
            _ = defaults.TryGetPropertyValue(path, out dflt);
            if (dflt is null) _ = TryGetAt(defaults, path, out dflt);
            bus.Controls[id] = new HudControlDef
            {
                Id = id, Type = type, Value = node.DeepClone(), Default = dflt?.DeepClone(),
                Scope = "global", Source = "config", SourcePath = path,
            };
        }
        // naming aliases matching existing runtime variables
        Alias(bus, "showFpm", "show_fpm");
        Alias(bus, "showPitchLadder", "show_pitch_ladder");
        Alias(bus, "hudVisible", "hud_visible");
        if (!bus.Controls.ContainsKey("show_horizon"))
            bus.Controls["show_horizon"] = new HudControlDef
            {
                Id = "show_horizon", Type = HudControlTypes.Toggle, Value = true, Default = true,
                Scope = "global", Source = "control",
            };

        // 2) old hud-features.json switches -> flat feature controls (ids unchanged).
        var features = new HudFeatureFile();
        if (File.Exists(oldFeatPath))
        {
            try { features = HudFeatureFile.FromJson(File.ReadAllText(oldFeatPath)); } catch { }
        }
        foreach (var sw in HudFeatureSwitches.All)
        {
            var value = features.Features.TryGetValue(sw.Id, out var enabled) ? enabled : true;
            if (bus.Controls.ContainsKey(sw.Id) || HudFields.Names.Contains(sw.Id, StringComparer.OrdinalIgnoreCase))
            {
                // collision with config scalar: keep config control but don't lose engine feature; prefix internally
                bus.Controls["feature_" + sw.Id] = new HudControlDef
                {
                    Id = "feature_" + sw.Id, Type = HudControlTypes.Toggle, Value = value, Default = true,
                    Scope = "global", Source = "feature", SourcePath = sw.Id,
                };
            }
            else bus.Controls[sw.Id] = new HudControlDef
            {
                Id = sw.Id, Type = HudControlTypes.Toggle, Value = value, Default = true,
                Scope = "global", Source = "feature", SourcePath = sw.Id,
            };
        }
        bus.Settings = settings;
        return bus;
    }

    private static void Alias(HudBusFile bus, string oldPath, string newId)
    {
        if (!bus.Controls.TryGetValue(ControlIdForPath(oldPath) ?? "", out var c)) return;
        if (newId == c.Id) return;
        bus.Controls.Remove(c.Id);
        c.Id = newId;
        bus.Controls[newId] = c;
    }

    private static string? ControlIdForPath(string path) => path switch
    {
        "showFpm" => "show_fpm",
        "showPitchLadder" => "show_pitch_ladder",
        "hudVisible" => "hud_visible",
        "verticalFovDeg" => "vertical_fov_deg",
        "layoutOffsetYDeg" => "layout_offset_y_deg",
        "ladderOffsetYDeg" => "ladder_offset_y_deg",
        "speedUnit" => "speed_unit",
        "lengthUnit" => "length_unit",
        _ => path.StartsWith("layout.", StringComparison.Ordinal) ? "layout_" + ToSnake(path["layout.".Length..])
            : ToSnake(path),
    };

    public static string ToSnake(string s)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (char.IsUpper(c))
            {
                if (i > 0 && (char.IsLower(s[i - 1]) || (i + 1 < s.Length && char.IsLower(s[i + 1])))) sb.Append('_');
                sb.Append(char.ToLowerInvariant(c));
            }
            else sb.Append(c);
        }
        return sb.ToString();
    }

    /// <summary>Valid flat control id: identifier-shaped, not a read-only telemetry/clock field.
    /// Existing runtime variable names (show_fpm, alert_overspeed, ...) are allowed as controls.</summary>
    public static bool IsValidControlId(string? id) =>
        !string.IsNullOrWhiteSpace(id) && id.Length <= 64
        && (char.IsAsciiLetter(id[0]) || id[0] == '_')
        && id.All(c => char.IsAsciiLetterOrDigit(c) || c == '_')
        && !HudFields.Names.Contains(id, StringComparer.OrdinalIgnoreCase)
        && !HudClockVariables.Contains(id)
        // Read-only state-machine outputs live on the state layer; never let a writable
        // hud-bus.json control shadow them (it would override the runtime value in eval).
        && !HudStateMachines.Contains(id);

    private static IEnumerable<(string Path, JsonNode Node)> FlattenScalars(JsonObject obj, string prefix = "")
    {
        foreach (var (k, v) in obj)
        {
            var path = prefix.Length == 0 ? k : prefix + "." + k;
            if (v is JsonObject child && (k is "layout"))
            {
                foreach (var pair in FlattenScalars(child, path)) yield return pair;
            }
            else if (v is JsonValue) yield return (path, v);
        }
    }

    private static bool TryGetAt(JsonObject obj, string path, out JsonNode? node)
    {
        node = obj;
        foreach (var part in path.Split('.'))
        {
            if (node is JsonObject o && o.TryGetPropertyValue(part, out var next)) node = next;
            else { node = null; return false; }
        }
        return true;
    }

    private static bool SetAt(JsonObject obj, string path, JsonNode? value)
    {
        var parts = path.Split('.');
        var cur = obj;
        for (var i = 0; i < parts.Length - 1; i++)
        {
            if (cur[parts[i]] is not JsonObject next) { next = new JsonObject(); cur[parts[i]] = next; }
            cur = next;
        }
        cur[parts[^1]] = value?.DeepClone();
        return true;
    }

    public static JsonObject SerializeConfig(HudConfig cfg) =>
        JsonNode.Parse(JsonSerializer.Serialize(cfg, new JsonSerializerOptions { WriteIndented = false })) as JsonObject ?? new JsonObject();

    public static JsonObject? SerializeConfigNode(HudConfig cfg) => SerializeConfig(cfg);

    /// <summary>Project bus control values back into the full legacy config JSON, then deserialize.</summary>
    public static HudConfig BuildConfig(HudBusFile bus, HudConfig? fallback = null)
    {
        var settings = bus.Settings?.DeepClone() as JsonObject ?? SerializeConfig(fallback ?? new HudConfig());
        foreach (var c in bus.Controls.Values)
        {
            if (c.Source != "config" || string.IsNullOrWhiteSpace(c.SourcePath) || c.Value is null) continue;
            SetAt(settings, c.SourcePath!, c.Value);
        }
        try
        {
            var cfg = settings.Deserialize<HudConfig>(new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new HudConfig();
            // Official shared element controls are authoritative: project their effective values
            // into the legacy config fields so old readers/renderers stay in sync.
            bool? B(string id) => bus.Controls.ContainsKey(id) ? EffectiveBool(bus, id) : null;
            if (B("show_hud") is { } hud) cfg.HudVisible = hud;
            if (B("show_fpm") is { } fpm) cfg.ShowFpm = fpm;
            if (B("show_pitch_ladder") is { } ladder) cfg.ShowPitchLadder = ladder;
            if (B("show_splash") is { } splash) cfg.SplashEnabled = splash;
            return cfg;
        }
        catch
        {
            return fallback ?? new HudConfig();
        }
    }

    /// <summary>Capture all legacy config scalar values into config controls + Settings projection.</summary>
    public static bool SyncFromConfig(HudBusFile bus, HudConfig cfg)
    {
        var obj = SerializeConfig(cfg);
        bus.Settings = obj.DeepClone() as JsonObject ?? new JsonObject();
        bool changed = false;
        foreach (var c in bus.Controls.Values)
        {
            if (c.Source != "config" || string.IsNullOrWhiteSpace(c.SourcePath)) continue;
            // Shared official controls are bus-authoritative; never overwrite them from a stale
            // working copy of the legacy HudConfig (e.g. MFD _work after a bus-bound toggle).
            if (OfficialControlLayout.Current.Find(c.Id) is not null) continue;
            if (TryGetAt(obj, c.SourcePath!, out var node) && node is JsonValue)
            {
                if (!JsonNode.DeepEquals(c.Value, node)) { c.Value = node.DeepClone(); changed = true; }
            }
        }
        // Add config controls that were absent from an older bus snapshot (new fields introduced
        // after that bus was migrated).  Values come from the config being saved; defaults from a
        // fresh HudConfig.  Existing controls above were already refreshed, so this only appends.
        var defaults = SerializeConfig(new HudConfig());
        foreach (var (path, node) in FlattenScalars(obj))
        {
            if (node is not JsonValue) continue;
            var id = ControlIdForPath(path);
            if (id is null || bus.Controls.ContainsKey(id)) continue;
            var type = node is JsonValue v
                ? (v.TryGetValue<bool>(out _) ? HudControlTypes.Toggle
                    : v.TryGetValue<double>(out _) ? HudControlTypes.Number : HudControlTypes.Text)
                : HudControlTypes.Text;
            JsonNode? dflt = null;
            _ = defaults.TryGetPropertyValue(path, out dflt);
            if (dflt is null) _ = TryGetAt(defaults, path, out dflt);
            bus.Controls[id] = new HudControlDef
            {
                Id = id, Type = type, Value = node.DeepClone(), Default = dflt?.DeepClone(),
                Scope = "global", Source = "config", SourcePath = path,
            };
            changed = true;
        }
        // keep aliases/special in sync
        if (bus.Controls.TryGetValue("show_horizon", out var hz) && hz.Source == "control" && hz.Value is null)
            hz.Value = true;
        return changed;
    }

    public static HudFeatureFile BuildFeatures(HudBusFile bus)
    {
        var file = new HudFeatureFile();
        foreach (var sw in HudFeatureSwitches.All)
        {
            var id = bus.Controls.ContainsKey(sw.Id) && bus.Controls[sw.Id].Source == "feature" ? sw.Id : "feature_" + sw.Id;
            if (bus.Controls.TryGetValue(id, out var c) && c.Value is not null && c.Value.GetValueKind() is JsonValueKind.True or JsonValueKind.False)
                file.Features[sw.Id] = c.Value.GetValue<bool>();
        }
        return file;
    }

    public static void SyncFeatures(HudBusFile bus, HudFeatureFile features)
    {
        foreach (var sw in HudFeatureSwitches.All)
        {
            var id = bus.Controls.ContainsKey(sw.Id) && bus.Controls[sw.Id].Source == "feature" ? sw.Id : "feature_" + sw.Id;
            if (!bus.Controls.TryGetValue(id, out var c)) continue;
            c.Value = JsonValue.Create(features.Features.TryGetValue(sw.Id, out var v) ? v : true);
        }
    }

    // ---------------------------------------------------------------- values / hierarchy
    public static JsonNode? GetValue(HudBusFile bus, string id) =>
        bus.Controls.TryGetValue(id, out var c) ? c.Value : null;

    public static bool GetLocalBool(HudBusFile bus, string id) =>
        bus.Controls.TryGetValue(id, out var c) && c.Value is not null
        && c.Value.GetValueKind() is JsonValueKind.True or JsonValueKind.False && c.Value.GetValue<bool>();

    public static bool SetBool(HudBusFile bus, string id, bool value, bool syncLegacy = true)
    {
        if (!bus.Controls.TryGetValue(id, out var c))
        {
            c = new HudControlDef { Id = id, Type = HudControlTypes.Toggle, Default = value, Source = "mfd", Scope = "global" };
            bus.Controls[id] = c;
        }
        c.Value = JsonValue.Create(value);
        if (syncLegacy && c.Source == "config" && !string.IsNullOrWhiteSpace(c.SourcePath) && bus.Settings is not null)
            SetAt(bus.Settings, c.SourcePath!, JsonValue.Create(value));
        return true;
    }

    public static void SetValue(HudBusFile bus, string id, JsonNode? value)
    {
        if (!bus.Controls.TryGetValue(id, out var c))
            c = bus.Controls[id] = new HudControlDef { Id = id, Type = HudControlTypes.Toggle, Source = "mfd" };
        c.Value = value?.DeepClone();
        if (bus.Settings is not null && c.Source == "config" && !string.IsNullOrWhiteSpace(c.SourcePath) && value is not null)
            SetAt(bus.Settings, c.SourcePath!, value);
    }

    /// <summary>Effective toggle: parent chain AND local value. Parent off keeps child's local value.</summary>
    public static bool EffectiveBool(HudBusFile bus, string id)
    {
        var cur = id;
        // Hot path: BusHidden asks this for every layout binding × module × unit on every build.
        // A HashSet per call was measurable in the rebuild profile; a depth guard is allocation-free
        // and preserves the old behaviour (a parent cycle terminates and is treated as enabled).
        var depth = 0;
        while (!string.IsNullOrWhiteSpace(cur) && depth++ < 64)
        {
            if (!bus.Controls.TryGetValue(cur, out var c)) return false;
            if (!GetLocalBool(bus, cur)) return false;
            if (string.Equals(c.Parent, cur, StringComparison.Ordinal)) break;
            cur = c.Parent;
        }
        return true;
    }

    /// <summary>Any registered control values as expression variables (effective bools for toggles).</summary>
    public static IReadOnlyDictionary<string, HudValue> AsVariables(HudBusFile bus, IReadOnlyDictionary<string, HudValue>? baseVars = null)
    {
        var dict = baseVars is null
            ? new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, HudValue>(baseVars, StringComparer.OrdinalIgnoreCase);
        AddVariables(bus, dict);
        return dict;
    }

    /// <summary>Add/overwrite all control variables into an already-owned dictionary (no extra copy).</summary>
    public static void AddVariables(HudBusFile bus, Dictionary<string, HudValue> dict)
    {
        foreach (var c in bus.Controls.Values)
        {
            var kind = c.Value?.GetValueKind() ?? JsonValueKind.Null;
            if (c.Type == HudControlTypes.Toggle)
            {
                dict[c.Id] = HudValue.FromBool(EffectiveBool(bus, c.Id));
                continue;
            }
            if (kind == JsonValueKind.Number && c.Value is JsonValue jv && jv.TryGetValue<double>(out var num)) dict[c.Id] = HudValue.FromNumber(num);
            else if (kind == JsonValueKind.String) dict[c.Id] = HudValue.FromText(c.Value!.GetValue<string>());
            else if (kind == JsonValueKind.True) dict[c.Id] = HudValue.FromBool(EffectiveBool(bus, c.Id));
            else if (kind == JsonValueKind.False) dict[c.Id] = HudValue.FromBool(false);
        }
    }

    // ---------------------------------------------------------------- layout bus merge / validation
    public static void ApplyLayoutBus(HudBusFile bus, HudLayoutBusConfig? layoutBus)
    {
        if (layoutBus is null) return;
        foreach (var def in layoutBus.Controls ?? new())
        {
            if (string.IsNullOrWhiteSpace(def.Id)) continue;
            var id = def.Id;
            if (bus.Controls.TryGetValue(id, out var existing))
            {
                if (!string.IsNullOrWhiteSpace(def.Parent)) existing.Parent = def.Parent;
                if (!string.IsNullOrWhiteSpace(def.Scope)) existing.Scope = def.Scope;
                if (def.Default is not null && existing.Value is null) existing.Value = def.Default.DeepClone();
                if (def.Value is not null && existing.Value is null) existing.Value = def.Value.DeepClone();
                if (def.Default is not null) existing.Default ??= def.Default.DeepClone();
                if (!string.IsNullOrWhiteSpace(def.Type) && def.Type != existing.Type && existing.Source is "layout" or "mfd") existing.Type = def.Type;
                if (!string.IsNullOrWhiteSpace(def.Remark)) existing.Remark = def.Remark;
            }
            else
            {
                bus.Controls[id] = new HudControlDef
                {
                    Id = id, Type = string.IsNullOrWhiteSpace(def.Type) ? HudControlTypes.Toggle : def.Type,
                    Value = (def.Value ?? def.Default ?? JsonValue.Create(true)).DeepClone(),
                    Default = def.Default?.DeepClone() ?? def.Value?.DeepClone(),
                    Parent = def.Parent, Scope = string.IsNullOrWhiteSpace(def.Scope) ? "project" : def.Scope,
                    Source = "layout", Remark = def.Remark,
                };
            }
        }
        if (layoutBus.Parents is not null)
            foreach (var (child, parent) in layoutBus.Parents)
                if (bus.Controls.TryGetValue(child, out var c)) c.Parent = parent;
        if (layoutBus.Remarks is not null)
            foreach (var (id, remark) in layoutBus.Remarks)
                if (!string.IsNullOrWhiteSpace(remark) && bus.Controls.TryGetValue(id, out var rc)) rc.Remark = remark;
    }

    public static List<string> Validate(HudBusFile bus, HudLayoutBusConfig? layoutBus = null)
    {
        var errors = new List<string>();
        var ids = bus.Controls.Keys.ToHashSet(StringComparer.Ordinal);
        if (layoutBus?.Controls is not null)
            foreach (var c in layoutBus.Controls) if (!string.IsNullOrWhiteSpace(c.Id)) ids.Add(c.Id);
        foreach (var c in bus.Controls.Values)
        {
            if (string.IsNullOrWhiteSpace(c.Id)) { errors.Add("control id is empty"); continue; }
            if (!IsValidControlId(c.Id)) errors.Add($"control id invalid or collides with a read-only field: {c.Id}");
            if (c.Type is not (HudControlTypes.Toggle or HudControlTypes.Number or HudControlTypes.Text or HudControlTypes.Enum))
                errors.Add($"{c.Id}: unsupported type {c.Type}");
        }
        // parent existence + cycles
        foreach (var c in bus.Controls.Values)
        {
            if (string.IsNullOrWhiteSpace(c.Parent)) continue;
            if (!ids.Contains(c.Parent)) { errors.Add($"{c.Id}: unknown parent {c.Parent}"); continue; }
            var seen = new HashSet<string>(StringComparer.Ordinal) { c.Id };
            var cur = c.Parent;
            while (!string.IsNullOrWhiteSpace(cur))
            {
                if (!seen.Add(cur)) { errors.Add($"{c.Id}: parent cycle via {cur}"); break; }
                cur = bus.Controls.TryGetValue(cur, out var p) ? p.Parent : null;
            }
        }
        // bindings: target conflicts must be ancestor chains
        if (layoutBus?.Bindings is not null)
        {
            foreach (var b in layoutBus.Bindings)
            {
                var bc = ResolveBindingControl(b);
                if (!string.IsNullOrWhiteSpace(b.Role) && OfficialControlLayout.Current.ControlForRole(b.Role) is null)
                    errors.Add($"layout bus binding references unknown role: {b.Role}");
                else if (string.IsNullOrWhiteSpace(bc) || string.IsNullOrWhiteSpace(b.Target))
                    errors.Add("layout bus binding requires control/role and target");
                else if (!ids.Contains(bc))
                    errors.Add($"layout bus binding references unknown control: {bc}");
            }
            foreach (var group in layoutBus.Bindings
                         .Where(b => !string.IsNullOrWhiteSpace(ResolveBindingControl(b)) && !string.IsNullOrWhiteSpace(b.Target))
                         .GroupBy(b => b.Target, StringComparer.Ordinal))
            {
                var ctrls = group.Select(ResolveBindingControl).Where(x => x is not null).Select(x => x!).Distinct(StringComparer.Ordinal).ToList();
                for (var i = 0; i < ctrls.Count; i++)
                    for (var j = i + 1; j < ctrls.Count; j++)
                        if (!SameHierarchy(bus, ctrls[i], ctrls[j]))
                            errors.Add($"target conflict on {group.Key}: {ctrls[i]} vs {ctrls[j]} (must be parent/child chain)");
            }
        }
        return errors;
    }

    public static string? ResolveBindingControl(HudLayoutBusBinding binding)
    {
        if (!string.IsNullOrWhiteSpace(binding.Control)) return binding.Control;
        return OfficialControlLayout.Current.ControlForRole(binding.Role);
    }

    /// <summary>
    /// Control ids that 1.0 project expressions may reference. HudProjectRenderer injects the
    /// whole live control bus into expression evaluation (WithControlVariables), so the static
    /// project validator must accept the shared official controls plus any controls declared or
    /// bound by the layout's bus. Without this, official styles such as FFR-31MR/D that gate
    /// colours/visibility on show_alert_*/show_nav/show_edge fail validation with "未知字段"
    /// even though the same expressions evaluate correctly at runtime.
    /// </summary>
    public static IReadOnlyCollection<string> ExpressionControlIds(HudLayoutBusConfig? layoutBus)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in OfficialControlLayout.Current.Controls)
            if (!string.IsNullOrWhiteSpace(c.Id)) ids.Add(c.Id);
        if (layoutBus is null) return ids;
        foreach (var c in layoutBus.Controls)
            if (!string.IsNullOrWhiteSpace(c.Id)) ids.Add(c.Id);
        foreach (var b in layoutBus.Bindings)
        {
            var controlId = ResolveBindingControl(b);
            if (!string.IsNullOrWhiteSpace(controlId)) ids.Add(controlId);
        }
        foreach (var (child, parent) in layoutBus.Parents)
        {
            if (!string.IsNullOrWhiteSpace(child)) ids.Add(child);
            if (!string.IsNullOrWhiteSpace(parent)) ids.Add(parent);
        }
        foreach (var id in layoutBus.Remarks.Keys)
            if (!string.IsNullOrWhiteSpace(id)) ids.Add(id);
        return ids;
    }

    public static bool IsAncestor(HudBusFile bus, string ancestor, string descendant)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var cur = descendant;
        while (!string.IsNullOrWhiteSpace(cur) && seen.Add(cur))
        {
            if (string.Equals(cur, ancestor, StringComparison.Ordinal)) return true;
            cur = bus.Controls.TryGetValue(cur, out var c) ? c.Parent : null;
        }
        return false;
    }

    public static bool SameHierarchy(HudBusFile bus, string a, string b) =>
        string.Equals(a, b, StringComparison.Ordinal) || IsAncestor(bus, a, b) || IsAncestor(bus, b, a);

    // ---------------------------------------------------------------- remarks
    public static Dictionary<string, string> LoadRemarks(string? dataDir = null, bool persist = true)
    {
        dataDir = dataDir ?? WtHud.AppPaths.DataDirectory;
        var path = RemarksPathFor(dataDir);
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (k, v) in DefaultRemarks) map[k] = v;
        if (File.Exists(path))
        {
            try
            {
                var raw = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path));
                if (raw is not null) foreach (var (k, v) in raw) if (!string.IsNullOrWhiteSpace(k)) map[k] = v ?? "";
            }
            catch { }
        }
        if (persist && !File.Exists(path)) SaveRemarks(map, dataDir);
        return map;
    }

    public static void SaveRemarks(Dictionary<string, string> map, string? dataDir = null)
    {
        dataDir ??= WtHud.AppPaths.DataDirectory;
        try
        {
            Directory.CreateDirectory(dataDir);
            var path = RemarksPathFor(dataDir);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(map, Opts), new UTF8Encoding(false));
            File.Move(tmp, path, overwrite: true);
        }
        catch { }
    }

    public static void EnsureRemarks(string dataDir)
    {
        var path = RemarksPathFor(dataDir);
        if (File.Exists(path)) return;
        SaveRemarks(new Dictionary<string, string>(DefaultRemarks, StringComparer.Ordinal), dataDir);
    }

    public static void MergeRemarks(IEnumerable<KeyValuePair<string, string>> incoming, string? dataDir = null)
    {
        dataDir ??= WtHud.AppPaths.DataDirectory;
        var map = LoadRemarks(dataDir, persist: false);
        foreach (var (k, v) in incoming) if (!string.IsNullOrWhiteSpace(k) && !string.IsNullOrWhiteSpace(v)) map[k] = v;
        SaveRemarks(map, dataDir);
    }

    /// <summary>
    /// Save (or clear, when remark is empty) a custom remark for a variable id. This is also
    /// used for read-only state-machine outputs, which have no control record in hud-bus.json;
    /// their custom notes live in the global hud-bus-remarks.json map and are resolved by
    /// RemarkFor. Unknown ids are allowed here on purpose (state outputs / data variable ids).
    /// </summary>
    public static void SetVariableRemark(string id, string? remark, string? dataDir = null)
    {
        if (string.IsNullOrWhiteSpace(id)) return;
        dataDir ??= WtHud.AppPaths.DataDirectory;
        var map = LoadRemarks(dataDir, persist: false);
        var text = (remark ?? "").Trim();
        if (text.Length == 0) map.Remove(id); else map[id] = text;
        SaveRemarks(map, dataDir);
    }

    public static string RemarkFor(string id, string? dataDir = null)
    {
        var bus = LoadOrCreate(dataDir);
        if (bus.Controls.TryGetValue(id, out var c) && !string.IsNullOrWhiteSpace(c.Remark)) return c.Remark!;
        var map = LoadRemarks(dataDir, persist: false);
        return map.TryGetValue(id, out var r) && !string.IsNullOrWhiteSpace(r) ? r : id;
    }
}
