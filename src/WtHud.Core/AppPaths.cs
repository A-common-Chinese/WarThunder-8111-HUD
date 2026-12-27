// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

namespace WtHud;

/// <summary>
/// 标准安装结构：
/// 程序目录只放 exe/dll/docs；用户数据默认写 %LocalAppData%\WtHud。
/// 带 portable.flag 的目录视为便携/测试版，数据放在程序目录的 data\ 下。
/// </summary>
public static class AppPaths
{
    public static string BaseDirectory => AppContext.BaseDirectory;

    public static bool IsPortable => File.Exists(Path.Combine(BaseDirectory, "portable.flag"));

    public static string DataDirectory
    {
        get
        {
            var env = Environment.GetEnvironmentVariable("WTHUD_DATA_DIR");
            if (!string.IsNullOrWhiteSpace(env)) return env;
            if (File.Exists(Path.Combine(BaseDirectory, "portable.flag")))
                return Path.Combine(BaseDirectory, "data");
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WtHud");
        }
    }

    public static void EnsureInitialized()
    {
        var data = DataDirectory;
        Directory.CreateDirectory(data);

        // 首次从安装目录/旧版本复制默认数据，之后只读写 DataDirectory。
        // A 1.0 project (layout/modules/color) must not be polluted with the legacy split files;
        // only seed those when the data directory is still a legacy-only package.
        var newProject = WtHud.Engine.HudProjectStore.IsNewPackage(data);
        foreach (var name in new[]
                 {
                     "hud-config.json", "hud-layout.json", "hud-text.json",
                     "hud-theme.json", "hud-color.json", "airframes.json", "help-desc.json",
                     "mfd-pages.json", "mfd-catalog.json",
                 })
        {
            if (newProject && name is "hud-layout.json" or "hud-text.json" or "hud-theme.json" or "hud-color.json")
                continue;
            var source = Path.Combine(BaseDirectory, name);
            var target = Path.Combine(data, name);
            if (!File.Exists(target) && File.Exists(source))
            {
                try { File.Copy(source, target); } catch { }
            }
        }
        foreach (var folder in new[] { "presets", "configs", "docs" })
        {
            var source = Path.Combine(BaseDirectory, folder);
            var target = Path.Combine(data, folder);
            if (!Directory.Exists(source)) continue;
            try
            {
                foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
                {
                    var relative = Path.GetRelativePath(source, file);
                    var destination = Path.Combine(target, relative);
                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                    if (!File.Exists(destination)) File.Copy(file, destination);
                }
            }
            catch { }
        }
    }
}
