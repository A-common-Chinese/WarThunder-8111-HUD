// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;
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
    private static string? _pendingNotice;
    private static string _currentVersion = "0.0.0";
    private static Icon? _badgeIcon;
    private const string UpdateTooltip = "WtHud — 有更新";

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    /// <summary>Redraw the tray icon with a small red notification dot at the top-right and set the
    /// hover text to "有更新" (keeps the normal icon/tooltip when no update is offered).</summary>
    private static void ApplyUpdateBadge()
    {
        try
        {
            if (_tray is null) return;
            int size = Math.Max(16, SystemInformation.SmallIconSize.Width);
            using var baseIcon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? SystemIcons.Application;
            using var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = System.Drawing.Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                g.DrawIcon(baseIcon, new Rectangle(0, 0, size, size));
                float r = Math.Max(3.0f, size * 0.25f);
                float cx = size - r - 0.5f, cy = r + 0.5f;
                using var white = new SolidBrush(Color.White);
                g.FillEllipse(white, cx - r - 1.0f, cy - r - 1.0f, (r + 1.0f) * 2, (r + 1.0f) * 2);
                using var red = new SolidBrush(Color.FromArgb(235, 40, 40));
                g.FillEllipse(red, cx - r, cy - r, r * 2, r * 2);
            }
            IntPtr h = bmp.GetHicon();
            Icon? built;
            try { using var tmp = Icon.FromHandle(h); built = (Icon)tmp.Clone(); }
            finally { DestroyIcon(h); }
            var old = _badgeIcon;
            _badgeIcon = built;
            _tray.Icon = built;
            _tray.Text = UpdateTooltip;
            try { old?.Dispose(); } catch { }
            Log.Info("tray update badge applied: red dot + tooltip 有更新");
        }
        catch (Exception ex)
        {
            try { if (_tray is not null) _tray.Text = UpdateTooltip; } catch { }
            Log.Warn("tray update badge failed (tooltip only)", ("error", ex.Message));
        }
    }

    /// <summary>One-shot in-HUD update reminder text set by a successful check (read by the overlay loop).
    /// Tray balloons are often suppressed by Windows when a fullscreen game is active; showing the
    /// notice inside the HUD guarantees the user actually sees that an update is available.</summary>
    public static string? TakePendingNotice()
    {
        var n = _pendingNotice;
        _pendingNotice = null;
        return n;
    }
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
            {
                Log.Warn("update check failed: " + result.Error);
                _tray.ShowBalloonTip(4000, "WtHud 更新", result.Error, ToolTipIcon.Warning);
            }
            return;
        }
        if (string.Equals(_cfg?.UpdateSkippedVersion, result.Manifest.Version, StringComparison.OrdinalIgnoreCase))
            return;
        _pending = result;
        var ver = result.Manifest.Version;
        Log.Info($"update available: {ver} (current {_currentVersion}, portable={AppPaths.IsPortable})");
        _pendingNotice = AppPaths.IsPortable
            ? $"WtHud {ver} 可用 · 便携版请前往发布页下载新 zip"
            : $"WtHud {ver} 可用 · 点击托盘图标更新";
        _tray.ShowBalloonTip(10000, $"WtHud {ver} 可用",
            AppPaths.IsPortable ? "便携版请前往发布页下载新 zip。点击查看。" : "点击更新，或右键托盘查看。",
            ToolTipIcon.Info);
        ApplyUpdateBadge();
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
