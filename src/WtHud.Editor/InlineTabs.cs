// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using WtHud.Customization;
using WtHud.Engine;

namespace WtHud.UI.EditorWpf;

public sealed partial class EditorWindow
{
    private ObservableCollection<TextRow> _textRows = new();
    private ObservableCollection<ColorRow> _colorRows = new();
    private bool _themeLoading;
    private bool _inlineTextTargetMode;

    private void InitInlineTabs()
    {
        _inlineTextTargetMode = false;
        _textRows = new ObservableCollection<TextRow>();
        if (_set.ProjectMode)
        {
            try
            {
                var project = HudProjectStore.Load(_set.ProjectDirectory ?? _set.BaseDirectory, persistConverted: false);
                var targetIds = new HashSet<string>(StringComparer.Ordinal);
                void Walk(IEnumerable<HudUnitRecord> units)
                {
                    foreach (var unit in units)
                    {
                        var expr = unit.Data.TryGetValue("textExpression", out var e) ? e : "";
                        if (!string.IsNullOrWhiteSpace(expr) || !string.IsNullOrWhiteSpace(unit.Text))
                        {
                            targetIds.Add(unit.Id);
                            _textRows.Add(new TextRow
                            {
                                Key = unit.Id,
                                Source = !string.IsNullOrWhiteSpace(expr) ? expr : "\"" + unit.Text + "\"",
                                Value = _set.Text.Texts.TryGetValue(unit.Id, out var o) ? o : "",
                                IsTarget = true,
                            });
                        }
                        Walk(unit.Children);
                    }
                }
                foreach (var module in project.Modules.Modules.Values.OrderBy(m => m.Id, StringComparer.Ordinal))
                    Walk(module.Units);
                foreach (var pair in _set.Text.Texts.OrderBy(p => p.Key, StringComparer.Ordinal))
                    if (!targetIds.Contains(pair.Key))
                        _textRows.Add(new TextRow { Key = pair.Key, Source = "旧文本", Value = pair.Value });
                _inlineTextTargetMode = _textRows.Any(r => r.IsTarget);
            }
            catch
            {
                _inlineTextTargetMode = false;
                _textRows = new ObservableCollection<TextRow>();
            }
        }
        if (!_inlineTextTargetMode)
        {
            _textRows = new ObservableCollection<TextRow>(_set.Text.Texts
                .OrderBy(p => p.Key, StringComparer.Ordinal)
                .Select(p => new TextRow { Key = p.Key, Value = p.Value, Source = "旧文本" }));
        }
        TextGrid.ItemsSource = _textRows;
        if (TextGrid.Columns.Count > 0) TextGrid.Columns[0].IsReadOnly = _inlineTextTargetMode;
        if (TextAddButton is not null) TextAddButton.Visibility = _inlineTextTargetMode ? Visibility.Collapsed : Visibility.Visible;
        if (TextDeleteButton is not null) TextDeleteButton.Visibility = _inlineTextTargetMode ? Visibility.Collapsed : Visibility.Visible;
        if (TextModeHint is not null)
            TextModeHint.Text = _inlineTextTargetMode
                ? "目标单元文本：在“文本 / 覆盖文本”列填字面量即覆盖（留空=原表达式）；AOA/IAS/FUEL 等标签都在这里"
                : "旧版文本覆盖：Key = module.slot";

        ThemeCombo.ItemsSource = _set.Theme.Themes.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
        ThemeCombo.SelectedItem = _set.ActiveThemeId is { } active && _set.Theme.Themes.ContainsKey(active) ? active : "default";
        LoadThemeColors();
    }

    private void OnTextAdd(object sender, RoutedEventArgs e) => _textRows.Add(new TextRow());

    private void OnTextDelete(object sender, RoutedEventArgs e)
    {
        if (TextGrid.SelectedItem is TextRow row) _textRows.Remove(row);
    }

    private void OnTextSave(object sender, RoutedEventArgs e)
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        if (_inlineTextTargetMode)
        {
            var targetIds = _textRows.Where(r => r.IsTarget).Select(r => r.Key).ToHashSet(StringComparer.Ordinal);
            foreach (var row in _textRows)
            {
                if (row.IsTarget)
                {
                    if (!string.IsNullOrEmpty(row.Value)) texts[row.Key] = row.Value;
                }
                else if (!string.IsNullOrWhiteSpace(row.Key))
                {
                    texts[row.Key.Trim()] = row.Value;
                }
            }
            // Keep any target overrides not currently listed (e.g. a unit removed from layout).
            foreach (var pair in _set.Text.Texts)
                if (!targetIds.Contains(pair.Key) && !texts.ContainsKey(pair.Key)) texts[pair.Key] = pair.Value;
        }
        else
        {
            foreach (var row in _textRows)
            {
                var key = row.Key.Trim();
                if (key.Length > 0) texts[key] = row.Value;
            }
        }
        _set.Text.Texts = texts;
        SaveAndReport(_inlineTextTargetMode ? "目标单元文本覆盖已保存（留空项使用原表达式）。" : "文本已保存。");
    }

    private void OnThemeSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_themeLoading) LoadThemeColors();
    }

    private void LoadThemeColors()
    {
        if (ThemeCombo.SelectedItem is not string id || !_set.Theme.Themes.TryGetValue(id, out var tokens)) return;
        _themeLoading = true;
        _colorRows = new ObservableCollection<ColorRow>(tokens.Colors
            .OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => new ColorRow { Token = p.Key, Value = p.Value }));
        ColorGrid.ItemsSource = _colorRows;
        ThemeFontBox.Text = tokens.FontFamily;
        ThemeSizeBox.Text = tokens.FontSize.ToString("0.##");
        ThemeWeightBox.Text = tokens.FontWeight;
        ThemeItalicCheck.IsChecked = tokens.Italic;
        _themeLoading = false;
    }

    private void OnColorAdd(object sender, RoutedEventArgs e) => _colorRows.Add(new ColorRow());

    private void OnColorDelete(object sender, RoutedEventArgs e)
    {
        if (ColorGrid.SelectedItem is ColorRow row) _colorRows.Remove(row);
    }

    private void OnThemeSave(object sender, RoutedEventArgs e)
    {
        if (ThemeCombo.SelectedItem is not string id || !_set.Theme.Themes.TryGetValue(id, out var tokens)) return;
        var colors = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in _colorRows)
        {
            var token = row.Token.Trim();
            if (token.Length > 0) colors[token] = row.Value;
        }
        tokens.Colors = colors;
        tokens.FontFamily = string.IsNullOrWhiteSpace(ThemeFontBox.Text) ? "Consolas" : ThemeFontBox.Text.Trim();
        if (double.TryParse(ThemeSizeBox.Text, out var size) && size > 0) tokens.FontSize = size;
        tokens.FontWeight = string.IsNullOrWhiteSpace(ThemeWeightBox.Text) ? "Normal" : ThemeWeightBox.Text.Trim();
        tokens.Italic = ThemeItalicCheck.IsChecked == true;
        SaveAndReport("主题已保存。");
    }

    private void SaveAndReport(string okMessage)
    {
        var error = _set.SaveAll();
        if (error is not null)
        {
            MessageBox.Show(error, "保存失败", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        _dirty = false;
        _lastSnapshot = CaptureSnapshot();
        _previewNeedsRefresh = false;
        DirtyText.Text = "● 已保存";
        DirtyText.Foreground = (System.Windows.Media.Brush)FindResource("SuccessBrush");
        StatusText.Text = okMessage;
        SaveProjectState(force: true);
        WtHud.Customization.HudReloadSignal.Notify();
        RefreshPreview();
    }
}
