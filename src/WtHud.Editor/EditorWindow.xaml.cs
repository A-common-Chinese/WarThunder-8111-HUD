// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;

namespace WtHud.UI.EditorWpf;

public sealed partial class EditorWindow : System.Windows.Window
{
    private readonly HudCustomizationSet _set;
    private bool _dirty;

    /// <summary>Bottom-right corner version label, e.g. "v1.0.2" (tooltip carries the full build id).</summary>
    private void SetEditorVersionLabel()
    {
        var asm = typeof(EditorWindow).Assembly;
        var info = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        var full = string.IsNullOrWhiteSpace(info)
            ? asm.GetName().Version?.ToString(3) ?? "0.0.0"
            : info.Trim();
        var shortVer = full.Split('+')[0];
        VersionText.Text = "v" + shortVer;
        VersionText.ToolTip = "WtHud 编辑器 " + full;
    }

    public EditorWindow(HudCustomizationSet set)
    {
        _set = set;
        InitializeComponent();
        SetEditorVersionLabel();
        try { UpdateCheckMenuItem.IsChecked = HudConfig.Load().UpdateCheckOnStartup; } catch { }
        BuildTree();
        InitInlineTabs();
        InitModuleDragDrop();
        InitWorkbench();
        ProfileText.Text = "当前配置档 " + (_set.ActiveProfileId ?? "default");
        if (Environment.GetEnvironmentVariable("WTHUD_EDITOR_TOOL") == "runtime")
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                try { OnRuntimeSettings(this, new RoutedEventArgs()); }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "运行时设置打开失败：" + ex.Message, "运行时设置",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }
    }

    private void OnAimPreviewMenu(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem item) return;
        WtHud.Customization.HudAimPreviewSignal.SetPreview(item.IsChecked);
        SetPreviewScenario(item.IsChecked ? "aim" : "est");
    }

    private void OnExit(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosed(EventArgs e)
    {
        SaveProjectState(force: true);
        WtHud.Customization.HudAimPreviewSignal.SetPreview(false);
        base.OnClosed(e);
    }

    private static int EffectiveOrder(HudModuleDef module) =>
        module.Order != 0 ? module.Order
            : HudAnimationModuleRegistry.DefaultDrawOrder.GetValueOrDefault(module.Id, 1000);

    private void MoveModule(HudModuleDef module, int direction)
    {
        var ordered = _set.Layout.Modules.Values
            .Where(m => m.Kind == HudModuleKind.Custom || HudAnimationModuleRegistry.DefaultDrawOrder.ContainsKey(m.Id))
            .OrderBy(EffectiveOrder)
            .ThenBy(m => m.Id, StringComparer.Ordinal)
            .ToList();
        var index = ordered.IndexOf(module);
        var target = index + direction;
        if (index < 0 || target < 0 || target >= ordered.Count) return;
        var other = ordered[target];
        var mine = EffectiveOrder(module);
        var theirs = EffectiveOrder(other);
        module.Order = theirs == mine ? mine + direction * 10 : theirs;
        other.Order = mine == theirs ? theirs - direction * 10 : mine;
        BuildTree();
        MarkDirty();
    }

    private void OnResetLayout(object sender, RoutedEventArgs e)
    {
        if (_set.ProjectMode)
        {
            var styleDir = OfficialStyleApplier.FindStyleDirectory("布局2", WtHud.AppPaths.DataDirectory);
            if (styleDir is null)
            {
                MessageBox.Show(this, "找不到官方 布局2 目录，无法恢复默认布局。\n请用「导入布局」重新导入布局2。",
                    "恢复默认布局", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var answer = MessageBox.Show(
                "将把当前 1.0 工程的布局与模块恢复为官方「布局2」默认（30 个布局项）。\n\n" +
                "会保留：\n  - 当前颜色与主题\n  - 当前项目/布局名称\n  - 自定义区块及自定义模块\n\n" +
                "不会回退到旧版 15 模块默认布局。继续？",
                "恢复默认布局", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (answer != MessageBoxResult.Yes) return;
            var project = HudProjectStore.Load(styleDir, persistConverted: false);
            var styleSet = HudProjectBridge.ToLegacySet(project, WtHud.AppPaths.DataDirectory);
            var defaults = styleSet.Layout;
            var customGroups = _set.Layout.Groups
                .Where(p => !IsBuiltInGroup(p.Key))
                .ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
            var customModules = _set.Layout.Modules
                .Where(p => !IsBuiltInGroup(p.Value.Group.Split('.')[0]))
                .ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
            foreach (var key in customGroups.Keys) defaults.Groups[key] = customGroups[key];
            foreach (var (key, value) in customModules) defaults.Modules[key] = value;
            defaults.Profiles = _set.Layout.Profiles;
            _set.Layout = defaults;
            _set.UiScale = styleSet.UiScale;
            if (string.IsNullOrWhiteSpace(_set.LayoutName))
                _set.LayoutName = string.IsNullOrWhiteSpace(project.Layout.Name) ? "布局2" : project.Layout.Name;
            if (string.IsNullOrWhiteSpace(_set.LayoutDescription))
                _set.LayoutDescription = project.Layout.Description;
            _set.EffectiveLayout = _set.BuildEffectiveLayout(null);
            BuildTree();
            InspectorBody.Children.Clear();
            MarkDirty();
            StatusText.Text = "已恢复官方布局2默认布局（保留颜色与自定义区块/模块）";
            return;
        }

        var oldAnswer = System.Windows.MessageBox.Show(
            "将重建上方 / 中央 / 下方内置区块内的全部内容，包括其中的自定义模块。\n\n" +
            "不会改变：\n  - 自定义区块及其模块\n  - 全部颜色与字体\n  - 全部文本\n\n继续？",
            "恢复默认布局", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (oldAnswer != MessageBoxResult.Yes) return;

        var oldDefaults = HudDefaults.CreateLayout();
        var oldCustomGroups = _set.Layout.Groups
            .Where(p => !IsBuiltInGroup(p.Key))
            .ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        var oldCustomModules = _set.Layout.Modules
            .Where(p => !IsBuiltInGroup(p.Value.Group.Split('.')[0]))
            .ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        foreach (var key in oldCustomGroups.Keys) oldDefaults.Groups[key] = oldCustomGroups[key];
        foreach (var (key, value) in oldCustomModules) oldDefaults.Modules[key] = value;
        oldDefaults.Profiles = _set.Layout.Profiles;
        _set.Layout = oldDefaults;
        _set.EffectiveLayout = _set.BuildEffectiveLayout(null);
        BuildTree();
        InspectorBody.Children.Clear();
        MarkDirty();
        StatusText.Text = "已恢复经典内置默认布局，自定义区块与模块已保留";
    }

    private static bool IsBuiltInGroup(string id) =>
        id is "top" or "middle" or "bottom";

    private void OnSaveLayout(object sender, RoutedEventArgs e)
    {
        var error = _set.SaveLayout();
        ReportSave(error, "布局已保存");
    }

    private void OnSaveColor(object sender, RoutedEventArgs e)
    {
        var error = _set.SaveColor();
        ReportSave(error, "颜色已保存");
    }

    private void ReportSave(string? error, string ok)
    {
        if (error is not null)
        {
            SetProblems(new[] { "保存失败：" + error });
            System.Windows.MessageBox.Show(error, "保存失败", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        _dirty = false;
        _lastSnapshot = CaptureSnapshot();
        _previewNeedsRefresh = false;
        DirtyText.Text = "● 已保存";
        DirtyText.Foreground = (Brush)FindResource("SuccessBrush");
        StatusText.Text = ok;
        SaveProjectState(force: true);
        WtHud.Customization.HudReloadSignal.Notify();
        SetProblems(Array.Empty<string>());
        RefreshPreview();
    }

    private void OnExportConfig(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        void Add(string header, Action action)
        {
            var item = new MenuItem { Header = header };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }
        Add("完整配置…（布局 + 模块 + 颜色）", ExportFullProject);
        Add("单文件包…（.wthudpkg）", ExportPackage);
        Add("自定义范围…", ShowExportRange);
        Add("仅布局（.hudlayout）", () => ExportStandalone("layout"));
        Add("仅模块（.hudmodules）", () => ExportStandalone("modules"));
        Add("仅颜色（.hudcolor）", () => ExportStandalone("color"));
        menu.PlacementTarget = (Button)sender;
        menu.IsOpen = true;
    }

    private static string StripKnownExtension(string name)
    {
        foreach (var ext in new[] { ".hudlayout", ".hudmodules", ".hudcolor", ".wthudpkg", ".json" })
            if (name.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
                return name[..^ext.Length];
        return name;
    }

    private string PromptExportBase(string title, string initial)
    {
        var value = PromptText(title, "文件名（不需要写后缀；例如：布局1）", initial);
        return string.IsNullOrWhiteSpace(value) ? "" : StripKnownExtension(value.Trim());
    }

    private bool ConfirmOverwrite(IEnumerable<string> paths)
    {
        foreach (var path in paths)
        {
            if (!File.Exists(path)) continue;
            var answer = System.Windows.MessageBox.Show(
                "文件已存在，是否覆盖？\n" + path, "导出配置",
                MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return false;
        }
        return true;
    }

    private void ExportFullProject()
    {
        var baseName = PromptExportBase("导出完整工程", _project?.Name ?? "hud-project");
        if (string.IsNullOrWhiteSpace(baseName)) return;
        var dir = PromptFolder("选择完整工程输出目录（三件套 + 扩展文件）");
        if (dir is null) return;
        var paths = new[]
        {
            Path.Combine(dir, baseName + ".hudlayout"),
            Path.Combine(dir, baseName + ".hudmodules"),
            Path.Combine(dir, baseName + ".hudcolor"),
        };
        if (!ConfirmOverwrite(paths)) return;
        try
        {
            Directory.CreateDirectory(dir);
            var project = HudProjectBridge.ProjectFromSet(_set);
            project.Layout.Name = string.IsNullOrWhiteSpace(_set.LayoutName) ? (_project?.Name ?? baseName) : _set.LayoutName;
            project.Layout.Description = string.IsNullOrWhiteSpace(_set.LayoutDescription) ? (_project?.Description ?? "") : _set.LayoutDescription;
            HudProjectStore.SaveLayoutFile(paths[0], project.Layout);
            HudProjectStore.SaveModulesFile(paths[1], project.Modules);
            HudProjectStore.SaveColorFile(paths[2], project.Color);
            var extras = HudProjectStore.CollectExtraFiles(WtHud.AppPaths.DataDirectory);
            foreach (var (relative, content) in extras)
            {
                var target = Path.Combine(dir, relative);
                var targetDir = Path.GetDirectoryName(target);
                if (!string.IsNullOrEmpty(targetDir)) Directory.CreateDirectory(targetDir);
                File.WriteAllText(target, content);
            }
            StatusText.Text = "已导出完整工程：" + baseName + ".{hudlayout,hudmodules,hudcolor} + " + extras.Count + " 个扩展文件（" + dir + "）";
            System.Windows.MessageBox.Show(
                "已导出完整工程到：\n" + dir + "\n\n三件套：" + baseName + ".hudlayout / .hudmodules / .hudcolor" +
                "\n扩展文件：" + (extras.Count == 0 ? "无" : string.Join("、", extras.Keys)) +
                "\n\n本机设置 hud-config.json（按键/玩家名/击落播报）按设计不随工程导出。",
                "导出完整工程", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show("导出完整工程失败：" + ex.Message, "导出配置",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ExportPackage()
    {
        var baseName = PromptExportBase("导出单文件工程包", _project?.Name ?? "hud-project");
        if (string.IsNullOrWhiteSpace(baseName)) return;
        var dir = PromptFolder("选择单文件工程包输出目录");
        if (dir is null) return;
        var path = Path.Combine(dir, baseName + HudProjectFiles.PackageExtension);
        if (!ConfirmOverwrite(new[] { path })) return;
        try
        {
            Directory.CreateDirectory(dir);
            var project = HudProjectBridge.ProjectFromSet(_set);
            project.Name = string.IsNullOrWhiteSpace(_set.LayoutName) ? (_project?.Name ?? baseName) : _set.LayoutName;
            project.Description = string.IsNullOrWhiteSpace(_set.LayoutDescription) ? (_project?.Description ?? "") : _set.LayoutDescription;
            project.Layout.Name = project.Name;
            project.Layout.Description = project.Description;
            project.ExtraFiles = HudProjectStore.CollectExtraFiles(WtHud.AppPaths.DataDirectory);
            HudProjectStore.SavePackage(project, path);
            StatusText.Text = "已导出单文件工程包：" + Path.GetFileName(path) + "（含 " + project.ExtraFiles.Count + " 个扩展文件）";
            System.Windows.MessageBox.Show(
                "已导出单文件工程包：\n" + path + "\n\n包含：布局 + 模块（含文本）+ 颜色 + 扩展文件（" +
                (project.ExtraFiles.Count == 0 ? "无" : string.Join("、", project.ExtraFiles.Keys)) +
                "）。\n\n本机设置 hud-config.json（按键/玩家名/击落播报）按设计不随包导出，接收方需自行配置。",
                "导出单文件工程包", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show("导出单文件工程包失败：" + ex.Message, "导出配置",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private string? PromptFolder(string title)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = title };
        return dialog.ShowDialog() == true ? dialog.FolderName : null;
    }

    private void ExportParts(bool layout, bool modules, bool color)
    {
        var baseName = PromptExportBase("导出配置", _project?.Name ?? "hud-project");
        if (string.IsNullOrWhiteSpace(baseName)) return;
        var dir = PromptFolder("选择导出目录");
        if (dir is null) return;
        try
        {
            var project = HudProjectBridge.ProjectFromSet(_set);
            var written = new List<string>();
            if (layout)
            {
                var path = Path.Combine(dir, baseName + ".hudlayout");
                if (!ConfirmOverwrite(new[] { path })) return;
                HudProjectStore.SaveLayoutFile(path, project.Layout);
                written.Add(Path.GetFileName(path));
            }
            if (modules)
            {
                var path = Path.Combine(dir, baseName + ".hudmodules");
                if (!ConfirmOverwrite(new[] { path })) return;
                HudProjectStore.SaveModulesFile(path, project.Modules);
                written.Add(Path.GetFileName(path));
            }
            if (color)
            {
                var path = Path.Combine(dir, baseName + ".hudcolor");
                if (!ConfirmOverwrite(new[] { path })) return;
                HudProjectStore.SaveColorFile(path, project.Color);
                written.Add(Path.GetFileName(path));
            }
            StatusText.Text = "已导出：" + string.Join("、", written);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show("导出配置失败：" + ex.Message, "导出配置",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ExportStandalone(string kind)
    {
        var (ext, title, filter) = kind switch
        {
            "layout" => (".hudlayout", "布局", "WtHud 布局|*.hudlayout|所有文件|*.*"),
            "modules" => (".hudmodules", "模块", "WtHud 模块|*.hudmodules|所有文件|*.*"),
            _ => (".hudcolor", "颜色", "WtHud 颜色|*.hudcolor|所有文件|*.*"),
        };
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = filter,
            FileName = (kind == "layout" ? "布局1" : kind == "modules" ? "模块1" : "颜色1") + ext,
            Title = "导出" + title,
        };
        if (dialog.ShowDialog() != true) return;
        var path = dialog.FileName;
        if (!path.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) path += ext;
        try
        {
            var project = HudProjectBridge.ProjectFromSet(_set);
            if (kind == "layout") HudProjectStore.SaveLayoutFile(path, project.Layout);
            else if (kind == "modules") HudProjectStore.SaveModulesFile(path, project.Modules);
            else HudProjectStore.SaveColorFile(path, project.Color);
            StatusText.Text = "已导出：" + Path.GetFileName(path);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show("导出失败：" + ex.Message, "导出配置",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ShowExportRange()
    {
        var dialog = new Window
        {
            Title = "自定义导出",
            Owner = this,
            Width = 320,
            Height = 210,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = (Brush)FindResource("PanelBrush"),
        };
        var panel = new StackPanel { Margin = new Thickness(20) };
        var layout = new CheckBox { Content = "布局（.hudlayout）", IsChecked = true, Margin = new Thickness(0, 0, 0, 6) };
        var modules = new CheckBox { Content = "模块（.hudmodules，含文本）", IsChecked = true, Margin = new Thickness(0, 0, 0, 6) };
        var color = new CheckBox { Content = "颜色（.hudcolor）", IsChecked = true, Margin = new Thickness(0, 0, 0, 10) };
        var ok = new Button { Content = "导出", Width = 90, HorizontalAlignment = HorizontalAlignment.Right };
        ok.Click += (_, _) => dialog.DialogResult = true;
        panel.Children.Add(new TextBlock { Text = "选择要包含的内容（至少一项）", Margin = new Thickness(0, 0, 0, 10) });
        panel.Children.Add(layout);
        panel.Children.Add(modules);
        panel.Children.Add(color);
        panel.Children.Add(ok);
        dialog.Content = panel;
        if (dialog.ShowDialog() != true) return;
        var l = layout.IsChecked == true;
        var m = modules.IsChecked == true;
        var c = color.IsChecked == true;
        if (!l && !m && !c)
        {
            System.Windows.MessageBox.Show("至少选择一项。", "导出配置", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        ExportParts(l, m, c);
    }

    private bool[]? ShowImportSelection(bool hasLayout, bool hasColor, bool hasText)
    {
        var dialog = new Window
        {
            Title = "导入确认",
            Owner = this,
            Width = 380,
            Height = 300,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = (Brush)FindResource("PanelBrush"),
        };
        var panel = new StackPanel { Margin = new Thickness(20) };
        panel.Children.Add(new TextBlock
        {
            Text = "将覆盖当前对应设置，请选择要导入的内容：",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 12),
        });
        CheckBox Box(string label, bool present, bool isChecked)
        {
            var box = new CheckBox
            {
                Content = present ? label : label + "（文件不包含）",
                IsChecked = present && isChecked,
                IsEnabled = present,
                Margin = new Thickness(0, 0, 0, 8),
            };
            panel.Children.Add(box);
            return box;
        }
        var layout = Box("布局", hasLayout, hasLayout);
        var color = Box("颜色", hasColor, hasColor);
        var text = Box("文本", hasText, hasText);
        var ok = new Button { Content = "导入", Width = 90, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        ok.Click += (_, _) => dialog.DialogResult = true;
        panel.Children.Add(new TextBlock
        {
            Text = "缺失的域不会被导入，也不会被重置。",
            Foreground = (Brush)FindResource("TextMutedBrush"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 12),
        });
        panel.Children.Add(ok);
        dialog.Content = panel;
        if (dialog.ShowDialog() != true) return null;
        var result = new[] { layout.IsChecked == true, color.IsChecked == true, text.IsChecked == true };
        if (!result.Any(x => x))
        {
            System.Windows.MessageBox.Show("至少选择一项。", "导入配置",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return null;
        }
        return result;
    }

    private void OnExportBundleFull(object sender, RoutedEventArgs e) => ExportFullProject();
    private void OnExportPackage(object sender, RoutedEventArgs e) => ExportPackage();
    private void OnExportBundleCustom(object sender, RoutedEventArgs e) => ShowExportRange();
    private void OnExportLayout(object sender, RoutedEventArgs e) => ExportStandalone("layout");
    private void OnExportModules(object sender, RoutedEventArgs e) => ExportStandalone("modules");
    private void OnExportColor(object sender, RoutedEventArgs e) => ExportStandalone("color");

    private void OnImportConfig(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "WtHud 1.0 工程|*.hudlayout;*.hudmodules;*.hudcolor;*.wthudpkg|WtHud 旧配置/JSON|*.json|所有文件|*.*",
        };
        if (dialog.ShowDialog() != true) return;
        var kind = HudProjectStore.DetectFileKind(dialog.FileName);
        if (kind is "layout" or "modules" or "color" or "package")
        {
            ImportProjectFile(dialog.FileName, kind);
            return;
        }
        ImportLegacyJson(dialog.FileName);
    }

    private bool[]? ShowImportParts(bool hasLayout, bool hasModules, bool hasColor)
    {
        var dialog = new Window
        {
            Title = "导入确认", Owner = this, Width = 380, Height = 300,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = (Brush)FindResource("PanelBrush"),
        };
        var panel = new StackPanel { Margin = new Thickness(20) };
        panel.Children.Add(new TextBlock
        {
            Text = "将覆盖当前对应设置，请选择要导入的内容：",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12),
        });
        CheckBox Box(string label, bool present, bool isChecked)
        {
            var box = new CheckBox
            {
                Content = present ? label : label + "（文件不包含）",
                IsChecked = present && isChecked, IsEnabled = present, Margin = new Thickness(0, 0, 0, 8),
            };
            panel.Children.Add(box);
            return box;
        }
        var layout = Box("布局", hasLayout, hasLayout);
        var modules = Box("模块（含文本覆盖）", hasModules, hasModules);
        var color = Box("颜色", hasColor, hasColor);
        var ok = new Button { Content = "导入", Width = 90, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        ok.Click += (_, _) => dialog.DialogResult = true;
        panel.Children.Add(new TextBlock
        {
            Text = "缺失的模块只会提示并忽略，不会报错。",
            Foreground = (Brush)FindResource("TextMutedBrush"),
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12),
        });
        panel.Children.Add(ok);
        dialog.Content = panel;
        if (dialog.ShowDialog() != true) return null;
        var result = new[] { layout.IsChecked == true, modules.IsChecked == true, color.IsChecked == true };
        if (!result.Any(x => x))
        {
            System.Windows.MessageBox.Show("至少选择一项。", "导入配置", MessageBoxButton.OK, MessageBoxImage.Warning);
            return null;
        }
        return result;
    }

    private void ApplyImportedColor(HudColorFile color)
    {
        var missingFonts = HudFontAvailability.MissingFamilies(color);
        if (missingFonts.Count > 0)
        {
            var answer = System.Windows.MessageBox.Show(
                "配置使用的字体未安装：\n" + string.Join("、", missingFonts) +
                "\n\n是否回退到默认字体 " + HudFontAvailability.DefaultFallback + "？",
                "字体缺失", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (answer != MessageBoxResult.Yes) return;
            HudFontAvailability.ApplyFallback(color);
        }
        HudColorOverrides.Clear(_set.Layout);
        _set.Color = color;
        _set.Theme = new HudThemeFile { SchemaVersion = color.SchemaVersion, Themes = color.Themes };
        HudColorOverrides.Apply(_set.Layout, color);
    }

    private static HudModuleDef CloneModule(HudModuleDef module)
    {
        var json = System.Text.Json.JsonSerializer.Serialize(module, HudCustomizationLoader.JsonOptions);
        return System.Text.Json.JsonSerializer.Deserialize<HudModuleDef>(json, HudCustomizationLoader.JsonOptions)
               ?? new HudModuleDef { Id = module.Id, Kind = module.Kind };
    }

    private void ImportProjectFile(string path, string kind)
    {
        var warnings = new List<string>();
        HudProject project;
        try
        {
            if (kind == "package")
            {
                project = HudProjectStore.LoadPackage(path);
            }
            else
            {
                var layout = kind == "layout" ? HudProjectStore.LoadLayoutFile(path, warnings) : null;
                var modules = kind == "modules" ? HudProjectStore.LoadModulesFile(path, warnings) : null;
                var color = kind == "color" ? HudProjectStore.LoadColorFile(path, warnings) : null;
                project = new HudProject
                {
                    Layout = layout ?? new HudProjectLayoutFile(),
                    Modules = modules ?? new HudModulesFile(),
                    Color = color ?? new HudColorProject(),
                    Warnings = warnings,
                };
            }
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show("读取工程文件失败：" + ex.Message, "读取配置",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        warnings.AddRange(project.Warnings);
        bool doLayout, doModules, doColor;
        if (kind == "package")
        {
            var selected = ShowImportParts(true, true, true);
            if (selected is null) return;
            doLayout = selected[0];
            doModules = selected[1];
            doColor = selected[2];
        }
        else
        {
            doLayout = kind == "layout";
            doModules = kind == "modules";
            doColor = kind == "color";
        }
        var legacy = HudProjectBridge.ToLegacySet(project, _set.BaseDirectory, warnings);
        if (doModules)
        {
            var merged = new Dictionary<string, HudModuleDef>(_set.Layout.Modules, StringComparer.Ordinal);
            foreach (var (id, def) in legacy.Layout.Modules)
                if (project.Modules.Modules.ContainsKey(id)) merged[id] = def;
            _set.Layout.Modules = merged;
            _set.Text = legacy.Text;
        }
        if (doLayout)
        {
            var next = new Dictionary<string, HudModuleDef>(StringComparer.Ordinal);
            var missing = new List<string>();
            foreach (var placement in project.Layout.Placements)
            {
                var id = string.IsNullOrWhiteSpace(placement.Id) ? placement.Module : placement.Id;
                HudModuleDef? def = null;
                if (project.Modules.Modules.ContainsKey(placement.Module)
                    && legacy.Layout.Modules.TryGetValue(id, out var imported))
                    def = imported;
                else if (_set.Layout.Modules.TryGetValue(id, out var existing))
                    def = CloneModule(existing);
                else if (_set.Layout.Modules.TryGetValue(placement.Module, out var existing2))
                    def = CloneModule(existing2);
                if (def is null)
                {
                    missing.Add(placement.Module);
                    continue;
                }
                def.Id = id;
                def.Group = placement.Group;
                def.Space = placement.Space;
                if (def.Kind != HudModuleKind.Custom) def.Anchor = null;
                else def.Anchor = placement.Anchor;
                def.Offset = new HudOffset(placement.Offset.X, placement.Offset.Y);
                def.Scale = placement.Scale;
                def.Order = placement.Order;
                def.Enabled = placement.Enabled;
                if (def.Kind == HudModuleKind.Custom)
                {
                    def.Parameters["widthDeg"] = placement.WidthDeg;
                    def.Parameters["heightDeg"] = placement.HeightDeg;
                }
                next[id] = def;
            }
            foreach (var moduleId in missing.Distinct(StringComparer.Ordinal))
                warnings.Add($"布局引用了不存在的模块: {moduleId}；已忽略该布局项（不报错）");
            _set.Layout.Groups = project.Layout.Groups;
            _set.Layout.Profiles = project.Layout.Profiles;
            _set.Layout.Modules = next;
            HudColorOverrides.Apply(_set.Layout, _set.Color);
            _set.EffectiveLayout = _set.BuildEffectiveLayout(null);
            BuildTree();
            InspectorBody.Children.Clear();
        }
        if (doColor)
        {
            ApplyImportedColor(new HudColorFile
            {
                SchemaVersion = legacy.Color.SchemaVersion,
                Themes = legacy.Color.Themes,
                Overrides = legacy.Color.Overrides,
            });
            _set.EffectiveLayout = _set.BuildEffectiveLayout(null);
        }
        MarkDirty();
        if (warnings.Count > 0) SetProblems(warnings);
        else SetProblems(Array.Empty<string>());
        StatusText.Text = "已读取：" + Path.GetFileName(path) + (warnings.Count > 0 ? $"（{warnings.Count} 条提示）" : "");
    }

    private void ImportLegacyJson(string fileName)
    {
        System.Text.Json.JsonDocument doc;
        try { doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(fileName)); }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show("配置文件解析失败：" + ex.Message, "读取配置",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        using (doc)
        {
            var root = doc.RootElement;
            var isBundle = root.TryGetProperty("kind", out var kind) && kind.GetString() == "wthud-config";
            HudConfigBundle? bundle = null;
            if (isBundle)
            {
                bundle = System.Text.Json.JsonSerializer.Deserialize<HudConfigBundle>(
                    root.GetRawText(), HudCustomizationLoader.JsonOptions);
            }
            var hasLayout = isBundle ? bundle?.Layout is not null : root.TryGetProperty("groups", out _);
            var hasColor = isBundle ? bundle?.Color is not null : root.TryGetProperty("themes", out _);
            var hasText = isBundle ? bundle?.Text is not null : root.TryGetProperty("texts", out _);
            if (!hasLayout && !hasColor && !hasText)
            {
                System.Windows.MessageBox.Show("无法识别布局、颜色或文本配置。", "读取配置",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var selected = ShowImportSelection(hasLayout, hasColor, hasText);
            if (selected is null) return;
            var importLayout = selected[0];
            var importColor = selected[1];
            var importText = selected[2];

            if (hasColor && importColor)
            {
                var color = isBundle ? bundle!.Color! : System.Text.Json.JsonSerializer.Deserialize<HudColorFile>(
                    root.GetRawText(), HudCustomizationLoader.JsonOptions);
                if (color is null) return;
                ApplyImportedColor(color);
            }
            if (hasLayout && importLayout)
            {
                var layout = isBundle ? bundle!.Layout! : System.Text.Json.JsonSerializer.Deserialize<HudLayoutFile>(
                    root.GetRawText(), HudCustomizationLoader.JsonOptions);
                if (layout is null) return;
                HudCustomizationLoader.NormalizeLayout(layout, null);
                _set.Layout = layout;
                HudColorOverrides.Apply(_set.Layout, _set.Color);
                _set.EffectiveLayout = _set.BuildEffectiveLayout(null);
                BuildTree();
                InspectorBody.Children.Clear();
            }
            if (hasText && importText)
            {
                var text = isBundle ? bundle!.Text! : System.Text.Json.JsonSerializer.Deserialize<HudTextFile>(
                    root.GetRawText(), HudCustomizationLoader.JsonOptions);
                if (text is not null) _set.Text = text;
            }
            MarkDirty();
            StatusText.Text = "已读取配置：" + Path.GetFileName(fileName);
        }
    }

    private void OnToggleUpdateCheck(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem item) return;
        var cfg = HudConfig.Load();
        cfg.UpdateCheckOnStartup = item.IsChecked;
        var result = cfg.Save();
        StatusText.Text = result.Ok ? "已保存更新检查设置" : "保存设置失败";
    }

    private void OnAddGroup(object sender, RoutedEventArgs e)
    {
        var dialog = new Window
        {
            Title = "添加自定义区块",
            Owner = this,
            Width = 360,
            Height = 180,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = (Brush)FindResource("PanelBrush"),
        };
        var panel = new StackPanel { Margin = new Thickness(20) };
        var idBox = new TextBox { Text = "customBlock", Height = 30, Margin = new Thickness(0, 0, 0, 12) };
        var ok = new Button { Content = "添加", Width = 90, HorizontalAlignment = HorizontalAlignment.Right };
        ok.Click += (_, _) => dialog.DialogResult = true;
        panel.Children.Add(new TextBlock { Text = "区块 ID（英文，唯一）" });
        panel.Children.Add(idBox);
        panel.Children.Add(ok);
        dialog.Content = panel;
        if (dialog.ShowDialog() != true) return;
        var id = idBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(id) || _set.Layout.Groups.ContainsKey(id))
        {
            System.Windows.MessageBox.Show("区块 ID 为空或已存在。", "添加区块",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var group = new HudGroupDef { Anchor = HudAnchor.Center };
        group.Regions["left"] = new HudRegionDef();
        group.Regions["center"] = new HudRegionDef();
        group.Regions["right"] = new HudRegionDef();
        _set.Layout.Groups[id] = group;
        BuildTree();
        MarkDirty();
    }

    private string? PromptText(string title, string label, string initial)
    {
        var dialog = new Window
        {
            Title = title,
            Owner = this,
            Width = 360,
            Height = 180,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = (Brush)FindResource("PanelBrush"),
        };
        var panel = new StackPanel { Margin = new Thickness(20) };
        var box = new TextBox { Text = initial, Height = 30, Margin = new Thickness(0, 0, 0, 12) };
        var ok = new Button { Content = "确定", Width = 90, HorizontalAlignment = HorizontalAlignment.Right };
        ok.Click += (_, _) => dialog.DialogResult = true;
        panel.Children.Add(new TextBlock { Text = label });
        panel.Children.Add(box);
        panel.Children.Add(ok);
        dialog.Content = panel;
        return dialog.ShowDialog() == true ? box.Text.Trim() : null;
    }

    private void RenameGroup(string groupId)
    {
        if (IsBuiltInGroup(groupId) || !_set.Layout.Groups.TryGetValue(groupId, out var group)) return;
        var id = PromptText("重命名区块", "新的区块 ID（英文）", groupId);
        if (string.IsNullOrWhiteSpace(id) || id == groupId) return;
        if (_set.Layout.Groups.ContainsKey(id)) { StatusText.Text = "区块 ID 已存在"; return; }
        _set.Layout.Groups.Remove(groupId);
        _set.Layout.Groups[id] = group;
        foreach (var module in _set.Layout.Modules.Values)
            if (module.Group.StartsWith(groupId + ".", StringComparison.Ordinal))
                module.Group = id + module.Group[groupId.Length..];
        _set.EffectiveLayout = _set.BuildEffectiveLayout(null);
        BuildTree();
        MarkDirty();
        StatusText.Text = "已重命名区块：" + id;
    }

    private void DeleteGroup(string groupId)
    {
        if (IsBuiltInGroup(groupId)) return;
        var answer = System.Windows.MessageBox.Show(
            "删除这个自定义区块及其中的全部模块？\n颜色、字体和文本不会受影响。",
            "删除区块", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (answer != MessageBoxResult.Yes) return;
        _set.Layout.Groups.Remove(groupId);
        foreach (var key in _set.Layout.Modules
                     .Where(p => p.Value.Group.StartsWith(groupId + ".", StringComparison.Ordinal))
                     .Select(p => p.Key).ToList())
            _set.Layout.Modules.Remove(key);
        _set.EffectiveLayout = _set.BuildEffectiveLayout(null);
        BuildTree();
        InspectorBody.Children.Clear();
        MarkDirty();
        StatusText.Text = "已删除区块：" + groupId;
    }

    private (string Group, string Region)? FindRegionIds(HudRegionDef region)
    {
        foreach (var (gid, group) in _set.Layout.Groups)
            foreach (var (rid, value) in group.Regions)
                if (ReferenceEquals(value, region)) return (gid, rid);
        return null;
    }

    private void AddRegion(string groupId)
    {
        if (!_set.Layout.Groups.TryGetValue(groupId, out var group)) return;
        var id = PromptText("添加区域", "新的区域 ID（英文）", "center");
        if (string.IsNullOrWhiteSpace(id)) return;
        if (group.Regions.ContainsKey(id)) { StatusText.Text = "区域 ID 已存在"; return; }
        group.Regions[id] = new HudRegionDef();
        _set.EffectiveLayout = _set.BuildEffectiveLayout(null);
        BuildTree();
        MarkDirty();
        StatusText.Text = "已添加区域：" + groupId + "." + id;
    }

    private void RenameRegion(string groupId, string regionId)
    {
        if (!_set.Layout.Groups.TryGetValue(groupId, out var group)
            || !group.Regions.TryGetValue(regionId, out var region)) return;
        var id = PromptText("重命名区域", "新的区域 ID（英文）", regionId);
        if (string.IsNullOrWhiteSpace(id) || id == regionId) return;
        if (group.Regions.ContainsKey(id)) { StatusText.Text = "区域 ID 已存在"; return; }
        group.Regions.Remove(regionId);
        group.Regions[id] = region;
        foreach (var module in _set.Layout.Modules.Values)
            if (module.Group == groupId + "." + regionId)
                module.Group = groupId + "." + id;
        _set.EffectiveLayout = _set.BuildEffectiveLayout(null);
        BuildTree();
        MarkDirty();
        StatusText.Text = "已重命名区域：" + groupId + "." + id;
    }

    private void DeleteRegion(string groupId, string regionId)
    {
        if (!_set.Layout.Groups.TryGetValue(groupId, out var group)) return;
        if (group.Regions.Count <= 1)
        {
            StatusText.Text = "至少保留一个区域";
            return;
        }
        if (group.Regions.Count > 0)
        {
            var answer = System.Windows.MessageBox.Show(
                "删除这个区域及其中的全部模块？",
                "删除区域", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (answer != MessageBoxResult.Yes) return;
        }
        group.Regions.Remove(regionId);
        foreach (var key in _set.Layout.Modules
                     .Where(p => p.Value.Group == groupId + "." + regionId)
                     .Select(p => p.Key).ToList())
            _set.Layout.Modules.Remove(key);
        _set.EffectiveLayout = _set.BuildEffectiveLayout(null);
        BuildTree();
        InspectorBody.Children.Clear();
        MarkDirty();
        StatusText.Text = "已删除区域：" + groupId + "." + regionId;
    }

    private void GroupField(HudModuleDef module)
    {
        var paths = _set.Layout.Groups
            .SelectMany(g => g.Value.Regions.Keys.Select(r => g.Key + "." + r))
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();
        var combo = new ComboBox { ItemsSource = paths, SelectedItem = module.Group, Width = 240, HorizontalAlignment = HorizontalAlignment.Left };
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedItem is string value)
            {
                module.Group = value;
                MarkDirty();
            }
        };
        AddRow("归属", combo);
    }

    private sealed record AddModuleChoice(string Name, string? ModuleId, bool Custom,
        HudModuleDef? Source = null, bool Duplicate = false);

    private void OnAddModule(object sender, RoutedEventArgs e)
    {
        // A blank project starts with no blocks. The module editor still needs a valid
        // block.region path (default middle.center); create the default "middle" block up front
        // so newly added modules are visible/selectable in the tree instead of becoming orphans
        // whose placement group does not exist in the layout.
        var groupPaths = _set.Layout.Groups
            .SelectMany(g => g.Value.Regions.Keys.Select(r => g.Key + "." + r))
            .OrderBy(p => p, StringComparer.Ordinal).ToList();
        if (!groupPaths.Any(p => p.EndsWith(".center", StringComparison.Ordinal)))
        {
            if (!_set.Layout.Groups.ContainsKey("middle"))
            {
                var defaultGroup = new HudGroupDef { Anchor = HudAnchor.Center };
                defaultGroup.Regions["left"] = new HudRegionDef();
                defaultGroup.Regions["center"] = new HudRegionDef();
                defaultGroup.Regions["right"] = new HudRegionDef();
                _set.Layout.Groups["middle"] = defaultGroup;
            }
            groupPaths = _set.Layout.Groups
                .SelectMany(g => g.Value.Regions.Keys.Select(r => g.Key + "." + r))
                .OrderBy(p => p, StringComparer.Ordinal).ToList();
        }
        var defaultGroupPath = groupPaths.Contains("middle.center")
            ? "middle.center"
            : groupPaths.First(p => p.EndsWith(".center", StringComparison.Ordinal));
        var choices = HudAnimationModuleRegistry.All
            .Where(d => !_set.Layout.Modules.ContainsKey(d.Id))
            .Select(d => new AddModuleChoice(d.DisplayName, d.Id, false))
            .ToList();
        if (_set.ProjectMode)
        {
            // Restore missing target modules from the official 布局2 definition (or clone one).
            var styleDir = OfficialStyleApplier.FindStyleDirectory("布局2", WtHud.AppPaths.DataDirectory);
            if (styleDir is not null)
            {
                try
                {
                    var target = HudProjectStore.Load(styleDir, persistConverted: false);
                    var targetSet = HudProjectBridge.ToLegacySet(target, WtHud.AppPaths.DataDirectory);
                    foreach (var pair in targetSet.Layout.Modules.OrderBy(p => p.Key, StringComparer.Ordinal))
                        if (!_set.Layout.Modules.ContainsKey(pair.Key))
                            choices.Add(new AddModuleChoice("恢复官方目标模块 · " + pair.Key, pair.Key, false, pair.Value));
                }
                catch { }
            }
            foreach (var pair in _set.Layout.Modules.OrderBy(p => p.Key, StringComparer.Ordinal))
                choices.Add(new AddModuleChoice("克隆当前模块 · " + pair.Key, pair.Key, false, pair.Value, Duplicate: true));
        }
        choices.Add(new AddModuleChoice("自定义模块…", null, true));

        var dialog = new Window
        {
            Title = "添加模块",
            Owner = this,
            Width = 420,
            Height = 560,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = (Brush)FindResource("PanelBrush"),
        };
        var panel = new StackPanel { Margin = new Thickness(20) };
        var choiceBox = new ComboBox
        {
            ItemsSource = choices,
            DisplayMemberPath = "Name",
            SelectedIndex = 0,
            Height = 32,
            Margin = new Thickness(0, 0, 0, 10),
        };
        var groupBox = new ComboBox
        {
            ItemsSource = groupPaths,
            SelectedItem = defaultGroupPath,
            Height = 30,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var customPanel = new StackPanel { Visibility = Visibility.Collapsed };
        var idBox = new TextBox { Text = "custom", Height = 30, Margin = new Thickness(0, 0, 0, 8) };
        var templateBox = new ComboBox
        {
            ItemsSource = HudCustomModuleTemplates.All,
            DisplayMemberPath = "Name",
            SelectedIndex = 0,
            Height = 30,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var textBox = new TextBox { Text = "CUSTOM", Height = 30, Margin = new Thickness(0, 0, 0, 8) };
        var spaceBox = new ComboBox
        {
            ItemsSource = new[] { "parent", "screen" },
            SelectedItem = "parent",
            Height = 30,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var anchorBox = new ComboBox
        {
            ItemsSource = Enum.GetValues<HudAnchor>(),
            SelectedItem = HudAnchor.Center,
            Height = 30,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var offsetXBox = new TextBox { Text = "0", Height = 30, Margin = new Thickness(0, 0, 0, 8) };
        var offsetYBox = new TextBox { Text = "0", Height = 30, Margin = new Thickness(0, 0, 0, 8) };
        customPanel.Children.Add(new TextBlock { Text = "模块 ID（英文，唯一）" });
        customPanel.Children.Add(idBox);
        customPanel.Children.Add(new TextBlock { Text = "模板" });
        customPanel.Children.Add(templateBox);
        customPanel.Children.Add(new TextBlock { Text = "显示文字" });
        customPanel.Children.Add(textBox);
        customPanel.Children.Add(new TextBlock { Text = "坐标系" });
        customPanel.Children.Add(spaceBox);
        customPanel.Children.Add(new TextBlock { Text = "屏幕锚点" });
        customPanel.Children.Add(anchorBox);
        customPanel.Children.Add(new TextBlock { Text = "偏移 X（度）" });
        customPanel.Children.Add(offsetXBox);
        customPanel.Children.Add(new TextBlock { Text = "偏移 Y（度）" });
        customPanel.Children.Add(offsetYBox);

        choiceBox.SelectionChanged += (_, _) =>
        {
            customPanel.Visibility = choiceBox.SelectedItem is AddModuleChoice { Custom: true }
                ? Visibility.Visible : Visibility.Collapsed;
            if (choiceBox.SelectedItem is AddModuleChoice { Source: { } clone } && groupBox.Items.Contains(clone.Group))
                groupBox.SelectedItem = clone.Group;
            else if (choiceBox.SelectedItem is AddModuleChoice { ModuleId: { } moduleId }
                && HudAnimationModuleRegistry.TryGet(moduleId, out var definition))
                groupBox.SelectedItem = definition.DefaultGroup;
        };
        var ok = new Button { Content = "添加", Width = 90, HorizontalAlignment = HorizontalAlignment.Right };
        ok.Click += (_, _) => dialog.DialogResult = true;

        panel.Children.Add(new TextBlock { Text = "选择内置模块，或新建自定义模块：", Margin = new Thickness(0, 0, 0, 8) });
        panel.Children.Add(choiceBox);
        panel.Children.Add(customPanel);
        panel.Children.Add(ok);
        dialog.Content = panel;
        if (dialog.ShowDialog() != true || choiceBox.SelectedItem is not AddModuleChoice choice) return;

        HudModuleDef? module;
        string moduleId;
        if (choice.Custom)
        {
            moduleId = idBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(moduleId) || _set.Layout.Modules.ContainsKey(moduleId))
            {
                System.Windows.MessageBox.Show("模块 ID 为空或已存在。", "添加模块",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var templateId = (templateBox.SelectedItem as HudCustomModuleTemplates.Definition)?.Id ?? "blank";
            module = HudCustomModuleTemplates.Create(moduleId, templateId);
            module.Slots["value"].Text = new HudTextSpec { Literal = textBox.Text };
            module.Order = 75;
            module.Space = spaceBox.SelectedItem as string ?? "parent";
            module.Anchor = anchorBox.SelectedItem as HudAnchor?;
            double.TryParse(offsetXBox.Text, out var offsetX);
            double.TryParse(offsetYBox.Text, out var offsetY);
            module.Offset = new HudOffset(offsetX, offsetY);
        }
        else if (choice.Source is not null)
        {
            module = CloneModule(choice.Source);
            if (choice.Duplicate)
            {
                var baseId = choice.ModuleId ?? "module";
                moduleId = baseId + "_copy";
                var n = 2;
                while (_set.Layout.Modules.ContainsKey(moduleId)) moduleId = baseId + "_copy" + n++;
            }
            else
            {
                moduleId = choice.ModuleId!;
            }
            module.Id = moduleId;
        }
        else
        {
            moduleId = choice.ModuleId!;
            module = HudDefaults.CreateModule(moduleId);
        }
        if (module is null) return;
        if (groupBox.SelectedItem is string groupPath) module.Group = groupPath;
        else module.Group = defaultGroupPath;
        if (!groupPaths.Contains(module.Group, StringComparer.Ordinal))
            module.Group = defaultGroupPath;
        _set.Layout.Modules[moduleId] = module;
        BuildTree();
        SelectModule(moduleId);
        MarkDirty();
        StatusText.Text = "已添加模块：" + ModuleName(moduleId) + " → " + module.Group;
    }

    private TreeViewItem? SelectModule(string moduleId)
    {
        TreeViewItem? found = null;
        bool Visit(ItemCollection items)
        {
            foreach (TreeViewItem item in items)
            {
                if (item.Tag is HudModuleDef module && module.Id == moduleId)
                {
                    found = item;
                    item.IsSelected = true;
                    item.BringIntoView();
                    return true;
                }
                if (Visit(item.Items))
                {
                    item.IsExpanded = true;
                    return true;
                }
            }
            return false;
        }
        Visit(Tree.Items);
        return found;
    }

    private void BuildTree()
    {
        Tree.Items.Clear();
        foreach (var (groupId, group) in _set.Layout.Groups.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            var groupItem = new TreeViewItem { Header = "区块 · " + GroupName(groupId), Tag = group, IsExpanded = true };
            foreach (var (regionId, region) in group.Regions.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                var regionItem = new TreeViewItem { Header = "区域 · " + RegionName(regionId), Tag = region, IsExpanded = true };
                foreach (var (moduleId, module) in _set.Layout.Modules
                             .Where(p => p.Value.Group == groupId + "." + regionId)
                             .OrderBy(p => p.Key, StringComparer.Ordinal))
                {
                    var moduleItem = new TreeViewItem { Header = "模块 · " + ModuleName(moduleId), Tag = module };
                    foreach (var (elementId, element) in module.Elements.OrderBy(p => p.Key, StringComparer.Ordinal))
                    {
                        var elementItem = new TreeViewItem { Header = "元素 · " + ElementName(elementId), Tag = element };
                        foreach (var (slotId, slot) in element.Slots.OrderBy(p => p.Key, StringComparer.Ordinal))
                            elementItem.Items.Add(new TreeViewItem { Header = "槽位 · " + SlotName(slotId), Tag = slot });
                        moduleItem.Items.Add(elementItem);
                    }
                    foreach (var (slotId, slot) in module.Slots.OrderBy(p => p.Key, StringComparer.Ordinal))
                        moduleItem.Items.Add(new TreeViewItem { Header = "槽位 · " + SlotName(slotId), Tag = slot });
                    regionItem.Items.Add(moduleItem);
                }
                groupItem.Items.Add(regionItem);
            }
            Tree.Items.Add(groupItem);
        }
        ApplyTreeFilter();
        RefreshCanvas();
    }

    private void OnTreeSelected(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        DismissTimelineForNavigation();
        InspectorBody.Children.Clear();
        if (e.NewValue is not TreeViewItem item || item.Tag is not object model)
        {
            InspectorTitle.Text = "选择一个节点";
            UpdateSelectionBreadcrumb(null);
            return;
        }

        _canvasSelection.Clear();
        if (model is HudModuleDef selectedModule)
        {
            _canvasSelection.Add(selectedModule.Id);
            _canvasSelectedModuleId = selectedModule.Id;
        }
        else
        {
            _canvasSelectedModuleId = null;
        }
        HighlightCanvasSelection();

        switch (model)
        {
            case HudGroupDef group:
                InspectorTitle.Text = "区块 · " + GroupName(FindGroupId(group));
                UpdateSelectionBreadcrumb(group);
                if (_set.ProjectMode)
                {
                    InspectorBody.Children.Add(new TextBlock
                    {
                        Text = "1.0 工程按「模块」定位：区块 / 区域只用于组织结构与拖拽归属，锚点、缩放、偏移不参与渲染。\n\n"
                             + "要移动或缩放画面内容：展开本节点，选到具体的「模块」（或元素 / 槽位）再调偏移、缩放。\n"
                             + "要改颜色：到顶部「全局主题」标签，改完会自动进入预览；再点「保存主题」/「保存至本机设置」。",
                        Foreground = (Brush)FindResource("TextMutedBrush"),
                        TextWrapping = TextWrapping.Wrap,
                        LineHeight = 20,
                    });
                }
                else
                {
                    AnchorField(group.Anchor, v => { group.Anchor = v; MarkDirty(); });
                    NumberField("缩放", group.Scale, v => { group.Scale = v; MarkDirty(); });
                    OffsetFields(group.Offset, v => { group.Offset = v; MarkDirty(); });
                    AimFields(group.Aim, v => { group.Aim = v; MarkDirty(); });
                }
                var gid = FindGroupId(group);
                if (!IsBuiltInGroup(gid))
                {
                    var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
                    var addRegion = new Button { Content = "添加区域", Style = (Style)FindResource("SecondaryButton"), Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(0, 0, 8, 0) };
                    addRegion.Click += (_, _) => AddRegion(gid);
                    var rename = new Button { Content = "重命名区块", Style = (Style)FindResource("SecondaryButton"), Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(0, 0, 8, 0) };
                    rename.Click += (_, _) => RenameGroup(gid);
                    var remove = new Button { Content = "删除区块", Style = (Style)FindResource("SecondaryButton"), Padding = new Thickness(10, 5, 10, 5) };
                    remove.Click += (_, _) => DeleteGroup(gid);
                    actions.Children.Add(addRegion);
                    actions.Children.Add(rename);
                    actions.Children.Add(remove);
                    InspectorBody.Children.Add(actions);
                }
                break;
            case HudRegionDef region:
                InspectorTitle.Text = "区域";
                UpdateSelectionBreadcrumb(region);
                if (_set.ProjectMode)
                {
                    InspectorBody.Children.Add(new TextBlock
                    {
                        Text = "1.0 工程按「模块」定位：区域的锚点、缩放、偏移不参与渲染。\n\n"
                             + "请展开本节点，选到具体的「模块」（或元素 / 槽位）调整位置与缩放；区域仍可用于拖拽归属与删改。",
                        Foreground = (Brush)FindResource("TextMutedBrush"),
                        TextWrapping = TextWrapping.Wrap,
                        LineHeight = 20,
                    });
                }
                else
                {
                    AnchorField(region.Anchor, v => { region.Anchor = v; MarkDirty(); });
                    NumberField("缩放", region.Scale, v => { region.Scale = v; MarkDirty(); });
                    OffsetFields(region.Offset, v => { region.Offset = v; MarkDirty(); });
                    VisibilityField(region.Visibility, v => { region.Visibility = v; MarkDirty(); });
                    AimFields(region.Aim, v => { region.Aim = v; MarkDirty(); });
                }
                var regionIds = FindRegionIds(region);
                if (regionIds is { } rids && !IsBuiltInGroup(rids.Group))
                {
                    var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
                    var renameRegion = new Button { Content = "重命名区域", Style = (Style)FindResource("SecondaryButton"), Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(0, 0, 8, 0) };
                    renameRegion.Click += (_, _) => RenameRegion(rids.Group, rids.Region);
                    var removeRegion = new Button { Content = "删除区域", Style = (Style)FindResource("SecondaryButton"), Padding = new Thickness(10, 5, 10, 5) };
                    removeRegion.Click += (_, _) => DeleteRegion(rids.Group, rids.Region);
                    actions.Children.Add(renameRegion);
                    actions.Children.Add(removeRegion);
                    InspectorBody.Children.Add(actions);
                }
                break;
            case HudModuleDef module:
                InspectorTitle.Text = "模块 · " + ModuleName(module.Id);
                UpdateSelectionBreadcrumb(module);
                ReadOnlyLine("类型", module.Kind.ToString());
                BoolField("启用模块", module.Enabled, v => { module.Enabled = v; MarkDirty(); });
                NumberField("绘制顺序", module.Order, v => { module.Order = (int)Math.Round(v); MarkDirty(); });
                GroupField(module);
                NumberField("缩放", module.Scale, v => { module.Scale = v; MarkDirty(); });
                OffsetFields(module.Offset, v => { module.Offset = v; MarkDirty(); });
                VisibilityField(module.Visibility, v => { module.Visibility = v; MarkDirty(); });
                AddModuleParams(module);
                CustomAnimationFields(module);
                AimFields(module.Aim, v => { module.Aim = v; MarkDirty(); });
                AimMigrationHint(() => module.Visibility, v => { module.Visibility = v; MarkDirty(); },
                    () => module.Aim, v => { module.Aim = v; MarkDirty(); },
                    () => { BuildTree(); SelectModule(module.Id); });
                var movePanel = new StackPanel { Orientation = Orientation.Horizontal };
                var moveUp = new Button { Content = "上移", Margin = new Thickness(0, 0, 6, 0) };
                moveUp.Click += (_, _) => MoveModule(module, -1);
                var moveDown = new Button { Content = "下移", Margin = new Thickness(0, 0, 6, 0) };
                moveDown.Click += (_, _) => MoveModule(module, 1);
                movePanel.Children.Add(moveUp);
                movePanel.Children.Add(moveDown);
                AddRow("绘制顺序", movePanel);
                var removeModule = new Button { Content = "移除该模块", HorizontalAlignment = HorizontalAlignment.Left };
                removeModule.Click += (_, _) =>
                {
                    _set.Layout.Modules.Remove(module.Id);
                    BuildTree();
                    InspectorBody.Children.Clear();
                    MarkDirty();
                };
                var restoreModule = new Button { Content = "恢复该模块默认", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 0) };
                restoreModule.Click += (_, _) =>
                {
                    var fresh = module.Kind == HudModuleKind.Custom
                        ? HudDefaults.CreateCustomModule(module.Id)
                        : HudDefaults.CreateModule(module.Id);
                    if (fresh is null) return;
                    _set.Layout.Modules[module.Id] = fresh;
                    BuildTree();
                    InspectorBody.Children.Clear();
                    MarkDirty();
                };
                var moduleActions = new StackPanel();
                moduleActions.Children.Add(removeModule);
                moduleActions.Children.Add(restoreModule);
                AddRow("模块操作", moduleActions);
                break;
            case HudElementDef element:
                InspectorTitle.Text = "元素 · " + ElementName(element.Id);
                UpdateSelectionBreadcrumb(element);
                TextField("行标签", element.Text?.Literal ?? "", v =>
                {
                    element.Text ??= new HudTextSpec();
                    element.Text.Literal = string.IsNullOrWhiteSpace(v) ? null : v;
                    MarkDirty();
                });
                VisibilityField(element.Visibility, v => { element.Visibility = v; MarkDirty(); });
                AimFields(element.Aim, v => { element.Aim = v; MarkDirty(); });
                AimMigrationHint(() => element.Visibility, v => { element.Visibility = v; MarkDirty(); },
                    () => element.Aim, v => { element.Aim = v; MarkDirty(); },
                    () =>
                    {
                        var parent = ModuleOfElement(element);
                        BuildTree();
                        if (parent is not null) SelectModule(parent.Id);
                    });
                var customParent = FindCustomParent(element);
                if (customParent is not null) CustomPartFields(customParent, element);
                break;
            case HudSlotDef slot:
                InspectorTitle.Text = "槽位";
                UpdateSelectionBreadcrumb(slot);
                ReadOnlyLine("类型", slot.Type.ToString());
                OffsetFields(slot.Offset, v => { slot.Offset = v; MarkDirty(); });
                NumberField("缩放微调", slot.Scale, v => { slot.Scale = v; MarkDirty(); });
                AimFields(slot.Aim, v => { slot.Aim = v; MarkDirty(); });
                TextField("显示公式", slot.Text?.Expression ?? slot.Expression ?? "", v =>
                {
                    var expr = string.IsNullOrWhiteSpace(v) ? null : v;
                    slot.Text ??= new HudTextSpec();
                    slot.Text.Expression = expr;
                    // Keep the legacy slot.Expression mirror for older readers; the 1.0
                    // conversion reads Text.Expression (see HudLegacyProjectConverter.ValueTextSpec).
                    slot.Expression = expr;
                    MarkDirty();
                }, mono: true);
                TextField("固定文字", slot.Text?.Literal ?? "", v =>
                {
                    slot.Text ??= new HudTextSpec();
                    slot.Text.Literal = string.IsNullOrWhiteSpace(v) ? null : v;
                    MarkDirty();
                });
                break;
        }
        StatusText.Text = _dirty ? "有未保存修改" : "已加载";
    }

    private void OnSaveLocal(object sender, RoutedEventArgs e)
    {
        // 全局主题的 DataGrid / 字体框即使还没点「保存主题」，也要随「保存至本机设置」一起落盘，
        // 否则会悄悄丢掉刚改的颜色/字体。
        CommitPendingThemeUi();
        var error = _set.SaveAll();
        if (error is not null)
        {
            SetProblems(new[] { "保存失败：" + error });
            System.Windows.MessageBox.Show(error, "保存失败", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        _dirty = false;
        DirtyText.Text = "● 已保存";
        DirtyText.Foreground = (Brush)FindResource("SuccessBrush");
        StatusText.Text = "已保存至 " + _set.BaseDirectory + "（布局/文本/颜色 + 项目）";
        SaveProjectState(force: true);
        WtHud.Customization.HudReloadSignal.Notify();
        SetProblems(Array.Empty<string>());
        RefreshPreview();
    }

    private void MarkDirty()
    {
        RecordUndoSnapshot();
        _dirty = true;
        DirtyText.Text = "● 已修改";
        DirtyText.Foreground = (Brush)FindResource("WarningBrush");
        SchedulePreviewRefresh();
    }

    private void OffsetFields(HudOffset offset, Action<HudOffset> apply)
    {
        double x = offset.X, y = offset.Y;
        NumberField("偏移 X", x, v => { x = v; apply(new HudOffset(x, y)); });
        NumberField("偏移 Y", y, v => { y = v; apply(new HudOffset(x, y)); });
    }

    private void AnchorField(HudAnchor value, Action<HudAnchor> apply)
    {
        var combo = new ComboBox { ItemsSource = Enum.GetValues<HudAnchor>(), SelectedItem = value, Margin = new Thickness(0, 0, 0, 10) };
        combo.SelectionChanged += (_, _) => { if (combo.SelectedItem is HudAnchor v) apply(v); };
        AddRow("锚点", combo);
    }

    private void NumberField(string label, double value, Action<double> apply)
    {
        var box = new TextBox { Text = value.ToString("0.##"), Width = 180, HorizontalAlignment = HorizontalAlignment.Left };
        box.LostFocus += (_, _) =>
        {
            if (double.TryParse(box.Text, out var v)) apply(v);
            else box.Text = value.ToString("0.##");
        };
        box.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) box.RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent)); };
        AddRow(label, box);
    }

    private void AddModuleParams(HudModuleDef module)
    {
        if (module.Kind == HudModuleKind.Custom)
        {
            if (TryGetRingLadderParts(module, out var ladderLeft, out var ladderRight))
            {
                RingLadderFields(module, ladderLeft, ladderRight);
                return;
            }
            CustomSpaceField(module);
            CustomShapeField(module);
            ParamField(module, "xDeg", "X 偏移", 0);
            ParamField(module, "yDeg", "Y 偏移", 0);
            ParamField(module, "fontSize", "字号", 16);
            ParamField(module, "widthDeg", "宽度", 10);
            ParamField(module, "heightDeg", "高度", 2);
            ParamField(module, "radiusDeg", "半径", 2);
            ParamField(module, "lineWidth", "线宽", 1);
            return;
        }
        foreach (var parameter in HudAnimationModuleCatalog.For(module.Id))
            ParamField(module, parameter.Key, parameter.Label, parameter.Default);
        if (module.Id == "pitchLadder")
        {
            ParamField(module, "noseOffsetDeg", "机头基准偏移(度)", 1.235);
            ParamField(module, "noseRefInnerDeg", "机头基准内端(度)", 3.5);
            ParamField(module, "noseRefOuterDeg", "机头基准外端(度)", 5.1);
            ParamField(module, "clipTopDeg", "俯仰梯裁剪上界(度)", -15.87);
            ParamField(module, "clipBottomDeg", "俯仰梯裁剪下界(度)", 18.37);
        }
    }

    private static bool TryGetRingLadderParts(HudModuleDef module, out HudElementDef left, out HudElementDef right)
    {
        left = null!;
        right = null!;
        if (module.Kind != HudModuleKind.Custom || module.Elements.Count < 2) return false;
        var ringParts = module.Elements.Values
            .Where(e => e.Slots.TryGetValue("shape", out var shape) && shape.Text?.Literal == "ringTape")
            .OrderBy(e => e.Id, StringComparer.Ordinal).ToList();
        if (ringParts.Count < 2) return false;
        left = ringParts.FirstOrDefault(e => e.Id.Contains("left", StringComparison.OrdinalIgnoreCase)) ?? ringParts[0];
        right = ringParts.FirstOrDefault(e => e.Id.Contains("right", StringComparison.OrdinalIgnoreCase)) ?? ringParts[1];
        return !ReferenceEquals(left, right);
    }

    /// <summary>
    /// Shared parameter panel for the composite「纵向圆环俯仰梯」preset. Both RingTape halves
    /// inherit the shared look; only the mirror geometry (0°/180°, +1/-1, visible half range)
    /// is derived per side, so a pitch ladder is edited as one thing while the saved data
    /// remains plain independent RingTape elements (usable in other composites).
    /// </summary>
    private void RingLadderFields(HudModuleDef module, HudElementDef left, HudElementDef right)
    {
        double Get(string key, double fallback)
        {
            if (left.Parameters.TryGetValue(key, out var value)) return value;
            return module.Parameters.GetValueOrDefault(key, fallback);
        }
        void SetBoth(string key, double value)
        {
            left.Parameters[key] = value;
            right.Parameters[key] = value;
            MarkDirty();
        }
        double GetRange()
        {
            var rs = right.Parameters.GetValueOrDefault("visibleStartDeg", -25);
            var re = right.Parameters.GetValueOrDefault("visibleEndDeg", 25);
            return Math.Max(1, Math.Abs(re - rs) * 0.5);
        }
        void SetRange(double range)
        {
            range = Math.Clamp(range, 1, 90);
            right.Parameters["visibleStartDeg"] = -range;
            right.Parameters["visibleEndDeg"] = range;
            left.Parameters["visibleStartDeg"] = 180 - range;
            left.Parameters["visibleEndDeg"] = 180 + range;
            MarkDirty();
        }
        double GetPitchSign()
        {
            var unit = right.Parameters.GetValueOrDefault("anglePerUnitDeg", 1);
            return unit < 0 ? -1 : 1;
        }
        void SetPitchSign(double sign)
        {
            var s = sign < 0 ? -1 : 1;
            right.Parameters["anglePerUnitDeg"] = s;
            left.Parameters["anglePerUnitDeg"] = -s;
            MarkDirty();
        }
        string GetExpression()
        {
            if (left.Slots.TryGetValue("value", out var slot)) return slot.Text?.Expression ?? "";
            return "pitch";
        }
        void SetExpression(string expression)
        {
            var expr = string.IsNullOrWhiteSpace(expression) ? null : expression.Trim();
            foreach (var part in new[] { left, right })
            {
                if (!part.Slots.TryGetValue("value", out var slot))
                {
                    slot = new HudSlotDef { Type = HudSlotType.Text };
                    part.Slots["value"] = slot;
                }
                slot.Text ??= new HudTextSpec();
                slot.Text.Expression = expr;
            }
            if (module.Slots.TryGetValue("value", out var moduleValueSlot))
                moduleValueSlot.Text = new HudTextSpec { Expression = expr ?? "pitch" };
            else
                module.Slots["value"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Expression = expr ?? "pitch" } };
            MarkDirty();
        }
        string GetLabelFormat()
        {
            if (left.Slots.TryGetValue("labelFormat", out var slot)) return slot.Text?.Literal ?? "0";
            return "0";
        }
        void SetLabelFormat(string format)
        {
            var literal = string.IsNullOrWhiteSpace(format) ? "0" : format.Trim();
            foreach (var part in new[] { left, right })
            {
                if (!part.Slots.TryGetValue("labelFormat", out var slot))
                {
                    slot = new HudSlotDef { Type = HudSlotType.Text };
                    part.Slots["labelFormat"] = slot;
                }
                slot.Text ??= new HudTextSpec();
                slot.Text.Literal = literal;
            }
            MarkDirty();
        }

        ReadOnlyLine("预设", "纵向圆环俯仰梯 · 左右半环共享参数；0°/180°、±1 与可见范围自动镜像");
        TextField("俯仰表达式（默认 pitch）", GetExpression(), SetExpression, mono: true);
        NumberField("显示半角（±度）", GetRange(), SetRange);
        NumberField("俯仰方向（+1 正俯仰向上 / -1 反转）", GetPitchSign(), SetPitchSign);
        NumberField("圆环半径（度）", Get("radiusDeg", 24), v => SetBoth("radiusDeg", v));
        NumberField("圆环偏转（px，+右/-左）", Get("deflectionPx", 360), v => SetBoth("deflectionPx", v));

        NumberField("普通刻度步长（度）", Get("tickStep", 5), v => SetBoth("tickStep", v));
        NumberField("长刻度步长（度）", Get("majorTickStep", 10), v => SetBoth("majorTickStep", v));
        NumberField("标签步长（度）", Get("labelStep", 10), v => SetBoth("labelStep", v));
        NumberField("强调档步长（度，0=关闭）", Get("emphasisTickStep", 20), v => SetBoth("emphasisTickStep", v));
        NumberField("强调档线数（总条数）", Get("emphasisCount", 4), v => SetBoth("emphasisCount", Math.Clamp(Math.Round(v), 1, 9)));
        NumberField("强调簇间隔（度）", Get("emphasisGapDeg", 2.2), v => SetBoth("emphasisGapDeg", v));
        NumberField("普通刻度长度（度）", Get("tickLenDeg", 1.7), v => SetBoth("tickLenDeg", v));
        NumberField("长刻度长度（度）", Get("majorTickLenDeg", 2.8), v => SetBoth("majorTickLenDeg", v));
        NumberField("强调刻度长度（度）", Get("emphasisTickLenDeg", 4.6), v => SetBoth("emphasisTickLenDeg", v));
        NumberField("普通刻度线宽", Get("tickLineWidth", 1.2), v => SetBoth("tickLineWidth", v));
        NumberField("长刻度线宽", Get("majorTickLineWidth", 1.5), v => SetBoth("majorTickLineWidth", v));
        NumberField("强调刻度线宽", Get("emphasisTickLineWidth", 2.0), v => SetBoth("emphasisTickLineWidth", v));
        NumberField("标签外距（度）", Get("labelGapDeg", 0.8), v => SetBoth("labelGapDeg", v));
        NumberField("标签字号倍数", Get("fontScale", 1.0), v => SetBoth("fontScale", v));
        TextField("标签格式（如 0）", GetLabelFormat(), SetLabelFormat, mono: true);

        NumberField("显示刻度（1/0）", Get("showTicks", 1), v => SetBoth("showTicks", v > 0.5 ? 1 : 0));
        NumberField("显示标签（1/0）", Get("showLabels", 1), v => SetBoth("showLabels", v > 0.5 ? 1 : 0));
        NumberField("显示环线（1/0，原图默认关）", Get("showSpine", 0), v => SetBoth("showSpine", v > 0.5 ? 1 : 0));
        NumberField("柔光（1/0）", Get("glow", 1), v => SetBoth("glow", v > 0.5 ? 1 : 0));
        ReadOnlyLine("组合结构", "模块内为 left / right 两个 RingTape 半环；选中左侧树的元素可看/改原始图元参数");
    }

    private void CustomSpaceField(HudModuleDef module)
    {
        var space = new ComboBox
        {
            ItemsSource = new[] { "parent", "screen" },
            SelectedItem = module.Space,
            Width = 180,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        space.SelectionChanged += (_, _) =>
        {
            if (space.SelectedItem is string value) { module.Space = value; MarkDirty(); }
        };
        AddRow("坐标系", space);

        var anchor = new ComboBox
        {
            ItemsSource = Enum.GetValues<HudAnchor>(),
            SelectedItem = module.Anchor ?? HudAnchor.Center,
            Width = 180,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        anchor.SelectionChanged += (_, _) =>
        {
            if (anchor.SelectedItem is HudAnchor value) { module.Anchor = value; MarkDirty(); }
        };
        AddRow("屏幕锚点", anchor);
    }

    private void CustomShapeField(HudModuleDef module)
    {
        if (!module.Slots.TryGetValue("shape", out var shapeSlot))
        {
            shapeSlot = new HudSlotDef { Type = HudSlotType.Text };
            module.Slots["shape"] = shapeSlot;
        }
        shapeSlot.Text ??= new HudTextSpec { Literal = "text" };
        var combo = new ComboBox
        {
        ItemsSource = new[] { "text", "line", "circle", "box", "cross", "ring", "polyline", "tape", "ringTape", "planeArrow" },
            SelectedItem = shapeSlot.Text.Literal ?? "text",
            Width = 180,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedItem is string value)
            {
                shapeSlot.Text ??= new HudTextSpec();
                shapeSlot.Text.Literal = value;
                MarkDirty();
                BuildTree();
                SelectModule(module.Id);
            }
        };
        AddRow("图元", combo);
        if (shapeSlot.Text?.Literal == "polyline")
        {
            if (!module.Slots.TryGetValue("points", out var pointsSlot))
            {
                pointsSlot = new HudSlotDef { Type = HudSlotType.Text };
                module.Slots["points"] = pointsSlot;
            }
            TextField("点列（x,y; x,y … 单位：度）", pointsSlot.Text?.Literal ?? "", v =>
            {
                pointsSlot.Text ??= new HudTextSpec();
                pointsSlot.Text.Literal = v;
                MarkDirty();
            }, mono: true);
        }
        if (!module.Slots.TryGetValue("rotation", out var moduleRotationSlot))
        {
            moduleRotationSlot = new HudSlotDef { Type = HudSlotType.Text };
            module.Slots["rotation"] = moduleRotationSlot;
        }
        moduleRotationSlot.Text ??= new HudTextSpec();
        TextField("旋转表达式（模块级，如 bank）", moduleRotationSlot.Text.Expression ?? "", v =>
        {
            moduleRotationSlot.Text.Expression = string.IsNullOrWhiteSpace(v) ? null : v;
            MarkDirty();
        }, mono: true);
        var addPart = new Button { Content = "添加图元", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 0) };
        addPart.Click += (_, _) => AddCustomPart(module);
        AddRow("多图元", addPart);

        var valueSlot = module.Slots.TryGetValue("value", out var current) ? current : null;
        if (valueSlot is not null)
        {
            TextField("显示文字", valueSlot.Text?.Literal ?? "", v =>
            {
                valueSlot.Text ??= new HudTextSpec();
                valueSlot.Text.Literal = string.IsNullOrWhiteSpace(v) ? null : v;
                MarkDirty();
            });
            TextField("显示公式", valueSlot.Text?.Expression ?? valueSlot.Expression ?? "", v =>
            {
                var expr = string.IsNullOrWhiteSpace(v) ? null : v;
                valueSlot.Text ??= new HudTextSpec();
                valueSlot.Text.Expression = expr;
                // See the slot inspector above: write the canonical 1.0 Text.Expression too.
                valueSlot.Expression = expr;
                MarkDirty();
            }, mono: true);
        }

        if (shapeSlot.Text?.Literal == "ring")
        {
            NumberField("表盘最小值", module.Parameters.GetValueOrDefault("min", 0),
                v => { module.Parameters["min"] = v; MarkDirty(); });
            NumberField("表盘最大值", module.Parameters.GetValueOrDefault("max", 100),
                v => { module.Parameters["max"] = v; MarkDirty(); });
            NumberField("起始角度", module.Parameters.GetValueOrDefault("startAngle", -135),
                v => { module.Parameters["startAngle"] = v; MarkDirty(); });
            NumberField("扫过角度", module.Parameters.GetValueOrDefault("sweepAngle", 270),
                v => { module.Parameters["sweepAngle"] = v; MarkDirty(); });
            NumberField("刻度数", module.Parameters.GetValueOrDefault("ticks", 12),
                v => { module.Parameters["ticks"] = v; MarkDirty(); });
            NumberField("表盘半径（度）", module.Parameters.GetValueOrDefault("radiusDeg", 3.2),
                v => { module.Parameters["radiusDeg"] = v; MarkDirty(); });
        }
    }

    private HudModuleDef? FindCustomParent(HudElementDef element) =>
        _set.Layout.Modules.Values.FirstOrDefault(m =>
            m.Kind == HudModuleKind.Custom && m.Elements.Values.Contains(element));

    private void CustomAnimationFields(HudModuleDef module)
    {
        var currentPreset = HudAnimationPresets.Match(module.Animation) ?? HudAnimationPresets.Find("none");
        var preset = new ComboBox
        {
            ItemsSource = HudAnimationPresets.All,
            DisplayMemberPath = nameof(HudAnimationPreset.Name),
            SelectedItem = currentPreset,
            Width = 220,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        preset.SelectionChanged += (_, _) =>
        {
            if (preset.SelectedItem is not HudAnimationPreset choice) return;
            var condition = module.Animation?.Condition;
            module.Animation = choice.Create();
            if (module.Animation is not null) module.Animation.Condition = condition;
            MarkDirty();
            BuildTree();
            SelectModule(module.Id);
        };
        AddRow("动画预设", preset);

        var mode = new ComboBox
        {
            ItemsSource = new[] { "none", "blink", "pulse" },
            SelectedItem = module.Animation?.Mode ?? "none",
            Width = 180,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        mode.SelectionChanged += (_, _) =>
        {
            if (mode.SelectedItem is not string value) return;
            if (value == "none")
            {
                module.Animation = null;
            }
            else
            {
                module.Animation ??= new HudAnimationSpec();
                module.Animation.ClearUnifiedClip(); module.Animation.Mode = value;
            }
            MarkDirty();
        };
        AddRow("动画", mode);

        var anim = module.Animation ?? new HudAnimationSpec();
        NumberField("动画速度", anim.Speed, v => { module.Animation ??= new HudAnimationSpec(); module.Animation.ClearUnifiedClip(); module.Animation.Speed = v; MarkDirty(); });
        NumberField("动画最暗", anim.Min, v => { module.Animation ??= new HudAnimationSpec(); module.Animation.ClearUnifiedClip(); module.Animation.Min = Math.Clamp(v, 0, 1); MarkDirty(); });
        NumberField("动画最亮", anim.Max, v => { module.Animation ??= new HudAnimationSpec(); module.Animation.ClearUnifiedClip(); module.Animation.Max = Math.Clamp(v, 0, 1); MarkDirty(); });
        TextField("动画条件", anim.Condition ?? "", v =>
        {
            module.Animation ??= new HudAnimationSpec();
            module.Animation.Condition = string.IsNullOrWhiteSpace(v) ? null : v;
            MarkDirty();
        }, mono: true);
        KeyframeEditor(module);
        AddAnimationPreview(() => module.Animation);
        var timeline = new Button
        {
            Content = "打开动画时间轴（分轨关键帧）…",
            Style = (Style)FindResource("SecondaryButton"),
            Padding = new Thickness(10, 5, 10, 5),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        timeline.Click += (_, _) => OpenModuleAnimationTimeline(module);
        AddRow("关键帧时间轴", timeline);
    }

    private void KeyframeEditor(HudModuleDef module)
    {
        // Do not attach an empty animation just because the module was selected: that mutated
        // the document (and marked it dirty) on a plain click. Attach only when a keyframe is added.
        var animation = module.Animation ?? new HudAnimationSpec();
        KeyframeEditor(animation, () => module.Animation ??= animation);
    }

    private void KeyframeEditor(HudAnimationSpec animation, Action? attach = null)
    {
        var frames = animation.Keyframes;
        var grid = new DataGrid
        {
            AutoGenerateColumns = false,
            CanUserAddRows = false,
            Height = 150,
            Width = 620,
            HorizontalAlignment = HorizontalAlignment.Left,
            ItemsSource = frames,
            Margin = new Thickness(0, 4, 0, 6),
        };
        void Col(string header, string path, double width)
        {
            grid.Columns.Add(new DataGridTextColumn
            {
                Header = header,
                Binding = new System.Windows.Data.Binding(path) { UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged },
                Width = width,
            });
        }
        Col("时间", "Time", 90);
        Col("X", "X", 90);
        Col("Y", "Y", 90);
        Col("缩放", "Scale", 90);
        Col("透明度", "Opacity", 80);
        Col("缓动", "Easing", 90);

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
        var add = new Button { Content = "添加关键帧", Margin = new Thickness(0, 0, 6, 0) };
        add.Click += (_, _) =>
        {
            double next = frames.Count == 0 ? 0 : frames.Max(f => f.Time) + 1;
            animation.ClearUnifiedClip();
            frames.Add(new HudKeyframe { Time = next, X = 0, Y = 0, Scale = 1, Opacity = 1, Easing = "linear" });
            attach?.Invoke();
            grid.ItemsSource = null;
            grid.ItemsSource = frames;
            MarkDirty();
        };
        var remove = new Button { Content = "删除选中" };
        remove.Click += (_, _) =>
        {
            if (grid.SelectedItem is HudKeyframe frame)
            {
                animation.ClearUnifiedClip();
                frames.Remove(frame);
                attach?.Invoke();
                grid.ItemsSource = null;
                grid.ItemsSource = frames;
                MarkDirty();
            }
        };
        bar.Children.Add(add);
        bar.Children.Add(remove);

        var panel = new StackPanel();
        panel.Children.Add(bar);
        panel.Children.Add(grid);
        AddRow("关键帧", panel);
    }

    private void AddCustomPart(HudModuleDef module)
    {
        var n = 1;
        while (module.Elements.ContainsKey("part" + n)) n++;
        var id = "part" + n;
        var element = new HudElementDef { Id = id, Offset = new HudOffset(0, 0), Scale = 1.0 };
        element.Slots["shape"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Literal = "text" } };
        element.Slots["value"] = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Literal = id } };
        element.Parameters["widthDeg"] = 6;
        element.Parameters["heightDeg"] = 1.2;
        element.Parameters["radiusDeg"] = 1.8;
        element.Parameters["lineWidth"] = 1.2;
        element.Parameters["fontSize"] = 16;
        module.Elements[id] = element;
        BuildTree();
        MarkDirty();
    }

    private void CustomPartFields(HudModuleDef module, HudElementDef element)
    {
        if (!element.Slots.TryGetValue("shape", out var shapeSlot))
        {
            shapeSlot = new HudSlotDef { Type = HudSlotType.Text };
            element.Slots["shape"] = shapeSlot;
        }
        shapeSlot.Text ??= new HudTextSpec { Literal = "text" };
        var combo = new ComboBox
        {
            ItemsSource = new[] { "text", "line", "circle", "box", "cross", "ring", "polyline", "tape", "ringTape", "planeArrow" },
            SelectedItem = shapeSlot.Text.Literal ?? "text",
            Width = 180,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedItem is string value)
            {
                shapeSlot.Text ??= new HudTextSpec();
                shapeSlot.Text.Literal = value;
                MarkDirty();
                BuildTree();
                SelectModule(module.Id);
            }
        };
        AddRow("图元", combo);
        void PartParam(string key, string label, double fallback)
        {
            element.Parameters.TryGetValue(key, out var value);
            if (!element.Parameters.ContainsKey(key)) value = fallback;
            NumberField(label, value, v => { element.Parameters[key] = v; MarkDirty(); });
        }
        PartParam("widthDeg", "宽度", 6);
        PartParam("heightDeg", "高度", 1.2);
        PartParam("radiusDeg", (shapeSlot.Text?.Literal == "ringTape") ? "圆环半径（度）" : "半径", 1.8);
        PartParam("lineWidth", "线宽", 1.2);
        PartParam("fontSize", "字号", 16);
        PartParam("rotationDeg", "旋转（度）", 0);
        if (!element.Slots.TryGetValue("rotation", out var elementRotationSlot))
        {
            elementRotationSlot = new HudSlotDef { Type = HudSlotType.Text };
            element.Slots["rotation"] = elementRotationSlot;
        }
        elementRotationSlot.Text ??= new HudTextSpec();
        TextField("旋转表达式（如 bank，覆盖旋转角度）", elementRotationSlot.Text.Expression ?? "", v =>
        {
            elementRotationSlot.Text.Expression = string.IsNullOrWhiteSpace(v) ? null : v;
            MarkDirty();
        }, mono: true);
        PartParam("dashDeg", "虚线长（度，0=实线）", 0);
        PartParam("gapDeg", "虚线间隔（度）", 0);
        PartParam("filled", "填充面（1/0；circle / box / 闭合 polyline）", 0);
        var currentShape = shapeSlot.Text?.Literal ?? "text";
        if (currentShape == "planeArrow")
        {
            PartParam("tiltXDeg", "平面倾斜 X（度）", 35);
            PartParam("tiltYDeg", "平面倾斜 Y（度）", 0);
            PartParam("tiltZDeg", "平面倾斜 Z（度）", 0);
            PartParam("tiltRollMultiplier", "倾斜角乘数（侧向滚转补偿 0..4）", 1.0);
            PartParam("distanceDeg", "箭头距离（度）", 4);
            PartParam("lengthDeg", "箭头长度（度）", 3.2);
            PartParam("widthDeg", "箭头宽度（度）", 1.05);
            PartParam("notch", "底部缺口比例（0..0.95）", 0.28);
            PartParam("inward", "指向对内（1/0；0=对外）", 0);
            PartParam("perspectiveDeg", "透视距离（度）", 60);
            PartParam("labelFontScale", "底部数字字号", 0.85);
            PartParam("labelGapDeg", "底部数字屏幕下移（度）", 0.15);
            PartParam("labelBackDeg", "底部数字沿尾部外移（度）", 0.35);
            PartParam("glowWidth", "发光宽度", 3.6);
            PartParam("glowAlpha", "发光强度", 0.22);
            PartParam("glowLayers", "发光层数", 2);
        }
        if (currentShape == "polyline")
        {
            if (!element.Slots.TryGetValue("points", out var pointsSlot))
            {
                pointsSlot = new HudSlotDef { Type = HudSlotType.Text };
                element.Slots["points"] = pointsSlot;
            }
            TextField("点列（x,y; x,y … 单位：度）", pointsSlot.Text?.Literal ?? "", v =>
            {
                pointsSlot.Text ??= new HudTextSpec();
                pointsSlot.Text.Literal = v;
                MarkDirty();
            }, mono: true);
            PartParam("closed", "闭合（1/0）", 0);
        }
        if (!element.Slots.TryGetValue("value", out var valueSlot))
        {
            valueSlot = new HudSlotDef { Type = HudSlotType.Text };
            element.Slots["value"] = valueSlot;
        }
        valueSlot.Text ??= new HudTextSpec();
        TextField("值固定文字", valueSlot.Text.Literal ?? "", v =>
        {
            valueSlot.Text.Literal = v;
            MarkDirty();
        });
        TextField("值表达式", valueSlot.Text.Expression ?? "", v =>
        {
            valueSlot.Text.Expression = string.IsNullOrWhiteSpace(v) ? null : v;
            MarkDirty();
        }, mono: true);
        if (currentShape == "tape")
        {
            void TapeSlot(string key, string label, string fallback)
            {
                if (!element.Slots.TryGetValue(key, out var slot))
                {
                    slot = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Literal = fallback } };
                    element.Slots[key] = slot;
                }
                slot.Text ??= new HudTextSpec { Literal = fallback };
                TextField(label, slot.Text.Literal ?? "", v =>
                {
                    slot.Text.Literal = v;
                    MarkDirty();
                }, mono: key == "labelFormat");
            }
            TapeSlot("labelFormat", "标签格式（如 0 / 00.0）", "0.##");
            TapeSlot("unit", "单位文字", "");
            TapeSlot("secondary", "次级读数文字/表达式", "");
            PartParam("tickStep", "刻度步长", 1);
            PartParam("labelStep", "标签步长", 5);
            PartParam("pixelsPerUnit", "每单位像素", 30);
            PartParam("heightDeg", "带高（度）", 25);
            PartParam("tickLenDeg", "刻度长度（度）", 0.9);
            PartParam("majorTickLenDeg", "长刻度长度（度，0=默认）", 0);
            PartParam("labelGapDeg", "标签间距（度）", 0.5);
            PartParam("tickDir", "刻度方向（-1 左 / 1 右）", -1);
            PartParam("min", "最小值", 0);
            PartParam("max", "最大值", 1000);
            PartParam("showCurrent", "显示当前值框（1/0）", 0);
            PartParam("showUnit", "显示单位（1/0）", 0);
            PartParam("showSecondary", "显示次级读数（1/0）", 0);
        }
        if (currentShape == "ringTape")
        {
            if (!element.Slots.TryGetValue("labelFormat", out var ringFormatSlot))
            {
                ringFormatSlot = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Literal = "0" } };
                element.Slots["labelFormat"] = ringFormatSlot;
            }
            ringFormatSlot.Text ??= new HudTextSpec { Literal = "0" };
            TextField("标签格式（如 0）", ringFormatSlot.Text.Literal ?? "0", v =>
            {
                ringFormatSlot.Text.Literal = v;
                MarkDirty();
            }, mono: true);
            PartParam("visibleStartDeg", "视觉半圈显示范围·起点（0正前/90顶/180正后/270底）", 0);
            PartParam("visibleEndDeg", "视觉半圈显示范围·终点（0正前/90顶/180正后/270底）", 360);
            PartParam("deflectionPx", "圆环偏转（px；+右/-左；0=正立）", 64);
            PartParam("currentAngleDeg", "当前值固定角度（度）", 30);
            PartParam("valueAngleDeg", "数值框角度（0前/90顶/180后·左/270底）", 180);
            PartParam("valueOffsetX", "数值框 X 微调（px，+右/-左）", 0);
            PartParam("valueOffsetY", "数值框 Y 微调（px，+下/-上）", 0);
            PartParam("anglePerUnitDeg", "每单位角度（度）", 1.0);
            PartParam("wrap", "循环周期（0=不循环）", 360);
            PartParam("min", "最小值", 0);
            PartParam("max", "最大值", 360);
            PartParam("tickStep", "刻度步长", 15);
            PartParam("labelStep", "标签步长", 45);
            PartParam("majorTickStep", "长刻度步长", 45);
            PartParam("tickLenDeg", "小刻度长度（度）", 0.55);
            PartParam("majorTickLenDeg", "长刻度长度（度）", 0.95);
            PartParam("tickHorizontal", "刻度水平固定（1=水平不旋转 / 0=径向）", 1);
            if (!element.Slots.TryGetValue("tickOrientation", out var ringOrientSlot))
            {
                ringOrientSlot = new HudSlotDef { Type = HudSlotType.Text, Text = new HudTextSpec { Literal = "" } };
                element.Slots["tickOrientation"] = ringOrientSlot;
            }
            ringOrientSlot.Text ??= new HudTextSpec { Literal = "" };
            TextField("刻度朝向（horizontal / radial / tangent / angle；空=用 tickHorizontal）", ringOrientSlot.Text.Literal ?? "", v =>
            {
                ringOrientSlot.Text.Literal = v.Trim();
                MarkDirty();
            }, mono: true);
            PartParam("tickAngleDeg", "固定朝向角度（度；0=右 / 90=下 / 180=左）", 0);
            PartParam("tickDirection", "刻度方向（水平：1 向外 / -1 向内；径向：1 外 / -1 内）", 1);
            PartParam("labelDirection", "标签方向（1 外 / -1 内）", 1);
            PartParam("valueDirection", "值框方向（1 外 / -1 内）", 1);
            PartParam("labelGapDeg", "标签外距（度）", 0.45);
            PartParam("labelOffsetDeg", "标签径向距离（度；0=自动，覆盖标签间距）", 0);
            PartParam("valueGapDeg", "值框外距（度）", 3.0);
            PartParam("valueFontScale", "值字号倍数", 1.15);
            PartParam("perspective", "近大远小强度（0..0.6）", 0.25);
            PartParam("farFade", "远侧淡化（0..1）", 0.45);
            PartParam("showSpine", "显示环线（1/0）", 1);
            PartParam("showTicks", "显示刻度（1/0）", 1);
            PartParam("showLabels", "显示标签（1/0）", 1);
            PartParam("showValue", "显示当前值（1/0）", 1);
            PartParam("valueBox", "当前值框（1/0）", 1);
            PartParam("hideCurrentLabel", "隐藏当前值处标签（1/0）", 1);
            PartParam("glow", "柔光（1/0）", 1);
        }

        // ---- element copy / array ---------------------------------------------------------
        HudElementDef CloneElement()
        {
            var json = JsonSerializer.Serialize(element, HudCustomizationLoader.JsonOptions);
            var copy = JsonSerializer.Deserialize<HudElementDef>(json, HudCustomizationLoader.JsonOptions)
                ?? new HudElementDef();
            var baseId = element.Id + ".copy";
            var id = baseId;
            for (var n = 2; module.Elements.ContainsKey(id); n++) id = baseId + n;
            copy.Id = id;
            return copy;
        }
        void AddElements(IEnumerable<HudElementDef> clones)
        {
            var added = false;
            foreach (var clone in clones)
            {
                module.Elements[clone.Id] = clone;
                added = true;
            }
            if (!added) return;
            BuildTree();
            MarkDirty();
        }
        var copyPanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        var copyBtn = new Button { Content = "复制图元", Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 6, 0) };
        copyBtn.Click += (_, _) =>
        {
            var copy = CloneElement();
            copy.Offset = new HudOffset(element.Offset.X + 1, element.Offset.Y + 1);
            AddElements(new[] { copy });
        };
        var arrayBtn = new Button { Content = "阵列…", Padding = new Thickness(8, 3, 8, 3) };
        arrayBtn.Click += (_, _) =>
        {
            var owner = Window.GetWindow(this) ?? this;
            var dialog = new Window
            {
                Owner = owner,
                Title = "生成图元阵列",
                Width = 320,
                Height = 250,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = EditorUi.Background,
                Foreground = EditorUi.Text,
            };
            var dp = new StackPanel { Margin = new Thickness(16) };
            TextBox Num(string label, string value)
            {
                dp.Children.Add(new TextBlock { Text = label, Foreground = EditorUi.Muted, Margin = new Thickness(0, 0, 0, 4) });
                var box = new TextBox { Text = value, Background = EditorUi.Input, Foreground = EditorUi.Text, Margin = new Thickness(0, 0, 0, 8) };
                dp.Children.Add(box);
                return box;
            }
            var countBox = Num("数量（不含原图元）", "5");
            var dxBox = Num("每份 X 步进（度）", "0.5");
            var dyBox = Num("每份 Y 步进（度）", "0");
            var ok = new Button { Content = "生成", Padding = new Thickness(12, 4, 12, 4), HorizontalAlignment = HorizontalAlignment.Right };
            ok.Click += (_, _) =>
            {
                var count = int.TryParse(countBox.Text, out var c) ? Math.Clamp(c, 1, 200) : 5;
                var dx = double.TryParse(dxBox.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var x) ? x : 0.5;
                var dy = double.TryParse(dyBox.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var y) ? y : 0;
                var clones = new List<HudElementDef>();
                for (var i = 1; i <= count; i++)
                {
                    var copy = CloneElement();
                    copy.Id = element.Id + ".arr" + i + "." + Guid.NewGuid().ToString("N")[..4];
                    copy.Offset = new HudOffset(element.Offset.X + dx * i, element.Offset.Y + dy * i);
                    clones.Add(copy);
                }
                AddElements(clones);
                dialog.Close();
            };
            dp.Children.Add(ok);
            dialog.Content = dp;
            dialog.ShowDialog();
        };
        copyPanel.Children.Add(copyBtn);
        copyPanel.Children.Add(arrayBtn);
        AddRow("图元操作", copyPanel);
        CustomPartAnimationFields(element);
    }

    private void SlotAnimationFields(HudSlotDef slot)
    {
        var currentPreset = HudAnimationPresets.Match(slot.Animation) ?? HudAnimationPresets.Find("none");
        var preset = new ComboBox
        {
            ItemsSource = HudAnimationPresets.All,
            DisplayMemberPath = nameof(HudAnimationPreset.Name),
            SelectedItem = currentPreset,
            Width = 220,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        preset.SelectionChanged += (_, _) =>
        {
            if (preset.SelectedItem is not HudAnimationPreset choice) return;
            var condition = slot.Animation?.Condition;
            slot.Animation = choice.Create();
            if (slot.Animation is not null) slot.Animation.Condition = condition;
            MarkDirty();
        };
        AddRow("槽位动画预设", preset);

        var mode = new ComboBox
        {
            ItemsSource = new[] { "none", "blink", "pulse" },
            SelectedItem = slot.Animation?.Mode ?? "none",
            Width = 180,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        mode.SelectionChanged += (_, _) =>
        {
            if (mode.SelectedItem is not string value) return;
            if (value == "none") slot.Animation = null;
            else { slot.Animation ??= new HudAnimationSpec(); slot.Animation.ClearUnifiedClip(); slot.Animation.Mode = value; }
            MarkDirty();
        };
        AddRow("槽位动画", mode);
        var anim = slot.Animation ?? new HudAnimationSpec();
        NumberField("槽位动画速度", anim.Speed, v => { slot.Animation ??= new HudAnimationSpec(); slot.Animation.ClearUnifiedClip(); slot.Animation.Speed = v; MarkDirty(); });
        NumberField("槽位最暗", anim.Min, v => { slot.Animation ??= new HudAnimationSpec(); slot.Animation.ClearUnifiedClip(); slot.Animation.Min = Math.Clamp(v, 0, 1); MarkDirty(); });
        NumberField("槽位最亮", anim.Max, v => { slot.Animation ??= new HudAnimationSpec(); slot.Animation.ClearUnifiedClip(); slot.Animation.Max = Math.Clamp(v, 0, 1); MarkDirty(); });
        TextField("槽位动画条件", anim.Condition ?? "", v =>
        {
            slot.Animation ??= new HudAnimationSpec();
            slot.Animation.Condition = string.IsNullOrWhiteSpace(v) ? null : v;
            MarkDirty();
        }, mono: true);
        slot.Animation ??= new HudAnimationSpec();
        KeyframeEditor(slot.Animation);
        AddAnimationPreview(() => slot.Animation);
    }

    private void AddAnimationPreview(Func<HudAnimationSpec?> getter)
    {
        var button = new Button
        {
            Content = "预览动画",
            HorizontalAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(10, 5, 10, 5),
        };
        button.Click += (_, _) => ShowAnimationPreview(getter());
        AddRow("动画预览", button);
    }

    private void ShowAnimationPreview(HudAnimationSpec? animation)
    {
        var window = new Window
        {
            Title = "动画预览",
            Owner = this,
            Width = 380,
            Height = 240,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = (Brush)FindResource("PanelBrush"),
        };
        var canvas = new Canvas { Background = (Brush)FindResource("InputBrush") };
        var sample = new TextBlock
        {
            Text = "HUD 88",
            Foreground = (Brush)FindResource("AccentBrush"),
            FontSize = 32,
            FontWeight = FontWeights.Bold,
        };
        Canvas.SetLeft(sample, 120);
        Canvas.SetTop(sample, 90);
        sample.RenderTransformOrigin = new Point(0.5, 0.5);
        var scale = new ScaleTransform(1, 1);
        var translate = new TranslateTransform(0, 0);
        sample.RenderTransform = new TransformGroup { Children = { scale, translate } };
        canvas.Children.Add(sample);
        window.Content = canvas;

        var started = Environment.TickCount64;
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        timer.Tick += (_, _) =>
        {
            double dx = 0, dy = 0, sc = 1, opacity = 1;
            if (animation is not null)
            {
                if (animation.Tracks is { Count: > 0 })
                {
                    // v1.0.3 unified clip (per-property tracks): reuse the real evaluator so the
                    // retained "预览动画" button agrees with runtime (gate/freeze/speed need expressions).
                    var transform = HudAnimate.EvaluateSpec(animation, new HudPresentationContext
                    {
                        AnimationTimeSeconds = (Environment.TickCount64 - started) / 1000.0,
                    });
                    dx = transform.OffsetXDeg; dy = transform.OffsetYDeg;
                    sc = transform.Scale; opacity = transform.Opacity;
                }
                else if (animation.Keyframes.Count > 0)
                {
                    var frames = animation.Keyframes;
                    var duration = frames.Max(f => f.Time);
                    if (duration > 0.001)
                    {
                        var t = (Environment.TickCount64 - started) / 1000.0 % duration;
                        var prev = frames[0];
                        var next = frames[^1];
                        foreach (var frame in frames)
                        {
                            if (frame.Time <= t) prev = frame;
                            if (frame.Time >= t) { next = frame; break; }
                        }
                        var span = Math.Max(0.0001, next.Time - prev.Time);
                        var k = Math.Clamp((t - prev.Time) / span, 0, 1);
                        k = prev.Easing switch
                        {
                            "easeIn" => k * k,
                            "easeOut" => 1 - (1 - k) * (1 - k),
                            "easeInOut" => k * k * (3 - 2 * k),
                            _ => k,
                        };
                        dx = prev.X + (next.X - prev.X) * k;
                        dy = prev.Y + (next.Y - prev.Y) * k;
                        sc = prev.Scale + (next.Scale - prev.Scale) * k;
                        opacity = prev.Opacity + (next.Opacity - prev.Opacity) * k;
                    }
                }
                else if (!string.IsNullOrEmpty(animation.Mode) && !animation.Mode.Equals("none", StringComparison.OrdinalIgnoreCase))
                {
                    var t = (Environment.TickCount64 - started) / 1000.0 * Math.Max(0.01, animation.Speed);
                    var phase = animation.Mode.Equals("blink", StringComparison.OrdinalIgnoreCase)
                        ? (t % 2.0 < 1.0 ? 1.0 : 0.0)
                        : 0.5 + 0.5 * Math.Sin(t * Math.PI * 2.0);
                    opacity = Math.Clamp(animation.Min + (animation.Max - animation.Min) * phase, 0, 1);
                }
            }
            sample.Opacity = opacity;
            scale.ScaleX = scale.ScaleY = sc;
            translate.X = dx * 20;
            translate.Y = dy * 20;
        };
        window.Closed += (_, _) => timer.Stop();
        timer.Start();
        window.ShowDialog();
    }

    private void CustomPartAnimationFields(HudElementDef element)
    {
        var currentPreset = HudAnimationPresets.Match(element.Animation) ?? HudAnimationPresets.Find("none");
        var preset = new ComboBox
        {
            ItemsSource = HudAnimationPresets.All,
            DisplayMemberPath = nameof(HudAnimationPreset.Name),
            SelectedItem = currentPreset,
            Width = 220,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        preset.SelectionChanged += (_, _) =>
        {
            if (preset.SelectedItem is not HudAnimationPreset choice) return;
            var condition = element.Animation?.Condition;
            element.Animation = choice.Create();
            if (element.Animation is not null) element.Animation.Condition = condition;
            MarkDirty();
            if (FindCustomParent(element) is { } parent)
            {
                BuildTree();
                SelectModule(parent.Id);
            }
        };
        AddRow("部件动画预设", preset);

        var mode = new ComboBox
        {
            ItemsSource = new[] { "none", "blink", "pulse" },
            SelectedItem = element.Animation?.Mode ?? "none",
            Width = 180,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        mode.SelectionChanged += (_, _) =>
        {
            if (mode.SelectedItem is not string value) return;
            if (value == "none") element.Animation = null;
            else { element.Animation ??= new HudAnimationSpec(); element.Animation.ClearUnifiedClip(); element.Animation.Mode = value; }
            MarkDirty();
        };
        AddRow("部件动画", mode);
        var anim = element.Animation ?? new HudAnimationSpec();
        NumberField("部件动画速度", anim.Speed, v => { element.Animation ??= new HudAnimationSpec(); element.Animation.ClearUnifiedClip(); element.Animation.Speed = v; MarkDirty(); });
        NumberField("部件最暗", anim.Min, v => { element.Animation ??= new HudAnimationSpec(); element.Animation.ClearUnifiedClip(); element.Animation.Min = Math.Clamp(v, 0, 1); MarkDirty(); });
        NumberField("部件最亮", anim.Max, v => { element.Animation ??= new HudAnimationSpec(); element.Animation.ClearUnifiedClip(); element.Animation.Max = Math.Clamp(v, 0, 1); MarkDirty(); });
        TextField("部件动画条件", anim.Condition ?? "", v =>
        {
            element.Animation ??= new HudAnimationSpec();
            element.Animation.Condition = string.IsNullOrWhiteSpace(v) ? null : v;
            MarkDirty();
        }, mono: true);
        element.Animation ??= new HudAnimationSpec();
        KeyframeEditor(element.Animation);
        AddAnimationPreview(() => element.Animation);
        var timeline = new Button
        {
            Content = "打开动画时间轴（分轨关键帧）…",
            Style = (Style)FindResource("SecondaryButton"),
            Padding = new Thickness(10, 5, 10, 5),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        timeline.Click += (_, _) => OpenElementAnimationTimeline(element);
        AddRow("关键帧时间轴", timeline);
    }

    private void ParamField(HudModuleDef module, string key, string label, double fallback)
    {
        module.Parameters.TryGetValue(key, out var value);
        if (value == 0 && !module.Parameters.ContainsKey(key)) value = fallback;
        NumberField(label, value, v => { module.Parameters[key] = v; MarkDirty(); });
    }

    private void AimFields(HudAimOverride? aim, Action<HudAimOverride?> set)
    {
        var current = aim ?? new HudAimOverride
        {
            Offset = new HudOffset(0, 0),
            Scale = 1.0,
            Visible = true,
        };
        NumberField("瞄准偏移 X", current.Offset?.X ?? 0, v =>
        {
            current.Offset ??= new HudOffset(0, 0);
            current.Offset.X = v;
            set(current);
        });
        NumberField("瞄准偏移 Y", current.Offset?.Y ?? 0, v =>
        {
            current.Offset ??= new HudOffset(0, 0);
            current.Offset.Y = v;
            set(current);
        });
        NumberField("瞄准缩放", current.Scale ?? 1.0, v =>
        {
            current.Scale = v;
            set(current);
        });
        BoolField("瞄准时隐藏", current.Visible == false, v =>
        {
            current.Visible = v ? false : true;
            set(current);
        });
        var clear = new Button { Content = "清除瞄准覆盖", HorizontalAlignment = HorizontalAlignment.Left };
        clear.Click += (_, _) => set(null);
        AddRow("瞄准覆盖", clear);
    }

    /// <summary>
    /// Display-model hand-off for the legacy Aim.Visible=false field: explain how it combines with the
    /// display condition and offer a one-click merge into Visibility.Expression (aim_blend <= 0.5).
    /// The old flag keeps working at runtime; this only unifies the editor authoring model.
    /// </summary>
    private void AimMigrationHint(Func<HudVisibilitySpec?> getVisibility, Action<HudVisibilitySpec?> setVisibility,
        Func<HudAimOverride?> getAim, Action<HudAimOverride?> setAim, Action refresh)
    {
        if (getAim()?.Visible != false) return;
        var hasCondition = !string.IsNullOrWhiteSpace(getVisibility()?.Expression);
        var stack = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
        stack.Children.Add(new TextBlock
        {
            Text = hasCondition
                ? "显示模型：同时设置了显示条件与旧「瞄准时隐藏」。两者都生效（显示条件 AND aim_blend <= 0.5）；建议并入显示条件，统一在一处管理。"
                : "显示模型：旧「瞄准时隐藏」仍在生效（等价 aim_blend <= 0.5）。可一键并入显示条件，统一由显示条件管理；运行结果不变。",
            Foreground = (Brush)FindResource("WarningBrush"), TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 6),
        });
        var merge = new Button
        {
            Content = "把「瞄准时隐藏」并入显示条件",
            HorizontalAlignment = HorizontalAlignment.Left,
            ToolTip = "Visibility.Expression := (旧显示条件) && (aim_blend <= 0.5)；保留 Aim 的偏移/缩放，仅取消旧的隐藏开关。",
        };
        merge.Click += (_, _) =>
        {
            var visibility = getVisibility();
            var old = visibility?.Expression?.Trim() ?? "";
            var expression = string.IsNullOrWhiteSpace(old) ? "aim_blend <= 0.5" : $"({old}) && (aim_blend <= 0.5)";
            setVisibility(new HudVisibilitySpec { Expression = expression, Default = visibility?.Default ?? true });
            var aim = getAim();
            if (aim is not null)
            {
                aim.Visible = true;
                setAim(aim);
            }
            MarkDirty();
            refresh();
        };
        stack.Children.Add(merge);
        AddRow("显示模型", stack);
    }

    private void BoolField(string label, bool value, Action<bool> apply)
    {
        var box = new CheckBox { IsChecked = value, VerticalAlignment = VerticalAlignment.Center };
        box.Checked += (_, _) => apply(true);
        box.Unchecked += (_, _) => apply(false);
        AddRow(label, box);
    }

    private void TextField(string label, string value, Action<string> apply, bool mono = false)
    {
        if (IsExpressionFieldLabel(label))
        {
            AddExpressionButton(label, value, label.Contains("动画条件", StringComparison.Ordinal)
                ? ExpressionContext.Animation : ExpressionContext.General, apply, mono);
            return;
        }
        var box = new TextBox
        {
            Text = value,
            Width = 360,
            HorizontalAlignment = HorizontalAlignment.Left,
            FontFamily = mono ? (FontFamily)FindResource("MonoFontFamily") : (FontFamily)FindResource("UiFontFamily"),
        };
        box.LostFocus += (_, _) => apply(box.Text);
        AddRow(label, box);
    }

    private void VisibilityField(HudVisibilitySpec? value, Action<HudVisibilitySpec?> apply)
    {
        var button = MakeExpressionButton(value?.Expression ?? "", "显示条件", ExpressionContext.Visibility, mono: true);
        button.Click += (_, _) =>
        {
            var dialog = new ExpressionEditorWindow("显示条件", value?.Expression ?? "", _set.BaseDirectory,
                ExpressionContext.Visibility) { Owner = Window.GetWindow(this) ?? this };
            if (dialog.ShowDialog() != true) return;
            var expression = dialog.Expression;
            apply(string.IsNullOrWhiteSpace(expression)
                ? null
                : new HudVisibilitySpec { Expression = expression, Default = value?.Default ?? true });
            button.Content = ExpressionButtonText(expression);
            button.ToolTip = "点击打开表达式编辑器（支持粘贴、变量/函数、模板、试算）\n" + (string.IsNullOrWhiteSpace(expression) ? "（空）" : expression);
        };
        AddExpressionRow("显示条件", button);
    }

    private static bool IsExpressionFieldLabel(string label) =>
        label.Contains("表达式", StringComparison.Ordinal)
        || label.Contains("显示公式", StringComparison.Ordinal)
        || label.Contains("动画条件", StringComparison.Ordinal);

    private static string DescribeExpression(string? expression)
    {
        if (string.IsNullOrWhiteSpace(expression)) return "ƒx  （空）点击编辑…";
        var one = string.Join(" ", expression.Split(new[] { '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries)).Trim();
        if (one.Length > 44) one = one[..43] + "…";
        return "ƒx  " + one;
    }

    private static TextBlock ExpressionButtonText(string? expression) => new()
    {
        Text = DescribeExpression(expression),
        TextTrimming = TextTrimming.CharacterEllipsis,
        TextWrapping = TextWrapping.NoWrap,
        VerticalAlignment = VerticalAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Left,
    };

    private Button MakeExpressionButton(string expression, string label, ExpressionContext context, bool mono)
    {
        var button = new Button
        {
            Content = ExpressionButtonText(expression),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            MinWidth = 0,
            MaxWidth = 360,
            Height = 30,
            Padding = new Thickness(10, 4, 10, 4),
            Style = (Style)FindResource("SecondaryButton"),
            FontFamily = (FontFamily)FindResource(mono ? "MonoFontFamily" : "UiFontFamily"),
            FontSize = 12,
            ToolTip = "点击打开表达式编辑器（支持粘贴、变量/函数、模板、试算）\n" + (string.IsNullOrWhiteSpace(expression) ? "（空）" : expression),
        };
        return button;
    }

    private void AddExpressionButton(string label, string value, ExpressionContext context, Action<string> apply, bool mono)
    {
        var button = MakeExpressionButton(value, label, context, mono);
        button.Click += (_, _) =>
        {
            var dialog = new ExpressionEditorWindow(label, value, _set.BaseDirectory, context) { Owner = Window.GetWindow(this) ?? this };
            if (dialog.ShowDialog() != true) return;
            value = dialog.Expression;
            apply(value);
            button.Content = ExpressionButtonText(value);
            button.ToolTip = "点击打开表达式编辑器（支持粘贴、变量/函数、模板、试算）\n" + (string.IsNullOrWhiteSpace(value) ? "（空）" : value);
        };
        AddExpressionRow(label, button);
    }

    private void AddExpressionRow(string label, Button button)
    {
        var stack = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
        stack.Children.Add(new TextBlock
        {
            Text = label, Foreground = (Brush)FindResource("TextSecondaryBrush"), FontSize = 11.5,
            Margin = new Thickness(0, 0, 0, 4),
        });
        button.HorizontalAlignment = HorizontalAlignment.Stretch;
        button.MinWidth = 0;
        button.MaxWidth = 460;
        stack.Children.Add(button);
        InspectorBody.Children.Add(stack);
    }

    private void ReadOnlyLine(string label, string value) => AddRow(label, new TextBlock { Text = value, VerticalAlignment = VerticalAlignment.Center });
    private void Line(string label, string value) => ReadOnlyLine(label, value);

    private void AddRow(string label, FrameworkElement control)
    {
        var row = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var l = new TextBlock { Text = label, Foreground = (Brush)FindResource("TextSecondaryBrush"), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(control, 1);
        row.Children.Add(l);
        row.Children.Add(control);
        InspectorBody.Children.Add(row);
    }

    private string FindGroupId(HudGroupDef group)
    {
        foreach (var (id, value) in _set.Layout.Groups) if (ReferenceEquals(value, group)) return id;
        return "";
    }

    private static (string Group, string Region) SplitGroupId(string? group)
    {
        if (string.IsNullOrWhiteSpace(group)) return ("", "");
        var dot = group.IndexOf('.');
        return dot > 0 ? (group[..dot], group[(dot + 1)..]) : (group, "");
    }

    private HudModuleDef? ModuleOfElement(HudElementDef element) =>
        _set.Layout.Modules.Values.FirstOrDefault(m => m.Elements.Values.Any(e => ReferenceEquals(e, element)));

    private (HudModuleDef? Module, HudElementDef? Element, string? SlotId) ParentOfSlot(HudSlotDef slot)
    {
        foreach (var module in _set.Layout.Modules.Values)
        {
            foreach (var (slotId, value) in module.Slots)
                if (ReferenceEquals(value, slot)) return (module, null, slotId);
            foreach (var element in module.Elements.Values)
            foreach (var (slotId, value) in element.Slots)
                if (ReferenceEquals(value, slot)) return (module, element, slotId);
        }
        return (null, null, null);
    }

    /// <summary>Update the fixed inspector breadcrumb to reflect the current selection.</summary>
    private void UpdateSelectionBreadcrumb(object? model)
    {
        if (SelectionBreadcrumb is null) return;
        string? groupId = null, regionId = null, moduleId = null, elementId = null, slotId = null;
        switch (model)
        {
            case HudGroupDef group:
                groupId = FindGroupId(group);
                break;
            case HudRegionDef region:
                if (FindRegionIds(region) is { } regionIds)
                {
                    groupId = regionIds.Group;
                    regionId = regionIds.Region;
                }
                break;
            case HudModuleDef module:
                (groupId, regionId) = SplitGroupId(module.Group);
                moduleId = module.Id;
                break;
            case HudElementDef element:
                var elementModule = ModuleOfElement(element);
                if (elementModule is not null)
                {
                    (groupId, regionId) = SplitGroupId(elementModule.Group);
                    moduleId = elementModule.Id;
                }
                elementId = element.Id;
                break;
            case HudSlotDef slot:
                var parent = ParentOfSlot(slot);
                if (parent.Module is not null)
                {
                    (groupId, regionId) = SplitGroupId(parent.Module.Group);
                    moduleId = parent.Module.Id;
                }
                elementId = parent.Element?.Id;
                slotId = parent.SlotId;
                break;
        }
        var parts = new List<string>();
        if (!string.IsNullOrEmpty(groupId))
        {
            parts.Add("区块 · " + GroupName(groupId));
            if (!string.IsNullOrEmpty(regionId)) parts.Add("区域 · " + RegionName(regionId));
            if (!string.IsNullOrEmpty(moduleId)) parts.Add("模块 · " + ModuleName(moduleId));
            if (!string.IsNullOrEmpty(elementId)) parts.Add("元素 · " + ElementName(elementId));
            if (!string.IsNullOrEmpty(slotId)) parts.Add("槽位 · " + SlotName(slotId));
        }
        SelectionBreadcrumb.Text = parts.Count == 0 ? "未选择节点" : string.Join("  ›  ", parts);
    }

    private static string GroupName(string id) => id switch { "top" => "上方", "middle" => "中央", "bottom" => "下方", _ => id };
    private static string RegionName(string id) => id switch { "left" => "左", "center" => "中", "right" => "右", _ => id };

    private static string ModuleName(string id) =>
        HudAnimationModuleRegistry.TryGet(id, out var definition) ? definition.DisplayName : id;

    private static string ElementName(string id) => id switch
    {
        "g" => "G 值", "aoa" => "AOA", "fuel" => "燃油", "alt" => "高度",
        "accel" => "加速度", "climbRate" => "升降速度", _ => id,
    };

    private static string SlotName(string id) => id switch
    {
        "value" => "显示值", "min" => "最小值", "max" => "最大值", "tick" => "刻度",
        "currentMark" => "当前标记", "targetMark" => "目标标记", "overspeed" => "超速",
        "radarAlt" => "雷达高度", "gWarn" => "G 警告", "gDanger" => "G 危险",
        "fuelWarn" => "燃油警告", "fuelDanger" => "燃油危险", "terrain" => "地形告警", "text" => "文字",
        _ => id,
    };
}
