// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Threading;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("WtHud")]

namespace WtHud.Customization;

/// <summary>编辑器里的「预览瞄准模式」开关，通知运行中的 HUD 临时强制 ZoomLayout。</summary>
public static class HudAimPreviewSignal
{
    private const string OnEventName = @"Local\WtHud.AimPreview.On";
    private const string OffEventName = @"Local\WtHud.AimPreview.Off";
    private static readonly List<Thread> Listeners = new();
    private static readonly List<EventWaitHandle> KeepAlive = new();

    internal static int ListenerCount => Listeners.Count;

    internal static bool ListenerHandlesAlive
    {
        get
        {
            if (KeepAlive.Count == 0) return false;
            foreach (var handle in KeepAlive)
            {
                try { if (handle.SafeWaitHandle.IsClosed) return false; }
                catch { return false; }
            }
            return true;
        }
    }

    public static void StartListening(Action<bool> onChanged)
    {
        if (Listeners.Count > 0) return;
        try
        {
            // The event handles MUST stay alive for as long as the listener thread waits on
            // them. A previous `using var on/off` disposed both handles as soon as StartListening
            // returned: WaitAny then threw ObjectDisposedException in a tight catch-loop, burning
            // a full CPU core for the whole HUD session (measured ~100% of one core). Keep them
            // in a static list instead, and back off on any unexpected wait error.
            var on = new EventWaitHandle(false, EventResetMode.AutoReset, OnEventName);
            var off = new EventWaitHandle(false, EventResetMode.AutoReset, OffEventName);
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
                        // Never spin on a persistent wait failure.
                        Thread.Sleep(50);
                    }
                }
            })
            {
                IsBackground = true,
                Name = "WtHud.AimPreview",
            };
            Listeners.Add(thread);
            KeepAlive.Add(on);
            KeepAlive.Add(off);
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
