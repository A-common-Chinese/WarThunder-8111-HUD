// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Diagnostics;
using System.Reflection;
using System.Windows.Forms;
using WtHud.Customization;
using WtHud.Hud;
using WtHud.Update;

namespace WtHud;

/// <summary>托盘更新提示。检查在后台进行，不阻塞 HUD。</summary>
internal static class UpdateTray
{
    private static NotifyIcon? _tray;
    private static UpdateCheckResult? _pending;
    private static string _currentVersion = "0.0.0";
    private static HudConfig? _cfg;
    private static Action? _toggleHud;
    private static Action? _openSettings;
    private static Action? _exitHud;

    public static void SetActions(Action toggleHud, Action exitHud, Action? openSettings = null)
    {
        _toggleHud = toggleHud;
        _exitHud = exitHud;
        _openSettings = openSettings;
    }

    public static void Start(HudConfig cfg)
    {
        if (_tray is not null) return;
        _cfg = cfg;
        _currentVersion = typeof(Program).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? "0.0.0";

        try
        {
            _tray = new NotifyIcon
            {
                Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? SystemIcons.Application,
                Text = "WtHud",
                Visible = true,
            };
            var menu = new ContextMenuStrip();
            menu.Items.Add("显示 / 隐藏 HUD", null, (_, _) => _toggleHud?.Invoke());
            menu.Items.Add("打开设置面板", null, (_, _) => _openSettings?.Invoke());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("检查更新", null, (_, _) => _ = CheckAsync(true));
            menu.Items.Add("打开发布页", null, (_, _) => OpenReleases());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出 WtHud", null, (_, _) => _exitHud?.Invoke());
            _tray.ContextMenuStrip = menu;
            _tray.BalloonTipClicked += (_, _) => PromptUpdate();
        }
        catch
        {
            _tray = null;
        }

        if (cfg.UpdateCheckOnStartup) _ = CheckAsync(false);
    }

    private static async Task CheckAsync(bool manual)
    {
        if (_tray is null) return;
        var manifestUrl = Environment.GetEnvironmentVariable("WTHUD_UPDATE_MANIFEST_URL");
        if (string.IsNullOrWhiteSpace(manifestUrl))
            manifestUrl = "https://github.com/A-common-Chinese/WarThunder-8111-HUD/releases/latest/download/update-manifest.json";
        var result = await UpdateChecker.CheckAsync(_currentVersion, new[] { manifestUrl });
        if (!result.UpdateAvailable || result.Manifest is null)
        {
            if (manual && result.Error is not null)
                _tray.ShowBalloonTip(4000, "WtHud 更新", result.Error, ToolTipIcon.Warning);
            return;
        }
        if (string.Equals(_cfg?.UpdateSkippedVersion, result.Manifest.Version, StringComparison.OrdinalIgnoreCase))
            return;
        _pending = result;
        _tray.ShowBalloonTip(10000, $"WtHud {result.Manifest.Version} 可用",
            AppPaths.IsPortable ? "便携版请前往发布页下载新 zip。点击查看。" : "点击更新，或右键托盘查看。",
            ToolTipIcon.Info);
    }

    private static void PromptUpdate()
    {
        var result = _pending;
        if (result?.Manifest is null) return;
        if (AppPaths.IsPortable)
        {
            OpenReleases();
            return;
        }
        var answer = MessageBox.Show(
            $"当前版本：{_currentVersion}\n新版本：{result.Manifest.Version}\n\n" +
            "现在下载并安装更新？",
            "WtHud 更新", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer != DialogResult.Yes) return;

        try
        {
            var updater = Path.Combine(AppContext.BaseDirectory, "WtHud.Updater.exe");
            if (!File.Exists(updater))
            {
                MessageBox.Show("未找到 WtHud.Updater.exe，请重新安装。", "WtHud 更新",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            var app = Path.Combine(AppContext.BaseDirectory, "WtHud.exe");
            var args = $"--manifest \"{result.Source}\" --wait-pid {Environment.ProcessId} --restart \"{app}\"";
            Process.Start(new ProcessStartInfo { FileName = updater, Arguments = args, UseShellExecute = true });
            _tray?.Dispose();
            Environment.Exit(0);
        }
        catch (Exception ex)
        {
            MessageBox.Show("无法启动更新器：" + ex.Message, "WtHud 更新",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static void OpenReleases() =>
        Process.Start(new ProcessStartInfo
        {
            FileName = "https://github.com/A-common-Chinese/WarThunder-8111-HUD/releases",
            UseShellExecute = true,
        });
}
