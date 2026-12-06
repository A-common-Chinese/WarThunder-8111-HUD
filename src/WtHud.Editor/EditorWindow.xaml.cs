// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Windows;
using System.Windows.Controls;
using WtHud.Customization;
using WtHud.Hud;

namespace WtHud.UI.EditorWpf;

public sealed partial class EditorWindow : System.Windows.Window
{
    private readonly HudCustomizationSet _set;

    public EditorWindow(HudCustomizationSet set)
    {
        _set = set;
        InitializeComponent();
        BuildTree();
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
                InspectorTitle.Text = "区块";
                Line("锚点", group.Anchor.ToString());
                Line("缩放", group.Scale.ToString("0.##"));
                Line("区域", string.Join(", ", group.Regions.Keys));
                break;
            case HudRegionDef region:
                InspectorTitle.Text = "区域";
                Line("锚点", region.Anchor.ToString());
                Line("偏移", region.Offset.ToString());
                Line("缩放", region.Scale.ToString("0.##"));
                break;
            case HudModuleDef module:
                InspectorTitle.Text = "模块 · " + module.Id;
                Line("类型", module.Kind.ToString());
                Line("归属", module.Group);
                Line("偏移", module.Offset.ToString());
                Line("缩放", module.Scale.ToString("0.##"));
                Line("槽位", string.Join(", ", module.Slots.Keys));
                Line("元素", string.Join(", ", module.Elements.Keys));
                break;
            case HudElementDef element:
                InspectorTitle.Text = "元素 · " + element.Id;
                Line("标签", element.Text?.Literal ?? "(默认)");
                Line("槽位", string.Join(", ", element.Slots.Keys));
                break;
            case HudSlotDef slot:
                InspectorTitle.Text = "槽位";
                Line("类型", slot.Type.ToString());
                Line("表达式", string.IsNullOrWhiteSpace(slot.Expression) ? "(默认)" : slot.Expression);
                break;
        }
    }

    private void Line(string label, string value)
    {
        var row = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var l = new TextBlock { Text = label, Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush") };
        var v = new TextBlock { Text = string.IsNullOrWhiteSpace(value) ? "(空)" : value, TextWrapping = TextWrapping.Wrap };
        Grid.SetColumn(v, 1);
        row.Children.Add(l);
        row.Children.Add(v);
        InspectorBody.Children.Add(row);
    }

    private static string GroupName(string id) => id switch
    {
        "top" => "上方",
        "middle" => "中央",
        "bottom" => "下方",
        _ => id,
    };

    private static string RegionName(string id) => id switch
    {
        "left" => "左",
        "center" => "中",
        "right" => "右",
        _ => id,
    };

    private static string ModuleName(string id) => id switch
    {
        "bankScale" => "滚转梯",
        "heading" => "航向带",
        "speedTape" => "速度带",
        "pitchLadder" => "俯仰梯",
        "horizon" => "地平线",
        "fpm" => "飞行矢量",
        "noseRef" => "机头基准",
        "speedAlerts" => "速度告警",
        "altTape" => "高度带",
        "dataBlock" => "核心数据块",
        "bottomAlerts" => "下方告警",
        "edgeReturn" => "返回战区",
        "navFriendly" => "友方机场",
        "navEnemy" => "敌方机场",
        "navUnits" => "地面单位",
        _ => id,
    };

    private static string ElementName(string id) => id switch
    {
        "g" => "G 值",
        "aoa" => "AOA",
        "fuel" => "燃油",
        "alt" => "高度",
        "accel" => "加速度",
        "climbRate" => "升降速度",
        _ => id,
    };

    private static string SlotName(string id) => id switch
    {
        "value" => "显示值",
        "min" => "最小值",
        "max" => "最大值",
        "tick" => "刻度",
        "currentMark" => "当前标记",
        "targetMark" => "目标标记",
        "overspeed" => "超速",
        "radarAlt" => "雷达高度",
        "gWarn" => "G 警告",
        "gDanger" => "G 危险",
        "fuelWarn" => "燃油警告",
        "fuelDanger" => "燃油危险",
        "terrain" => "地形告警",
        "text" => "文字",
        _ => id,
    };
}
