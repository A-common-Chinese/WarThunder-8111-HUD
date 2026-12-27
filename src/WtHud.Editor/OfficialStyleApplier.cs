// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.IO;
using System.Text.Json;
using WtHud.Customization;
using WtHud.Engine;

namespace WtHud.UI.EditorWpf;

public sealed record StyleApplyResult
{
    public bool Ok { get; init; }
    public string Message { get; init; } = "";
    public string BackupDirectory { get; init; } = "";
    public string StyleTitle { get; init; } = "";
    public bool ProjectMode { get; init; }
    public string ProjectName { get; init; } = "";
    public string ProjectDescription { get; init; } = "";
    public string[] Warnings { get; init; } = Array.Empty<string>();
}

/// <summary>
/// The single layout/config importer, shared by the editor UI and the CLI
/// (<c>--apply-style</c>, <c>--import-layout</c>, <c>--import-color</c>).
/// Official layouts and custom layouts are the same config files: a folder may be a 1.0 project
/// set, an old hud-layout.json set, or a single config; files may carry any name because the
/// importer detects them by extension/content. Only present parts are replaced for single-part
/// imports; folder sets replace the parts they contain. Current data is backed up first and
/// hud-config.json is never modified.
/// </summary>
public static class OfficialStyleApplier
{
    public static string? FindStyleDirectory(string name, string? dataDir = null)
    {
        var candidates = new List<string>();
        void AddAncestors(string? start)
        {
            var dir = start;
            for (var i = 0; i < 10 && !string.IsNullOrWhiteSpace(dir); i++)
            {
                candidates.Add(Path.Combine(dir!, "configs", "styles", name));
                dir = Path.GetDirectoryName(dir);
            }
        }
        AddAncestors(AppContext.BaseDirectory);
        AddAncestors(dataDir);
        AddAncestors(WtHud.AppPaths.DataDirectory);
        return candidates.FirstOrDefault(Directory.Exists);
    }

    /// <summary>Copy current layout/engine/settings files into data\&lt;prefix&gt;-时间戳\; returns backup path.</summary>
    public static string Backup(string dataDir, string prefix = "import")
    {
        Directory.CreateDirectory(dataDir);
        var backupDir = Path.Combine(dataDir, prefix + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        var suffix = 1;
        while (Directory.Exists(backupDir)) backupDir += "-" + suffix++;
        Directory.CreateDirectory(backupDir);
        foreach (var pattern in new[] { "hud-*", "mfd-*" })
            foreach (var file in Directory.GetFiles(dataDir, pattern))
                File.Copy(file, Path.Combine(backupDir, Path.GetFileName(file)), overwrite: true);
        return backupDir;
    }

    /// <summary>Official-style shortcut: same folder importer used by custom layouts.</summary>
    public static StyleApplyResult Apply(string tag, string dataDir)
    {
        // Accept the old FFR-41MR tag as an alias for FFR-31MR-D (scripts/docs saved before the rename).
        if (string.Equals(tag, "FFR-41MR", StringComparison.OrdinalIgnoreCase)) tag = "FFR-31MR-D";
        var isNewLayout = tag is "布局2" or "FFR-31MR-D" or "布局1" || tag.StartsWith("布局1:", StringComparison.Ordinal);
        var styleName = tag switch
        {
            "FFR-31MR-D" => "FFR-31MR-D",
            "布局2" => "布局2",
            _ => "布局1",
        };
        string? color = null;
        var styleDir = FindStyleDirectory(styleName, dataDir);
        if (styleDir is null)
            return new StyleApplyResult { Ok = false, Message = "找不到官方风格目录：configs\\styles\\" + styleName };
        var title = tag switch
        {
            "FFR-31MR-D" => "FFR-31MR/D",
            "布局2" => "布局2",
            _ => "布局1",
        };
        var result = ImportFolder(styleDir, dataDir, color, "style", preserveFeatures: !isNewLayout);
        return result.Ok
            ? result with { StyleTitle = title, Message = "已切换为「" + title + "」", ProjectName = tag switch { "FFR-31MR-D" => "FFR-31MR/D", "布局2" => "布局2", _ => "布局1" } }
            : result;
    }

    private static string? FindFile(string folder, params string[] patterns)
    {
        foreach (var pattern in patterns)
        {
            if (!pattern.Contains('*'))
            {
                var direct = Path.Combine(folder, pattern);
                if (File.Exists(direct)) return direct;
            }
        }
        foreach (var pattern in patterns)
        {
            var match = Directory.GetFiles(folder, pattern).OrderBy(p => p, StringComparer.OrdinalIgnoreCase).FirstOrDefault();
            if (match is not null) return match;
        }
        return null;
    }

    /// <summary>Unified folder import; accepts standard or arbitrary file names.</summary>
    public static StyleApplyResult ImportFolder(string folder, string dataDir, string? color = null,
        string backupPrefix = "import", bool preserveFeatures = false)
    {
        if (!Directory.Exists(folder))
            return new StyleApplyResult { Ok = false, Message = "文件夹不存在：" + folder };
        var newLayoutPath = FindFile(folder, HudProjectFiles.LayoutFileName, "*.hudlayout");
        var newModulesPath = FindFile(folder, HudProjectFiles.ModulesFileName, "*.hudmodules");
        var newColorPath = FindFile(folder, HudProjectFiles.ColorFileName, "*.hudcolor");
        var oldLayoutPath = FindFile(folder, "hud-layout.json", "*.wthud-layout.json");
        var oldColorPath = FindFile(folder, "hud-color.json", "*.wthud-color.json", "hud-theme.json");
        var title = new DirectoryInfo(folder).Name;
        try
        {
            var backupDir = Backup(dataDir, backupPrefix);
            // 1.0 set: layout + modules (+ optional color). Any names are accepted.
            if (newLayoutPath is not null && newModulesPath is not null)
            {
                var warnings = new List<string>();
                var layout = HudProjectStore.LoadLayoutFile(newLayoutPath, warnings)
                             ?? throw new InvalidDataException("布局文件无法解析：" + newLayoutPath);
                var modules = HudProjectStore.LoadModulesFile(newModulesPath, warnings)
                              ?? throw new InvalidDataException("模块文件无法解析：" + newModulesPath);
                var colorColor = newColorPath is not null ? HudProjectStore.LoadColorFile(newColorPath, warnings) : null;
                var project = new HudProject
                {
                    Layout = layout,
                    Modules = modules,
                    Color = colorColor ?? new HudColorProject(),
                    Directory = folder,
                    Warnings = warnings,
                };
                var styleSet = HudProjectBridge.ToLegacySet(project, dataDir, warnings);
                styleSet.UiScale = project.Layout.UiScale > 0 ? project.Layout.UiScale : 1.0;
                styleSet.ProjectMode = true;
                styleSet.ProjectDirectory = dataDir;
                if (newColorPath is null)
                {
                    // A set without a color file keeps the current color.
                    var currentColor = LoadCurrentColor(dataDir);
                    if (currentColor is not null)
                    {
                        styleSet.Color = currentColor;
                        styleSet.Theme = new HudThemeFile { Themes = new Dictionary<string, HudThemeTokens>(currentColor.Themes) };
                    }
                }
                styleSet.EffectiveLayout = styleSet.BuildEffectiveLayout(null);
                var saved = HudProjectBridge.ProjectFromSet(styleSet);
                // Role bindings / shared-control view configuration live only on the 1.0 layout
                // bus; the legacy bridge round-trip would otherwise drop them on style import.
                saved.Layout.Bus = layout.Bus;
                saved.Layout.ViewId = layout.ViewId;
                saved.Layout.Formation = layout.Formation;
                saved.Layout.SourceLabel = layout.SourceLabel;
                saved.Layout.Name = string.IsNullOrWhiteSpace(project.Layout.Name) ? title : project.Layout.Name;
                saved.Layout.Description = project.Layout.Description;
                HudProjectStore.Save(saved, dataDir);
                CopyFolderExtras(folder, dataDir, preserveFeatures);
                return new StyleApplyResult
                {
                    Ok = true,
                    Message = "已导入布局：" + title,
                    BackupDirectory = backupDir,
                    StyleTitle = title,
                    ProjectMode = true,
                    ProjectName = saved.Layout.Name,
                    ProjectDescription = saved.Layout.Description,
                    Warnings = warnings.ToArray(),
                };
            }
            if (newLayoutPath is not null && newModulesPath is null)
            {
                if (!HudProjectStore.IsNewPackage(dataDir))
                    return new StyleApplyResult { Ok = false, Message = "该文件夹只有布局文件；当前是旧数据目录，请同时选择模块文件（或完整布局文件夹）导入。" };
                var warnings = new List<string>();
                var layout = HudProjectStore.LoadLayoutFile(newLayoutPath, warnings);
                if (layout is null) return new StyleApplyResult { Ok = false, Message = "布局文件无法解析" };
                HudProjectStore.SaveLayoutFile(Path.Combine(dataDir, HudProjectFiles.LayoutFileName), layout);
                return new StyleApplyResult { Ok = true, Message = "已导入布局（仅替换布局）：" + title, BackupDirectory = backupDir, StyleTitle = title, ProjectMode = true, ProjectName = layout.Name, ProjectDescription = layout.Description, Warnings = warnings.ToArray() };
            }
            if (newModulesPath is not null && newLayoutPath is null)
            {
                if (!HudProjectStore.IsNewPackage(dataDir))
                    return new StyleApplyResult { Ok = false, Message = "该文件夹只有模块文件；当前是旧数据目录，请同时选择布局文件（或完整布局文件夹）导入。" };
                var warnings = new List<string>();
                var modules = HudProjectStore.LoadModulesFile(newModulesPath, warnings);
                if (modules is null) return new StyleApplyResult { Ok = false, Message = "模块文件无法解析" };
                HudProjectStore.SaveModulesFile(Path.Combine(dataDir, HudProjectFiles.ModulesFileName), modules);
                return new StyleApplyResult { Ok = true, Message = "已导入模块（仅替换模块）：" + title, BackupDirectory = backupDir, StyleTitle = title, ProjectMode = true, Warnings = warnings.ToArray() };
            }
            if (oldLayoutPath is not null)
            {
                ApplyClassicStyle(folder, oldLayoutPath, dataDir, color, oldColorPath);
                CopyFolderExtras(folder, dataDir, preserveFeatures);
                return new StyleApplyResult
                {
                    Ok = true,
                    Message = "已导入经典布局：" + title,
                    BackupDirectory = backupDir,
                    StyleTitle = title,
                    ProjectMode = false,
                    ProjectName = title,
                    ProjectDescription = "经典布局（引擎迁移）",
                };
            }
            if (newColorPath is not null)
            {
                var result = ImportColorFile(newColorPath, dataDir, backupAlready: true);
                return result with { BackupDirectory = backupDir };
            }
            if (oldColorPath is not null)
            {
                var result = ImportColorFile(oldColorPath, dataDir, backupAlready: true);
                return result with { BackupDirectory = backupDir };
            }
            return new StyleApplyResult { Ok = false, Message = "文件夹里没有可识别的布局/模块/颜色配置：" + folder };
        }
        catch (Exception ex)
        {
            return new StyleApplyResult { Ok = false, Message = "导入布局失败：" + ex.Message };
        }
    }

    private static void CopyFolderExtras(string folder, string dataDir, bool preserveFeatures = false)
    {
        // MFD pages/catalog, variables, units, features and custom feature docs travel with a folder.
        // Official classic style folders carry an all-on feature file: keep the user's local
        // engine switches instead of silently resetting them (package import still carries features).
        var extras = HudProjectStore.CollectExtraFiles(folder);
        if (preserveFeatures) extras.Remove("hud-features.json");
        if (extras.Count > 0) HudProjectStore.WriteExtraFiles(dataDir, extras, mergeCollections: true);
    }

    /// <summary>Import a .wthudpkg full package (layout + modules + color + engine extras).</summary>
    public static StyleApplyResult ImportPackage(string path, string dataDir)
    {
        try
        {
            if (!File.Exists(path)) return new StyleApplyResult { Ok = false, Message = "包文件不存在：" + path };
            var backupDir = Backup(dataDir, "import");
            var project = HudProjectStore.LoadPackage(path);
            var warnings = project.Warnings.ToList();
            var set = HudProjectBridge.ToLegacySet(project, dataDir, warnings);
            set.UiScale = project.Layout.UiScale > 0 ? project.Layout.UiScale : 1.0;
            set.ProjectMode = true;
            set.ProjectDirectory = dataDir;
            set.EffectiveLayout = set.BuildEffectiveLayout(null);
            var saved = HudProjectBridge.ProjectFromSet(set);
            saved.Layout.Name = project.Layout.Name;
            saved.Layout.Description = project.Layout.Description;
            HudProjectStore.Save(saved, dataDir);
            var extrasWritten = project.ExtraFiles.Count > 0
                ? HudProjectStore.WriteExtraFiles(dataDir, project.ExtraFiles, mergeCollections: true)
                : new List<string>();
            var name = string.IsNullOrWhiteSpace(project.Name) ? saved.Layout.Name : project.Name;
            if (!string.IsNullOrWhiteSpace(name))
            {
                saved.Layout.Name = name;
                HudProjectStore.SaveLayoutFile(Path.Combine(dataDir, HudProjectFiles.LayoutFileName), saved.Layout);
            }
            return new StyleApplyResult
            {
                Ok = true,
                Message = "已导入工程包：" + Path.GetFileName(path) + (extrasWritten.Count > 0 ? "（含 " + extrasWritten.Count + " 个扩展文件）" : ""),
                BackupDirectory = backupDir,
                StyleTitle = Path.GetFileName(path),
                ProjectMode = true,
                ProjectName = name,
                ProjectDescription = project.Description,
                Warnings = warnings.ToArray(),
            };
        }
        catch (Exception ex)
        {
            return new StyleApplyResult { Ok = false, Message = "导入工程包失败：" + ex.Message };
        }
    }

    /// <summary>Import a single color file; only the color part is replaced (project or old data).</summary>
    public static StyleApplyResult ImportColorFile(string path, string dataDir, bool backupAlready = false)
    {
        try
        {
            if (!File.Exists(path)) return new StyleApplyResult { Ok = false, Message = "颜色文件不存在：" + path };
            var backupDir = backupAlready ? "" : Backup(dataDir, "import");
            var text = File.ReadAllText(path);
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            var isNew = root.TryGetProperty("format", out _) && root.TryGetProperty("data", out _)
                        || path.EndsWith(".hudcolor", StringComparison.OrdinalIgnoreCase);
            if (HudProjectStore.IsNewPackage(dataDir))
            {
                HudColorProject projectColor;
                if (isNew)
                {
                    projectColor = HudProjectStore.LoadColorFile(path, new List<string>()) ?? new HudColorProject();
                }
                else
                {
                    var oldColor = JsonSerializer.Deserialize<HudColorFile>(text, HudCustomizationLoader.JsonOptions)
                                   ?? throw new InvalidDataException("颜色文件无法解析");
                    projectColor = new HudColorProject { Themes = oldColor.Themes, Overrides = oldColor.Overrides };
                }
                HudProjectStore.SaveColorFile(Path.Combine(dataDir, HudProjectFiles.ColorFileName), projectColor);
            }
            else
            {
                HudColorFile oldColor;
                if (isNew)
                {
                    var projectColor = HudProjectStore.LoadColorFile(path, new List<string>()) ?? new HudColorProject();
                    oldColor = new HudColorFile { Themes = projectColor.Themes, Overrides = projectColor.Overrides };
                }
                else
                {
                    oldColor = JsonSerializer.Deserialize<HudColorFile>(text, HudCustomizationLoader.JsonOptions)
                               ?? throw new InvalidDataException("颜色文件无法解析");
                }
                File.WriteAllText(Path.Combine(dataDir, "hud-color.json"),
                    JsonSerializer.Serialize(oldColor, HudCustomizationLoader.JsonOptions));
            }
            return new StyleApplyResult
            {
                Ok = true,
                Message = "已导入颜色（仅替换颜色）：" + Path.GetFileName(path),
                BackupDirectory = backupDir,
                StyleTitle = Path.GetFileName(path),
                ProjectMode = HudProjectStore.IsNewPackage(dataDir),
            };
        }
        catch (Exception ex)
        {
            return new StyleApplyResult { Ok = false, Message = "导入颜色失败：" + ex.Message };
        }
    }

    /// <summary>Restore a backup directory created by Backup/legacy-v1: replaces layout/engine files
    /// and MFD docs but keeps the local hud-config.json. Returns the pre-restore backup directory.</summary>
    public static string RestoreBackup(string source, string dataDir)
    {
        if (!Directory.Exists(source)) throw new DirectoryNotFoundException("备份目录不存在：" + source);
        var backupDir = Backup(dataDir, "backup-restore");
        foreach (var pattern in new[] { "hud-*", "mfd-*" })
            foreach (var file in Directory.GetFiles(dataDir, pattern))
            {
                var name = Path.GetFileName(file);
                if (string.Equals(name, "hud-config.json", StringComparison.OrdinalIgnoreCase)) continue;
                File.Delete(file);
            }
        foreach (var file in Directory.GetFiles(source))
        {
            var name = Path.GetFileName(file);
            if (string.Equals(name, "hud-config.json", StringComparison.OrdinalIgnoreCase)) continue;
            File.Copy(file, Path.Combine(dataDir, name), overwrite: true);
        }
        return backupDir;
    }

    private static HudColorFile? LoadCurrentColor(string dataDir)
    {
        var newPath = Path.Combine(dataDir, HudProjectFiles.ColorFileName);
        if (File.Exists(newPath))
        {
            var projectColor = HudProjectStore.LoadColorFile(newPath, new List<string>());
            if (projectColor is not null)
                return new HudColorFile { Themes = projectColor.Themes, Overrides = projectColor.Overrides };
        }
        var oldColor = Path.Combine(dataDir, "hud-color.json");
        if (File.Exists(oldColor))
        {
            try { return JsonSerializer.Deserialize<HudColorFile>(File.ReadAllText(oldColor), HudCustomizationLoader.JsonOptions); }
            catch { }
        }
        var theme = Path.Combine(dataDir, "hud-theme.json");
        if (File.Exists(theme))
        {
            try
            {
                var oldTheme = JsonSerializer.Deserialize<HudThemeFile>(File.ReadAllText(theme), HudCustomizationLoader.JsonOptions);
                if (oldTheme is not null) return new HudColorFile { Themes = oldTheme.Themes };
            }
            catch { }
        }
        return null;
    }

    private static void ApplyClassicStyle(string folder, string layoutPath, string dataDir, string? color,
        string? oldColorPath = null)
    {
        string? colorPath = null;
        if (!string.IsNullOrWhiteSpace(color))
        {
            var exact = Path.Combine(folder, "colors", "布局1 " + color + ".wthud-color.json");
            if (File.Exists(exact)) colorPath = exact;
            else
            {
                var colorsDir = Path.Combine(folder, "colors");
                colorPath = Directory.GetFiles(folder, "*" + color + "*.wthud-color.json").FirstOrDefault();
                if (colorPath is null && Directory.Exists(colorsDir))
                    colorPath = Directory.GetFiles(colorsDir, "*" + color + "*.wthud-color.json").FirstOrDefault();
            }
        }
        if (colorPath is null || !File.Exists(colorPath))
        {
            if (oldColorPath is not null && File.Exists(oldColorPath)) colorPath = oldColorPath;
            else
            {
                var direct = Path.Combine(folder, "hud-color.json");
                colorPath = File.Exists(direct) ? direct : Directory.GetFiles(folder, "*.wthud-color.json").FirstOrDefault();
                if (colorPath is null)
                {
                    var colorsDir = Path.Combine(folder, "colors");
                    if (Directory.Exists(colorsDir))
                        colorPath = Directory.GetFiles(colorsDir, "*.wthud-color.json").OrderBy(p => p, StringComparer.OrdinalIgnoreCase).FirstOrDefault();
                }
            }
        }
        var layout = JsonSerializer.Deserialize<HudLayoutFile>(File.ReadAllText(layoutPath),
            HudCustomizationLoader.JsonOptions) ?? throw new InvalidDataException("hud-layout.json 无法解析");
        HudColorFile? colorFile = null;
        if (colorPath is not null && File.Exists(colorPath) && !colorPath.EndsWith("hud-theme.json", StringComparison.OrdinalIgnoreCase))
            colorFile = JsonSerializer.Deserialize<HudColorFile>(File.ReadAllText(colorPath), HudCustomizationLoader.JsonOptions);
        if (colorFile is null)
        {
            var themePath = Path.Combine(folder, "hud-theme.json");
            if (File.Exists(themePath))
            {
                var theme = JsonSerializer.Deserialize<HudThemeFile>(File.ReadAllText(themePath), HudCustomizationLoader.JsonOptions);
                if (theme is not null) colorFile = new HudColorFile { Themes = new Dictionary<string, HudThemeTokens>(theme.Themes) };
            }
        }
        colorFile ??= new HudColorFile { Themes = new Dictionary<string, HudThemeTokens>(HudDefaults.CreateTheme().Themes) };
        var text = FindFile(folder, "hud-text.json");
        var textFile = text is not null
            ? JsonSerializer.Deserialize<HudTextFile>(File.ReadAllText(text), HudCustomizationLoader.JsonOptions) ?? new HudTextFile()
            : new HudTextFile();
        var set = new HudCustomizationSet
        {
            Layout = layout,
            Text = textFile,
            Theme = new HudThemeFile { Themes = new Dictionary<string, HudThemeTokens>(colorFile.Themes) },
            Color = colorFile,
            BaseDirectory = dataDir,
            UiScale = 1.0,
            ProjectMode = false,
            ProjectDirectory = null,
        };
        set.EffectiveLayout = set.BuildEffectiveLayout(null);

        foreach (var old in new[]
                 {
                     HudProjectFiles.LayoutFileName, HudProjectFiles.ModulesFileName,
                     HudProjectFiles.ColorFileName, "hud-project.json", "hud-theme.json", "hud-color.json",
                 })
        {
            var path = Path.Combine(dataDir, old);
            if (File.Exists(path)) File.Delete(path);
        }
        var layoutError = set.SaveLayout();
        if (layoutError is not null) throw new InvalidOperationException(layoutError);
        var colorError = set.SaveColor();
        if (colorError is not null) throw new InvalidOperationException(colorError);
        var textError = set.SaveText();
        if (textError is not null) throw new InvalidOperationException(textError);
    }
}
