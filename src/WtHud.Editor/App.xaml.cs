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
            for (var i = 1; i < args.Length - 1; i++)
                if (string.Equals(args[i], "--dir", StringComparison.OrdinalIgnoreCase))
                    dir = args[i + 1];

            var set = WtHud.Customization.HudCustomizationLoader.Load(
                dir, WtHud.Hud.HudConfig.Load(), createIfMissing: true);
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
