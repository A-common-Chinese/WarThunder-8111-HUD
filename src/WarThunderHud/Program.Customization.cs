// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Customization;
using WtHud.Hud;
using WtHud.Telemetry;
using System.Windows.Forms;
using System.Diagnostics;

namespace WtHud;

public static partial class Program
{
    /// <summary>当前进程使用的 0.6 自定义配置；MFD 编辑器保存后原地替换。</summary>
    internal static HudCustomizationSet? CurrentCustomization { get; private set; }
    /// <summary>1.0 工程（项目模式）的当前快照；编辑器导入/保存后由 ReloadCustomization 热替换。</summary>
    private static volatile WtHud.Engine.HudProject? liveProject;
    private static long _customizationVersion;
    /// <summary>每次成功热重载递增，用于让 FrameKey 失效、重建画布。</summary>
    internal static long CustomizationVersion => System.Threading.Volatile.Read(ref _customizationVersion);
    private static bool _customizationEditorOpen;

    internal static void ReloadCustomization(HudConfig cfg, string? vehicle = null)
    {
        // A 1.0 project must never be reloaded through the legacy loader: that would seed
        // hud-layout.json / hud-text.json / hud-theme.json back into the project directory.
        if (WtHud.Engine.HudProjectStore.IsNewPackage(WtHud.AppPaths.DataDirectory))
        {
            var project = WtHud.Engine.HudProjectStore.Load(WtHud.AppPaths.DataDirectory, persistConverted: false);
            CurrentCustomization = WtHud.Engine.HudProjectBridge.ToLegacySet(
                project, WtHud.AppPaths.DataDirectory);
            CurrentCustomization.EffectiveLayout = CurrentCustomization.BuildEffectiveLayout(null);
            foreach (var warning in project.Warnings) Log.Warn("项目布局：" + warning);
            foreach (var warning in CurrentCustomization.Warnings) Log.Warn("自定义配置：" + warning);
            // The renderer switches to HudProjectRenderer whenever liveProject is non-null.
            // Without replacing this startup snapshot, a legacy -> 1.0 import would keep drawing
            // the old engine prims and then overlay the reloaded project on top (old+new overlap).
            liveProject = project;
            System.Threading.Interlocked.Increment(ref _customizationVersion);
            Log.Info("1.0 项目布局已热重载",
                ("placements", project.Layout.Placements.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                ("modules", project.Modules.Modules.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                ("missing", project.MissingModules.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            return;
        }
        liveProject = null;
        CurrentCustomization = HudCustomizationLoader.Load(
            WtHud.AppPaths.DataDirectory, cfg, vehicle ?? CurrentVehicleType, createIfMissing: true);
        foreach (var warning in CurrentCustomization.Warnings) Log.Warn("自定义配置：" + warning);
        System.Threading.Interlocked.Increment(ref _customizationVersion);
    }

    /// <summary>MFD「自定义编辑器」入口：编辑三个独立 JSON，保存后立刻重新加载。</summary>
    internal static void OpenCustomizationEditor(HudConfig cfg)
    {
        var editor = Path.Combine(AppContext.BaseDirectory, "WtHud.Editor.exe");
        if (!File.Exists(editor))
        {
            MessageBox.Show("未找到 WtHud.Editor.exe。请把它和 WtHud.exe 放在同一目录。",
                "WtHud 自定义编辑器", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        // F1 面板是 TopMost。打开编辑器时先隐藏，避免挡住浏览器/文档；
        // 编辑器也是普通窗口，不再强制置顶。
        var mfd = _mfdPanel;
        var mfdWasVisible = mfd is { Visible: true };
        if (mfdWasVisible) mfd!.Hide();

        // 编辑器期间隐藏 HUD，避免调试强制绘制/普通 HUD 盖住编辑器。
        _customizationEditorOpen = true;
        var overlayWasVisible = overlayRef?.IsVisible == true;
        overlayRef?.SetVisible(false);
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = editor,
                WorkingDirectory = AppContext.BaseDirectory,
                UseShellExecute = true,
            });
            process?.WaitForExit();
        }
        finally
        {
            _customizationEditorOpen = false;
            // The editor is a normal window; the HUD overlay must become visible again
            // after it closes, otherwise saving settings leaves the HUD invisible.
            if (overlayWasVisible) overlayRef?.SetVisible(true);
            if (mfdWasVisible && mfd is { IsDisposed: false })
            {
                mfd.Show();
                mfd.Activate();
                mfd.BringToFront();
            }
        }
        ReloadCustomization(cfg);
        Log.Info("自定义配置已保存并重新加载",
            ("profile", CurrentCustomization?.ActiveProfileId ?? ""));
    }

    /// <summary>
    /// 0.6 自定义骨架的离线检查：生成/读取三个独立 JSON，打印结构、归属、配置档匹配和表达式结果。
    /// <para>用法：<c>WtHud.exe customdump [目录] [机型]</c>；目录省略时写到临时目录，不碰 exe 目录。</para>
    /// </summary>
    private static int CustomizationDump(string[] args)
    {
        var dir = args.Length > 1 && !string.IsNullOrWhiteSpace(args[1])
            ? Path.GetFullPath(args[1])
            : Path.Combine(Path.GetTempPath(), "wthud-custom-dump");
        var vehicle = args.Length > 2 ? args[2] : "f_16c_block_52_aesa";
        Directory.CreateDirectory(dir);

        var set = HudCustomizationLoader.Load(dir, HudConfig.Load(), vehicle);
        Console.WriteLine("WtHud 0.6 customization dump");
        Console.WriteLine("dir     = " + dir);
        Console.WriteLine("vehicle = " + vehicle);
        Console.WriteLine($"layout  = groups:{set.Layout.Groups.Count} modules:{set.Layout.Modules.Count} profiles:{set.Layout.Profiles.Count}");
        Console.WriteLine($"text    = {set.Text.Texts.Count} text keys, {set.Text.Overrides.Count} profile overrides");
        Console.WriteLine($"theme   = {set.Theme.Themes.Count} themes ({string.Join(", ", set.Theme.Themes.Keys)})");
        Console.WriteLine("profile = " + (set.ActiveProfileId ?? "(none)"));
        Console.WriteLine();

        foreach (var (groupId, group) in set.Layout.Groups)
        {
            Console.WriteLine($"[{groupId}] anchor={group.Anchor} scale={group.Scale:0.##} regions={string.Join(",", group.Regions.Keys)}");
        }

        Console.WriteLine();
        foreach (var (id, module) in set.Layout.Modules.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            var extra = module.Elements.Count > 0
                ? " elements=" + string.Join(",", module.Elements.Keys)
                : "";
            Console.WriteLine($"  {id,-14} {module.Category,-8} {module.Kind,-18} {module.Group}{extra}");
        }

        var snapshot = new TelemetrySnapshot
        {
            IasKmh = 250, AltM = 1000, VyMs = 5, NyG = 7.5, AoaDeg = 8,
            PitchDeg = 10, Valid = true, InFlight = true, VehicleType = vehicle,
        };
        var ctx = new HudEvalContext { Snapshot = snapshot };
        var expr = HudExpression.Compile("ias * 2 + 10");
        var exprText = HudExpression.Compile("'IAS ' + fmt(ias, 0) + ' km/h'");
        Console.WriteLine();
        Console.WriteLine($"expr    ias*2+10 = {expr.Evaluate(ctx).AsNumber():0.###}");
        Console.WriteLine($"expr    text     = {exprText.Evaluate(ctx).AsText()}");

        // 把配置里所有表达式都编译+求值一遍：用户改完 JSON 跑 customdump 就能确认没写错。
        var expressionCount = 0;
        var expressionErrors = 0;
        void CheckExpression(string? source, string label)
        {
            if (string.IsNullOrWhiteSpace(source)) return;
            expressionCount++;
            try
            {
                HudExpression.Compile(source).Evaluate(ctx);
            }
            catch (Exception ex)
            {
                expressionErrors++;
                Console.WriteLine($"  BAD {label}: {ex.Message}  <= {source}");
            }
        }
        foreach (var (moduleId, module) in set.Layout.Modules)
        {
            CheckExpression(module.Visibility?.Expression, moduleId + ".visible");
            foreach (var (slotId, slot) in module.Slots)
            {
                CheckExpression(slot.Expression, moduleId + "." + slotId);
                CheckExpression(slot.Visibility?.Expression, moduleId + "." + slotId + ".visible");
                CheckExpression(slot.Text?.Expression, moduleId + "." + slotId + ".text");
            }
            foreach (var (elementId, element) in module.Elements)
            {
                CheckExpression(element.Visibility?.Expression, moduleId + "." + elementId + ".visible");
                CheckExpression(element.Text?.Expression, moduleId + "." + elementId + ".text");
                foreach (var (slotId, slot) in element.Slots)
                {
                    CheckExpression(slot.Expression, moduleId + "." + elementId + "." + slotId);
                    CheckExpression(slot.Visibility?.Expression, moduleId + "." + elementId + "." + slotId + ".visible");
                    CheckExpression(slot.Text?.Expression, moduleId + "." + elementId + "." + slotId + ".text");
                }
            }
        }
        Console.WriteLine($"expr check = {expressionCount} expressions, {expressionErrors} errors");

        if (set.Warnings.Count > 0 || expressionErrors > 0)
        {
            if (set.Warnings.Count > 0)
            {
                Console.WriteLine();
                Console.WriteLine("warnings:");
                foreach (var warning in set.Warnings) Console.WriteLine("  - " + warning);
            }
            return 1;
        }

        Console.WriteLine();
        Console.WriteLine("ok: " + Path.Combine(dir, HudCustomizationLoader.LayoutFileName)
                          + ", " + Path.Combine(dir, HudCustomizationLoader.TextFileName)
                          + ", " + Path.Combine(dir, HudCustomizationLoader.ThemeFileName));
        return 0;
    }
}
