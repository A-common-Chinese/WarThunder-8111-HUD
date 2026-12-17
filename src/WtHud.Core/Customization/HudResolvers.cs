// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using WtHud.Hud;
using WtHud.UI;

namespace WtHud.Customization;

/// <summary>解析后的文本样式：字体族/字号/字重/斜体/颜色/透明度。</summary>
public sealed record ResolvedTextStyle(
    string FontFamily,
    double FontSize,
    string FontWeight,
    bool Italic,
    HudColor Color,
    double Opacity);

/// <summary>
/// 四层样式继承：theme → group → region → module → slot。
/// <para>字体族/字号/字重是静态值（配置加载时解析）；颜色/透明度最终可接每帧表达式，
/// 但解析器本身只负责把覆盖层合到一起。</para>
/// </summary>
public static class HudStyleResolver
{
    public static ResolvedTextStyle Resolve(HudThemeTokens theme, params HudStyleOverride?[] layers)
    {
        var family = theme.FontFamily;
        var size = theme.FontSize;
        var weight = theme.FontWeight;
        var italic = theme.Italic;
        var opacity = 1.0;
        string colorName = "ink";

        foreach (var layer in layers)
        {
            if (layer is null) continue;
            if (!string.IsNullOrWhiteSpace(layer.FontFamily)) family = layer.FontFamily!;
            if (layer.FontSize is { } s && s > 0) size = s;
            if (!string.IsNullOrWhiteSpace(layer.FontWeight)) weight = layer.FontWeight!;
            if (layer.Italic is { } i) italic = i;
            if (!string.IsNullOrWhiteSpace(layer.Color)) colorName = layer.Color!;
            if (layer.Opacity is { } o) opacity = Math.Clamp(o, 0, 1);
        }

        return new ResolvedTextStyle(family, size, weight, italic, ResolveColor(colorName, theme), opacity);
    }

    /// <summary>颜色名（主题 token / 内置名）或 #RRGGBB/#AARRGGBB；解析失败回退白色。</summary>
    public static HudColor ResolveColor(string? value, HudThemeTokens theme)
    {
        var name = (value ?? "").Trim();
        if (name.Length == 0) name = "ink";

        if (name.StartsWith('#')
            && (name.Length == 7 || name.Length == 9)
            && uint.TryParse(name.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hex))
        {
            if (name.Length == 7)
                return new HudColor((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex);
            return new HudColor((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, (byte)(hex >> 24));
        }

        if (theme.Colors.TryGetValue(name, out var token) && token != name)
            return ResolveColor(token, theme);

        return name.ToLowerInvariant() switch
        {
            "hud" => new HudColor(60, 255, 110),
            "white" => new HudColor(230, 244, 255),
            "green" => new HudColor(124, 255, 178),
            "red" => new HudColor(255, 90, 60),
            "orange" or "warn" => new HudColor(255, 179, 71),
            "yellow" => new HudColor(255, 220, 120),
            "cyan" or "accent" => new HudColor(143, 198, 232),
            "muted" => new HudColor(156, 200, 230),
            _ => new HudColor(230, 244, 255),
        };
    }
}

/// <summary>文本解析：Literal &gt; Expression &gt; L10nKey &gt; fallback。</summary>
public static class HudTextResolver
{
    public static string Resolve(HudTextSpec? spec, HudEvalContext context, string fallback = "")
    {
        if (spec is null) return fallback;
        if (spec.Literal is not null) return spec.Literal;
        if (!string.IsNullOrWhiteSpace(spec.Expression))
        {
            try
            {
                return HudExpression.CompileCached(spec.Expression, context.Variables?.Keys).Evaluate(context).AsText();
            }
            catch (HudExpressionException)
            {
                return fallback;
            }
        }
        if (!string.IsNullOrWhiteSpace(spec.L10nKey))
        {
            var localized = L10n.Get(LangScope.Screen, spec.L10nKey!);
            return localized == spec.L10nKey ? fallback : localized;
        }
        return fallback;
    }
}

/// <summary>显示/隐藏解析：全局隐藏优先；表达式非法时回退默认值，不抛到渲染层。</summary>
public static class HudVisibilityResolver
{
    public static bool Resolve(HudVisibilitySpec? spec, HudEvalContext context, bool globalVisible = true)
    {
        if (!globalVisible) return false;
        if (spec is null) return true;
        if (!string.IsNullOrWhiteSpace(spec.Expression))
        {
            try
            {
                return HudExpression.CompileCached(spec.Expression, context.Variables?.Keys).Evaluate(context).AsBool();
            }
            catch (HudExpressionException)
            {
                return spec.Default;
            }
        }
        return spec.Default;
    }

    public static bool ResolveAll(HudEvalContext context, bool globalVisible,
                                  params HudVisibilitySpec?[] specs)
    {
        if (!globalVisible) return false;
        foreach (var spec in specs)
            if (!Resolve(spec, context, globalVisible: true))
                return false;
        return true;
    }
}
