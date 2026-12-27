// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WtHud.Bus;
using WtHud.Customization;
using WtHud.Engine;

namespace WtHud.UI.EditorWpf;

/// <summary>
/// Unified 变量 page: two selectable subcategories —
///   状态机  : read-only runtime state-machine outputs (the state half of the bus, expression variables)
///   数据变量: user-defined data variables in hud-variables.json
/// </summary>
public sealed partial class EditorWindow
{
    private string _variablesCategory = "states";

    private sealed class VariableRow
    {
        public string Name { get; set; } = "";
        public string Type { get; set; } = "number";
        public string Value { get; set; } = "0";
        public string Remark { get; set; } = "";
    }

    private sealed class StateVarRow
    {
        public HudStateMachineInfo Machine { get; init; } = new();
        public HudStateVariableInfo Variable { get; init; } = new();
    }

    private void OnEngineVariables(object sender, RoutedEventArgs e)
    {
        VariablesHost.Content = BuildVariablesView();
        WorkspaceTabs.SelectedIndex = 5;
    }

    private FrameworkElement BuildVariablesView()
    {
        var dataDir = WtHud.AppPaths.DataDirectory;
        var stateCount = HudStateMachines.Outputs.Count();
        var dataVarCount = HudVariableStore.Load(dataDir).Variables.Count;

        var root = new Grid { Margin = new Thickness(0) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var header = new StackPanel();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        var body = new ContentControl();

        Button CategoryButton(string text)
        {
            var b = new Button
            {
                Content = text,
                Padding = new Thickness(14, 6, 14, 6),
                Margin = new Thickness(0, 0, 8, 0),
                BorderBrush = EditorUi.Border,
                BorderThickness = new Thickness(1),
                FontWeight = FontWeights.SemiBold,
            };
            return b;
        }

        var stateButton = CategoryButton($"状态机（只读）  {stateCount}");
        var dataButton = CategoryButton($"数据变量  {dataVarCount}");
        buttons.Children.Add(stateButton);
        buttons.Children.Add(dataButton);

        void StyleButtons()
        {
            foreach (var (key, btn) in new[] { ("states", stateButton), ("data", dataButton) })
            {
                var active = key == _variablesCategory;
                btn.Background = active ? EditorUi.Accent : EditorUi.Panel;
                btn.Foreground = active ? EditorUi.Background : EditorUi.Text;
            }
        }

        void Show(string category)
        {
            _variablesCategory = category;
            StyleButtons();
            body.Content = category == "data" ? BuildDataVariablesView() : BuildStateMachinesView();
        }
        stateButton.Click += (_, _) => Show("states");
        dataButton.Click += (_, _) => Show("data");

        var hint = new TextBlock
        {
            Foreground = EditorUi.Muted,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10),
            Text = "统一变量页：状态机 = 运行时只读开关，由真实状态机每帧写入表达式（放进总线状态层，不持久化、不可被 MFD/布局改写）；" +
                   "数据变量 = hud-variables.json 里的自定义数据。两类变量都能写自定义备注，备注只保存在本机 hud-bus-remarks.json，不随布局包分发；双击或复制变量名，粘贴到 HUD 单元表达式里使用。",
        };
        header.Children.Add(buttons);
        header.Children.Add(hint);
        root.Children.Add(header);
        Grid.SetRow(body, 1);
        root.Children.Add(body);

        Show(_variablesCategory == "data" ? "data" : "states");
        return root;
    }

    // ------------------------------------------------------------------ 数据变量（可编辑）

    private FrameworkElement BuildDataVariablesView()
    {
        var dataDir = WtHud.AppPaths.DataDirectory;
        var store = HudVariableStore.Load(dataDir);
        // Remarks are personal/local only: they never go into hud-variables.json (which is an
        // exported project extra). The global hud-bus-remarks.json map is the single store;
        // existing mfd-pages remarks (terrain kit) only serve as an initial fallback.
        var globalRemarks = HudControlBus.LoadRemarks(dataDir, persist: false);
        var fallbackRemarks = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var pages = HudPageDocument.Load(Path.Combine(dataDir, "mfd-pages.json"));
            if (pages is not null)
                foreach (var (key, value) in pages.Remarks)
                    if (!string.IsNullOrWhiteSpace(value)) fallbackRemarks[key] = value;
        }
        catch { }
        string InitialRemark(string name)
        {
            if (globalRemarks.TryGetValue(name, out var g) && !string.IsNullOrWhiteSpace(g)) return g;
            if (fallbackRemarks.TryGetValue(name, out var r) && !string.IsNullOrWhiteSpace(r)) return r;
            return "";
        }
        var rows = new ObservableCollection<VariableRow>(
            store.Variables.Select(p => new VariableRow
            {
                Name = p.Key,
                Type = p.Value.Type,
                Value = p.Value.Value,
                Remark = InitialRemark(p.Key),
            }));
        var owner = Window.GetWindow(this) ?? this;

        var grid = new DataGrid
        {
            ItemsSource = rows,
            AutoGenerateColumns = false,
            CanUserAddRows = false,
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            RowBackground = EditorUi.Input,
            AlternatingRowBackground = EditorUi.Panel,
            BorderBrush = EditorUi.Border,
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
        };
        grid.Columns.Add(new DataGridTextColumn
        {
            Header = "Name",
            Binding = new System.Windows.Data.Binding(nameof(VariableRow.Name))
                { UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged },
            Width = new DataGridLength(1, DataGridLengthUnitType.Star),
        });
        grid.Columns.Add(new DataGridTextColumn
        {
            Header = "Type (number/bool/text/color)",
            Binding = new System.Windows.Data.Binding(nameof(VariableRow.Type))
                { UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged },
            Width = new DataGridLength(150),
        });
        grid.Columns.Add(new DataGridTextColumn
        {
            Header = "Value",
            Binding = new System.Windows.Data.Binding(nameof(VariableRow.Value))
                { UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged },
            Width = new DataGridLength(1, DataGridLengthUnitType.Star),
        });
        grid.Columns.Add(new DataGridTextColumn
        {
            Header = "备注（说明）",
            Binding = new System.Windows.Data.Binding(nameof(VariableRow.Remark))
                { UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged },
            Width = new DataGridLength(1.4, DataGridLengthUnitType.Star),
        });

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 0, 0, 8),
        };
        Button Btn(string text, bool accent = false) => new()
        {
            Content = text,
            Padding = new Thickness(10, 4, 10, 4),
            Background = accent ? EditorUi.Accent : EditorUi.Panel,
            Foreground = accent ? EditorUi.Background : EditorUi.Text,
            BorderBrush = EditorUi.Border,
            Margin = new Thickness(0, 0, 6, 0),
        };
        var add = Btn("添加变量");
        var remove = Btn("删除变量");
        var save = Btn("保存", accent: true);
        var status = new TextBlock
        {
            Foreground = EditorUi.Muted,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
        };
        buttons.Children.Add(add);
        buttons.Children.Add(remove);
        buttons.Children.Add(save);
        buttons.Children.Add(status);

        var usageTitle = new TextBlock
        {
            Text = "使用位置",
            Foreground = EditorUi.Accent,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 8),
            TextWrapping = TextWrapping.Wrap,
        };
        var usageList = new ListBox
        {
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var usageDetail = new TextBlock
        {
            Foreground = EditorUi.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var jump = new Button
        {
            Content = "跳转到使用位置",
            Padding = new Thickness(12, 5, 12, 5),
            Background = EditorUi.Panel,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            HorizontalAlignment = HorizontalAlignment.Left,
            IsEnabled = false,
        };
        var usagePanel = new DockPanel();
        DockPanel.SetDock(usageTitle, Dock.Top);
        DockPanel.SetDock(jump, Dock.Bottom);
        usagePanel.Children.Add(usageTitle);
        usagePanel.Children.Add(jump);
        usagePanel.Children.Add(usageList);

        List<VariableUsage> usageItems = new();
        void RefreshUsages()
        {
            var name = (grid.SelectedItem as VariableRow)?.Name.Trim() ?? "";
            _selectedVariable = name.Length == 0 ? null : name;
            usageItems = name.Length == 0 ? new List<VariableUsage>() : CollectVariableUsages(name);
            usageList.ItemsSource = usageItems.Select(u => $"{u.Source} · {u.Location}").ToList();
            usageTitle.Text = name.Length == 0
                ? "使用位置（选择一个变量）"
                : $"使用位置：{name}（{usageItems.Count}）";
            usageDetail.Text = name.Length == 0
                ? "在左侧选择变量，查看它在 MFD 页面、布局、HUD 单元与功能包中的引用。"
                : usageItems.Count == 0
                    ? "未在 MFD 页面 / 布局 / HUD 单元 / 功能包中找到引用。"
                    : "双击条目或点“跳转到使用位置”切换到对应面板。";
            jump.IsEnabled = usageItems.Count > 0;
            if (usageItems.Count > 0) usageList.SelectedIndex = 0;
        }
        void JumpSelected()
        {
            if (usageList.SelectedIndex < 0 || usageList.SelectedIndex >= usageItems.Count) return;
            NavigateToVariableUsage(usageItems[usageList.SelectedIndex]);
        }
        _variableUsageRefresh = RefreshUsages;

        grid.SelectionChanged += (_, _) => RefreshUsages();
        usageList.SelectionChanged += (_, _) =>
        {
            if (usageList.SelectedIndex >= 0 && usageList.SelectedIndex < usageItems.Count)
                usageDetail.Text = usageItems[usageList.SelectedIndex].Detail;
        };
        usageList.MouseDoubleClick += (_, _) => JumpSelected();
        jump.Click += (_, _) => JumpSelected();

        add.Click += (_, _) =>
        {
            var row = new VariableRow { Name = "myVar" + (rows.Count + 1), Type = "number", Value = "0", Remark = "" };
            rows.Add(row);
            grid.SelectedItem = row;
            RefreshUsages();
        };
        remove.Click += (_, _) =>
        {
            if (grid.SelectedItem is VariableRow row) rows.Remove(row);
            RefreshUsages();
        };
        save.Click += (_, _) =>
        {
            var next = new HudVariableStore();
            foreach (var row in rows)
            {
                var name = row.Name.Trim();
                if (name.Length == 0) continue;
                next.Variables[name] = new HudVariableRecord
                {
                    Type = row.Type.Trim().ToLowerInvariant(),
                    Value = row.Value,
                };
                // Local-only note: global hud-bus-remarks.json, never hud-variables.json.
                HudControlBus.SetVariableRemark(name, row.Remark.Trim(), dataDir);
            }
            var errors = next.Validate();
            SetProblems(errors);
            if (errors.Count > 0)
            {
                status.Foreground = EditorUi.Warning;
                status.Text = "校验失败：" + errors.Count + " 项";
                return;
            }
            next.Save(dataDir);
            status.Foreground = EditorUi.Muted;
            status.Text = "已保存：" + Path.Combine(dataDir, HudVariableStore.FileName) + "（备注仅本机保存，不随包）";
            RefreshUsages();
        };

        var left = new DockPanel();
        DockPanel.SetDock(buttons, Dock.Top);
        left.Children.Add(buttons);
        left.Children.Add(grid);

        var right = new Border
        {
            Background = EditorUi.Panel,
            BorderBrush = EditorUi.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10),
            Margin = new Thickness(12, 0, 0, 0),
            Child = usagePanel,
        };
        var dataRoot = new Grid();
        dataRoot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        dataRoot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(320) });
        Grid.SetColumn(left, 0);
        Grid.SetColumn(right, 1);
        dataRoot.Children.Add(left);
        dataRoot.Children.Add(right);
        if (rows.Count > 0)
        {
            var preferred = _project?.SelectedVariable;
            var match = preferred is null ? null : rows.FirstOrDefault(r => r.Name == preferred);
            grid.SelectedItem = match ?? rows[0];
        }
        RefreshUsages();
        return dataRoot;
    }

    // ------------------------------------------------------------------ 状态机（只读）

    private FrameworkElement BuildStateMachinesView()
    {
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var bar = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var filters = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        filters.Children.Add(new TextBlock
        {
            Text = "搜索", Foreground = EditorUi.Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0),
        });
        var search = new TextBox
        {
            Width = 230, Height = 26, Background = EditorUi.Input, Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border, VerticalContentAlignment = VerticalAlignment.Center,
            ToolTip = "搜索状态机名 / 变量名 / 中文名 / 说明",
        };
        filters.Children.Add(search);
        filters.Children.Add(new TextBlock
        {
            Text = "状态机", Foreground = EditorUi.Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 4, 0),
        });
        var machineBox = new ComboBox { Width = 190, Height = 26, Background = EditorUi.Input, Foreground = EditorUi.Text };
        machineBox.Items.Add(new PreviewOption("", "全部状态机"));
        foreach (var m in HudStateMachines.All) machineBox.Items.Add(new PreviewOption(m.Id, m.Label));
        machineBox.SelectedIndex = 0;
        filters.Children.Add(machineBox);
        bar.Children.Add(filters);

        var barButtons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        Button SmallBtn(string text) => new()
        {
            Content = text, Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(6, 0, 0, 0),
            Background = EditorUi.Panel, Foreground = EditorUi.Text, BorderBrush = EditorUi.Border,
        };
        var copyButton = SmallBtn("复制变量名");
        barButtons.Children.Add(copyButton);
        DockPanel.SetDock(barButtons, Dock.Right);
        bar.Children.Add(barButtons);
        root.Children.Add(bar);
        Grid.SetRow(bar, 0);

        var tree = new TreeView
        {
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(4),
        };

        var detailTitle = new TextBlock
        {
            Foreground = EditorUi.Accent, FontWeight = FontWeights.SemiBold, FontSize = 15,
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4),
        };
        var detailMeta = new TextBlock
        {
            Foreground = EditorUi.Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8),
        };
        var detailDesc = new TextBlock
        {
            Foreground = EditorUi.Text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8),
        };
        var machineText = new TextBlock
        {
            Foreground = EditorUi.Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8),
        };
        var usageTitle = new TextBlock
        {
            Foreground = EditorUi.Accent, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 6), TextWrapping = TextWrapping.Wrap,
        };
        var usageList = new ListBox
        {
            Background = EditorUi.Input, Foreground = EditorUi.Text, BorderBrush = EditorUi.Border, Margin = new Thickness(0, 0, 0, 6),
        };
        var usageDetail = new TextBlock { Foreground = EditorUi.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) };
        var jump = new Button
        {
            Content = "跳转到使用位置", Padding = new Thickness(12, 5, 12, 5),
            Background = EditorUi.Panel, Foreground = EditorUi.Text, BorderBrush = EditorUi.Border,
            HorizontalAlignment = HorizontalAlignment.Left, IsEnabled = false,
        };
        var readOnlyNote = new TextBlock
        {
            Foreground = EditorUi.Muted, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0),
            Text = "只读 · 瞬态：由运行时真实状态机每帧写入表达式（总线状态层），不进 hud-bus.json、不可被 MFD 或布局绑定改写。",
        };
        var remarkTitle = new TextBlock
        {
            Text = "自定义备注（仅本机保存，不随包；留空 = 仅使用内置说明）",
            Foreground = EditorUi.Accent, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 6, 0, 4), TextWrapping = TextWrapping.Wrap,
        };
        var remarkBox = new TextBox
        {
            Background = EditorUi.Input, Foreground = EditorUi.Text, BorderBrush = EditorUi.Border,
            AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 46, MaxHeight = 96,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 0, 0, 6),
        };
        var remarkSave = new Button
        {
            Content = "保存备注", Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 6, 0),
            Background = EditorUi.Accent, Foreground = EditorUi.Background, BorderBrush = EditorUi.Border,
        };
        var remarkClear = new Button
        {
            Content = "清除备注", Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 6, 0),
            Background = EditorUi.Panel, Foreground = EditorUi.Text, BorderBrush = EditorUi.Border,
        };
        var remarkStatus = new TextBlock { Foreground = EditorUi.Muted, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center };
        var remarkBar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 2) };
        remarkBar.Children.Add(remarkSave);
        remarkBar.Children.Add(remarkClear);
        remarkBar.Children.Add(remarkStatus);
        var detailPanel = new StackPanel();
        detailPanel.Children.Add(detailTitle);
        detailPanel.Children.Add(detailMeta);
        detailPanel.Children.Add(detailDesc);
        detailPanel.Children.Add(machineText);
        detailPanel.Children.Add(remarkTitle);
        detailPanel.Children.Add(remarkBox);
        detailPanel.Children.Add(remarkBar);
        var usageBlock = new DockPanel();
        DockPanel.SetDock(jump, Dock.Bottom);
        usageBlock.Children.Add(jump);
        usageBlock.Children.Add(usageList);
        detailPanel.Children.Add(usageTitle);
        detailPanel.Children.Add(usageBlock);
        detailPanel.Children.Add(usageDetail);
        detailPanel.Children.Add(readOnlyNote);
        var detailScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = detailPanel };
        var right = new Border
        {
            Background = EditorUi.Panel, BorderBrush = EditorUi.Border, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8), Padding = new Thickness(10), Margin = new Thickness(12, 0, 0, 0),
            Child = detailScroll,
        };

        var status = new TextBlock { Foreground = EditorUi.Muted, FontSize = 12, Margin = new Thickness(0, 8, 0, 0) };

        StateVarRow? current = null;
        var stateRemarks = new Dictionary<string, string>(HudControlBus.LoadRemarks(WtHud.AppPaths.DataDirectory, persist: false), StringComparer.OrdinalIgnoreCase);
        List<VariableUsage> usageItems = new();
        void JumpSelected()
        {
            if (usageList.SelectedIndex < 0 || usageList.SelectedIndex >= usageItems.Count) return;
            NavigateToVariableUsage(usageItems[usageList.SelectedIndex]);
        }
        void CopyName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            try
            {
                Clipboard.SetText(name);
                status.Text = "已复制变量名：" + name + "　→ 粘贴到 HUD 单元表达式即可引用";
            }
            catch (Exception ex)
            {
                status.Text = "复制失败（剪贴板被占用？）：" + ex.Message;
            }
        }
        void ShowRow(StateVarRow row)
        {
            current = row;
            var v = row.Variable;
            var m = row.Machine;
            _selectedVariable = v.Id;
            detailTitle.Text = v.Id;
            detailMeta.Text = $"类型：{v.Type}　·　只读状态变量　·　来源：{m.Label}" + (string.IsNullOrWhiteSpace(v.Unit) ? "" : $"　·　单位：{v.Unit}");
            var customRemark = stateRemarks.TryGetValue(v.Id, out var cr) ? cr.Trim() : "";
            detailDesc.Text = (customRemark.Length > 0 ? "自定义备注：" + customRemark + "\n" : "") + v.Label + " — " + v.Description;
            remarkBox.Text = customRemark;
            remarkStatus.Text = "";
            machineText.Text = $"{m.Label}（{m.Id}）\n状态：{string.Join(" / ", m.States)}\n{m.Description}";
            usageItems = CollectVariableUsages(v.Id);
            usageList.ItemsSource = usageItems.Select(u => $"{u.Source} · {u.Location}").ToList();
            usageTitle.Text = $"使用位置：{v.Id}（{usageItems.Count}）";
            usageDetail.Text = usageItems.Count == 0
                ? "未在 MFD 页面 / 布局 / HUD 单元 / 功能包中找到引用。复制变量名后，粘到某个单元的 visibleExpression / colorExpression / animationGate 等表达式里。"
                : "双击条目或点“跳转到使用位置”切换到对应面板。";
            jump.IsEnabled = usageItems.Count > 0;
            if (usageItems.Count > 0) usageList.SelectedIndex = 0;
            _variableUsageRefresh = () => { if (current is not null) ShowRow(current); };
        }
        void SaveRemarkText(string text)
        {
            if (current is null) return;
            HudControlBus.SetVariableRemark(current.Variable.Id, text, WtHud.AppPaths.DataDirectory);
            stateRemarks = new Dictionary<string, string>(
                HudControlBus.LoadRemarks(WtHud.AppPaths.DataDirectory, persist: false), StringComparer.OrdinalIgnoreCase);
            var id = current.Variable.Id;
            ShowRow(current);
            remarkStatus.Text = text.Trim().Length > 0 ? "已保存自定义备注" : "已清除自定义备注";
            status.Text = text.Trim().Length > 0 ? "已保存状态机变量备注：" + id : "已清除状态机变量备注：" + id;
        }
        remarkSave.Click += (_, _) => SaveRemarkText(remarkBox.Text);
        remarkClear.Click += (_, _) =>
        {
            if (current is null) return;
            remarkBox.Text = "";
            SaveRemarkText("");
        };

        StateVarRow? firstRow = null;
        TreeViewItem? firstNode = null;
        void Rebuild()
        {
            var query = search.Text.Trim();
            var machineKey = (machineBox.SelectedItem as PreviewOption)?.Key ?? "";
            tree.Items.Clear();
            firstRow = null;
            firstNode = null;
            var shown = 0;
            foreach (var m in HudStateMachines.All)
            {
                if (machineKey.Length > 0 && m.Id != machineKey) continue;
                bool machineMatches = query.Length == 0
                    || m.Label.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || m.Id.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || m.Description.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || m.States.Any(st => st.Contains(query, StringComparison.OrdinalIgnoreCase));
                var outs = m.Outputs.Where(o => machineMatches
                    || o.Id.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || o.Label.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || o.Description.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || o.Unit.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
                if (outs.Count == 0) continue;
                var group = new TreeViewItem
                {
                    Header = $"{m.Label}（{m.Id}）  ·  {outs.Count} 个变量",
                    Foreground = EditorUi.Accent,
                    FontWeight = FontWeights.SemiBold,
                    IsExpanded = true,
                };
                foreach (var o in outs)
                {
                    var row = new StateVarRow { Machine = m, Variable = o };
                    var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 0, 1) };
                    head.Children.Add(new TextBlock
                    {
                        Text = o.Id, Foreground = EditorUi.Text, FontFamily = new FontFamily("Consolas"),
                        VerticalAlignment = VerticalAlignment.Center,
                    });
                    head.Children.Add(new TextBlock
                    {
                        Text = $"  {o.Label}  ·  {o.Type}  ·  只读", Foreground = EditorUi.Muted, FontSize = 12,
                        VerticalAlignment = VerticalAlignment.Center,
                    });
                    var node = new TreeViewItem { Header = head, Tag = row, ToolTip = o.Description };
                    System.Windows.Automation.AutomationProperties.SetName(node, $"{o.Id} · {o.Label}");
                    var menu = new ContextMenu();
                    var copy = new MenuItem { Header = "复制变量名" };
                    copy.Click += (_, _) => CopyName(o.Id);
                    menu.Items.Add(copy);
                    node.ContextMenu = menu;
                    group.Items.Add(node);
                    if (firstRow is null) { firstRow = row; firstNode = node; }
                    shown++;
                }
                tree.Items.Add(group);
            }
            status.Text = $"显示 {shown} / {HudStateMachines.Outputs.Count()} 个状态变量 · {HudStateMachines.All.Count} 个状态机 · 只读 · 双击变量名复制";
            if (firstRow is not null)
            {
                ShowRow(firstRow);
                if (firstNode is not null) firstNode.IsSelected = true;
            }
        }

        search.TextChanged += (_, _) => Rebuild();
        machineBox.SelectionChanged += (_, _) => Rebuild();
        tree.SelectedItemChanged += (_, args) =>
        {
            if ((args.NewValue as TreeViewItem)?.Tag is StateVarRow row) ShowRow(row);
        };
        tree.MouseDoubleClick += (_, _) =>
        {
            if ((tree.SelectedItem as TreeViewItem)?.Tag is StateVarRow row) CopyName(row.Variable.Id);
        };
        usageList.SelectionChanged += (_, _) =>
        {
            if (usageList.SelectedIndex >= 0 && usageList.SelectedIndex < usageItems.Count)
                usageDetail.Text = usageItems[usageList.SelectedIndex].Detail;
        };
        usageList.MouseDoubleClick += (_, _) => JumpSelected();
        jump.Click += (_, _) => JumpSelected();
        copyButton.Click += (_, _) =>
        {
            if (current is not null) CopyName(current.Variable.Id);
            else status.Text = "先在左侧选择一个状态变量。";
        };

        var main = new Grid();
        main.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        main.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(360) });
        Grid.SetColumn(tree, 0);
        Grid.SetColumn(right, 1);
        main.Children.Add(tree);
        main.Children.Add(right);
        root.Children.Add(main);
        Grid.SetRow(main, 1);
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.Children.Add(status);
        Grid.SetRow(status, 2);

        Rebuild();
        return root;
    }
}
