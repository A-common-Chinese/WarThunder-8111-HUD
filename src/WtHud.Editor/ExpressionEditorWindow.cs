// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;
using WtHud.Telemetry;

namespace WtHud.UI.EditorWpf;

public enum ExpressionContext { General, Visibility, Animation }

/// <summary>Expression page palette: mirrors the main editor theme (Themes/Colors.xaml) so dialogs match the workbench.</summary>
internal static class Pal
{
    private static Brush T(string key, byte r, byte g, byte b) =>
        Application.Current?.TryFindResource(key) as Brush ?? new SolidColorBrush(Color.FromRgb(r, g, b));

    public static readonly Brush Background = T("WindowBackgroundBrush", 0x0A, 0x2E, 0x63);
    public static readonly Brush Header = T("HeaderBrush", 0x0B, 0x34, 0x6B);
    public static readonly Brush TitleBar = T("TitleBarBrush", 0x08, 0x29, 0x58);
    public static readonly Brush Panel = T("PanelBrush", 0x0B, 0x34, 0x6B);
    public static readonly Brush PanelAlt = T("PanelAltBrush", 0x12, 0x48, 0x8E);
    public static readonly Brush Input = T("InputBrush", 0x08, 0x29, 0x58);
    public static readonly Brush Raised = T("RaisedBrush", 0x0D, 0x3A, 0x79);
    public static readonly Brush Selection = T("SelectionBrush", 0x1A, 0x5A, 0x9E);
    public static readonly Brush Border = T("BorderStrongBrush", 0x6F, 0xB9, 0xF0);
    public static readonly Brush Divider = T("DividerBrush", 0x24, 0x55, 0x7F);
    public static readonly Brush Text = T("TextBrush", 0xF5, 0xFB, 0xFF);
    public static readonly Brush Muted = T("TextMutedBrush", 0x8F, 0xB9, 0xE0);
    public static readonly Brush Accent = T("AccentBrush", 0x8D, 0xEB, 0xFF);
    public static readonly Brush Success = T("SuccessBrush", 0x7C, 0xE3, 0x8B);
    public static readonly Brush Danger = T("DangerBrush", 0xFF, 0x6B, 0x6B);
}

/// <summary>
/// 表达式二级编辑页（IDE 式）：多行编辑/粘贴、变量与函数插入、常用模板、样例试算。
/// 由 Inspector 的表达式/显示条件按钮打开；保存后写回原字段并自动进入预览。
/// </summary>
internal sealed class ExpressionEditorWindow : Window
{
    private sealed record TemplateChoice(string Group, string Name, string Expression, string Description)
    {
        public override string ToString() => Name;
    }

    private sealed record SymbolChoice(string Name, string Hint, bool IsFunction)
    {
        public override string ToString() => Name + (IsFunction ? "()" : "") + "  —  " + Hint;
    }

    private static readonly IReadOnlyList<TemplateChoice> AllTemplates = new List<TemplateChoice>
    {
        new("显示（瞄准）", "瞄准时隐藏（!aim_active）", "!aim_active", "推荐：aim_active=true 表示当前处于瞄准视角；等价旧 Aim.Visible=false"),
        new("显示（瞄准）", "瞄准时显示（aim_active）", "aim_active", "只在瞄准视角显示"),
        new("显示（瞄准）", "瞄准时隐藏（aim_blend）", "aim_blend <= 0.5", "兼容写法：aim_blend 0=正常，1=完全瞄准（>0.5 视为瞄准）"),
        new("显示（瞄准）", "瞄准时显示（aim_blend）", "aim_blend > 0.5", "过渡值 >0.5 显示；需要精确阈值时用 aim_blend"),
        new("显示（姿态）", "仅在空中", "inflight", "起飞/飞行中显示"),
        new("显示（姿态）", "仅地面", "!inflight", "未起飞时显示"),
        new("显示（姿态）", "起落架放下时显示", "gear_down", "起落架放下时为 true"),
        new("显示（告警）", "地形告警时显示", "alert_terrain_impact", "地形撞击预测告警生效时显示"),
        new("显示（告警）", "地形告警时隐藏", "!alert_terrain_impact", "没有地形告警时显示"),
        new("显示（告警）", "失速告警时显示", "alert_stall", "失速告警生效时显示"),
        new("显示（数值）", "速度超过 300 km/h", "ias > 300", "ias 单位 km/h"),
        new("显示（组合）", "空中且未瞄准", "inflight && aim_blend <= 0.5", "常用：仅正常飞行视角（非瞄准）显示"),
        new("动画（触发）", "告警触发", "alert_terrain_impact", "用作动画 gate / 默认状态的 trigger"),
        new("动画（触发）", "失速触发", "alert_stall", "失速告警触发"),
        new("动画（触发）", "进入瞄准触发", "aim_blend > 0.5", "开始瞄准时触发"),
        new("动画（条件）", "速度高于 300", "ias > 300", "用于动画条件 / 状态条件"),
        new("动画（条件）", "过载大于 4G", "ny > 4", "ny 为法向过载"),
        new("通用", "格式化速度", "fmt(ias, 0) + ' km/h'", "fmt 数值取 0 位小数；文本用单引号"),
        new("通用", "取整高度", "fmt(alt, 0)", "四舍五入到整数"),
        new("通用", "限制范围示例", "clamp(ny, -3, 9)", "把数字限制在 -3..9"),
        new("通用", "文字转大写", "upper(vehicle_type)", "文本函数"),
    };

    private static readonly (string Name, string Hint)[] FunctionSymbols =
    {
        ("fmt", "fmt(数值, 小数位) → 文本；如 fmt(ias, 0)"),
        ("abs", "abs(x) 绝对值"),
        ("min", "min(a, b) 取较小"),
        ("max", "max(a, b) 取较大"),
        ("clamp", "clamp(x, min, max)"),
        ("round", "round(x) 四舍五入"),
        ("floor", "floor(x) 向下取整"),
        ("ceil", "ceil(x) 向上取整"),
        ("sqrt", "sqrt(x) 平方根"),
        ("pow", "pow(a, b) 幂"),
        ("sign", "sign(x) 符号"),
        ("str", "str(x) 转文本"),
        ("upper", "upper(text) 转大写"),
        ("lower", "lower(text) 转小写"),
        ("len", "len(text) 文本长度"),
    };

    private readonly string _dataDir;
    private readonly IReadOnlyCollection<string> _allowedNames;
    private readonly List<SymbolChoice> _allSymbols;
    private readonly TextBox _editor;
    private readonly ListBox _symbolList;
    private readonly ListBox _templateList;
    private readonly TextBox _search;
    private readonly ComboBox _scenario;
    private readonly TextBlock _result;
    private readonly TextBlock _templateHint;

    public string Expression { get; private set; }

    public ExpressionEditorWindow(string fieldLabel, string initial, string dataDir, ExpressionContext context)
    {
        _dataDir = dataDir;
        Expression = initial ?? "";
        Title = "编辑表达式 · " + fieldLabel;
        Width = 1080;
        Height = 700;
        MinWidth = 900;
        MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        Background = Pal.Background;
        Foreground = Pal.Text;
        FontFamily = new FontFamily("Microsoft YaHei UI");
        FontSize = 12.5;
        Resources[typeof(ComboBoxItem)] = BlueItemStyle(typeof(ComboBoxItem));
        Resources[typeof(ListBoxItem)] = BlueItemStyle(typeof(ListBoxItem));

        _allSymbols = BuildSymbols();
        _allowedNames = new HashSet<string>(_allSymbols.Where(s => !s.IsFunction).Select(s => s.Name),
            StringComparer.OrdinalIgnoreCase);

        var root = new DockPanel();

        // ---- header ----
        var header = new DockPanel { Margin = new Thickness(14, 10, 14, 8) };
        var title = new TextBlock
        {
            Text = "编辑表达式 · " + fieldLabel, FontWeight = FontWeights.SemiBold, FontSize = 15, Foreground = Pal.Text,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var hint = new TextBlock
        {
            Text = "可直接粘贴整段公式 · 双击左侧变量/函数插入 · 选模板会替换编辑区内容 · Ctrl+Enter 保存 · Esc 取消",
            Foreground = Pal.Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0),
        };
        var headerStack = new StackPanel { Orientation = Orientation.Horizontal };
        headerStack.Children.Add(title);
        headerStack.Children.Add(hint);
        header.Children.Add(headerStack);
        var headerBorder = new Border
        {
            Background = Pal.Header, BorderBrush = Pal.Divider, BorderThickness = new Thickness(0, 0, 0, 1),
            Child = header,
        };
        root.Children.Add(headerBorder);
        DockPanel.SetDock(headerBorder, Dock.Top);

        // ---- footer ----
        var footer = new DockPanel { Margin = new Thickness(14, 8, 14, 8) };
        var saveButton = MakeButton("保存表达式", true);
        saveButton.Width = 110;
        saveButton.Click += (_, _) => TrySave();
        var cancelButton = MakeButton("取消", false);
        cancelButton.Width = 76;
        cancelButton.Click += (_, _) => { DialogResult = false; };
        DockPanel.SetDock(saveButton, Dock.Right);
        DockPanel.SetDock(cancelButton, Dock.Right);
        footer.Children.Add(saveButton);
        footer.Children.Add(cancelButton);
        footer.Children.Add(new TextBlock
        {
            Text = "保存后写回原字段并进入预览（旧按钮保留）。试算使用内置样例数据（不是实机遥测）；结果仅供参考，实机以 8111 数据为准。",
            Foreground = Pal.Muted, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 2, 12, 2),
        });
        var footerBorder = new Border
        {
            Background = Pal.TitleBar, BorderBrush = Pal.Divider, BorderThickness = new Thickness(0, 1, 0, 0),
            Child = footer,
        };
        root.Children.Add(footerBorder);
        DockPanel.SetDock(footerBorder, Dock.Bottom);

        // ---- left column: templates + symbols ----
        var left = new Grid { Width = 300, Margin = new Thickness(14, 0, 10, 0) };
        left.RowDefinitions.Add(new RowDefinition { Height = new GridLength(2, GridUnitType.Star) });
        left.RowDefinitions.Add(new RowDefinition { Height = new GridLength(3, GridUnitType.Star) });

        var templateBox = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var templateTitle = new TextBlock { Text = "常用模板（替换编辑区）", Foreground = Pal.Muted, Margin = new Thickness(0, 0, 0, 4) };
        DockPanel.SetDock(templateTitle, Dock.Top);
        templateBox.Children.Add(templateTitle);
        _templateHint = new TextBlock { Text = "选一个模板查看说明；双击套用", Foreground = Pal.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0), FontSize = 11.5 };
        DockPanel.SetDock(_templateHint, Dock.Bottom);
        templateBox.Children.Add(_templateHint);
        _templateList = new ListBox
        {
            Background = Pal.Input, Foreground = Pal.Text, BorderBrush = Pal.Border,
            ItemsSource = OrderedTemplates(context).Select(t => t.Group + " · " + t.Name).ToList(),
            FontSize = 12,
        };
        _templateList.SelectionChanged += (_, _) =>
        {
            var idx = _templateList.SelectedIndex;
            if (idx >= 0 && idx < _orderedTemplates.Count)
            {
                var t = _orderedTemplates[idx];
                _templateHint.Text = t.Description + "\n" + t.Expression;
            }
        };
        _templateList.MouseDoubleClick += (_, _) => ApplyTemplate();
        templateBox.Children.Add(_templateList);
        var templateCard = new Border
        {
            Background = Pal.Panel, BorderBrush = Pal.Border, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8), Padding = new Thickness(10), Child = templateBox,
        };
        Grid.SetRow(templateCard, 0);
        left.Children.Add(templateCard);

        var symbolBox = new DockPanel();
        var symbolHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        var symbolTitle = new TextBlock { Text = "变量 / 函数（双击插入到光标处）", Foreground = Pal.Muted };
        var insertButton = MakeButton("插入", false);
        insertButton.Padding = new Thickness(8, 2, 8, 2);
        insertButton.Click += (_, _) => InsertSelectedSymbol();
        DockPanel.SetDock(insertButton, Dock.Right);
        symbolHeader.Children.Add(insertButton);
        symbolHeader.Children.Add(symbolTitle);
        DockPanel.SetDock(symbolHeader, Dock.Top);
        symbolBox.Children.Add(symbolHeader);
        _search = new TextBox
        {
            Background = Pal.Input, Foreground = Pal.Text, BorderBrush = Pal.Border,
            Padding = new Thickness(6, 3, 6, 3), Margin = new Thickness(0, 0, 0, 4),
            ToolTip = "搜索变量名 / 说明，例如 aim、alert、速度、inflight",
        };
        _search.TextChanged += (_, _) => RebuildSymbols();
        DockPanel.SetDock(_search, Dock.Top);
        symbolBox.Children.Add(_search);
        _symbolList = new ListBox
        {
            Background = Pal.Input, Foreground = Pal.Text, BorderBrush = Pal.Border,
            FontSize = 11.5,
        };
        _symbolList.MouseDoubleClick += (_, _) => InsertSelectedSymbol();
        symbolBox.Children.Add(_symbolList);
        var symbolCard = new Border
        {
            Background = Pal.Panel, BorderBrush = Pal.Border, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8), Padding = new Thickness(10), Margin = new Thickness(0, 8, 0, 0),
            Child = symbolBox,
        };
        Grid.SetRow(symbolCard, 1);
        left.Children.Add(symbolCard);
        root.Children.Add(left);
        DockPanel.SetDock(left, Dock.Left);
        RebuildSymbols();

        // ---- right column: editor + test ----
        var right = new Grid { Margin = new Thickness(0, 0, 14, 0) };
        right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        right.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var templateBar = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        var applyTemplate = MakeButton("套用模板", false);
        applyTemplate.Click += (_, _) => ApplyTemplate();
        DockPanel.SetDock(applyTemplate, Dock.Right);
        templateBar.Children.Add(applyTemplate);
        var templateRow = new StackPanel { Orientation = Orientation.Horizontal };
        templateRow.Children.Add(new TextBlock { Text = "模板", Foreground = Pal.Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
        var templateCombo = new ComboBox
        {
            Width = 260, Background = Pal.Input, Foreground = Pal.Text, BorderBrush = Pal.Border,
            ItemsSource = _orderedTemplates.Select(t => t.Group + " · " + t.Name).ToList(),
        };
        templateCombo.SelectionChanged += (_, _) =>
        {
            if (templateCombo.SelectedIndex >= 0) _templateList.SelectedIndex = templateCombo.SelectedIndex;
        };
        templateRow.Children.Add(templateCombo);
        templateBar.Children.Add(templateRow);
        Grid.SetRow(templateBar, 0);
        right.Children.Add(templateBar);

        _editor = new TextBox
        {
            Text = Expression,
            AcceptsReturn = true,
            AcceptsTab = true,
            TextWrapping = TextWrapping.NoWrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 15,
            Background = Pal.Input,
            Foreground = Pal.Text,
            CaretBrush = Pal.Text,
            BorderBrush = Pal.Border,
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(0, 0, 0, 8),
        };
        Grid.SetRow(_editor, 1);
        right.Children.Add(_editor);

        var testBar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
        testBar.Children.Add(new TextBlock { Text = "试算样例", Foreground = Pal.Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
        _scenario = new ComboBox
        {
            Width = 230, Background = Pal.Input, Foreground = Pal.Text, BorderBrush = Pal.Border,
            ItemsSource = new[] { "巡航（inflight=true）", "瞄准（aim_blend=1）", "地面（inflight=false）", "地形告警（alert_terrain_impact=true）" },
            SelectedIndex = 0,
        };
        testBar.Children.Add(_scenario);
        var testButton = MakeButton("试算", true);
        testButton.Margin = new Thickness(8, 0, 0, 0);
        testButton.Click += (_, _) => RunTest();
        testBar.Children.Add(testButton);
        var clearButton = MakeButton("清空", false);
        clearButton.Margin = new Thickness(6, 0, 0, 0);
        clearButton.Click += (_, _) => { _editor.Text = ""; _editor.Focus(); _result.Text = ""; };
        testBar.Children.Add(clearButton);
        Grid.SetRow(testBar, 2);
        right.Children.Add(testBar);

        _result = new TextBlock
        {
            Text = "", Foreground = Pal.Muted, TextWrapping = TextWrapping.Wrap,
            FontFamily = new FontFamily("Consolas"), FontSize = 12.5, MinHeight = 42,
        };
        Grid.SetRow(_result, 3);
        right.Children.Add(_result);

        root.Children.Add(right);
        Content = root;

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { DialogResult = false; e.Handled = true; }
            else if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Control) != 0) { TrySave(); e.Handled = true; }
        };
        Loaded += (_, _) =>
        {
            _editor.Focus();
            _editor.CaretIndex = _editor.Text.Length;
        };
    }

    private readonly List<TemplateChoice> _orderedTemplates = new();

    private List<TemplateChoice> OrderedTemplates(ExpressionContext context)
    {
        if (_orderedTemplates.Count > 0) return _orderedTemplates;
        string[] preferred = context switch
        {
            ExpressionContext.Visibility => new[] { "显示", "通用" },
            ExpressionContext.Animation => new[] { "动画", "显示", "通用" },
            _ => new[] { "通用", "显示", "动画" },
        };
        foreach (var group in preferred)
            _orderedTemplates.AddRange(AllTemplates.Where(t => t.Group.StartsWith(group, StringComparison.Ordinal)));
        foreach (var t in AllTemplates)
            if (!_orderedTemplates.Contains(t)) _orderedTemplates.Add(t);
        return _orderedTemplates;
    }

    private List<SymbolChoice> BuildSymbols()
    {
        var result = new List<SymbolChoice>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(string name, string hint, bool isFunction = false)
        {
            if (string.IsNullOrWhiteSpace(name) || !seen.Add(name)) return;
            result.Add(new SymbolChoice(name, hint, isFunction));
        }
        Add("aim_active", "瞄准中：true=当前处于瞄准视角（aim_blend > 0.5）；显示条件推荐用 !aim_active / aim_active");
        Add("aim_blend", "瞄准混合：0=正常视角 … 1=完全瞄准；过渡值可做渐变/精确阈值");
        Add("inflight", "是否在空中（true=飞行中）");
        Add("gear_down", "起落架是否放下");
        foreach (var v in HudStateMachines.Outputs)
            Add(v.Id, string.IsNullOrWhiteSpace(v.Description) ? v.Label : v.Label + " · " + v.Description);
        foreach (var name in HudRuntimeVariables.Names)
            Add(name, "运行时变量");
        foreach (var name in HudClockVariables.Create().Keys)
            Add(name, "时钟变量");
        try
        {
            foreach (var name in HudVariableStore.Load(_dataDir).ToVariables().Keys)
                Add(name, "自定义变量 / 状态机");
        }
        catch { }
        foreach (var f in HudFieldCatalog.Fields)
            Add(f.Name, (string.IsNullOrWhiteSpace(f.Label) ? "" : f.Label + (string.IsNullOrWhiteSpace(f.Unit) ? "" : " [" + f.Unit + "]") + " · ") + f.Description);
        foreach (var (name, hint) in FunctionSymbols)
            Add(name, hint, isFunction: true);
        return result;
    }

    private void RebuildSymbols()
    {
        if (_symbolList is null) return;
        var q = _search?.Text?.Trim() ?? "";
        _symbolList.ItemsSource = _allSymbols
            .Where(s => q.Length == 0 || s.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || s.Hint.Contains(q, StringComparison.OrdinalIgnoreCase))
            .Select(s => s.ToString())
            .ToList();
    }

    private void InsertSelectedSymbol()
    {
        if (_symbolList.SelectedIndex < 0) return;
        var q = _search?.Text?.Trim() ?? "";
        var filtered = _allSymbols
            .Where(s => q.Length == 0 || s.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || s.Hint.Contains(q, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (_symbolList.SelectedIndex >= filtered.Count) return;
        var sym = filtered[_symbolList.SelectedIndex];
        InsertAtCaret(sym.IsFunction ? sym.Name + "()" : sym.Name, sym.IsFunction ? 1 : 0);
    }

    private void InsertAtCaret(string text, int caretBackFromEnd)
    {
        var start = _editor.SelectionStart;
        var len = _editor.SelectionLength;
        var current = _editor.Text;
        _editor.Text = current[..start] + text + current[(start + len)..];
        _editor.CaretIndex = start + text.Length - caretBackFromEnd;
        _editor.Focus();
        _result.Text = "";
    }

    private void ApplyTemplate()
    {
        var idx = _templateList.SelectedIndex;
        if (idx < 0 || idx >= _orderedTemplates.Count)
        {
            if (_templateList.Items.Count > 0) { idx = 0; _templateList.SelectedIndex = 0; }
            else return;
        }
        var t = _orderedTemplates[idx];
        _editor.Text = t.Expression;
        _editor.CaretIndex = _editor.Text.Length;
        _editor.Focus();
        _result.Text = "已套用模板「" + t.Name + "」，可继续修改后试算/保存。";
        _result.Foreground = Pal.Muted;
    }

    private (HudEvalContext Eval, HashSet<string> Allowed)? BuildSampleEval(out string error)
    {
        error = "";
        try
        {
            int scenario = Math.Max(0, _scenario.SelectedIndex);
            bool inFlight = scenario != 2;
            bool terrain = scenario == 3;
            var snapshot = new TelemetrySnapshot
            {
                Valid = true,
                InFlight = inFlight,
                IasKmh = inFlight ? 450 : 0,
                Mach = inFlight ? 0.42 : 0,
                AltM = inFlight ? 1200 : 0,
            };
            var runtime = new HudRuntimeState
            {
                TerrainImpact = terrain,
                TerrainImpactTtiS = terrain ? 1.2 : double.NaN,
                TerrainImpactSteady = false,
                GearDown = false,
            };
            var vars = new Dictionary<string, HudValue>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in HudVariableStore.Load(_dataDir)
                         .Merge(HudRuntimeVariables.Create(HudClockVariables.Create(), runtime)))
                vars[pair.Key] = pair.Value;
            vars["aim_blend"] = HudValue.FromNumber(scenario == 1 ? 1 : 0);
            vars["aim_active"] = HudValue.FromBool(scenario == 1);
            var eval = new HudEvalContext { Snapshot = snapshot, Variables = vars };
            var allowed = new HashSet<string>(_allowedNames, StringComparer.OrdinalIgnoreCase);
            foreach (var k in vars.Keys) allowed.Add(k);
            return (eval, allowed);
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return null;
        }
    }

    private void RunTest()
    {
        var expr = _editor.Text.Trim();
        if (expr.Length == 0)
        {
            _result.Text = "表达式为空（保存=清空该字段）。";
            _result.Foreground = Pal.Muted;
            return;
        }
        var sample = BuildSampleEval(out var buildError);
        if (sample is null)
        {
            _result.Text = "样例环境构建失败：" + buildError;
            _result.Foreground = Pal.Danger;
            return;
        }
        try
        {
            var compiled = HudExpression.CompileCached(expr, sample.Value.Allowed);
            var value = compiled.Evaluate(sample.Value.Eval);
            _result.Text = "✓ 编译通过 · 样例结果：" + value.AsText() + "    （场景：" + _scenario.SelectedItem + "；样例值不代表实机）";
            _result.Foreground = Pal.Success;
        }
        catch (HudExpressionException ex)
        {
            _result.Text = "✗ " + ex.Message;
            _result.Foreground = Pal.Danger;
        }
        catch (Exception ex)
        {
            _result.Text = "✗ " + ex.Message;
            _result.Foreground = Pal.Danger;
        }
    }

    private void TrySave()
    {
        var expr = _editor.Text.Trim();
        if (expr.Length > 0)
        {
            var sample = BuildSampleEval(out _);
            if (sample is not null)
            {
                try { HudExpression.CompileCached(expr, sample.Value.Allowed); }
                catch (HudExpressionException ex)
                {
                    _result.Text = "✗ 保存前编译失败：" + ex.Message;
                    _result.Foreground = Pal.Danger;
                    _editor.Focus();
                    return;
                }
            }
        }
        Expression = expr;
        DialogResult = true;
    }

    private static Style BlueItemStyle(Type target)
    {
        var style = new Style(target);
        style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(Control.ForegroundProperty, Pal.Text));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8, 4, 8, 4)));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Control.BackgroundProperty, Pal.Raised));
        style.Triggers.Add(hover);
        var selected = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
        selected.Setters.Add(new Setter(Control.BackgroundProperty, Pal.Selection));
        selected.Setters.Add(new Setter(Control.ForegroundProperty, Pal.Text));
        style.Triggers.Add(selected);
        return style;
    }

    private static Button MakeButton(string text, bool primary)
    {
        var b = new Button
        {
            Content = text,
            Padding = new Thickness(10, 4, 10, 4),
            Margin = new Thickness(6, 0, 0, 0),
        };
        // Reuse the main window's rounded cyan/blue button styles so dialogs match the workbench.
        var main = Application.Current?.MainWindow as FrameworkElement;
        var style = main?.TryFindResource(primary ? "PrimaryButton" : "SecondaryButton") as Style;
        if (style is not null) b.Style = style;
        else
        {
            b.Background = primary ? Pal.Accent : Pal.Raised;
            b.Foreground = primary ? Pal.TitleBar : Pal.Text;
            b.BorderBrush = Pal.Border;
            b.BorderThickness = new Thickness(1);
        }
        return b;
    }
}
