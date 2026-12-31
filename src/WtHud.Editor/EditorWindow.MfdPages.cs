// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using WtHud.Engine;
using WtHud.UI.Mfd;

namespace WtHud.UI.EditorWpf;

public sealed partial class EditorWindow
{
    private static readonly string[] PageItemKinds =
    {
        "Toggle", "Number", "Enum", "Action", "KeyBinding", "Text", "Preset",
        "Detail", "ReadOnly", "Submenu",
    };

    private void OnMfdPages(object sender, RoutedEventArgs e)
    {
        MfdPagesHost.Content = BuildMfdPagesView();
        WorkspaceTabs.SelectedIndex = 4;
    }

    private FrameworkElement BuildMfdPagesView()
    {
        var path = System.IO.Path.Combine(WtHud.AppPaths.DataDirectory, "mfd-pages.json");
        // Engine document is authoritative: seed the full default, or migrate an old partial
        // document (add missing pages/subpages, attach builder keys for dynamic pages).
        var document = MfdPageRenderer.EnsureDocument(WtHud.AppPaths.DataDirectory);

        var catalogPath = System.IO.Path.Combine(WtHud.AppPaths.DataDirectory, "mfd-catalog.json");
        var bindingCatalog = HudBindingCatalog.Load(catalogPath);
        if (bindingCatalog is null)
        {
            bindingCatalog = MfdBindingCatalogAdapter.Export(MfdPages.Build());
            try { bindingCatalog.Save(catalogPath); } catch { }
        }
        var knownVariables = HudVariableStore.Load(WtHud.AppPaths.DataDirectory).ToVariables().Keys.ToList();
        var window = Window.GetWindow(this) ?? this;
        var root = new DockPanel { Margin = new Thickness(16) };
        var status = new TextBlock
        {
            Foreground = EditorUi.Muted,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
        };
        var tree = new TreeView
        {
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            Width = 360,
            Margin = new Thickness(0, 0, 12, 0),
        };

        var pagePanel = new StackPanel { Visibility = Visibility.Collapsed };
        var pageTitle = Field();
        var pageTitleText = Field();
        var pageMenu = Field();
        var pageMenuText = Field();
        var pageHint = Field();
        var pageParent = Field();
        var pageNoCache = new CheckBox
        {
            Content = "NoCache（不缓存页面）",
            Foreground = EditorUi.Text,
            Margin = new Thickness(0, 0, 0, 8),
        };
        pagePanel.Children.Add(Label("TitleKey"));
        pagePanel.Children.Add(pageTitle);
        pagePanel.Children.Add(Label("TitleText（自定义页显示名，可空）"));
        pagePanel.Children.Add(pageTitleText);
        pagePanel.Children.Add(Label("MenuKey"));
        pagePanel.Children.Add(pageMenu);
        pagePanel.Children.Add(Label("MenuText（菜单显示名，可空）"));
        pagePanel.Children.Add(pageMenuText);
        pagePanel.Children.Add(Label("MenuHintKey"));
        pagePanel.Children.Add(pageHint);
        pagePanel.Children.Add(Label("ParentTitleKey"));
        pagePanel.Children.Add(pageParent);
        pagePanel.Children.Add(pageNoCache);

        var itemPanel = new StackPanel { Visibility = Visibility.Collapsed };
        var itemLabelKey = Field();
        var itemLabelText = Field();
        var itemKind = new ComboBox
        {
            ItemsSource = PageItemKinds,
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var itemBinding = Field();
        var itemAction = Field();
        var itemSubPage = Field();
        var itemIdField = Field();
        var itemUnit = Field();
        var itemStep = Field();
        var itemMin = Field();
        var itemMax = Field();
        var itemChoices = Field();
        var itemEnabledWhen = Field();
        StackPanel PickerRow(TextBox field, string property)
        {
            field.Margin = new Thickness(0, 0, 6, 8);
            field.Width = 300;
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 0) };
            var pick = ToolButton("目录…");
            pick.Click += (_, _) =>
            {
                var picked = PickCatalogKey(window, bindingCatalog, document, property);
                if (picked is not null) field.Text = picked;
            };
            row.Children.Add(field);
            row.Children.Add(pick);
            return row;
        }
        itemPanel.Children.Add(Label("LabelKey"));
        itemPanel.Children.Add(itemLabelKey);
        itemPanel.Children.Add(Label("LabelText（可空）"));
        itemPanel.Children.Add(itemLabelText);
        itemPanel.Children.Add(Label("Kind"));
        itemPanel.Children.Add(itemKind);
        itemPanel.Children.Add(Label("BindingKey（可空，可从目录选择）"));
        itemPanel.Children.Add(PickerRow(itemBinding, "BindingKey"));
        itemPanel.Children.Add(Label("ActionId（可空，可从目录选择）"));
        itemPanel.Children.Add(PickerRow(itemAction, "ActionId"));
        itemPanel.Children.Add(Label("SubPageId（可空，可从目录选择）"));
        itemPanel.Children.Add(PickerRow(itemSubPage, "SubPageId"));
        itemPanel.Children.Add(Label("Id（唯一）"));
        itemPanel.Children.Add(itemIdField);
        itemPanel.Children.Add(Label("Unit（单位，可空）"));
        itemPanel.Children.Add(itemUnit);
        itemPanel.Children.Add(Label("Step（步进）"));
        itemPanel.Children.Add(itemStep);
        itemPanel.Children.Add(Label("Min"));
        itemPanel.Children.Add(itemMin);
        itemPanel.Children.Add(Label("Max"));
        itemPanel.Children.Add(itemMax);
        itemPanel.Children.Add(Label("Choices（逗号分隔，Enum 用）"));
        itemPanel.Children.Add(itemChoices);
        itemPanel.Children.Add(Label("EnabledWhen（表达式，可空）"));
        var itemEnabledRow = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        var itemEnabledFx = new Button
        {
            Content = "ƒx 编辑表达式…", Padding = new Thickness(8, 3, 8, 3),
            Background = EditorUi.Panel, Foreground = EditorUi.Text, BorderBrush = EditorUi.Border,
            Margin = new Thickness(6, 0, 0, 0),
            ToolTip = "打开表达式二级编辑页（模板/变量/试算）；保存后写回 EnabledWhen 文本框，点「应用」生效",
        };
        itemEnabledFx.Click += (_, _) =>
        {
            var editor = new ExpressionEditorWindow("MFD 行 · EnabledWhen", itemEnabledWhen.Text ?? "",
                _set.BaseDirectory, ExpressionContext.General) { Owner = Window.GetWindow(itemPanel) ?? this };
            if (editor.ShowDialog() == true) itemEnabledWhen.Text = editor.Expression;
        };
        DockPanel.SetDock(itemEnabledFx, Dock.Right);
        itemEnabledRow.Children.Add(itemEnabledFx);
        itemEnabledRow.Children.Add(itemEnabledWhen);
        itemPanel.Children.Add(itemEnabledRow);

        var inspector = new StackPanel();
        inspector.Children.Add(new TextBlock
        {
            Text = "页面 / 行",
            Foreground = EditorUi.Accent,
            Margin = new Thickness(0, 0, 0, 8),
        });
        inspector.Children.Add(pagePanel);
        inspector.Children.Add(itemPanel);

        string? selectedPageId = null;
        string? selectedItemId = null;

        void ApplyFields()
        {
            if (selectedItemId is { } itemId)
            {
                var page = selectedPageId is null ? null : document.FindPage(selectedPageId);
                var item = page?.Items.FirstOrDefault(i => i.Id == itemId);
                if (page is null || item is null) return;
                var newItemId = itemIdField.Text.Trim();
                if (newItemId.Length > 0 && newItemId != item.Id)
                {
                    item.Id = newItemId;
                    selectedItemId = newItemId;
                }
                item.LabelKey = itemLabelKey.Text.Trim();
                item.LabelText = string.IsNullOrWhiteSpace(itemLabelText.Text) ? null : itemLabelText.Text.Trim();
                item.Kind = itemKind.SelectedItem as string ?? item.Kind;
                item.BindingKey = string.IsNullOrWhiteSpace(itemBinding.Text) ? null : itemBinding.Text.Trim();
                item.ActionId = string.IsNullOrWhiteSpace(itemAction.Text) ? null : itemAction.Text.Trim();
                item.SubPageId = string.IsNullOrWhiteSpace(itemSubPage.Text) ? null : itemSubPage.Text.Trim();
                item.Unit = itemUnit.Text.Trim();
                if (double.TryParse(itemStep.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var step)
                    && double.IsFinite(step) && step > 0) item.Step = step;
                item.Min = string.IsNullOrWhiteSpace(itemMin.Text)
                    ? double.MinValue
                    : double.TryParse(itemMin.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var min)
                        && double.IsFinite(min) ? min : double.MinValue;
                item.Max = string.IsNullOrWhiteSpace(itemMax.Text)
                    ? double.MaxValue
                    : double.TryParse(itemMax.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var max)
                        && double.IsFinite(max) ? max : double.MaxValue;
                item.Choices = string.IsNullOrWhiteSpace(itemChoices.Text)
                    ? null
                    : itemChoices.Text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
                item.EnabledWhen = string.IsNullOrWhiteSpace(itemEnabledWhen.Text) ? null : itemEnabledWhen.Text.Trim();
            }
            else if (selectedPageId is { } pageId)
            {
                var page = document.FindPage(pageId);
                if (page is null) return;
                page.TitleKey = pageTitle.Text.Trim();
                page.TitleText = string.IsNullOrWhiteSpace(pageTitleText.Text) ? null : pageTitleText.Text.Trim();
                page.MenuKey = pageMenu.Text.Trim();
                page.MenuText = string.IsNullOrWhiteSpace(pageMenuText.Text) ? null : pageMenuText.Text.Trim();
                page.MenuHintKey = pageHint.Text.Trim();
                page.ParentTitleKey = string.IsNullOrWhiteSpace(pageParent.Text) ? null : pageParent.Text.Trim();
                page.NoCache = pageNoCache.IsChecked == true;
            }
        }

        TreeViewItem? FindNode(ItemCollection nodes, object tag)
        {
            foreach (var node in nodes.OfType<TreeViewItem>())
            {
                if (ReferenceEquals(node.Tag, tag)) return node;
                if (FindNode(node.Items, tag) is { } child) return child;
            }
            return null;
        }

        void RebuildTree(string? selectPage, string? selectItem)
        {
            tree.Items.Clear();
            foreach (var page in document.Pages)
            {
                var pageNode = new TreeViewItem
                {
                    Header = $"{page.Id}  ·  {page.TitleText ?? page.TitleKey}",
                    Tag = page,
                    IsExpanded = page.Id == selectPage,
                };
                foreach (var item in page.Items)
                {
                    pageNode.Items.Add(new TreeViewItem
                    {
                        Header = (item.LabelText ?? item.LabelKey) + "  [" + item.Kind + "]",
                        Tag = item,
                    });
                }
                tree.Items.Add(pageNode);
            }
            var target = selectItem is not null
                ? document.FindItem(selectItem) is { } foundItem ? FindNode(tree.Items, foundItem) : null
                : selectPage is not null
                    ? document.FindPage(selectPage) is { } foundPage ? FindNode(tree.Items, foundPage) : null
                    : null;
            if (target is not null) target.IsSelected = true;
        }

        void Populate()
        {
            _mfdSelectedPageId = selectedPageId;
            _mfdSelectedItemId = selectedItemId;
            pagePanel.Visibility = Visibility.Collapsed;
            itemPanel.Visibility = Visibility.Collapsed;
            if (selectedItemId is { } itemId)
            {
                var item = document.FindItem(itemId);
                if (item is null) return;
                itemLabelKey.Text = item.LabelKey;
                itemLabelText.Text = item.LabelText ?? "";
                itemKind.SelectedItem = item.Kind;
                itemBinding.Text = item.BindingKey ?? "";
                itemAction.Text = item.ActionId ?? "";
                itemSubPage.Text = item.SubPageId ?? "";
                itemIdField.Text = item.Id;
                itemUnit.Text = item.Unit;
                itemStep.Text = item.Step.ToString("0.###", CultureInfo.InvariantCulture);
                itemMin.Text = item.Min <= -1e300 ? "" : item.Min.ToString("0.###", CultureInfo.InvariantCulture);
                itemMax.Text = item.Max >= 1e300 ? "" : item.Max.ToString("0.###", CultureInfo.InvariantCulture);
                itemChoices.Text = item.Choices is null ? "" : string.Join(",", item.Choices);
                itemEnabledWhen.Text = item.EnabledWhen ?? "";
                itemPanel.Visibility = Visibility.Visible;
            }
            else if (selectedPageId is { } pageId)
            {
                var page = document.FindPage(pageId);
                if (page is null) return;
                pageTitle.Text = page.TitleKey;
                pageTitleText.Text = page.TitleText ?? "";
                pageMenu.Text = page.MenuKey;
                pageMenuText.Text = page.MenuText ?? "";
                pageHint.Text = page.MenuHintKey;
                pageParent.Text = page.ParentTitleKey ?? "";
                pageNoCache.IsChecked = page.NoCache;
                pagePanel.Visibility = Visibility.Visible;
            }
        }

        tree.SelectedItemChanged += (_, args) =>
        {
            if ((args.NewValue as TreeViewItem)?.Tag is HudPageRecord page)
            {
                selectedPageId = page.Id;
                selectedItemId = null;
            }
            else if ((args.NewValue as TreeViewItem)?.Tag is HudPageItemRecord item)
            {
                selectedItemId = item.Id;
                selectedPageId = document.Pages.FirstOrDefault(p => p.Items.Contains(item))?.Id;
            }
            else
            {
                selectedPageId = null;
                selectedItemId = null;
            }
            Populate();
        };

        Button ToolButton(string text) => new()
        {
            Content = text,
            Padding = new Thickness(8, 3, 8, 3),
            Background = EditorUi.Panel,
            Foreground = EditorUi.Text,
            BorderBrush = EditorUi.Border,
            Margin = new Thickness(0, 0, 6, 0),
        };

        var addPage = ToolButton("新增页…");
        var removePage = ToolButton("删除页");
        var pageMoveUp = ToolButton("页上移");
        var pageMoveDown = ToolButton("页下移");
        var itemMoveUp = ToolButton("行上移");
        var itemMoveDown = ToolButton("行下移");
        var duplicate = ToolButton("复制行");
        var addRow = ToolButton("新增行…");
        var remove = ToolButton("删除行");
        var apply = ToolButton("应用修改");
        var save = ToolButton("保存");
        save.Background = EditorUi.Accent;
        save.Foreground = EditorUi.Background;
        var open = ToolButton("打开…");
        var refresh = ToolButton("重载");
        var bindingsBtn = ToolButton("绑定/动作…");
        var unitsNav = ToolButton("HUD 单元…");
        unitsNav.Click += (_, _) => OnEngineUnits(this, new RoutedEventArgs());
        var busRow = ToolButton("新增总线开关…");
        var remarksBtn = ToolButton("备注…");
        var quickBtn = ToolButton("快捷页…");
        var exportMfd = ToolButton("导出 MFD…");
        var importMfd = ToolButton("导入 MFD…");
        var newMfd = ToolButton("新建 MFD");
        var restoreMfd = ToolButton("恢复官方 MFD");
        var backupsMfd = ToolButton("备份/恢复…");

        void CommitCurrent()
        {
            ApplyFields();
            var errs = bindingCatalog is null
                ? document.Validate(null, knownVariables)
                : document.Validate(bindingCatalog.KnownKeys, knownVariables);
            if (errs.Count > 0) { SetProblems(errs); status.Foreground = EditorUi.Warning; status.Text = "校验失败：" + errs.Count + " 项"; return; }
            SetProblems(Array.Empty<string>());
            document.Save(path);
        }
        void ReloadFromDisk()
        {
            var reloaded = HudPageDocument.Load(path);
            if (reloaded is null) return;
            document = reloaded;
            selectedPageId = document.Pages.FirstOrDefault()?.Id;
            selectedItemId = null;
            RebuildTree(selectedPageId, null);
        }
        busRow.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(selectedPageId) || document.FindPage(selectedPageId) is null)
            {
                MessageBox.Show(window, "先在左侧选择一个页面。", "新增总线开关", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            CommitCurrent();
            if (AddBusControlRow(window, document, selectedPageId, s => status.Text = s))
            {
                document.Save(path);
                ReloadFromDisk();
            }
        };
        remarksBtn.Click += (_, _) =>
        {
            CommitCurrent();
            EditBusRemarks(window, document, s => status.Text = s);
            ReloadFromDisk();
        };
        quickBtn.Click += (_, _) =>
        {
            CommitCurrent();
            EditQuickPage(window, document, s => status.Text = s);
        };
        exportMfd.Click += (_, _) =>
        {
            CommitCurrent();
            ExportMfdDocument(window, document, s => status.Text = s);
        };
        importMfd.Click += (_, _) =>
        {
            CommitCurrent();
            if (ImportMfdDocument(window, document, s => status.Text = s)) ReloadFromDisk();
        };
        newMfd.Click += (_, _) =>
        {
            if (MessageBox.Show(window, "新建 MFD 布局：从经典 MFD 功能占位符开始（保留全部官方页面/行/控件绑定，分配新的随机根 ID；当前 MFD 会先归档到 backup-mfd-*）。继续？", "新建 MFD",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            MfdDocumentService.NewScratch(WtHud.AppPaths.DataDirectory);
            ReloadFromDisk();
            status.Text = "已新建 MFD（经典功能占位符）：" + MfdShortId(document);
        };
        restoreMfd.Click += (_, _) =>
        {
            if (MessageBox.Show(window, "恢复官方 MFD：当前自定义页、增量与对官方的覆盖会一起归档到 backup-mfd-*，界面回到纯官方。继续？", "恢复官方 MFD",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            var res = MfdDocumentService.RestoreOfficial(WtHud.AppPaths.DataDirectory);
            ReloadFromDisk();
            status.Text = res.Message;
        };
        backupsMfd.Click += (_, _) =>
        {
            if (SelectBackupAndRestore(window, s => status.Text = s)) ReloadFromDisk();
        };

        bindingsBtn.Click += (_, _) =>
        {
            var bindings = new ObservableCollection<BindingRow>(document.Bindings.Select(b => new BindingRow
            {
                Key = b.Key, Variable = b.Variable, Kind = b.Kind,
                Min = b.Min.ToString("0.###", CultureInfo.InvariantCulture),
                Max = b.Max.ToString("0.###", CultureInfo.InvariantCulture),
                Step = b.Step.ToString("0.###", CultureInfo.InvariantCulture),
                Choices = string.Join(",", b.Choices ?? Array.Empty<string>()),
                Expression = b.Expression ?? "",
                Condition = b.Condition ?? "",
                Invert = b.Invert ? "true" : "false",
            }));
            var actions = new ObservableCollection<ActionRow>(document.Actions.Select(a => new ActionRow
            {
                Key = a.Key, Variable = a.Variable, Kind = a.Kind, Value = a.Value,
                ValueExpression = a.ValueExpression ?? "", Condition = a.Condition ?? "",
            }));
            var dialog = new Window
            {
                Owner = window,
                Title = "用户绑定与动作",
                Width = 1180,
                Height = 720,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = EditorUi.Background,
            };
            var root = new DockPanel { Margin = new Thickness(14) };
            var toolbar2 = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            DataGrid MakeGrid<T>(ObservableCollection<T> source, params (string Header, string Path, double Width)[] cols)
            {
                var g = new DataGrid
                {
                    ItemsSource = source,
                    AutoGenerateColumns = false,
                    CanUserAddRows = false,
                    Height = 220,
                    Background = EditorUi.Input,
                    Foreground = EditorUi.Text,
                    RowBackground = EditorUi.Input,
                    AlternatingRowBackground = EditorUi.Panel,
                    BorderBrush = EditorUi.Border,
                    GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                };
                foreach (var (header, path, width) in cols)
                {
                    g.Columns.Add(new DataGridTextColumn
                    {
                        Header = header,
                        Binding = new System.Windows.Data.Binding(path)
                            { UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged },
                        Width = width > 0 ? new DataGridLength(width) : new DataGridLength(1, DataGridLengthUnitType.Star),
                    });
                }
                return g;
            }
            var bindingGrid = MakeGrid(bindings,
                ("Key", nameof(BindingRow.Key), 0), ("Variable", nameof(BindingRow.Variable), 130),
                ("Kind", nameof(BindingRow.Kind), 80), ("Min", nameof(BindingRow.Min), 60),
                ("Max", nameof(BindingRow.Max), 60), ("Step", nameof(BindingRow.Step), 60),
                ("Choices(逗号)", nameof(BindingRow.Choices), 130),
                ("Expression", nameof(BindingRow.Expression), 140),
                ("Condition", nameof(BindingRow.Condition), 120));
            var actionGrid = MakeGrid(actions,
                ("Key", nameof(ActionRow.Key), 0), ("Variable", nameof(ActionRow.Variable), 0),
                ("Kind", nameof(ActionRow.Kind), 100), ("Value", nameof(ActionRow.Value), 110),
                ("ValueExpression", nameof(ActionRow.ValueExpression), 160),
                ("Condition", nameof(ActionRow.Condition), 140));
            Button Btn(string text, bool accent = false) => new()
            {
                Content = text, Padding = new Thickness(9, 4, 9, 4),
                Background = accent ? EditorUi.Accent : EditorUi.Panel,
                Foreground = accent ? EditorUi.Background : EditorUi.Text,
                BorderBrush = EditorUi.Border, Margin = new Thickness(0, 0, 6, 0),
            };
            var addBinding = Btn("添加绑定");
            var delBinding = Btn("删除绑定");
            var addAction = Btn("添加动作");
            var delAction = Btn("删除动作");
            var editBindingValue = Btn("ƒx 绑定 Expression");
            var editBindingCondition = Btn("ƒx 绑定 Condition");
            void EditBindingExpression(bool condition)
            {
                if (bindingGrid.SelectedItem is not BindingRow row)
                {
                    MessageBox.Show(dialog, "先在 Bindings 表格里选中一行，再点「ƒx 绑定 …」。", "MFD 绑定/动作",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                var editor = new ExpressionEditorWindow("MFD 绑定 · " + (condition ? "Condition" : "Expression"),
                    condition ? row.Condition ?? "" : row.Expression ?? "", _set.BaseDirectory, ExpressionContext.General)
                { Owner = dialog };
                if (editor.ShowDialog() != true) return;
                if (condition) row.Condition = editor.Expression; else row.Expression = editor.Expression;
                bindingGrid.Items.Refresh();
            }
            editBindingValue.Click += (_, _) => EditBindingExpression(false);
            editBindingCondition.Click += (_, _) => EditBindingExpression(true);
            var editActionValue = Btn("ƒx 动作 ValueExpression");
            var editActionCondition = Btn("ƒx 动作 Condition");
            void EditActionExpression(bool condition)
            {
                if (actionGrid.SelectedItem is not ActionRow row)
                {
                    MessageBox.Show(dialog, "先在 Actions 表格里选中一行，再点「ƒx 动作 …」。", "MFD 绑定/动作",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                var label = "MFD 动作 · " + (condition ? "Condition" : "ValueExpression");
                var editor = new ExpressionEditorWindow(label, condition ? row.Condition ?? "" : row.ValueExpression ?? "",
                    _set.BaseDirectory, ExpressionContext.General) { Owner = dialog };
                if (editor.ShowDialog() != true) return;
                if (condition) row.Condition = editor.Expression; else row.ValueExpression = editor.Expression;
                actionGrid.Items.Refresh();
            }
            editActionValue.Click += (_, _) => EditActionExpression(false);
            editActionCondition.Click += (_, _) => EditActionExpression(true);
            var apply = Btn("应用", accent: true);
            addBinding.Click += (_, _) => bindings.Add(new BindingRow { Key = "user.binding" + (bindings.Count + 1), Variable = "myVar", Kind = "Toggle", Min = "0", Max = "100", Step = "1", Invert = "false" });
            delBinding.Click += (_, _) => { if (bindingGrid.SelectedItem is BindingRow row) bindings.Remove(row); };
            addAction.Click += (_, _) => actions.Add(new ActionRow { Key = "user.action" + (actions.Count + 1), Variable = "myVar", Kind = "Toggle", Value = "" });
            delAction.Click += (_, _) => { if (actionGrid.SelectedItem is ActionRow row) actions.Remove(row); };
            apply.Click += (_, _) =>
            {
                var nextBindings = new List<HudUserBindingRecord>();
                foreach (var row in bindings)
                {
                    if (string.IsNullOrWhiteSpace(row.Key) || string.IsNullOrWhiteSpace(row.Variable)) continue;
                    nextBindings.Add(new HudUserBindingRecord
                    {
                        Key = row.Key.Trim(), Variable = row.Variable.Trim(), Kind = row.Kind.Trim(),
                        Min = double.TryParse(row.Min, NumberStyles.Any, CultureInfo.InvariantCulture, out var mn) ? mn : 0,
                        Max = double.TryParse(row.Max, NumberStyles.Any, CultureInfo.InvariantCulture, out var mx) ? mx : 100,
                        Step = double.TryParse(row.Step, NumberStyles.Any, CultureInfo.InvariantCulture, out var st) ? st : 1,
                        Choices = string.IsNullOrWhiteSpace(row.Choices)
                            ? null
                            : row.Choices.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries),
                        Expression = string.IsNullOrWhiteSpace(row.Expression) ? null : row.Expression.Trim(),
                        Condition = string.IsNullOrWhiteSpace(row.Condition) ? null : row.Condition.Trim(),
                        Invert = row.Invert.Equals("true", StringComparison.OrdinalIgnoreCase),
                        Value = row.Value ?? "",
                    });
                }
                var nextActions = actions
                    .Where(a => !string.IsNullOrWhiteSpace(a.Key) && !string.IsNullOrWhiteSpace(a.Variable))
                    .Select(a => new HudUserActionRecord
                    {
                        Key = a.Key.Trim(), Variable = a.Variable.Trim(), Kind = a.Kind.Trim(), Value = a.Value,
                        ValueExpression = string.IsNullOrWhiteSpace(a.ValueExpression) ? null : a.ValueExpression.Trim(),
                        Condition = string.IsNullOrWhiteSpace(a.Condition) ? null : a.Condition.Trim(),
                    })
                    .ToList();
                document.Bindings = nextBindings;
                document.Actions = nextActions;
                var errors = bindingCatalog is null
                    ? document.Validate(null, knownVariables)
                    : document.Validate(bindingCatalog.KnownKeys, knownVariables);
                if (errors.Count > 0)
                {
                    MessageBox.Show(dialog, string.Join(Environment.NewLine, errors), "绑定/动作校验失败",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                dialog.Close();
                status.Text = "绑定/动作已应用，尚未保存";
            };
            foreach (var b in new[] { addBinding, delBinding, editBindingValue, editBindingCondition, addAction, delAction, editActionValue, editActionCondition, apply }) toolbar2.Children.Add(b);
            DockPanel.SetDock(toolbar2, Dock.Top);
            var body = new StackPanel();
            body.Children.Add(Label("Bindings（行 BindingKey 引用）"));
            body.Children.Add(bindingGrid);
            body.Children.Add(Label("Actions（行 ActionId 引用）"));
            body.Children.Add(actionGrid);
            root.Children.Add(toolbar2);
            root.Children.Add(body);
            dialog.Content = root;
            dialog.ShowDialog();
        };
        addPage.Click += (_, _) =>
        {
            var dialog = new Window
            {
                Owner = window,
                Title = "新增 MFD 页面",
                Width = 380,
                Height = 160,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = EditorUi.Background,
            };
            var panel = new StackPanel { Margin = new Thickness(16) };
            var name = Field();
            name.Text = "自定义页面";
            var ok = new Button
            {
                Content = "创建",
                Padding = new Thickness(10, 4, 10, 4),
                HorizontalAlignment = HorizontalAlignment.Right,
                Background = EditorUi.Accent,
                Foreground = EditorUi.Background,
                BorderBrush = EditorUi.Border,
            };
            ok.Click += (_, _) =>
            {
                var title = string.IsNullOrWhiteSpace(name.Text) ? "自定义页面" : name.Text.Trim();
                var created = document.AddPage(title);
                selectedPageId = created.Id;
                selectedItemId = null;
                dialog.Close();
                RebuildTree(selectedPageId, null);
            };
            panel.Children.Add(Label("页面名称"));
            panel.Children.Add(name);
            panel.Children.Add(ok);
            dialog.Content = panel;
            dialog.ShowDialog();
        };
        removePage.Click += (_, _) =>
        {
            if (selectedPageId is null) return;
            ApplyFields();
            if (!document.RemovePage(selectedPageId)) return;
            selectedPageId = document.Pages.FirstOrDefault()?.Id;
            selectedItemId = null;
            RebuildTree(selectedPageId, null);
        };
        apply.Click += (_, _) =>
        {
            ApplyFields();
            RebuildTree(selectedPageId, selectedItemId);
            status.Text = "已应用，尚未保存";
        };
        pageMoveUp.Click += (_, _) =>
        {
            if (selectedPageId is not null && document.MovePage(selectedPageId, -1))
                RebuildTree(selectedPageId, selectedItemId);
        };
        pageMoveDown.Click += (_, _) =>
        {
            if (selectedPageId is not null && document.MovePage(selectedPageId, 1))
                RebuildTree(selectedPageId, selectedItemId);
        };
        itemMoveUp.Click += (_, _) =>
        {
            if (selectedPageId is not null && selectedItemId is not null
                && document.MoveItem(selectedPageId, selectedItemId, -1))
                RebuildTree(selectedPageId, selectedItemId);
        };
        itemMoveDown.Click += (_, _) =>
        {
            if (selectedPageId is not null && selectedItemId is not null
                && document.MoveItem(selectedPageId, selectedItemId, 1))
                RebuildTree(selectedPageId, selectedItemId);
        };
        duplicate.Click += (_, _) =>
        {
            if (selectedPageId is null || selectedItemId is null) return;
            ApplyFields();
            var copy = document.DuplicateItem(selectedPageId, selectedItemId);
            if (copy is null) return;
            selectedItemId = copy.Id;
            RebuildTree(selectedPageId, selectedItemId);
        };
        addRow.Click += (_, _) =>
        {
            if (selectedPageId is not { } targetPageId) return;
            var entries = bindingCatalog?.Entries
                .Where(e => e.BindingKey is not null || e.ActionId is not null || e.SubPageId is not null)
                .ToList();
            if (entries is null || entries.Count == 0)
            {
                entries = document.Pages
                    .SelectMany(p => p.Items)
                    .Where(i => i.BindingKey is not null || i.ActionId is not null || i.SubPageId is not null)
                    .Select(i => new HudBindingEntry
                    {
                        Key = i.Id,
                        PageId = document.Pages.FirstOrDefault(p => p.Items.Contains(i))?.Id ?? "",
                        LabelKey = i.LabelKey,
                        LabelText = i.LabelText,
                        Kind = i.Kind,
                        Unit = i.Unit,
                        Step = i.Step,
                        Min = i.Min,
                        Max = i.Max,
                        Choices = i.Choices,
                        BindingKey = i.BindingKey,
                        ActionId = i.ActionId,
                        SubPageId = i.SubPageId,
                    })
                    .ToList();
            }
            if (entries.Count == 0) return;
            var picker = new Window
            {
                Owner = window,
                Title = "选择要复用的行",
                Width = 520,
                Height = 520,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = EditorUi.Background,
            };
            var pickerPanel = new DockPanel { Margin = new Thickness(14) };
            var list = new ListBox
            {
                Background = EditorUi.Input,
                Foreground = EditorUi.Text,
                BorderBrush = EditorUi.Border,
                ItemsSource = entries.Select(i =>
                    (i.LabelText ?? i.LabelKey) + "  [" + i.Kind + "]  " + i.Key).ToList(),
            };
            var ok = new Button
            {
                Content = "添加到当前页",
                Padding = new Thickness(10, 4, 10, 4),
                Background = EditorUi.Accent,
                Foreground = EditorUi.Background,
                BorderBrush = EditorUi.Border,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 8, 0, 0),
            };
            ok.Click += (_, _) =>
            {
                if (list.SelectedIndex < 0) return;
                var entry = entries[list.SelectedIndex];
                var created = document.AddItemFromCatalog(targetPageId, entry);
                if (created is null) return;
                selectedPageId = targetPageId;
                selectedItemId = created.Id;
                picker.Close();
                RebuildTree(selectedPageId, selectedItemId);
            };
            DockPanel.SetDock(ok, Dock.Bottom);
            pickerPanel.Children.Add(ok);
            pickerPanel.Children.Add(list);
            picker.Content = pickerPanel;
            picker.ShowDialog();
        };
        remove.Click += (_, _) =>
        {
            if (selectedPageId is null || selectedItemId is null) return;
            var pageId = selectedPageId;
            document.RemoveItem(pageId, selectedItemId);
            selectedItemId = null;
            RebuildTree(pageId, null);
        };
        save.Click += (_, _) =>
        {
            ApplyFields();
            var errors = bindingCatalog is null
                ? document.Validate(null, knownVariables)
                : document.Validate(bindingCatalog.KnownKeys, knownVariables);
            if (errors.Count > 0)
            {
                SetProblems(errors);
                status.Foreground = EditorUi.Warning;
                status.Text = "校验失败：" + errors.Count + " 项（见底部问题面板）";
                return;
            }
            SetProblems(Array.Empty<string>());
            document.Save(path);
            RebuildTree(selectedPageId, selectedItemId);
            status.Text = "已保存：" + path;
        };
        refresh.Click += (_, _) =>
        {
            var reloaded = HudPageDocument.Load(path);
            if (reloaded is null) return;
            document = reloaded;
            bindingCatalog = HudBindingCatalog.Load(catalogPath);
            knownVariables = HudVariableStore.Load(WtHud.AppPaths.DataDirectory).ToVariables().Keys.ToList();
            selectedPageId = document.Pages.FirstOrDefault()?.Id;
            selectedItemId = null;
            RebuildTree(selectedPageId, null);
            status.Text = "已重载";
        };
        open.Click += (_, _) =>
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "MFD 页面 (*.json)|*.json",
                Title = "选择 mfd-pages.json",
            };
            if (dialog.ShowDialog() != true) return;
            var loaded = HudPageDocument.Load(dialog.FileName);
            if (loaded is null)
            {
                MessageBox.Show(window, "无法读取该文档。", "MFD 页面",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            path = dialog.FileName;
            document = loaded;
            bindingCatalog = HudBindingCatalog.Load(catalogPath);
            knownVariables = HudVariableStore.Load(WtHud.AppPaths.DataDirectory).ToVariables().Keys.ToList();
            selectedPageId = document.Pages.FirstOrDefault()?.Id;
            selectedItemId = null;
            window.Title = "MFD 自定义页面 · " + path;
            RebuildTree(selectedPageId, null);
            status.Text = "已打开：" + path;
        };

        var toolbar = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        foreach (var button in new[]
                 {
                     open, refresh, apply, save, addPage, removePage, pageMoveUp, pageMoveDown,
                     itemMoveUp, itemMoveDown, duplicate, addRow, remove, bindingsBtn, unitsNav,
                     busRow, remarksBtn, exportMfd, importMfd, newMfd, restoreMfd, backupsMfd,
                     quickBtn,
                 })
            toolbar.Children.Add(button);
        toolbar.Children.Add(status);

        var body = new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(380) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var scrollInspector = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = inspector,
        };
        Grid.SetColumn(tree, 0);
        Grid.SetColumn(scrollInspector, 1);
        body.Children.Add(tree);
        body.Children.Add(scrollInspector);

        DockPanel.SetDock(toolbar, Dock.Top);
        root.Children.Add(toolbar);
        root.Children.Add(body);

        selectedPageId = document.Pages.FirstOrDefault()?.Id;
        RebuildTree(selectedPageId, null);
        status.Text = "ID " + MfdShortId(document);
        _mfdNavigate = (pageId, itemId) =>
        {
            selectedPageId = pageId;
            selectedItemId = itemId;
            RebuildTree(pageId, itemId);
        };
        return root;
    }

    private static TextBox Field() => new()
    {
        Background = EditorUi.Input,
        Foreground = EditorUi.Text,
        Margin = new Thickness(0, 0, 0, 8),
    };
}


public sealed class BindingRow
{
    public string Key { get; set; } = "";
    public string Variable { get; set; } = "";
    public string Kind { get; set; } = "Toggle";
    public string Min { get; set; } = "0";
    public string Max { get; set; } = "100";
    public string Step { get; set; } = "1";
    public string Choices { get; set; } = "";
    public string Expression { get; set; } = "";
    public string Condition { get; set; } = "";
    public string Invert { get; set; } = "false";
    public string Value { get; set; } = "";
}

public sealed class ActionRow
{
    public string Key { get; set; } = "";
    public string Variable { get; set; } = "";
    public string Kind { get; set; } = "Toggle";
    public string Value { get; set; } = "";
    public string ValueExpression { get; set; } = "";
    public string Condition { get; set; } = "";
}
