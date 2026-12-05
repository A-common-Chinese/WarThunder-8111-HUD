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
/// 大模块/区域/模块/槽位的偏移、缩放、表达式、显隐、文本与样式；另附文本/主题页。
/// </summary>
internal sealed class CustomizationForm : Form
{
    private readonly HudCustomizationSet _set;
    private readonly TreeView _tree = new() { Dock = DockStyle.Fill, HideSelection = false };
    private readonly PropertyGrid _grid = new() { Dock = DockStyle.Fill, ToolbarVisible = false, HelpVisible = false };
    private readonly DataGridView _textGrid;
    private readonly ComboBox _themeCombo = new() { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly PropertyGrid _themeGrid = new() { Dock = DockStyle.Fill, ToolbarVisible = false, HelpVisible = false };
    private readonly DataGridView _colorGrid;
    private readonly ComboBox _presetCombo = new() { Width = 180, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Label _presetStatus = new() { AutoSize = true, Padding = new Padding(8, 8, 0, 0) };
    private SplitContainer? _split;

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
        KeyPreview = true;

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

        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.Add(BuildLayoutTab());
        tabs.TabPages.Add(BuildTextTab());
        tabs.TabPages.Add(BuildThemeTab());

        var presetBar = BuildPresetBar();
        presetBar.Dock = DockStyle.Fill;
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(presetBar, 0, 0);
        root.Controls.Add(tabs, 0, 1);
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
        var save = new Button { Text = "保存预设", AutoSize = true };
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
        var globalSave = new Button { Text = "全局保存", AutoSize = true, Font = new Font(DefaultFont, FontStyle.Bold) };
        globalSave.Click += (_, _) => SaveGlobal();
        var close = new Button { Text = "关闭", AutoSize = true, DialogResult = DialogResult.Cancel };
        var help = new Button { Text = "帮助 / F1", AutoSize = true };
        help.Click += (_, _) => ShowHelp();
        bar.Controls.Add(globalSave);
        bar.Controls.Add(close);
        bar.Controls.Add(help);
        bar.Controls.Add(_presetStatus);
        KeyDown += (_, e) => { if (e.KeyCode == Keys.F1) { e.Handled = true; ShowHelp(); } };
        return bar;
    }

    private void RefreshPresets()
    {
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
        using var dlg = new NameDialog("保存用户预设", "预设名称", "预设 " + DateTime.Now.ToString("MM-dd HH:mm"));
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
            MessageBox.Show(this, "保存预设失败：" + ex.Message, "预设", MessageBoxButtons.OK, MessageBoxIcon.Error);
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

    private TabPage BuildLayoutTab()
    {
        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
        };
        _split = split;
        split.Panel1.Controls.Add(_tree);
        split.Panel2.Controls.Add(_grid);
        var page = new TabPage("布局 / 表达式");
        page.Controls.Add(split);
        _tree.AfterSelect += (_, e) =>
        {
            if (e.Node?.Tag is object obj) _grid.SelectedObject = obj;
        };
        return page;
    }

    private TabPage BuildTextTab()
    {
        var page = new TabPage("文本");
        page.Controls.Add(_textGrid);
        return page;
    }

    private TabPage BuildThemeTab()
    {
        var page = new TabPage("主题");
        var root = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 300 };
        root.Panel1.Controls.Add(_themeGrid);
        root.Panel1.Controls.Add(_themeCombo);
        var colors = new GroupBox { Dock = DockStyle.Fill, Text = "颜色 token" };
        colors.Controls.Add(_colorGrid);
        root.Panel2.Controls.Add(colors);
        page.Controls.Add(root);
        _themeCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_themeCombo.SelectedItem is string id && _set.Theme.Themes.TryGetValue(id, out var tokens))
            {
                _themeGrid.SelectedObject = tokens;
                PopulateColorGrid(tokens);
            }
        };
        return page;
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
        var save = new Button { Text = "全局保存", DialogResult = DialogResult.None, AutoSize = true };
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
            var groupNode = new TreeNode($"大模块 · {groupId}") { Tag = group };
            foreach (var (regionId, region) in group.Regions)
            {
                var regionNode = new TreeNode($"区域 · {regionId}") { Tag = region };
                foreach (var (moduleId, module) in _set.Layout.Modules
                             .Where(p => p.Value.Group == groupId + "." + regionId)
                             .OrderBy(p => p.Key, StringComparer.Ordinal))
                {
                    var moduleNode = new TreeNode($"模块 · {moduleId} [{module.Kind}]") { Tag = module };
                    if (module.Slots.Count > 0)
                    {
                        var slotsNode = new TreeNode("槽位");
                        foreach (var (slotId, slot) in module.Slots)
                            slotsNode.Nodes.Add(new TreeNode($"槽位 · {slotId}") { Tag = slot });
                        moduleNode.Nodes.Add(slotsNode);
                    }
                    foreach (var (elementId, element) in module.Elements)
                    {
                        var elementNode = new TreeNode($"元素 · {elementId}") { Tag = element };
                        foreach (var (slotId, slot) in element.Slots)
                            elementNode.Nodes.Add(new TreeNode($"槽位 · {slotId}") { Tag = slot });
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
            profileRoot.Nodes.Add(new TreeNode($"{profile.Id}  [{string.Join(", ", profile.Match)}]") { Tag = profile });
        root.Nodes.Add(profileRoot);
        _tree.Nodes.Add(root);
        root.Expand();
        _tree.EndUpdate();
        if (root.Nodes.Count > 0)
        {
            _tree.SelectedNode = root.Nodes[0];
            _grid.SelectedObject = root.Nodes[0].Tag;
        }
    }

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
@"【这是什么】
0.6 自定义编辑器：改 HUD 的布局、数据表达式、显示隐藏、文本、字体/颜色和按机型配置档。

【布局 / 表达式】
左侧树：
  大模块 top / middle / bottom
    → 区域 left / center / right
      → 模块（速度带、数据块、俯仰梯…）
        → 元素 / 槽位
选中任意节点，右侧 PropertyGrid 直接改：
  Offset.X / Offset.Y   偏移（HUD 度数，默认 0）
  Scale                 缩放（1 = 原大小）
  Visibility.Expression 显隐表达式，例如 inflight、ny > 1
  Style                 字体/字号/颜色/透明度
  Slots / Elements      展开后逐个槽位改表达式和文本

【表达式】
可用字段：ias / tas / mach / alt / vy / aoa / aos / ny / pitch / bank /
          heading / fuel / fuelFrac / radioAlt / gear / flaps / airbrake /
          vne / turnRate / flightPathAngle / elapsed
可用函数：abs / floor / ceil / sqrt / sign / min / max / clamp / pow /
          round / if / fmt / str / upper / lower / len
示例：
  round(ny, 1)
  fmt(ias, 0) + ' km/h'
  ny > 6 ? 'HIGH' : 'OK'
  'IAS ' + fmt(ias, 0)

【显示 / 隐藏】
Visibility.Expression 为 true 才画；全局隐藏（U 长按、视角、地图等）优先级更高，
表达式不能把 HUD 强行显示出来。

【文本】
“文本”页：hud-text.json 的 key/value。
key 形如 dataBlock.g.label、navFriendly.value，支持全局文本和机型覆盖。
模块/槽位里的 Text 属性也可以写固定文本或表达式。

【主题】
“主题”页：选主题后改字体族、字号（16 = 100%，20 = 125%）、字重、斜体；
下方表格改颜色 token。颜色可写 #RRGGBB 或主题名。

【机型配置档】
树里的“机型配置档”：match 支持精确机型、f_16c*、*；
theme 指定主题；换机型自动匹配。新建配置档按钮可添加。
预设不携带机型分配，只有“全局保存”会连 profiles 一起写回。

【预设 / 全局保存】
预设（不含机型分配）：保存/载入一份布局+文本+主题，适合分享或快速拉取。
全局保存：把三个 JSON（含 profiles）完整写回，是当前机器的完整配置。

【快捷键】
F1：打开本帮助
",
            };
            var close = new Button { Text = "关闭", DialogResult = DialogResult.OK, Dock = DockStyle.Bottom, Height = 36 };
            Controls.Add(text);
            Controls.Add(close);
            AcceptButton = close;
            CancelButton = close;
            Shown += (_, _) => { Activate(); BringToFront(); };
        }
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
        foreach (DataGridViewRow row in _colorGrid.Rows)
        {
            if (row.IsNewRow) continue;
            var name = row.Cells["name"].Value?.ToString()?.Trim();
            if (string.IsNullOrEmpty(name)) continue;
            if (_themeCombo.SelectedItem is not string id || !_set.Theme.Themes.TryGetValue(id, out var tokens)) continue;
            tokens.Colors[name] = row.Cells["value"].Value?.ToString() ?? "";
        }
    }
}
