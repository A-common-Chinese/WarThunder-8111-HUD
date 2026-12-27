// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WtHud.Hud;
using WtHud.UI;
using WtHud.UI.Mfd;

namespace WtHud.UI.EditorWpf;

/// <summary>
/// Runtime MFD settings operated from the desktop editor. It reuses the exact MfdPages/MfdItem
/// definitions that drive the in-game MFD, so values/IDs/choices and save targets stay identical.
/// The editor shows every setting; MFD remains the in-game quick surface.
/// </summary>
public sealed partial class EditorWindow
{
    private void OnRuntimeSettings(object sender, RoutedEventArgs e)
    {
        EnsureRuntimeSettingsHost();
        WorkspaceTabs.SelectedIndex = 2;
    }

    private void EnsureRuntimeSettingsHost()
    {
        if (RuntimeSettingsHost.Content is null)
            RuntimeSettingsHost.Content = BuildRuntimeSettingsView();
    }

    private FrameworkElement BuildRuntimeSettingsView()
    {
        var owner = Window.GetWindow(this) ?? this;
        HudConfig cfg;
        List<MfdPage> pages;
        try
        {
            EditScope.UseGlobal();
            cfg = HudConfig.Load();
            pages = MfdPageRenderer.BuildEffective(WtHud.AppPaths.DataDirectory);
        }
        catch (Exception ex)
        {
            SetProblems(new[] { "无法载入 MFD 设置：" + ex.Message });
            return new TextBlock
            {
                Text = "无法载入 MFD 设置：" + ex.Message,
                Foreground = EditorUi.Warning,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(12),
            };
        }

        var status = new TextBlock
        {
            Foreground = EditorUi.Muted,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0),
            TextWrapping = TextWrapping.Wrap,
        };

        var pageList = new ListBox
        {
            Background = EditorUi.Panel,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            Margin = new Thickness(0, 0, 12, 0),
        };
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
        var itemsPanel = new StackPanel { Margin = new Thickness(4, 0, 10, 16) };
        scroll.Content = itemsPanel;

        var root = new Grid { Margin = new Thickness(16) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var headerPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        headerPanel.Children.Add(new TextBlock
        {
            Text = "这里直接操作游戏内 MFD 的设置页：与游戏内 MFD 共用同一套定义、row id 和 hud-config.json。\n" +
                   "编辑器显示全部设置；游戏内 MFD 是同一套设置的快捷入口。",
            Foreground = EditorUi.Muted,
            TextWrapping = TextWrapping.Wrap,
        });
        var scope = new ComboBox
        {
            Width = 220,
            Background = Brushes.White,
            Foreground = Brushes.Black,
            BorderBrush = EditorUi.Border,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        scope.Items.Add("全局（默认）");
        WtHud.Hud.AirframeDb.EnsureLoaded();
        foreach (var vehicle in WtHud.Hud.AirframeDb.All.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase))
            scope.Items.Add(vehicle);
        var scopeRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        scopeRow.Children.Add(new TextBlock
        {
            Text = "编辑范围：",
            Foreground = EditorUi.Muted,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
        });
        scopeRow.Children.Add(scope);
        scopeRow.Children.Add(new TextBlock
        {
            Text = "全局或按机型覆盖，对应 MFD 机型设置；写回同一份 hud-config.json",
            Foreground = EditorUi.Muted,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 0, 0),
        });
        headerPanel.Children.Add(scopeRow);
        Grid.SetColumnSpan(headerPanel, 2);
        Grid.SetRow(headerPanel, 0);
        root.Children.Add(headerPanel);

        Grid.SetRow(pageList, 1);
        Grid.SetColumn(pageList, 0);
        root.Children.Add(pageList);
        Grid.SetRow(scroll, 1);
        Grid.SetColumn(scroll, 1);
        root.Children.Add(scroll);

        var footer = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
        Grid.SetRow(footer, 2);
        Grid.SetColumnSpan(footer, 2);
        var close = new Button
        {
            Content = "返回布局",
            Padding = new Thickness(14, 6, 14, 6),
            Background = EditorUi.Panel,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
        };
        close.Click += (_, _) => WorkspaceTabs.SelectedIndex = 0;
        var reload = new Button
        {
            Content = "重新载入",
            Padding = new Thickness(14, 6, 14, 6),
            Margin = new Thickness(0, 0, 8, 0),
            Background = EditorUi.Panel,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
        };
        DockPanel.SetDock(close, Dock.Right);
        footer.Children.Add(close);
        footer.Children.Add(reload);
        footer.Children.Add(status);
        root.Children.Add(footer);


        void SetStatus(string text, bool error = false)
        {
            status.Foreground = error ? EditorUi.Warning : EditorUi.Muted;
            status.Text = text;
        }

        var configPath = System.IO.Path.Combine(WtHud.AppPaths.DataDirectory, "hud-config.json");
        var featurePath = System.IO.Path.Combine(WtHud.AppPaths.DataDirectory, "hud-features.json");
        string Stamp(string path) => File.Exists(path)
            ? $"{File.GetLastWriteTimeUtc(path).Ticks}:{new FileInfo(path).Length}"
            : "";
        var knownConfig = Stamp(configPath);
        var knownFeatures = Stamp(featurePath);
        var externalChanged = false;

        void SaveConfig()
        {
            if (externalChanged || (Stamp(configPath).Length > 0 && Stamp(configPath) != knownConfig))
            {
                var overwrite = MessageBox.Show(owner,
                    "检测到 hud-config.json 已被外部修改（例如游戏内 MFD）。\n继续保存会覆盖外部修改，是否继续？",
                    "运行时设置", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (overwrite != MessageBoxResult.Yes)
                {
                    SetStatus("未保存：配置已被外部修改，请点击“重新载入”。", true);
                    return;
                }
            }
            var result = cfg.Save();
            if (result.Ok)
            {
                knownConfig = Stamp(configPath);
                knownFeatures = Stamp(featurePath);
                externalChanged = false;
                SetStatus("已保存到 " + configPath);
            }
            else SetStatus("保存失败：" + result.Detail, error: true);
        }

        void RenderPage(MfdPage page)
        {
            itemsPanel.Children.Clear();
            var title = page.TitleText ?? L10n.Get(LangScope.Screen, page.TitleKey);
            itemsPanel.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
                Foreground = EditorUi.Text,
                Margin = new Thickness(0, 0, 0, 4),
            });
            if (!string.IsNullOrEmpty(page.MenuHintKey))
            {
                itemsPanel.Children.Add(new TextBlock
                {
                    Text = L10n.Get(LangScope.Screen, page.MenuHintKey),
                    Foreground = EditorUi.Muted,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 12),
                });
            }
            foreach (var item in page.Items) AddItem(itemsPanel, item, cfg, page, RenderPage, SaveConfig, SetStatus, owner);
        }

        pageList.SelectionChanged += (_, _) =>
        {
            if (pageList.SelectedItem is MfdPage page) RenderPage(page);
        };

        var scopeLoading = true;
        scope.SelectedIndex = 0;
        scope.SelectionChanged += (_, _) =>
        {
            if (scopeLoading || scope.SelectedIndex < 0) return;
            if (scope.SelectedIndex == 0)
            {
                EditScope.UseGlobal();
                SetStatus("编辑范围：全局");
            }
            else
            {
                EditScope.UseVehicle(scope.SelectedItem?.ToString() ?? "");
                SetStatus("编辑范围：" + EditScope.HeaderText);
            }
            if (pageList.SelectedItem is MfdPage page) RenderPage(page);
        };
        scopeLoading = false;

        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
        timer.Tick += (_, _) =>
        {
            if (externalChanged) return;
            var currentConfig = Stamp(configPath);
            var currentFeatures = Stamp(featurePath);
            if ((currentConfig.Length > 0 && currentConfig != knownConfig)
                || (currentFeatures.Length > 0 && currentFeatures != knownFeatures))
            {
                externalChanged = true;
                SetStatus("检测到外部修改（游戏内 MFD 或其他程序）。请点击“重新载入”；继续保存会询问是否覆盖。", true);
            }
        };
        timer.Start();
        root.Loaded += (_, _) => timer.Start();
        root.Unloaded += (_, _) => timer.Stop();

        reload.Click += (_, _) =>
        {
            try
            {
                cfg = HudConfig.Load();
                pages = MfdPageRenderer.BuildEffective(WtHud.AppPaths.DataDirectory);
                var selectedKey = (pageList.SelectedItem as MfdPage)?.Key;
                pageList.ItemsSource = null;
                pageList.ItemsSource = pages;
                pageList.ItemTemplate = BuildPageTemplate();
                var index = pages.FindIndex(p => p.Key == selectedKey);
                pageList.SelectedIndex = index >= 0 ? index : 0;
                knownConfig = Stamp(configPath);
                knownFeatures = Stamp(featurePath);
                externalChanged = false;
                SetStatus("已重新载入 " + configPath);
            }
            catch (Exception ex)
            {
                SetStatus("重新载入失败：" + ex.Message, error: true);
            }
        };

        // Display names require localizing the page keys; show them via a simple item template.
        pageList.ItemsSource = pages;
        pageList.ItemTemplate = BuildPageTemplate();
        pageList.SelectedIndex = 0;
        return root;
    }

    private static DataTemplate BuildPageTemplate()
    {
        var template = new DataTemplate();
        var text = new FrameworkElementFactory(typeof(TextBlock));
        text.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("TitleKey")
        {
            Converter = new PageTitleConverter(),
        });
        text.SetValue(TextBlock.ForegroundProperty, EditorUi.Text);
        text.SetValue(TextBlock.MarginProperty, new Thickness(8, 6, 8, 6));
        template.VisualTree = text;
        return template;
    }

    private sealed class PageTitleConverter : System.Windows.Data.IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
            value is string key ? L10n.Get(LangScope.Screen, key) : (value?.ToString() ?? "");

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
            throw new NotSupportedException();
    }

    private static void AddItem(Panel parent, MfdItem item, HudConfig cfg, MfdPage page,
        Action<MfdPage> renderPage, Action save, Action<string, bool> setStatus, Window owner)
    {
        if (item.Kind == ItemKind.Submenu)
        {
            if (item.SubPage is null) return;
            var expander = new Expander
            {
                Header = Safe(() => item.Label, item.LabelKey),
                Foreground = EditorUi.Text,
                Margin = new Thickness(0, 2, 0, 2),
                IsExpanded = false,
            };
            var childPanel = new StackPanel { Margin = new Thickness(12, 4, 0, 4) };
            var built = false;
            expander.Expanded += (_, _) =>
            {
                if (built) return;
                built = true;
                try
                {
                    var sub = item.SubPage();
                    foreach (var child in sub.Items)
                        AddItem(childPanel, child, cfg, sub, renderPage, save, setStatus, owner);
                }
                catch (Exception ex)
                {
                    childPanel.Children.Add(new TextBlock
                    {
                        Text = "子页载入失败：" + ex.Message,
                        Foreground = EditorUi.Warning,
                        TextWrapping = TextWrapping.Wrap,
                    });
                }
            };
            expander.Content = childPanel;
            parent.Children.Add(expander);
            return;
        }

        var row = new Border
        {
            BorderBrush = EditorUi.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(0, 7, 0, 7),
        };
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(270) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var enabled = Safe(() => item.IsEnabled(cfg), true);
        var label = new TextBlock
        {
            Text = Safe(() => item.Label, item.LabelKey),
            Foreground = enabled ? EditorUi.Text : EditorUi.Muted,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(label, 0);
        grid.Children.Add(label);

        var valuePanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(valuePanel, 1);
        grid.Children.Add(valuePanel);

        switch (item.Kind)
        {
            case ItemKind.Toggle:
            {
                var box = new CheckBox
                {
                    IsChecked = Safe(() => item.GetBool?.Invoke(cfg) == true, false),
                    IsEnabled = enabled,
                    Foreground = EditorUi.Text,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                void ApplyToggle()
                {
                    try
                    {
                        item.SetBool?.Invoke(cfg, box.IsChecked == true);
                        save();
                        renderPage(page);
                    }
                    catch (Exception ex) { setStatus("设置失败：" + ex.Message, true); }
                }
                box.Checked += (_, _) => ApplyToggle();
                box.Unchecked += (_, _) => ApplyToggle();
                valuePanel.Children.Add(box);
                break;
            }
            case ItemKind.Number:
            {
                var text = new TextBox
                {
                    Width = 78,
                    Background = EditorUi.Input,
                    Foreground = EditorUi.Text,
                    BorderBrush = EditorUi.Border,
                    IsEnabled = enabled,
                    Text = Safe(() => item.NumberText(cfg), ""),
                };
                var unit = new TextBlock
                {
                    Text = Safe(() => item.DisplayUnit(cfg), item.Unit),
                    Foreground = EditorUi.Muted,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(6, 0, 8, 0),
                };
                Button Step(string label, int delta) => new()
                {
                    Content = label,
                    Width = 28,
                    Height = 26,
                    Margin = new Thickness(0, 0, 4, 0),
                    Background = EditorUi.Panel,
                    Foreground = EditorUi.Text,
                    BorderBrush = EditorUi.Border,
                    IsEnabled = enabled,
                };
                var minus = Step("−", -1);
                var plus = Step("+", 1);
                minus.Click += (_, _) => { try { item.Activate(cfg, -1); save(); renderPage(page); } catch (Exception ex) { setStatus("设置失败：" + ex.Message, true); } };
                plus.Click += (_, _) => { try { item.Activate(cfg, 1); save(); renderPage(page); } catch (Exception ex) { setStatus("设置失败：" + ex.Message, true); } };
                void Commit()
                {
                    if (!item.TryParseNumber(cfg, text.Text, out var metric))
                    {
                        text.Text = Safe(() => item.NumberText(cfg), "");
                        setStatus("无效数字：" + text.Text, true);
                        return;
                    }
                    try
                    {
                        item.SetNumber?.Invoke(cfg, metric);
                        save();
                        renderPage(page);
                    }
                    catch (Exception ex) { setStatus("设置失败：" + ex.Message, true); }
                }
                text.LostFocus += (_, _) => Commit();
                text.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) { Commit(); e.Handled = true; } };
                valuePanel.Children.Add(minus);
                valuePanel.Children.Add(text);
                valuePanel.Children.Add(unit);
                valuePanel.Children.Add(plus);
                break;
            }
            case ItemKind.Enum:
            {
                var combo = new ComboBox
                {
                    Width = 220,
                    IsEnabled = enabled,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Background = Brushes.White,
                    Foreground = Brushes.Black,
                    BorderBrush = EditorUi.Border,
                };
                var choices = item.Choices ?? Array.Empty<string>();
                var labels = choices.Select(c => L10n.Get(LangScope.Screen, c)).ToArray();
                foreach (var labelText in labels) combo.Items.Add(labelText);
                combo.SelectedIndex = Math.Clamp(Safe(() => item.GetChoice?.Invoke(cfg) ?? 0, 0), 0, Math.Max(0, labels.Length - 1));
                var loading = true;
                combo.SelectionChanged += (_, _) =>
                {
                    if (loading || combo.SelectedIndex < 0) return;
                    try
                    {
                        item.SetChoice?.Invoke(cfg, combo.SelectedIndex);
                        save();
                        renderPage(page);
                    }
                    catch (Exception ex) { setStatus("设置失败：" + ex.Message, true); }
                };
                loading = false;
                valuePanel.Children.Add(combo);
                break;
            }
            case ItemKind.Preset:
            {
                var combo = new ComboBox
                {
                    Width = 220,
                    IsEnabled = enabled,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Background = Brushes.White,
                    Foreground = Brushes.Black,
                    BorderBrush = EditorUi.Border,
                };
                var keys = MfdTheme.Presets.Select(p => p.Key).ToArray();
                foreach (var key in keys) combo.Items.Add(L10n.Get(LangScope.Screen, "color." + key));
                var current = Safe(() => item.GetPreset?.Invoke(cfg) ?? "", "");
                var idx = Array.IndexOf(keys, current);
                combo.SelectedIndex = idx >= 0 ? idx : 0;
                var loading = true;
                combo.SelectionChanged += (_, _) =>
                {
                    if (loading || combo.SelectedIndex < 0 || combo.SelectedIndex >= keys.Length) return;
                    try
                    {
                        item.SetPreset?.Invoke(cfg, keys[combo.SelectedIndex]);
                        save();
                        renderPage(page);
                    }
                    catch (Exception ex) { setStatus("设置失败：" + ex.Message, true); }
                };
                loading = false;
                valuePanel.Children.Add(combo);
                break;
            }
            case ItemKind.Text:
            case ItemKind.KeyBinding:
            {
                var text = new TextBox
                {
                    Width = 240,
                    IsEnabled = enabled,
                    Background = EditorUi.Input,
                    Foreground = EditorUi.Text,
                    BorderBrush = EditorUi.Border,
                    Text = Safe(() => item.GetText?.Invoke(cfg) ?? "", ""),
                };
                void Commit()
                {
                    try
                    {
                        item.SetText2?.Invoke(cfg, text.Text);
                        save();
                        renderPage(page);
                    }
                    catch (Exception ex) { setStatus("设置失败：" + ex.Message, true); }
                }
                text.LostFocus += (_, _) => Commit();
                text.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) { Commit(); e.Handled = true; } };
                valuePanel.Children.Add(text);
                if (item.Kind == ItemKind.KeyBinding)
                {
                    var capture = new Button
                    {
                        Content = "捕获按键",
                        IsEnabled = enabled,
                        Padding = new Thickness(10, 4, 10, 4),
                        Margin = new Thickness(8, 0, 0, 0),
                        Background = EditorUi.Panel,
                        Foreground = EditorUi.Text,
                        BorderBrush = EditorUi.Border,
                    };
                    capture.Click += (_, _) =>
                    {
                        try
                        {
                            var captured = CaptureKey(owner);
                            if (captured is null) return;
                            item.SetText2?.Invoke(cfg, captured);
                            save();
                            renderPage(page);
                            setStatus("已捕获按键：" + captured, false);
                        }
                        catch (Exception ex) { setStatus("按键捕获失败：" + ex.Message, true); }
                    };
                    valuePanel.Children.Add(capture);
                    valuePanel.Children.Add(new TextBlock
                    {
                        Text = "也可直接编辑文本",
                        Foreground = EditorUi.Muted,
                        Margin = new Thickness(8, 0, 0, 0),
                        VerticalAlignment = VerticalAlignment.Center,
                    });
                }
                break;
            }
            case ItemKind.Action:
            {
                var button = new Button
                {
                    Content = "执行",
                    IsEnabled = enabled,
                    Padding = new Thickness(12, 4, 12, 4),
                    Background = EditorUi.Panel,
                    Foreground = EditorUi.Text,
                    BorderBrush = EditorUi.Border,
                };
                button.Click += (_, _) =>
                {
                    try
                    {
                        if (!item.Direct)
                        {
                            var confirm = MessageBox.Show(owner,
                                "确定执行“" + Safe(() => item.Label, item.LabelKey) + "”？",
                                "MFD 设置", MessageBoxButton.YesNo, MessageBoxImage.Question);
                            if (confirm != MessageBoxResult.Yes) return;
                        }
                        item.Run?.Invoke(cfg);
                        save();
                        renderPage(page);
                        var toast = item.ToastAfterRun?.Invoke(cfg);
                        if (!string.IsNullOrEmpty(toast)) setStatus(toast, false);
                    }
                    catch (Exception ex)
                    {
                        setStatus("操作失败：" + ex.Message, true);
                    }
                };
                valuePanel.Children.Add(button);
                if (!MfdRuntimeHost.RuntimeAvailable)
                {
                    button.IsEnabled = false;
                    valuePanel.Children.Add(new TextBlock
                    {
                        Text = "游戏内动作（编辑器只读）",
                        Foreground = EditorUi.Muted,
                        Margin = new Thickness(8, 0, 0, 0),
                        VerticalAlignment = VerticalAlignment.Center,
                    });
                }
                break;
            }
            default:
            {
                var value = Safe(() => item.ValueText(cfg), "");
                valuePanel.Children.Add(new TextBlock
                {
                    Text = string.IsNullOrEmpty(value) ? "—" : value,
                    Foreground = enabled ? EditorUi.Text : EditorUi.Muted,
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center,
                });
                break;
            }
        }

        if (!enabled)
        {
            var reason = Safe(() => item.DisabledText?.Invoke(cfg), "");
            if (!string.IsNullOrEmpty(reason))
            {
                valuePanel.Children.Add(new TextBlock
                {
                    Text = reason,
                    Foreground = EditorUi.Muted,
                    Margin = new Thickness(8, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                });
            }
        }
        row.Child = grid;
        parent.Children.Add(row);
    }

    private static string? CaptureKey(Window owner)
    {
        string? result = null;
        var window = new Window
        {
            Owner = owner,
            Title = "捕获按键",
            Width = 360,
            Height = 150,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            Background = EditorUi.Background,
            Foreground = EditorUi.Text,
        };
        window.Content = new StackPanel
        {
            Margin = new Thickness(20),
            Children =
            {
                new TextBlock
                {
                    Text = "按下新的按键（可带 CTRL / SHIFT / ALT）",
                    Foreground = EditorUi.Text,
                    Margin = new Thickness(0, 0, 0, 8),
                },
                new TextBlock
                {
                    Text = "Esc 取消；捕获后自动写回当前按键行。",
                    Foreground = EditorUi.Muted,
                },
            },
        };
        window.Loaded += (_, _) => window.Focus();
        window.KeyDown += (_, e) =>
        {
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (IsModifierKey(key)) return;
            if (key == Key.Escape)
            {
                result = null;
                window.Close();
                return;
            }
            var mods = Keyboard.Modifiers;
            var prefix = mods.HasFlag(ModifierKeys.Control) ? "CTRL+"
                : mods.HasFlag(ModifierKeys.Shift) ? "SHIFT+"
                : mods.HasFlag(ModifierKeys.Alt) ? "ALT+"
                : "";
            result = prefix + KeyName(key);
            e.Handled = true;
            window.Close();
        };
        window.ShowDialog();
        return result;
    }

    private static bool IsModifierKey(Key key) => key is Key.LeftCtrl or Key.RightCtrl
        or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt
        or Key.LWin or Key.RWin or Key.System;

    private static string KeyName(Key key)
    {
        if (key >= Key.D0 && key <= Key.D9) return ((int)(key - Key.D0)).ToString();
        if (key >= Key.NumPad0 && key <= Key.NumPad9) return "NUM" + ((int)(key - Key.NumPad0));
        if (key >= Key.A && key <= Key.Z) return key.ToString();
        if (key >= Key.F1 && key <= Key.F24) return key.ToString();
        return key switch
        {
            Key.Space => "SPACE",
            Key.Return => "ENTER",
            Key.Tab => "TAB",
            Key.Back => "BACK",
            Key.Delete => "DELETE",
            Key.Insert => "INSERT",
            Key.Home => "HOME",
            Key.End => "END",
            Key.PageUp => "PGUP",
            Key.PageDown => "PGDN",
            Key.Left => "LEFT",
            Key.Right => "RIGHT",
            Key.Up => "UP",
            Key.Down => "DOWN",
            Key.OemPlus => "=",
            Key.OemMinus => "-",
            Key.OemComma => ",",
            Key.OemPeriod => ".",
            Key.OemQuestion => "/",
            Key.Oem1 => ";",
            Key.Oem3 => "`",
            Key.Oem4 => "[",
            Key.Oem6 => "]",
            Key.Oem5 => "\\",
            Key.Oem7 => "'",
            Key.Add => "NUM+",
            Key.Subtract => "NUM-",
            Key.Multiply => "NUM*",
            Key.Divide => "NUM/",
            Key.Decimal => "NUM.",
            _ => key.ToString().ToUpperInvariant(),
        };
    }

    private static T Safe<T>(Func<T> get, T fallback)
    {
        try { return get(); }
        catch { return fallback; }
    }
}
