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
            string? importLayout = null;
            string? importColor = null;
            string? importPackage = null;
            string? restoreBackup = null;
            for (var i = 1; i < args.Length; i++)
            {
                if (string.Equals(args[i], "--dir", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    dir = args[++i];
                else if (string.Equals(args[i], "--apply-style", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    applyStyle = args[++i];
                else if (string.Equals(args[i], "--import-layout", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    importLayout = args[++i];
                else if (string.Equals(args[i], "--import-color", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    importColor = args[++i];
                else if (string.Equals(args[i], "--import-package", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    importPackage = args[++i];
                else if (string.Equals(args[i], "--restore-backup", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    restoreBackup = args[++i];
            }
            if (!string.IsNullOrWhiteSpace(restoreBackup))
            {
                try
                {
                    var pre = WtHud.UI.EditorWpf.OfficialStyleApplier.RestoreBackup(restoreBackup, dir);
                    Console.WriteLine("backup restored: " + restoreBackup + " -> " + dir + " (pre-restore backup " + pre + ")");
                    Shutdown(0);
                }
                catch (Exception ex)
                {
                    Console.WriteLine("restore failed: " + ex.Message);
                    Shutdown(1);
                }
                return;
            }
            if (!string.IsNullOrWhiteSpace(importPackage))
            {
                var result = WtHud.UI.EditorWpf.CompositeImportService.ImportPackage(importPackage, dir, prompt: null);
                Console.WriteLine(result.Ok
                    ? "package imported: " + result.Message + " -> " + dir + " (backup " + result.BackupDirectory + ")"
                    : "package import failed: " + result.Message);
                Shutdown(result.Ok ? 0 : 1);
                return;
            }
            if (!string.IsNullOrWhiteSpace(importColor))
            {
                var result = WtHud.UI.EditorWpf.OfficialStyleApplier.ImportColorFile(importColor, dir);
                Console.WriteLine(result.Ok
                    ? "color imported: " + result.Message + " -> " + dir + " (backup " + result.BackupDirectory + ")"
                    : "color import failed: " + result.Message);
                Shutdown(result.Ok ? 0 : 1);
                return;
            }
            if (!string.IsNullOrWhiteSpace(importLayout))
            {
                var result = WtHud.UI.EditorWpf.CompositeImportService.ImportFolder(importLayout, dir, null, "import", false, prompt: null);
                Console.WriteLine(result.Ok
                    ? "layout imported: " + result.Message + " -> " + dir + " (backup " + result.BackupDirectory + ")"
                    : "layout import failed: " + result.Message);
                Shutdown(result.Ok ? 0 : 1);
                return;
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
