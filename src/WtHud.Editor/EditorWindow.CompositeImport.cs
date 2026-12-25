// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.IO;
using WtHud.Engine;

namespace WtHud.UI.EditorWpf;

public sealed partial class EditorWindow
{
    private CompositeMergePlan? BuildCompositeImportPlan(Window owner, string dataDir, HudCompositeFile incoming)
    {
        var local = HudCompositeStore.Load(dataDir);
        var conflicts = HudCompositeMerge.Analyze(local, incoming);
        var resolutions = new Dictionary<string, CompositeResolution>(StringComparer.OrdinalIgnoreCase);
        if (conflicts.Count > 0)
        {
            var chosen = PromptCompositeResolutions(owner, conflicts);
            if (chosen is null) return null;
            foreach (var pair in chosen) resolutions[pair.Key] = pair.Value;
        }
        return HudCompositeMerge.Build(local, incoming, resolutions);
    }

    private Dictionary<string, CompositeResolution>? PromptCompositeResolutions(Window owner, List<CompositeConflict> conflicts)
    {
        var window = new Window
        {
            Owner = owner, Title = "组合图元冲突", Width = 760,
            Height = Math.Min(660, 250 + conflicts.Count * 86),
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = EditorUi.Background,
            ResizeMode = ResizeMode.CanResizeWithGrip,
        };
        var panel = new StackPanel { Margin = new Thickness(18) };
        panel.Children.Add(new TextBlock
        {
            Text = "导入包/文件夹里的用户组合图元与本机同名定义内容不同。请选择每个冲突的处理方式：\n" +
                   "• 重命名包内定义再导入：保留本地，包内定义换新 id，并同步改写包内布局/单位里的引用（推荐）\n" +
                   "• 保留本地定义：不导入包内该定义；包内布局仍引用旧 id（将使用本地定义）\n" +
                   "• 使用包内定义：用包内版本替换本机同名用户定义",
            TextWrapping = TextWrapping.Wrap, Foreground = EditorUi.Muted, FontSize = 12, Margin = new Thickness(0, 0, 0, 12),
        });
        var rows = new List<(CompositeConflict Conflict, ComboBox Box)>();
        foreach (var c in conflicts)
        {
            var border = new Border
            {
                Background = EditorUi.Panel, BorderBrush = EditorUi.Border, BorderThickness = new Thickness(1),
                Padding = new Thickness(10), Margin = new Thickness(0, 0, 0, 8), CornerRadius = new CornerRadius(4),
            };
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = $"{c.Name}   {c.Id}", Foreground = EditorUi.Text, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap,
            });
            sp.Children.Add(new TextBlock
            {
                Text = $"本地 v{c.LocalVersion}（{c.LocalSummary}）  ↔  包内 v{c.IncomingVersion}（{c.IncomingSummary}）",
                Foreground = EditorUi.Muted, FontSize = 12, Margin = new Thickness(0, 3, 0, 6), TextWrapping = TextWrapping.Wrap,
            });
            var box = new ComboBox
            {
                Background = EditorUi.Input, Foreground = EditorUi.Text, BorderBrush = EditorUi.Border,
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            box.Items.Add("重命名包内定义再导入（推荐）");
            box.Items.Add("保留本地定义");
            box.Items.Add("使用包内定义（替换本机同名）");
            box.SelectedIndex = 0;
            sp.Children.Add(box);
            border.Child = sp;
            panel.Children.Add(border);
            rows.Add((c, box));
        }
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        var ok = new Button
        {
            Content = "继续导入", Padding = new Thickness(14, 6, 14, 6), Background = EditorUi.Accent,
            Foreground = EditorUi.Background, BorderBrush = EditorUi.Border, Margin = new Thickness(0, 0, 8, 0),
        };
        var cancel = new Button
        {
            Content = "取消导入", Padding = new Thickness(14, 6, 14, 6), Background = EditorUi.Panel,
            Foreground = EditorUi.Text, BorderBrush = EditorUi.Border,
        };
        Dictionary<string, CompositeResolution>? result = null;
        ok.Click += (_, _) =>
        {
            result = new Dictionary<string, CompositeResolution>(StringComparer.OrdinalIgnoreCase);
            foreach (var (conflict, box) in rows)
                result[conflict.Id] = box.SelectedIndex switch
                {
                    0 => CompositeResolution.RenameIncoming,
                    1 => CompositeResolution.KeepLocal,
                    _ => CompositeResolution.UseIncoming,
                };
            window.Close();
        };
        cancel.Click += (_, _) => { result = null; window.Close(); };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        panel.Children.Add(buttons);
        window.Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = panel };
        window.ShowDialog();
        return result;
    }

    private void ApplyImportFolderWithComposites(string folder, string? color, string dataDir)
    {
        var owner = Window.GetWindow(this) ?? this;
        HudCompositeFile incoming;
        try { incoming = HudCompositeStore.Load(folder); }
        catch { FinishImport(OfficialStyleApplier.ImportFolder(folder, dataDir, color, "import")); return; }
        var hasLayout = Directory.EnumerateFiles(folder, "*", SearchOption.TopDirectoryOnly).Any(f =>
        {
            var n = Path.GetFileName(f).ToLowerInvariant();
            return n.EndsWith(".hudlayout") || n == "hud-layout.json" || n.EndsWith(".wthud-layout.json");
        });
        if (incoming.Composites.Count == 0 || !hasLayout)
        {
            FinishImport(OfficialStyleApplier.ImportFolder(folder, dataDir, color, "import"));
            return;
        }
        var plan = BuildCompositeImportPlan(owner, dataDir, incoming);
        if (plan is null) return;
        string? staged = null;
        try
        {
            var actual = folder;
            if (plan.RenameMap.Count > 0)
            {
                staged = Path.Combine(Path.GetTempPath(), "wthud-import-merge-" + Guid.NewGuid().ToString("N"));
                HudCompositeMerge.CopyFolderRewritten(folder, staged, plan.RenameMap);
                actual = staged;
            }
            var result = OfficialStyleApplier.ImportFolder(actual, dataDir, color, "import");
            if (result.Ok && plan.Merged.Composites.Count > 0) HudCompositeStore.Save(dataDir, plan.Merged);
            FinishImport(result);
        }
        finally
        {
            if (staged is not null) try { Directory.Delete(staged, true); } catch { }
        }
    }

    private void ApplyImportPackageWithComposites(string path, string dataDir)
    {
        var owner = Window.GetWindow(this) ?? this;
        HudProject project;
        HudCompositeFile incoming;
        try
        {
            project = HudProjectStore.LoadPackage(path);
            incoming = project.ExtraFiles.TryGetValue(HudCompositeStore.FileName, out var raw) && !string.IsNullOrWhiteSpace(raw)
                ? (HudCompositeFile.FromJson(raw) ?? new HudCompositeFile()) : new HudCompositeFile();
        }
        catch
        {
            FinishImport(OfficialStyleApplier.ImportPackage(path, dataDir));
            return;
        }
        if (incoming.Composites.Count == 0)
        {
            FinishImport(OfficialStyleApplier.ImportPackage(path, dataDir));
            return;
        }
        var plan = BuildCompositeImportPlan(owner, dataDir, incoming);
        if (plan is null) return;
        string? temp = null;
        try
        {
            var actual = path;
            if (plan.RenameMap.Count > 0 || plan.IncomingKept.Count != incoming.Composites.Count(d => !d.IsOfficial))
            {
                var stagedProject = HudCompositeMerge.RewriteProject(project, plan.RenameMap);
                stagedProject.ExtraFiles[HudCompositeStore.FileName] =
                    new HudCompositeFile { SchemaVersion = incoming.SchemaVersion, Composites = plan.IncomingKept }.ToJson();
                temp = Path.Combine(Path.GetTempPath(), "wthud-import-merge-" + Guid.NewGuid().ToString("N") + ".wthudpkg");
                HudProjectStore.SavePackage(stagedProject, temp);
                actual = temp;
            }
            var result = OfficialStyleApplier.ImportPackage(actual, dataDir);
            if (result.Ok && plan.Merged.Composites.Count > 0) HudCompositeStore.Save(dataDir, plan.Merged);
            FinishImport(result);
        }
        finally
        {
            if (temp is not null) try { File.Delete(temp); } catch { }
        }
    }
}
