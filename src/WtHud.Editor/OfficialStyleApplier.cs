// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.IO;
using System.Text.Json;
using WtHud.Customization;
using WtHud.Engine;

namespace WtHud.UI.EditorWpf;

public sealed class StyleApplyResult
{
    public bool Ok { get; init; }
    public string Message { get; init; } = "";
    public string BackupDirectory { get; init; } = "";
    public string StyleTitle { get; init; } = "";
    public bool ProjectMode { get; init; }
}

/// <summary>
/// One-click official style switching, shared by the editor UI and the
/// <c>WtHud.Editor.exe --apply-style 布局2 --dir &lt;data&gt;</c> CLI.
/// 布局2 = target 1.0 project; 布局1 = classic old layout + legacyEngine + chosen old color.
/// Current data is backed up first; hud-config.json is never modified.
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

    public static StyleApplyResult Apply(string tag, string dataDir)
    {
        var isNewLayout = tag == "布局2";
        var styleName = isNewLayout ? "布局2" : "布局1";
        var color = tag.StartsWith("布局1:", StringComparison.Ordinal) ? tag["布局1:".Length..] : "绿色";
        var styleDir = FindStyleDirectory(styleName, dataDir);
        if (styleDir is null)
            return new StyleApplyResult { Ok = false, Message = "找不到官方风格目录：configs\\styles\\" + styleName };
        var title = isNewLayout ? "布局2 · 目标（新布局）" : "布局1 · 经典（引擎迁移）· " + color;
        try
        {
            Directory.CreateDirectory(dataDir);
            var backupDir = Path.Combine(dataDir, "backup-style-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            var suffix = 1;
            while (Directory.Exists(backupDir)) backupDir += "-" + suffix++;
            Directory.CreateDirectory(backupDir);
            foreach (var file in Directory.GetFiles(dataDir, "hud-*"))
                File.Copy(file, Path.Combine(backupDir, Path.GetFileName(file)), overwrite: true);

            if (isNewLayout) ApplyTargetStyle(styleDir, dataDir);
            else ApplyClassicStyle(styleDir, dataDir, color);
            return new StyleApplyResult
            {
                Ok = true,
                Message = "已切换为「" + title + "」",
                BackupDirectory = backupDir,
                StyleTitle = title,
                ProjectMode = isNewLayout,
            };
        }
        catch (Exception ex)
        {
            return new StyleApplyResult { Ok = false, Message = "切换官方风格失败：" + ex.Message };
        }
    }

    private static void ApplyTargetStyle(string styleDir, string dataDir)
    {
        var project = HudProjectStore.Load(styleDir, persistConverted: false);
        var styleSet = HudProjectBridge.ToLegacySet(project, dataDir);
        styleSet.UiScale = project.Layout.UiScale > 0 ? project.Layout.UiScale : 1.0;
        styleSet.ProjectMode = true;
        styleSet.ProjectDirectory = dataDir;
        styleSet.EffectiveLayout = styleSet.BuildEffectiveLayout(null);
        var saved = HudProjectBridge.ProjectFromSet(styleSet);
        // Keep the official style name/description in the saved layout.
        saved.Layout.Name = project.Layout.Name;
        saved.Layout.Description = project.Layout.Description;
        HudProjectStore.Save(saved, dataDir);
    }

    private static void ApplyClassicStyle(string styleDir, string dataDir, string color)
    {
        var layoutPath = Path.Combine(styleDir, "hud-layout.json");
        var colorPath = Path.Combine(styleDir, "colors", "布局1 " + color + ".wthud-color.json");
        if (!File.Exists(layoutPath) || !File.Exists(colorPath))
            throw new FileNotFoundException("布局1 文件不完整：" + layoutPath + " / " + colorPath);
        var layout = JsonSerializer.Deserialize<HudLayoutFile>(File.ReadAllText(layoutPath),
            HudCustomizationLoader.JsonOptions) ?? throw new InvalidDataException("布局1 hud-layout.json 无法解析");
        var colorFile = JsonSerializer.Deserialize<HudColorFile>(File.ReadAllText(colorPath),
            HudCustomizationLoader.JsonOptions) ?? throw new InvalidDataException("布局1 颜色文件无法解析");
        var set = new HudCustomizationSet
        {
            Layout = layout,
            Text = new HudTextFile(),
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
        var features = Path.Combine(styleDir, "hud-features.json");
        if (File.Exists(features)) File.Copy(features, Path.Combine(dataDir, "hud-features.json"), overwrite: true);
    }
}
