// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WtHud.Customization;
using WtHud.Engine;
using WtHud.Hud;

namespace WtHud.UI.EditorWpf;

public sealed partial class EditorWindow
{
    private void EditSelectedUnit(Window owner, TreeView tree, TextBox details)
    {
        if ((tree.SelectedItem as TreeViewItem)?.Tag is not HudUnit unit)
        {
            MessageBox.Show(owner, "先在左侧选中一个单元。", "编辑 HudUnit",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        // Units adapted from the current layout's modules are the base units. Editing them must
        // write back to _set.Layout.Modules (see ApplyBaseUnitEdits); only newly added units are
        // installed into hud-units.json by "安装为自定义功能".
        if (string.Equals(unit.Source, "legacy.element", StringComparison.Ordinal))
        {
            MessageBox.Show(owner,
                "这是已有布局模块里的子元素（" + unit.Id + "）。\n\n请在左侧结构树选到对应的「模块」并展开到「元素」编辑；"
                + "「HUD 单元 → 编辑选中…」只支持已有模块整体（偏移 / 缩放 / 主色）和新增的自定义单元。",
                "编辑 HudUnit", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var isBaseUnit = _engineUnitsBaseIds.Contains(unit.Id);
        var baseModuleId = unit.Data.TryGetValue("moduleId", out var moduleIdValue)
            ? moduleIdValue.AsText()
            : unit.Id;

        var window = new Window
        {
            Owner = owner,
            Title = "编辑 HudUnit · " + unit.Id,
            Width = 580,
            Height = 800,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = EditorUi.Background,
        };
        var panel = new StackPanel { Margin = new Thickness(18) };
        panel.Children.Add(new TextBlock
        {
            Text = unit.Id,
            Foreground = EditorUi.Accent,
            Margin = new Thickness(0, 0, 0, 10),
        });
        if (isBaseUnit)
        {
            panel.Children.Add(new TextBlock
            {
                Text = "布局内已有单元（" + baseModuleId + "）：这里只写回「偏移 / 缩放 / 主色 / 启用」。应用后会立即标记为已修改并刷新预览，"
                     + "再点「保存至本机设置」生效。\n其它属性（图元、分部件颜色、文字、动画，以及区块/区域）请在左侧结构树选到对应的具体「模块」或「元素」编辑。",
                Foreground = EditorUi.Muted,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10),
            });
        }

        var role = new ComboBox
        {
            ItemsSource = Enum.GetValues<HudUnitRole>(),
            SelectedItem = unit.Role,
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var primitive = new ComboBox
        {
            ItemsSource = Enum.GetValues<HudUnitPrimitive>(),
            SelectedItem = unit.Primitive,
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var anchor = new ComboBox
        {
            ItemsSource = Enum.GetValues<HudAnchor>(),
            SelectedItem = unit.Placement.Anchor,
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var offsetX = Field(unit.Placement.OffsetXDeg);
        var offsetY = Field(unit.Placement.OffsetYDeg);
        var scale = Field(unit.Placement.Scale);
        var styleId = Field(0);
        styleId.Text = unit.StyleId;
        var animationId = Field(0);
        animationId.Text = unit.AnimationId;
        var colorText = Field(0);
        // Adapted base units keep their module main colour in Data["style.color"]; fall back to
        // it so the dialog shows the existing colour instead of an empty box (an untouched save
        // must not clear an existing colour).
        var initialColorText = FormatColor(unit.Color);
        if (string.IsNullOrWhiteSpace(initialColorText)
            && unit.Data.TryGetValue("style.color", out var styleColorValue))
            initialColorText = styleColorValue.AsText();
        colorText.Text = initialColorText;
        var text = new TextBox
        {
            Text = unit.Text,
            Background = EditorUi.Input,
            Foreground = EditorUi.Text,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var visible = new CheckBox
        {
            Content = "显示",
            IsChecked = unit.Visible,
            Foreground = EditorUi.Text,
            Margin = new Thickness(0, 0, 0, 12),
        };

        // Current data as a string map. Part-colour fields and the generic Data grid are two
        // views over this map; switching the primitive moves keys between the two views
        // without losing values.
        var allData = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in unit.Data) allData[pair.Key] = pair.Value.AsText();
        var compId = HudCompositeStore.GetCompositeId(unit);
        var compDef = compId is null ? null : HudCompositeStore.Find(WtHud.AppPaths.DataDirectory, compId);
        var compEffective = compDef is { Params.Count: > 0 } ? HudCompositeStore.ReadEffectiveParams(unit) : null;
        var compParamFields = new List<(HudCompositeParam Param, TextBox Box)>();

        var partFields = new List<(string Key, string Label, TextBox Box)>();
        var dataRows = new ObservableCollection<UnitDataRow>();
        var partHeading = Label("分部件颜色（留空 = 继承主色；点 × 清空）");
        var partHost = new StackPanel();

        Border SwatchFor(string text)
        {
            var swatch = new Border
            {
                Width = 24,
                Height = 24,
                Margin = new Thickness(6, 0, 6, 0),
                BorderBrush = EditorUi.Border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                VerticalAlignment = VerticalAlignment.Center,
            };
            UpdateSwatch(swatch, text);
            return swatch;
        }

        void AttachSwatch(TextBox box, Border swatch)
        {
            box.TextChanged += (_, _) => UpdateSwatch(swatch, box.Text);
        }

        var mainSwatch = SwatchFor(colorText.Text);
        AttachSwatch(colorText, mainSwatch);
        var mainColorRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        colorText.Width = 170;
        colorText.Margin = new Thickness(0);
        mainColorRow.Children.Add(colorText);
        mainColorRow.Children.Add(mainSwatch);
        var clearMain = MakeClearColorButton("清空（用主题色）");
        clearMain.Click += (_, _) => colorText.Text = "";
        mainColorRow.Children.Add(clearMain);

        void CaptureFromUi()
        {
            var next = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in dataRows)
            {
                var k = (row.Key ?? "").Trim();
                if (k.Length > 0) next[k] = row.Value ?? "";
            }
            foreach (var f in partFields)
            {
                var v = (f.Box.Text ?? "").Trim();
                if (v.Length > 0) next[f.Key] = v;
                else next.Remove(f.Key);
            }
            allData = next;
        }

        void SyncDataRows(HudUnitPrimitive selected)
        {
            var partKeys = new HashSet<string>(HudColorParts.For(selected).Select(p => p.Key), StringComparer.OrdinalIgnoreCase);
            if (compDef is { Params.Count: > 0 })
            {
                partKeys.Add(HudCompositeStore.ParamsKey);
                partKeys.Add(HudCompositeStore.ParamOverridesKey);
            }
            dataRows.Clear();
            foreach (var pair in allData)
                if (!partKeys.Contains(pair.Key))
                    dataRows.Add(new UnitDataRow { Key = pair.Key, Value = pair.Value });
        }

        void RebuildColorFields(HudUnitPrimitive selected)
        {
            partFields.Clear();
            partHost.Children.Clear();
            var parts = HudColorParts.For(selected);
            partHeading.Visibility = parts.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            foreach (var part in parts)
            {
                var box = Field(0);
                box.Text = allData.TryGetValue(part.Key, out var initial) ? initial : "";
                box.Width = 150;
                box.Margin = new Thickness(0);
                var swatch = SwatchFor(box.Text);
                AttachSwatch(box, swatch);
                var clear = MakeClearColorButton("×");
                clear.ToolTip = "清空（继承主色）";
                var label = new TextBlock
                {
                    Text = part.Label + "  " + part.Key,
                    Width = 220,
                    Foreground = EditorUi.Text,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    ToolTip = "data 键：" + part.Key,
                };
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 5) };
                row.Children.Add(label);
                row.Children.Add(box);
                row.Children.Add(swatch);
                row.Children.Add(clear);
                partHost.Children.Add(row);
                partFields.Add((part.Key, part.Label, box));
            }
        }

        var firstPrimitive = unit.Primitive;
        RebuildColorFields(firstPrimitive);
        SyncDataRows(firstPrimitive);
        primitive.SelectionChanged += (_, _) =>
        {
            var selected = primitive.SelectedItem is HudUnitPrimitive p ? p : HudUnitPrimitive.Text;
            if (selected == firstPrimitive) return;
            CaptureFromUi();
            firstPrimitive = selected;
            RebuildColorFields(selected);
            SyncDataRows(selected);
        };

        if (!isBaseUnit)
        {
            panel.Children.Add(Label("角色"));
            panel.Children.Add(role);
            panel.Children.Add(Label("图元"));
            panel.Children.Add(primitive);
            panel.Children.Add(Label("锚点"));
            panel.Children.Add(anchor);
        }
        panel.Children.Add(Label("水平偏移（度）"));
        panel.Children.Add(offsetX);
        panel.Children.Add(Label("垂直偏移（度）"));
        panel.Children.Add(offsetY);
        panel.Children.Add(Label("缩放"));
        panel.Children.Add(scale);
        if (!isBaseUnit)
        {
            panel.Children.Add(Label("文字"));
            panel.Children.Add(text);
            panel.Children.Add(Label("StyleId（可空）"));
            panel.Children.Add(styleId);
            panel.Children.Add(Label("AnimationId（可空）"));
            panel.Children.Add(animationId);
        }
        panel.Children.Add(Label("主色 / 整体颜色（#RRGGBB 或 #AARRGGBB；留空 = 主题色）"));
        panel.Children.Add(mainColorRow);
        if (!isBaseUnit)
        {
            panel.Children.Add(partHeading);
            panel.Children.Add(partHost);
            if (compDef is { Params.Count: > 0 })
            {
                panel.Children.Add(Label("组合参数（实例覆盖；留空 = 定义默认值；只在当前实例生效）"));
                var defaults = HudCompositeStore.DefaultParams(compDef);
                foreach (var param in compDef.Params)
                {
                    var pLabel = new TextBlock
                    {
                        Text = $"{param.Label} ({param.Key})  默认：{param.Default}",
                        Foreground = EditorUi.Muted, FontSize = 12, Margin = new Thickness(0, 0, 0, 2),
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        ToolTip = string.IsNullOrWhiteSpace(param.Description) ? "data 引用：{{" + param.Key + "}}" : param.Description,
                    };
                    var box = Field(0);
                    box.Text = compEffective is not null && compEffective.TryGetValue(param.Key, out var cur)
                        ? cur : (defaults.TryGetValue(param.Key, out var dflt) ? dflt : param.Default);
                    box.ToolTip = "留空或等于默认值 = 不覆盖；修改后只作用于当前实例。";
                    panel.Children.Add(pLabel);
                    panel.Children.Add(box);
                    compParamFields.Add((param, box));
                }
            }
        }
        panel.Children.Add(visible);

        if (!isBaseUnit)
        {
            panel.Children.Add(Label("其它 Data（分部件颜色自动从上面字段写入）"));
            var dataGrid = new DataGrid
            {
                ItemsSource = dataRows,
                AutoGenerateColumns = false,
                CanUserAddRows = false,
                Height = 120,
                Background = EditorUi.Input,
                Foreground = EditorUi.Text,
                RowBackground = EditorUi.Input,
                AlternatingRowBackground = EditorUi.Panel,
                BorderBrush = EditorUi.Border,
                GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                Margin = new Thickness(0, 0, 0, 6),
            };
            dataGrid.Columns.Add(new DataGridTextColumn
            {
                Header = "Key",
                Binding = new System.Windows.Data.Binding(nameof(UnitDataRow.Key)) { UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged },
                Width = new DataGridLength(1, DataGridLengthUnitType.Star),
            });
            dataGrid.Columns.Add(new DataGridTextColumn
            {
                Header = "Value",
                Binding = new System.Windows.Data.Binding(nameof(UnitDataRow.Value)) { UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged },
                Width = new DataGridLength(1, DataGridLengthUnitType.Star),
            });
            panel.Children.Add(dataGrid);
            var dataButtons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            var addData = new Button { Content = "添加字段", Padding = new Thickness(8, 3, 8, 3), Background = EditorUi.Panel, Foreground = EditorUi.Text, BorderBrush = EditorUi.Border };
            addData.Click += (_, _) => dataRows.Add(new UnitDataRow());
            var removeData = new Button { Content = "删除字段", Padding = new Thickness(8, 3, 8, 3), Background = EditorUi.Panel, Foreground = EditorUi.Text, BorderBrush = EditorUi.Border, Margin = new Thickness(6, 0, 0, 0) };
            removeData.Click += (_, _) => { if (dataGrid.SelectedItem is UnitDataRow row) dataRows.Remove(row); };
            var editDataExpr = new Button { Content = "ƒx 编辑表达式…", Padding = new Thickness(8, 3, 8, 3), Background = EditorUi.Panel, Foreground = EditorUi.Text, BorderBrush = EditorUi.Border, Margin = new Thickness(6, 0, 0, 0), ToolTip = "对选中的 Data 行（如 visibleExpression / colorExpression / animationGate / textExpression）打开表达式二级编辑页" };
            editDataExpr.Click += (_, _) =>
            {
                if (dataGrid.SelectedItem is not UnitDataRow row || string.IsNullOrWhiteSpace(row.Key))
                {
                    MessageBox.Show(this, "先在 Data 表格里选中一行（Key 非空），再点「ƒx 编辑表达式…」。", "HUD 单元 Data", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                var key = row.Key.Trim();
                var context = key.Contains("visible", StringComparison.OrdinalIgnoreCase)
                    ? ExpressionContext.Visibility
                    : (key.Contains("animation", StringComparison.OrdinalIgnoreCase) || key.Contains("trigger", StringComparison.OrdinalIgnoreCase) || key.Contains("condition", StringComparison.OrdinalIgnoreCase))
                        ? ExpressionContext.Animation : ExpressionContext.General;
                var dialog = new ExpressionEditorWindow("HUD 单元 Data · " + key, row.Value ?? "", _set.BaseDirectory, context)
                { Owner = Window.GetWindow(this) ?? this };
                if (dialog.ShowDialog() == true)
                {
                    row.Value = dialog.Expression;
                    dataGrid.Items.Refresh();
                }
            };
            dataButtons.Children.Add(addData);
            dataButtons.Children.Add(removeData);
            dataButtons.Children.Add(editDataExpr);
            panel.Children.Add(dataButtons);
        }

        var save = new Button
        {
            Content = "应用",
            Padding = new Thickness(14, 6, 14, 6),
            HorizontalAlignment = HorizontalAlignment.Right,
            Background = EditorUi.Accent,
            Foreground = EditorUi.Background,
            BorderBrush = EditorUi.Border,
        };
        save.Click += (_, _) =>
        {
            if (!TryParse(offsetX.Text, out var ox) || !TryParse(offsetY.Text, out var oy)
                || !TryParse(scale.Text, out var sc) || sc <= 0)
            {
                MessageBox.Show(window, "偏移或缩放不是有效数字。", "编辑 HudUnit",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            foreach (var (param, box) in compParamFields)
            {
                var paramError = HudCompositeStore.ValidateParamValue(param, box.Text);
                if (paramError is not null)
                {
                    MessageBox.Show(window, $"组合参数 {param.Key} 的值无效：{paramError}。", "编辑 HudUnit",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }
            var colorValue = colorText.Text.Trim();
            if (colorValue.Length > 0 && !HudUnitRecord.TryParseColor(colorValue, out _))
            {
                MessageBox.Show(window, "主色格式应为 #RRGGBB 或 #AARRGGBB。", "编辑 HudUnit",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            foreach (var field in partFields)
            {
                var value = field.Box.Text.Trim();
                if (value.Length > 0 && !HudUnitRecord.TryParseColor(value, out _))
                {
                    MessageBox.Show(window, $"分部件颜色「{field.Label}」格式应为 #RRGGBB 或 #AARRGGBB。", "编辑 HudUnit",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }
            CaptureFromUi();
            unit.Role = role.SelectedItem is HudUnitRole r ? r : HudUnitRole.Decoration;
            unit.Primitive = primitive.SelectedItem is HudUnitPrimitive p ? p : HudUnitPrimitive.Text;
            unit.StyleId = styleId.Text.Trim();
            unit.AnimationId = animationId.Text.Trim();
            unit.Color = colorValue.Length > 0 && HudUnitRecord.TryParseColor(colorValue, out var parsedColor)
                ? parsedColor : null;
            unit.Placement = new HudUnitPlacement
            {
                Anchor = anchor.SelectedItem is HudAnchor a ? a : HudAnchor.Center,
                OffsetXDeg = ox,
                OffsetYDeg = oy,
                Scale = sc,
                WidthDeg = unit.Placement.WidthDeg,
                HeightDeg = unit.Placement.HeightDeg,
                VisibleInAim = unit.Placement.VisibleInAim,
                AimOffsetXDeg = unit.Placement.AimOffsetXDeg,
                AimOffsetYDeg = unit.Placement.AimOffsetYDeg,
                AimScale = unit.Placement.AimScale,
            };
            unit.Text = text.Text;
            unit.Visible = visible.IsChecked == true;
            unit.Data.Clear();
            foreach (var pair in allData)
            {
                if (pair.Key.Length > 0) unit.Data[pair.Key] = HudValue.FromText(pair.Value);
            }
            if (compDef is { Params.Count: > 0 })
            {
                var defaults = HudCompositeStore.DefaultParams(compDef);
                var effective = new Dictionary<string, string>(defaults, StringComparer.OrdinalIgnoreCase);
                var overrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var (param, box) in compParamFields)
                {
                    var value = box.Text ?? "";
                    effective[param.Key] = value;
                    if (!string.Equals(value, param.Default, StringComparison.Ordinal))
                        overrides[param.Key] = value;
                }
                unit.Data[HudCompositeStore.ParamsKey] = HudValue.FromText(JsonSerializer.Serialize(effective));
                unit.Data[HudCompositeStore.ParamOverridesKey] = HudValue.FromText(JsonSerializer.Serialize(overrides));
            }
            if (compDef is { Generator.Length: > 0 })
            {
                // Generated composites rebuild their children from the new effective params.
                HudCompositeStore.ApplyDefinition(compDef, unit, catalog: HudCompositeStore.All(WtHud.AppPaths.DataDirectory));
            }
            if (isBaseUnit)
            {
                // Base units are adapted from the current layout modules: write the edit back to
                // the layout module so preview and save actually see it (and the project can be
                // reloaded/exported with the new values). MarkDirty records undo, marks the
                // project dirty and schedules an unsaved preview refresh.
                if (_set.Layout.Modules.TryGetValue(baseModuleId, out var baseModule))
                {
                    HudLegacyModuleAdapter.ApplyBaseUnitEdits(baseModule,
                        unit.Placement.OffsetXDeg, unit.Placement.OffsetYDeg, unit.Placement.Scale,
                        unit.Visible, colorValue);
                    _set.EffectiveLayout = _set.BuildEffectiveLayout(null);
                    MarkDirty();
                    StatusText.Text = "已写回布局/模块：" + baseModuleId + "（偏移 / 缩放 / 主色 / 启用）";
                }
            }
            if (tree.SelectedItem is TreeViewItem node)
            {
                node.Header = HudCompositeStore.IsComposite(unit)
                    ? $"{unit.Id}   [组合 · {unit.Data.GetValueOrDefault("compositeName")} / {unit.Role}]"
                    : $"{unit.Id}   [{unit.Role} / {unit.Primitive}]";
                node.Items.Clear();
                foreach (var child in unit.Children) AddUnitNode(node.Items, child);
                node.IsExpanded = true;
            }
            details.Text = DescribeUnit(unit);
            window.Close();
        };
        panel.Children.Add(save);
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = panel,
        };
        window.Content = scroll;
        window.ShowDialog();
    }

    private static string FormatColor(HudColor? color) => color is { } c
        ? c.A == 255 ? $"#{c.R:X2}{c.G:X2}{c.B:X2}" : $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}"
        : "";

    private static void UpdateSwatch(Border swatch, string? text)
    {
        if (!string.IsNullOrWhiteSpace(text) && HudUnitRecord.TryParseColor(text, out var c))
        {
            swatch.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(c.A, c.R, c.G, c.B));
            swatch.ToolTip = $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";
        }
        else
        {
            swatch.Background = Brushes.Transparent;
            swatch.ToolTip = "留空 = 继承主色 / 主题色";
        }
    }

    private static Button MakeClearColorButton(string content) => new()
    {
        Content = content,
        Padding = new Thickness(6, 2, 6, 2),
        Background = EditorUi.Panel,
        Foreground = EditorUi.Text,
        BorderBrush = EditorUi.Border,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private sealed class UnitDataRow
    {
        public string Key { get; set; } = "";
        public string Value { get; set; } = "";
    }

    private static TextBlock Label(string text) => new()
    {
        Text = text,
        Foreground = EditorUi.Muted,
        FontSize = 12,
        Margin = new Thickness(0, 0, 0, 2),
    };

    private static TextBox Field(double value) => new()
    {
        Text = value.ToString("0.###", CultureInfo.InvariantCulture),
        Background = EditorUi.Input,
        Foreground = EditorUi.Text,
        Margin = new Thickness(0, 0, 0, 8),
    };

    private static bool TryParse(string text, out double value) =>
        double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out value);

    private static string DescribeUnit(HudUnit unit)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Id: " + unit.Id);
        sb.AppendLine("Source: " + unit.Source);
        sb.AppendLine("Role: " + unit.Role);
        sb.AppendLine("Primitive: " + unit.Primitive);
        if (HudCompositeStore.IsComposite(unit))
        {
            var cid = HudCompositeStore.GetCompositeId(unit);
            var cname = unit.Data.TryGetValue(HudCompositeStore.NameKey, out var nameValue) ? nameValue.AsText() : "";
            var cver = unit.Data.TryGetValue(HudCompositeStore.VersionKey, out var verValue) ? verValue.AsText() : "?";
            var cns = unit.Data.TryGetValue(HudCompositeStore.NamespaceKey, out var nsValue) ? nsValue.AsText() : "";
            sb.AppendLine("Composite: " + cid + " · " + cname + " · v" + cver + " [" + cns + "] · " + unit.Children.Count + " parts");
        }
        sb.AppendLine("Anchor: " + unit.Placement.Anchor);
        sb.AppendLine("Offset: " + unit.Placement.OffsetXDeg + ", " + unit.Placement.OffsetYDeg);
        sb.AppendLine("Scale: " + unit.Placement.Scale);
        sb.AppendLine("Visible: " + unit.Visible);
        sb.AppendLine("Style: " + unit.StyleId);
        sb.AppendLine("Animation: " + unit.AnimationId);
        if (unit.Data.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Data:");
            foreach (var pair in unit.Data)
                sb.AppendLine("  " + pair.Key + " = " + pair.Value.AsText());
        }
        return sb.ToString();
    }
}
