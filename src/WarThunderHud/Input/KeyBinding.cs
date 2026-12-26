// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3.0 or later.

using System.Runtime.InteropServices;

namespace WtHud.Input;

/// <summary>
/// A single key binding with optional CTRL/SHIFT/ALT prefix, parsed from strings like
/// "V", "Z", "TAB", "CTRL+N", "SHIFT+TAB", "ALT+F1", or mouse buttons MOUSE1..MOUSE5.
/// Bindings are polled passively with GetAsyncKeyState, so the game still receives every key.
/// <para><b>Empty string means explicitly unbound</b> (VirtualKey = 0).  Only a null/missing
/// value falls back to the caller's default key — this is what makes "清空键位" possible.</para>
/// </summary>
public readonly struct KeyBinding
{
    public uint VirtualKey { get; }
    public bool Ctrl { get; }
    public bool Shift { get; }
    public bool Alt { get; }
    public string Text { get; }

    /// <summary>Explicitly unbound (cleared) key binding.</summary>
    public bool IsEmpty => VirtualKey == 0;

    /// <summary>True for the five supported mouse buttons (left/right/middle/X1/X2).</summary>
    public bool IsMouse => IsMouseVirtualKey(VirtualKey);

    public static bool IsMouseVirtualKey(uint vk) => vk is 0x01 or 0x02 or 0x04 or 0x05 or 0x06;

    private KeyBinding(uint vk, bool ctrl, bool shift, bool alt, string text)
    {
        VirtualKey = vk;
        Ctrl = ctrl;
        Shift = shift;
        Alt = alt;
        Text = text;
    }

    public static KeyBinding Parse(string? text, uint fallbackVk, string fallbackText)
    {
        // null/missing = caller's default; explicit "" = cleared (do NOT fall back to default).
        // Null uses the fallback text (including its modifiers); unknown text falls back safely.
        if (text is null) text = string.IsNullOrWhiteSpace(fallbackText) ? null : fallbackText;
        if (text is null) return new KeyBinding(fallbackVk, false, false, false, "");

        string raw = text.Trim().ToUpperInvariant().Replace(" ", "");
        if (raw.Length == 0) return new KeyBinding(0, false, false, false, "");
        bool ctrl = false, shift = false, alt = false;
        while (true)
        {
            if (raw.StartsWith("CTRL+") || raw.StartsWith("CONTROL+")) { ctrl = true; raw = raw[(raw.IndexOf('+') + 1)..]; }
            else if (raw.StartsWith("SHIFT+")) { shift = true; raw = raw[6..]; }
            else if (raw.StartsWith("ALT+")) { alt = true; raw = raw[4..]; }
            else break;
        }

        uint vk = NameToVk(raw);
        if (vk == 0)
        {
            if (!string.IsNullOrWhiteSpace(fallbackText)
                && !string.Equals(fallbackText, text, StringComparison.OrdinalIgnoreCase))
                return Parse(fallbackText, fallbackVk, fallbackText);
            return new KeyBinding(fallbackVk, false, false, false, fallbackText ?? "");
        }
        return new KeyBinding(vk, ctrl, shift, alt, text.Trim().ToUpperInvariant());
    }

    public static uint NameToVk(string name)
    {
        if (name.Length == 1)
        {
            char c = name[0];
            if (c >= 'A' && c <= 'Z') return (uint)c;
            if (c >= '0' && c <= '9') return (uint)c;
        }

        if (name.Length >= 2 && name[0] == 'F' && int.TryParse(name[1..], out int f) && f >= 1 && f <= 12)
            return (uint)(0x70 + f - 1);
        if (name.Length == 4 && name.StartsWith("NUM", StringComparison.Ordinal)
            && name[3] >= '0' && name[3] <= '9')
            return (uint)(0x60 + (name[3] - '0'));
        if (name.Length == 7 && name.StartsWith("NUMPAD", StringComparison.Ordinal)
            && name[6] >= '0' && name[6] <= '9')
            return (uint)(0x60 + (name[6] - '0'));

        return name switch
        {
            // ---- 鼠标键（GetAsyncKeyState 的虚拟键码）----
            // MOUSE1=左键 0x01, MOUSE2=右键 0x02, MOUSE3=中键 0x04,
            // MOUSE4=侧键后退 XBUTTON1 0x05, MOUSE5=侧键前进 XBUTTON2 0x06.
            "MOUSE1" or "LMB" or "MOUSEL" or "MOUSELEFT" or "LBUTTON" or "VK_LBUTTON" => 0x01,
            "MOUSE2" or "RMB" or "MOUSER" or "MOUSERIGHT" or "RBUTTON" or "VK_RBUTTON" => 0x02,
            "MOUSE3" or "MMB" or "MOUSEM" or "MOUSEMIDDLE" or "MBUTTON" or "VK_MBUTTON" => 0x04,
            "MOUSE4" or "X1" or "XBUTTON1" or "MOUSEBACK" or "MOUSE_BACK" => 0x05,
            "MOUSE5" or "X2" or "XBUTTON2" or "MOUSEFORWARD" or "MOUSE_FORWARD" => 0x06,

            "TAB" => 0x09,
            "SPACE" => 0x20,
            "ENTER" or "RETURN" => 0x0D,
            "ESC" or "ESCAPE" => 0x1B,
            "UP" => 0x26,
            "DOWN" => 0x28,
            "LEFT" => 0x25,
            "RIGHT" => 0x27,
            "PGUP" or "PAGEUP" or "PRIOR" => 0x21,
            "PGDN" or "PAGEDOWN" or "NEXT" => 0x22,
            "HOME" => 0x24,
            "END" => 0x23,
            "INSERT" => 0x2D,
            "DELETE" => 0x2E,
            "BACKSPACE" or "BACK" => 0x08,
            "LSHIFT" or "SHIFT" => 0x10,
            "LCTRL" or "CTRL" => 0x11,
            "LALT" or "ALT" => 0x12,

            // ---- OEM 键（符号键）----
            // 以前这里没有它们：捕获页把 ` 存成 "OEMTILDE"，解析时落进 `_ => 0`，
            // 于是静默退回默认键 —— 表现就是「按 ` 能录进去，但游戏里不生效」。
            // 符号和 WinForms 名字都收，WPF 风格的 OEM1..OEM7 也收，免得两种来源各写一套。
            "`" or "~" or "OEMTILDE" or "OEM3" or "GRAVE" => 0xC0,
            "-" or "OEMMINUS" or "MINUS" => 0xBD,
            "=" or "OEMPLUS" or "EQUALS" => 0xBB,
            "[" or "OEMOPENBRACKETS" or "OEM4" or "LBRACKET" => 0xDB,
            "]" or "OEMCLOSEBRACKETS" or "OEM6" or "RBRACKET" => 0xDD,
            "\\" or "OEMPIPE" or "OEM5" or "OEMBACKSLASH" or "BACKSLASH" => 0xDC,
            ";" or "OEMSEMICOLON" or "OEM1" or "SEMICOLON" => 0xBA,
            "'" or "OEMQUOTES" or "OEM7" or "APOSTROPHE" => 0xDE,
            "," or "OEMCOMMA" or "COMMA" => 0xBC,
            "." or "OEMPERIOD" or "PERIOD" => 0xBE,
            "/" or "OEMQUESTION" or "OEM2" or "SLASH" => 0xBF,
            "NUMPADMULTIPLY" => 0x6A,
            "NUMPADADD" => 0x6B,
            "NUMPADSUBTRACT" => 0x6D,
            "NUMPADDECIMAL" => 0x6E,
            "NUMPADDIVIDE" => 0x6F,
            "OEM8" => 0xDF,
            "OEM102" => 0xE2,
            _ => 0,
        };
    }

    private static bool Down(uint vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;
    private static bool PressedSince(uint vk) => (GetAsyncKeyState(vk) & 0x0001) != 0;

    public bool IsDown()
    {
        if (VirtualKey == 0 || !Down(VirtualKey)) return false;
        return ModifiersMatch();
    }

    /// <summary>修饰键当前是否与绑定要求一致（不检查主键）。</summary>
    public bool ModifiersMatch()
    {
        if (Ctrl != (Down(0x11) || Down(0xA2) || Down(0xA3))) return false;
        if (Shift != (Down(0x10) || Down(0xA0) || Down(0xA1))) return false;
        if (Alt != (Down(0x12) || Down(0xA4) || Down(0xA5))) return false;
        return true;
    }

    /// <summary>True while the key itself is down, ignoring modifier state.</summary>
    public bool IsKeyDownIgnoringModifiers() => VirtualKey != 0 && Down(VirtualKey);

    /// <summary>Raw virtual-key state (used for mouse buttons such as VK_RBUTTON = 0x02).</summary>
    public static bool IsVirtualKeyDown(uint vk) => vk != 0 && Down(vk);

    [ThreadStatic] private static Dictionary<uint, bool>? _mousePrevDown;

    /// <summary>True if the key was pressed since the previous call (catches very short taps).</summary>
    public bool PressedSinceLastPoll()
    {
        if (VirtualKey == 0) return false;
        if (!IsMouse)
            return PressedSince(VirtualKey);
        // Mouse button low bit is not dependable across all drivers; combine the OS "pressed
        // since last call" flag with our own high-bit edge (the 5 ms input thread usually sees
        // the down transition directly).
        bool down = Down(VirtualKey);
        bool low = PressedSince(VirtualKey);
        var prev = _mousePrevDown ??= new Dictionary<uint, bool>();
        prev.TryGetValue(VirtualKey, out bool wasDown);
        prev[VirtualKey] = down;
        return low || (down && !wasDown);
    }

    /// <summary>
    /// 「跨轮询超短按」标志，但要求修饰键与绑定一致。
    /// <para>不检查修饰键时，按 CTRL+V 会让 V 键的 <see cref="PressedSinceLastPoll"/> 变成 true，
    /// V 的视角循环和 CTRL+V 的吊舱组合键会在同一帧一起触发。所有带组合键语义的轮询都要用它。</para>
    /// </summary>
    public bool PressedSinceLastPollMatchingModifiers() => PressedSinceLastPoll() && ModifiersMatch();

    /// <summary>解析后是否指向同一个键（含修饰键）；空绑定（VirtualKey=0）永远不相等。</summary>
    public bool SameAs(in KeyBinding other) =>
        VirtualKey != 0 && VirtualKey == other.VirtualKey
        && Ctrl == other.Ctrl && Shift == other.Shift && Alt == other.Alt;

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(uint vKey);
}
