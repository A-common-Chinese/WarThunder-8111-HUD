// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;

namespace WtHud.UI.EditorWpf;

public sealed partial class EditorWindow
{
    private void OnOpenText(object sender, MouseButtonEventArgs e)
    {
        var win = new TextEditorWindow(_set) { Owner = this };
        win.ShowDialog();
    }

    private void OnOpenTheme(object sender, MouseButtonEventArgs e)
    {
        var win = new ThemeEditorWindow(_set) { Owner = this };
        win.ShowDialog();
    }
}

public sealed class TextRow
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
    /// <summary>Original expression/source shown read-only in 全部文本 (target units or 旧文本).</summary>
    public string Source { get; set; } = "";
    public bool IsTarget { get; set; }
}

public sealed class ColorRow
{
    public string Token { get; set; } = "";
    public string Value { get; set; } = "";
}

internal static class EditorUi
{
    // v1.0.3 theme sweep: legacy workbench pages/dialogs share the main editor's blue palette
    // (see Themes/Colors.xaml) so switching tabs no longer jumps from blue to dark grey.
    public static readonly Brush Background = new SolidColorBrush(Color.FromRgb(0x0A, 0x2E, 0x63));
    public static readonly Brush Panel = new SolidColorBrush(Color.FromRgb(0x0B, 0x34, 0x6B));
    public static readonly Brush Input = new SolidColorBrush(Color.FromRgb(0x08, 0x29, 0x58));
    public static readonly Brush Border = new SolidColorBrush(Color.FromRgb(0x2A, 0x62, 0x99));
    public static readonly Brush Text = new SolidColorBrush(Color.FromRgb(0xF5, 0xFB, 0xFF));
    public static readonly Brush Muted = new SolidColorBrush(Color.FromRgb(0x8F, 0xB9, 0xE0));
    public static readonly Brush Accent = new SolidColorBrush(Color.FromRgb(0x8D, 0xEB, 0xFF));
    public static readonly Brush Warning = new SolidColorBrush(Color.FromRgb(0xFF, 0xD1, 0x66));

    public static Button Button(string text)
    {
        var b = new Button
        {
            Content = text,
            Padding = new Thickness(12, 6, 12, 6),
            Margin = new Thickness(0, 0, 8, 0),
            Background = Panel,
            Foreground = Text,
            BorderBrush = Border,
        };
        // Prefer the main window's rounded SecondaryButton look when available.
        if (Application.Current?.MainWindow is System.Windows.FrameworkElement main
            && main.TryFindResource("SecondaryButton") is System.Windows.Style style)
            b.Style = style;
        return b;
    }
}

public sealed class TargetTextRow
{
    public string UnitId { get; set; } = "";
    public string Expression { get; set; } = "";
    public string Override { get; set; } = "";
}

public sealed class TextEditorWindow : Window
{
    private readonly HudCustomizationSet _set;
    private readonly bool _targetMode;
    private readonly ObservableCollection<TextRow> _rows = new();
    private readonly ObservableCollection<TargetTextRow> _targetRows = new();
    private readonly DataGrid _grid;

    public TextEditorWindow(HudCustomizationSet set)
    {
        _set = set;
        HudProject? project = null;
        if (set.ProjectMode)
        {
            try { project = HudProjectStore.Load(set.ProjectDirectory ?? set.BaseDirectory, persistConverted: false); }
            catch { }
        }
        if (project is not null)
        {
            void Walk(IEnumerable<HudUnitRecord> units)
            {
                foreach (var unit in units)
                {
                    var expr = unit.Data.TryGetValue("textExpression", out var e) ? e : "";
                    if (!string.IsNullOrWhiteSpace(expr) || !string.IsNullOrWhiteSpace(unit.Text))
                    {
                        var display = !string.IsNullOrWhiteSpace(expr) ? expr : "\"" + unit.Text + "\"";
                        var over = set.Text.Texts.TryGetValue(unit.Id, out var o) ? o : "";
                        _targetRows.Add(new TargetTextRow { UnitId = unit.Id, Expression = display, Override = over });
                    }
                    Walk(unit.Children);
                }
            }
            foreach (var module in project.Modules.Modules.Values.OrderBy(m => m.Id, StringComparer.Ordinal))
                Walk(module.Units);
        }
        _targetMode = set.ProjectMode && _targetRows.Count > 0;
        Title = _targetMode
            ? "全部文本 · 目标单元文本（留空=原表达式；覆盖写入 hud-modules.hudmodules）"
            : "全部文本 · 随模块保存（旧版 module.slot 文本覆盖）";
        Width = 980;
        Height = 650;
        Background = EditorUi.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        _grid = new DataGrid
        {
            AutoGenerateColumns = false,
            CanUserAddRows = false,
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            RowBackground = EditorUi.Input,
            AlternatingRowBackground = EditorUi.Panel,
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            Margin = new Thickness(12),
        };
        if (_targetMode)
        {
            _grid.ItemsSource = _targetRows;
            _grid.Columns.Add(new DataGridTextColumn
            {
                Header = "单元 ID（只读）",
                Binding = new System.Windows.Data.Binding(nameof(TargetTextRow.UnitId)),
                IsReadOnly = true,
                Width = new DataGridLength(1.5, DataGridLengthUnitType.Star),
            });
            _grid.Columns.Add(new DataGridTextColumn
            {
                Header = "原表达式（只读；空白覆盖=使用原表达式）",
                Binding = new System.Windows.Data.Binding(nameof(TargetTextRow.Expression)),
                IsReadOnly = true,
                Width = new DataGridLength(1.7, DataGridLengthUnitType.Star),
            });
            _grid.Columns.Add(new DataGridTextColumn
            {
                Header = "覆盖文本（字面量，留空=原样）",
                Binding = new System.Windows.Data.Binding(nameof(TargetTextRow.Override))
                {
                    UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged,
                },
                Width = new DataGridLength(1.5, DataGridLengthUnitType.Star),
            });
        }
        else
        {
            foreach (var pair in set.Text.Texts.OrderBy(p => p.Key, StringComparer.Ordinal))
                _rows.Add(new TextRow { Key = pair.Key, Value = pair.Value });
            _grid.ItemsSource = _rows;
            _grid.Columns.Add(new DataGridTextColumn { Header = "Key（module.slot）", Binding = new System.Windows.Data.Binding(nameof(TextRow.Key)) { UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged }, Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
            _grid.Columns.Add(new DataGridTextColumn { Header = "文本", Binding = new System.Windows.Data.Binding(nameof(TextRow.Value)) { UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged }, Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        }

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 12, 12, 0) };
        if (_targetMode)
        {
            var clear = EditorUi.Button("清空全部覆盖（恢复原表达式）");
            clear.Click += (_, _) =>
            {
                foreach (var row in _targetRows) row.Override = "";
                _grid.Items.Refresh();
            };
            bar.Children.Add(clear);
            bar.Children.Add(new TextBlock
            {
                Text = "  AOA / IAS / FUEL 等标签与数值格式都在这里；例如把 \"IAS\" 改成 \"SPD\"，或把 fmt(...) 改成固定字面量。",
                Foreground = EditorUi.Muted,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(4, 0, 0, 0),
            });
        }
        else
        {
            var add = EditorUi.Button("新增一行");
            add.Click += (_, _) => _rows.Add(new TextRow());
            var del = EditorUi.Button("删除选中");
            del.Click += (_, _) => { if (_grid.SelectedItem is TextRow row) _rows.Remove(row); };
            bar.Children.Add(add);
            bar.Children.Add(del);
        }
        var save = EditorUi.Button("保存");
        save.Background = EditorUi.Accent;
        save.Foreground = new SolidColorBrush(Color.FromRgb(0x0D, 0x20, 0x18));
        save.Click += (_, _) => Save();
        bar.Children.Add(save);

        var root = new DockPanel();
        DockPanel.SetDock(bar, Dock.Top);
        root.Children.Add(bar);
        root.Children.Add(_grid);
        Content = root;
    }

    private void Save()
    {
        if (_targetMode)
        {
            var targetIds = _targetRows.Select(r => r.UnitId).ToHashSet(StringComparer.Ordinal);
            var texts = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pair in _set.Text.Texts)
                if (!targetIds.Contains(pair.Key)) texts[pair.Key] = pair.Value;
            foreach (var row in _targetRows)
                if (!string.IsNullOrEmpty(row.Override)) texts[row.UnitId] = row.Override;
            _set.Text.Texts = texts;
        }
        else
        {
            var texts = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var row in _rows)
            {
                var key = row.Key.Trim();
                if (key.Length > 0) texts[key] = row.Value;
            }
            _set.Text.Texts = texts;
        }
        var error = _set.SaveAll();
        if (error is not null)
        {
            MessageBox.Show(error, "保存失败", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        WtHud.Customization.HudReloadSignal.Notify();
        var count = _targetMode ? _targetRows.Count(r => !string.IsNullOrEmpty(r.Override)) : _rows.Count;
        MessageBox.Show(_targetMode
            ? "文本已保存（" + count + " 条覆盖）；重启 HUD 后生效。"
            : "文本已保存。", "全部文本", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}

public sealed class ThemeEditorWindow : Window
{
    private readonly HudCustomizationSet _set;
    private readonly ComboBox _themes;
    private readonly DataGrid _grid;
    private ObservableCollection<ColorRow> _rows = new();

    public ThemeEditorWindow(HudCustomizationSet set)
    {
        _set = set;
        Title = "全局主题 · hud-color.hudcolor";
        Width = 820;
        Height = 620;
        Background = EditorUi.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _themes = new ComboBox { Width = 260, Margin = new Thickness(12), Background = EditorUi.Input, Foreground = EditorUi.Text };
        foreach (var id in _set.Theme.Themes.Keys.OrderBy(k => k, StringComparer.Ordinal)) _themes.Items.Add(id);
        _themes.SelectedItem = _set.ActiveThemeId is { } active && _set.Theme.Themes.ContainsKey(active) ? active : "default";
        _themes.SelectionChanged += (_, _) => LoadTheme();

        _grid = new DataGrid
        {
            AutoGenerateColumns = false,
            CanUserAddRows = false,
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            RowBackground = EditorUi.Input,
            AlternatingRowBackground = EditorUi.Panel,
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            Margin = new Thickness(12, 0, 12, 12),
        };
        _grid.Columns.Add(new DataGridTextColumn { Header = "颜色 token", Binding = new System.Windows.Data.Binding(nameof(ColorRow.Token)) { UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged }, Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "值（#RRGGBB / 主题名）", Binding = new System.Windows.Data.Binding(nameof(ColorRow.Value)) { UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged }, Width = new DataGridLength(1, DataGridLengthUnitType.Star) });

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 0, 12, 0) };
        var add = EditorUi.Button("新增颜色");
        add.Click += (_, _) => _rows.Add(new ColorRow());
        var del = EditorUi.Button("删除选中");
        del.Click += (_, _) => { if (_grid.SelectedItem is ColorRow row) _rows.Remove(row); };
        var save = EditorUi.Button("保存");
        save.Background = EditorUi.Accent;
        save.Foreground = new SolidColorBrush(Color.FromRgb(0x0D, 0x20, 0x18));
        save.Click += (_, _) => Save();
        bar.Children.Add(add);
        bar.Children.Add(del);
        bar.Children.Add(save);

        var top = new StackPanel { Orientation = Orientation.Horizontal };
        top.Children.Add(new TextBlock { Text = "主题", Foreground = EditorUi.Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) });
        top.Children.Add(_themes);

        var root = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(bar, Dock.Top);
        root.Children.Add(top);
        root.Children.Add(bar);
        root.Children.Add(_grid);
        Content = root;
        LoadTheme();
    }

    private void LoadTheme()
    {
        if (_themes.SelectedItem is not string id || !_set.Theme.Themes.TryGetValue(id, out var tokens)) return;
        _rows = new ObservableCollection<ColorRow>(tokens.Colors
            .OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => new ColorRow { Token = p.Key, Value = p.Value }));
        _grid.ItemsSource = _rows;
    }

    private void Save()
    {
        if (_themes.SelectedItem is not string id || !_set.Theme.Themes.TryGetValue(id, out var tokens)) return;
        var colors = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in _rows)
        {
            var token = row.Token.Trim();
            if (token.Length > 0) colors[token] = row.Value;
        }
        tokens.Colors = colors;
        var error = _set.SaveAll();
        if (error is not null)
        {
            MessageBox.Show(error, "保存失败", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        WtHud.Customization.HudReloadSignal.Notify();
        MessageBox.Show("主题已保存。", "全局主题", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
