// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WtHud.Customization;
using WtHud.Engine;

namespace WtHud.UI.EditorWpf;

/// <summary>Project workspace actions: new/save-as/convert, portable launch, backup restore, leave guard.</summary>
public sealed partial class EditorWindow
{
    private sealed record BaseChoice(string Key, string Label);

    private static Dictionary<string, string> BuildManifestFor(string dir)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, file, _) in ProjectFiles)
            if (File.Exists(Path.Combine(dir, file))) result[key] = file;
        return result;
    }

    private void LaunchEditorWindow(string dataDir)
    {
        var psi = new ProcessStartInfo
        {
            FileName = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "WtHud.Editor.exe"),
            UseShellExecute = false,
        };
        psi.ArgumentList.Add("--dir");
        psi.ArgumentList.Add(dataDir);
        psi.Environment["WTHUD_DATA_DIR"] = dataDir;
        Process.Start(psi);
    }

    /// <summary>Save/discard/cancel guard used before closing or switching projects.</summary>
    private bool TrySaveBeforeLeave()
    {
        if (!_dirty) return true;
        var answer = MessageBox.Show(this,
            "当前项目有未保存修改。\n\n是：保存后继续\n否：放弃修改后继续\n取消：留在编辑器",
            "未保存修改", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        if (answer == MessageBoxResult.Cancel) return false;
        if (answer == MessageBoxResult.Yes)
        {
            var error = _set.SaveAll();
            if (error is not null)
            {
                SetProblems(new[] { "保存失败：" + error });
                MessageBox.Show(this, "保存失败：\n" + error, "未保存修改", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
            SaveProjectState(force: true);
            _dirty = false;
            DirtyText.Text = "● 已保存";
            DirtyText.Foreground = BuildBrush("SuccessBrush");
        }
        else
        {
            _dirty = false;
        }
        return true;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!TrySaveBeforeLeave())
        {
            e.Cancel = true;
            return;
        }
        base.OnClosing(e);
    }

    private void OnNewProject(object sender, RoutedEventArgs e) =>
        ShowNewProjectDialog("style:经典功能占位符", "我的HUD", "新建 HUD 项目");

    private void OnSaveProjectAs(object sender, RoutedEventArgs e) =>
        ShowNewProjectDialog("current", (_project?.Name ?? "我的HUD") + "-副本", "另存为 HUD 项目");

    private void OnConvertToProject(object sender, RoutedEventArgs e)
    {
        if (_set.ProjectMode)
        {
            MessageBox.Show(this, "当前已经是 1.0 工程，无需转换。", "转换为 1.0 工程",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        ShowNewProjectDialog("current", (_project?.Name ?? "我的HUD") + "-1.0", "转换为 1.0 工程（另存为）");
    }

    private void ShowNewProjectDialog(string defaultBase, string defaultName, string title)
    {
        var dataDir = WtHud.AppPaths.DataDirectory;
        var parent = Path.GetDirectoryName(dataDir) ?? dataDir;
        var window = new Window
        {
            Title = title,
            Owner = this,
            Width = 600,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = EditorUi.Background,
            Foreground = EditorUi.Text,
        };
        var panel = new StackPanel { Margin = new Thickness(18) };
        panel.Children.Add(new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
        panel.Children.Add(new TextBlock
        {
            Text = "新项目会写入独立的数据目录，不影响当前项目。\n" +
                   "默认来源「功能占位符 · 经典全功能」：自动带上布局1的全部经典功能（中性极简占位图形，可逐个替换）；也可选空白、当前布局副本、官方布局1/2/FFR-31MR/D 或任意布局文件夹；旧布局会在新项目里转换为 1.0 工程。\n" +
                   "新项目会继承当前 hud-config.json（按键/玩家名/击落播报）和当前自定义 MFD/变量/单元/功能（来源里已有的不覆盖）。",
            Foreground = EditorUi.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 12),
        });
        TextBox Field(string text = "") => new()
        {
            Text = text,
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            Margin = new Thickness(0, 0, 0, 10),
            Height = 30,
        };
        void Label(string text) => panel.Children.Add(new TextBlock { Text = text, Foreground = EditorUi.Muted, Margin = new Thickness(0, 0, 0, 4) });
        var nameBox = Field(defaultName);
        Label("项目名称");
        panel.Children.Add(nameBox);
        var choices = new[]
        {
            new BaseChoice("style:经典功能占位符", "功能占位符 · 经典全功能（推荐）"),
            new BaseChoice("current", "当前布局副本（含当前模式，旧布局会转为 1.0）"),
            new BaseChoice("style:FFR-31MR-D", "官方 FFR-31MR/D · 雪风（科幻三环）"),
            new BaseChoice("style:布局2", "官方 布局2 · 目标（新布局）"),
            new BaseChoice("style:布局1", "官方 布局1 · 经典（1.0 重写）"),
            new BaseChoice("folder", "从布局文件夹…（1.0 三件套或旧布局；旧布局会转为 1.0）"),
            new BaseChoice("empty", "空白 1.0 工程（没有预置布局）"),
        };
        var baseBox = new ComboBox
        {
            ItemsSource = choices,
            DisplayMemberPath = nameof(BaseChoice.Label),
            SelectedItem = choices.FirstOrDefault(c => c.Key == defaultBase) ?? choices[0],
            Height = 30,
            Margin = new Thickness(0, 0, 0, 10),
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
        };
        Label("布局来源");
        panel.Children.Add(baseBox);
        var folderPanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        var folderBox = new TextBox
        {
            Width = 430,
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            Margin = new Thickness(0, 0, 8, 0),
        };
        var browseSource = new Button { Content = "选择布局文件夹…", Padding = new Thickness(10, 4, 10, 4) };
        browseSource.Click += (_, _) =>
        {
            var picked = PromptFolder("选择布局文件夹（整套导入，作为新项目来源）");
            if (!string.IsNullOrEmpty(picked)) folderBox.Text = picked;
        };
        folderPanel.Children.Add(folderBox);
        folderPanel.Children.Add(browseSource);
        var folderLabel = new TextBlock { Text = "布局文件夹", Foreground = EditorUi.Muted, Margin = new Thickness(0, 0, 0, 4) };
        void SyncFolderVisibility()
        {
            var visible = (baseBox.SelectedItem as BaseChoice)?.Key == "folder" ? Visibility.Visible : Visibility.Collapsed;
            folderLabel.Visibility = visible;
            folderPanel.Visibility = visible;
        }
        baseBox.SelectionChanged += (_, _) => SyncFolderVisibility();
        panel.Children.Add(folderLabel);
        panel.Children.Add(folderPanel);
        SyncFolderVisibility();

        var destBox = Field(Path.Combine(parent, defaultName));
        Label("新项目数据目录（必须为空目录/不存在；会自动创建）");
        panel.Children.Add(destBox);
        var browseDest = new Button { Content = "选择目录…", Padding = new Thickness(10, 4, 10, 4), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 10) };
        browseDest.Click += (_, _) =>
        {
            var picked = PromptFolder("选择新 HUD 项目的目录（可新建空文件夹）");
            if (!string.IsNullOrEmpty(picked)) destBox.Text = picked;
        };
        panel.Children.Add(browseDest);
        var autoDest = true;
        nameBox.TextChanged += (_, _) =>
        {
            if (!autoDest) return;
            var n = nameBox.Text.Trim();
            if (n.Length > 0 && Path.GetDirectoryName(destBox.Text) is { } d)
                destBox.Text = Path.Combine(d, n);
        };
        destBox.TextChanged += (_, _) => autoDest = false;

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0) };
        var cancel = new Button { Content = "取消", Padding = new Thickness(14, 5, 14, 5), Margin = new Thickness(0, 0, 8, 0) };
        cancel.Click += (_, _) => window.DialogResult = false;
        var ok = new Button { Content = title.StartsWith("另存为") ? "另存为" : title.StartsWith("转换") ? "转换并另存" : "创建项目", Padding = new Thickness(14, 5, 14, 5), Background = EditorUi.Accent, Foreground = EditorUi.Background, BorderBrush = EditorUi.Border };
        ok.Click += (_, _) => window.DialogResult = true;
        buttons.Children.Add(cancel);
        buttons.Children.Add(ok);
        panel.Children.Add(buttons);
        window.Content = panel;
        if (window.ShowDialog() != true) return;

        var projectName = nameBox.Text.Trim();
        if (projectName.Length == 0)
        {
            MessageBox.Show(this, "项目名称不能为空。", title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var baseKey = (baseBox.SelectedItem as BaseChoice)?.Key ?? "current";
        var dest = destBox.Text.Trim();
        if (dest.Length == 0)
        {
            MessageBox.Show(this, "请选择新项目数据目录。", title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        dest = Path.GetFullPath(dest);
        if (string.Equals(dest, Path.GetFullPath(dataDir), StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show(this, "新项目目录不能是当前数据目录；请另选一个空目录。", title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (Directory.Exists(dest) && Directory.EnumerateFileSystemEntries(dest).Any())
        {
            MessageBox.Show(this, "目标目录不是空目录：\n" + dest + "\n请选择一个空目录或新目录。", title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (baseKey == "folder")
        {
            var src = folderBox.Text.Trim();
            if (src.Length == 0 || !Directory.Exists(src))
            {
                MessageBox.Show(this, "请选择有效的布局文件夹。", title, MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }
        if (!TrySaveBeforeLeave()) return;
        try
        {
            CreateProjectFromBase(projectName, baseKey, folderBox.Text.Trim(), dest);
            LaunchEditorWindow(dest);
            _dirty = false;
            Close();
        }
        catch (Exception ex)
        {
            SetProblems(new[] { "创建项目失败：" + ex.Message });
            MessageBox.Show(this, "创建项目失败：\n" + ex.Message, title, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void CreateProjectFromBase(string name, string baseKey, string sourceFolder, string dest)
    {
        var current = WtHud.AppPaths.DataDirectory;
        Directory.CreateDirectory(dest);
        if (baseKey == "empty")
        {
            var empty = new HudProject
            {
                Layout = new HudProjectLayoutFile { Name = name, Description = "空白 HUD 工程" },
                Modules = new HudModulesFile(),
                Color = new HudColorProject(),
                Directory = dest,
                Name = name,
                Description = "空白 HUD 工程",
            };
            HudProjectStore.Save(empty, dest);
        }
        else if (baseKey == "current")
        {
            var project = HudProjectStore.Load(current, persistConverted: false);
            project.Name = name;
            project.Description = _project?.Description ?? project.Description;
            project.Layout.Name = name;
            HudProjectStore.Save(project, dest);
        }
        else if (baseKey.StartsWith("style:", StringComparison.Ordinal))
        {
            var spec = baseKey["style:".Length..];
            if (string.Equals(spec, "FFR-41MR", StringComparison.OrdinalIgnoreCase)) spec = "FFR-31MR-D";
            var isNew = spec is "布局2" or "FFR-31MR-D" or "布局1" or "经典功能占位符" || spec.StartsWith("布局1:", StringComparison.Ordinal);
            var styleName = spec.StartsWith("布局1", StringComparison.Ordinal) ? "布局1" : spec;
            string? color = null;
            var styleDir = OfficialStyleApplier.FindStyleDirectory(styleName, current);
            if (styleDir is null) throw new DirectoryNotFoundException("找不到官方风格目录：" + styleName);
            if (isNew)
            {
                // 1.0 official/new-layout seeds: copy the native 1.0 files verbatim. Going through
                // the legacy bridge here would flatten custom units (line/circle/polyline/expressions),
                // which is exactly what a new layout seed must preserve.
                Directory.CreateDirectory(dest);
                foreach (var file in Directory.EnumerateFiles(styleDir, "hud-*"))
                    File.Copy(file, Path.Combine(dest, Path.GetFileName(file)), overwrite: true);
            }
            else
            {
                var result = OfficialStyleApplier.ImportFolder(styleDir, dest, color, "new", preserveFeatures: false);
                if (!result.Ok) throw new InvalidOperationException(result.Message);
            }
        }
        else if (baseKey == "folder")
        {
            var result = OfficialStyleApplier.ImportFolder(sourceFolder, dest, null, "new");
            if (!result.Ok) throw new InvalidOperationException(result.Message);
        }

        // Local settings follow the user; engine extras fill anything the source didn't carry.
        var config = Path.Combine(current, "hud-config.json");
        if (File.Exists(config) && !File.Exists(Path.Combine(dest, "hud-config.json")))
            File.Copy(config, Path.Combine(dest, "hud-config.json"));
        var currentExtras = HudProjectStore.CollectExtraFiles(current);
        foreach (var (relative, content) in currentExtras)
        {
            var target = Path.Combine(dest, relative);
            if (!File.Exists(target))
            {
                var dir = Path.GetDirectoryName(target);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(target, content);
            }
        }

        // New projects are always 1.0 projects (classic sources are converted here).
        var finalProject = HudProjectStore.Load(dest, persistConverted: false);
        finalProject.Name = name;
        var description = baseKey == "current"
            ? (_project?.Description ?? finalProject.Description)
            : finalProject.Description;
        if (string.IsNullOrWhiteSpace(description) || description.Contains("自动迁移"))
            description = baseKey == "empty" ? "空白 HUD 工程" : "从 " + (baseKey == "folder" ? Path.GetFileName(sourceFolder.TrimEnd(Path.DirectorySeparatorChar)) : "布局来源") + " 创建的 HUD";
        finalProject.Description = description;
        finalProject.Layout.Name = name;
        finalProject.Layout.Description = description;
        HudProjectStore.Save(finalProject, dest);

        // An import into a fresh directory creates an empty pre-import backup; drop it.
        foreach (var backup in Directory.GetDirectories(dest, "new-*"))
        {
            try { if (!Directory.EnumerateFiles(backup).Any()) Directory.Delete(backup, true); } catch { }
        }
        var state = new HudProjectFile
        {
            Name = name,
            Description = finalProject.Description,
            DataDirectory = dest,
            Files = BuildManifestFor(dest),
            UpdatedUtc = DateTime.UtcNow,
        };
        File.WriteAllText(Path.Combine(dest, "hud-project.json"), JsonSerializer.Serialize(state, ProjectJsonOptions));
    }

    private void OnBackupRestore(object sender, RoutedEventArgs e)
    {
        var dataDir = WtHud.AppPaths.DataDirectory;
        var backups = Directory.Exists(dataDir)
            ? Directory.GetDirectories(dataDir)
                .Select(d => new DirectoryInfo(d))
                .Where(d => d.Name.StartsWith("backup-", StringComparison.OrdinalIgnoreCase)
                            || d.Name.StartsWith("import-", StringComparison.OrdinalIgnoreCase)
                            || d.Name.StartsWith("style-", StringComparison.OrdinalIgnoreCase)
                            || d.Name.StartsWith("new-", StringComparison.OrdinalIgnoreCase)
                            || d.Name.Equals("legacy-v1", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(d => d.LastWriteTime)
                .ToList()
            : new List<DirectoryInfo>();
        var window = new Window
        {
            Title = "备份与恢复 · " + dataDir,
            Owner = this,
            Width = 620,
            Height = 480,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = EditorUi.Background,
            Foreground = EditorUi.Text,
        };
        var panel = new DockPanel { Margin = new Thickness(16) };
        var top = new TextBlock
        {
            Text = "每次导入/切换风格都会自动备份当前 hud-* 与 mfd-*。\n恢复只还原布局/模块/颜色/扩展文件，不会覆盖 hud-config.json（按键/玩家名/击落播报）；恢复前会再自动备份当前状态。",
            Foreground = EditorUi.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10),
        };
        DockPanel.SetDock(top, Dock.Top);
        panel.Children.Add(top);
        var list = new ListBox
        {
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            Margin = new Thickness(0, 0, 0, 10),
        };
        foreach (var backup in backups)
        {
            var count = Directory.GetFiles(backup.FullName).Length;
            list.Items.Add(new ListBoxItem
            {
                Content = backup.Name + "    [" + count + " 个文件 · " + backup.LastWriteTime.ToString("MM-dd HH:mm:ss") + "]",
                Tag = backup.FullName,
            });
        }
        if (backups.Count > 0) list.SelectedIndex = 0;
        panel.Children.Add(list);
        var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var close = new Button { Content = "关闭", Padding = new Thickness(14, 5, 14, 5) };
        close.Click += (_, _) => window.Close();
        var open = new Button { Content = "打开备份目录", Padding = new Thickness(14, 5, 14, 5), Margin = new Thickness(0, 0, 8, 0) };
        open.Click += (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo("explorer.exe", "\"" + dataDir + "\"") { UseShellExecute = true }); } catch { }
        };
        var restore = new Button { Content = "恢复所选", Padding = new Thickness(14, 5, 14, 5), Margin = new Thickness(0, 0, 8, 0), Background = EditorUi.Accent, Foreground = EditorUi.Background, BorderBrush = EditorUi.Border };
        restore.Click += (_, _) =>
        {
            if (list.SelectedItem is not ListBoxItem { Tag: string source } || !Directory.Exists(source)) return;
            var confirm = MessageBox.Show(window,
                "将当前数据恢复为：\n" + Path.GetFileName(source) + "\n\n当前布局/扩展会先备份为 backup-restore-*；hud-config.json 保持不变。继续？",
                "恢复备份", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;
            try
            {
                RestoreBackup(source, dataDir);
                window.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(window, "恢复失败：\n" + ex.Message, "恢复备份", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        };
        bar.Children.Add(open);
        bar.Children.Add(restore);
        bar.Children.Add(close);
        DockPanel.SetDock(bar, Dock.Bottom);
        panel.Children.Add(bar);
        window.Content = panel;
        window.ShowDialog();
    }

    private void RestoreBackup(string source, string dataDir)
    {
        var backupDir = OfficialStyleApplier.RestoreBackup(source, dataDir);
        ReloadEditorSetFromDisk(dataDir);
        RefreshAfterImport();
        SetProblems(Array.Empty<string>());
        StatusText.Text = "已从备份恢复：" + Path.GetFileName(source) + "（恢复前备份：" + backupDir + "）";
        MessageBox.Show(this,
            "已恢复备份：" + Path.GetFileName(source) + "\n恢复前状态已备份到：" + backupDir +
            "\nhud-config.json 未改动；重启 HUD 后生效。",
            "恢复备份", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
