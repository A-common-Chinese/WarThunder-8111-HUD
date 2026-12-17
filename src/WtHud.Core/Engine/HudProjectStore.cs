// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using WtHud.Customization;

namespace WtHud.Engine;

/// <summary>
/// Loads/saves the new three-file project format and auto-converts a legacy package when only
/// hud-layout.json (old schema) + hud-theme/hud-text/hud-color exist. Missing module references in
/// a layout are warnings and are skipped; they never fail the load.
/// </summary>
public static class HudProjectStore
{
    public static bool IsNewPackage(string dataDir)
    {
        var layout = Path.Combine(dataDir, HudProjectFiles.LayoutFileName);
        if (File.Exists(Path.Combine(dataDir, HudProjectFiles.ModulesFileName))) return true;
        if (!File.Exists(layout)) return false;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(layout));
            if (doc.RootElement.TryGetProperty(HudProjectFiles.ShellKey, out _)) return true;
            return doc.RootElement.TryGetProperty("kind", out var kind)
                   && string.Equals(kind.GetString(), HudProjectFiles.LayoutKind, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    public static HudProject Load(string dataDir, bool persistConverted = true)
    {
        Directory.CreateDirectory(dataDir);
        if (IsNewPackage(dataDir)) return LoadNew(dataDir);
        var oldLayoutPath = Path.Combine(dataDir, HudProjectFiles.LayoutFileName);
        if (!File.Exists(oldLayoutPath))
        {
            var empty = new HudProject { Directory = dataDir };
            empty.Warnings.Add("没有找到 hud-layout.json / hud-modules.json，使用空项目");
            return empty;
        }
        return LoadLegacyAndConvert(dataDir, persistConverted);
    }

    private static HudProject LoadNew(string dataDir)
    {
        var warnings = new List<string>();
        var layout = ReadWrapped<HudProjectLayoutFile>(Path.Combine(dataDir, HudProjectFiles.LayoutFileName),
                         HudProjectFiles.ShellFormatLayout, warnings) ?? new HudProjectLayoutFile();
        var modules = ReadWrapped<HudModulesFile>(Path.Combine(dataDir, HudProjectFiles.ModulesFileName),
                          HudProjectFiles.ShellFormatModules, warnings);
        if (modules is null)
        {
            modules = new HudModulesFile();
            warnings.Add("缺少 hud-modules.json：布局内的模块引用将全部被忽略（仅提示，不报错）");
        }
        var color = ReadWrapped<HudColorProject>(Path.Combine(dataDir, HudProjectFiles.ColorFileName),
                        HudProjectFiles.ShellFormatColor, warnings) ?? new HudColorProject();
        if (color.Themes.Count == 0 && File.Exists(Path.Combine(dataDir, "hud-theme.json")))
        {
            var legacyTheme = Read<HudThemeFile>(Path.Combine(dataDir, "hud-theme.json"), warnings);
            if (legacyTheme is not null) color.Themes = legacyTheme.Themes;
        }
        return Finish(dataDir, layout, modules, color, warnings, converted: false);
    }

    private static HudProject LoadLegacyAndConvert(string dataDir, bool persistConverted)
    {
        var warnings = new List<string>();
        var oldLayout = Read<HudLayoutFile>(Path.Combine(dataDir, HudProjectFiles.LayoutFileName), warnings);
        if (oldLayout is null) throw new InvalidDataException("hud-layout.json 无法解析");
        var oldTheme = Read<HudThemeFile>(Path.Combine(dataDir, "hud-theme.json"), warnings);
        var oldText = Read<HudTextFile>(Path.Combine(dataDir, "hud-text.json"), warnings);
        var oldColor = Read<HudColorFile>(Path.Combine(dataDir, HudProjectFiles.ColorFileName), warnings);
        var convertedWarnings = new List<string>();
        var project = HudLegacyProjectConverter.Convert(oldLayout, oldTheme, oldText, oldColor, convertedWarnings);
        warnings.AddRange(convertedWarnings);
        warnings.Add("检测到旧版布局包：已按新格式自动转换（布局 / 模块 / 颜色）");
        if (persistConverted)
        {
            try
            {
                BackupLegacy(dataDir, warnings);
                project = new HudProject
                {
                    Layout = project.Layout,
                    Modules = project.Modules,
                    Color = project.Color,
                    Warnings = warnings,
                    Directory = dataDir,
                    ConvertedFromLegacy = true,
                };
                Save(project, dataDir);
                foreach (var legacy in new[] { "hud-theme.json", "hud-text.json" })
                {
                    var path = Path.Combine(dataDir, legacy);
                    if (File.Exists(path)) File.Delete(path);
                }
                warnings.Add("旧文件已备份到 " + HudProjectFiles.LegacyBackupDirectory + "/；新文件：hud-layout.json / hud-modules.json / hud-color.json");
            }
            catch (Exception ex)
            {
                warnings.Add("写回新格式失败（仅内存转换）: " + ex.Message);
            }
        }
        return Finish(dataDir, project.Layout, project.Modules, project.Color, warnings, converted: true);
    }

    private static HudProject Finish(string dataDir, HudProjectLayoutFile layout, HudModulesFile modules,
        HudColorProject color, List<string> warnings, bool converted)
    {
        var project = new HudProject
        {
            Layout = layout,
            Modules = modules,
            Color = color,
            Warnings = warnings,
            ConvertedFromLegacy = converted,
            Directory = dataDir,
        };
        foreach (var placement in layout.Placements)
        {
            var moduleId = placement.Module;
            if (string.IsNullOrWhiteSpace(moduleId)) continue;
            if (modules.Modules.ContainsKey(moduleId)) continue;
            if (!project.MissingModules.Contains(moduleId, StringComparer.Ordinal))
                project.MissingModules.Add(moduleId);
            var label = string.IsNullOrWhiteSpace(placement.Id) ? moduleId : placement.Id + " -> " + moduleId;
            var state = placement.Enabled ? "已忽略该布局项" : "已忽略（该项本来也禁用）";
            project.Warnings.Add($"布局引用了不存在的模块: {label}；{state}（不报错）");
        }
        return project;
    }

    public static void Save(HudProject project, string dataDir)
    {
        Directory.CreateDirectory(dataDir);
        WriteWrapped(Path.Combine(dataDir, HudProjectFiles.LayoutFileName), project.Layout,
            HudProjectFiles.ShellFormatLayout, project.Layout.SchemaVersion);
        WriteWrapped(Path.Combine(dataDir, HudProjectFiles.ModulesFileName), project.Modules,
            HudProjectFiles.ShellFormatModules, project.Modules.SchemaVersion);
        WriteWrapped(Path.Combine(dataDir, HudProjectFiles.ColorFileName), project.Color,
            HudProjectFiles.ShellFormatColor, project.Color.SchemaVersion);
    }

    public static List<string> Validate(HudProject project)
    {
        var errors = new List<string>();
        if (project.Layout.Kind != HudProjectFiles.LayoutKind)
            errors.Add($"布局 kind 不是 {HudProjectFiles.LayoutKind}: {project.Layout.Kind}");
        if (project.Layout.SchemaVersion != 2)
            errors.Add("布局 schemaVersion 必须为 2");
        if (project.Modules.Kind != HudProjectFiles.ModulesKind)
            errors.Add($"模块 kind 不是 {HudProjectFiles.ModulesKind}: {project.Modules.Kind}");
        if (project.Modules.SchemaVersion != 1)
            errors.Add("模块 schemaVersion 必须为 1");
        if (project.Color.Kind != HudProjectFiles.ColorKind)
            errors.Add($"颜色 kind 不是 {HudProjectFiles.ColorKind}: {project.Color.Kind}");

        var placementIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var placement in project.Layout.Placements)
        {
            if (string.IsNullOrWhiteSpace(placement.Id)) errors.Add("布局项 id 为空");
            else if (!placementIds.Add(placement.Id)) errors.Add("布局项 id 重复: " + placement.Id);
            if (string.IsNullOrWhiteSpace(placement.Module)) errors.Add("布局项 " + placement.Id + ": module 为空");
            if (!double.IsFinite(placement.Offset.X) || !double.IsFinite(placement.Offset.Y))
                errors.Add("布局项 " + placement.Id + ": 偏移不是有限数");
            if (!double.IsFinite(placement.Scale) || placement.Scale <= 0)
                errors.Add("布局项 " + placement.Id + ": scale 必须大于 0");
        }

        var runtime = HudRuntimeVariables.Names.ToList();
        foreach (var (id, module) in project.Modules.Modules)
        {
            if (string.IsNullOrWhiteSpace(module.Id)) errors.Add("模块 " + id + ": id 为空");
            else if (!string.Equals(id, module.Id, StringComparison.Ordinal))
                errors.Add("模块键 " + id + " 与 id " + module.Id + " 不一致");
            if (module.Kind == HudModuleKinds.Feature)
            {
                if (string.IsNullOrWhiteSpace(module.Feature)) errors.Add("模块 " + id + ": feature 为空");
                if (module.Units.Count > 0) errors.Add("模块 " + id + ": feature 模块不应携带 units");
            }
            else if (module.Kind == HudModuleKinds.Units)
            {
                if (module.Units.Count == 0) errors.Add("模块 " + id + ": units 模块没有 units");
                var doc = new HudUnitDocument { Id = id, Units = module.Units };
                foreach (var error in doc.Validate(runtime)) errors.Add("模块 " + id + ": " + error);
            }
            else
            {
                errors.Add("模块 " + id + ": 未知 kind " + module.Kind + "（应为 feature 或 units）");
            }
            foreach (var (key, value) in module.Parameters)
                if (!double.IsFinite(value)) errors.Add("模块 " + id + ": 参数 " + key + " 不是有限数");
        }
        return errors;
    }

    private static void BackupLegacy(string dataDir, List<string> warnings)
    {
        var backup = Path.Combine(dataDir, HudProjectFiles.LegacyBackupDirectory);
        Directory.CreateDirectory(backup);
        foreach (var name in new[] { "hud-layout.json", "hud-theme.json", "hud-text.json", "hud-color.json" })
        {
            var source = Path.Combine(dataDir, name);
            if (!File.Exists(source)) continue;
            File.Copy(source, Path.Combine(backup, name), overwrite: true);
        }
    }

    /// <summary>
    /// New files are wrapped in a small recognisable shell:
    /// { "wthud": { "format": "layout|modules|color", "version": N, "data": { ... } } }
    /// Unwrapped new files are still accepted (migration from the first split-format pass).
    /// </summary>
    private static T? ReadWrapped<T>(string path, string expectedFormat, List<string> warnings) where T : class
    {
        if (!File.Exists(path)) return null;
        var raw = File.ReadAllText(path);
        try
        {
            using var doc = JsonDocument.Parse(raw);
            if (doc.RootElement.TryGetProperty(HudProjectFiles.ShellKey, out var shell)
                && shell.ValueKind == JsonValueKind.Object
                && shell.TryGetProperty("data", out var data))
            {
                if (shell.TryGetProperty("format", out var fmt)
                    && !string.Equals(fmt.GetString(), expectedFormat, StringComparison.OrdinalIgnoreCase))
                    warnings.Add($"{Path.GetFileName(path)}: 壳子 format={fmt.GetString()}，期望 {expectedFormat}");
                return JsonSerializer.Deserialize<T>(data.GetRawText(), HudProjectFiles.JsonOptions);
            }
            return JsonSerializer.Deserialize<T>(raw, HudProjectFiles.JsonOptions);
        }
        catch (Exception ex)
        {
            warnings.Add(Path.GetFileName(path) + " 解析失败: " + ex.Message);
            return null;
        }
    }

    private static void WriteWrapped<T>(string path, T value, string format, int version)
    {
        var data = JsonSerializer.SerializeToNode(value, HudProjectFiles.JsonOptions);
        var shell = new JsonObject
        {
            ["wthud"] = new JsonObject
            {
                ["format"] = format,
                ["version"] = version,
                ["data"] = data,
            },
        };
        File.WriteAllText(path, JsonSerializer.Serialize(shell, HudProjectFiles.JsonOptions));
    }

    private static T? Read<T>(string path, List<string> warnings) where T : class
    {
        if (!File.Exists(path)) return null;
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), HudProjectFiles.JsonOptions);
        }
        catch (Exception ex)
        {
            warnings.Add(Path.GetFileName(path) + " 解析失败: " + ex.Message);
            return null;
        }
    }

    private static void Write<T>(string path, T value) =>
        File.WriteAllText(path, JsonSerializer.Serialize(value, HudProjectFiles.JsonOptions));
}
