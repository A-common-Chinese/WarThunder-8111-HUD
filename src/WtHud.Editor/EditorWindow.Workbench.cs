// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace WtHud.UI.EditorWpf;

/// <summary>
/// Single-window workbench pieces: 3-pane shell, HUD preview via the runtime preview command,
/// and the bottom validation/problem panel.
/// </summary>
public sealed partial class EditorWindow
{
    private readonly ObservableCollection<string> _problems = new();

    private void InitWorkbench()
    {
        ProblemsList.ItemsSource = _problems;
        Loaded += (_, _) =>
        {
            if (PreviewImage.Source is null) RefreshPreview();
        };
    }

    private void SetProblems(IEnumerable<string> messages)
    {
        _problems.Clear();
        foreach (var message in messages)
            if (!string.IsNullOrWhiteSpace(message)) _problems.Add(message);
    }

    private void OnWorkspaceTabChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.Source, WorkspaceTabs) || InspectorPanel is null) return;
        var runtime = WorkspaceTabs.SelectedIndex == 1;
        if (runtime) EnsureRuntimeSettingsHost();
        // Runtime settings bring their own page list + form; give the workspace the full width.
        InspectorPanel.Visibility = runtime ? Visibility.Collapsed : Visibility.Visible;
        InspectorSplitter.Visibility = runtime ? Visibility.Collapsed : Visibility.Visible;
        InspectorColumn.Width = runtime ? new GridLength(0) : new GridLength(320);
        InspectorColumn.MinWidth = runtime ? 0 : 260;
        InspectorColumn.MaxWidth = runtime ? 0 : 520;
    }

    private void OnRefreshPreview(object sender, RoutedEventArgs e) => RefreshPreview();

    private void OnValidate(object sender, RoutedEventArgs e)
    {
        var errors = new List<string>();
        try
        {
            errors.AddRange(WtHud.Customization.HudLayoutValidator.Validate(_set.Layout));
        }
        catch (Exception ex)
        {
            errors.Add("布局校验异常：" + ex.Message);
        }
        SetProblems(errors);
        StatusText.Text = errors.Count == 0
            ? "校验通过：布局无错误"
            : $"校验发现 {errors.Count} 个问题，见底部问题面板";
    }

    private void RefreshPreview()
    {
        var exe = FindRuntimeExe();
        if (exe is null)
        {
            PreviewPlaceholder.Text = "未找到 WtHud.exe，无法生成预览。\n发布目录应与编辑器放在同一文件夹；开发环境请先构建 WarThunderHud。";
            PreviewPlaceholder.Visibility = Visibility.Visible;
            SetProblems(new[] { "预览不可用：未找到 WtHud.exe" });
            return;
        }

        var png = Path.Combine(Path.GetTempPath(), "wthud-editor-preview-" + Guid.NewGuid().ToString("N") + ".png");
        try
        {
            PreviewPlaceholder.Text = "正在生成预览…";
            PreviewPlaceholder.Visibility = Visibility.Visible;
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(exe) ?? AppContext.BaseDirectory,
            };
            psi.ArgumentList.Add("preview");
            psi.ArgumentList.Add(png);
            psi.ArgumentList.Add("1280");
            psi.ArgumentList.Add("720");
            psi.Environment["WTHUD_DATA_DIR"] = WtHud.AppPaths.DataDirectory;
            using var process = Process.Start(psi);
            if (process is null)
            {
                SetProblems(new[] { "预览失败：无法启动 WtHud.exe" });
                return;
            }
            var stdout = process.StandardOutput.ReadToEnd();
            var stderr = process.StandardError.ReadToEnd();
            if (!process.WaitForExit(15000))
            {
                try { process.Kill(true); } catch { }
                PreviewPlaceholder.Text = "预览超时（15 秒）";
                SetProblems(new[] { "预览失败：WtHud.exe preview 超时" });
                return;
            }
            if (process.ExitCode != 0 || !File.Exists(png))
            {
                var detail = string.IsNullOrWhiteSpace(stderr) ? stdout : stderr;
                PreviewPlaceholder.Text = "预览失败：" + detail.Trim();
                SetProblems(new[] { "预览失败：" + detail.Trim() });
                return;
            }
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.UriSource = new Uri(png);
            bitmap.EndInit();
            bitmap.Freeze();
            PreviewImage.Source = bitmap;
            PreviewPlaceholder.Visibility = Visibility.Collapsed;
            SetProblems(Array.Empty<string>());
            StatusText.Text = "预览已刷新（基于已保存配置）";
        }
        catch (Exception ex)
        {
            PreviewPlaceholder.Text = "预览失败：" + ex.Message;
            PreviewPlaceholder.Visibility = Visibility.Visible;
            SetProblems(new[] { "预览异常：" + ex.Message });
        }
        finally
        {
            try { if (File.Exists(png)) File.Delete(png); } catch { }
        }
    }

    private static string? FindRuntimeExe()
    {
        var baseDir = AppContext.BaseDirectory;
        var candidates = new[]
        {
            Path.Combine(baseDir, "WtHud.exe"),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "WarThunderHud", "bin", "Release", "net8.0-windows", "WtHud.exe")),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "WarThunderHud", "bin", "Debug", "net8.0-windows", "WtHud.exe")),
        };
        return candidates.FirstOrDefault(File.Exists);
    }
}
