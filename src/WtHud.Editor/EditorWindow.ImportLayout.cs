// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WtHud.Customization;
using WtHud.Engine;

namespace WtHud.UI.EditorWpf;

/// <summary>
/// The single "导入布局" entry. Official styles and custom layouts are the same config sets:
/// a folder may be a 1.0 project set, an old hud-layout set, or a single config; a single file
/// replaces only its own part (e.g. .hudcolor only replaces color). Every import backs up the
/// current hud-* files first and never touches hud-config.json.
/// </summary>
public sealed partial class EditorWindow
{
    private void OnImportLayout(object sender, RoutedEventArgs e)
    {
        var dataDir = WtHud.AppPaths.DataDirectory;
        var dialog = new Window
        {
            Title = "导入布局",
            Owner = this,
            Width = 480,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = EditorUi.Background,
            Foreground = EditorUi.Text,
        };
        var panel = new StackPanel { Margin = new Thickness(18) };
        panel.Children.Add(new TextBlock
        {
            Text = "导入布局 / 配置",
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 4),
        });
        panel.Children.Add(new TextBlock
        {
            Text = "官方布局和自定义布局使用同一套配置文件：文件夹按整套导入，单文件只替换对应部分\n" +
                   "（例如只选 .hudcolor 就只换颜色，布局/模块/文本不动）。\n" +
                   "导入前自动备份当前 hud-* 到 data\\backup-import-时间戳\\；hud-config.json 不改动；导入后重启 HUD 生效。",
            Foreground = EditorUi.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 12),
        });
        string? picked = null;
        void Choice(string label, string action, string hint)
        {
            var button = new Button
            {
                Content = label,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(12, 7, 12, 7),
                Margin = new Thickness(0, 0, 0, 6),
                Background = EditorUi.Input,
                Foreground = EditorUi.Text,
                BorderBrush = EditorUi.Border,
                ToolTip = hint,
            };
            button.Click += (_, _) => { picked = action; dialog.DialogResult = true; };
            panel.Children.Add(button);
        }
        panel.Children.Add(new TextBlock { Text = "官方布局（configs/styles）", Foreground = EditorUi.Muted, Margin = new Thickness(0, 4, 0, 4) });
        if (OfficialStyleApplier.FindStyleDirectory("FFR-41MR", dataDir) is not null)
            Choice("FFR-41MR · 科幻三环（新布局）", "style:FFR-41MR", "1.0 工程三件套：半环航向 / 纵向三环 / 俯仰梯 / 只滚转地平线 / FPM / 燃油环表 / 四类告警变色");
        if (OfficialStyleApplier.FindStyleDirectory("布局2", dataDir) is not null)
            Choice("布局2 · 目标（新布局）", "style:布局2", "1.0 工程三件套：三环 / 击落播报 / 瞄准 / 俯仰梯裁剪 / 镜像条带");
        if (OfficialStyleApplier.FindStyleDirectory("布局1", dataDir) is not null)
        {
            Choice("布局1 · 经典 · 绿色", "style:布局1:绿色", "老布局 + legacyEngine + 绿色配色");
            Choice("布局1 · 经典 · 紫色", "style:布局1:紫色", "老布局 + legacyEngine + 紫色配色");
            Choice("布局1 · 经典 · 黄色", "style:布局1:黄色", "老布局 + legacyEngine + 黄色配色");
        }
        panel.Children.Add(new TextBlock { Text = "自定义布局", Foreground = EditorUi.Muted, Margin = new Thickness(0, 8, 0, 4) });
        Choice("选择布局文件夹（在文件夹内选任一配置文件）…", "folder", "在目标文件夹内任选一个配置文件，按整个文件夹整套导入（hud-layout/modules/color 或旧 hud-layout.json）");
        Choice("选择配置文件…（可多选）", "files", "选一个或多个 .hudlayout / .hudmodules / .hudcolor / .wthudpkg / 旧 .json；单文件只替换对应部分");
        var cancel = new Button { Content = "取消", HorizontalAlignment = HorizontalAlignment.Right, Padding = new Thickness(14, 5, 14, 5), Margin = new Thickness(0, 8, 0, 0) };
        cancel.Click += (_, _) => dialog.DialogResult = false;
        panel.Children.Add(cancel);
        dialog.Content = panel;
        if (dialog.ShowDialog() != true || picked is null) return;

        if (picked == "folder")
        {
            var locate = new Microsoft.Win32.OpenFileDialog
            {
                Title = "在目标布局文件夹里任选一个配置文件（按整个文件夹导入）",
                Filter = "所有文件|*.*",
            };
            if (locate.ShowDialog() != true) return;
            var folder = Path.GetDirectoryName(locate.FileName);
            if (!string.IsNullOrEmpty(folder)) ApplyImportFolder(folder, null);
            return;
        }
        if (picked == "files")
        {
            var fileDialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "选择配置文件（可多选；单文件只替换对应配置）",
                Multiselect = true,
                Filter = "WtHud 配置|*.hudlayout;*.hudmodules;*.hudcolor;*.wthudpkg;*.json;*.wthud-color.json;*.wthud-layout.json;*.wthud-config.json|所有文件|*.*",
            };
            if (fileDialog.ShowDialog() != true) return;
            ApplyImportFiles(fileDialog.FileNames);
            return;
        }
        if (picked.StartsWith("style:", StringComparison.Ordinal))
        {
            var spec = picked["style:".Length..];
            var color = spec.StartsWith("布局1:", StringComparison.Ordinal) ? spec["布局1:".Length..] : null;
            var styleName = spec.StartsWith("布局1", StringComparison.Ordinal) ? "布局1" : "布局2";
            var styleDir = OfficialStyleApplier.FindStyleDirectory(styleName, dataDir);
            if (styleDir is null)
            {
                MessageBox.Show(this, "找不到官方布局目录：configs\\styles\\" + styleName, "导入布局", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            ApplyImportFolder(styleDir, color);
        }
    }

    private void ApplyImportFolder(string folder, string? color)
    {
        var result = OfficialStyleApplier.ImportFolder(folder, WtHud.AppPaths.DataDirectory, color, "import");
        FinishImport(result);
    }

    private void ApplyImportFiles(string[] files)
    {
        if (files.Length == 0) return;
        var dataDir = WtHud.AppPaths.DataDirectory;
        try
        {
            if (files.Length > 1)
            {
                // A multi-file selection is just a layout set: stage the files in a temp folder and
                // run the same folder importer (layout+modules(+color), old set, or color-only).
                var temp = Path.Combine(Path.GetTempPath(), "wthud-import-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(temp);
                try
                {
                    foreach (var file in files)
                        File.Copy(file, Path.Combine(temp, Path.GetFileName(file)), overwrite: true);
                    var result = OfficialStyleApplier.ImportFolder(temp, dataDir, null, "import");
                    FinishImport(result);
                }
                finally
                {
                    try { Directory.Delete(temp, true); } catch { }
                }
                return;
            }

            var path = files[0];
            var ext = Path.GetExtension(path).ToLowerInvariant();
            var name = Path.GetFileName(path).ToLowerInvariant();
            if (ext == ".wthudpkg")
            {
                FinishImport(OfficialStyleApplier.ImportPackage(path, dataDir));
                return;
            }
            if (ext == ".hudcolor" || name.EndsWith(".wthud-color.json", StringComparison.Ordinal)
                || name == "hud-color.json" || name == "hud-theme.json")
            {
                FinishImport(OfficialStyleApplier.ImportColorFile(path, dataDir));
                return;
            }
            if (ext is ".hudlayout" or ".hudmodules")
            {
                var backup = OfficialStyleApplier.Backup(dataDir, "import");
                ImportProjectFile(path, ext == ".hudlayout" ? "layout" : "modules");
                SavePartialImport(backup, "已导入 " + Path.GetFileName(path) + "（仅替换对应配置）");
                return;
            }
            // Old-format layout/text/bundle JSON: existing part importer, then save current mode.
            var before = _dirty;
            var oldBackup = OfficialStyleApplier.Backup(dataDir, "import");
            ImportLegacyJson(path);
            if (!_dirty && !before)
            {
                try { Directory.Delete(oldBackup, true); } catch { }
                return;
            }
            SavePartialImport(oldBackup, "已导入 " + Path.GetFileName(path) + "（仅替换所选部分）");
        }
        catch (Exception ex)
        {
            SetProblems(new[] { "导入布局失败：" + ex.Message });
            MessageBox.Show(this, "导入布局失败：\n" + ex.Message, "导入布局", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void SavePartialImport(string backupDir, string message)
    {
        var warnings = _problems.Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
        var error = _set.SaveAll();
        if (error is not null)
        {
            SetProblems(new[] { "保存导入结果失败：" + error });
            MessageBox.Show(this, "保存导入结果失败：\n" + error, "导入布局", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        ReloadEditorSetFromDisk(WtHud.AppPaths.DataDirectory);
        RefreshAfterImport();
        SyncProjectIdentity(_set.LayoutName, _set.LayoutDescription);
        ShowImportDone(message, backupDir, warnings);
    }

    private void FinishImport(StyleApplyResult result)
    {
        if (!result.Ok)
        {
            SetProblems(new[] { result.Message });
            MessageBox.Show(this, result.Message, "导入布局", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        ReloadEditorSetFromDisk(WtHud.AppPaths.DataDirectory);
        RefreshAfterImport();
        SyncProjectIdentity(result.ProjectName, result.ProjectDescription);
        ShowImportDone(result.Message, result.BackupDirectory, result.Warnings);
    }

    private void SyncProjectIdentity(string? name, string? description)
    {
        if (_project is null) return;
        var dataDir = WtHud.AppPaths.DataDirectory;
        var dirName = new DirectoryInfo(dataDir).Name;
        var generic = string.IsNullOrWhiteSpace(_project.Name)
                      || string.Equals(_project.Name, "data", StringComparison.OrdinalIgnoreCase)
                      || string.Equals(_project.Name, dirName, StringComparison.OrdinalIgnoreCase)
                      || _project.Name.StartsWith("import-", StringComparison.OrdinalIgnoreCase)
                      || _project.Name.StartsWith("style-", StringComparison.OrdinalIgnoreCase);
        if (generic && !string.IsNullOrWhiteSpace(name)) _project.Name = name;
        if (!string.IsNullOrWhiteSpace(description)
            && (string.IsNullOrWhiteSpace(_project.Description) || _project.Description.Contains("自动迁移")))
            _project.Description = description;
        if (!string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(_set.LayoutName)) _set.LayoutName = name;
        if (!string.IsNullOrWhiteSpace(description) && string.IsNullOrWhiteSpace(_set.LayoutDescription)) _set.LayoutDescription = description;
    }

    private void ShowImportDone(string message, string backupDir, IEnumerable<string>? warnings = null)
    {
        var dataDir = WtHud.AppPaths.DataDirectory;
        var warningList = (warnings ?? Array.Empty<string>()).Where(w => !string.IsNullOrWhiteSpace(w)).Distinct().ToList();
        _dirty = false;
        DirtyText.Text = "● 已保存";
        DirtyText.Foreground = (Brush)FindResource("SuccessBrush");
        UpdateProjectLabel();
        SaveProjectState(force: true);
        // Keep dependency/parse warnings visible instead of clearing them with the success dialog.
        SetProblems(warningList);
        var note = warningList.Count > 0
            ? "\n\n注意 " + warningList.Count + " 条提示（见问题面板）：\n· " + string.Join("\n· ", warningList.Take(6))
            : "";
        MessageBox.Show(this,
            message + "。\n当前数据：\n" + dataDir +
            (string.IsNullOrEmpty(backupDir) ? "" : "\n旧数据备份：" + backupDir) +
            note +
            "\n\nhud-config.json（按键/玩家名/击落播报）未改动，需在本机设置。\n"
            + "布局/项目已通知正在运行的 HUD 自动热重载；若未生效，重启 HUD 即可。",
            "导入布局", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void ReloadEditorSetFromDisk(string dataDir)
    {
        var loaded = HudProjectBridge.LoadEditorSet(dataDir);
        _set.Layout = loaded.Layout;
        _set.Text = loaded.Text;
        _set.Theme = loaded.Theme;
        _set.Color = loaded.Color;
        _set.UiScale = loaded.UiScale;
        _set.LayoutName = loaded.LayoutName;
        _set.LayoutDescription = loaded.LayoutDescription;
        _set.ProjectMode = loaded.ProjectMode;
        _set.ProjectDirectory = loaded.ProjectDirectory;
        _set.Warnings.Clear();
        _set.Warnings.AddRange(loaded.Warnings);
        _set.EffectiveLayout = _set.BuildEffectiveLayout(null);
    }

    private void RefreshAfterImport()
    {
        _canvasBoxes.Clear();
        _canvasSelection.Clear();
        _canvasSelectedModuleId = null;
        BuildTree();
        InitInlineTabs();
        InspectorBody.Children.Clear();
        InspectorTitle.Text = "选择一个节点";
        UpdateSelectionBreadcrumb(null);
        if (WorkspaceTabs.SelectedIndex == 1) RefreshCanvasData(useUnsaved: false);
        else RefreshCanvas();
        _dirty = false;
        DirtyText.Text = "● 已保存";
        DirtyText.Foreground = (Brush)FindResource("SuccessBrush");
        UpdateProjectLabel();
        SaveProjectState(force: true);
        RefreshPreview();
        HudReloadSignal.Notify();
        StatusText.Text = "已导入布局（" + (_set.ProjectMode ? "1.0 工程" : "经典旧布局") + "）";
    }
}
