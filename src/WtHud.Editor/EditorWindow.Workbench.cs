// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WtHud.Customization;
using WtHud.Engine;

namespace WtHud.UI.EditorWpf;

/// <summary>
/// Single-window workbench pieces: 3-pane shell, HUD preview via the runtime preview command,
/// bottom validation/problem panel, tree filter, and the lightweight EditorDocument
/// (snapshot-based undo/redo + unsaved preview).
/// </summary>
public sealed partial class EditorWindow
{
    private sealed class DocumentSnapshot
    {
        public HudLayoutFile Layout { get; set; } = new();
        public HudTextFile Text { get; set; } = new();
        public HudThemeFile Theme { get; set; } = new();
        public HudColorFile Color { get; set; } = new();
    }

    private readonly ObservableCollection<string> _problems = new();
    private readonly List<string> _undoStack = new();
    private readonly List<string> _redoStack = new();
    private DispatcherTimer? _previewTimer;
    /// <summary>Timeline playhead time passed to the preview child process as WT_PREVIEW_ANIM_TIME; null = default.</summary>
    private double? _previewAnimationTime;
    private string _lastSnapshot = "";
    private bool _previewNeedsRefresh;
    private bool _restoring;

    private sealed record PreviewOption(string Key, string Label)
    {
        public override string ToString() => Label;
    }

    private bool _suppressPreviewOption;

    private void InitPreviewControls()
    {
        if (PreviewScenarioBox is null || PreviewSizeBox is null) return;
        _suppressPreviewOption = true;
        PreviewScenarioBox.DisplayMemberPath = "Label";
        PreviewScenarioBox.SelectedValuePath = "Key";
        PreviewScenarioBox.ItemsSource = new[]
        {
            new PreviewOption("est", "默认（巡航）"),
            new PreviewOption("aim", "瞄准（Aim）"),
            new PreviewOption("splash", "击落播报（Splash）"),
            new PreviewOption("warnings", "告警（Warnings）"),
            new PreviewOption("gear", "起落架（Gear）"),
            new PreviewOption("cfg", "构型（Cfg）"),
            new PreviewOption("all", "全场景（All）"),
            new PreviewOption("bingo", "低油量（Bingo）"),
        };
        PreviewScenarioBox.SelectedValue = "est";
        PreviewSizeBox.ItemsSource = new[] { "1280x720", "1920x1080", "2560x1440", "3440x1440" };
        PreviewSizeBox.SelectedItem = "1280x720";
        if (PreviewFixtureBox is not null)
        {
            PreviewFixtureBox.DisplayMemberPath = "Label";
            PreviewFixtureBox.SelectedValuePath = "Key";
            PreviewFixtureBox.ItemsSource = new[]
            {
                new PreviewOption("full", "full · 完整双源"),
                new PreviewOption("modern", "modern · 现代喷气"),
                new PreviewOption("default", "default · 保留旧预览数值"),
            };
            PreviewFixtureBox.SelectedValue = "full";
        }
        _suppressPreviewOption = false;
    }

    private void OnPreviewOptionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressPreviewOption) return;
        if (!ReferenceEquals(e.Source, PreviewScenarioBox) && !ReferenceEquals(e.Source, PreviewSizeBox)
            && !ReferenceEquals(e.Source, PreviewFixtureBox)) return;
        SchedulePreviewRefresh();
    }

    private void SetPreviewScenario(string key)
    {
        if (PreviewScenarioBox is null) return;
        _suppressPreviewOption = true;
        PreviewScenarioBox.SelectedValue = key;
        _suppressPreviewOption = false;
        SchedulePreviewRefresh();
    }

    private void InitWorkbench()
    {
        ProblemsList.ItemsSource = _problems;
        DirtyText.Text = "● 未修改";
        DirtyText.Foreground = (System.Windows.Media.Brush)FindResource("TextMutedBrush");
        _lastSnapshot = CaptureSnapshot();
        InitPreviewControls();
        _previewTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        _previewTimer.Tick += (_, _) =>
        {
            _previewTimer.Stop();
            CommitPendingThemeUi();
            if (WorkspaceTabs.SelectedIndex == 0)
            {
                _previewNeedsRefresh = false;
                if (_activeTimeline is not null) RequestTimelinePreviewAsync();
                else RefreshPreview(useUnsaved: _dirty);
            }
            else
            {
                _previewNeedsRefresh = true;
            }
        };
        Loaded += (_, _) =>
        {
            if (PreviewImage.Source is null) RefreshPreview();
        };
        InitProject();
        UpdateUndoButtons();
    }

    private void SetProblems(IEnumerable<string> messages)
    {
        _problems.Clear();
        foreach (var message in messages)
            if (!string.IsNullOrWhiteSpace(message)) _problems.Add(message);
    }

    private void OnWorkspaceTabChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.Source, WorkspaceTabs) || InspectorPanel is null) return;
        var index = WorkspaceTabs.SelectedIndex;
        if (index != 0) DismissTimelineForNavigation();
        var inspect = index is 0 or 1;
        // Preview and canvas keep the Inspector; tool tabs bring their own content.
        InspectorPanel.Visibility = inspect ? Visibility.Visible : Visibility.Collapsed;
        InspectorSplitter.Visibility = inspect ? Visibility.Visible : Visibility.Collapsed;
        InspectorColumn.Width = inspect ? new GridLength(320) : new GridLength(0);
        InspectorColumn.MinWidth = inspect ? 260 : 0;
        InspectorColumn.MaxWidth = inspect ? 520 : 0;
        switch (index)
        {
            case 0:
                if (PreviewImage.Source is null || _previewNeedsRefresh)
                {
                    _previewNeedsRefresh = false;
                    RefreshPreview(useUnsaved: _dirty);
                }
                break;
            case 1: RefreshCanvasData(useUnsaved: _dirty); break;
            case 2: EnsureRuntimeSettingsHost(); break;
            case 3:
                if (EngineUnitsHost.Content is null) EngineUnitsHost.Content = BuildEngineUnitsView();
                break;
            case 4:
                if (MfdPagesHost.Content is null) OnMfdPages(this, new RoutedEventArgs());
                break;
            case 5:
                if (VariablesHost.Content is null) VariablesHost.Content = BuildVariablesView();
                else _variableUsageRefresh?.Invoke();
                break;
            case 6:
                if (EngineFeaturesHost.Content is null) EngineFeaturesHost.Content = BuildEngineFeaturesView();
                break;
            case 7:
                if (FieldsHost.Content is null) FieldsHost.Content = BuildTelemetryFieldsView();
                break;
        }
        if (!_restoringProject) SaveProjectState();
    }

    private void OnRefreshPreview(object sender, RoutedEventArgs e)
    {
        CommitPendingThemeUi();
        RefreshPreview(useUnsaved: _dirty);
    }

    private void OnTreeSearchChanged(object sender, TextChangedEventArgs e)
    {
        if (TreeSearchHint is not null)
            TreeSearchHint.Visibility = string.IsNullOrEmpty(TreeSearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        ApplyTreeFilter();
    }

    private void ApplyTreeFilter()
    {
        if (TreeSearchBox is null) return;
        var query = TreeSearchBox.Text.Trim();
        Visit(Tree.Items, query);

        bool Visit(ItemCollection items, string q)
        {
            var any = false;
            foreach (TreeViewItem item in items)
            {
                var child = Visit(item.Items, q);
                var self = q.Length == 0
                    || (item.Header?.ToString()?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false);
                item.Visibility = self || child ? Visibility.Visible : Visibility.Collapsed;
                if (q.Length > 0 && (self || child)) item.IsExpanded = true;
                any |= self || child;
            }
            return any;
        }
    }

    private void OnValidate(object sender, RoutedEventArgs e)
    {
        var errors = CollectProjectProblems();
        SetProblems(errors);
        StatusText.Text = errors.Count == 0
            ? "校验通过：项目文件 / 布局 / 变量 / MFD 页面 / 单元 / 功能包无错误"
            : $"校验发现 {errors.Count} 个问题，见底部问题面板";
    }

    // ---- lightweight EditorDocument: snapshot undo/redo -------------------------------------

    private string CaptureSnapshot() =>
        JsonSerializer.Serialize(new DocumentSnapshot
        {
            Layout = _set.Layout,
            Text = _set.Text,
            Theme = _set.Theme,
            Color = _set.Color,
        }, HudCustomizationLoader.JsonOptions);

    private void RecordUndoSnapshot()
    {
        if (_restoring) return;
        var current = CaptureSnapshot();
        if (string.IsNullOrEmpty(_lastSnapshot))
        {
            _lastSnapshot = current;
            return;
        }
        if (current == _lastSnapshot) return;
        _undoStack.Add(_lastSnapshot);
        if (_undoStack.Count > 50) _undoStack.RemoveAt(0);
        _redoStack.Clear();
        _lastSnapshot = current;
        UpdateUndoButtons();
    }

    private void UpdateUndoButtons()
    {
        if (UndoButton is not null) UndoButton.IsEnabled = _undoStack.Count > 0;
        if (RedoButton is not null) RedoButton.IsEnabled = _redoStack.Count > 0;
    }

    private void SchedulePreviewRefresh()
    {
        if (_previewTimer is null) return;
        _previewNeedsRefresh = true;
        _previewTimer.Stop();
        _previewTimer.Start();
    }

    private void OnUndo(object sender, RoutedEventArgs e) => Undo();
    private void OnRedo(object sender, RoutedEventArgs e) => Redo();

    private void Undo()
    {
        DismissTimelineForNavigation();
        if (_undoStack.Count == 0) return;
        var snapshot = _undoStack[^1];
        _undoStack.RemoveAt(_undoStack.Count - 1);
        _redoStack.Add(CaptureSnapshot());
        RestoreSnapshot(snapshot, "已撤销");
    }

    private void Redo()
    {
        DismissTimelineForNavigation();
        if (_redoStack.Count == 0) return;
        var snapshot = _redoStack[^1];
        _redoStack.RemoveAt(_redoStack.Count - 1);
        _undoStack.Add(CaptureSnapshot());
        RestoreSnapshot(snapshot, "已重做");
    }

    private void RestoreSnapshot(string json, string status)
    {
        DocumentSnapshot? snapshot;
        try
        {
            snapshot = JsonSerializer.Deserialize<DocumentSnapshot>(json, HudCustomizationLoader.JsonOptions);
        }
        catch (Exception ex)
        {
            SetProblems(new[] { "撤销/重做失败：" + ex.Message });
            return;
        }
        if (snapshot is null) return;

        _restoring = true;
        try
        {
            _set.Layout = snapshot.Layout;
            _set.Text = snapshot.Text;
            _set.Theme = snapshot.Theme;
            _set.Color = snapshot.Color;
            _set.EffectiveLayout = _set.BuildEffectiveLayout(null);
            _canvasBoxes.Clear();
            BuildTree();
            InitInlineTabs();
            InspectorBody.Children.Clear();
            InspectorTitle.Text = "选择一个节点";
            UpdateSelectionBreadcrumb(null);
            _lastSnapshot = json;
            _dirty = true;
            DirtyText.Text = "● 已修改";
            DirtyText.Foreground = (System.Windows.Media.Brush)FindResource("WarningBrush");
            StatusText.Text = status;
            SetProblems(Array.Empty<string>());
            if (WorkspaceTabs.SelectedIndex == 1) RefreshCanvasData(useUnsaved: true);
            SchedulePreviewRefresh();
        }
        finally
        {
            _restoring = false;
            UpdateUndoButtons();
        }
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) == 0) return;
        if (Keyboard.FocusedElement is TextBox) return;
        if (e.Key == Key.Z)
        {
            Undo();
            e.Handled = true;
        }
        else if (e.Key == Key.Y)
        {
            Redo();
            e.Handled = true;
        }
    }

    // ---- HUD preview -----------------------------------------------------------------------

    private sealed record PreviewJob(
        string Exe, string Png, string? TempDataDir, string DataDir,
        int Width, int Height, string Scenario, string FixtureKey,
        double? AnimTime, string? AnimState, string? VarOverrides, bool UseUnsaved, string SizeText, string ScenarioLabel);

    private readonly record struct PreviewOutcome(bool Ok, bool TimedOut, string Error, string? StateReport = null);
    private readonly record struct PreviewRequest(double? AnimTime, bool UseUnsaved);

    private int _previewGeneration;
    private bool _timelinePreviewBusy;
    private PreviewRequest? _timelinePreviewPending;
    /// <summary>Timeline state preview override ("@default" or a state id); null outside the timeline.</summary>
    private string? _previewAnimationState;
    /// <summary>Timeline preview variable overrides ("name=value;..."); null outside the timeline / default.</summary>
    private string? _previewVariableOverrides;

    /// <summary>UI-thread preparation of a preview job (snapshotting unsaved data to a temp dir).</summary>
    private PreviewJob? BuildPreviewJob(bool useUnsaved, double? animTime, bool showPlaceholder)
    {
        var exe = FindRuntimeExe();
        if (exe is null)
        {
            PreviewPlaceholder.Text = "未找到 WtHud.exe，无法生成预览。\n发布目录应与编辑器放在同一文件夹；开发环境请先构建 WarThunderHud。";
            PreviewPlaceholder.Visibility = Visibility.Visible;
            SetProblems(new[] { "预览不可用：未找到 WtHud.exe" });
            return null;
        }

        var png = Path.Combine(Path.GetTempPath(), "wthud-editor-preview-" + Guid.NewGuid().ToString("N") + ".png");
        string? tempDataDir = null;
        try
        {
            // Use the directory of the currently opened set (honors --dir / opened project copies),
            // not the global active data directory. Otherwise a clean preview of a --dir project
            // (e.g. tutorial/demo copies) renders the active HUD instead of the project being edited.
            var previewDataDir = _set.BaseDirectory;
            if (useUnsaved)
            {
                tempDataDir = Path.Combine(Path.GetTempPath(), "wthud-editor-data-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(tempDataDir);
                // Copy config/extras; unsaved layout is written in the same format as the saved project
                // (1.0 three files in project mode, old hud-*.json in legacy mode) so preview uses the
                // same renderer path as the saved HUD.
                foreach (var file in Directory.GetFiles(previewDataDir))
                {
                    var name = Path.GetFileName(file);
                    var ext = Path.GetExtension(name).ToLowerInvariant();
                    if (ext is ".json" or ".hudlayout" or ".hudmodules" or ".hudcolor")
                        File.Copy(file, Path.Combine(tempDataDir, name), overwrite: true);
                }
                foreach (var (relative, content) in HudProjectStore.CollectExtraFiles(previewDataDir))
                {
                    var target = Path.Combine(tempDataDir, relative);
                    var dir = Path.GetDirectoryName(target);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    File.WriteAllText(target, content);
                }
                // Workbench telemetry fixtures (raw /state + /indicators samples) must follow the
                // temporary data dir so the preview process can resolve them.
                var fixtureDir = Path.Combine(previewDataDir, "telemetry-fixtures");
                if (Directory.Exists(fixtureDir))
                {
                    var targetFixtureDir = Path.Combine(tempDataDir, "telemetry-fixtures");
                    Directory.CreateDirectory(targetFixtureDir);
                    foreach (var fixtureFile in Directory.GetFiles(fixtureDir, "*.json"))
                        File.Copy(fixtureFile, Path.Combine(targetFixtureDir, Path.GetFileName(fixtureFile)), overwrite: true);
                }
                if (_set.ProjectMode)
                {
                    HudProjectStore.Save(HudProjectBridge.ProjectFromSet(_set), tempDataDir);
                }
                else
                {
                    File.WriteAllText(Path.Combine(tempDataDir, HudCustomizationLoader.LayoutFileName),
                        JsonSerializer.Serialize(_set.Layout, HudCustomizationLoader.JsonOptions));
                    File.WriteAllText(Path.Combine(tempDataDir, HudCustomizationLoader.TextFileName),
                        JsonSerializer.Serialize(_set.Text, HudCustomizationLoader.JsonOptions));
                    File.WriteAllText(Path.Combine(tempDataDir, HudCustomizationLoader.ThemeFileName),
                        JsonSerializer.Serialize(_set.Theme, HudCustomizationLoader.JsonOptions));
                    File.WriteAllText(Path.Combine(tempDataDir, HudCustomizationLoader.ColorFileName),
                        JsonSerializer.Serialize(_set.Color, HudCustomizationLoader.JsonOptions));
                }
                previewDataDir = tempDataDir;
            }

            // Keep the last rendered frame visible while a newer one is generated asynchronously.
            if (showPlaceholder || PreviewImage.Source is null)
            {
                PreviewPlaceholder.Text = "正在生成预览…";
                PreviewPlaceholder.Visibility = Visibility.Visible;
            }
            var sizeText = (PreviewSizeBox?.SelectedItem as string) ?? "1280x720";
            var parts = sizeText.Split('x', StringSplitOptions.RemoveEmptyEntries);
            var width = parts.Length == 2 && int.TryParse(parts[0], out var wv) ? wv : 1280;
            var height = parts.Length == 2 && int.TryParse(parts[1], out var hv) ? hv : 720;
            var scenario = (PreviewScenarioBox?.SelectedValue as string) ?? "est";
            var fixtureKey = (PreviewFixtureBox?.SelectedValue as string) ?? "full";
            var scenarioLabel = (PreviewScenarioBox?.SelectedItem as PreviewOption)?.Label ?? "默认";
            return new PreviewJob(exe, png, tempDataDir, previewDataDir, width, height,
                scenario, fixtureKey, animTime, _previewAnimationState, _previewVariableOverrides, useUnsaved, sizeText, scenarioLabel);
        }
        catch (Exception ex)
        {
            CleanupPreviewJob(png, tempDataDir);
            PreviewPlaceholder.Text = "预览失败：" + ex.Message;
            PreviewPlaceholder.Visibility = Visibility.Visible;
            SetProblems(new[] { "预览异常：" + ex.Message });
            return null;
        }
    }

    /// <summary>Background-safe preview execution (no WPF object access).</summary>
    private static PreviewOutcome RunPreviewJob(PreviewJob job)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = job.Exe,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(job.Exe) ?? AppContext.BaseDirectory,
            };
            psi.ArgumentList.Add("preview");
            psi.ArgumentList.Add(job.Png);
            psi.ArgumentList.Add(job.Width.ToString(System.Globalization.CultureInfo.InvariantCulture));
            psi.ArgumentList.Add(job.Height.ToString(System.Globalization.CultureInfo.InvariantCulture));
            psi.ArgumentList.Add(job.Scenario);
            psi.Environment["WTHUD_DATA_DIR"] = job.DataDir;
            psi.Environment["WT_PREVIEW_FIXTURE"] = job.FixtureKey;
            psi.Environment.Remove("WT_PREVIEW_ANIM_TIME");
            if (job.AnimTime is { } previewAnimTime)
                psi.Environment["WT_PREVIEW_ANIM_TIME"] =
                    previewAnimTime.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            psi.Environment.Remove("WT_PREVIEW_ANIM_STATE");
            if (!string.IsNullOrWhiteSpace(job.AnimState))
                psi.Environment["WT_PREVIEW_ANIM_STATE"] = job.AnimState;
            psi.Environment.Remove("WT_PREVIEW_VAR_OVERRIDES");
            if (!string.IsNullOrWhiteSpace(job.VarOverrides))
                psi.Environment["WT_PREVIEW_VAR_OVERRIDES"] = job.VarOverrides;
            psi.Environment.Remove("WT_PREVIEW_ANIM_REPORT");
            if (job.AnimTime is not null)
                psi.Environment["WT_PREVIEW_ANIM_REPORT"] = "1";
            using var process = Process.Start(psi);
            if (process is null) return new PreviewOutcome(false, false, "无法启动 WtHud.exe");
            var stdout = process.StandardOutput.ReadToEnd();
            var stderr = process.StandardError.ReadToEnd();
            if (!process.WaitForExit(15000))
            {
                try { process.Kill(true); } catch { }
                return new PreviewOutcome(false, true, "");
            }
            if (process.ExitCode != 0 || !File.Exists(job.Png))
            {
                var detail = string.IsNullOrWhiteSpace(stderr) ? stdout : stderr;
                return new PreviewOutcome(false, false, detail.Trim());
            }
            var stateNames = new List<string>();
            foreach (var line in stderr.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!line.StartsWith("ANIMSTATE\t", StringComparison.Ordinal)) continue;
                var parts = line.Split('\t');
                if (parts.Length >= 3 && !string.IsNullOrWhiteSpace(parts[2]) && !stateNames.Contains(parts[2]))
                    stateNames.Add(parts[2]);
            }
            return new PreviewOutcome(true, false, "", stateNames.Count == 0 ? "" : string.Join(" / ", stateNames));
        }
        catch (Exception ex)
        {
            return new PreviewOutcome(false, false, ex.Message);
        }
    }

    private void ApplyPreviewOutcome(PreviewJob job, PreviewOutcome outcome)
    {
        try
        {
            if (!outcome.Ok)
            {
                if (outcome.TimedOut)
                {
                    PreviewPlaceholder.Text = "预览超时（15 秒）";
                    SetProblems(new[] { "预览失败：WtHud.exe preview 超时" });
                }
                else
                {
                    var detail = string.IsNullOrWhiteSpace(outcome.Error) ? "未知错误" : outcome.Error;
                    PreviewPlaceholder.Text = "预览失败：" + detail;
                    SetProblems(new[] { "预览失败：" + detail });
                }
                PreviewPlaceholder.Visibility = Visibility.Visible;
                return;
            }
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.UriSource = new Uri(job.Png);
            bitmap.EndInit();
            bitmap.Freeze();
            PreviewImage.Source = bitmap;
            PreviewPlaceholder.Visibility = Visibility.Collapsed;
            SetProblems(Array.Empty<string>());
            StatusText.Text = "预览已刷新（" + (job.UseUnsaved ? "未保存编辑" : "已保存配置") + " · " + job.ScenarioLabel + " · " + job.SizeText + "）";
            _activeTimeline?.NotifyPreviewFrameApplied(outcome.StateReport);
        }
        catch (Exception ex)
        {
            PreviewPlaceholder.Text = "预览失败：" + ex.Message;
            PreviewPlaceholder.Visibility = Visibility.Visible;
            SetProblems(new[] { "预览异常：" + ex.Message });
        }
    }

    private static void CleanupPreviewJob(string png, string? tempDataDir)
    {
        try { if (File.Exists(png)) File.Delete(png); } catch { }
        if (tempDataDir is not null)
        {
            try { Directory.Delete(tempDataDir, recursive: true); } catch { }
        }
    }

    private static void CleanupPreviewJob(PreviewJob job) => CleanupPreviewJob(job.Png, job.TempDataDir);

    /// <summary>Synchronous preview for manual refresh and non-timeline edits (kept behavior).</summary>
    private void RefreshPreview(bool useUnsaved = false)
    {
        _previewGeneration++;
        _timelinePreviewPending = null;
        var job = BuildPreviewJob(useUnsaved, _previewAnimationTime, showPlaceholder: true);
        if (job is null) return;
        try
        {
            ApplyPreviewOutcome(job, RunPreviewJob(job));
        }
        finally
        {
            CleanupPreviewJob(job);
        }
    }

    /// <summary>
    /// Asynchronous, coalesced preview for timeline scrubbing/playback: the WPF UI thread and the
    /// timeline playhead stay responsive while one preview subprocess runs; requests arriving while
    /// it runs are collapsed to the newest playhead. Results from a superseded generation are ignored.
    /// </summary>
    private async void RequestTimelinePreviewAsync()
    {
        if (_activeTimeline is null) return;
        _timelinePreviewPending = new PreviewRequest(_previewAnimationTime, _dirty);
        if (_timelinePreviewBusy) return;
        _timelinePreviewBusy = true;
        try
        {
            while (_activeTimeline is not null && _timelinePreviewPending is { } request)
            {
                _timelinePreviewPending = null;
                var generation = _previewGeneration;
                var job = BuildPreviewJob(request.UseUnsaved, request.AnimTime, showPlaceholder: false);
                if (job is null) break;
                var sw = Stopwatch.StartNew();
                var outcome = await Task.Run(() => RunPreviewJob(job));
                sw.Stop();
                var elapsedMs = Math.Max(1, sw.ElapsedMilliseconds);
                try
                {
                    if (generation == _previewGeneration && _activeTimeline is not null)
                        ApplyPreviewOutcome(job, outcome);
                }
                finally
                {
                    CleanupPreviewJob(job);
                }

                // Aggressive frame skipping during playback: main preview is intentionally allowed
                // only a fraction of wall time (coins ~60% of the last preview cost). While skipping,
                // incoming playhead requests coalesce to the newest one; resolution stays whatever
                // the user selected. Pausing/scrubbing leaves this branch immediately, so the exact
                // playhead frame is fetched right away. Lower preview resolutions shorten `elapsedMs`
                // and therefore yield more preview frames (user's manual lever).
                if (_activeTimeline?.IsPlaying == true)
                {
                    var cooldownMs = (int)Math.Clamp(elapsedMs * 0.6, 150, 1500);
                    var until = Environment.TickCount64 + cooldownMs;
                    while (_activeTimeline?.IsPlaying == true && Environment.TickCount64 < until)
                        await Task.Delay(30);
                }
            }
        }
        catch (Exception ex)
        {
            if (_activeTimeline is not null)
            {
                PreviewPlaceholder.Text = "预览异常：" + ex.Message;
                PreviewPlaceholder.Visibility = Visibility.Visible;
                SetProblems(new[] { "预览异常：" + ex.Message });
            }
        }
        finally
        {
            _timelinePreviewBusy = false;
        }
    }

    private static string? FindRuntimeExe()
    {
        var baseDir = AppContext.BaseDirectory;
        var candidates = new[]
        {
            Path.Combine(baseDir, "WtHud.exe"),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "WarThunderHud", "bin", "Release", "net8.0-windows", "WtHud.exe")),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "WarThunderHud", "bin", "Debug", "net8.0-windows", "WtHud.exe")),
        };
        return candidates.FirstOrDefault(File.Exists);
    }
}
