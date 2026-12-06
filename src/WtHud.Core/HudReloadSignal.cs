// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Threading;

namespace WtHud.Customization;

/// <summary>
/// 编辑器保存后通知正在运行的 HUD 重新加载配置。
/// HUD 没运行时通知会被忽略；编辑器仍可独立使用。
/// </summary>
public static class HudReloadSignal
{
    private const string EventName = @"Local\WtHud.ReloadConfig";
    private static EventWaitHandle? _handle;
    private static Thread? _listener;

    /// <summary>在 HUD 进程里启动监听。重复调用无副作用。</summary>
    public static void StartListening(Action onReload)
    {
        if (_listener is not null) return;
        try
        {
            _handle = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
            _listener = new Thread(() =>
            {
                while (true)
                {
                    try
                    {
                        _handle.WaitOne();
                        onReload();
                    }
                    catch
                    {
                        // 单次配置重载失败不影响 HUD 主循环
                    }
                }
            })
            {
                IsBackground = true,
                Name = "WtHud.ReloadConfig",
            };
            _listener.Start();
        }
        catch
        {
            // 没有权限或当前环境不支持命名事件时，静默忽略
        }
    }

    /// <summary>编辑器保存成功后调用；HUD 未运行时无操作。</summary>
    public static void Notify()
    {
        try
        {
            using var handle = EventWaitHandle.OpenExisting(EventName);
            handle.Set();
        }
        catch
        {
            // HUD 未运行
        }
    }
}
