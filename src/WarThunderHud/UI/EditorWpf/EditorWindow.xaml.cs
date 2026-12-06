// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Threading;
using WtHud.Customization;

namespace WtHud.UI.EditorWpf;

/// <summary>
/// WPF 编辑器启动器。主程序是控制台/WinForms 消息循环，这里用独立 STA 线程运行
/// WPF Window，避免污染 HUD/MFD 的线程模型。
/// </summary>
public sealed partial class EditorWindow : System.Windows.Window
{
    public bool Saved { get; private set; }

    public EditorWindow()
    {
        InitializeComponent();
    }

    public static bool ShowEditor(HudCustomizationSet set)
    {
        bool saved = false;
        Exception? error = null;

        var thread = new Thread(() =>
        {
            try
            {
                var window = new EditorWindow();
                window.ShowDialog();
                saved = window.Saved;
            }
            catch (Exception ex)
            {
                error = ex;
            }
        })
        {
            IsBackground = false,
            Name = "WtHud.WpfEditor",
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (error is not null)
            throw new InvalidOperationException("WPF 编辑器启动失败", error);
        return saved;
    }
}
