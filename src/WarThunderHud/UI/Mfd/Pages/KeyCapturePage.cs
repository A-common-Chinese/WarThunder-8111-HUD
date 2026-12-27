// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3.0 or later.

using System.Windows.Forms;
using WtHud.UI.Mfd.Controls;

namespace WtHud.UI.Mfd.Pages;

/// <summary>
/// 键位捕获页：按下什么就显示什么，全部松开后冻结。
/// <para>三行动作（与原确认/取消同一组侧键槽位 2/3/4）：
/// 确认（开关键位显示「保存为开关键位」/ 长按键位显示「保持为长按键位」/ 一次性动作显示「确认」）、
/// 清空键位（写空串 = 明确未绑定，和 RESET 恢复默认不同）、取消。</para>
/// <para>鼠标：在屏幕空白处点击左/右/中/侧键即录制 MOUSE1..MOUSE5；点击三行动作行或机框按钮
/// 仍然执行对应按钮（所以左键也能录：空白处点左键 → 再点「保存…」）。</para>
/// </summary>
internal sealed class KeyCapturePage : MfdPageBase
{
    /// <summary>修饰键的固定显示顺序 —— 不能靠 HashSet 的枚举顺序，否则 CTRL+Q 会时而变成 Q+CTRL。</summary>
    private static readonly Keys[] ModifierOrder = { Keys.ControlKey, Keys.ShiftKey, Keys.Menu };

    private readonly Func<string> _label;
    private readonly MfdPageLayout _layout;
    private readonly string _mode;
    private readonly HashSet<Keys> _held = new();

    public KeyCapturePage(Func<string> label, MfdPageLayout layout,
        string mode = "trigger", string defaultText = "") : base("keycapture")
    {
        _label = label;
        _layout = layout;
        _mode = string.IsNullOrWhiteSpace(mode) ? "trigger" : mode;
        DefaultText = defaultText ?? "";
    }

    public override string TitleKey => "capture.title";
    public override string HintKey => "capture.hint";

    /// <summary>槽位类型：toggle（开关键位）/ hold（长按键位）/ trigger（一次性动作）。</summary>
    public string Mode => _mode;
    public string DefaultText { get; }

    /// <summary>确认行的文案 key：保存为开关键位 / 保持为长按键位 / 确认。</summary>
    public string ConfirmLabelKey => _mode switch
    {
        "toggle" => "capture.saveToggle",
        "hold" => "capture.saveHold",
        _ => "capture.saveTrigger",
    };

    /// <summary>边按边显示的组合文本。空 = 还没按。</summary>
    public string Buffer { get; private set; } = "";

    /// <summary>
    /// 清空请求：按「清空键位」，把该槽标成「要清除」。只有 CONFIRM 才真正写配置，
    /// BACK/ESC 会丢掉这个请求（和捕获新键的语义一致）。
    /// </summary>
    public bool ClearRequested { get; private set; }

    /// <summary>可提交的组合；空或只有修饰键时返回 null，让调用方保持原值。</summary>
    public string? Result
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Buffer)) return null;
            var parts = Buffer.Split('+', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0 || parts.All(p => p is "CTRL" or "SHIFT" or "ALT" or "LWIN" or "RWIN" or "WIN"))
                return null;
            return Buffer;
        }
    }

    /// <summary>清空行：标记为清除当前槽位（不立即改配置），并显示反馈。</summary>
    public void RequestClear()
    {
        ClearRequested = true;
        Buffer = "";
        _held.Clear();
    }

    /// <summary>RESET：填回该槽的默认键（待确认才写入）。默认值为空时等同于清空。</summary>
    public void RequestDefault()
    {
        _held.Clear();
        Buffer = DefaultText;
        ClearRequested = string.IsNullOrWhiteSpace(DefaultText);
    }

    /// <summary>清空：重新进入或取消时调用。</summary>
    public void Reset()
    {
        Buffer = "";
        ClearRequested = false;
        _held.Clear();
    }

    /// <summary>按下：新一轮组合从空开始，避免上一轮的残渣接在前面。</summary>
    public void KeyDown(Keys key)
    {
        ClearRequested = false;          // 按了新的键 = 放弃「清除」，改为重新绑定
        if (_held.Count == 0) Buffer = "";
        _held.Add(key);
        Buffer = Format();
    }

    /// <summary>松开：只移出集合，文本保持在最后一次完整组合上（冻结）。</summary>
    public void KeyUp(Keys key) => _held.Remove(key);

    /// <summary>鼠标按键在屏幕空白处按下：录成 MOUSE1..MOUSE5（可带 CTRL/SHIFT/ALT）。</summary>
    public bool CaptureMouse(MouseButtons button, Keys modifiers)
    {
        string? name = button switch
        {
            MouseButtons.Left => "MOUSE1",
            MouseButtons.Right => "MOUSE2",
            MouseButtons.Middle => "MOUSE3",
            MouseButtons.XButton1 => "MOUSE4",
            MouseButtons.XButton2 => "MOUSE5",
            _ => null,
        };
        if (name is null) return false;
        var parts = new List<string>();
        if ((modifiers & Keys.Control) == Keys.Control) parts.Add("CTRL");
        if ((modifiers & Keys.Shift) == Keys.Shift) parts.Add("SHIFT");
        if ((modifiers & Keys.Alt) == Keys.Alt) parts.Add("ALT");
        parts.Add(name);
        _held.Clear();
        ClearRequested = false;
        Buffer = string.Join("+", parts);
        return true;
    }

    /// <summary>预览用：直接塞一个成品文本（mfdpreview 的 capture 样张）。</summary>
    public void SetPreview(string text) => Buffer = text;

    /// <summary>预览用：显示「清空待确认」状态。</summary>
    public void SetPreviewClear()
    {
        ClearRequested = true;
        Buffer = "";
    }

    /// <summary>点击三行动作行（确认/清空/取消）的命中测试，返回 0/1/2；未命中返回 -1。</summary>
    public int HitRow(PointF p)
    {
        if (_layout is null) return -1;
        for (var i = 0; i < 3; i++)
        {
            var r = _layout.ListRowRect(0, 2 + i);
            r.Inflate(6, 8);
            if (r.Contains(p)) return i;
        }
        return -1;
    }

    public override void Build()
    {
        // 没有屏幕按钮：三行动作 + 侧键槽位 2/3/4 + 空白处鼠标捕获
    }

    public override bool Handle(MfdCommand cmd) => false;

    public override void Draw(MfdRenderContext ctx)
    {
        var g = ctx.G;
        var s = ctx.Scale;
        var glass = ctx.Glass;

        using var title = MfdTheme.CjkAt(26f * s);
        using var mono = MfdTheme.MonoBoldAt(40f * s);
        using var hint = MfdTheme.CjkAt(17f * s);
        using var big = MfdTheme.CjkAt(27f * s);
        using var green = new SolidBrush(MfdTheme.Green);
        using var amber = new SolidBrush(MfdTheme.Amber);
        using var text = new SolidBrush(MfdTheme.Text);
        using var muted = new SolidBrush(MfdTheme.Muted);

        var name = _label();
        var cx = glass.Left + glass.Width / 2;
        g.DrawString(name, title, muted, cx - g.MeasureString(name, title).Width / 2,
                     glass.Top + 48 * s, StringFormat.GenericTypographic);

        var prompt = L10n.Get(LangScope.Screen, "capture.prompt");
        g.DrawString(prompt, hint, text, cx - g.MeasureString(prompt, hint).Width / 2,
                     glass.Top + glass.Height * 0.20f, StringFormat.GenericTypographic);

        var shown = ClearRequested
            ? L10n.Get(LangScope.Screen, "capture.cleared")
            : (Buffer.Length == 0 ? "—" : Buffer);
        var shownFont = ClearRequested ? big : mono;
        var w = g.MeasureString(shown, shownFont).Width;
        g.DrawString(shown, shownFont, green, cx - w / 2, glass.Top + glass.Height * 0.295f,
                     StringFormat.GenericTypographic);

        var note = ClearRequested
            ? L10n.Get(LangScope.Screen, "capture.clearHint")
            : ((Buffer.Contains("MOUSE1") || Buffer.Contains("MOUSE2"))
                ? L10n.Get(LangScope.Screen, "capture.lrHint") : "");
        if (note.Length > 0)
            g.DrawString(note, hint, ClearRequested ? muted : amber, cx - g.MeasureString(note, hint).Width / 2,
                         glass.Top + glass.Height * 0.365f, StringFormat.GenericTypographic);

        var legend = L10n.Get(LangScope.Screen, "capture.mouseLegend");
        g.DrawString(legend, hint, muted, cx - g.MeasureString(legend, hint).Width / 2,
                     glass.Top + glass.Height * 0.255f, StringFormat.GenericTypographic);

        // 三行：确认（保存为开关键位 / 保持为长按键位 / 确认）、清空键位、取消；
        // 槽位与原来确认/取消一致，插入清空后为侧键 2 / 3 / 4。
        for (var i = 0; i < 3; i++)
        {
            var row = _layout.ListRowRect(0, 2 + i);
            var label = L10n.Get(LangScope.Screen, i switch
            {
                0 => ConfirmLabelKey,
                1 => "capture.clearRow",
                _ => "capture.cancelRow",
            });
            if (i == 0)
            {
                g.FillRectangle(green, row.X - 6 * s, row.Y, row.Width + 12 * s, row.Height);
            }
            using var fgBrush = new SolidBrush(i == 0 ? MfdTheme.Dark
                : (i == 1 && ClearRequested ? MfdTheme.Amber : MfdTheme.Text));
            g.DrawString(label, big, fgBrush, row.X + 20 * s, row.Y + 2 * s,
                         StringFormat.GenericTypographic);
        }
    }

    /// <summary>修饰键固定在前，其余按虚拟键码排序 —— 结果与按键先后无关。</summary>
    private string Format()
    {
        var parts = new List<string>();
        foreach (var mod in ModifierOrder)
            if (_held.Contains(mod)) parts.Add(ModName(mod));

        foreach (var key in _held.OrderBy(k => (int)k))
        {
            if (key is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin) continue;
            parts.Add(KeyName(key));
        }
        return parts.Count == 0 ? "" : string.Join("+", parts);
    }

    private static string ModName(Keys k) => k switch
    {
        Keys.ControlKey => "CTRL",
        Keys.ShiftKey => "SHIFT",
        Keys.Menu => "ALT",
        _ => k.ToString().ToUpperInvariant(),
    };

    /// <summary>
    /// 键名列。★ OEM 键必须映射成符号：`Keys.Oemtilde.ToString()` 是 <c>Oemtilde</c>，
    /// 存进配置后 <see cref="WtHud.Input.KeyBinding.NameToVk"/> 认不出来，会静默退回默认键 ——
    /// 用户看到的是「按 ` 能录进去，但游戏里不生效」，改别的键就好了。
    /// </summary>
    private static string KeyName(Keys k) => k switch
    {
        >= Keys.D0 and <= Keys.D9 => ((char)('0' + (k - Keys.D0))).ToString(),
        >= Keys.NumPad0 and <= Keys.NumPad9 => "NUM" + (k - Keys.NumPad0),
        >= Keys.A and <= Keys.Z => ((char)('A' + (k - Keys.A))).ToString(),
        Keys.Oemtilde => "~",
        Keys.OemMinus => "-",
        Keys.Oemplus => "=",
        Keys.OemOpenBrackets => "[",
        Keys.OemCloseBrackets => "]",
        Keys.OemPipe => "\\",
        Keys.OemSemicolon => ";",
        Keys.OemQuotes => "'",
        Keys.Oemcomma => ",",
        Keys.OemPeriod => ".",
        Keys.OemQuestion => "/",
        _ => k.ToString().ToUpperInvariant(),
    };
}
