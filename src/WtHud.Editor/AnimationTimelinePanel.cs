// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using WtHud.Customization;
using WtHud.Engine;

namespace WtHud.UI.EditorWpf;

/// <summary>
/// v1.0.3 PR/AE-style animation timeline. Edits the shared HudAnimationSpec (per-property tracks)
/// for a module or custom-module element; the real 1.0 preview is driven at the playhead through
/// WT_PREVIEW_ANIM_TIME. Old Inspector controls stay available and write the same model.
/// </summary>
internal sealed class AnimationTimelinePanel : UserControl
{
    private static readonly (string Channel, string Label, double Min, double Max, string Hint)[] Channels =
    {
        ("opacity", "不透明度", 0.0, 1.0, "0..1"),
        ("offsetX", "X 偏移", -10.0, 10.0, "度"),
        ("offsetY", "Y 偏移", -10.0, 10.0, "度"),
        ("scale", "缩放", 0.5, 1.5, "倍率"),
    };

    private static readonly string[] EasingOptions =
        { "linear", "hold", "easeIn", "easeOut", "easeInOut", "sineIn", "sineOut", "sineInOut" };

    private sealed record PresetChoice(string Label, HudAnimationPreset? Preset)
    {
        public override string ToString() => Label;
    }

    // v1.0.3 theme sweep: timeline dock/canvas use the main workbench blue palette.
    private static readonly Brush Bg = Brush(0x0A, 0x2E, 0x63);
    private static readonly Brush Panel = Brush(0x0B, 0x34, 0x6B);
    private static readonly Brush PanelAlt = Brush(0x08, 0x29, 0x58);
    private static readonly Brush Input = Brush(0x08, 0x29, 0x58);
    private static readonly Brush Border = Brush(0x2A, 0x62, 0x99);
    private static readonly Brush Text = Brush(0xF5, 0xFB, 0xFF);
    private static readonly Brush Muted = Brush(0x8F, 0xB9, 0xE0);
    private static readonly Brush Accent = Brush(0x8D, 0xEB, 0xFF);
    private static readonly Brush Gold = Brush(0xFF, 0xD1, 0x66);
    private static readonly Brush Green = Brush(0x7C, 0xE3, 0x8B);
    private static readonly Brush Red = Brush(0xFF, 0x6B, 0x6B);

    private static Brush Brush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private readonly EditorWindow _owner;
    private readonly Func<HudAnimationSpec?> _getSpec;
    private readonly Action<HudAnimationSpec> _setSpec;
    private readonly Action _onClose;
    private readonly string? _footerNote;
    private readonly List<HudAnimationTrack> _tracks;
    private HudAnimationSpec _spec;
    private readonly string? _defaultCondition;
    private readonly List<HudAnimationSpec> _clipByState; // [0] = default clip, [i+1] = custom state i
    private readonly List<string> _stateIds;
    private readonly List<string> _stateNames;
    private readonly List<string> _stateConditions;
    private int _currentState;
    private ComboBox _stateBox = null!;
    private TextBox _stateNameBox = null!;
    private CheckBox _autoStateBox = null!;
    private TextBlock _stateMatchLabel = null!;
    private string? _previewVarOverrides;
    private string? _lastStateReport;
    private TextBox _conditionBox = null!;
    private TextBlock _conditionCaption = null!;
    private Button _undoButton = null!;
    private Button _redoButton = null!;
    private readonly DispatcherTimer _previewTimer;
    private readonly DispatcherTimer _playTimer;
    private readonly TimelineCanvas _canvas;
    private readonly ComboBox _presetBox;
    private readonly ComboBox _loopBox;
    private readonly Button _playButton;
    private readonly TextBlock _timeLabel;
    private readonly TextBlock _selectionLabel;
    private readonly ComboBox _trackBox;
    private readonly TextBox _keyTimeBox;
    private readonly TextBox _keyValueBox;
    private readonly ComboBox _easeBox;
    private readonly TextBox _gateBox;
    private readonly TextBox _freezeBox;
    private readonly TextBox _speedBox;

    private string _loop;
    private double _playhead;
    private double _duration;
    private double _viewDuration = 2.0;
    private int _selectedTrack = -1;
    private int _selectedKey = -1;
    private bool _playing;
    private long _lastPlayTickMs;
    private int _previewFrames;
    private bool _previewPending;
    private bool _suppress;
    private bool _changed;
    private bool _restoringSnapshot;
    private bool _dragUndoCaptured;
    private readonly List<TimelineSnapshot> _undoStack = new();
    private readonly List<TimelineSnapshot> _redoStack = new();
    private HudAnimationKey? _copiedKey;
    private int _copiedTrack = -1;

    private sealed record TimelineSnapshot(HudAnimationSpec Root, int CurrentState, double Playhead, int SelectedTrack, int SelectedKey);

    internal double Playhead => _playhead;
    internal bool IsPlaying => _playing;
    internal double ViewDuration => _viewDuration;
    internal int SelectedTrack => _selectedTrack;
    internal int SelectedKey => _selectedKey;
    internal List<HudAnimationTrack> Tracks => _tracks;

    public AnimationTimelinePanel(EditorWindow owner, string targetLabel,
        Func<HudAnimationSpec?> getSpec, Action<HudAnimationSpec> setSpec, Action onClose, string? footerNote = null)
    {
        _owner = owner;
        _getSpec = getSpec;
        _setSpec = setSpec;
        _onClose = onClose;
        _footerNote = footerNote;
        Background = Bg;
        Foreground = Text;
        FontFamily = new FontFamily("Microsoft YaHei UI");
        FontSize = 12.5;
        Focusable = true;

        _tracks = Channels.Select(c => new HudAnimationTrack { Channel = c.Channel }).ToList();
        var existing = _getSpec();
        _defaultCondition = existing?.Condition;
        _clipByState = new List<HudAnimationSpec> { ClipForEditor(existing, includeTrigger: true) };
        _stateIds = new List<string>();
        _stateNames = new List<string>();
        _stateConditions = new List<string>();
        if (existing?.States is { Count: > 0 } states)
        {
            foreach (var state in states)
            {
                _clipByState.Add(ClipForEditor(state.Animation, includeTrigger: false));
                int n = _clipByState.Count - 1;
                _stateIds.Add(string.IsNullOrWhiteSpace(state.Id) ? "state" + n : state.Id.Trim());
                _stateNames.Add(string.IsNullOrWhiteSpace(state.Name) ? "状态 " + n : state.Name!.Trim());
                _stateConditions.Add(state.Condition ?? "");
            }
        }
        _currentState = 0;
        _spec = _clipByState[0];
        foreach (var track in _spec.Tracks ?? new List<HudAnimationTrack>())
        {
            var idx = ChannelIndex(track.Channel);
            if (idx < 0) continue;
            _tracks[idx].Keys = CloneKeys(track.Keys);
        }
        _loop = _spec.Loop == "once" ? "once" : "loop";
        _duration = MaxKeyTime();
        _viewDuration = CalcViewDuration();

        _previewTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(70) };
        _previewTimer.Tick += (_, _) =>
        {
            _previewTimer.Stop();
            if (!_previewPending) return;
            _previewPending = false;
            _owner.SetTimelinePreviewTime(_playhead);
        };
        _playTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(45) };
        _playTimer.Tick += (_, _) => OnPlayTick();

        // ---- top bar ----
        var top = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        top.Children.Add(new TextBlock
        {
            Text = targetLabel, FontWeight = FontWeights.SemiBold, FontSize = 14, Foreground = Text,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0),
            MaxWidth = 180, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = targetLabel,
        });
        _presetBox = MakeCombo(150);
        _presetBox.DisplayMemberPath = nameof(PresetChoice.Label);
        _presetBox.ItemsSource = new[] { new PresetChoice("从预设生成…", null) }
            .Concat(HudAnimationPresets.All.Select(p => new PresetChoice("预设：" + p.Name, p))).ToList();
        _presetBox.SelectedIndex = 0;
        _presetBox.SelectionChanged += (_, _) => OnPresetPicked();
        top.Children.Add(Caption("预设"));
        top.Children.Add(_presetBox);

        _loopBox = MakeCombo(122);
        _loopBox.ItemsSource = new[] { "loop · 循环播放", "once · 只播一次" };
        _loopBox.SelectedIndex = _loop == "once" ? 1 : 0;
        _loopBox.SelectionChanged += (_, _) =>
        {
            if (_suppress) return;
            var newLoop = _loopBox.SelectedIndex == 1 ? "once" : "loop";
            if (newLoop == _loop) return;
            BeginChange();
            _loop = newLoop;
            CommitTracks();
        };
        top.Children.Add(Caption("循环"));
        top.Children.Add(_loopBox);

        _playButton = MakeButton("▶ 播放", (_, _) => TogglePlayback(), true);
        _playButton.Width = 84;
        top.Children.Add(_playButton);
        var stop = MakeButton("⏹ 停止", (_, _) => StopAndRewind());
        top.Children.Add(stop);
        _timeLabel = new TextBlock
        {
            Foreground = Gold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0),
            FontFamily = new FontFamily("Consolas"), FontSize = 12.5,
        };
        top.Children.Add(_timeLabel);

        // ---- state row: default trigger + conditional states ----
        var stateRow = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 5) };
        stateRow.Children.Add(Caption("状态"));
        _stateBox = MakeCombo(142);
        _stateBox.SelectionChanged += (_, _) =>
        {
            if (_suppress || _stateBox.SelectedIndex < 0) return;
            SwitchState(_stateBox.SelectedIndex);
        };
        stateRow.Children.Add(_stateBox);
        stateRow.Children.Add(MakeButton("＋状态", (_, _) => AddState()));
        stateRow.Children.Add(MakeButton("－状态", (_, _) => DeleteState()));
        stateRow.Children.Add(MakeButton("↑", (_, _) => MoveState(-1)));
        stateRow.Children.Add(MakeButton("↓", (_, _) => MoveState(1)));
        stateRow.Children.Add(Caption("名称"));
        _stateNameBox = MakeBox(82);
        _stateNameBox.LostFocus += (_, _) => OnStateMetaChanged();
        _stateNameBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) { OnStateMetaChanged(); e.Handled = true; } };
        stateRow.Children.Add(_stateNameBox);
        _conditionCaption = Caption("触发");
        stateRow.Children.Add(_conditionCaption);
        _conditionBox = MakeBox(176);
        _conditionBox.ToolTip = "默认状态＝触发表达式：false 时静止，上升沿从头播一次或循环；自定义状态＝状态条件：为 true 时激活（按列表顺序优先），进入状态时从头开始。例：alert_terrain_impact / alarm";
        _conditionBox.LostFocus += (_, _) => OnStateMetaChanged();
        _conditionBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) { OnStateMetaChanged(); e.Handled = true; } };
        stateRow.Children.Add(_conditionBox);
        var conditionFx = MakeButton("ƒx 编辑…", (_, _) => OpenConditionEditor());
        conditionFx.ToolTip = "打开表达式二级编辑页（变量/状态机输出、模板、试算）；保存后自动写回条件/触发并刷新预览";
        stateRow.Children.Add(conditionFx);
        stateRow.Children.Add(MakeButton("应用", (_, _) => OnStateMetaChanged()));
        _autoStateBox = new CheckBox
        {
            Content = "按条件自动选状态", VerticalAlignment = VerticalAlignment.Center,
            Foreground = Muted, Margin = new Thickness(8, 0, 0, 0),
            ToolTip = "关闭（默认）：主预览强制显示当前选中的状态/默认 clip，便于逐状态编辑。\n"
                      + "开启：不强制状态，运行时按 states 条件顺序（alert_* / inflight / aim_active / terrain_impact_* 等）自动选中；"
                      + "预览结果由当前场景与样例数据里的变量决定（告警类变量在预览中可能为 false）。\n"
                      + "注意：是否命中的判定与运行时一致（在 WtHud.exe preview 内求值）；编辑状态时想精确看某个 clip 请关闭此项。",
        };
        // Use Checked/Unchecked (not only Click): UIA TogglePattern.Toggle raises these without Click.
        _autoStateBox.Checked += (_, _) =>
        {
            _lastStateReport = null;
            UpdateStateMatchLabel();
            _owner.SetTimelinePreviewState(PreviewStateKey);
            RequestPreview();
        };
        _autoStateBox.Unchecked += (_, _) =>
        {
            _lastStateReport = null;
            UpdateStateMatchLabel();
            _owner.SetTimelinePreviewState(PreviewStateKey);
            RequestPreview();
        };
        stateRow.Children.Add(_autoStateBox);
        var previewVarsButton = MakeButton("预览变量…", (_, _) => OpenPreviewVariables());
        previewVarsButton.ToolTip = "覆盖仅用于时间轴预览的变量：inflight / alert_terrain_impact / terrain_impact_tti / terrain_impact_steady / terrain_impact_blink_speed / aim_blend / alert_stall；配合「按条件自动选状态」即可在编辑器预览 Cross 慢闪/快闪/常亮等状态机条件（不改数据、不影响实机）";
        stateRow.Children.Add(previewVarsButton);
        _stateMatchLabel = new TextBlock
        {
            Foreground = Muted, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 0, 0), FontSize = 11.5,
        };
        stateRow.Children.Add(_stateMatchLabel);
        _stateNameBox.Text = "默认";
        _stateNameBox.IsEnabled = false;
        _conditionBox.Text = _spec.Trigger ?? "";
        RebuildStateChoices();
        _suppress = true;
        _stateBox.SelectedIndex = 0;
        _suppress = false;

        // ---- canvas ----
        _canvas = new TimelineCanvas(this) { Height = 170, Margin = new Thickness(0, 0, 0, 3) };
        var canvasBorder = new Border
        {
            Background = PanelAlt, BorderBrush = Border, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8), Child = _canvas, ClipToBounds = true,
            VerticalAlignment = VerticalAlignment.Top,
        };

        // ---- key inspector row ----
        var keyRow = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 6) };
        keyRow.Children.Add(Caption("轨道"));
        _trackBox = MakeCombo(96);
        _trackBox.ItemsSource = Channels.Select(c => c.Label).ToArray();
        _trackBox.SelectedIndex = -1;
        _trackBox.SelectionChanged += (_, _) =>
        {
            if (_suppress || _trackBox.SelectedIndex < 0) return;
            SelectTrackOnly(_trackBox.SelectedIndex);
        };
        keyRow.Children.Add(_trackBox);
        _selectionLabel = new TextBlock
        {
            Foreground = Muted, VerticalAlignment = VerticalAlignment.Center, Width = 126,
            Margin = new Thickness(6, 0, 0, 0),
            Text = "未选中关键帧",
        };
        keyRow.Children.Add(_selectionLabel);
        keyRow.Children.Add(Caption("时间"));
        _keyTimeBox = MakeBox(62);
        _keyTimeBox.LostFocus += (_, _) => ApplyKeyEditor();
        _keyTimeBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) { ApplyKeyEditor(); e.Handled = true; } };
        keyRow.Children.Add(_keyTimeBox);
        keyRow.Children.Add(Caption("数值"));
        _keyValueBox = MakeBox(72);
        _keyValueBox.LostFocus += (_, _) => ApplyKeyEditor();
        _keyValueBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) { ApplyKeyEditor(); e.Handled = true; } };
        keyRow.Children.Add(_keyValueBox);
        keyRow.Children.Add(Caption("缓动"));
        _easeBox = MakeCombo(110);
        _easeBox.ItemsSource = EasingOptions;
        _easeBox.SelectionChanged += (_, _) => ApplyKeyEditor();
        keyRow.Children.Add(_easeBox);
        keyRow.Children.Add(MakeButton("应用", (_, _) => ApplyKeyEditor(), true));
        keyRow.Children.Add(MakeButton("＋ 关键帧", (_, _) => AddKeyAtPlayhead()));
        keyRow.Children.Add(MakeButton("－ 删除", (_, _) => DeleteSelectedKey()));

        // ---- expression controls ----
        var exprRow = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
        exprRow.Children.Add(Caption("播放门控 gate"));
        _gateBox = MakeBox(170);
        _gateBox.ToolTip = "表达式；false 时不播放并保持静态（不隐藏）。例如 inflight";
        _gateBox.LostFocus += (_, _) => OnExpressionsChanged();
        _gateBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) { OnExpressionsChanged(); e.Handled = true; } };
        exprRow.Children.Add(_gateBox);
        exprRow.Children.Add(Caption("静态全亮 freeze"));
        _freezeBox = MakeBox(150);
        _freezeBox.ToolTip = "表达式；true 时停在静态底图（不隐藏）。Cross 的 terrain_impact_steady 即此语义";
        _freezeBox.LostFocus += (_, _) => OnExpressionsChanged();
        _freezeBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) { OnExpressionsChanged(); e.Handled = true; } };
        exprRow.Children.Add(_freezeBox);
        exprRow.Children.Add(Caption("速度倍率 speed"));
        _speedBox = MakeBox(180);
        _speedBox.ToolTip = "表达式，返回倍率（1 = 原速；2 = 两倍速）。留空 = 1。旧 animationSpeedExpression(Hz) 在旧数据迁移时换算";
        _speedBox.LostFocus += (_, _) => OnExpressionsChanged();
        _speedBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) { OnExpressionsChanged(); e.Handled = true; } };
        exprRow.Children.Add(_speedBox);
        _gateBox.Text = _spec.Gate ?? "";
        _freezeBox.Text = _spec.Freeze ?? "";
        _speedBox.Text = _spec.SpeedExpression ?? "";

        // ---- footer ----
        var footer = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
        var close = MakeButton("收起时间轴", (_, _) => _onClose());
        close.Width = 86;
        DockPanel.SetDock(close, Dock.Right);
        footer.Children.Add(close);
        _redoButton = MakeButton("↷ 重做", (_, _) => Redo());
        _redoButton.Width = 64;
        DockPanel.SetDock(_redoButton, Dock.Right);
        footer.Children.Add(_redoButton);
        _undoButton = MakeButton("↶ 撤销", (_, _) => Undo());
        _undoButton.Width = 64;
        DockPanel.SetDock(_undoButton, Dock.Right);
        footer.Children.Add(_undoButton);
        footer.Children.Add(new TextBlock
        {
            Foreground = Muted, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 2, 12, 0),
            Text = _footerNote ?? "拖菱形改时间/数值；双击空白加键；拖标尺移播放头；Ctrl+C/V 复制粘贴键，Ctrl+Z/Y 撤销重做。播放时主预览自动跳帧（预览#N）；想更顺可调低预览分辨率；暂停/拖动取精确帧；保存才落盘。",
        });

        var root = new DockPanel { Margin = new Thickness(14, 10, 14, 10) };
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(stateRow, Dock.Top);
        DockPanel.SetDock(keyRow, Dock.Top);
        DockPanel.SetDock(exprRow, Dock.Top);
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(top);
        root.Children.Add(stateRow);
        root.Children.Add(keyRow);
        root.Children.Add(exprRow);
        root.Children.Add(footer);
        root.Children.Add(canvasBorder);
        Content = root;
        UpdateUndoButtons();
        UpdateStateMatchLabel();

        Loaded += (_, _) =>
        {
            _canvas.Focus();
            UpdateTimeLabel();
            UpdateSelectionFields();
            _owner.SetTimelinePreviewState(PreviewStateKey);
            _owner.SetTimelinePreviewTime(_playhead);
        };
        Unloaded += (_, _) => Shutdown();
        PreviewKeyDown += (_, e) =>
        {
            if (Keyboard.FocusedElement is TextBox) return;
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
            {
                if (e.Key == Key.Z)
                {
                    if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) Redo(); else Undo();
                    e.Handled = true;
                }
                else if (e.Key == Key.Y) { Redo(); e.Handled = true; }
                else if (e.Key == Key.C) { CopySelectedKey(); e.Handled = true; }
                else if (e.Key == Key.V) { PasteKey(); e.Handled = true; }
                return;
            }
            if (e.Key == Key.Delete) { DeleteSelectedKey(); e.Handled = true; }
            else if (e.Key == Key.Space) { TogglePlayback(); e.Handled = true; }
            else if (e.Key == Key.Escape) { _onClose(); e.Handled = true; }
        };
    }

    /// <summary>Called when a main-preview frame for this timeline was actually applied (shown as 预览#N).</summary>
    internal void NotifyPreviewFrameApplied(string? stateReport = null)
    {
        _previewFrames++;
        _lastStateReport = stateReport;
        UpdateStateMatchLabel();
        UpdateTimeLabel();
    }

    private void UpdateStateMatchLabel()
    {
        if (_stateMatchLabel is null) return;
        if (_autoStateBox?.IsChecked != true)
        {
            _stateMatchLabel.Foreground = Muted;
            _stateMatchLabel.Text = "强制：" + (_currentState == 0 ? "默认 clip" : _stateNames[_currentState - 1]);
            return;
        }
        _stateMatchLabel.Foreground = Gold;
        _stateMatchLabel.Text = _lastStateReport is null
            ? "自动命中：等待预览…"
            : (_lastStateReport.Length == 0 ? "自动命中：未检测到状态动画" : "自动命中：" + _lastStateReport);
    }

    private void OpenPreviewVariables()
    {
        var dialog = new PreviewVariablesDialog(_previewVarOverrides) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() != true) return;
        _previewVarOverrides = dialog.Overrides;
        _owner.SetTimelinePreviewVariables(_previewVarOverrides);
        _lastStateReport = null;
        UpdateStateMatchLabel();
        RequestPreview();
    }

    /// <summary>Called by the editor when the dock is being removed; stops playback/preview timers.</summary>
    public void Shutdown()
    {
        _playing = false;
        _previewTimer.Stop();
        _playTimer.Stop();
    }

    // ---- UI helpers ----

    private static TextBlock Caption(string text) => new()
    {
        Text = text, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(10, 0, 5, 0), FontSize = 12,
    };

    private static ComboBox MakeCombo(double width) => new()
    {
        Width = width, Height = 26, Background = Input, Foreground = Text, BorderBrush = Border,
        Padding = new Thickness(6, 2, 4, 2), VerticalContentAlignment = VerticalAlignment.Center,
        Margin = new Thickness(0, 0, 4, 0),
    };

    private static TextBox MakeBox(double width) => new()
    {
        Width = width, Height = 26, Background = Input, Foreground = Text, BorderBrush = Border,
        CaretBrush = Text, Padding = new Thickness(6, 2, 6, 2), VerticalContentAlignment = VerticalAlignment.Center,
        Margin = new Thickness(0, 0, 4, 0), FontFamily = new FontFamily("Consolas"), FontSize = 12.5,
    };

    private static Button MakeButton(string text, RoutedEventHandler click, bool primary = false)
    {
        var button = new Button
        {
            Content = text, Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(3, 0, 3, 0),
            Background = primary ? Accent : Panel, Foreground = primary ? Bg : Text,
            BorderBrush = Border, BorderThickness = new Thickness(1), FontSize = 12.5,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        button.Click += click;
        return button;
    }

    private static int ChannelIndex(string? channel)
    {
        for (var i = 0; i < Channels.Length; i++)
            if (string.Equals(Channels[i].Channel, channel, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    private static double ClampValue(int track, double value)
    {
        var c = Channels[track];
        return Math.Clamp(value, c.Min, c.Max);
    }

    private static double DefaultValue(int track) => Channels[track].Channel switch
    {
        "opacity" => 1,
        "scale" => 1,
        _ => 0,
    };

    private static double MaxKeyTime(List<HudAnimationTrack> tracks)
    {
        double max = 0;
        foreach (var t in tracks)
            foreach (var k in t.Keys)
                if (k.Time > max) max = k.Time;
        return max;
    }

    private double MaxKeyTime() => MaxKeyTime(_tracks);

    private double CalcViewDuration()
    {
        if (_duration <= 0) return 2.0;
        return Math.Max(2.0, Math.Ceiling((_duration + 0.25) * 2.0) / 2.0);
    }

    private double SampleForTrack(int track, double t)
    {
        var keys = _tracks[track].Keys;
        if (keys.Count == 0) return DefaultValue(track);
        var ordered = keys.OrderBy(k => k.Time).ToList();
        return HudAnimate.SampleTrack(new HudAnimationTrack { Channel = _tracks[track].Channel, Keys = ordered }, t);
    }

    private void UpdateTimeLabel()
    {
        _timeLabel.Text = $"{_playhead:0.00} / {_duration:0.00} s · 预览#{_previewFrames}";
        _canvas.InvalidateVisual();
    }

    private void StopPlayback()
    {
        _playing = false;
        _playTimer.Stop();
        _playButton.Content = "▶ 播放";
    }

    private void StopAndRewind()
    {
        StopPlayback();
        _playhead = 0;
        UpdateTimeLabel();
        RequestPreview();
    }

    private void TogglePlayback()
    {
        if (_playing)
        {
            StopPlayback();
            RequestPreview(); // playing drops preview frames aggressively; on pause fetch the exact playhead frame
            return;
        }
        if (_duration <= 0.0001) return;
        if (_playhead >= _duration - 0.0001) _playhead = 0;
        _previewFrames = 0;
        _playing = true;
        _playButton.Content = "⏸ 暂停";
        _lastPlayTickMs = Environment.TickCount64;
        _playTimer.Start();
        RequestPreview();
    }

    private void OnPlayTick()
    {
        if (!_playing) { StopPlayback(); return; }
        if (_duration <= 0.0001) { StopPlayback(); return; }
        // Wall-clock delta: synchronous real-preview rendering can take longer than one timer
        // tick, but the timeline must still track real elapsed time.
        var nowMs = Environment.TickCount64;
        var delta = _lastPlayTickMs == 0 ? 0 : Math.Min(0.35, Math.Max(0, (nowMs - _lastPlayTickMs) / 1000.0));
        _lastPlayTickMs = nowMs;
        _playhead += delta;
        if (_loop == "once")
        {
            if (_playhead >= _duration) { _playhead = _duration; StopPlayback(); }
        }
        else if (_playhead >= _duration)
        {
            _playhead %= _duration;
        }
        UpdateTimeLabel();
        RequestPreview();
    }

    private void RequestPreview()
    {
        _previewPending = true;
        if (!_previewTimer.IsEnabled) _previewTimer.Start();
    }

    // ---- selection / editing ----

    internal void SelectKeyOnly(int track, int key)
    {
        _dragUndoCaptured = false;
        _selectedTrack = track;
        _selectedKey = key;
        UpdateSelectionFields();
        _canvas.InvalidateVisual();
    }

    internal void SelectTrackOnly(int track)
    {
        _dragUndoCaptured = false;
        _selectedTrack = track;
        _selectedKey = -1;
        UpdateSelectionFields();
        _canvas.InvalidateVisual();
    }

    internal void ScrubTo(double time)
    {
        StopPlayback();
        _playhead = Math.Clamp(time, 0, _viewDuration);
        UpdateTimeLabel();
        RequestPreview();
    }

    internal void AddKeyAt(int track, double time, double value)
    {
        if (track < 0 || track >= Channels.Length) return;
        StopPlayback();
        var keys = _tracks[track].Keys;
        var existing = keys.FirstOrDefault(k => Math.Abs(k.Time - time) < 0.02);
        if (existing is not null)
        {
            _selectedTrack = track;
            _selectedKey = keys.IndexOf(existing);
            _playhead = existing.Time;
            UpdateSelectionFields();
            UpdateTimeLabel();
            RequestPreview();
            return;
        }
        BeginChange();
        var key = new HudAnimationKey
        {
            Time = Math.Round(Math.Clamp(time, 0, Math.Max(_viewDuration, 0.01)), 2),
            Value = Math.Round(ClampValue(track, value), 3),
            Easing = "easeInOut",
        };
        keys.Add(key);
        keys.Sort((a, b) => a.Time.CompareTo(b.Time));
        _selectedTrack = track;
        _selectedKey = keys.IndexOf(key);
        _playhead = key.Time;
        CommitTracks();
        UpdateSelectionFields();
    }

    internal void DragKey(int track, int keyIndex, double time, double value)
    {
        if (track < 0 || track >= Channels.Length) return;
        var keys = _tracks[track].Keys;
        if (keyIndex < 0 || keyIndex >= keys.Count) return;
        if (!_dragUndoCaptured) { BeginChange(); _dragUndoCaptured = true; }
        var key = keys[keyIndex];
        key.Time = Math.Round(Math.Clamp(time, 0, Math.Max(_viewDuration, 0.01)), 2);
        key.Value = Math.Round(ClampValue(track, value), 3);
        keys.Sort((a, b) => a.Time.CompareTo(b.Time));
        _selectedTrack = track;
        _selectedKey = keys.IndexOf(key);
        UpdateSelectionFields();
        _canvas.InvalidateVisual();
    }

    internal void CommitKeyDrag()
    {
        _dragUndoCaptured = false;
        CommitTracks();
        UpdateSelectionFields();
    }

    private void AddKeyAtPlayhead()
    {
        var track = _selectedTrack >= 0 ? _selectedTrack : 0;
        if (_playhead > _viewDuration - 0.01) _playhead = Math.Max(0, _viewDuration - 0.25);
        var value = SampleForTrack(track, _playhead);
        AddKeyAt(track, _playhead, value);
    }

    private void DeleteSelectedKey()
    {
        if (_selectedTrack < 0 || _selectedTrack >= _tracks.Count) return;
        var keys = _tracks[_selectedTrack].Keys;
        if (_selectedKey < 0 || _selectedKey >= keys.Count) return;
        BeginChange();
        keys.RemoveAt(_selectedKey);
        _selectedKey = keys.Count == 0 ? -1 : Math.Min(_selectedKey, keys.Count - 1);
        CommitTracks();
        UpdateSelectionFields();
    }

    private void ApplyKeyEditor()
    {
        if (_suppress || _selectedTrack < 0 || _selectedKey < 0) return;
        var keys = _tracks[_selectedTrack].Keys;
        if (_selectedKey >= keys.Count) return;
        if (!double.TryParse(_keyTimeBox.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var time)
            || !double.TryParse(_keyValueBox.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var value))
            return;
        var key = keys[_selectedKey];
        var newTime = Math.Round(Math.Clamp(time, 0, Math.Max(_viewDuration, 0.01)), 2);
        var newValue = Math.Round(ClampValue(_selectedTrack, value), 3);
        var newEasing = _easeBox.SelectedItem is string easing ? easing : key.Easing;
        if (Math.Abs(key.Time - newTime) < 1e-9 && Math.Abs(key.Value - newValue) < 1e-9
            && string.Equals(key.Easing, newEasing, StringComparison.OrdinalIgnoreCase)) return;
        BeginChange();
        key.Time = newTime;
        key.Value = newValue;
        key.Easing = newEasing;
        keys.Sort((a, b) => a.Time.CompareTo(b.Time));
        _selectedKey = keys.IndexOf(key);
        _playhead = key.Time;
        CommitTracks();
        UpdateSelectionFields();
    }

    private void OnExpressionsChanged()
    {
        if (_suppress) return;
        var gate = NullIfBlank(_gateBox.Text);
        var freeze = NullIfBlank(_freezeBox.Text);
        var speed = NullIfBlank(_speedBox.Text);
        if (string.Equals(_spec.Gate, gate, StringComparison.Ordinal)
            && string.Equals(_spec.Freeze, freeze, StringComparison.Ordinal)
            && string.Equals(_spec.SpeedExpression, speed, StringComparison.Ordinal)) return;
        BeginChange();
        ApplyToOwner();
        RequestPreview();
    }

    private static string? NullIfBlank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>Null when "auto condition" preview is on: the preview evaluates states conditions like runtime.</summary>
    private string? PreviewStateKey => _autoStateBox?.IsChecked == true
        ? null
        : _currentState == 0 ? "@default" : _stateIds[_currentState - 1];

    /// <summary>State condition / default trigger -> blue expression secondary page (variables, templates, 试算).</summary>
    private void OpenConditionEditor()
    {
        var isTrigger = _currentState == 0;
        var label = isTrigger ? "动画触发（默认 clip）" : "状态条件 · " + _stateNames[_currentState - 1];
        var dialog = new ExpressionEditorWindow(label, _conditionBox.Text ?? "", _owner.ProjectDataDirectory,
            ExpressionContext.Animation) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() != true) return;
        _conditionBox.Text = dialog.Expression;
        OnStateMetaChanged();
        // Trigger/condition edits under auto preview can change which state matches; re-run the preview.
        if (_autoStateBox.IsChecked == true) _owner.SetTimelinePreviewState(null);
        _lastStateReport = null;
        UpdateStateMatchLabel();
        RequestPreview();
    }

    private static List<HudAnimationKey> CloneKeys(IEnumerable<HudAnimationKey> keys) =>
        keys.Select(k => new HudAnimationKey { Time = k.Time, Value = k.Value, Easing = k.Easing }).ToList();

    private static List<HudAnimationTrack> CloneTracks(IEnumerable<HudAnimationTrack>? tracks) =>
        (tracks ?? Enumerable.Empty<HudAnimationTrack>()).Select(t => new HudAnimationTrack
        {
            Channel = t.Channel,
            Keys = CloneKeys(t.Keys),
        }).ToList();

    /// <summary>Normalize any stored/legacy clip into the editor's tracks + control fields.</summary>
    private static HudAnimationSpec ClipForEditor(HudAnimationSpec? src, bool includeTrigger)
    {
        var clip = HudAnimationClip.FromSpec(src);
        return new HudAnimationSpec
        {
            Mode = "none",
            Keyframes = new List<HudKeyframe>(),
            Condition = src?.Condition,
            Tracks = CloneTracks(clip.Tracks),
            Loop = clip.Loop,
            Gate = clip.Gate,
            Freeze = clip.Freeze,
            SpeedExpression = clip.SpeedExpression,
            Trigger = includeTrigger ? src?.Trigger : null,
        };
    }

    private static HudAnimationSpec CloneClipForModel(HudAnimationSpec src) => new()
    {
        Mode = "none",
        Keyframes = new List<HudKeyframe>(),
        Condition = src.Condition,
        Tracks = CloneTracks(src.Tracks),
        Loop = src.Loop,
        Gate = src.Gate,
        Freeze = src.Freeze,
        SpeedExpression = src.SpeedExpression,
    };

    /// <summary>Persist the controls of the state currently shown in the timeline into its clip slot.</summary>
    private void StoreCurrentClipFromEditor()
    {
        if (_clipByState.Count == 0) return;
        _spec.Tracks = _tracks
            .Where(t => t.Keys.Count > 0)
            .Select(t => new HudAnimationTrack { Channel = t.Channel, Keys = CloneKeys(t.Keys) })
            .ToList();
        _spec.Loop = _loop;
        _spec.Gate = NullIfBlank(_gateBox.Text);
        _spec.Freeze = NullIfBlank(_freezeBox.Text);
        _spec.SpeedExpression = NullIfBlank(_speedBox.Text);
        _spec.Mode = "none";
        _spec.Keyframes.Clear();
        if (_currentState == 0)
        {
            // Default clip: _conditionBox is the edge trigger expression.
            _spec.Trigger = NullIfBlank(_conditionBox.Text);
        }
        else
        {
            _stateConditions[_currentState - 1] = (_conditionBox.Text ?? "").Trim();
            _stateNames[_currentState - 1] = string.IsNullOrWhiteSpace(_stateNameBox.Text)
                ? "状态 " + _currentState : _stateNameBox.Text.Trim();
        }
    }

    private void LoadControlsFromCurrentClip()
    {
        _suppress = true;
        try
        {
            foreach (var t in _tracks) t.Keys.Clear();
            foreach (var track in _spec.Tracks ?? new List<HudAnimationTrack>())
            {
                var idx = ChannelIndex(track.Channel);
                if (idx >= 0) _tracks[idx].Keys = CloneKeys(track.Keys);
            }
            _loop = _spec.Loop == "once" ? "once" : "loop";
            _loopBox.SelectedIndex = _loop == "once" ? 1 : 0;
            _gateBox.Text = _spec.Gate ?? "";
            _freezeBox.Text = _spec.Freeze ?? "";
            _speedBox.Text = _spec.SpeedExpression ?? "";
            _duration = MaxKeyTime();
            _viewDuration = CalcViewDuration();
            _playhead = 0;
            _selectedTrack = -1;
            _selectedKey = -1;
            _previewFrames = 0;
            _stateBox.SelectedIndex = _currentState;
            _stateNameBox.IsEnabled = _currentState != 0;
            _stateNameBox.Text = _currentState == 0 ? "默认" : _stateNames[_currentState - 1];
            _conditionCaption.Text = _currentState == 0 ? "触发" : "条件";
            _conditionBox.Text = _currentState == 0 ? (_spec.Trigger ?? "") : _stateConditions[_currentState - 1];
        }
        finally { _suppress = false; }
        UpdateTimeLabel();
        UpdateSelectionFields();
        _canvas.InvalidateVisual();
        UpdateStateMatchLabel();
    }

    private void RebuildStateChoices()
    {
        var labels = new List<string> { "默认（未命中状态时）" };
        for (var i = 0; i < _stateNames.Count; i++) labels.Add(_stateNames[i] + "（条件优先）");
        _suppress = true;
        try
        {
            _stateBox.ItemsSource = labels;
            _stateBox.SelectedIndex = _currentState;
        }
        finally { _suppress = false; }
    }

    private void SwitchState(int index)
    {
        if (index == _currentState || index < 0 || index >= _clipByState.Count) return;
        StopPlayback();
        StoreCurrentClipFromEditor();
        _currentState = index;
        _spec = _clipByState[index];
        RebuildStateChoices();
        LoadControlsFromCurrentClip();
        // Switching states is navigation, not a data change: do NOT call _setSpec/MarkDirty here.
        // Edited clip fields are stored locally per state and flushed by the next real edit/Apply.
        _owner.SetTimelinePreviewState(PreviewStateKey);
        _owner.SetTimelinePreviewTime(_playhead);
        _lastStateReport = null;
        UpdateStateMatchLabel();
    }

    private void AddState()
    {
        StopPlayback();
        BeginChange();
        StoreCurrentClipFromEditor();
        int n = _stateIds.Count + 1;
        string id;
        do { id = "state" + n; n++; } while (_stateIds.Contains(id, StringComparer.OrdinalIgnoreCase));
        _stateIds.Add(id);
        _stateNames.Add("状态 " + _stateIds.Count);
        _stateConditions.Add("");
        _clipByState.Add(new HudAnimationSpec { Mode = "none", Keyframes = new List<HudKeyframe>(), Loop = "loop", Tracks = new List<HudAnimationTrack>() });
        _currentState = _clipByState.Count - 1;
        _spec = _clipByState[_currentState];
        RebuildStateChoices();
        LoadControlsFromCurrentClip();
        ApplyToOwner();
        _owner.SetTimelinePreviewState(PreviewStateKey);
        _owner.SetTimelinePreviewTime(_playhead);
    }

    private void DeleteState()
    {
        if (_currentState == 0) return;
        StopPlayback();
        BeginChange();
        StoreCurrentClipFromEditor();
        int idx = _currentState - 1;
        _stateIds.RemoveAt(idx);
        _stateNames.RemoveAt(idx);
        _stateConditions.RemoveAt(idx);
        _clipByState.RemoveAt(_currentState);
        _currentState = 0;
        _spec = _clipByState[0];
        RebuildStateChoices();
        LoadControlsFromCurrentClip();
        ApplyToOwner();
        _owner.SetTimelinePreviewState(PreviewStateKey);
        _owner.SetTimelinePreviewTime(_playhead);
    }

    private void OnStateMetaChanged()
    {
        if (_suppress) return;
        if (_currentState == 0)
        {
            var trigger = NullIfBlank(_conditionBox.Text);
            if (string.Equals(_spec.Trigger, trigger, StringComparison.Ordinal)) return;
            BeginChange();
            _spec.Trigger = trigger;
        }
        else
        {
            var condition = (_conditionBox.Text ?? "").Trim();
            var name = string.IsNullOrWhiteSpace(_stateNameBox.Text)
                ? "状态 " + _currentState : _stateNameBox.Text.Trim();
            if (string.Equals(_stateConditions[_currentState - 1], condition, StringComparison.Ordinal)
                && string.Equals(_stateNames[_currentState - 1], name, StringComparison.Ordinal)) return;
            BeginChange();
            _stateConditions[_currentState - 1] = condition;
            _stateNames[_currentState - 1] = name;
            RebuildStateChoices();
        }
        ApplyToOwner();
        _lastStateReport = null;
        UpdateStateMatchLabel();
        RequestPreview();
    }

    private void UpdateSelectionFields()
    {
        _suppress = true;
        try
        {
            _trackBox.SelectedIndex = _selectedTrack;
            if (_selectedTrack < 0 || _selectedKey < 0 || _selectedKey >= _tracks[_selectedTrack].Keys.Count)
            {
                _selectionLabel.Text = "未选中关键帧";
                _keyTimeBox.Text = "";
                _keyValueBox.Text = "";
                _easeBox.SelectedIndex = -1;
                _keyTimeBox.IsEnabled = _keyValueBox.IsEnabled = _easeBox.IsEnabled = false;
            }
            else
            {
                var key = _tracks[_selectedTrack].Keys[_selectedKey];
                _selectionLabel.Text = $"{Channels[_selectedTrack].Label} @ {key.Time:0.00}s";
                _keyTimeBox.Text = key.Time.ToString("0.##", CultureInfo.InvariantCulture);
                _keyValueBox.Text = key.Value.ToString("0.###", CultureInfo.InvariantCulture);
                var idx = Array.FindIndex(EasingOptions, s => string.Equals(s, key.Easing, StringComparison.OrdinalIgnoreCase));
                _easeBox.SelectedIndex = idx >= 0 ? idx : 0;
                _keyTimeBox.IsEnabled = _keyValueBox.IsEnabled = _easeBox.IsEnabled = true;
            }
        }
        finally { _suppress = false; }
    }

    private void CommitTracks()
    {
        foreach (var t in _tracks)
            t.Keys.Sort((a, b) => a.Time.CompareTo(b.Time));
        _duration = MaxKeyTime();
        _viewDuration = CalcViewDuration();
        if (_playhead > _viewDuration) _playhead = _viewDuration;
        _changed = true;
        ApplyToOwner();
        UpdateTimeLabel();
        UpdateSelectionFields();
        RequestPreview();
    }

    private void ApplyToOwner()
    {
        var root = BuildRootSpec();
        _changed = true;
        _setSpec(root);
    }

    private HudAnimationSpec BuildRootSpec()
    {
        StoreCurrentClipFromEditor();
        var defaultClip = _clipByState[0];
        var root = new HudAnimationSpec
        {
            Mode = "none",
            Keyframes = new List<HudKeyframe>(),
            Condition = _defaultCondition,
            Tracks = CloneTracks(defaultClip.Tracks),
            Loop = defaultClip.Loop,
            Gate = defaultClip.Gate,
            Freeze = defaultClip.Freeze,
            SpeedExpression = defaultClip.SpeedExpression,
            Trigger = defaultClip.Trigger,
        };
        if (_clipByState.Count > 1)
        {
            root.States = new List<HudAnimationState>();
            for (var i = 1; i < _clipByState.Count; i++)
            {
                root.States.Add(new HudAnimationState
                {
                    Id = _stateIds[i - 1],
                    Name = _stateNames[i - 1],
                    Condition = _stateConditions[i - 1],
                    Animation = CloneClipForModel(_clipByState[i]),
                });
            }
        }
        return root;
    }

    // ---- undo/redo, key copy/paste, state reorder ------------------------------------------

    private TimelineSnapshot CaptureSnapshot()
    {
        StoreCurrentClipFromEditor();
        return new TimelineSnapshot(BuildRootSpec(), _currentState, _playhead, _selectedTrack, _selectedKey);
    }

    private void BeginChange()
    {
        if (_restoringSnapshot) return;
        _undoStack.Add(CaptureSnapshot());
        if (_undoStack.Count > 40) _undoStack.RemoveAt(0);
        _redoStack.Clear();
        UpdateUndoButtons();
    }

    private void UpdateUndoButtons()
    {
        if (_undoButton is not null) _undoButton.IsEnabled = _undoStack.Count > 0;
        if (_redoButton is not null) _redoButton.IsEnabled = _redoStack.Count > 0;
    }

    private void Undo()
    {
        if (_undoStack.Count == 0) return;
        StopPlayback();
        var current = CaptureSnapshot();
        _redoStack.Add(current);
        var snapshot = _undoStack[^1];
        _undoStack.RemoveAt(_undoStack.Count - 1);
        RestoreSnapshot(snapshot);
    }

    private void Redo()
    {
        if (_redoStack.Count == 0) return;
        StopPlayback();
        var current = CaptureSnapshot();
        _undoStack.Add(current);
        var snapshot = _redoStack[^1];
        _redoStack.RemoveAt(_redoStack.Count - 1);
        RestoreSnapshot(snapshot);
    }

    private void RestoreSnapshot(TimelineSnapshot snapshot)
    {
        _restoringSnapshot = true;
        try
        {
            _clipByState.Clear();
            _stateIds.Clear();
            _stateNames.Clear();
            _stateConditions.Clear();
            _clipByState.Add(ClipForEditor(snapshot.Root, includeTrigger: true));
            if (snapshot.Root.States is { Count: > 0 } states)
            {
                foreach (var state in states)
                {
                    _clipByState.Add(ClipForEditor(state.Animation, includeTrigger: false));
                    _stateIds.Add(string.IsNullOrWhiteSpace(state.Id) ? "state" + _clipByState.Count : state.Id);
                    _stateNames.Add(string.IsNullOrWhiteSpace(state.Name) ? "状态 " + (_clipByState.Count - 1) : state.Name!);
                    _stateConditions.Add(state.Condition ?? "");
                }
            }
            _currentState = Math.Clamp(snapshot.CurrentState, 0, _clipByState.Count - 1);
            _spec = _clipByState[_currentState];
            _suppress = true;
            try { RebuildStateChoices(); }
            finally { _suppress = false; }
            LoadControlsFromCurrentClip();
            _playhead = Math.Clamp(snapshot.Playhead, 0, _viewDuration);
            _selectedTrack = snapshot.SelectedTrack >= 0 && snapshot.SelectedTrack < Channels.Length ? snapshot.SelectedTrack : -1;
            _selectedKey = _selectedTrack >= 0 && snapshot.SelectedKey >= 0 && snapshot.SelectedKey < _tracks[_selectedTrack].Keys.Count
                ? snapshot.SelectedKey : -1;
            UpdateTimeLabel();
            UpdateSelectionFields();
            _canvas.InvalidateVisual();
            var root = BuildRootSpec();
            _changed = true;
            _setSpec(root);
            _owner.SetTimelinePreviewState(PreviewStateKey);
            _owner.SetTimelinePreviewTime(_playhead);
        }
        finally
        {
            _restoringSnapshot = false;
            UpdateUndoButtons();
        }
    }

    private void CopySelectedKey()
    {
        if (_selectedTrack < 0 || _selectedTrack >= _tracks.Count || _selectedKey < 0
            || _selectedKey >= _tracks[_selectedTrack].Keys.Count) return;
        var key = _tracks[_selectedTrack].Keys[_selectedKey];
        _copiedKey = new HudAnimationKey { Time = key.Time, Value = key.Value, Easing = key.Easing };
        _copiedTrack = _selectedTrack;
    }

    private void PasteKey()
    {
        if (_copiedKey is null) return;
        int track = _selectedTrack >= 0 ? _selectedTrack : _copiedTrack;
        if (track < 0 || track >= _tracks.Count) return;
        StopPlayback();
        BeginChange();
        var keys = _tracks[track].Keys;
        double time = Math.Round(Math.Clamp(_playhead, 0, Math.Max(_viewDuration, 0.01)), 2);
        double value = Math.Round(ClampValue(track, _copiedKey.Value), 3);
        var existing = keys.FirstOrDefault(k => Math.Abs(k.Time - time) < 0.02);
        if (existing is not null)
        {
            existing.Value = value;
            existing.Easing = _copiedKey.Easing;
            _selectedTrack = track;
            _selectedKey = keys.IndexOf(existing);
        }
        else
        {
            var pasted = new HudAnimationKey { Time = time, Value = value, Easing = _copiedKey.Easing };
            keys.Add(pasted);
            keys.Sort((a, b) => a.Time.CompareTo(b.Time));
            _selectedTrack = track;
            _selectedKey = keys.IndexOf(pasted);
        }
        _playhead = time;
        CommitTracks();
        UpdateSelectionFields();
    }

    private void MoveState(int direction)
    {
        if (_currentState <= 0) return;
        int idx = _currentState - 1;
        int target = idx + direction;
        if (target < 0 || target >= _stateIds.Count) return;
        StopPlayback();
        BeginChange();
        StoreCurrentClipFromEditor();
        (_stateIds[idx], _stateIds[target]) = (_stateIds[target], _stateIds[idx]);
        (_stateNames[idx], _stateNames[target]) = (_stateNames[target], _stateNames[idx]);
        (_stateConditions[idx], _stateConditions[target]) = (_stateConditions[target], _stateConditions[idx]);
        (_clipByState[idx + 1], _clipByState[target + 1]) = (_clipByState[target + 1], _clipByState[idx + 1]);
        _currentState = target + 1;
        _spec = _clipByState[_currentState];
        RebuildStateChoices();
        LoadControlsFromCurrentClip();
        ApplyToOwner();
        _owner.SetTimelinePreviewState(PreviewStateKey);
        _owner.SetTimelinePreviewTime(_playhead);
    }

    private void OnPresetPicked()
    {
        if (_suppress) return;
        if (_presetBox.SelectedItem is not PresetChoice choice || choice.Preset is null) return;
        BeginChange();
        _suppress = true;
        try
        {
            var presetSpec = choice.Preset.Create();
            var clip = HudAnimationClip.FromSpec(presetSpec);
            foreach (var t in _tracks) t.Keys.Clear();
            foreach (var track in clip.Tracks)
            {
                var idx = ChannelIndex(track.Channel);
                if (idx < 0) continue;
                _tracks[idx].Keys = track.Keys.Select(k => new HudAnimationKey { Time = k.Time, Value = ClampValue(idx, k.Value), Easing = k.Easing }).ToList();
            }
            _loop = clip.Loop == "once" ? "once" : "loop";
            _loopBox.SelectedIndex = _loop == "once" ? 1 : 0;
            _selectedTrack = -1;
            _selectedKey = -1;
            _playhead = 0;
            _presetBox.SelectedIndex = 0;
            CommitTracks();
        }
        finally { _suppress = false; }
    }

    // ---- nested canvas ----

    private sealed class TimelineCanvas : FrameworkElement
    {
        private const double Left = 118;
        private const double Right = 14;
        private const double Top = 26;
        private const double RowH = 36;
        private static readonly Brush RulerBg = Brush(0x0D, 0x3A, 0x79);
        private static readonly Brush RowEven = Brush(0x0B, 0x34, 0x6B);
        private static readonly Brush RowOdd = Brush(0x0A, 0x2F, 0x5E);
        private static readonly Brush Grid = Brush(0x1C, 0x4F, 0x85);
        private static readonly Brush GridStrong = Brush(0x2A, 0x62, 0x99);
        private static readonly Brush Curve = Brush(0x7C, 0xE3, 0x8B);
        private static readonly Brush KeyFill = Brush(0x8D, 0xEB, 0xFF);
        private static readonly Brush KeySelected = Brush(0xFF, 0xD1, 0x66);
        private static readonly Typeface Face = new(new FontFamily("Microsoft YaHei UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        private readonly AnimationTimelinePanel _win;
        private int _dragTrack = -1;
        private int _dragKey = -1;
        private bool _draggingPlayhead;

        public TimelineCanvas(AnimationTimelinePanel win)
        {
            _win = win;
            ClipToBounds = true;
            Focusable = true;
            Cursor = Cursors.Cross;
        }

        private double AreaWidth => Math.Max(20, ActualWidth - Left - Right);
        internal double XForTime(double t) => Left + Math.Clamp(t, 0, _win._viewDuration) / _win._viewDuration * AreaWidth;
        internal double TimeForX(double x) => Math.Clamp((x - Left) / AreaWidth * _win._viewDuration, 0, _win._viewDuration);

        private (double Min, double Max) RangeFor(int track)
        {
            var c = Channels[track];
            if (track == 0) return (0, 1); // opacity keeps its natural 0..1 domain
            var keys = _win._tracks[track].Keys;
            if (keys.Count == 0) return (c.Min, c.Max);
            double lo = keys.Min(k => k.Value), hi = keys.Max(k => k.Value);
            double pad = track == 3 ? Math.Max(0.06, (hi - lo) * 0.35) : Math.Max(0.8, (hi - lo) * 0.35);
            return (lo - pad, hi + pad);
        }

        private double YForValue(int track, double value)
        {
            var (min, max) = RangeFor(track);
            if (max - min < 1e-9) max = min + 1;
            var rowTop = Top + track * RowH + 6;
            var rowBottom = Top + track * RowH + RowH - 6;
            return rowBottom - Math.Clamp((value - min) / (max - min), -0.25, 1.25) * (rowBottom - rowTop);
        }

        private double ValueForY(int track, double y)
        {
            var (min, max) = RangeFor(track);
            if (max - min < 1e-9) max = min + 1;
            var rowTop = Top + track * RowH + 6;
            var rowBottom = Top + track * RowH + RowH - 6;
            var f = Math.Clamp((rowBottom - y) / (rowBottom - rowTop), 0, 1);
            return min + f * (max - min);
        }

        private int RowAt(double y)
        {
            if (y < Top || y >= Top + 4 * RowH) return -1;
            return Math.Clamp((int)((y - Top) / RowH), 0, 3);
        }

        private (int Track, int Key)? KeyAt(Point p)
        {
            for (var ti = 0; ti < 4; ti++)
            {
                var keys = _win._tracks[ti].Keys;
                for (var ki = 0; ki < keys.Count; ki++)
                {
                    var x = XForTime(keys[ki].Time);
                    var y = YForValue(ti, keys[ki].Value);
                    if (Math.Abs(p.X - x) <= 7 && Math.Abs(p.Y - y) <= 7) return (ti, ki);
                }
            }
            return null;
        }

        private FormattedText Text(string text, double size, Brush brush, bool bold = false) =>
            new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                bold ? new Typeface(new FontFamily("Microsoft YaHei UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal) : Face,
                size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);

        protected override void OnRender(DrawingContext dc)
        {
            var w = ActualWidth;
            var h = ActualHeight;
            dc.DrawRectangle(PanelAlt, null, new Rect(0, 0, w, h));
            if (w < 220 || h < 100) return;

            var areaW = AreaWidth;
            var view = _win._viewDuration;
            // ruler
            dc.DrawRectangle(RulerBg, null, new Rect(Left, 0, areaW, Top));
            var step = view <= 3 ? 0.25 : view <= 6 ? 0.5 : 1.0;
            var tickCount = (int)Math.Round(view / step);
            for (var i = 0; i <= tickCount; i++)
            {
                var t = i * step;
                var x = XForTime(t);
                var major = i % 2 == 0;
                dc.DrawLine(new Pen(major ? GridStrong : Grid, 1), new Point(x, major ? 8 : 16), new Point(x, Top));
                if (major)
                {
                    var ft = Text(t.ToString("0.##", CultureInfo.InvariantCulture) + "s", 10.5, Muted);
                    dc.DrawText(ft, new Point(Math.Min(x + 3, w - ft.Width - 2), 6));
                }
            }

            for (var ti = 0; ti < 4; ti++)
            {
                var y0 = Top + ti * RowH;
                dc.DrawRectangle(ti % 2 == 0 ? RowEven : RowOdd, null, new Rect(0, y0, w, RowH));
                // labels
                var active = ti == _win._selectedTrack;
                dc.DrawText(Text(Channels[ti].Label + (active ? "  ●" : ""), 12.5, active ? Accent : (Brush)AnimationTimelinePanel.Text, active), new Point(12, y0 + 3));
                dc.DrawText(Text(Channels[ti].Hint, 10.5, Muted), new Point(12, y0 + 18));
                dc.DrawLine(new Pen(Border, 1), new Point(0, y0 + RowH - 0.5), new Point(w, y0 + RowH - 0.5));
                dc.DrawLine(new Pen(Border, 1), new Point(Left - 0.5, y0), new Point(Left - 0.5, y0 + RowH));

                // value-domain guide lines (min/mid/max)
                var (min, max) = RangeFor(ti);
                foreach (var f in new[] { 0.25, 0.5, 0.75 })
                {
                    var gy = Top + ti * RowH + 6 + f * (RowH - 12);
                    dc.DrawLine(new Pen(Grid, 0.6), new Point(Left, gy), new Point(Left + areaW, gy));
                }

                var keys = _win._tracks[ti].Keys;
                if (keys.Count == 0) continue;
                // curve
                var ordered = keys.OrderBy(k => k.Time).ToList();
                var lastT = Math.Min(_win._duration, view);
                if (lastT > 0.0001)
                {
                    var geo = new StreamGeometry();
                    using (var gc = geo.Open())
                    {
                        var first = true;
                        for (var px = 0.0; px <= areaW; px += 2)
                        {
                            var t = Math.Min(px / areaW * view, lastT);
                            var v = HudAnimate.SampleTrack(new HudAnimationTrack { Channel = _win._tracks[ti].Channel, Keys = ordered }, t);
                            var p = new Point(Left + px, YForValue(ti, v));
                            if (first) { gc.BeginFigure(p, false, false); first = false; }
                            else gc.LineTo(p, true, true);
                            if (px / areaW * view >= lastT) break;
                        }
                    }
                    geo.Freeze();
                    dc.DrawGeometry(null, new Pen(Curve, 1.5), geo);
                }
                // diamonds
                for (var ki = 0; ki < keys.Count; ki++)
                {
                    var k = keys[ki];
                    var p = new Point(XForTime(k.Time), YForValue(ti, k.Value));
                    var selected = ti == _win._selectedTrack && ki == _win._selectedKey;
                    var size = selected ? 6.2 : 5.0;
                    var diamond = new StreamGeometry();
                    using (var gc = diamond.Open())
                    {
                        gc.BeginFigure(new Point(p.X, p.Y - size), true, true);
                        gc.LineTo(new Point(p.X + size, p.Y), true, true);
                        gc.LineTo(new Point(p.X, p.Y + size), true, true);
                        gc.LineTo(new Point(p.X - size, p.Y), true, true);
                    }
                    diamond.Freeze();
                    dc.DrawGeometry(selected ? KeySelected : KeyFill, new Pen(selected ? Bg : (Brush)Brushes.Transparent, selected ? 1.5 : 0), diamond);
                }
            }

            // playhead
            var phx = XForTime(_win._playhead);
            dc.DrawLine(new Pen(Accent, 1.5), new Point(phx, 0), new Point(phx, Top + 4 * RowH));
            var tri = new StreamGeometry();
            using (var gc = tri.Open())
            {
                gc.BeginFigure(new Point(phx - 5, 0), true, true);
                gc.LineTo(new Point(phx + 5, 0), true, true);
                gc.LineTo(new Point(phx, 7), true, true);
            }
            tri.Freeze();
            dc.DrawGeometry(Accent, null, tri);
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            Focus();
            var p = e.GetPosition(this);
            if (p.X < Left || p.X > ActualWidth - Right) return;
            if (p.Y < Top)
            {
                _win.StopPlayback();
                _draggingPlayhead = true;
                _win.ScrubTo(TimeForX(p.X));
                CaptureMouse();
                e.Handled = true;
                return;
            }
            var hit = KeyAt(p);
            if (hit is { } h)
            {
                _win.StopPlayback();
                _win.SelectKeyOnly(h.Track, h.Key);
                _dragTrack = h.Track;
                _dragKey = h.Key;
                CaptureMouse();
                e.Handled = true;
                return;
            }
            var row = RowAt(p.Y);
            if (row < 0) return;
            _win.StopPlayback();
            if (e.ClickCount >= 2)
            {
                _draggingPlayhead = false;
                _win.AddKeyAt(row, TimeForX(p.X), ValueForY(row, p.Y));
            }
            else
            {
                _win.SelectTrackOnly(row);
                _draggingPlayhead = true;
                _win.ScrubTo(TimeForX(p.X));
                CaptureMouse();
            }
            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragTrack >= 0 && _dragKey >= 0)
            {
                var p = e.GetPosition(this);
                _win.DragKey(_dragTrack, _dragKey, TimeForX(p.X), ValueForY(_dragTrack, p.Y));
                _dragKey = _win._selectedKey;
                e.Handled = true;
            }
            else if (_draggingPlayhead)
            {
                var p = e.GetPosition(this);
                _win.ScrubTo(TimeForX(p.X));
                e.Handled = true;
            }
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            if (_dragTrack >= 0)
            {
                _win.CommitKeyDrag();
                _dragTrack = -1;
                _dragKey = -1;
                ReleaseMouseCapture();
                e.Handled = true;
            }
            else if (_draggingPlayhead)
            {
                _draggingPlayhead = false;
                ReleaseMouseCapture();
                e.Handled = true;
            }
        }
    }
}
