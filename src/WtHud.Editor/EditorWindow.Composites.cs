// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;

namespace WtHud.UI.EditorWpf;

public sealed partial class EditorWindow
{
    private void ShowCompositeHub(Window owner, TreeView tree, TextBox details, List<HudUnit> units)
    {
        var dataDir = WtHud.AppPaths.DataDirectory;
        // Adopt the same Blueprint theme resources as the main workbench (Themes/Colors.xaml):
        // blueprint-grid background, deep-blue panels, cyan accent, rounded 10/8/6 corners,
        // Microsoft YaHei UI typography and raised-blue secondary buttons.
        var theme = new ResourceDictionary { Source = new Uri("pack://application:,,,/Themes/Colors.xaml", UriKind.Absolute) };
        Brush TB(string key) => theme[key] as Brush ?? EditorUi.Text;
        var windowBg = TB("BlueprintGridBrush");
        var panelBrush = TB("PanelBrush");
        var inputBrush = TB("InputBrush");
        var raisedBrush = TB("RaisedBrush");
        var borderBrush = TB("BorderBrush");
        var borderStrongBrush = TB("BorderStrongBrush");
        var dividerBrush = TB("DividerBrush");
        var textBrush = TB("TextBrush");
        var textSecondaryBrush = TB("TextSecondaryBrush");
        var mutedBrush = TB("TextMutedBrush");
        var textDisabledBrush = TB("TextDisabledBrush");
        var textInverseBrush = TB("TextInverseBrush");
        var accentBrush = TB("AccentBrush");
        var accentHoverBrush = TB("AccentHoverBrush");
        var accentPressedBrush = TB("AccentPressedBrush");
        var selectionBrush = TB("SelectionBrush");
        var selectionBorderBrush = TB("SelectionBorderBrush");
        var successBrush = TB("SuccessBrush");
        var warningBrush = TB("WarningBrush");
        var window = new Window
        {
            Owner = owner, Title = "组合图元库", Width = 980, Height = 720,
            MinWidth = 860, MinHeight = 600,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = windowBg, ResizeMode = ResizeMode.CanResizeWithGrip,
            FontFamily = theme["UiFontFamily"] as FontFamily ?? new FontFamily("Microsoft YaHei UI"),
            FontSize = theme["BodyFontSize"] is double bodySize ? bodySize : 12,
        };
        window.Resources.MergedDictionaries.Add(theme);

        Style HubButtonStyle(Brush normal, Brush hover, Brush pressed, bool primary)
        {
            var style = new Style(typeof(Button));
            style.Setters.Add(new Setter(Control.ForegroundProperty, primary ? textInverseBrush : textBrush));
            style.Setters.Add(new Setter(Control.BackgroundProperty, normal));
            style.Setters.Add(new Setter(Control.BorderBrushProperty, primary ? normal : borderStrongBrush));
            style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
            style.Setters.Add(new Setter(Control.CursorProperty, System.Windows.Input.Cursors.Hand));
            if (primary) style.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
            string Hex(Brush b) => ((SolidColorBrush)b).Color.ToString();
            var xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type Button}'>" +
                "<Border x:Name='bd' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' " +
                "BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='8' Padding='{TemplateBinding Padding}'>" +
                "<ContentPresenter x:Name='cp' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' " +
                "VerticalAlignment='{TemplateBinding VerticalContentAlignment}' TextElement.Foreground='{TemplateBinding Foreground}'/>" +
                "</Border><ControlTemplate.Triggers>" +
                $"<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bd' Property='Background' Value='{Hex(hover)}'/></Trigger>" +
                $"<Trigger Property='IsPressed' Value='True'><Setter TargetName='bd' Property='Background' Value='{Hex(pressed)}'/></Trigger>" +
                $"<Trigger Property='IsEnabled' Value='False'><Setter TargetName='bd' Property='Background' Value='{Hex(panelBrush)}'/>" +
                $"<Setter TargetName='bd' Property='BorderBrush' Value='{Hex(borderBrush)}'/><Setter TargetName='bd' Property='Opacity' Value='0.62'/>" +
                $"<Setter TargetName='cp' Property='TextElement.Foreground' Value='{Hex(textDisabledBrush)}'/></Trigger>" +
                "</ControlTemplate.Triggers></ControlTemplate>";
            style.Setters.Add(new Setter(Control.TemplateProperty, (ControlTemplate)System.Windows.Markup.XamlReader.Parse(xaml)));
            return style;
        }
        var primaryButtonStyle = HubButtonStyle(accentBrush, accentHoverBrush, accentPressedBrush, primary: true);
        var secondaryButtonStyle = HubButtonStyle(raisedBrush, TB("RaisedHoverBrush"), inputBrush, primary: false);
        var root = new Grid { Margin = new Thickness(20, 18, 20, 16) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // ---- header ----
        var header = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var titleStack = new StackPanel();
        titleStack.Children.Add(new TextBlock
        {
            Text = "组合图元库", FontSize = 24, FontWeight = FontWeights.SemiBold, Foreground = textBrush,
        });
        titleStack.Children.Add(new TextBlock
        {
            Text = "保存/复用可编辑图元组合 · 实例存为 Group + 展开部件 · 用户定义随包分享（引用闭包），官方定义随程序内置",
            Foreground = textSecondaryBrush, FontSize = 12.5, Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap,
        });
        header.Children.Add(titleStack);
        var headerCount = new TextBlock
        {
            Foreground = mutedBrush, FontSize = 12, VerticalAlignment = VerticalAlignment.Bottom,
            HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(12, 0, 0, 2),
        };
        Grid.SetColumn(headerCount, 1);
        header.Children.Add(headerCount);
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        // ---- selected unit context ----
        HudUnit? currentSelected = (tree.SelectedItem as TreeViewItem)?.Tag as HudUnit;
        var selTitle = new TextBlock { Foreground = textBrush, FontSize = 14, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        var selSub = new TextBlock { Foreground = mutedBrush, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
        var primaryBtn = new Button
        {
            Padding = new Thickness(13, 7, 13, 7), Margin = new Thickness(10, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center, Style = primaryButtonStyle,
        };
        var ungroupBtn = new Button
        {
            Content = "取消组合…", Padding = new Thickness(11, 7, 11, 7), Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center, ToolTip = "删除组合元数据，保留展开的部件为普通 Group（会先确认）",
            Style = secondaryButtonStyle,
        };
        var selCard = new Border
        {
            Background = panelBrush, BorderBrush = borderBrush, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 0, 0, 12),
        };
        var selGrid = new Grid();
        selGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        selGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var selText = new StackPanel();
        selText.Children.Add(new TextBlock { Text = "当前画布选中", Foreground = textSecondaryBrush, FontSize = 11, Margin = new Thickness(0, 0, 0, 2) });
        selText.Children.Add(selTitle);
        selText.Children.Add(selSub);
        selGrid.Children.Add(selText);
        var selActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        selActions.Children.Add(primaryBtn);
        selActions.Children.Add(ungroupBtn);
        Grid.SetColumn(selActions, 1);
        selGrid.Children.Add(selActions);
        selCard.Child = selGrid;
        Grid.SetRow(selCard, 1);
        root.Children.Add(selCard);

        // ---- main two-pane area ----
        var main = new Grid();
        main.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(390) });
        main.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(main, 2);
        root.Children.Add(main);

        var left = new Grid { Margin = new Thickness(0, 0, 12, 0) };
        left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        left.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        main.Children.Add(left);

        var filterRow = new Grid();
        filterRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        filterRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var searchHost = new Grid();
        var searchBox = new TextBox
        {
            Background = inputBrush, Foreground = textBrush, BorderBrush = borderStrongBrush,
            Height = 34, Padding = new Thickness(10, 6, 10, 6), CaretBrush = textBrush,
            SelectionBrush = accentBrush,
            ToolTip = "搜索名称、id 或说明（Ctrl+F）", VerticalContentAlignment = VerticalAlignment.Center,
        };
        System.Windows.Automation.AutomationProperties.SetName(searchBox, "搜索组合图元");
        searchHost.Children.Add(searchBox);
        var searchPlaceholder = new TextBlock
        {
            Text = "搜索名称 / id / 说明…  (Ctrl+F)", Foreground = mutedBrush, FontSize = 12,
            Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false, Visibility = Visibility.Visible,
        };
        searchHost.Children.Add(searchPlaceholder);
        filterRow.Children.Add(searchHost);
        var filterButtons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0) };
        var activeFilter = 0;
        var filterLabels = new[] { "全部", "官方", "用户" };
        var filterBtnList = new List<Button>();
        for (var fi = 0; fi < filterLabels.Length; fi++)
        {
            var idx = fi;
            var fb = new Button
            {
                Content = filterLabels[fi], Padding = new Thickness(11, 6, 11, 6), Margin = new Thickness(fi == 0 ? 0 : 5, 0, 0, 0),
                Style = fi == 0 ? primaryButtonStyle : secondaryButtonStyle,
                ToolTip = fi == 0 ? "显示全部组合" : fi == 1 ? "仅显示官方内置组合" : "仅显示本机用户组合",
            };
            filterBtnList.Add(fb);
            filterButtons.Children.Add(fb);
        }
        Grid.SetColumn(filterButtons, 1);
        filterRow.Children.Add(filterButtons);
        Grid.SetRow(filterRow, 0);
        left.Children.Add(filterRow);

        var list = new ListBox
        {
            Background = Brushes.Transparent, Foreground = textBrush, BorderThickness = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            ToolTip = "双击或按 Enter 插入选中的组合",
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        var itemStyle = new Style(typeof(ListBoxItem));
        itemStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10, 8, 10, 8)));
        itemStyle.Setters.Add(new Setter(Control.MarginProperty, new Thickness(0, 0, 0, 2)));
        itemStyle.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        itemStyle.Setters.Add(new Setter(Control.ForegroundProperty, textBrush));
        itemStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        itemStyle.Setters.Add(new Setter(Control.BorderBrushProperty, Brushes.Transparent));
        itemStyle.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
        var selectedTrigger = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
        selectedTrigger.Setters.Add(new Setter(Control.BackgroundProperty, selectionBrush));
        selectedTrigger.Setters.Add(new Setter(Control.BorderBrushProperty, selectionBorderBrush));
        itemStyle.Triggers.Add(selectedTrigger);
        var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hoverTrigger.Setters.Add(new Setter(Control.BackgroundProperty, TB("RaisedHoverBrush")));
        itemStyle.Triggers.Add(hoverTrigger);
        list.ItemContainerStyle = itemStyle;
        var listBorder = new Border
        {
            Background = inputBrush, BorderBrush = borderBrush, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 10, 0, 0), Child = list,
        };
        Grid.SetRow(listBorder, 2);
        left.Children.Add(listBorder);

        var countText = new TextBlock { Foreground = mutedBrush, FontSize = 11.5, Margin = new Thickness(0, 7, 0, 0) };
        Grid.SetRow(countText, 3);
        left.Children.Add(countText);

        // ---- detail pane ----
        var detailBorder = new Border
        {
            Background = panelBrush, BorderBrush = borderBrush, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10), Padding = new Thickness(16, 14, 16, 14),
        };
        var detailScroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Background = Brushes.Transparent,
        };
        var detailHost = new StackPanel();
        detailScroll.Content = detailHost;
        detailBorder.Child = detailScroll;
        Grid.SetColumn(detailBorder, 1);
        main.Children.Add(detailBorder);

        HudCompositeDef? currentDef = null;
        CheckBox? nestCheck = null;

        int CountUsage(string id)
        {
            var n = 0;
            WalkUnits(units, u => { if (string.Equals(HudCompositeStore.GetCompositeId(u), id, StringComparison.OrdinalIgnoreCase)) n++; });
            return n;
        }
        Border Badge(string text, Brush bg, Brush fg, bool border = false) => new()
        {
            Background = bg, CornerRadius = new CornerRadius(6),
            BorderBrush = border ? borderStrongBrush : Brushes.Transparent, BorderThickness = new Thickness(border ? 1 : 0),
            Padding = new Thickness(7, 2, 7, 2), Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = text, Foreground = fg, FontSize = 10.5, FontWeight = FontWeights.SemiBold },
        };
        Button SmallButton(string text, string? tip = null) => new()
        {
            Content = text, Padding = new Thickness(10, 6, 10, 6), ToolTip = tip, Margin = new Thickness(0, 0, 6, 6),
            Style = secondaryButtonStyle,
        };
        void UpdateSelectedContext()
        {
            currentSelected = (tree.SelectedItem as TreeViewItem)?.Tag as HudUnit;
            if (currentSelected is null)
            {
                selTitle.Text = "未选中单元";
                selSub.Text = "从左侧组合库选一个组合插入；或关闭本窗口，在 HUD 单元树里选中单元后再打开（可把单元/Group 保存为组合）。";
                primaryBtn.Content = "保存选中为组合图元…";
                primaryBtn.IsEnabled = false;
                ungroupBtn.IsEnabled = false;
            }
            else if (HudCompositeStore.IsComposite(currentSelected))
            {
                var cid = HudCompositeStore.GetCompositeId(currentSelected);
                var def = cid is null ? null : HudCompositeStore.Find(dataDir, cid);
                var cname = currentSelected.Data.TryGetValue(HudCompositeStore.NameKey, out var nv) ? nv.AsText() : cid;
                selTitle.Text = $"{currentSelected.Id}    ·    组合实例「{cname}」";
                selSub.Text = def is null
                    ? $"定义 {cid} 不在本机库中（仍显示展开部件；可取消组合或另存为新组合定义）"
                    : def.IsOfficial
                        ? $"官方定义 {def.Id} · v{def.Version} · {currentSelected.Children.Count} parts · 可另存为用户组合后修改"
                        : $"用户定义 {def.Id} · v{def.Version} · {currentSelected.Children.Count} parts · 可编辑后更新定义";
                primaryBtn.Content = def is null ? "另存为用户组合…" : def.IsOfficial ? "另存实例为用户组合…" : "用当前实例更新定义…";
                primaryBtn.IsEnabled = true;
                ungroupBtn.IsEnabled = true;
            }
            else
            {
                selTitle.Text = $"{currentSelected.Id}    ·    {currentSelected.Role} / {currentSelected.Primitive}";
                selSub.Text = currentSelected.Primitive == HudUnitPrimitive.Group && currentSelected.Children.Count == 0
                    ? "这个 Group 还没有子单元；先在树里给它添加子单元，再回来保存为组合。"
                    : "将把该单元（Group 则含其子单元）保存为新的用户组合定义，并立即转换为组合实例。";
                primaryBtn.Content = "保存选中为组合图元…";
                primaryBtn.IsEnabled = true;
                ungroupBtn.IsEnabled = false;
            }
        }

        void InsertSelected()
        {
            if (currentDef is null) return;
            var def = currentDef;
            var selectedNow = currentSelected;
            var nested = nestCheck?.IsChecked == true && selectedNow is not null && HudCompositeStore.IsComposite(selectedNow);
            var baseName = def.Id.Replace("official.", "").Replace("user.", "").Split('.')[0];
            var id = "comp." + (string.IsNullOrWhiteSpace(baseName) ? "composite" : baseName) + "." + Guid.NewGuid().ToString("N")[..6];
            var catalog = HudCompositeStore.All(dataDir);
            var group = HudCompositeStore.CreateInstance(def, id, new HudUnitPlacement { Anchor = HudAnchor.Center }, "editor", null, catalog);
            if (nested && selectedNow is not null)
            {
                group.Placement = new HudUnitPlacement { Anchor = HudAnchor.Center, OffsetXDeg = 0, OffsetYDeg = 0, Scale = 1 };
                selectedNow.Children.Add(group);
            }
            else units.Add(group);
            RebuildUnitTree(tree, units);
            SelectUnitNode(tree.Items, group);
            details.Text = DescribeUnit(group);
            window.Close();
        }

        void UpdateDetail()
        {
            detailScroll.ScrollToTop();
            detailHost.Children.Clear();
            currentDef = (list.SelectedItem as ListBoxItem)?.Tag as HudCompositeDef;
            var def = currentDef;
            if (def is null)
            {
                detailHost.Children.Add(new TextBlock
                {
                    Text = "没有匹配的组合图元", Foreground = textBrush, FontSize = 15, FontWeight = FontWeights.SemiBold,
                    Margin = new Thickness(0, 8, 0, 6),
                });
                detailHost.Children.Add(new TextBlock
                {
                    Text = "调整搜索关键字或筛选条件；也可以关闭本窗口，在 HUD 单元树里选中单元/Group，再用上方按钮保存为新组合。",
                    Foreground = mutedBrush, FontSize = 12, TextWrapping = TextWrapping.Wrap,
                });
                return;
            }
            var usage = CountUsage(def.Id);
            var nameRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
            nameRow.Children.Add(new TextBlock
            {
                Text = def.Name, Foreground = textBrush, FontSize = 16, FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 2, 0),
            });
            nameRow.Children.Add(Badge(def.IsOfficial ? "官方" : "用户", def.IsOfficial ? accentBrush : successBrush, textInverseBrush));
            if (!string.IsNullOrWhiteSpace(def.Generator)) nameRow.Children.Add(Badge("生成器 " + def.Generator, warningBrush, textInverseBrush));
            if (usage > 0) nameRow.Children.Add(Badge($"草稿使用 {usage}", raisedBrush, textSecondaryBrush, border: true));
            detailHost.Children.Add(nameRow);
            var idRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            idRow.Children.Add(new TextBlock
            {
                Text = def.Id, Foreground = mutedBrush, FontSize = 12, VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 300,
            });
            var copyId = new Button
            {
                Content = "复制 id", Padding = new Thickness(7, 2, 7, 2), FontSize = 11,
                Margin = new Thickness(8, 0, 0, 0), ToolTip = "复制定义 id 到剪贴板",
                Style = secondaryButtonStyle,
            };
            copyId.Click += (_, _) => { try { Clipboard.SetText(def.Id); } catch { } };
            idRow.Children.Add(copyId);
            detailHost.Children.Add(idRow);
            detailHost.Children.Add(new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(def.Description) ? "（无说明）" : def.Description,
                Foreground = textBrush, FontSize = 12.5, TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10), Opacity = string.IsNullOrWhiteSpace(def.Description) ? 0.55 : 0.9,
            });

            IReadOnlyList<HudCompositePart> previewParts;
            if (string.IsNullOrWhiteSpace(def.Generator)) previewParts = def.Parts;
            else
            {
                try { previewParts = HudCompositeGenerators.Expand(def.Generator, def, HudCompositeStore.DefaultParams(def)); }
                catch { previewParts = Array.Empty<HudCompositePart>(); }
            }
            var metaGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            metaGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(92) });
            metaGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var metaRows = new (string Label, string Value)[]
            {
                ("类型", (def.IsOfficial ? "官方内置定义" : "本机用户定义") + (string.IsNullOrWhiteSpace(def.Generator) ? "" : $" · 生成器 {def.Generator}")),
                ("版本 / 作者", $"v{def.Version}" + (string.IsNullOrWhiteSpace(def.Author) ? " · 作者未填" : " · " + def.Author)),
                ("部件", string.IsNullOrWhiteSpace(def.Generator) ? $"{def.Parts.Count} parts" : $"由 {def.Generator} 生成 {previewParts.Count} parts（默认参数）"),
                ("参数", def.Params.Count == 0 ? "无" : def.Params.Count + " 个（实例可覆盖）"),
                ("草稿实例", usage == 0 ? "尚未使用" : $"{usage} 个实例（本编辑草稿）"),
            };
            for (var i = 0; i < metaRows.Length; i++)
            {
                var row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(92) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var l = new TextBlock { Text = metaRows[i].Label, Foreground = mutedBrush, FontSize = 12, Margin = new Thickness(0, 2, 0, 2) };
                var v = new TextBlock { Text = metaRows[i].Value, Foreground = textBrush, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2) };
                row.Children.Add(l);
                Grid.SetColumn(v, 1);
                row.Children.Add(v);
                Grid.SetColumnSpan(row, 2);
                metaGrid.Children.Add(row);
                metaGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                Grid.SetRow(row, i);
            }
            detailHost.Children.Add(metaGrid);

            if (def.Params.Count > 0)
            {
                detailHost.Children.Add(new TextBlock { Text = $"参数（{def.Params.Count}）", Foreground = textBrush, FontWeight = FontWeights.SemiBold, FontSize = 12.5, Margin = new Thickness(0, 4, 0, 5) });
                var chips = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
                foreach (var param in def.Params)
                {
                    var val = param.Default.Length > 14 ? param.Default[..14] + "…" : param.Default;
                    chips.Children.Add(new Border
                    {
                        Background = inputBrush, BorderBrush = borderBrush, BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(6), Padding = new Thickness(7, 3, 7, 3), Margin = new Thickness(0, 0, 5, 5),
                        ToolTip = $"{(string.IsNullOrWhiteSpace(param.Label) ? param.Key : param.Label)} · {param.Type}\n默认：{(string.IsNullOrWhiteSpace(param.Default) ? "（空）" : param.Default)}" + (string.IsNullOrWhiteSpace(param.Description) ? "" : "\n" + param.Description),
                        Child = new TextBlock { Text = $"{param.Key}={(val.Length == 0 ? "—" : val)}", Foreground = textSecondaryBrush, FontSize = 11 },
                    });
                }
                detailHost.Children.Add(chips);
            }

            detailHost.Children.Add(new TextBlock { Text = $"部件预览（{previewParts.Count}）", Foreground = textBrush, FontWeight = FontWeights.SemiBold, FontSize = 12.5, Margin = new Thickness(0, 4, 0, 5) });
            if (previewParts.Count == 0)
                detailHost.Children.Add(new TextBlock { Text = "（没有部件）", Foreground = mutedBrush, FontSize = 12, Margin = new Thickness(0, 0, 0, 8) });
            else
            {
                var partsPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };
                foreach (var part in previewParts.Take(8))
                {
                    partsPanel.Children.Add(new TextBlock
                    {
                        Text = $"{part.Id}   ·   {part.Primitive}   ·   ({part.OffsetXDeg:0.##}, {part.OffsetYDeg:0.##})°",
                        Foreground = mutedBrush, FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis,
                        Margin = new Thickness(0, 0, 0, 2), ToolTip = string.IsNullOrWhiteSpace(part.Text) ? null : "文本：" + part.Text,
                    });
                }
                if (previewParts.Count > 8)
                    partsPanel.Children.Add(new TextBlock { Text = $"… 还有 {previewParts.Count - 8} 个部件", Foreground = mutedBrush, FontSize = 11.5, Opacity = 0.8 });
                detailHost.Children.Add(partsPanel);
            }

            detailHost.Children.Add(new Border { Height = 1, Background = dividerBrush, Margin = new Thickness(0, 8, 0, 10) });
            var selectedNow = currentSelected;
            var canNest = selectedNow is not null && HudCompositeStore.IsComposite(selectedNow);
            nestCheck = new CheckBox
            {
                Content = canNest
                    ? $"作为当前选中组合的子组合插入（嵌套到 {selectedNow!.Id}）"
                    : "作为子组合插入（先在画布树中选中一个组合实例）",
                Foreground = textBrush, IsEnabled = canNest, IsChecked = false,
                Margin = new Thickness(0, 0, 0, 7),
                ToolTip = "嵌套：新组合成为选中组合的子 Group（局部 0,0）；不勾选则插入为根级实例。",
            };
            detailHost.Children.Add(nestCheck);
            var insertRow = new StackPanel { Orientation = Orientation.Horizontal };
            var insertBtn = new Button
            {
                Content = "插入选中组合", Padding = new Thickness(15, 7, 15, 7),
                ToolTip = "插入组合实例；若勾选嵌套则进入当前选中组合，否则插入根级。插入后关闭本窗口并在树中选中新实例。",
                Style = primaryButtonStyle,
            };
            insertBtn.Click += (_, _) => InsertSelected();
            insertRow.Children.Add(insertBtn);
            insertRow.Children.Add(new TextBlock
            {
                Text = canNest ? "勾选则嵌套，否则插入根级" : "插入根级实例",
                Foreground = mutedBrush, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(9, 0, 0, 0),
            });
            detailHost.Children.Add(insertRow);

            detailHost.Children.Add(new TextBlock { Text = "管理此定义", Foreground = mutedBrush, FontSize = 11, Margin = new Thickness(0, 12, 0, 5) });
            var libRow = new WrapPanel();
            var copyBtn = SmallButton("复制为我的组合…", "复制成新的用户定义（生成器会物化为可编辑静态部件）");
            copyBtn.Click += (_, _) =>
            {
                if (currentDef is not { } src) return;
                var newId = HudCompositeStore.NewUserId(src.Name + " copy");
                var clone = HudCompositeStore.CloneDefinition(src, newId, src.Name + " 副本", HudCompositeStore.NamespaceUser);
                HudCompositeStore.MaterializeGenerator(clone);
                var file = HudCompositeStore.Load(dataDir);
                file.Composites.RemoveAll(x => string.Equals(x.Id, newId, StringComparison.OrdinalIgnoreCase));
                file.Composites.Add(clone);
                HudCompositeStore.Save(dataDir, file);
                SelectAllAndReload(newId);
            };
            libRow.Children.Add(copyBtn);
            var renameBtn = SmallButton("重命名/编辑…", "修改用户定义的名称/版本/作者/说明（官方定义请先复制）");
            renameBtn.IsEnabled = !def.IsOfficial;
            renameBtn.Click += (_, _) =>
            {
                if (currentDef is not { } src || src.IsOfficial) return;
                var edited = EditUserCompositeDialog(window, src);
                if (edited is null) return;
                var file = HudCompositeStore.Load(dataDir);
                var idx = file.Composites.FindIndex(x => string.Equals(x.Id, src.Id, StringComparison.OrdinalIgnoreCase));
                if (idx < 0) return;
                file.Composites[idx] = edited;
                HudCompositeStore.Save(dataDir, file);
                WalkUnits(units, u =>
                {
                    if (!string.Equals(HudCompositeStore.GetCompositeId(u), src.Id, StringComparison.OrdinalIgnoreCase)) return;
                    u.Data[HudCompositeStore.NameKey] = HudValue.FromText(edited.Name);
                    u.Data[HudCompositeStore.VersionKey] = HudValue.FromText(edited.Version);
                });
                RebuildUnitTree(tree, units);
                if (currentSelected is not null) SelectUnitNode(tree.Items, currentSelected);
                details.Text = currentSelected is null ? "" : DescribeUnit(currentSelected);
                SelectAllAndReload(edited.Id);
                UpdateSelectedContext();
            };
            libRow.Children.Add(renameBtn);
            var deleteBtn = SmallButton("删除用户组合", "从本机库删除该用户定义；已插入实例仍保留展开部件（官方定义不可删）");
            deleteBtn.IsEnabled = !def.IsOfficial;
            deleteBtn.Click += (_, _) =>
            {
                if (currentDef is not { } src || src.IsOfficial) return;
                var used = CountUsage(src.Id);
                var answer = MessageBox.Show(window,
                    $"删除用户组合定义“{src.Name}” ({src.Id})？\n\n" +
                    (used > 0 ? $"当前草稿有 {used} 个实例引用它：实例仍保留展开的部件与当前参数（画面不丢），但之后无法再从定义更新参数/part。\n\n" : "") +
                    "官方定义不受影响。",
                    "删除用户组合", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (answer != MessageBoxResult.Yes) return;
                var file = HudCompositeStore.Load(dataDir);
                file.Composites.RemoveAll(x => string.Equals(x.Id, src.Id, StringComparison.OrdinalIgnoreCase));
                HudCompositeStore.Save(dataDir, file);
                SelectAllAndReload();
                UpdateSelectedContext();
            };
            libRow.Children.Add(deleteBtn);
            detailHost.Children.Add(libRow);
            detailHost.Children.Add(new TextBlock
            {
                Text = def.IsOfficial ? "官方定义只读；用“复制为我的组合…”得到可修改的用户组合，或用上方“另存实例为用户组合…”。" : "修改 part / 参数默认值：选中一个实例后打开“编辑选中…”，改部件或参数后回这里“用当前实例更新定义…”。",
                Foreground = mutedBrush, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0),
            });
        }

        void ReloadList(string? selectId = null)
        {
            var keep = selectId ?? currentDef?.Id ?? ((list.SelectedItem as ListBoxItem)?.Tag as HudCompositeDef)?.Id;
            var all = HudCompositeStore.All(dataDir);
            var search = (searchBox.Text ?? "").Trim();
            var filter = activeFilter;
            var filtered = all.Where(d =>
                (filter == 0 || (filter == 1 ? d.IsOfficial : !d.IsOfficial)) &&
                (search.Length == 0 || d.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || d.Id.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || d.Description.Contains(search, StringComparison.OrdinalIgnoreCase))).ToList();
            list.Items.Clear();
            foreach (var def in filtered)
            {
                var usage = CountUsage(def.Id);
                var top = new WrapPanel();
                top.Children.Add(new TextBlock
                {
                    Text = def.Name, Foreground = textBrush, FontSize = 13.5, FontWeight = FontWeights.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 1, 0),
                });
                top.Children.Add(Badge(def.IsOfficial ? "官方" : "用户", def.IsOfficial ? accentBrush : successBrush, textInverseBrush));
                if (!string.IsNullOrWhiteSpace(def.Generator)) top.Children.Add(Badge("生成器", warningBrush, textInverseBrush));
                if (usage > 0) top.Children.Add(Badge($"使用 {usage}", raisedBrush, textSecondaryBrush, border: true));
                var stack = new StackPanel();
                stack.Children.Add(top);
                stack.Children.Add(new TextBlock
                {
                    Text = def.Id, Foreground = mutedBrush, FontSize = 11, Margin = new Thickness(0, 3, 0, 0),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                });
                stack.Children.Add(new TextBlock
                {
                    Text = (string.IsNullOrWhiteSpace(def.Generator) ? $"{def.Parts.Count} parts" : $"生成器 {def.Generator}")
                           + (def.Params.Count > 0 ? $" · {def.Params.Count} params" : "") + $" · v{def.Version}",
                    Foreground = mutedBrush, FontSize = 11, Margin = new Thickness(0, 1, 0, 0),
                });
                if (!string.IsNullOrWhiteSpace(def.Description))
                    stack.Children.Add(new TextBlock
                    {
                        Text = def.Description, Foreground = mutedBrush, FontSize = 11.5, Margin = new Thickness(0, 2, 0, 0),
                        TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap, Opacity = 0.85,
                    });
                var listItem = new ListBoxItem { Tag = def, Content = stack };
                System.Windows.Automation.AutomationProperties.SetName(listItem, $"{def.Name}（{def.Id}）");
                list.Items.Add(listItem);
            }
            headerCount.Text = $"官方 {all.Count(d => d.IsOfficial)}  ·  用户 {all.Count(d => !d.IsOfficial)}";
            countText.Text = filtered.Count == all.Count ? $"共 {all.Count} 个组合图元" : $"匹配 {filtered.Count} / {all.Count} 个组合图元";
            if (filtered.Count == 0) { list.SelectedIndex = -1; UpdateDetail(); return; }
            var selIndex = 0;
            if (keep is not null)
                for (var i = 0; i < list.Items.Count; i++)
                    if (list.Items[i] is ListBoxItem it && it.Tag is HudCompositeDef d && string.Equals(d.Id, keep, StringComparison.OrdinalIgnoreCase))
                    { selIndex = i; break; }
            list.SelectedIndex = selIndex;
            if (list.SelectedItem is not null) list.ScrollIntoView(list.SelectedItem);
            UpdateDetail();
        }

        void SelectAllAndReload(string? selectId = null)
        {
            activeFilter = 0;
            for (var k = 0; k < filterBtnList.Count; k++)
                    filterBtnList[k].Style = k == activeFilter ? primaryButtonStyle : secondaryButtonStyle;
            if (!string.IsNullOrEmpty(searchBox.Text)) searchBox.Text = "";
            ReloadList(selectId);
        }

        // ---- event wiring ----
        primaryBtn.Click += (_, _) =>
        {
            if (currentSelected is null) return;
            var target = currentSelected;
            window.Close();
            SaveSelectedAsComposite(owner, tree, details, units, target);
        };
        ungroupBtn.Click += (_, _) =>
        {
            if (currentSelected is null || !HudCompositeStore.IsComposite(currentSelected)) return;
            var cname = currentSelected.Data.TryGetValue(HudCompositeStore.NameKey, out var nv) ? nv.AsText() : "组合";
            var answer = MessageBox.Show(window,
                $"取消组合“{cname}”？\n\n将删除组合元数据（compositeId 等），展开的部件保留为普通 Group；之后不能再从定义更新参数/部件。定义本身不会被删除。",
                "取消组合", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (answer != MessageBoxResult.Yes) return;
            foreach (var key in new[] { HudCompositeStore.IdKey, HudCompositeStore.VersionKey, HudCompositeStore.NameKey, HudCompositeStore.NamespaceKey })
                currentSelected.Data.Remove(key);
            RebuildUnitTree(tree, units);
            SelectUnitNode(tree.Items, currentSelected);
            details.Text = DescribeUnit(currentSelected);
            UpdateSelectedContext();
            UpdateDetail();
        };
        searchBox.TextChanged += (_, _) =>
        {
            searchPlaceholder.Visibility = string.IsNullOrEmpty(searchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
            ReloadList();
        };
        for (var fi = 0; fi < filterBtnList.Count; fi++)
        {
            var idx = fi;
            filterBtnList[fi].Click += (_, _) =>
            {
                activeFilter = idx;
                for (var k = 0; k < filterBtnList.Count; k++)
                    filterBtnList[k].Style = k == activeFilter ? primaryButtonStyle : secondaryButtonStyle;
                ReloadList();
            };
        }
        list.SelectionChanged += (_, _) => UpdateDetail();
        list.MouseDoubleClick += (_, _) => InsertSelected();
        list.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; InsertSelected(); } };
        window.KeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Escape) { window.Close(); return; }
            if (e.Key == System.Windows.Input.Key.F && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control)
            { searchBox.Focus(); searchBox.SelectAll(); e.Handled = true; }
        };

        // ---- footer ----
        var footer = new Grid { Margin = new Thickness(0, 12, 0, 0) };
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var footerLeft = new StackPanel { Orientation = Orientation.Horizontal };
        var migrateBtn = new Button
        {
            Content = "迁移旧自定义模块…", Padding = new Thickness(11, 5, 11, 5),
            ToolTip = "把旧 hud-modules Custom 模块（经 legacy 适配器转换出的单元/子元素）保存为用户组合图元定义",
            Style = secondaryButtonStyle,
        };
        migrateBtn.Click += (_, _) =>
        {
            var catalog = HudCompositeStore.All(dataDir);
            var file = HudCompositeStore.Load(dataDir);
            var targets = new List<HudUnit>();
            WalkUnits(units, u =>
            {
                if (HudCompositeStore.IsComposite(u)) return;
                var kind = u.Data.TryGetValue("kind", out var kv) ? kv.AsText() : "";
                if (!string.Equals(kind, "Custom", StringComparison.OrdinalIgnoreCase)) return;
                targets.Add(u);
            });
            var migrated = 0;
            var failed = new List<string>();
            foreach (var u in targets)
            {
                var moduleId = u.Data.TryGetValue("moduleId", out var mv) && !string.IsNullOrWhiteSpace(mv.AsText()) ? mv.AsText() : u.Id;
                var source = u;
                if (u.Primitive != HudUnitPrimitive.Group && u.Children.Count > 0)
                {
                    source = new HudUnit
                    {
                        Id = u.Id, Source = u.Source, Role = u.Role, Primitive = HudUnitPrimitive.Group,
                        Placement = u.Placement, Data = new Dictionary<string, HudValue>(u.Data, StringComparer.OrdinalIgnoreCase),
                        Children = u.Children,
                    };
                }
                var id = HudCompositeStore.NewUserId("legacy-" + moduleId);
                var def = HudCompositeStore.CaptureDefinition(source, id, "旧自定义 · " + moduleId, "1.0", "",
                    "由旧 hud-modules Custom 模块迁移（经 legacy 适配器；多元素位置/样式为尽力还原，请在树里微调）",
                    HudCompositeStore.NamespaceUser, catalog);
                var errors = HudCompositeStore.Validate(new HudCompositeFile { Composites = { def } }, allowOfficial: false, catalog: catalog);
                if (errors.Count > 0) { failed.Add(moduleId + ": " + errors[0]); continue; }
                file.Composites.Add(def);
                HudCompositeStore.ApplyDefinition(def, u, catalog: catalog);
                migrated++;
            }
            if (migrated == 0)
            {
                MessageBox.Show(window,
                    "没有找到可迁移的旧自定义模块（可能已迁移，或当前布局里没有 Custom 模块）。" +
                    (failed.Count > 0 ? "\n\n失败：" + string.Join("；", failed.Take(3)) : ""),
                    "迁移旧自定义模块", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            HudCompositeStore.Save(dataDir, file);
            RebuildUnitTree(tree, units);
            if (currentSelected is not null) SelectUnitNode(tree.Items, currentSelected);
            details.Text = currentSelected is null ? "" : DescribeUnit(currentSelected);
            SelectAllAndReload();
            UpdateSelectedContext();
            UpdateDetail();
            MessageBox.Show(window,
                $"已迁移 {migrated} 个旧自定义模块为新的用户组合图元（id: user.legacy-*），并转为组合实例。" +
                "\n它们可继续逐 part 编辑；由于旧模块是经 legacy 适配器转换的，多元素位置/样式与旧渲染可能有差异，请在树/预览中检查。" +
                (failed.Count > 0 ? "\n跳过：" + string.Join("；", failed.Take(3)) : ""),
                "迁移旧自定义模块", MessageBoxButton.OK, MessageBoxImage.Information);
        };
        footerLeft.Children.Add(migrateBtn);
        footerLeft.Children.Add(new TextBlock
        {
            Text = "双击或 Enter 插入 · Esc 关闭 · Ctrl+F 搜索", Foreground = mutedBrush, FontSize = 11.5,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0),
        });
        footer.Children.Add(footerLeft);
        var closeBtn = new Button
        {
            Content = "关闭", Padding = new Thickness(15, 6, 15, 6),
            Style = secondaryButtonStyle,
        };
        closeBtn.Click += (_, _) => window.Close();
        Grid.SetColumn(closeBtn, 1);
        footer.Children.Add(closeBtn);
        Grid.SetRow(footer, 3);
        root.Children.Add(footer);

        window.Content = root;
        UpdateSelectedContext();
        ReloadList();
        window.ShowDialog();
    }

    private void SaveSelectedAsComposite(Window owner, TreeView tree, TextBox details, List<HudUnit> units, HudUnit selected)
    {
        var dataDir = WtHud.AppPaths.DataDirectory;
        var existingId = HudCompositeStore.GetCompositeId(selected);
        var existing = existingId is null ? null : HudCompositeStore.Find(dataDir, existingId);
        if (selected.Primitive == HudUnitPrimitive.Group && selected.Children.Count == 0)
        {
            MessageBox.Show(owner, "这个 Group 还没有子单元；先用“添加子单元”拼出组合内容。", "组合图元",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var isOfficialExisting = existing?.IsOfficial == true;
        var window = new Window
        {
            Owner = owner,
            Title = existing is null ? "保存为组合图元" : isOfficialExisting ? "另存官方组合为用户组合" : "更新组合定义",
            Width = 580, SizeToContent = SizeToContent.Height, MaxHeight = 760,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = EditorUi.Background,
        };
        var panel = new StackPanel { Margin = new Thickness(18) };
        panel.Children.Add(new TextBlock
        {
            Text = existing is null
                ? "把选中的单元（或 Group 的子单元）保存为可复用的组合图元定义；当前选中会立即变为该组合图元的一个实例。"
                : isOfficialExisting
                    ? "官方组合不可覆盖。将按当前实例内容另存为一个用户组合，并把当前实例切换到新组合。"
                    : "用当前选中实例的内容更新这个用户组合的定义；所有同 id 实例会按新定义重新展开（实例级改动会被覆盖）。",
            TextWrapping = TextWrapping.Wrap, Foreground = EditorUi.Muted, FontSize = 12, Margin = new Thickness(0, 0, 0, 12),
        });
        var name = MetaField(existing?.Name ?? (selected.Primitive == HudUnitPrimitive.Group ? selected.Id : "新组合图元"));
        var version = MetaField(existing?.Version ?? "1.0");
        var author = MetaField(existing?.Author ?? "");
        var description = MetaField(existing?.Description ?? "");
        var paramsBox = MetaField(FormatParams(existing?.Params));
        paramsBox.AcceptsReturn = true;
        paramsBox.TextWrapping = TextWrapping.Wrap;
        paramsBox.Height = 72;
        paramsBox.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        paramsBox.VerticalAlignment = VerticalAlignment.Top;
        paramsBox.VerticalContentAlignment = VerticalAlignment.Top;
        panel.Children.Add(Label("名称"));
        panel.Children.Add(name);
        panel.Children.Add(Label("版本"));
        panel.Children.Add(version);
        panel.Children.Add(Label("作者（可空）"));
        panel.Children.Add(author);
        panel.Children.Add(Label("说明（可空）"));
        panel.Children.Add(description);
        panel.Children.Add(new TextBlock
        {
            Text = "参数（可空；每行 key=默认值）", Foreground = EditorUi.Muted, Margin = new Thickness(0, 8, 0, 1),
        });
        panel.Children.Add(new TextBlock
        {
            Text = "部件 Data/Text 用 {{key}} 引用；颜色参数用 data 的 color/fillColor 等。",
            Foreground = EditorUi.Muted, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4),
        });
        panel.Children.Add(paramsBox);
        var idInfo = new TextBlock
        {
            Text = existing is null ? "新 id 将自动生成为 user.<名称>.<随机>" : isOfficialExisting ? "将生成新的 user id（不改官方定义）" : "用户组合 id：" + existing.Id,
            Foreground = EditorUi.Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10),
        };
        panel.Children.Add(idInfo);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var save = new Button
        {
            Content = existing is null ? "保存并转换" : isOfficialExisting ? "另存为用户组合" : "更新定义",
            Padding = new Thickness(14, 6, 14, 6), Background = EditorUi.Accent, Foreground = EditorUi.Background,
            BorderBrush = EditorUi.Border, Margin = new Thickness(0, 0, 8, 0),
        };
        save.Click += (_, _) =>
        {
            var displayName = name.Text.Trim();
            if (displayName.Length == 0)
            {
                MessageBox.Show(window, "请填写组合图元名称。", "组合图元", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            try
            {
                var file = HudCompositeStore.Load(dataDir);
                var catalog = HudCompositeStore.All(dataDir);
                var id = existing is not null && !isOfficialExisting ? existing.Id : HudCompositeStore.NewUserId(displayName);
                var def = HudCompositeStore.CaptureDefinition(selected, id, displayName,
                    version.Text.Trim(), author.Text.Trim(), description.Text.Trim(), HudCompositeStore.NamespaceUser, catalog);
                def.Params = ParseParams(paramsBox.Text, existing?.Params);
                var candidate = new HudCompositeFile { Composites = { def } };
                var errors = HudCompositeStore.Validate(candidate, allowOfficial: false, catalog: catalog);
                if (errors.Count > 0)
                {
                    MessageBox.Show(window, string.Join(Environment.NewLine, errors), "组合图元校验失败",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                // Preserve per-instance part edits (overrides) on the OTHER instances before the
                // definition refresh resets their children; the selected instance's edits become
                // the new definition.
                var preservedOverrides = new Dictionary<HudUnit, string?>();
                if (existing is not null && !isOfficialExisting)
                {
                    WalkUnits(units, u =>
                    {
                        if (ReferenceEquals(u, selected)) return;
                        if (string.Equals(HudCompositeStore.GetCompositeId(u), id, StringComparison.OrdinalIgnoreCase))
                            preservedOverrides[u] = HudCompositeStore.CaptureOverrides(existing, u, catalog);
                    });
                }
                file.Composites.RemoveAll(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
                file.Composites.Add(def);
                HudCompositeStore.Save(dataDir, file);
                if (existing is not null && !isOfficialExisting)
                {
                    WalkUnits(units, u =>
                    {
                        if (!string.Equals(HudCompositeStore.GetCompositeId(u), id, StringComparison.OrdinalIgnoreCase)) return;
                        HudCompositeStore.ApplyDefinition(def, u, catalog: catalog);
                        if (!ReferenceEquals(u, selected) && preservedOverrides.TryGetValue(u, out var ov))
                            HudCompositeStore.ApplyOverrides(u, ov, catalog);
                    });
                }
                else
                {
                    HudCompositeStore.ApplyDefinition(def, selected, catalog: catalog);
                }
                RebuildUnitTree(tree, units);
                SelectUnitNode(tree.Items, selected);
                details.Text = DescribeUnit(selected);
                window.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(window, "保存组合图元失败：" + Environment.NewLine + ex.Message, "组合图元",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        };
        var cancel = new Button
        {
            Content = "取消", Padding = new Thickness(14, 6, 14, 6),
            Background = EditorUi.Panel, Foreground = EditorUi.Text, BorderBrush = EditorUi.Border,
        };
        cancel.Click += (_, _) => window.Close();
        buttons.Children.Add(save);
        buttons.Children.Add(cancel);
        panel.Children.Add(buttons);
        window.Content = panel;
        window.ShowDialog();
    }

    private static string FormatParams(IReadOnlyList<HudCompositeParam>? parameters) =>
        parameters is null ? "" : string.Join(Environment.NewLine, parameters.Select(p => p.Key + "=" + p.Default));

    private static HudCompositeDef? EditUserCompositeDialog(Window owner, HudCompositeDef src)
    {
        var window = new Window
        {
            Owner = owner, Title = "编辑用户组合 · " + src.Name, Width = 520, Height = 430,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = EditorUi.Background,
        };
        var panel = new StackPanel { Margin = new Thickness(18) };
        panel.Children.Add(new TextBlock
        {
            Text = "改名称/版本/作者/说明；id 与部件/参数内容不变（改 part 请插入实例后在树里编辑并“更新定义”）。当前打开的实例元数据会同步名称与版本。",
            Foreground = EditorUi.Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12),
        });
        var name = MetaField(src.Name);
        var version = MetaField(src.Version);
        var author = MetaField(src.Author);
        var description = MetaField(src.Description);
        panel.Children.Add(Label("名称"));
        panel.Children.Add(name);
        panel.Children.Add(Label("版本"));
        panel.Children.Add(version);
        panel.Children.Add(Label("作者（可空）"));
        panel.Children.Add(author);
        panel.Children.Add(Label("说明（可空）"));
        panel.Children.Add(description);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        HudCompositeDef? result = null;
        var save = new Button
        {
            Content = "保存", Padding = new Thickness(14, 6, 14, 6), Background = EditorUi.Accent,
            Foreground = EditorUi.Background, BorderBrush = EditorUi.Border, Margin = new Thickness(0, 0, 8, 0),
        };
        save.Click += (_, _) =>
        {
            var newName = name.Text.Trim();
            if (newName.Length == 0)
            {
                MessageBox.Show(window, "请填写组合图元名称。", "组合图元", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var copy = HudCompositeStore.CloneDefinition(src, src.Id, newName, src.Namespace);
            copy.Version = string.IsNullOrWhiteSpace(version.Text) ? src.Version : version.Text.Trim();
            copy.Author = author.Text.Trim();
            copy.Description = description.Text.Trim();
            result = copy;
            window.Close();
        };
        var cancel = new Button { Content = "取消", Padding = new Thickness(14, 6, 14, 6), Background = EditorUi.Panel, Foreground = EditorUi.Text, BorderBrush = EditorUi.Border };
        cancel.Click += (_, _) => window.Close();
        buttons.Children.Add(save);
        buttons.Children.Add(cancel);
        panel.Children.Add(buttons);
        window.Content = panel;
        window.ShowDialog();
        return result;
    }

    private static List<HudCompositeParam> ParseParams(string? text, IReadOnlyList<HudCompositeParam>? existing)
    {
        var result = new List<HudCompositeParam>();
        var old = (existing ?? Array.Empty<HudCompositeParam>())
            .GroupBy(p => p.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in (text ?? "").Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            var eq = line.IndexOf('=');
            var key = (eq >= 0 ? line[..eq] : line).Trim();
            var value = eq >= 0 ? line[(eq + 1)..].Trim() : "";
            if (key.Length == 0 || !seen.Add(key)) continue;
            old.TryGetValue(key, out var prev);
            result.Add(new HudCompositeParam
            {
                Key = key,
                Label = prev?.Label ?? key,
                Type = prev?.Type ?? "text",
                Description = prev?.Description ?? "",
                Default = value,
            });
        }
        return result;
    }

    private static void WalkUnits(IEnumerable<HudUnit> units, Action<HudUnit> visit)
    {
        foreach (var unit in units)
        {
            visit(unit);
            if (unit.Children.Count > 0) WalkUnits(unit.Children, visit);
        }
    }

    private void RebuildUnitTree(TreeView tree, List<HudUnit> units)
    {
        tree.Items.Clear();
        foreach (var unit in units) AddUnitNode(tree.Items, unit);
    }

    private static void SelectUnitNode(ItemCollection items, HudUnit target)
    {
        foreach (var raw in items)
        {
            if (raw is not TreeViewItem node) continue;
            if (ReferenceEquals(node.Tag, target))
            {
                node.IsExpanded = true;
                node.IsSelected = true;
                node.BringIntoView();
                return;
            }
            SelectUnitNode(node.Items, target);
        }
    }
}
