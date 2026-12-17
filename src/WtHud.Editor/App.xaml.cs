// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

namespace WtHud.Editor;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(System.Windows.StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            var args = Environment.GetCommandLineArgs();
            WtHud.AppPaths.EnsureInitialized();
            var dir = WtHud.AppPaths.DataDirectory;
            string? applyStyle = null;
            for (var i = 1; i < args.Length; i++)
            {
                if (string.Equals(args[i], "--dir", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    dir = args[++i];
                else if (string.Equals(args[i], "--apply-style", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    applyStyle = args[++i];
            }
            if (!string.IsNullOrWhiteSpace(applyStyle))
            {
                // Headless official-style switch; used by tests and scripts. No window is opened.
                var result = WtHud.UI.EditorWpf.OfficialStyleApplier.Apply(applyStyle, dir);
                Console.WriteLine(result.Ok
                    ? "style applied: " + result.StyleTitle + " -> " + dir + " (backup " + result.BackupDirectory + ")"
                    : "style failed: " + result.Message);
                Shutdown(result.Ok ? 0 : 1);
                return;
            }

            var set = WtHud.Engine.HudProjectBridge.LoadEditorSet(dir, WtHud.Hud.HudConfig.Load());
            var window = new WtHud.UI.EditorWpf.EditorWindow(set);
            MainWindow = window;
            window.Show();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show("编辑器启动失败：\n" + ex.Message,
                "WtHud 自定义编辑器", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            Shutdown(1);
        }
    }
}
