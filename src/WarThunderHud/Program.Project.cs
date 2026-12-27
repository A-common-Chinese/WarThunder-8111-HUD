// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using System.Text.Json;
using WtHud.Customization;
using WtHud.Engine;

namespace WtHud;

public static partial class Program
{
    /// <summary>Convert an old package (or re-save a new one) into the three-file project format.</summary>
    private static int ProjectConvert(string[] args)
    {
        var source = args.Length > 1 ? args[1] : WtHud.AppPaths.DataDirectory;
        var target = args.Length > 2 ? args[2] : source;
        if (!Directory.Exists(source))
        {
            Console.Error.WriteLine("project directory not found: " + source);
            return 2;
        }
        var isNew = HudProjectStore.IsNewPackage(source);
        HudProject project;
        if (isNew)
        {
            project = HudProjectStore.Load(source, persistConverted: false);
            project = new HudProject
            {
                Layout = project.Layout, Modules = project.Modules, Color = project.Color,
                Warnings = project.Warnings, MissingModules = project.MissingModules,
                Directory = target, ConvertedFromLegacy = false,
            };
            HudProjectStore.Save(project, target);
        }
        else
        {
            // Convert into an isolated output directory: never mutate the source package here.
            var work = target;
            if (string.Equals(Path.GetFullPath(source), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase))
            {
                project = HudProjectStore.Load(source, persistConverted: true);
            }
            else
            {
                Directory.CreateDirectory(work);
                foreach (var name in new[] { "hud-layout.json", "hud-theme.json", "hud-text.json", "hud-color.json" })
                {
                    var path = Path.Combine(source, name);
                    if (File.Exists(path)) File.Copy(path, Path.Combine(work, name), overwrite: true);
                }
                project = HudProjectStore.Load(work, persistConverted: true);
            }
        }
        Console.WriteLine($"converted={project.ConvertedFromLegacy}  placements={project.Layout.Placements.Count}  modules={project.Modules.Modules.Count}  missing={project.MissingModules.Count}");
        foreach (var warning in project.Warnings) Console.WriteLine("  warn: " + warning);
        var errors = HudProjectStore.Validate(project);
        foreach (var error in errors) Console.Error.WriteLine("  error: " + error);
        return errors.Count == 0 ? 0 : 3;
    }

    private static int ProjectPack(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("usage: WtHud.exe projectpack <out.wthudpkg> [dataDir]");
            return 2;
        }
        var outPath = args[1];
        if (!outPath.EndsWith(HudProjectFiles.PackageExtension, StringComparison.OrdinalIgnoreCase))
            outPath += HudProjectFiles.PackageExtension;
        var dir = args.Length > 2 ? args[2] : WtHud.AppPaths.DataDirectory;
        var project = HudProjectStore.Load(dir, persistConverted: false);
        foreach (var warning in project.Warnings) Console.WriteLine("warn: " + warning);
        var errors = HudProjectStore.Validate(project);
        foreach (var error in errors) Console.Error.WriteLine("error: " + error);
        if (errors.Count > 0) return 3;
        HudProjectStore.SavePackage(project, outPath);
        Console.WriteLine($"packed {project.Layout.Placements.Count} placements / {project.Modules.Modules.Count} modules / {project.Modules.Texts.Count} texts -> {outPath}");
        return 0;
    }

    private static int ProjectUnpack(string[] args)
    {
        if (args.Length < 2 || !File.Exists(args[1]))
        {
            Console.Error.WriteLine("usage: WtHud.exe projectunpack <in.wthudpkg> [outDir]");
            return 2;
        }
        var outDir = args.Length > 2 ? args[2] : Path.GetDirectoryName(Path.GetFullPath(args[1]))!;
        var project = HudProjectStore.LoadPackage(args[1]);
        foreach (var warning in project.Warnings) Console.WriteLine("warn: " + warning);
        var errors = HudProjectStore.Validate(project);
        foreach (var error in errors) Console.Error.WriteLine("error: " + error);
        if (errors.Count > 0) return 3;
        Directory.CreateDirectory(outDir);
        HudProjectStore.Save(project, outDir);
        Console.WriteLine($"unpacked -> {outDir}  ({HudProjectFiles.LayoutFileName} / {HudProjectFiles.ModulesFileName} / {HudProjectFiles.ColorFileName})");
        return 0;
    }

    private static int ProjectValidate(string[] args)
    {
        var dir = args.Length > 1 ? args[1] : WtHud.AppPaths.DataDirectory;
        var project = HudProjectStore.Load(dir, persistConverted: false);
        foreach (var warning in project.Warnings) Console.WriteLine("warn: " + warning);
        var errors = HudProjectStore.Validate(project);
        foreach (var error in errors) Console.Error.WriteLine("error: " + error);
        Console.WriteLine($"project: placements={project.Layout.Placements.Count} modules={project.Modules.Modules.Count} missing={project.MissingModules.Count} errors={errors.Count}");
        return errors.Count == 0 ? 0 : 3;
    }


}
