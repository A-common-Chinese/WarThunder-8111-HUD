// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Diagnostics;
using System.Windows.Forms;
using WtHud.Update;

namespace WtHud.Updater;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var manifestUrl = Arg(args, "--manifest");
        var waitPid = int.TryParse(Arg(args, "--wait-pid"), out var pid) ? pid : 0;
        var restart = Arg(args, "--restart");
        if (string.IsNullOrWhiteSpace(manifestUrl)) return Fail("缺少 --manifest");

        if (waitPid > 0)
        {
            try
            {
                using var old = Process.GetProcessById(waitPid);
                if (!old.WaitForExit(60000)) return Fail("等待旧进程退出超时");
            }
            catch (ArgumentException) { }
        }

        string? setup;
        try { setup = DownloadAsync(manifestUrl); }
        catch (Exception ex) { return Fail("下载更新失败：" + ex.Message); }
        if (setup is null) return Fail("下载更新失败");

        try
        {
            var info = new ProcessStartInfo
            {
                FileName = setup,
                Arguments = "/SILENT /CLOSEAPPLICATIONS /NORESTART",
                UseShellExecute = true,
            };
            using var process = Process.Start(info);
            if (process is null) return Fail("无法启动安装器");
            process.WaitForExit();
            if (process.ExitCode != 0) return Fail("安装器返回错误：" + process.ExitCode);
        }
        catch (Exception ex)
        {
            return Fail("安装失败：" + ex.Message);
        }

        if (!string.IsNullOrWhiteSpace(restart) && File.Exists(restart))
        {
            try { Process.Start(new ProcessStartInfo { FileName = restart, UseShellExecute = true }); }
            catch { }
        }
        return 0;
    }

    private static string? DownloadAsync(string manifestUrl)
    {
        try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "wthud-updater.log"), DateTime.Now + " start " + manifestUrl + "\r\n"); } catch { }
        var tcs = new TaskCompletionSource<string?>();
        var form = new Form
        {
            Text = "WtHud 更新",
            Width = 420,
            Height = 130,
            StartPosition = FormStartPosition.CenterScreen,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
        };
        var label = new Label { Text = "正在检查更新…", Left = 20, Top = 16, Width = 370 };
        var progress = new ProgressBar { Left = 20, Top = 45, Width = 370, Height = 22, Maximum = 100 };
        form.Controls.Add(label);
        form.Controls.Add(progress);
        form.Shown += async (_, _) =>
        {
            try
            {
                var check = await UpdateChecker.CheckAsync("0.0.0", new[] { manifestUrl });
                try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "wthud-updater.log"), DateTime.Now + " check=" + (check.Error ?? "ok") + " version=" + (check.Manifest?.Version ?? "?") + "\r\n"); } catch { }
                if (check.Manifest is null)
                {
                    tcs.TrySetException(new InvalidOperationException(check.Error ?? "更新清单无效"));
                    form.Close();
                    return;
                }
                label.Text = "正在下载 WtHud " + check.Manifest.Version + "…";
                var directory = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "WtHud", "updates", check.Manifest.Version);
                var reporter = new Progress<double>(v => progress.Value = (int)(v * 100));
                var setup = await UpdateChecker.DownloadInstallerAsync(check.Manifest, directory, reporter);
                tcs.TrySetResult(setup);
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }
            finally
            {
                form.Close();
            }
        };
        Application.Run(form);
        return tcs.Task.GetAwaiter().GetResult();
    }

    private static string? Arg(string[] args, string name)
    {
        for (var i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                return args[i + 1];
        return null;
    }

    private static int Fail(string message)
    {
        try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "wthud-updater.log"), DateTime.Now + " " + message + "\r\n"); } catch { }
        MessageBox.Show(message, "WtHud 更新失败",
            MessageBoxButtons.OK, MessageBoxIcon.Error);
        return 1;
    }
}
