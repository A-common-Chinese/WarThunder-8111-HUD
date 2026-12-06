// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;

namespace WtHud.UI;

/// <summary>
/// 编辑器 / MFD / 后续界面共用的设计 token（深色主题）。
/// <para>
/// 规则：界面代码不要直接写颜色或尺寸，引用这里的语义 token。
/// WPF 使用 <see cref="UiColor.Hex"/> 或 ColorConverter；MFD 使用 <see cref="UiColor.ToDrawingColor"/>。
/// </para>
/// </summary>
public static class DesignTokens
{
    public static class Colors
    {
        // ---- 底色层级 ----
        public static readonly UiColor WindowBackground = UiColor.FromHex("#0B0C10");
        public static readonly UiColor Window = UiColor.FromHex("#15181E");
        public static readonly UiColor TitleBar = UiColor.FromHex("#1A1E25");
        public static readonly UiColor Header = UiColor.FromHex("#171B22");
        public static readonly UiColor Panel = UiColor.FromHex("#171B22");
        public static readonly UiColor PanelAlt = UiColor.FromHex("#1B2028");
        public static readonly UiColor Input = UiColor.FromHex("#11151B");
        public static readonly UiColor Raised = UiColor.FromHex("#20252E");
        public static readonly UiColor RaisedHover = UiColor.FromHex("#262C37");
        public static readonly UiColor Selection = UiColor.FromHex("#1C352C");
        public static readonly UiColor SelectionBorder = UiColor.FromHex("#55D6A2");

        // ---- 边框 / 分隔 ----
        public static readonly UiColor Border = UiColor.FromHex("#252B35");
        public static readonly UiColor BorderStrong = UiColor.FromHex("#303746");
        public static readonly UiColor Divider = UiColor.FromHex("#2A303A");

        // ---- 文字 ----
        public static readonly UiColor Text = UiColor.FromHex("#E6EDF3");
        public static readonly UiColor TextSecondary = UiColor.FromHex("#AAB6C6");
        public static readonly UiColor TextMuted = UiColor.FromHex("#6F7B8A");
        public static readonly UiColor TextDisabled = UiColor.FromHex("#66717E");
        public static readonly UiColor TextInverse = UiColor.FromHex("#0D2018");

        // ---- 语义色 ----
        public static readonly UiColor Accent = UiColor.FromHex("#55D6A2");
        public static readonly UiColor AccentHover = UiColor.FromHex("#6FE3B3");
        public static readonly UiColor AccentPressed = UiColor.FromHex("#45BF8F");
        public static readonly UiColor Warning = UiColor.FromHex("#FFB347");
        public static readonly UiColor Danger = UiColor.FromHex("#FF5A3C");
        public static readonly UiColor Success = UiColor.FromHex("#55D6A2");
        public static readonly UiColor Info = UiColor.FromHex("#8FC6E8");
    }

    public static class Typography
    {
        public const string UiFont = "Microsoft YaHei UI";
        public const string MonoFont = "Consolas";

        /// <summary>WPF 使用 DIP；MFD 使用 GDI+ 时按 DPI 换算。</summary>
        public const double Caption = 11;
        public const double Body = 12;
        public const double BodyLarge = 13;
        public const double SectionTitle = 14;
        public const double DialogTitle = 18;
        public const double PageTitle = 24;

        public const double LineHeight = 1.35;
    }

    public static class Spacing
    {
        public const double Xs = 4;
        public const double Sm = 8;
        public const double Md = 12;
        public const double Lg = 16;
        public const double Xl = 24;
        public const double Xxl = 32;
    }

    public static class Radius
    {
        public const double Field = 6;
        public const double Button = 8;
        public const double Panel = 10;
        public const double Window = 16;
    }

    public static class Layout
    {
        public const double TitleBarHeight = 40;
        public const double HeaderHeight = 88;
        public const double StatusBarHeight = 36;
        public const double TreeWidth = 320;
        public const double TreeMinWidth = 240;
        public const double TreeMaxWidth = 420;
        public const double SplitterWidth = 5;
        public const double InspectorMinWidth = 560;
    }
}

/// <summary>与 UI 框架无关的颜色值。WPF 用 Hex，MFD 用 ToDrawingColor。</summary>
public readonly record struct UiColor(byte R, byte G, byte B, byte A = 255)
{
    public string Hex => A == 255
        ? $"#{R:X2}{G:X2}{B:X2}"
        : $"#{A:X2}{R:X2}{G:X2}{B:X2}";

    public static UiColor FromHex(string hex)
    {
        var s = (hex ?? "").Trim();
        if (s.StartsWith('#')) s = s[1..];
        if (s.Length is not (6 or 8))
            throw new FormatException($"颜色格式应为 #RRGGBB 或 #AARRGGBB: {hex}");

        uint value = uint.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return s.Length == 6
            ? new UiColor((byte)(value >> 16), (byte)(value >> 8), (byte)value)
            : new UiColor((byte)(value >> 16), (byte)(value >> 8), (byte)value, (byte)(value >> 24));
    }

    public System.Drawing.Color ToDrawingColor() => System.Drawing.Color.FromArgb(A, R, G, B);

    public UiColor WithAlpha(byte alpha) => this with { A = alpha };
}
