// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using WtHud.Customization;

namespace WtHud.Engine;

/// <summary>
/// Loads/saves the 1.0 project format and auto-converts legacy packages.
/// Files use dedicated extensions (.hudlayout / .hudmodules / .hudcolor / .wthudpkg) and a
/// recognisable "wthud" shell. Old .json names and legacy single-file packages stay readable.
/// Text overrides belong to the modules part; the color part only carries themes/overrides.
/// </summary>
public static class HudProjectStore
{
    public static bool IsNewPackage(string dataDir)
    {
        if (File.Exists(Path.Combine(dataDir, HudProjectFiles.ModulesFileName))) return true;
        if (File.Exists(Path.Combine(dataDir, HudProjectFiles.LayoutFileName))) return true;
        var oldModules = Path.Combine(dataDir, HudProjectFiles.LegacyModulesFileName);
        if (File.Exists(oldModules))
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(oldModules));
                if (doc.RootElement.TryGetProperty(HudProjectFiles.ShellKey, out _)) return true;
                if (doc.RootElement.TryGetProperty("kind", out var kind)
                    && string.Equals(kind.GetString(), HudProjectFiles.ModulesKind, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            catch { }
        }
        var oldLayout = Path.Combine(dataDir, HudProjectFiles.LegacyLayoutFileName);
        if (!File.Exists(oldLayout)) return false;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(oldLayout));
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
        var oldLayoutPath = Path.Combine(dataDir, HudProjectFiles.LegacyLayoutFileName);
        if (!File.Exists(oldLayoutPath))
        {
            var empty = new HudProject { Directory = dataDir };
            empty.Warnings.Add("没有找到 hudlayout 工程文件，使用空项目");
            return empty;
        }
        return LoadLegacyAndConvert(dataDir, persistConverted);
    }

    private static string? Existing(string dataDir, string newName, string oldName)
    {
        var n = Path.Combine(dataDir, newName);
        if (File.Exists(n)) return n;
        var o = Path.Combine(dataDir, oldName);
        return File.Exists(o) ? o : null;
    }

    private static HudProject LoadNew(string dataDir)
    {
        var warnings = new List<string>();
        var layoutPath = Existing(dataDir, HudProjectFiles.LayoutFileName, HudProjectFiles.LegacyLayoutFileName);
        var modulesPath = Existing(dataDir, HudProjectFiles.ModulesFileName, HudProjectFiles.LegacyModulesFileName);
        var colorPath = Existing(dataDir, HudProjectFiles.ColorFileName, HudProjectFiles.LegacyColorFileName);
        var layout = (layoutPath is null ? null : ReadWrapped<HudProjectLayoutFile>(layoutPath, HudProjectFiles.ShellFormatLayout, warnings))
                     ?? new HudProjectLayoutFile();
        var modules = (modulesPath is null ? null : ReadWrapped<HudModulesFile>(modulesPath, HudProjectFiles.ShellFormatModules, warnings));
        if (modules is null)
        {
            modules = new HudModulesFile();
            warnings.Add("缺少模块文件：布局内的模块引用将全部被忽略（仅提示，不报错）");
        }
        HudColorProject color;
        if (colorPath is not null)
        {
            // Old split color files may still carry texts; migrate them into the modules part.
            var legacyTexts = ExtractLegacyColorTexts(colorPath, out var colorWithoutTexts, warnings);
            color = colorWithoutTexts ?? new HudColorProject();
            if (legacyTexts is not null)
            {
                foreach (var (k, v) in legacyTexts.Value.Texts)
                    if (!modules.Texts.ContainsKey(k)) modules.Texts[k] = v;
                foreach (var (p, d) in legacyTexts.Value.TextOverrides)
                {
                    if (!modules.TextOverrides.TryGetValue(p, out var target))
                        modules.TextOverrides[p] = target = new Dictionary<string, string>();
                    foreach (var (k, v) in d) if (!target.ContainsKey(k)) target[k] = v;
                }
                warnings.Add("已把旧颜色文件中的文本迁移到模块文件（文本归模块，颜色只负责颜色）");
            }
        }
        else color = new HudColorProject();
        if (color.Themes.Count == 0 && File.Exists(Path.Combine(dataDir, "hud-theme.json")))
        {
            var legacyTheme = Read<HudThemeFile>(Path.Combine(dataDir, "hud-theme.json"), warnings);
            if (legacyTheme is not null) color.Themes = legacyTheme.Themes;
        }
        if (modules.SchemaVersion < 2) modules.SchemaVersion = HudModulesFile.CurrentSchemaVersion;
        // Project export carries remarks for its new control ids in layout.bus; merge them into the
        // global remarks map on import (existing ids keep last-writer values; page labels can override).
        if (layout.Bus is { } lbus)
        {
            var carry = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (id, remark) in lbus.Remarks)
                if (!string.IsNullOrWhiteSpace(remark)) carry[id] = remark;
            foreach (var c in lbus.Controls)
                if (!string.IsNullOrWhiteSpace(c.Remark)) carry[c.Id] = c.Remark!;
            if (carry.Count > 0) WtHud.Bus.HudControlBus.MergeRemarks(carry, dataDir);
        }
        return Finish(dataDir, layout, modules, color, warnings, converted: false);
    }

    private static HudProject LoadLegacyAndConvert(string dataDir, bool persistConverted)
    {
        var warnings = new List<string>();
        var oldLayout = Read<HudLayoutFile>(Path.Combine(dataDir, HudProjectFiles.LegacyLayoutFileName), warnings);
        if (oldLayout is null) throw new InvalidDataException("旧 hud-layout.json 无法解析");
        var oldTheme = Read<HudThemeFile>(Path.Combine(dataDir, "hud-theme.json"), warnings);
        var oldText = Read<HudTextFile>(Path.Combine(dataDir, "hud-text.json"), warnings);
        var oldColor = Read<HudColorFile>(Path.Combine(dataDir, HudProjectFiles.LegacyColorFileName), warnings);
        var convertedWarnings = new List<string>();
        var project = HudLegacyProjectConverter.Convert(oldLayout, oldTheme, oldText, oldColor, convertedWarnings);
        warnings.AddRange(convertedWarnings);
        warnings.Add("检测到旧版单文件布局包：已按新格式自动转换（布局 / 模块 / 颜色）");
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
                warnings.Add("旧文件已备份到 " + HudProjectFiles.LegacyBackupDirectory + "/；新文件：" +
                             HudProjectFiles.LayoutFileName + " / " + HudProjectFiles.ModulesFileName + " / " + HudProjectFiles.ColorFileName);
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
            Name = layout.Name,
            Description = layout.Description,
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
        // group/region is editor-only (the renderer uses placement offsets), so an unresolvable
        // path never shows up in preview/overlay. Warn at load / projectvalidate time instead of
        // silently hiding the module from the editor tree; the editor bridge normalises flat
        // legacy paths (e.g. the original FFR-31MR/D layout) to <group>.center on load.
        foreach (var issue in GroupPathIssues(layout))
            project.Warnings.Add("布局分组：" + issue);
        return project;
    }

    /// <summary>
    /// Report placements whose Group does not resolve to an existing group.region pair.
    /// These are not rendering errors (group is editor-only), but the editor tree cannot show
    /// or select such modules until the path is normalised (see HudProjectBridge).
    /// </summary>
    public static List<string> GroupPathIssues(HudProjectLayoutFile layout)
    {
        var issues = new List<string>();
        foreach (var placement in layout.Placements)
        {
            var path = placement.Group ?? "";
            var dot = path.IndexOf('.');
            if (dot <= 0 || dot >= path.Length - 1)
            {
                issues.Add($"布局项 {placement.Id}: group '{path}' 不是 group.region 路径（编辑器无法在树中显示该模块）");
                continue;
            }
            var groupId = path[..dot];
            var regionId = path[(dot + 1)..];
            if (!layout.Groups.TryGetValue(groupId, out var group))
                issues.Add($"布局项 {placement.Id}: group '{path}' 的区块 '{groupId}' 不存在");
            else if (!group.Regions.ContainsKey(regionId))
                issues.Add($"布局项 {placement.Id}: group '{path}' 的区域 '{regionId}' 不存在（区块 '{groupId}' 没有该区域）");
        }
        return issues;
    }

    public static void Save(HudProject project, string dataDir)
    {
        Directory.CreateDirectory(dataDir);
        // Saving a converted old directory must never drop the user's legacy files without a
        // copy. Conversion paths already call BackupLegacy; an editor save from a non-persisted
        // load (old files still present) is covered here too.
        if (File.Exists(Path.Combine(dataDir, HudProjectFiles.LegacyLayoutFileName)))
            BackupLegacy(dataDir, new List<string>());
        project.Modules.SchemaVersion = HudModulesFile.CurrentSchemaVersion;
        WriteWrapped(Path.Combine(dataDir, HudProjectFiles.LayoutFileName), project.Layout,
            HudProjectFiles.ShellFormatLayout, project.Layout.SchemaVersion);
        WriteWrapped(Path.Combine(dataDir, HudProjectFiles.ModulesFileName), project.Modules,
            HudProjectFiles.ShellFormatModules, project.Modules.SchemaVersion);
        WriteWrapped(Path.Combine(dataDir, HudProjectFiles.ColorFileName), project.Color,
            HudProjectFiles.ShellFormatColor, project.Color.SchemaVersion);
        // Remove the legacy split names and old theme/text files; only the dedicated extensions remain.
        foreach (var old in new[]
                 {
                     HudProjectFiles.LegacyLayoutFileName, HudProjectFiles.LegacyModulesFileName,
                     HudProjectFiles.LegacyColorFileName, "hud-theme.json", "hud-text.json",
                 })
        {
            var path = Path.Combine(dataDir, old);
            if (File.Exists(path)) File.Delete(path);
        }
    }

    public static List<string> Validate(HudProject project)
    {
        var errors = new List<string>();
        if (project.Layout.Kind != HudProjectFiles.LayoutKind)
            errors.Add($"布局 kind 不是 {HudProjectFiles.LayoutKind}: {project.Layout.Kind}");
        if (project.Layout.SchemaVersion != 2)
            errors.Add("布局 schemaVersion 必须为 2");
        if (!double.IsFinite(project.Layout.UiScale) || project.Layout.UiScale <= 0)
            errors.Add("布局 uiScale 必须大于 0");
        if (project.Modules.Kind != HudProjectFiles.ModulesKind)
            errors.Add($"模块 kind 不是 {HudProjectFiles.ModulesKind}: {project.Modules.Kind}");
        if (project.Modules.SchemaVersion is < 1 or > HudModulesFile.CurrentSchemaVersion)
            errors.Add("模块 schemaVersion 必须为 1 或 2");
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
            if (placement.Aim is { } aim)
            {
                if (aim.Offset is { } ao && (!double.IsFinite(ao.X) || !double.IsFinite(ao.Y)))
                    errors.Add("布局项 " + placement.Id + ": aim.offset 不是有限数");
                if (aim.Scale is { } asc && (!double.IsFinite(asc) || asc <= 0))
                    errors.Add("布局项 " + placement.Id + ": aim.scale 必须大于 0");
            }
        }

        // Runtime expression evaluation sees both the reserved runtime variables and the
        // control-bus values (HudProjectRenderer.WithControlVariables). Allow the same field
        // names here so bus-gated expressions (show_alert_*, show_nav, show_edge, ...) validate.
        var runtime = HudRuntimeVariables.Names.ToList();
        runtime.AddRange(WtHud.Bus.HudControlBus.ExpressionControlIds(project.Layout.Bus));
        runtime.AddRange(HudStateMachines.OutputIds);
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

    // ---------------------------------------------------------------- single-file package

    /// <summary>Known engine extra files that belong to a HUD project (not required for rendering).</summary>
    public static readonly string[] ExtraFileNames =
    {
        "hud-features.json", "hud-variables.json", "hud-units.json", "hud-composites.json",
        "mfd-pages.json", "mfd-catalog.json",
    };

    /// <summary>Collect project extras from a data directory: MFD pages/catalog, variables, units,
    /// features and any custom feature documents they reference (raw file text, relative names).</summary>
    public static Dictionary<string, string> CollectExtraFiles(string dataDirectory)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(dataDirectory) || !Directory.Exists(dataDirectory)) return result;
        var root = Path.GetFullPath(dataDirectory);
        void Add(string? relative)
        {
            if (string.IsNullOrWhiteSpace(relative)) return;
            string full;
            try { full = Path.GetFullPath(Path.Combine(root, relative)); }
            catch { return; }
            if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return;
            if (!File.Exists(full)) return;
            var rel = Path.GetRelativePath(root, full).Replace('\\', '/');
            if (!result.ContainsKey(rel)) result[rel] = File.ReadAllText(full);
        }
        foreach (var name in ExtraFileNames) Add(name);
        var featuresPath = Path.Combine(root, "hud-features.json");
        if (File.Exists(featuresPath))
        {
            try
            {
                var features = HudFeatureFile.FromJson(File.ReadAllText(featuresPath));
                Add(features.CustomUnitFile);
                foreach (var feature in features.CustomFeatures) Add(feature.File);
            }
            catch { }
        }
        // Package only user composite definitions that are referenced by this project (plus
        // nested dependencies). Official definitions are built into the program.
        if (result.TryGetValue(HudCompositeStore.FileName, out var compositeRaw))
        {
            var compositeFile = HudCompositeFile.FromJson(compositeRaw) ?? new HudCompositeFile();
            var roots = result.Where(p => !string.Equals(p.Key, HudCompositeStore.FileName, StringComparison.OrdinalIgnoreCase))
                .Select(p => p.Value).ToList();
            try
            {
                foreach (var path in Directory.EnumerateFiles(root))
                {
                    var ext = Path.GetExtension(path).ToLowerInvariant();
                    if (ext is not (".json" or ".hudlayout" or ".hudmodules" or ".hudcolor")) continue;
                    if (string.Equals(Path.GetFileName(path), HudCompositeStore.FileName, StringComparison.OrdinalIgnoreCase)) continue;
                    var info = new FileInfo(path);
                    if (info.Length > 16 * 1024 * 1024) continue;
                    roots.Add(File.ReadAllText(path));
                }
            }
            catch { }
            var closed = HudCompositeStore.BuildClosureJson(compositeFile, roots);
            if (closed is null) result.Remove(HudCompositeStore.FileName);
            else result[HudCompositeStore.FileName] = closed;
        }
        return result;
    }

    /// <summary>Write extras returned by CollectExtraFiles/LoadPackage into a data directory (safe relative paths).</summary>
    public static List<string> WriteExtraFiles(string dataDirectory, IEnumerable<KeyValuePair<string, string>> extras,
        bool mergeCollections = false)
    {
        var written = new List<string>();
        var root = Path.GetFullPath(dataDirectory);
        Directory.CreateDirectory(root);
        foreach (var (relative, content) in extras)
        {
            if (string.IsNullOrWhiteSpace(relative)) continue;
            string full;
            try { full = Path.GetFullPath(Path.Combine(root, relative)); }
            catch { continue; }
            if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;
            var dir = Path.GetDirectoryName(full);
            if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir!);
            var textToWrite = content;
            if (mergeCollections && File.Exists(full) && !string.Equals(relative, HudCompositeStore.FileName, StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var localText = File.ReadAllText(full);
                    textToWrite = HudExtrasMerge.Merge(relative, localText, content) ?? content;
                }
                catch { textToWrite = content; }
            }
            File.WriteAllText(full, textToWrite);
            written.Add(Path.GetRelativePath(root, full).Replace('\\', '/'));
        }
        return written;
    }

    public static void SavePackage(HudProject project, string path)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
        var extras = project.ExtraFiles.Count > 0
            ? project.ExtraFiles
            : CollectExtraFiles(project.Directory);
        extras = new Dictionary<string, string>(extras, StringComparer.OrdinalIgnoreCase);
        if (extras.TryGetValue(HudCompositeStore.FileName, out var compositeRaw)
            && HudCompositeFile.FromJson(compositeRaw) is { } compositeFile)
        {
            var roots = extras.Where(p => !string.Equals(p.Key, HudCompositeStore.FileName, StringComparison.OrdinalIgnoreCase))
                .Select(p => p.Value).ToList();
            roots.Add(JsonSerializer.Serialize(project.Layout, HudProjectFiles.JsonOptions));
            roots.Add(JsonSerializer.Serialize(project.Modules, HudProjectFiles.JsonOptions));
            roots.Add(JsonSerializer.Serialize(project.Color, HudProjectFiles.JsonOptions));
            var closed = HudCompositeStore.BuildClosureJson(compositeFile, roots);
            if (closed is null) extras.Remove(HudCompositeStore.FileName);
            else extras[HudCompositeStore.FileName] = closed;
        }
        var extrasNode = new JsonObject();
        foreach (var (name, content) in extras) extrasNode[name] = content;
        var data = new JsonObject
        {
            ["name"] = project.Name,
            ["description"] = project.Description,
            ["layout"] = JsonSerializer.SerializeToNode(project.Layout, HudProjectFiles.JsonOptions),
            ["modules"] = JsonSerializer.SerializeToNode(project.Modules, HudProjectFiles.JsonOptions),
            ["color"] = JsonSerializer.SerializeToNode(project.Color, HudProjectFiles.JsonOptions),
            ["extras"] = extrasNode,
        };
        var shell = new JsonObject
        {
            ["wthud"] = new JsonObject
            {
                ["format"] = HudProjectFiles.ShellFormatPackage,
                ["version"] = 1,
                ["data"] = data,
            },
        };
        File.WriteAllText(path, JsonSerializer.Serialize(shell, HudProjectFiles.JsonOptions));
    }

    public static HudProject LoadPackage(string path)
    {
        var warnings = new List<string>();
        HudPackageEnvelope? env;
        try
        {
            env = JsonSerializer.Deserialize<HudPackageEnvelope>(File.ReadAllText(path), HudProjectFiles.JsonOptions);
        }
        catch (Exception ex)
        {
            throw new InvalidDataException("单文件包解析失败: " + ex.Message, ex);
        }
        if (env?.Wthud?.Data is null)
            throw new InvalidDataException("不是有效的 wthud 单文件包");
        var data = env.Wthud.Data;
        var modules = data.Modules ?? new HudModulesFile();
        if (modules.SchemaVersion < 2) modules.SchemaVersion = HudModulesFile.CurrentSchemaVersion;
        var project = Finish(Path.GetDirectoryName(Path.GetFullPath(path)) ?? "",
            data.Layout ?? new HudProjectLayoutFile(), modules, data.Color ?? new HudColorProject(),
            warnings, converted: false);
        project.Name = data.Name;
        project.Description = data.Description;
        project.ExtraFiles = new Dictionary<string, string>(data.Extras ?? new(), StringComparer.OrdinalIgnoreCase);
        return project;
    }

    public static void SaveLayoutFile(string path, HudProjectLayoutFile layout) =>
        SavePart(path, layout, HudProjectFiles.ShellFormatLayout, layout.SchemaVersion);
    public static void SaveModulesFile(string path, HudModulesFile modules) =>
        SavePart(path, modules, HudProjectFiles.ShellFormatModules, modules.SchemaVersion);
    public static void SaveColorFile(string path, HudColorProject color) =>
        SavePart(path, color, HudProjectFiles.ShellFormatColor, color.SchemaVersion);

    private static void SavePart<T>(string path, T value, string format, int version)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
        WriteWrapped(path, value, format, version);
    }

    public static HudProjectLayoutFile? LoadLayoutFile(string path, List<string>? warnings = null) =>
        ReadWrapped<HudProjectLayoutFile>(path, HudProjectFiles.ShellFormatLayout, warnings ?? new List<string>());
    public static HudModulesFile? LoadModulesFile(string path, List<string>? warnings = null) =>
        ReadWrapped<HudModulesFile>(path, HudProjectFiles.ShellFormatModules, warnings ?? new List<string>());
    public static HudColorProject? LoadColorFile(string path, List<string>? warnings = null) =>
        ReadWrapped<HudColorProject>(path, HudProjectFiles.ShellFormatColor, warnings ?? new List<string>());

    /// <summary>Detect a file's type by extension first, then by shell/content. For import UI.</summary>
    public static string DetectFileKind(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".hudlayout") return "layout";
        if (ext == ".hudmodules") return "modules";
        if (ext == ".hudcolor") return "color";
        if (ext == ".wthudpkg") return "package";
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            if (root.TryGetProperty(HudProjectFiles.ShellKey, out var shell) && shell.ValueKind == JsonValueKind.Object)
            {
                if (shell.TryGetProperty("format", out var fmt))
                {
                    var f = fmt.GetString() ?? "";
                    if (f is "layout" or "modules" or "color" or "package") return f;
                }
                return "unknown";
            }
            if (root.TryGetProperty("kind", out var kind))
            {
                var k = kind.GetString() ?? "";
                if (k == "wthud-config") return "bundle";
                if (k == HudProjectFiles.LayoutKind) return "layout";
                if (k == HudProjectFiles.ModulesKind) return "modules";
                if (k == HudProjectFiles.ColorKind) return "color";
                if (k == "wthud-package") return "package";
            }
            if (root.TryGetProperty("themes", out _) && !root.TryGetProperty("groups", out _)) return "color";
            if (root.TryGetProperty("groups", out _) && root.TryGetProperty("modules", out _)) return "legacy";
            if (root.TryGetProperty("texts", out _) || root.TryGetProperty("overrides", out _)) return "text";
        }
        catch { }
        return "unknown";
    }

    private static void BackupLegacy(string dataDir, List<string> warnings)
    {
        var backup = Path.Combine(dataDir, HudProjectFiles.LegacyBackupDirectory);
        Directory.CreateDirectory(backup);
        foreach (var name in new[]
                 {
                     HudProjectFiles.LegacyLayoutFileName, "hud-theme.json", "hud-text.json",
                     HudProjectFiles.LegacyColorFileName,
                 })
        {
            var source = Path.Combine(dataDir, name);
            if (!File.Exists(source)) continue;
            File.Copy(source, Path.Combine(backup, name), overwrite: true);
        }
    }

    private static (Dictionary<string, string> Texts, Dictionary<string, Dictionary<string, string>> TextOverrides)?
        ExtractLegacyColorTexts(string path, out HudColorProject? color, List<string> warnings)
    {
        color = null;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            JsonElement payload = root;
            if (root.TryGetProperty(HudProjectFiles.ShellKey, out var shell)
                && shell.ValueKind == JsonValueKind.Object
                && shell.TryGetProperty("data", out var data))
                payload = data;
            Dictionary<string, string> texts = new();
            Dictionary<string, Dictionary<string, string>> overrides = new();
            if (payload.ValueKind == JsonValueKind.Object)
            {
                if (payload.TryGetProperty("texts", out var t) && t.ValueKind == JsonValueKind.Object)
                    texts = JsonSerializer.Deserialize<Dictionary<string, string>>(t.GetRawText(), HudProjectFiles.JsonOptions) ?? new();
                if (payload.TryGetProperty("textOverrides", out var o) && o.ValueKind == JsonValueKind.Object)
                    overrides = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(o.GetRawText(), HudProjectFiles.JsonOptions) ?? new();
            }
            color = JsonSerializer.Deserialize<HudColorProject>(payload.GetRawText(), HudProjectFiles.JsonOptions);
            return texts.Count == 0 && overrides.Count == 0 ? null : (texts, overrides);
        }
        catch (Exception ex)
        {
            warnings.Add(Path.GetFileName(path) + " 解析失败: " + ex.Message);
            return null;
        }
    }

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

    private sealed class HudPackageEnvelope
    {
        [System.Text.Json.Serialization.JsonPropertyName("wthud")] public HudPackageShell? Wthud { get; set; }
    }

    private sealed class HudPackageShell
    {
        [System.Text.Json.Serialization.JsonPropertyName("format")] public string Format { get; set; } = "";
        [System.Text.Json.Serialization.JsonPropertyName("version")] public int Version { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("data")] public HudProjectPackage? Data { get; set; }
    }
}
