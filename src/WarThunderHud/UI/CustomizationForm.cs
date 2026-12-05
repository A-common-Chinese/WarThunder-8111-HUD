// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Drawing;
using System.Windows.Forms;
using WtHud.Customization;
using WtHud.Hud;

namespace WtHud.UI;

/// <summary>
/// 0.6 自定义编辑器：不做游戏内拖拽，用树 + PropertyGrid 编辑
/// 区块/区域/模块/槽位的偏移、缩放、表达式、显隐、文本与样式；另附文本/主题页。
/// </summary>
internal sealed class CustomizationForm : Form
{
    private readonly HudCustomizationSet _set;
    private readonly TreeView _tree = new() { Dock = DockStyle.Fill, HideSelection = false };
    private readonly PropertyGrid _grid = new() { Dock = DockStyle.Fill, ToolbarVisible = false, HelpVisible = true };
    private readonly DataGridView _textGrid;
    private readonly ComboBox _themeCombo = new() { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly PropertyGrid _themeGrid = new() { Dock = DockStyle.Fill, ToolbarVisible = false, HelpVisible = true };
    private readonly DataGridView _colorGrid;
    private readonly DataGridView _contextGrid;
    private readonly Label _contextPath = new() { Dock = DockStyle.Top, Height = 26, TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Microsoft YaHei UI", 9f), ForeColor = Color.DimGray };
    private readonly ComboBox _presetCombo = new() { Width = 180, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Label _presetStatus = new() { AutoSize = true, Padding = new Padding(8, 8, 0, 0) };
    private SplitContainer? _split;
    private bool _suppressTextDeletePrompt;
    private bool _suppressColorDeletePrompt;
    private InfoWindow? _infoWindow;
    private TabControl? _rightTabs;
    private string? _infoTitle;
    private string? _infoBody;
    private bool _infoFromTable;
    private readonly Label _activeThemeLabel = new() { AutoSize = true, Padding = new Padding(10, 8, 0, 0), ForeColor = Color.DimGray };


    public CustomizationForm(HudCustomizationSet set)
    {
        _set = set;
        Text = "WtHud 0.6 自定义编辑器";
        StartPosition = FormStartPosition.Manual;
        Location = new Point(40, 40);
        Size = new Size(1400, 860);
        MinimumSize = new Size(820, 560);
        ShowInTaskbar = true;
        TopMost = true;

        _textGrid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = true,
            AllowUserToDeleteRows = true,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            RowHeadersVisible = false,
        };
        _textGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "key", HeaderText = "Key（module.slot）", FillWeight = 45 });
        _textGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "value", HeaderText = "文本", FillWeight = 55 });

        _colorGrid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = true,
            AllowUserToDeleteRows = true,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            RowHeadersVisible = false,
        };
        _colorGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "name", HeaderText = "颜色 token" });
        _colorGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "value", HeaderText = "值（#RRGGBB / 主题名）" });

        _contextGrid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            EditMode = DataGridViewEditMode.EditOnEnter,
        };
        _contextGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "item", HeaderText = "项目", ReadOnly = true, FillWeight = 45 });
        _contextGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "text", HeaderText = "文本覆盖（写入 hud-text.json）", FillWeight = 28 });
        _contextGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "formula", HeaderText = "显示公式（写入 hud-layout.json）", FillWeight = 27 });
        _contextGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "color", HeaderText = "颜色（主题名 / #RRGGBB）", FillWeight = 18 });
        _contextGrid.CellEndEdit += OnContextCellEndEdit;
        _contextGrid.CellEnter += (_, e) =>
        {
            if (e.RowIndex >= 0 && _contextGrid.Rows[e.RowIndex].Tag is ContextRow row)
                SetInfo("槽位 · " + SlotName(FindSlotId(row)),
                    InfoCatalog.ForNode("slot", "", "", "", row.Element is null ? "" : "", FindSlotId(row)), fromTable: true);
        };
        _textGrid.CellEnter += (_, e) =>
        {
            if (e.RowIndex >= 0 && _textGrid.Rows[e.RowIndex].Cells["key"].Value is string key)
                SetInfo("文本覆盖 · " + key,
                    "文本覆盖：修改这个 key 对应的显示文字。\n\n保存在 hud-text.json。\n\n删除后恢复默认文字。", fromTable: true);
        };
        _colorGrid.CellEnter += (_, e) =>
        {
            if (e.RowIndex >= 0 && _colorGrid.Rows[e.RowIndex].Cells["name"].Value is string token)
                SetInfo("颜色 token · " + token, InfoCatalog.ForToken(token), fromTable: true);
        };

        var workspace = BuildWorkspace();

        var presetBar = BuildPresetBar();
        presetBar.Dock = DockStyle.Fill;
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(presetBar, 0, 0);
        root.Controls.Add(workspace, 0, 1);
        Controls.Add(root);

        PopulateTextGrid();
        PopulateThemeCombo();
        BuildTree();
        RefreshPresets();
        Shown += (_, _) =>
        {
            BeginInvoke(new Action(() =>
            {
                Activate();
                BringToFront();
                if (_split is not null && _split.Width > 500) _split.SplitterDistance = 260;
                if (_tree.Nodes.Count > 0 && _tree.Nodes[0].Nodes.Count > 0)
                    _tree.SelectedNode = _tree.Nodes[0].Nodes[0];
            }));
        };
    }

    private void ShowInfo()
    {
        if (!_infoFromTable)
        {
            var current = DescribeGridSelection();
            if (current is not null)
            {
                _infoTitle = current.Value.Title;
                _infoBody = current.Value.Body;
            }
        }
        if (_infoTitle is not null && _infoBody is not null)
        {
            if (_infoWindow is null || _infoWindow.IsDisposed)
            {
                _infoWindow = new InfoWindow();
                _infoWindow.Show(this);
            }
            _infoWindow.SetTopic(_infoTitle, _infoBody);
            _infoWindow.Activate();
            return;
        }
        string title;
        string body;
        if (_rightTabs?.SelectedIndex == 1 && _textGrid.CurrentRow is not null)
        {
            var key = _textGrid.CurrentRow.Cells["key"].Value?.ToString() ?? "";
            title = "文本覆盖 · " + key;
            body = "文本覆盖：修改这个 key 对应的显示文字。\n\n保存在 hud-text.json。\n\n删除后恢复默认文字。";
        }
        else if (_rightTabs?.SelectedIndex == 2)
        {
            if (_colorGrid.CurrentRow is not null)
            {
                var token = _colorGrid.CurrentRow.Cells["name"].Value?.ToString() ?? "";
                title = "颜色 token · " + token;
                body = InfoCatalog.ForToken(token);
            }
            else
            {
                title = "主题 · " + (_themeCombo.SelectedItem as string ?? "default");
                body = "主题：字体、字号、字重、斜体和颜色 token 的集合。\n\n当前生效主题由机型配置档决定；这里选择的是要编辑的主题。";
            }
        }
        else if (_rightTabs?.SelectedIndex == 0 && _contextGrid.CurrentRow?.Tag is ContextRow row && row.Slot is not null)
        {
            title = "槽位 · " + SlotName(FindSlotId(row));
            body = InfoCatalog.ForNode("slot", "", "", "", row.Element is null ? "" : "", FindSlotId(row));
        }
        else if (_tree.SelectedNode?.Tag is NodeRef node)
        {
            title = node.Kind switch
            {
                "module" => "模块 · " + ModuleName(node.ModuleId),
                "element" => "元素 · " + ElementName(node.ElementId),
                "slot" => "槽位 · " + SlotName(node.SlotId),
                "group" => "区块 · " + GroupName(node.GroupId),
                "region" => "区域 · " + RegionName(node.RegionId),
                "profile" => "机型配置档",
                _ => "信息",
            };
            body = InfoCatalog.ForNode(node.Kind, node.GroupId, node.RegionId, node.ModuleId, node.ElementId, node.SlotId);
        }
        else
        {
            title = "信息";
            body = "先在左侧选择模块或槽位，或选中右侧表格里的一行。";
        }
        if (_infoWindow is null || _infoWindow.IsDisposed)
        {
            _infoWindow = new InfoWindow();
            _infoWindow.Show(this);
        }
        _infoWindow.SetTopic(title, body);
        _infoWindow.Activate();
    }

    private string FindSlotId(ContextRow row)
    {
        if (row.Slot is null) return "";
        foreach (var module in _set.Layout.Modules.Values)
        {
            foreach (var (id, slot) in module.Slots) if (ReferenceEquals(slot, row.Slot)) return id;
            foreach (var element in module.Elements.Values)
                foreach (var (id, slot) in element.Slots) if (ReferenceEquals(slot, row.Slot)) return id;
        }
        return "";
    }

    private void ShowHelp()
    {
        using var dlg = new HelpDialog();
        dlg.ShowDialog(this);
    }

    private void SaveGlobal()
    {
        SyncTextGrid();
        SyncColorGrid();
        var error = _set.SaveAll();
        if (error is not null)
        {
            MessageBox.Show(this, error, "保存失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        WtHud.Program.ReloadCustomization(HudConfig.Load());
        Close();
    }

    private FlowLayoutPanel BuildPresetBar()
    {
        var bar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 80,
            Padding = new Padding(8),
            WrapContents = true,
        };
        bar.Controls.Add(new Label { Text = "预设（不含机型分配）", AutoSize = true, Padding = new Padding(0, 8, 6, 0) });
        bar.Controls.Add(_presetCombo);
        var refresh = new Button { Text = "刷新", AutoSize = true };
        var save = new Button { Text = "保存为配置文件", AutoSize = true };
        var load = new Button { Text = "载入", AutoSize = true };
        var apply = new Button { Text = "载入并应用", AutoSize = true };
        var delete = new Button { Text = "删除", AutoSize = true };
        refresh.Click += (_, _) => RefreshPresets();
        save.Click += (_, _) => SavePreset();
        load.Click += (_, _) => LoadPreset(applyNow: false);
        apply.Click += (_, _) => LoadPreset(applyNow: true);
        delete.Click += (_, _) => DeletePreset();
        bar.Controls.Add(refresh);
        bar.Controls.Add(save);
        bar.Controls.Add(load);
        bar.Controls.Add(apply);
        bar.Controls.Add(delete);
        var globalSave = new Button { Text = "保存至本机设置", AutoSize = true, Font = new Font(DefaultFont, FontStyle.Bold) };
        globalSave.Click += (_, _) => SaveGlobal();
        var close = new Button { Text = "关闭", AutoSize = true, DialogResult = DialogResult.Cancel };
        var help = new Button { Text = "帮助", AutoSize = true };
        help.Click += (_, _) => ShowHelp();
        var info = new Button { Text = "? 信息", AutoSize = true };
        info.Click += (_, _) => ShowInfo();
        bar.Controls.Add(globalSave);
        bar.Controls.Add(close);
        bar.Controls.Add(help);
        bar.Controls.Add(info);
        bar.Controls.Add(_presetStatus);
        return bar;
    }

    private void RefreshPresets()
    {
        HudPresetStore.EnsureStock(_set.BaseDirectory);
        var selected = _presetCombo.SelectedItem as HudPresetInfo;
        _presetCombo.Items.Clear();
        foreach (var preset in HudPresetStore.List(_set.BaseDirectory)) _presetCombo.Items.Add(preset);
        if (selected is not null)
        {
            var match = _presetCombo.Items.Cast<HudPresetInfo>()
                .FirstOrDefault(p => p.FilePath == selected.FilePath);
            if (match is not null) _presetCombo.SelectedItem = match;
        }
        if (_presetCombo.SelectedIndex < 0 && _presetCombo.Items.Count > 0)
            _presetCombo.SelectedIndex = 0;
        _presetStatus.Text = $"{_presetCombo.Items.Count} 个";
    }

    private void SavePreset()
    {
        using var dlg = new NameDialog("保存为配置文件", "配置名称", "配置 " + DateTime.Now.ToString("MM-dd HH:mm"));
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var info = HudPresetStore.Save(_set.BaseDirectory, dlg.Value, _set);
            RefreshPresets();
            _presetCombo.SelectedItem = _presetCombo.Items.Cast<HudPresetInfo>()
                .FirstOrDefault(p => p.FilePath == info.FilePath);
            _presetStatus.Text = "已保存";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "保存配置文件失败：" + ex.Message, "配置文件", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void LoadPreset(bool applyNow)
    {
        if (_presetCombo.SelectedItem is not HudPresetInfo info) return;
        try
        {
            var preset = HudPresetStore.Load(info.FilePath);
            HudPresetStore.Apply(preset, _set,
                string.IsNullOrEmpty(WtHud.Program.CurrentVehicleType) ? null : WtHud.Program.CurrentVehicleType);
            PopulateTextGrid();
            PopulateThemeCombo();
            BuildTree();
            _presetStatus.Text = applyNow ? "已应用" : "已载入";
            if (applyNow)
            {
                var error = _set.SaveAll();
                if (error is not null)
                {
                    MessageBox.Show(this, error, "应用预设失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                WtHud.Program.ReloadCustomization(HudConfig.Load());
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "加载预设失败：" + ex.Message, "预设", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void DeletePreset()
    {
        if (_presetCombo.SelectedItem is not HudPresetInfo info) return;
        if (HudPresetStore.IsStock(info.FilePath))
        {
            MessageBox.Show(this, "「默认」预设用于改坏后恢复默认，不能删除。", "预设",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (MessageBox.Show(this, $"删除预设「{info.Name}」？", "预设",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        try
        {
            HudPresetStore.Delete(info.FilePath);
            RefreshPresets();
            _presetStatus.Text = "已删除";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "删除预设失败：" + ex.Message, "预设", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private Control BuildWorkspace()
    {
        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
        };
        _split = split;
        split.Panel1.Controls.Add(_tree);

        var rightTabs = new TabControl { Dock = DockStyle.Fill };
        _rightTabs = rightTabs;
        rightTabs.TabPages.Add(BuildContextTab());
        rightTabs.TabPages.Add(BuildAllTextTab());
        rightTabs.TabPages.Add(BuildThemeTab());
        split.Panel2.Controls.Add(rightTabs);

        _tree.AfterSelect += (_, e) => SelectTreeNode(e.Node);
        _tree.NodeMouseClick += (_, e) => SelectTreeNode(e.Node);
        return split;
    }

    private TabPage BuildContextTab()
    {
        var page = new TabPage("编辑（跟随左侧选择）");
        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
        split.Panel1.Controls.Add(_grid);
        split.Panel1.Controls.Add(_contextPath);
        split.Panel2.Controls.Add(_contextGrid);
        page.Controls.Add(split);
        return page;
    }

    private TabPage BuildAllTextTab()
    {
        var page = new TabPage("全部文本（高级）");
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 38, Padding = new Padding(6, 4, 0, 0) };
        var delete = new Button { Text = "删除选中文本", AutoSize = true };
        delete.Click += (_, _) => DeleteSelectedText();
        bar.Controls.Add(delete);
        bar.Controls.Add(new Label
        {
            Text = "删除会丢失该文本覆盖，恢复默认文字", AutoSize = true,
            Padding = new Padding(10, 7, 0, 0), ForeColor = Color.DimGray,
        });
        page.Controls.Add(_textGrid);
        page.Controls.Add(bar);
        _textGrid.UserDeletingRow += (_, e) =>
        {
            if (_suppressTextDeletePrompt) return;
            var key = e.Row?.Cells["key"].Value?.ToString() ?? "(空)";
            if (MessageBox.Show(this, $"删除文本覆盖「{key}」？\n\n该覆盖会丢失，恢复默认文字。", "删除确认",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                e.Cancel = true;
        };
        return page;
    }

    private void DeleteSelectedText()
    {
        if (_textGrid.CurrentRow is null)
        {
            MessageBox.Show(this, "先在表格里选中一行。", "删除文本", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var row = _textGrid.CurrentRow;
        var key = row.Cells["key"].Value?.ToString() ?? "";
        if (string.IsNullOrWhiteSpace(key)) return;
        if (MessageBox.Show(this, $"删除文本覆盖「{key}」？\n\n该覆盖会丢失，恢复默认文字。", "删除确认",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        _set.Text.Texts.Remove(key);
        _suppressTextDeletePrompt = true;
        try { _textGrid.Rows.Remove(row); }
        finally { _suppressTextDeletePrompt = false; }
        _presetStatus.Text = $"已删除文本覆盖：{key}（保存至本机设置后生效）";
    }

    private TabPage BuildThemeTab()
    {
        var page = new TabPage("全局主题（高级）");
        page.Controls.Add(BuildThemeSection());
        return page;
    }

    private Control BuildThemeSection()
    {
        var root = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 300 };
        var themeTop = new Panel { Dock = DockStyle.Top, Height = 74 };
        _themeCombo.Dock = DockStyle.Top;
        var themeBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36, Padding = new Padding(2, 2, 0, 0) };
        var newTheme = new Button { Text = "新建主题", AutoSize = true };
        newTheme.Click += (_, _) => NewTheme();
        var copyTheme = new Button { Text = "复制主题", AutoSize = true };
        copyTheme.Click += (_, _) => CopyTheme();
        var delTheme = new Button { Text = "删除主题", AutoSize = true };
        delTheme.Click += (_, _) => DeleteTheme();
        themeBar.Controls.Add(newTheme);
        themeBar.Controls.Add(copyTheme);
        themeBar.Controls.Add(delTheme);
        themeBar.Controls.Add(_activeThemeLabel);
        themeTop.Controls.Add(themeBar);
        themeTop.Controls.Add(_themeCombo);
        root.Panel1.Controls.Add(_themeGrid);
        root.Panel1.Controls.Add(themeTop);
        var colors = new GroupBox { Dock = DockStyle.Fill, Text = "颜色 token" };
        var colorBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36, Padding = new Padding(4, 2, 0, 0) };
        var deleteColor = new Button { Text = "删除选中颜色", AutoSize = true };
        deleteColor.Click += (_, _) => DeleteSelectedColor();
        var pickColor = new Button { Text = "选颜色", AutoSize = true };
        pickColor.Click += (_, _) => PickSelectedColor();
        colorBar.Controls.Add(deleteColor);
        colorBar.Controls.Add(pickColor);
        colors.Controls.Add(_colorGrid);
        colors.Controls.Add(colorBar);
        root.Panel2.Controls.Add(colors);
        _colorGrid.UserDeletingRow += (_, e) =>
        {
            if (_suppressColorDeletePrompt) return;
            var name = e.Row?.Cells["name"].Value?.ToString() ?? "(空)";
            if (MessageBox.Show(this, $"删除颜色 token「{name}」？\n\n删除后会回退内置颜色。", "删除确认",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                e.Cancel = true;
        };
        _themeCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_themeCombo.SelectedItem is string id && _set.Theme.Themes.TryGetValue(id, out var tokens))
            {
                _themeGrid.SelectedObject = tokens;
                PopulateColorGrid(tokens);
            }
            UpdateActiveThemeLabel();
        };
        _colorGrid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.ColumnIndex == 1) PickSelectedColor();
        };
        return root;
    }

    private FlowLayoutPanel BuildButtons()
    {
        var bar = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.RightToLeft,
            Height = 46,
            Padding = new Padding(8),
        };
        var save = new Button { Text = "保存至本机设置", DialogResult = DialogResult.None, AutoSize = true };
        new ToolTip().SetToolTip(save, "保存三个全局 JSON（含按机型分配的 profiles）");
        var cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, AutoSize = true };
        var addProfile = new Button { Text = "新建配置档", AutoSize = true };
        addProfile.Click += (_, _) =>
        {
            using var dlg = new ProfileDialog(_set.Layout.Profiles.Count + 1);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            _set.Layout.Profiles.Add(new HudProfileDef
            {
                Id = dlg.ProfileId,
                Match = dlg.Match
                    .Split(new[] { ',', '，', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(x => x.Trim()).ToList(),
                Theme = string.IsNullOrWhiteSpace(dlg.Theme) ? null : dlg.Theme.Trim(),
            });
            BuildTree();
        };
        save.Click += (_, _) => SaveGlobal();
        bar.Controls.Add(save);
        bar.Controls.Add(cancel);
        bar.Controls.Add(addProfile);
        CancelButton = cancel;
        return bar;
    }

    private void BuildTree()
    {
        _tree.BeginUpdate();
        _tree.Nodes.Clear();
        var root = new TreeNode("HUD 自定义");
        foreach (var (groupId, group) in _set.Layout.Groups)
        {
            var groupNode = new TreeNode($"区块 · {GroupName(groupId)}")
            {
                Tag = new NodeRef { Kind = "group", GroupId = groupId, Model = group },
            };
            foreach (var (regionId, region) in group.Regions)
            {
                var regionNode = new TreeNode($"区域 · {RegionName(regionId)}")
                {
                    Tag = new NodeRef { Kind = "region", GroupId = groupId, RegionId = regionId, Model = region },
                };
                foreach (var (moduleId, module) in _set.Layout.Modules
                             .Where(p => p.Value.Group == groupId + "." + regionId)
                             .OrderBy(p => p.Key, StringComparer.Ordinal))
                {
                    var moduleNode = new TreeNode($"模块 · {ModuleName(moduleId)}")
                    {
                        Tag = new NodeRef { Kind = "module", GroupId = groupId, RegionId = regionId, ModuleId = moduleId, Model = module },
                    };
                    if (module.Slots.Count > 0)
                    {
                        var slotsNode = new TreeNode("槽位");
                        foreach (var (slotId, slot) in module.Slots)
                            slotsNode.Nodes.Add(new TreeNode($"槽位 · {SlotName(slotId)}")
                            {
                                Tag = new NodeRef { Kind = "slot", GroupId = groupId, RegionId = regionId, ModuleId = moduleId, SlotId = slotId, Model = slot },
                            });
                        moduleNode.Nodes.Add(slotsNode);
                    }
                    foreach (var (elementId, element) in module.Elements)
                    {
                        var elementNode = new TreeNode($"元素 · {ElementName(elementId)}")
                        {
                            Tag = new NodeRef { Kind = "element", GroupId = groupId, RegionId = regionId, ModuleId = moduleId, ElementId = elementId, Model = element },
                        };
                        foreach (var (slotId, slot) in element.Slots)
                            elementNode.Nodes.Add(new TreeNode($"槽位 · {SlotName(slotId)}")
                            {
                                Tag = new NodeRef { Kind = "slot", GroupId = groupId, RegionId = regionId, ModuleId = moduleId, ElementId = elementId, SlotId = slotId, Model = slot },
                            });
                        moduleNode.Nodes.Add(elementNode);
                    }
                    regionNode.Nodes.Add(moduleNode);
                }
                groupNode.Nodes.Add(regionNode);
            }
            root.Nodes.Add(groupNode);
        }

        var profileRoot = new TreeNode("机型配置档");
        foreach (var profile in _set.Layout.Profiles)
            profileRoot.Nodes.Add(new TreeNode($"{profile.Id}  [{string.Join(", ", profile.Match)}]")
            {
                Tag = new NodeRef { Kind = "profile", Model = profile },
            });
        root.Nodes.Add(profileRoot);
        _tree.Nodes.Add(root);
        _tree.ExpandAll();
        _tree.EndUpdate();
        var firstModule = root.Nodes.Cast<TreeNode>()
            .SelectMany(g => g.Nodes.Cast<TreeNode>())
            .SelectMany(r => r.Nodes.Cast<TreeNode>())
            .FirstOrDefault(n => n.Tag is NodeRef { Kind: "module" });
        if (firstModule is not null)
        {
            _tree.SelectedNode = firstModule;
            if (firstModule.Tag is NodeRef node)
            {
                _grid.SelectedObject = node.Model;
                BuildContext(node);
            }
        }
    }

    private sealed class NodeRef
    {
        public string Kind = "";
        public string GroupId = "";
        public string RegionId = "";
        public string ModuleId = "";
        public string ElementId = "";
        public string SlotId = "";
        public object Model = null!;
    }

    private sealed class ContextRow
    {
        public string TextKey = "";
        public HudSlotDef? Slot;
        public HudElementDef? Element;
        public bool CanColor = true;
        public bool CanFormula = true;
    }

    private (string Title, string Body)? DescribeGridSelection()
    {
        var obj = _grid.SelectedObject;
        if (obj is HudModuleDef module)
        {
            foreach (var (id, value) in _set.Layout.Modules)
                if (ReferenceEquals(value, module))
                    return ("模块 · " + ModuleName(id), InfoCatalog.ForNode("module", "", "", id, "", ""));
        }
        if (obj is HudGroupDef group)
        {
            foreach (var (id, value) in _set.Layout.Groups)
                if (ReferenceEquals(value, group))
                    return ("区块 · " + GroupName(id), InfoCatalog.ForNode("group", id, "", "", "", ""));
        }
        if (obj is HudRegionDef region)
        {
            foreach (var (gid, g) in _set.Layout.Groups)
                foreach (var (rid, value) in g.Regions)
                    if (ReferenceEquals(value, region))
                        return ("区域 · " + RegionName(rid), InfoCatalog.ForNode("region", gid, rid, "", "", ""));
        }
        if (obj is HudElementDef element)
        {
            foreach (var (mid, m) in _set.Layout.Modules)
                foreach (var (eid, value) in m.Elements)
                    if (ReferenceEquals(value, element))
                        return ("元素 · " + ElementName(eid), InfoCatalog.ForNode("element", "", "", mid, eid, ""));
        }
        if (obj is HudSlotDef slot)
        {
            foreach (var (mid, m) in _set.Layout.Modules)
            {
                foreach (var (sid, value) in m.Slots)
                    if (ReferenceEquals(value, slot))
                        return ("槽位 · " + SlotName(sid), InfoCatalog.ForNode("slot", "", "", mid, "", sid));
                foreach (var (eid, e) in m.Elements)
                    foreach (var (sid, value) in e.Slots)
                        if (ReferenceEquals(value, slot))
                            return ("槽位 · " + SlotName(sid), InfoCatalog.ForNode("slot", "", "", mid, eid, sid));
            }
        }
        if (obj is HudProfileDef profile)
            return ("机型配置档 · " + profile.Id, InfoCatalog.ForNode("profile", "", "", "", "", ""));
        return null;
    }

    private void SetInfo(string title, string body, bool fromTable = false)
    {
        _infoTitle = title;
        _infoBody = body;
        _infoFromTable = fromTable;
        if (_infoWindow is not null && !_infoWindow.IsDisposed)
            _infoWindow.SetTopic(title, body);
    }

    private void SelectTreeNode(TreeNode? treeNode)
    {
        if (treeNode?.Tag is not NodeRef node) return;
        _grid.SelectedObject = node.Model;
        BuildContext(node);
    }

    private void BuildContext(NodeRef node)
    {
        SetInfo(node.Kind switch
        {
            "module" => "模块 · " + ModuleName(node.ModuleId),
            "element" => "元素 · " + ElementName(node.ElementId),
            "slot" => "槽位 · " + SlotName(node.SlotId),
            "group" => "区块 · " + GroupName(node.GroupId),
            "region" => "区域 · " + RegionName(node.RegionId),
            "profile" => "机型配置档",
            _ => "信息",
        }, InfoCatalog.ForNode(node.Kind, node.GroupId, node.RegionId, node.ModuleId, node.ElementId, node.SlotId));
        _contextGrid.Rows.Clear();
        _contextPath.Text = node.Kind switch
        {
            "group" => $"区块 · {GroupName(node.GroupId)}",
            "region" => $"{GroupName(node.GroupId)} › {RegionName(node.RegionId)}",
            "module" => $"{GroupName(node.GroupId)} › {RegionName(node.RegionId)} › {ModuleName(node.ModuleId)}",
            "element" => $"{GroupName(node.GroupId)} › {RegionName(node.RegionId)} › {ModuleName(node.ModuleId)} › {ElementName(node.ElementId)}",
            "slot" => $"{GroupName(node.GroupId)} › {RegionName(node.RegionId)} › {ModuleName(node.ModuleId)}"
                      + (node.ElementId.Length > 0 ? " › " + ElementName(node.ElementId) : "")
                      + " › " + SlotName(node.SlotId),
            "profile" => "机型配置档",
            _ => "",
        };
        if (node.Kind is not ("module" or "element" or "slot")) return;
        if (!_set.Layout.Modules.TryGetValue(node.ModuleId, out var module)) return;

        switch (node.Kind)
        {
            case "module":
                foreach (var (slotId, slot) in module.Slots)
                {
                    var visual = slotId is "value" or "currentMark" or "targetMark" or "text";
                    AddContextRow(node, module.Slots.Count > 0 ? $"模块槽位 · {SlotName(slotId)}" : slotId,
                        node.ModuleId + "." + slotId, slot, null,
                        canColor: visual, canFormula: slot.Type != HudSlotType.Color);
                }
                foreach (var (elementId, element) in module.Elements)
                {
                    AddContextRow(node, $"{ElementName(elementId)} · 行标签",
                        node.ModuleId + "." + elementId + ".label", null, element.Text?.Literal ?? "", element);
                    if (element.Slots.TryGetValue("value", out var valueSlot))
                        AddContextRow(node, $"{ElementName(elementId)} · 显示值",
                            node.ModuleId + "." + elementId + ".value", valueSlot, null, element);
                    foreach (var (slotId, slot) in element.Slots.Where(p => p.Key != "value"))
                        AddContextRow(node, $"{ElementName(elementId)} · {SlotName(slotId)}",
                            node.ModuleId + "." + elementId + "." + slotId, slot, null,
                            canColor: slot.Type == HudSlotType.Color, canFormula: slot.Type != HudSlotType.Color);
                }
                break;
            case "element":
                if (module.Elements.TryGetValue(node.ElementId, out var elementDef))
                {
                    AddContextRow(node, "行标签", node.ModuleId + "." + node.ElementId + ".label",
                        null, elementDef.Text?.Literal ?? "", elementDef);
                    foreach (var (slotId, slot) in elementDef.Slots)
                        AddContextRow(node, SlotName(slotId), node.ModuleId + "." + node.ElementId + "." + slotId,
                            slot, null,
                            canColor: slotId == "value" || slot.Type == HudSlotType.Color,
                            canFormula: slot.Type != HudSlotType.Color);
                }
                break;
            case "slot":
                var key = node.ElementId.Length > 0
                    ? node.ModuleId + "." + node.ElementId + "." + node.SlotId
                    : node.ModuleId + "." + node.SlotId;
                if (node.Model is HudSlotDef slotDef)
                    AddContextRow(node, SlotName(node.SlotId), key, slotDef, null,
                        canColor: node.SlotId is "value" or "text" || slotDef.Type == HudSlotType.Color,
                        canFormula: slotDef.Type != HudSlotType.Color);
                break;
        }
    }

    private void AddContextRow(NodeRef node, string item, string textKey, HudSlotDef? slot, string? fallbackText,
                               HudElementDef? element = null, bool canColor = true, bool canFormula = true)
    {
        var currentText = _set.Text.Resolve(textKey, _set.ActiveProfileId)
                          ?? fallbackText
                          ?? slot?.Text?.Literal
                          ?? "";
        var formula = slot?.Expression ?? "";
        var color = slot?.Style?.Color ?? element?.Style?.Color ?? "";
        var index = _contextGrid.Rows.Add(item, currentText, formula, canColor ? color : "—");
        var row = _contextGrid.Rows[index];
        row.Tag = new ContextRow
        {
            TextKey = textKey, Slot = slot, Element = element,
            CanColor = canColor, CanFormula = canFormula,
        };
        if (!canColor) row.Cells["color"].ReadOnly = true;
        if (!canFormula)
        {
            row.Cells["formula"].ReadOnly = true;
            row.Cells["formula"].Value = "";
        }
        if (slot?.Type == HudSlotType.Color)
        {
            row.Cells["text"].ReadOnly = true;
            row.Cells["text"].Value = "";
        }
    }

    private void OnContextCellEndEdit(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
        if (_contextGrid.Rows[e.RowIndex].Tag is not ContextRow row) return;
        var value = _contextGrid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value?.ToString() ?? "";
        if (e.ColumnIndex == 1 && row.Slot?.Type == HudSlotType.Color) return;
        if (e.ColumnIndex == 1)
        {
            if (string.IsNullOrEmpty(value)) _set.Text.Texts.Remove(row.TextKey);
            else _set.Text.Texts[row.TextKey] = value;
            _presetStatus.Text = "文本已修改，保存至本机设置后生效";
        }
        else if (e.ColumnIndex == 2 && row.Slot is not null && row.CanFormula)
        {
            row.Slot.Expression = string.IsNullOrWhiteSpace(value) ? null : value;
            _presetStatus.Text = "公式已修改，保存至本机设置后生效";
        }
        else if (e.ColumnIndex == 3 && row.CanColor)
        {
            var style = row.Slot?.Style ?? row.Element?.Style;
            if (style is null)
            {
                style = new HudStyleOverride();
                if (row.Slot is not null) row.Slot.Style = style;
                else if (row.Element is not null) row.Element.Style = style;
            }
            style.Color = string.IsNullOrWhiteSpace(value) ? null : value;
            _presetStatus.Text = "颜色已修改，保存至本机设置后生效";
        }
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
        "navUnits" => "友军单位",
        _ => id,
    };

    private static string ElementName(string id) => id switch
    {
        "accel" => "加速度",
        "climbRate" => "爬升率",
        "g" => "G 值行",
        "aoa" => "迎角行",
        "fuel" => "燃油行",
        "alt" => "高度行",
        "grid" => "格网行",
        _ => id,
    };

    private static string SlotName(string id) => id switch
    {
        "value" => "显示值",
        "source" => "数据源",
        "gain" => "增益",
        "offset" => "偏移",
        "smoothTau" => "平滑",
        "condition" => "显示条件",
        "text" => "文字",
        "min" => "最小值",
        "max" => "最大值",
        "tick" => "刻度",
        _ => id,
    };

    private void PopulateTextGrid()
    {
        _textGrid.Rows.Clear();
        foreach (var (key, value) in _set.Text.Texts.OrderBy(p => p.Key, StringComparer.Ordinal))
            _textGrid.Rows.Add(key, value);
    }

    private void SyncTextGrid()
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (DataGridViewRow row in _textGrid.Rows)
        {
            if (row.IsNewRow) continue;
            var key = row.Cells["key"].Value?.ToString()?.Trim();
            if (string.IsNullOrEmpty(key)) continue;
            texts[key] = row.Cells["value"].Value?.ToString() ?? "";
        }
        _set.Text.Texts = texts;
    }

    private void PopulateThemeCombo()
    {
        _themeCombo.Items.Clear();
        foreach (var id in _set.Theme.Themes.Keys.OrderBy(k => k, StringComparer.Ordinal))
            _themeCombo.Items.Add(id);
        if (_themeCombo.Items.Count > 0)
            _themeCombo.SelectedItem = _set.Theme.Themes.ContainsKey("default") ? "default" : _themeCombo.Items[0];
        UpdateActiveThemeLabel();
    }

    private void UpdateActiveThemeLabel()
    {
        _activeThemeLabel.Text = "当前生效：" + _set.ActiveThemeId;
    }

    private void NewTheme()
    {
        using var dlg = new NameDialog("新建主题", "主题 id", "theme" + (_set.Theme.Themes.Count + 1));
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        var id = dlg.Value;
        if (string.IsNullOrWhiteSpace(id)) return;
        if (_set.Theme.Themes.ContainsKey(id))
        {
            MessageBox.Show(this, "主题 id 已存在。", "主题", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        _set.Theme.Themes[id] = new HudThemeTokens();
        PopulateThemeCombo();
        _themeCombo.SelectedItem = id;
    }

    private void CopyTheme()
    {
        if (_themeCombo.SelectedItem is not string source || !_set.Theme.Themes.TryGetValue(source, out var tokens)) return;
        using var dlg = new NameDialog("复制主题", "新主题 id", source + "_copy");
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        var id = dlg.Value;
        if (string.IsNullOrWhiteSpace(id)) return;
        if (_set.Theme.Themes.ContainsKey(id))
        {
            MessageBox.Show(this, "主题 id 已存在。", "主题", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        _set.Theme.Themes[id] = new HudThemeTokens
        {
            FontFamily = tokens.FontFamily, FontSize = tokens.FontSize,
            FontWeight = tokens.FontWeight, Italic = tokens.Italic,
            Colors = new Dictionary<string, string>(tokens.Colors),
        };
        PopulateThemeCombo();
        _themeCombo.SelectedItem = id;
    }

    private void DeleteTheme()
    {
        if (_themeCombo.SelectedItem is not string id) return;
        if (id == "default")
        {
            MessageBox.Show(this, "default 主题不能删除。", "主题", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (MessageBox.Show(this, $"删除主题「{id}」？引用它的配置档会回退到 default。", "删除主题",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        _set.Theme.Themes.Remove(id);
        PopulateThemeCombo();
    }

    private void PickSelectedColor()
    {
        if (_colorGrid.CurrentRow is null) return;
        var name = _colorGrid.CurrentRow.Cells["name"].Value?.ToString() ?? "";
        if (string.IsNullOrWhiteSpace(name)) return;
        var current = _colorGrid.CurrentRow.Cells["value"].Value?.ToString() ?? "";
        using var dlg = new ColorDialog { Color = TryColor(current), FullOpen = true };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        _colorGrid.CurrentRow.Cells["value"].Value = $"#{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}";
    }

    private static Color TryColor(string text)
    {
        try { return ColorTranslator.FromHtml(text); } catch { return Color.White; }
    }

    private void PopulateColorGrid(HudThemeTokens tokens)
    {
        _colorGrid.Rows.Clear();
        foreach (var (name, value) in tokens.Colors.OrderBy(p => p.Key, StringComparer.Ordinal))
            _colorGrid.Rows.Add(name, value);
    }

    private sealed class HelpDialog : Form
    {
        public HelpDialog()
        {
            Text = "WtHud 0.6 自定义编辑器 · 帮助";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(900, 700);
            MinimizeBox = MaximizeBox = false;
            TopMost = true;
            ShowInTaskbar = false;
            KeyPreview = true;
            KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel; };
            var text = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                WordWrap = true,
                Font = new Font("Microsoft YaHei UI", 10f),
                BackColor = Color.White,
                Text =
@"【常用功能】
1. 移动 HUD 布局
   在本软件左侧依次展开：上方 / 中央 / 下方 → 左 / 中 / 右 → 想改的模块。
   点击选择模块，在右侧栏改：
   - 左右偏移：负数往左，正数往右，单位是度
   - 上下偏移：负数往上，正数往下单位是度
   - 缩放：以百分比数值计，例如 1 = 100％（原大小），1.2 = 120％（放大 20%）

2. 更改显示数值
   点击模块下面的“槽位”，在右边找到“显示公式”。
   公式类似 Excel，例如：
   - ny：显示当前 G 值
   - round(ny,1)：保留 1 位小数
   - fmt(ias,0) + ' km/h'：速度带单位
   - ny > 6 ? 'HIGH' : 'OK'：大于 6G 显示 HIGH

3. 更改显示文本
   在右侧打开“文本”页，右边填自定义文本，左边是位置key，按照以下格式填写：
   - 模块名.元素名.槽位名
   例如 dataBlock.g.label → 重量，将会把G值的文本显示从“G”更改为“重量”

【右侧其他页】
- 文本：更改标签、单位、告警文案
- 主题：更改字体、字号（16=100%，20=125%）、字重、颜色
- 机型配置档：按机型自动换布局/主题

【显示 / 隐藏】
留空或 true = 一直显示；
填入公式 = 按公式显示，例如：
- inflight = 只在飞行中显示
- ny > 1 = 过载大于 1G 才显示

按下隐藏键、视角隐藏、地图等全局隐藏优先级更高。

【保存】
- 保存至本机设置：保存整台机器的完整配置（包含机型分配）
- 保存为配置文件：只保存布局/文字/主题，不含机型分配，适合用来分享布局或快捷导入
- 载入并应用：使更改立刻生效

【公式可用内容】
数值：ias 速度 / alt 高度 / vy 爬升率 / ny 过载 / aoa 迎角 /
      pitch 俯仰 / bank 坡度 / heading 航向 / fuel 燃油 / mach 马赫
函数：round 四舍五入 / fmt 格式化 / min 最小 / max 最大 /
      clamp 限制范围 / if 条件 / abs 绝对值
更完整的字段和示例见 docs/customization-0.6.md"

            };
            var close = new Button { Text = "关闭", DialogResult = DialogResult.OK, Dock = DockStyle.Bottom, Height = 36 };
            Controls.Add(text);
            Controls.Add(close);
            AcceptButton = close;
            CancelButton = close;
            Shown += (_, _) => { Activate(); BringToFront(); };
        }
    }

    private sealed class InfoWindow : Form
    {
        private readonly Label _title = new() { Dock = DockStyle.Top, Height = 36, Padding = new Padding(10, 8, 0, 0), Font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold) };
        private readonly RichTextBox _body = new() { Dock = DockStyle.Fill, ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = SystemColors.Window };

        public InfoWindow()
        {
            Text = "信息";
            StartPosition = FormStartPosition.Manual;
            Size = new Size(420, 520);
            MinimizeBox = MaximizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            Controls.Add(_body);
            Controls.Add(_title);
        }

        public void SetTopic(string title, string body)
        {
            _title.Text = title;
            _body.Text = body;
        }
    }

    private static class InfoCatalog
    {
        public static string ForToken(string token) => token switch
        {
            "ink" => "主文字/刻度颜色。\n\n默认 #E6F4FF。用于普通文字、刻度线；一般保持高对比度。",
            "accent" => "强调色/当前状态。\n\n默认 #8FC6E8。用于当前航向、选中状态、强调文字。",
            "warn" => "警告色。\n\n默认 #FFB347。用于目标航向、超速、一般告警。",
            "danger" => "危险色。\n\n默认 #FF5A3C。用于 PULL UP、失速、撞地等危险告警。",
            "muted" => "次要信息色。\n\n默认 #9CC8E6。用于单位、提示、弱化文字。",
            _ => "主题颜色 token。\n\n值可以填 #RRGGBB。模块/槽位的颜色可以引用这个 token 名。",
        };

        public static string ForNode(string kind, string groupId, string regionId, string moduleId,
                                     string elementId, string slotId)
        {
            if (kind == "group") return "区块：一组 HUD 元素的容器。\n\n可以整体设置偏移、缩放、显隐和外观。";
            if (kind == "region") return "区域：区块内的左/中/右分区。\n\n通常只调整位置、缩放和显隐。";
            if (kind == "profile") return "机型配置档：按飞机机型自动套用的布局和主题。\n\n不包含在普通预设里，由「保存至本机设置」保存。";
            if (slotId is "min" or "max" or "tick" or "source" or "gain" or "offset" or "smoothTau")
                return "参数槽：" + SlotName(slotId) + "。\n\n这是数值/表达式参数，不直接画到屏幕上，所以没有颜色。";
            if (slotId == "currentMark") return "当前航向标记颜色。\n\n默认主色；填 accent / #RRGGBB 可覆盖。";
            if (slotId == "targetMark") return "目标航向标记颜色。\n\n默认警告色；填 warn / #RRGGBB 可覆盖。";
            if (slotId == "value") return "显示值：这里的表达式决定画到屏幕上的数值或文字。\n\n例如 round(ny,1)。颜色可单独覆盖。";
            if (kind == "element") return "元素：模块内的一行/一个子项。\n\n可以单独改行标签、显示值、显隐和颜色。";
            if (kind == "module") return ModuleInfo(moduleId);
            return "HUD 元素说明。\n\n可以修改位置、显隐、表达式、文本和颜色。";
        }

        private static string ModuleInfo(string moduleId) => moduleId switch
        {
            "heading" => "航向带：顶部航向刻度。\n\n绿色/当前色三角 = 当前航向，琥珀/警告色三角 = 目标航向。",
            "speedTape" => "速度带：左侧速度刻度，含加速度。\n\n深色/主色为正常，警告色用于超速。",
            "altTape" => "高度带：右侧高度刻度，含升降速度。\n\n雷达高度和危险高度使用警告/危险色。",
            "pitchLadder" => "俯仰梯：天地线和俯仰刻度。\n\n可单独调整位置、缩放和显隐。",
            "horizon" => "地平线：姿态参考线。",
            "fpm" => "飞行矢量：速度矢量指示。",
            "dataBlock" => "核心数据块：G 值、AOA、燃油、高度等行。\n\n每行可以单独改标签、数值公式和颜色。",
            "bankScale" => "滚转梯：坡度刻度。",
            "bottomAlerts" => "底部告警：PULL UP、STALL、OVERSPEED 等。",
            _ => "模块：" + ModuleName(moduleId) + "。\n\n可设置位置、缩放、显隐、文本、表达式和颜色。",
        };
    }

    private sealed class NameDialog : Form
    {
        private readonly TextBox _value = new() { Dock = DockStyle.Fill };

        public string Value => _value.Text.Trim();

        public NameDialog(string title, string label, string initial)
        {
            Text = title;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = false;
            TopMost = true;
            ShowInTaskbar = false;
            ClientSize = new Size(420, 120);
            _value.Text = initial;
            var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(10) };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            panel.Controls.Add(new Label { Text = label, TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill }, 0, 0);
            panel.Controls.Add(_value, 1, 0);
            var ok = new Button { Text = "确定", DialogResult = DialogResult.OK, AutoSize = true };
            var no = new Button { Text = "取消", DialogResult = DialogResult.Cancel, AutoSize = true };
            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 40 };
            bar.Controls.Add(ok);
            bar.Controls.Add(no);
            Controls.Add(panel);
            Controls.Add(bar);
            AcceptButton = ok;
            CancelButton = no;
            Shown += (_, _) => { Activate(); BringToFront(); };
        }
    }

    private sealed class ProfileDialog : Form
    {
        private readonly TextBox _id = new() { Dock = DockStyle.Fill };
        private readonly TextBox _match = new() { Dock = DockStyle.Fill };
        private readonly TextBox _theme = new() { Dock = DockStyle.Fill };

        public string ProfileId => _id.Text.Trim();
        public string Match => _match.Text;
        public string Theme => _theme.Text;

        public ProfileDialog(int number)
        {
            Text = "新建机型配置档";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = false;
            TopMost = true;
            ShowInTaskbar = false;
            ClientSize = new Size(460, 190);
            _id.Text = "profile" + number;
            var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(10) };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            AddRow(table, 0, "配置档 id", _id);
            AddRow(table, 1, "match（逗号）", _match);
            AddRow(table, 2, "主题 id（可空）", _theme);
            var ok = new Button { Text = "确定", DialogResult = DialogResult.OK, AutoSize = true };
            var no = new Button { Text = "取消", DialogResult = DialogResult.Cancel, AutoSize = true };
            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 40 };
            bar.Controls.Add(ok);
            bar.Controls.Add(no);
            Controls.Add(table);
            Controls.Add(bar);
            AcceptButton = ok;
            CancelButton = no;
            Shown += (_, _) => { Activate(); BringToFront(); };
        }

        private static void AddRow(TableLayoutPanel table, int row, string label, Control control)
        {
            table.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            table.Controls.Add(new Label { Text = label, TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill }, 0, row);
            table.Controls.Add(control, 1, row);
        }
    }

    private void SyncColorGrid()
    {
        if (_themeCombo.SelectedItem is not string id || !_set.Theme.Themes.TryGetValue(id, out var tokens)) return;
        var colors = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (DataGridViewRow row in _colorGrid.Rows)
        {
            if (row.IsNewRow) continue;
            var name = row.Cells["name"].Value?.ToString()?.Trim();
            if (string.IsNullOrEmpty(name)) continue;
            colors[name] = row.Cells["value"].Value?.ToString() ?? "";
        }
        tokens.Colors = colors;
    }

    private void DeleteSelectedColor()
    {
        if (_colorGrid.CurrentRow is null)
        {
            MessageBox.Show(this, "先在颜色表格里选中一行。", "删除颜色", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var row = _colorGrid.CurrentRow;
        var name = row.Cells["name"].Value?.ToString() ?? "";
        if (string.IsNullOrWhiteSpace(name)) return;
        if (MessageBox.Show(this, $"删除颜色 token「{name}」？\n\n删除后会回退内置颜色。", "删除确认",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        if (_themeCombo.SelectedItem is string id && _set.Theme.Themes.TryGetValue(id, out var tokens))
            tokens.Colors.Remove(name);
        _suppressColorDeletePrompt = true;
        try { _colorGrid.Rows.Remove(row); }
        finally { _suppressColorDeletePrompt = false; }
        _presetStatus.Text = $"已删除颜色 token：{name}（保存至本机设置后生效）";
    }
}
