// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WtHud.Customization;
using WtHud.Hud;

namespace WtHud.UI.EditorWpf;

public sealed partial class EditorWindow : System.Windows.Window
{
    private readonly HudCustomizationSet _set;
    private bool _dirty;

    public EditorWindow(HudCustomizationSet set)
    {
        _set = set;
        InitializeComponent();
        BuildTree();
        RefreshPresets();
        InitInlineTabs();
        ProfileText.Text = "当前配置档 " + (_set.ActiveProfileId ?? "default");
    }

    private void BuildTree()
    {
        Tree.Items.Clear();
        foreach (var (groupId, group) in _set.Layout.Groups.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            var groupItem = new TreeViewItem { Header = "区块 · " + GroupName(groupId), Tag = group, IsExpanded = true };
            foreach (var (regionId, region) in group.Regions.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                var regionItem = new TreeViewItem { Header = "区域 · " + RegionName(regionId), Tag = region, IsExpanded = true };
                foreach (var (moduleId, module) in _set.Layout.Modules
                             .Where(p => p.Value.Group == groupId + "." + regionId)
                             .OrderBy(p => p.Key, StringComparer.Ordinal))
                {
                    var moduleItem = new TreeViewItem { Header = "模块 · " + ModuleName(moduleId), Tag = module };
                    foreach (var (elementId, element) in module.Elements.OrderBy(p => p.Key, StringComparer.Ordinal))
                    {
                        var elementItem = new TreeViewItem { Header = "元素 · " + ElementName(elementId), Tag = element };
                        foreach (var (slotId, slot) in element.Slots.OrderBy(p => p.Key, StringComparer.Ordinal))
                            elementItem.Items.Add(new TreeViewItem { Header = "槽位 · " + SlotName(slotId), Tag = slot });
                        moduleItem.Items.Add(elementItem);
                    }
                    foreach (var (slotId, slot) in module.Slots.OrderBy(p => p.Key, StringComparer.Ordinal))
                        moduleItem.Items.Add(new TreeViewItem { Header = "槽位 · " + SlotName(slotId), Tag = slot });
                    regionItem.Items.Add(moduleItem);
                }
                groupItem.Items.Add(regionItem);
            }
            Tree.Items.Add(groupItem);
        }
    }

    private void OnTreeSelected(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        InspectorBody.Children.Clear();
        if (e.NewValue is not TreeViewItem item || item.Tag is not object model)
        {
            InspectorTitle.Text = "选择一个节点";
            return;
        }

        switch (model)
        {
            case HudGroupDef group:
                InspectorTitle.Text = "区块 · " + GroupName(FindGroupId(group));
                AnchorField(group.Anchor, v => { group.Anchor = v; MarkDirty(); });
                NumberField("缩放", group.Scale, v => { group.Scale = v; MarkDirty(); });
                OffsetFields(group.Offset, v => { group.Offset = v; MarkDirty(); });
                AimFields(group.Aim, v => { group.Aim = v; MarkDirty(); });
                break;
            case HudRegionDef region:
                InspectorTitle.Text = "区域";
                AnchorField(region.Anchor, v => { region.Anchor = v; MarkDirty(); });
                NumberField("缩放", region.Scale, v => { region.Scale = v; MarkDirty(); });
                OffsetFields(region.Offset, v => { region.Offset = v; MarkDirty(); });
                VisibilityField(region.Visibility, v => { region.Visibility = v; MarkDirty(); });
                AimFields(region.Aim, v => { region.Aim = v; MarkDirty(); });
                break;
            case HudModuleDef module:
                InspectorTitle.Text = "模块 · " + ModuleName(module.Id);
                ReadOnlyLine("类型", module.Kind.ToString());
                BoolField("启用模块", module.Enabled, v => { module.Enabled = v; MarkDirty(); });
                ReadOnlyLine("归属", module.Group);
                NumberField("缩放", module.Scale, v => { module.Scale = v; MarkDirty(); });
                OffsetFields(module.Offset, v => { module.Offset = v; MarkDirty(); });
                VisibilityField(module.Visibility, v => { module.Visibility = v; MarkDirty(); });
                AddModuleParams(module);
                AimFields(module.Aim, v => { module.Aim = v; MarkDirty(); });
                break;
            case HudElementDef element:
                InspectorTitle.Text = "元素 · " + ElementName(element.Id);
                TextField("行标签", element.Text?.Literal ?? "", v =>
                {
                    element.Text ??= new HudTextSpec();
                    element.Text.Literal = string.IsNullOrWhiteSpace(v) ? null : v;
                    MarkDirty();
                });
                VisibilityField(element.Visibility, v => { element.Visibility = v; MarkDirty(); });
                AimFields(element.Aim, v => { element.Aim = v; MarkDirty(); });
                break;
            case HudSlotDef slot:
                InspectorTitle.Text = "槽位";
                ReadOnlyLine("类型", slot.Type.ToString());
                OffsetFields(slot.Offset, v => { slot.Offset = v; MarkDirty(); });
                NumberField("缩放微调", slot.Scale, v => { slot.Scale = v; MarkDirty(); });
                AimFields(slot.Aim, v => { slot.Aim = v; MarkDirty(); });
                TextField("显示公式", slot.Expression ?? "", v =>
                {
                    slot.Expression = string.IsNullOrWhiteSpace(v) ? null : v;
                    MarkDirty();
                }, mono: true);
                TextField("固定文字", slot.Text?.Literal ?? "", v =>
                {
                    slot.Text ??= new HudTextSpec();
                    slot.Text.Literal = string.IsNullOrWhiteSpace(v) ? null : v;
                    MarkDirty();
                });
                break;
        }
        StatusText.Text = _dirty ? "有未保存修改" : "已加载";
    }

    private void OnSaveLocal(object sender, RoutedEventArgs e)
    {
        var error = _set.SaveAll();
        if (error is not null)
        {
            System.Windows.MessageBox.Show(error, "保存失败", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        _dirty = false;
        DirtyText.Text = "● 已保存";
        DirtyText.Foreground = (Brush)FindResource("SuccessBrush");
        StatusText.Text = "已保存至 " + _set.BaseDirectory;
        WtHud.Customization.HudReloadSignal.Notify();
    }

    private void MarkDirty()
    {
        _dirty = true;
        DirtyText.Text = "● 已修改";
        DirtyText.Foreground = (Brush)FindResource("WarningBrush");
    }

    private void OffsetFields(HudOffset offset, Action<HudOffset> apply)
    {
        double x = offset.X, y = offset.Y;
        NumberField("偏移 X", x, v => { x = v; apply(new HudOffset(x, y)); });
        NumberField("偏移 Y", y, v => { y = v; apply(new HudOffset(x, y)); });
    }

    private void AnchorField(HudAnchor value, Action<HudAnchor> apply)
    {
        var combo = new ComboBox { ItemsSource = Enum.GetValues<HudAnchor>(), SelectedItem = value, Margin = new Thickness(0, 0, 0, 10) };
        combo.SelectionChanged += (_, _) => { if (combo.SelectedItem is HudAnchor v) apply(v); };
        AddRow("锚点", combo);
    }

    private void NumberField(string label, double value, Action<double> apply)
    {
        var box = new TextBox { Text = value.ToString("0.##"), Width = 180, HorizontalAlignment = HorizontalAlignment.Left };
        box.LostFocus += (_, _) =>
        {
            if (double.TryParse(box.Text, out var v)) apply(v);
            else box.Text = value.ToString("0.##");
        };
        box.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) box.RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent)); };
        AddRow(label, box);
    }

    private void AddModuleParams(HudModuleDef module)
    {
        switch (module.Id)
        {
            case "speedTape":
            case "altTape":
                ParamField(module, "offsetDeg", "普通水平距离", 12.0);
                ParamField(module, "aimOffsetDeg", "瞄准水平距离", 19.0);
                ParamField(module, "spanDeg", "半长", 6.2);
                break;
            case "heading":
                ParamField(module, "offsetDeg", "普通高度", 12.5);
                ParamField(module, "aimOffsetDeg", "瞄准高度", 19.5);
                ParamField(module, "spanDeg", "半宽", 6.0);
                ParamField(module, "pixelsPer10Deg", "每 10° 像素", 2.4);
                break;
            case "pitchLadder":
                ParamField(module, "rungStepDeg", "梯级间隔", 5.0);
                ParamField(module, "aimDropDeg", "瞄准下压", 5.0);
                break;
            case "bankScale":
                ParamField(module, "radiusDeg", "普通半径", 8.6);
                ParamField(module, "aimRadiusDeg", "瞄准半径", 17.2);
                ParamField(module, "tickSpanDeg", "刻度范围", 60.0);
                ParamField(module, "aimCenterUpDeg", "瞄准上移", 0.5);
                break;
        }
    }

    private void ParamField(HudModuleDef module, string key, string label, double fallback)
    {
        module.Parameters.TryGetValue(key, out var value);
        if (value == 0 && !module.Parameters.ContainsKey(key)) value = fallback;
        NumberField(label, value, v => { module.Parameters[key] = v; MarkDirty(); });
    }

    private void AimFields(HudAimOverride? aim, Action<HudAimOverride?> set)
    {
        var current = aim ?? new HudAimOverride
        {
            Offset = new HudOffset(0, 0),
            Scale = 1.0,
            Visible = true,
        };
        NumberField("瞄准偏移 X", current.Offset?.X ?? 0, v =>
        {
            current.Offset ??= new HudOffset(0, 0);
            current.Offset.X = v;
            set(current);
        });
        NumberField("瞄准偏移 Y", current.Offset?.Y ?? 0, v =>
        {
            current.Offset ??= new HudOffset(0, 0);
            current.Offset.Y = v;
            set(current);
        });
        NumberField("瞄准缩放", current.Scale ?? 1.0, v =>
        {
            current.Scale = v;
            set(current);
        });
        BoolField("瞄准时隐藏", current.Visible == false, v =>
        {
            current.Visible = v ? false : true;
            set(current);
        });
        var clear = new Button { Content = "清除瞄准覆盖", HorizontalAlignment = HorizontalAlignment.Left };
        clear.Click += (_, _) => set(null);
        AddRow("瞄准覆盖", clear);
    }

    private void BoolField(string label, bool value, Action<bool> apply)
    {
        var box = new CheckBox { IsChecked = value, VerticalAlignment = VerticalAlignment.Center };
        box.Checked += (_, _) => apply(true);
        box.Unchecked += (_, _) => apply(false);
        AddRow(label, box);
    }

    private void TextField(string label, string value, Action<string> apply, bool mono = false)
    {
        var box = new TextBox
        {
            Text = value,
            Width = 360,
            HorizontalAlignment = HorizontalAlignment.Left,
            FontFamily = mono ? (FontFamily)FindResource("MonoFontFamily") : (FontFamily)FindResource("UiFontFamily"),
        };
        box.LostFocus += (_, _) => apply(box.Text);
        AddRow(label, box);
    }

    private void VisibilityField(HudVisibilitySpec? value, Action<HudVisibilitySpec?> apply)
    {
        var box = new TextBox { Text = value?.Expression ?? "", Width = 360, HorizontalAlignment = HorizontalAlignment.Left };
        box.LostFocus += (_, _) => apply(string.IsNullOrWhiteSpace(box.Text)
            ? null
            : new HudVisibilitySpec { Expression = box.Text, Default = value?.Default ?? true });
        AddRow("显示条件", box);
    }

    private void ReadOnlyLine(string label, string value) => AddRow(label, new TextBlock { Text = value, VerticalAlignment = VerticalAlignment.Center });
    private void Line(string label, string value) => ReadOnlyLine(label, value);

    private void AddRow(string label, FrameworkElement control)
    {
        var row = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var l = new TextBlock { Text = label, Foreground = (Brush)FindResource("TextSecondaryBrush"), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(control, 1);
        row.Children.Add(l);
        row.Children.Add(control);
        InspectorBody.Children.Add(row);
    }

    private string FindGroupId(HudGroupDef group)
    {
        foreach (var (id, value) in _set.Layout.Groups) if (ReferenceEquals(value, group)) return id;
        return "";
    }

    private static string GroupName(string id) => id switch { "top" => "上方", "middle" => "中央", "bottom" => "下方", _ => id };
    private static string RegionName(string id) => id switch { "left" => "左", "center" => "中", "right" => "右", _ => id };

    private static string ModuleName(string id) => id switch
    {
        "bankScale" => "滚转梯", "heading" => "航向带", "speedTape" => "速度带",
        "pitchLadder" => "俯仰梯", "horizon" => "地平线", "fpm" => "飞行矢量",
        "noseRef" => "机头基准", "speedAlerts" => "速度告警", "altTape" => "高度带",
        "dataBlock" => "核心数据块", "bottomAlerts" => "下方告警", "edgeReturn" => "返回战区",
        "navFriendly" => "友方机场", "navEnemy" => "敌方机场", "navUnits" => "地面单位",
        _ => id,
    };

    private static string ElementName(string id) => id switch
    {
        "g" => "G 值", "aoa" => "AOA", "fuel" => "燃油", "alt" => "高度",
        "accel" => "加速度", "climbRate" => "升降速度", _ => id,
    };

    private static string SlotName(string id) => id switch
    {
        "value" => "显示值", "min" => "最小值", "max" => "最大值", "tick" => "刻度",
        "currentMark" => "当前标记", "targetMark" => "目标标记", "overspeed" => "超速",
        "radarAlt" => "雷达高度", "gWarn" => "G 警告", "gDanger" => "G 危险",
        "fuelWarn" => "燃油警告", "fuelDanger" => "燃油危险", "terrain" => "地形告警", "text" => "文字",
        _ => id,
    };
}
