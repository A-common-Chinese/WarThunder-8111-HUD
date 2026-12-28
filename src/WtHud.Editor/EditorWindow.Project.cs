// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WtHud.Customization;
using WtHud.Engine;

namespace WtHud.UI.EditorWpf;

/// <summary>Project entry for the editor: hud-project.json.</summary>
public sealed class HudProjectFile
{
    public int SchemaVersion { get; set; } = 1;
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string DataDirectory { get; set; } = "";
    public int ActiveTab { get; set; }
    public string? SelectedModuleId { get; set; }
    public string? SelectedMfdPageId { get; set; }
    public string? SelectedMfdItemId { get; set; }
    public string? SelectedVariable { get; set; }
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
    public Dictionary<string, string> Files { get; set; } = new(StringComparer.Ordinal);
}

public sealed partial class EditorWindow
{
    private static readonly JsonSerializerOptions ProjectJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private static Brush BuildBrush(string resourceKey) =>
        Application.Current?.TryFindResource(resourceKey) as Brush ?? Brushes.White;

    private static readonly (string Key, string File, bool Required)[] ProjectFiles =
    {
        ("layout", "hud-layout.hudlayout", true),
        ("modules", "hud-modules.hudmodules", true),
        ("color", "hud-color.hudcolor", true),
        ("config", "hud-config.json", true),
        ("mfdPages", "mfd-pages.json", false),
        ("hudUnits", "hud-units.json", false),
        ("features", "hud-features.json", false),
        ("variables", "hud-variables.json", false),
        ("catalog", "mfd-catalog.json", false),
    };

    private HudProjectFile? _project;
    private bool _projectMigrated;
    private bool _restoringProject;
    private bool _projectRestored;
    private string? _selectedVariable;

    private string ProjectPath => Path.Combine(WtHud.AppPaths.DataDirectory, "hud-project.json");

    private static string? ReadProjectField(JsonElement root, params string[] names)
    {
        foreach (var name in names)
            if (root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
                return value.GetString();
        return null;
    }

    private HudProjectFile LoadOrCreateProject()
    {
        var path = ProjectPath;
        var dataDir = WtHud.AppPaths.DataDirectory;
        if (File.Exists(path))
        {
            try
            {
                var raw = File.ReadAllText(path);
                var project = JsonSerializer.Deserialize<HudProjectFile>(raw, ProjectJsonOptions);
                if (project is not null)
                {
                    project.SchemaVersion = 1;
                    project.DataDirectory = string.IsNullOrWhiteSpace(project.DataDirectory) ? dataDir : project.DataDirectory;
                    project.Files ??= new Dictionary<string, string>(StringComparer.Ordinal);
                    if (string.IsNullOrWhiteSpace(project.Name)) project.Name = new DirectoryInfo(dataDir).Name;
                    // Migration: fill the manifest for older/incomplete project files.
                    foreach (var (key, file, _) in ProjectFiles)
                        if (!project.Files.ContainsKey(key) && File.Exists(Path.Combine(dataDir, file)))
                            project.Files[key] = file;
                    return project;
                }
            }
            catch
            {
                // Fall through to migration.
            }
        }

        var migrated = new HudProjectFile
        {
            Name = new DirectoryInfo(dataDir).Name,
            Description = "从现有数据目录自动迁移生成",
            DataDirectory = dataDir,
            Files = BuildFileManifest(),
            UpdatedUtc = DateTime.UtcNow,
        };
        _projectMigrated = true;
        try { File.WriteAllText(path, JsonSerializer.Serialize(migrated, ProjectJsonOptions)); } catch { }
        return migrated;
    }

    private Dictionary<string, string> BuildFileManifest()
    {
        var dataDir = WtHud.AppPaths.DataDirectory;
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, file, _) in ProjectFiles)
            if (File.Exists(Path.Combine(dataDir, file))) result[key] = file;
        return result;
    }

    private void InitProject()
    {
        _project = LoadOrCreateProject();
        UpdateProjectLabel();
        Loaded += (_, _) => Dispatcher.BeginInvoke(new Action(RestoreProjectState),
            System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }

    private void UpdateProjectLabel()
    {
        if (_project is null) return;
        try
        {
            var layout = string.IsNullOrWhiteSpace(_set.LayoutName) ? "未命名布局" : _set.LayoutName;
            var mode = _set.ProjectMode ? "1.0 工程" : "经典旧布局";
            ProfileText.Text = $"当前配置档 {_set.ActiveProfileId ?? "default"} · 项目 {_project.Name} · {layout}（{mode}）";
        }
        catch { }
    }

    private void SaveProjectState(bool force = false)
    {
        if (_project is null || _restoringProject || (!_projectRestored && !force)) return;
        try
        {
            _project.DataDirectory = WtHud.AppPaths.DataDirectory;
            _project.ActiveTab = WorkspaceTabs.SelectedIndex;
            _project.SelectedModuleId = _canvasSelectedModuleId;
            _project.SelectedMfdPageId = _mfdSelectedPageId;
            _project.SelectedMfdItemId = _mfdSelectedItemId;
            _project.SelectedVariable = _selectedVariable;
            _project.Files = BuildFileManifest();
            _project.UpdatedUtc = DateTime.UtcNow;
            File.WriteAllText(ProjectPath, JsonSerializer.Serialize(_project, ProjectJsonOptions));
        }
        catch
        {
            // Project journal is best-effort; never block a save on it.
        }
    }

    private void RestoreProjectState()
    {
        if (_project is null) return;
        _restoringProject = true;
        try
        {
            var tab = Math.Clamp(_project.ActiveTab, 0, 6);
            if (WorkspaceTabs.SelectedIndex != tab) WorkspaceTabs.SelectedIndex = tab;

            if (!string.IsNullOrEmpty(_project.SelectedModuleId)
                && _set.Layout.Modules.TryGetValue(_project.SelectedModuleId!, out var module))
            {
                if (tab == 1 || tab == 0) SelectCanvasModuleInInspector(module);
                else
                {
                    var item = SelectModule(module.Id);
                    if (item is not null)
                        OnTreeSelected(Tree, new RoutedPropertyChangedEventArgs<object>(item, item));
                }
            }

            if (!string.IsNullOrEmpty(_project.SelectedMfdPageId)
                && File.Exists(Path.Combine(WtHud.AppPaths.DataDirectory, "mfd-pages.json")))
            {
                if (MfdPagesHost.Content is null) OnMfdPages(this, new RoutedEventArgs());
                if (WorkspaceTabs.SelectedIndex != 4) WorkspaceTabs.SelectedIndex = 4;
                _mfdNavigate?.Invoke(_project.SelectedMfdPageId!, _project.SelectedMfdItemId);
            }

            UpdateProjectLabel();
            if (_projectMigrated)
            {
                _projectMigrated = false;
                StatusText.Text = "已从现有数据目录迁移生成 " + ProjectPath;
            }
            _projectRestored = true;
        }
        finally
        {
            _restoringProject = false;
        }
    }

    private void OnSaveProject(object sender, RoutedEventArgs e)
    {
        // "保存项目" means save everything (layout/text/color + project state), not just the journal.
        var error = _set.SaveAll();
        if (error is not null)
        {
            SetProblems(new[] { "保存失败：" + error });
            MessageBox.Show(error, "保存失败", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        _dirty = false;
        DirtyText.Text = "● 已保存";
        DirtyText.Foreground = (BuildBrush("SuccessBrush"));
        SaveProjectState(force: true);
        UpdateProjectLabel();
        HudReloadSignal.Notify();
        RefreshPreview();
        StatusText.Text = "项目已保存（布局/文本/颜色 + 项目状态）：" + ProjectPath;
    }

    private void OnProjectInfo(object sender, RoutedEventArgs e)
    {
        if (_project is null) return;
        var window = new Window
        {
            Owner = Window.GetWindow(this) ?? this,
            Title = "项目信息 · hud-project.json",
            Width = 520,
            Height = 440,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = EditorUi.Background,
            Foreground = EditorUi.Text,
        };
        var panel = new StackPanel { Margin = new Thickness(18) };
        var name = new TextBox
        {
            Text = _project.Name,
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            Margin = new Thickness(0, 0, 0, 10),
        };
        var desc = new TextBox
        {
            Text = _project.Description,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            Height = 120,
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            Margin = new Thickness(0, 0, 0, 10),
        };
        var layoutName = new TextBox
        {
            Text = _set.LayoutName,
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            Margin = new Thickness(0, 0, 0, 10),
        };
        panel.Children.Add(new TextBlock { Text = "项目名称（导出默认文件名 / 项目标识）", Foreground = EditorUi.Muted, Margin = new Thickness(0, 0, 0, 4) });
        panel.Children.Add(name);
        panel.Children.Add(new TextBlock { Text = "布局名称（写入布局文件，与项目名分开；留空则跟随项目名）", Foreground = EditorUi.Muted, Margin = new Thickness(0, 0, 0, 4) });
        panel.Children.Add(layoutName);
        panel.Children.Add(new TextBlock { Text = "说明", Foreground = EditorUi.Muted, Margin = new Thickness(0, 0, 0, 4) });
        panel.Children.Add(desc);
        var uiScaleBox = new TextBox
        {
            Text = _set.UiScale.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture),
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            Margin = new Thickness(0, 0, 0, 10),
        };
        panel.Children.Add(new TextBlock
        {
            Text = "HUD 整体缩放 uiScale（1 = 参考校准，0.65 = 当前实际比例）",
            Foreground = EditorUi.Muted,
            Margin = new Thickness(0, 0, 0, 4),
        });
        panel.Children.Add(uiScaleBox);
        panel.Children.Add(new TextBlock
        {
            Text = "瞄准模式请到模块/布局项的「瞄准覆盖」字段里改（瞄准偏移 X/Y、缩放、隐藏）。\n俯仰梯裁剪带/机头基准/90° 范围在 pitchLadder 模块参数里。",
            Foreground = EditorUi.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10),
        });
        panel.Children.Add(new TextBlock
        {
            Text = "数据目录：" + _project.DataDirectory + "\n文件清单：" + string.Join(", ", _project.Files.Keys),
            Foreground = EditorUi.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10),
        });
        var ok = new Button
        {
            Content = "保存项目信息",
            Padding = new Thickness(14, 5, 14, 5),
            HorizontalAlignment = HorizontalAlignment.Right,
            Background = EditorUi.Accent,
            Foreground = EditorUi.Background,
            BorderBrush = EditorUi.Border,
        };
        ok.Click += (_, _) =>
        {
            _project.Name = string.IsNullOrWhiteSpace(name.Text) ? new DirectoryInfo(_project.DataDirectory).Name : name.Text.Trim();
            _project.Description = desc.Text.Trim();
            _set.LayoutName = string.IsNullOrWhiteSpace(layoutName.Text) ? _project.Name : layoutName.Text.Trim();
            if (double.TryParse(uiScaleBox.Text.Trim(), System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out var uiScale) && uiScale > 0)
                _set.UiScale = uiScale;
            var saveError = _set.SaveLayout();
            if (saveError is not null)
                System.Windows.MessageBox.Show("保存布局/缩放失败：" + saveError, "项目信息",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            SaveProjectState(force: true);
            UpdateProjectLabel();
            window.Close();
            StatusText.Text = "项目信息已保存：" + _project.Name;
            RefreshPreview();
        };
        panel.Children.Add(ok);
        window.Content = panel;
        window.ShowDialog();
    }

    private void OnOpenProject(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "WtHud 项目 (hud-project.json)|hud-project.json;*.json|所有文件|*.*",
            Title = "打开 HUD 项目（选择项目数据目录里的 hud-project.json）",
        };
        var dataDir = WtHud.AppPaths.DataDirectory;
        if (File.Exists(ProjectPath)) dialog.InitialDirectory = dataDir;
        if (dialog.ShowDialog(this) != true) return;
        var projectDir = Path.GetDirectoryName(dialog.FileName) ?? dataDir;
        var projectPath = Path.Combine(projectDir, "hud-project.json");
        HudProjectFile? project = null;
        if (File.Exists(projectPath))
        {
            try
            {
                project = JsonSerializer.Deserialize<HudProjectFile>(File.ReadAllText(projectPath), ProjectJsonOptions);
            }
            catch (Exception ex)
            {
                SetProblems(new[] { "项目读取失败：" + ex.Message });
                MessageBox.Show(this, "项目读取失败：\n" + ex.Message, "打开项目", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
        }
        if (project is null)
        {
            MessageBox.Show(this,
                "所选文件所在目录没有 hud-project.json，无法作为项目打开。\n\n" +
                "· 官方布局 / 自定义布局：用「文件 → 导入布局…」或「新建 HUD 项目…」；\n" +
                "· 已有 HUD 数据目录：先在本目录用编辑器保存一次（生成 hud-project.json），再打开。",
                "打开项目", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        // Portable project: prefer the directory containing hud-project.json when the recorded
        // absolute path is missing or points somewhere that no longer has layout files.
        var recorded = project.DataDirectory;
        var dirHasLayout = File.Exists(Path.Combine(projectDir, "hud-layout.hudlayout"))
                           || File.Exists(Path.Combine(projectDir, "hud-layout.json"));
        if (string.IsNullOrWhiteSpace(recorded) || !Directory.Exists(recorded) || dirHasLayout)
            recorded = projectDir;
        project.DataDirectory = recorded;
        if (!Directory.Exists(project.DataDirectory))
        {
            MessageBox.Show(this, "项目数据目录不存在：" + project.DataDirectory, "打开项目",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        if (!string.Equals(Path.GetFullPath(project.DataDirectory), Path.GetFullPath(dataDir),
                StringComparison.OrdinalIgnoreCase))
        {
            if (!TrySaveBeforeLeave()) return;
            try
            {
                LaunchEditorWindow(project.DataDirectory);
                _dirty = false;
                Close();
                return;
            }
            catch (Exception ex)
            {
                SetProblems(new[] { "切换项目失败：" + ex.Message });
                MessageBox.Show(this, "切换项目失败：\n" + ex.Message, "打开项目", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
        }
        _project = project;
        _project.Files ??= new Dictionary<string, string>(StringComparer.Ordinal);
        _projectRestored = false;
        // Re-selecting the project that is already open used to only restore tab/selection state:
        // external edits to the project files stayed invisible in the in-memory _set. Reload the
        // layout/modules/theme from disk so "打开 HUD 项目" always shows the files on disk.
        if (_dirty)
        {
            var answer = MessageBox.Show(this,
                "重新载入该项目会丢弃当前未保存的修改，继续？", "重新载入 HUD 项目",
                MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;
        }
        try
        {
            ReloadEditorSetFromDisk(project.DataDirectory);
            RefreshAfterImport();
            _projectRestored = true;
            UpdateProjectLabel();
            StatusText.Text = "已重新载入项目：" + _project.Name;
        }
        catch (Exception ex)
        {
            SetProblems(new[] { "重新载入项目失败：" + ex.Message });
            MessageBox.Show(this, "重新载入项目失败：\n" + ex.Message, "打开项目", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        return;
    }

    /// <summary>Full editor validation: project files + layout + variables + MFD pages + units + features.</summary>
    private List<string> CollectProjectProblems()
    {
        var errors = new List<string>();
        if (_project is null)
            errors.Add("项目：hud-project.json 未加载");
        else
        {
            if (string.IsNullOrWhiteSpace(_project.Name)) errors.Add("项目：name 为空");
            foreach (var (key, file, required) in ProjectFiles)
            {
                var present = File.Exists(Path.Combine(WtHud.AppPaths.DataDirectory, file));
                if (required && !present) errors.Add($"项目：缺少必需文件 {file}（{key}）");
            }
        }

        try
        {
            foreach (var error in HudLayoutValidator.Validate(_set.Layout))
                errors.Add("布局：" + error);
        }
        catch (Exception ex)
        {
            errors.Add("布局校验异常：" + ex.Message);
        }

        var dataDir = WtHud.AppPaths.DataDirectory;
        var variables = new List<string>();
        try
        {
            var store = HudVariableStore.Load(dataDir);
            foreach (var error in store.Validate()) errors.Add("变量：" + error);
            variables.AddRange(store.Variables.Keys);
        }
        catch (Exception ex)
        {
            errors.Add("变量校验异常：" + ex.Message);
        }

        try
        {
            var pagesPath = Path.Combine(dataDir, "mfd-pages.json");
            if (File.Exists(pagesPath))
            {
                var doc = HudPageDocument.Load(pagesPath);
                var catalog = HudBindingCatalog.Load(Path.Combine(dataDir, "mfd-catalog.json"));
                if (doc is null) errors.Add("MFD 页面：无法解析 mfd-pages.json");
                else
                    foreach (var error in doc.Validate(catalog?.KnownKeys, variables))
                        errors.Add("MFD 页面：" + error);
                if (catalog is not null)
                    foreach (var error in catalog.Validate())
                        errors.Add("MFD 目录：" + error);
            }
        }
        catch (Exception ex)
        {
            errors.Add("MFD 页面校验异常：" + ex.Message);
        }

        try
        {
            var unitsPath = Path.Combine(dataDir, "hud-units.json");
            if (File.Exists(unitsPath))
            {
                var units = HudUnitDocument.Load(unitsPath);
                if (units is null) errors.Add("HUD 单元：无法解析 hud-units.json");
                else
                    foreach (var error in units.Validate(variables))
                        errors.Add("HUD 单元：" + error);
            }
            var features = HudFeatureFile.Load(dataDir);
            foreach (var feature in features.CustomFeatures)
            {
                if (string.IsNullOrWhiteSpace(feature.File)) continue;
                var path = Path.IsPathRooted(feature.File) ? feature.File : Path.Combine(dataDir, feature.File);
                if (!File.Exists(path))
                {
                    errors.Add("功能包：" + feature.Id + " 文件不存在：" + feature.File);
                    continue;
                }
                var doc = HudUnitDocument.Load(path);
                if (doc is null) errors.Add("功能包：" + feature.Id + " 无法解析");
                else
                    foreach (var error in doc.Validate(variables))
                        errors.Add("功能包 " + feature.Id + "：" + error);
            }
        }
        catch (Exception ex)
        {
            errors.Add("单元/功能包校验异常：" + ex.Message);
        }

        return errors;
    }
}
