// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Threading;

namespace WtHud.Customization;

/// <summary>编辑器里的「预览瞄准模式」开关，通知运行中的 HUD 临时强制 ZoomLayout。</summary>
public static class HudAimPreviewSignal
{
    private const string OnEventName = @"Local\WtHud.AimPreview.On";
    private const string OffEventName = @"Local\WtHud.AimPreview.Off";
    private static readonly List<Thread> Listeners = new();

    public static void StartListening(Action<bool> onChanged)
    {
        if (Listeners.Count > 0) return;
        try
        {
            using var on = new EventWaitHandle(false, EventResetMode.AutoReset, OnEventName);
            using var off = new EventWaitHandle(false, EventResetMode.AutoReset, OffEventName);
            var handles = new WaitHandle[] { on, off };
            var thread = new Thread(() =>
            {
                while (true)
                {
                    try
                    {
                        var index = WaitHandle.WaitAny(handles);
                        onChanged(index == 0);
                    }
                    catch
                    {
                        // 忽略单次通知失败
                    }
                }
            })
            {
                IsBackground = true,
                Name = "WtHud.AimPreview",
            };
            Listeners.Add(thread);
            thread.Start();
        }
        catch
        {
            // 当前环境不支持命名事件时静默忽略
        }
    }

    public static void SetPreview(bool enabled)
    {
        try
        {
            using var handle = EventWaitHandle.OpenExisting(enabled ? OnEventName : OffEventName);
            handle.Set();
        }
        catch
        {
            // HUD 未运行
        }
    }
}
