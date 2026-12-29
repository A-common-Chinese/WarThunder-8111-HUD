// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Globalization;
using System.Collections.Concurrent;
using System.Text;
using WtHud.Telemetry;

namespace WtHud.Customization;

public enum HudValueKind { Missing, Number, Text, Bool, Color }

/// <summary>表达式求值结果。Missing 表示字段存在但当前机型没有值（例如没有原生姿态）。</summary>
public readonly struct HudValue
{
    public HudValueKind Kind { get; }
    public double Number { get; }
    public string Text { get; }
    public bool Bool { get; }

    private HudValue(HudValueKind kind, double number, string text, bool boolean)
    {
        Kind = kind;
        Number = number;
        Text = text;
        Bool = boolean;
    }

    public static readonly HudValue Missing = new(HudValueKind.Missing, 0, "", false);
    public static HudValue FromNumber(double value) => new(HudValueKind.Number, value, "", false);
    public static HudValue FromText(string? value) => new(HudValueKind.Text, 0, value ?? "", false);
    public static HudValue FromBool(bool value) => new(HudValueKind.Bool, value ? 1 : 0, "", value);
    public static HudValue FromColor(string? value) => new(HudValueKind.Color, 0, value ?? "", false);

    public double AsNumber()
    {
        if (Kind == HudValueKind.Number) return Number;
        if (Kind == HudValueKind.Bool) return Bool ? 1 : 0;
        if (Kind == HudValueKind.Missing) return 0;
        if (Kind == HudValueKind.Text
            && double.TryParse(Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
            return parsed;
        throw new HudExpressionException("值不是数字: " + AsText());
    }

    public bool AsBool()
    {
        if (Kind == HudValueKind.Bool) return Bool;
        if (Kind == HudValueKind.Number) return Math.Abs(Number) > 1e-12;
        if (Kind == HudValueKind.Missing) return false;
        if (Kind == HudValueKind.Text)
            return Text.Length > 0 && !Text.Equals("false", StringComparison.OrdinalIgnoreCase)
                && Text != "0";
        return Text.Length > 0;
    }

    public string AsText() => Kind switch
    {
        HudValueKind.Number => Number.ToString("0.############", CultureInfo.InvariantCulture),
        HudValueKind.Bool => Bool ? "true" : "false",
        HudValueKind.Text or HudValueKind.Color => Text,
        _ => "",
    };

    public override string ToString() => AsText();
}

public sealed class HudExpressionException : Exception
{
    public int Position { get; }
    public HudExpressionException(string message, int position = -1) : base(message) => Position = position;
}

/// <summary>表达式求值上下文：一帧遥测 + 可选的额外变量（后续给配置档/机型扩展用）。</summary>
public sealed class HudEvalContext
{
    public required TelemetrySnapshot Snapshot { get; init; }
    public IReadOnlyDictionary<string, HudValue>? Variables { get; init; } = HudClockVariables.Create();
}

/// <summary>
/// 安全、无副作用的表达式：只有字面量、遥测字段、算术/比较/三元和白名单函数。
/// 没有变量赋值、循环、反射、IO；编译一次，运行期只求值。
/// </summary>
public sealed class HudExpression
{
    public const int MaxSourceLength = 2048;
    public const int MaxNodes = 256;

    private readonly Node _root;
    private static readonly ConcurrentDictionary<string, HudExpression> Cache = new(StringComparer.Ordinal);
    public string Source { get; }

    private HudExpression(string source, Node root)
    {
        Source = source;
        _root = root;
    }

    /// <summary>按源码缓存编译结果：HUD 每帧同一表达式不应重复解析。配置重载时用 ClearCache。</summary>
    public static HudExpression CompileCached(string? source, IEnumerable<string>? extraFields = null)
    {
        var text = source ?? "";
        if (text.Length > MaxSourceLength) throw new HudExpressionException($"表达式过长（上限 {MaxSourceLength} 字符）");
        if (extraFields is null)
            return Cache.GetOrAdd(text, static s => Compile(s));
        var extras = extraFields
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (extras.Length == 0)
            return Cache.GetOrAdd(text, static s => Compile(s));
        var key = text + "\u0001" + string.Join("\u0002", extras);
        return Cache.GetOrAdd(key, _ => Compile(text, extras));
    }

    // Per-variable-dictionary prepared field set. Every expression evaluation in one build used
    // to re-enumerate/sort/join ALL variable names (hundreds) into the cache key; with dozens of
    // units that dominated layout2/FFR builds. Cache the prepared extras by dictionary reference.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IReadOnlyDictionary<string, HudValue>, PreparedFields> PreparedFieldSets = new();

    private sealed class PreparedFields
    {
        public string[] Fields = Array.Empty<string>();
        public string Key = "";
    }

    /// <summary>Fast overload for HUD render contexts: prepared once per variables dictionary/build.</summary>
    public static HudExpression CompileCached(string? source, IReadOnlyDictionary<string, HudValue>? variables)
    {
        var text = source ?? "";
        if (text.Length > MaxSourceLength) throw new HudExpressionException($"表达式过长（上限 {MaxSourceLength} 字符）");
        if (variables is null || variables.Count == 0)
            return Cache.GetOrAdd(text, static s => Compile(s));
        var prepared = PreparedFieldSets.GetValue(variables, static d =>
        {
            var extras = d.Keys
                .Where(f => !string.IsNullOrWhiteSpace(f))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            return new PreparedFields { Fields = extras, Key = string.Join("\u0002", extras) };
        });
        if (prepared.Fields.Length == 0)
            return Cache.GetOrAdd(text, static s => Compile(s));
        var key = text + "\u0001" + prepared.Key;
        return Cache.GetOrAdd(key, _ => Compile(text, prepared.Fields));
    }

    public static void ClearCache()
    {
        Cache.Clear();
        // PreparedFieldSets is weak-keyed; entries die with their eval dictionaries.
    }

    public static HudExpression Compile(string? source, IEnumerable<string>? extraFields = null)
    {
        var text = source ?? "";
        if (text.Length > MaxSourceLength)
            throw new HudExpressionException($"表达式过长（上限 {MaxSourceLength} 字符）");
        var extras = extraFields is null
            ? null
            : new HashSet<string>(extraFields.Where(f => !string.IsNullOrWhiteSpace(f)), StringComparer.OrdinalIgnoreCase);
        var parser = new Parser(text, extras);
        return new HudExpression(text, parser.Parse());
    }

    public HudValue Evaluate(HudEvalContext context) => _root.Eval(context);

    public bool TryEvaluate(HudEvalContext context, out HudValue value, out string? error)
    {
        try
        {
            value = Evaluate(context);
            error = null;
            return true;
        }
        catch (HudExpressionException ex)
        {
            value = HudValue.Missing;
            error = ex.Message;
            return false;
        }
        catch (Exception ex)
        {
            value = HudValue.Missing;
            error = ex.GetType().Name + ": " + ex.Message;
            return false;
        }
    }

    private abstract class Node
    {
        public abstract HudValue Eval(HudEvalContext ctx);
    }

    private sealed class NumberNode(double value) : Node
    {
        public override HudValue Eval(HudEvalContext ctx) => HudValue.FromNumber(value);
    }

    private sealed class StringNode(string value) : Node
    {
        public override HudValue Eval(HudEvalContext ctx) => HudValue.FromText(value);
    }

    private sealed class BoolNode(bool value) : Node
    {
        public override HudValue Eval(HudEvalContext ctx) => HudValue.FromBool(value);
    }

    private sealed class FieldNode(string name) : Node
    {
        public override HudValue Eval(HudEvalContext ctx)
        {
            if (ctx.Variables is not null && ctx.Variables.TryGetValue(name, out var extra)) return extra;
            return HudFields.TryGet(name, ctx.Snapshot, out var value) ? value : HudValue.Missing;
        }
    }

    private sealed class UnaryNode(TokenKind op, Node child) : Node
    {
        public override HudValue Eval(HudEvalContext ctx)
        {
            var v = child.Eval(ctx);
            return op switch
            {
                TokenKind.Minus => HudValue.FromNumber(-v.AsNumber()),
                TokenKind.Bang => HudValue.FromBool(!v.AsBool()),
                _ => throw new HudExpressionException("未知一元运算符"),
            };
        }
    }

    private sealed class BinaryNode(TokenKind op, Node left, Node right) : Node
    {
        public override HudValue Eval(HudEvalContext ctx)
        {
            if (op == TokenKind.AndAnd)
                return HudValue.FromBool(left.Eval(ctx).AsBool() && right.Eval(ctx).AsBool());
            if (op == TokenKind.OrOr)
                return HudValue.FromBool(left.Eval(ctx).AsBool() || right.Eval(ctx).AsBool());

            var a = left.Eval(ctx);
            var b = right.Eval(ctx);
            return op switch
            {
                TokenKind.Plus => (a.Kind is HudValueKind.Text or HudValueKind.Color
                                    || b.Kind is HudValueKind.Text or HudValueKind.Color)
                    ? HudValue.FromText(a.AsText() + b.AsText())
                    : HudValue.FromNumber(a.AsNumber() + b.AsNumber()),
                TokenKind.Minus => HudValue.FromNumber(a.AsNumber() - b.AsNumber()),
                TokenKind.Star => HudValue.FromNumber(a.AsNumber() * b.AsNumber()),
                TokenKind.Slash => HudValue.FromNumber(a.AsNumber() / b.AsNumber()),
                TokenKind.Percent => HudValue.FromNumber(a.AsNumber() % b.AsNumber()),
                TokenKind.EqEq => HudValue.FromBool(Equal(a, b)),
                TokenKind.NotEq => HudValue.FromBool(!Equal(a, b)),
                TokenKind.Lt => HudValue.FromBool(Compare(a, b) < 0),
                TokenKind.Le => HudValue.FromBool(Compare(a, b) <= 0),
                TokenKind.Gt => HudValue.FromBool(Compare(a, b) > 0),
                TokenKind.Ge => HudValue.FromBool(Compare(a, b) >= 0),
                _ => throw new HudExpressionException("未知二元运算符"),
            };
        }

        private static bool Equal(HudValue a, HudValue b)
        {
            if (a.Kind is HudValueKind.Text or HudValueKind.Color
                || b.Kind is HudValueKind.Text or HudValueKind.Color)
                return string.Equals(a.AsText(), b.AsText(), StringComparison.Ordinal);
            if (a.Kind == HudValueKind.Bool || b.Kind == HudValueKind.Bool)
                return a.AsBool() == b.AsBool();
            if (a.Kind == HudValueKind.Missing || b.Kind == HudValueKind.Missing)
                return a.Kind == b.Kind;
            return Math.Abs(a.AsNumber() - b.AsNumber()) < 1e-12;
        }

        private static int Compare(HudValue a, HudValue b)
        {
            if (a.Kind is HudValueKind.Text or HudValueKind.Color
                || b.Kind is HudValueKind.Text or HudValueKind.Color)
                return string.CompareOrdinal(a.AsText(), b.AsText());
            return a.AsNumber().CompareTo(b.AsNumber());
        }
    }

    private sealed class TernaryNode(Node condition, Node whenTrue, Node whenFalse) : Node
    {
        public override HudValue Eval(HudEvalContext ctx) =>
            condition.Eval(ctx).AsBool() ? whenTrue.Eval(ctx) : whenFalse.Eval(ctx);
    }

    private sealed class CallNode(string name, Node[] args) : Node
    {
        public override HudValue Eval(HudEvalContext ctx)
        {
            if (name == "if")
            {
                Require(3);
                return args[0].Eval(ctx).AsBool() ? args[1].Eval(ctx) : args[2].Eval(ctx);
            }

            var values = new HudValue[args.Length];
            for (var i = 0; i < args.Length; i++) values[i] = args[i].Eval(ctx);
            return EvaluateCall(name, values);
        }

        private void Require(int count)
        {
            if (args.Length != count)
                throw new HudExpressionException($"{name} 需要 {count} 个参数，实际 {args.Length}");
        }

        private HudValue EvaluateCall(string fn, HudValue[] v)
        {
            double N(int i) => v[i].AsNumber();
            switch (fn)
            {
                case "abs":
                    Require(1);
                    return HudValue.FromNumber(Math.Abs(N(0)));
                case "floor":
                    Require(1);
                    return HudValue.FromNumber(Math.Floor(N(0)));
                case "ceil":
                    Require(1);
                    return HudValue.FromNumber(Math.Ceiling(N(0)));
                case "sqrt":
                    Require(1);
                    return HudValue.FromNumber(Math.Sqrt(N(0)));
                case "sign":
                    Require(1);
                    return HudValue.FromNumber(Math.Sign(N(0)));
                case "min":
                {
                    if (v.Length < 1) throw new HudExpressionException("min 至少需要 1 个参数");
                    var min = N(0);
                    for (var i = 1; i < v.Length; i++) min = Math.Min(min, N(i));
                    return HudValue.FromNumber(min);
                }
                case "max":
                {
                    if (v.Length < 1) throw new HudExpressionException("max 至少需要 1 个参数");
                    var max = N(0);
                    for (var i = 1; i < v.Length; i++) max = Math.Max(max, N(i));
                    return HudValue.FromNumber(max);
                }
                case "clamp":
                    Require(3);
                    return HudValue.FromNumber(Math.Clamp(N(0), N(1), N(2)));
                case "pow":
                    Require(2);
                    return HudValue.FromNumber(Math.Pow(N(0), N(1)));
                case "round":
                {
                    if (v.Length is < 1 or > 2) throw new HudExpressionException("round 需要 1..2 个参数");
                    var digits = v.Length > 1 ? Math.Clamp((int)N(1), 0, 8) : 0;
                    return HudValue.FromNumber(Math.Round(N(0), digits, MidpointRounding.AwayFromZero));
                }
                case "fmt":
                {
                    if (v.Length is < 1 or > 2) throw new HudExpressionException("fmt 需要 1..2 个参数");
                    var decimals = v.Length > 1 ? Math.Clamp((int)N(1), 0, 8) : 2;
                    return HudValue.FromText(v[0].Kind is HudValueKind.Text or HudValueKind.Color
                        ? v[0].AsText()
                        : N(0).ToString("F" + decimals, CultureInfo.InvariantCulture));
                }
                case "str":
                    Require(1);
                    return HudValue.FromText(v[0].AsText());
                case "upper":
                    Require(1);
                    return HudValue.FromText(v[0].AsText().ToUpperInvariant());
                case "lower":
                    Require(1);
                    return HudValue.FromText(v[0].AsText().ToLowerInvariant());
                case "len":
                    Require(1);
                    return HudValue.FromNumber(v[0].AsText().Length);
                default:
                    throw new HudExpressionException("未知函数: " + fn);
            }
        }
    }

    private enum TokenKind
    {
        End, Number, String, Ident,
        Plus, Minus, Star, Slash, Percent,
        LParen, RParen, Comma, Question, Colon, Bang,
        Lt, Le, Gt, Ge, EqEq, NotEq, AndAnd, OrOr,
    }

    private readonly record struct Token(TokenKind Kind, string Text, double Number, int Pos);

    private sealed class Parser
    {
        private readonly List<Token> _tokens;
        private readonly IReadOnlySet<string>? _extraFields;
        private int _index;
        private int _depth;
        private int _nodes;

        public Parser(string text, IReadOnlySet<string>? extraFields = null)
        {
            _tokens = Lex(text);
            _extraFields = extraFields;
        }

        public Node Parse()
        {
            var root = ParseExpression();
            if (Current.Kind != TokenKind.End)
                throw Error("表达式末尾多出内容: " + Current.Text, Current.Pos);
            return root;
        }

        private Token Current => _tokens[_index];

        private Token Advance()
        {
            var token = _tokens[_index];
            if (_index < _tokens.Count - 1) _index++;
            return token;
        }

        private bool Match(TokenKind kind)
        {
            if (Current.Kind != kind) return false;
            Advance();
            return true;
        }

        private Token Expect(TokenKind kind, string what)
        {
            if (Current.Kind != kind) throw Error($"期望 {what}，实际 {Current.Text}", Current.Pos);
            return Advance();
        }

        private Node Add(Node node)
        {
            if (++_nodes > MaxNodes) throw Error($"表达式节点过多（上限 {MaxNodes}）", 0);
            return node;
        }

        private Node ParseExpression()
        {
            if (++_depth > 64) throw Error("表达式嵌套过深", Current.Pos);
            try
            {
                var cond = ParseOr();
                if (!Match(TokenKind.Question)) return cond;
                var whenTrue = ParseExpression();
                Expect(TokenKind.Colon, ":");
                var whenFalse = ParseExpression();
                return Add(new TernaryNode(cond, whenTrue, whenFalse));
            }
            finally
            {
                _depth--;
            }
        }

        private Node ParseOr()
        {
            var left = ParseAnd();
            while (Match(TokenKind.OrOr))
                left = Add(new BinaryNode(TokenKind.OrOr, left, ParseAnd()));
            return left;
        }

        private Node ParseAnd()
        {
            var left = ParseEquality();
            while (Match(TokenKind.AndAnd))
                left = Add(new BinaryNode(TokenKind.AndAnd, left, ParseEquality()));
            return left;
        }

        private Node ParseEquality()
        {
            var left = ParseComparison();
            while (Current.Kind is TokenKind.EqEq or TokenKind.NotEq)
            {
                var op = Advance().Kind;
                left = Add(new BinaryNode(op, left, ParseComparison()));
            }
            return left;
        }

        private Node ParseComparison()
        {
            var left = ParseAdditive();
            while (Current.Kind is TokenKind.Lt or TokenKind.Le or TokenKind.Gt or TokenKind.Ge)
            {
                var op = Advance().Kind;
                left = Add(new BinaryNode(op, left, ParseAdditive()));
            }
            return left;
        }

        private Node ParseAdditive()
        {
            var left = ParseMultiplicative();
            while (Current.Kind is TokenKind.Plus or TokenKind.Minus)
            {
                var op = Advance().Kind;
                left = Add(new BinaryNode(op, left, ParseMultiplicative()));
            }
            return left;
        }

        private Node ParseMultiplicative()
        {
            var left = ParseUnary();
            while (Current.Kind is TokenKind.Star or TokenKind.Slash or TokenKind.Percent)
            {
                var op = Advance().Kind;
                left = Add(new BinaryNode(op, left, ParseUnary()));
            }
            return left;
        }

        private Node ParseUnary()
        {
            if (Current.Kind is TokenKind.Minus or TokenKind.Bang)
            {
                var op = Advance().Kind;
                return Add(new UnaryNode(op, ParseUnary()));
            }
            return ParsePrimary();
        }

        private Node ParsePrimary()
        {
            var token = Current;
            switch (token.Kind)
            {
                case TokenKind.Number:
                    Advance();
                    return Add(new NumberNode(token.Number));
                case TokenKind.String:
                    Advance();
                    return Add(new StringNode(token.Text));
                case TokenKind.Ident:
                    Advance();
                    if (token.Text.Equals("true", StringComparison.OrdinalIgnoreCase))
                        return Add(new BoolNode(true));
                    if (token.Text.Equals("false", StringComparison.OrdinalIgnoreCase))
                        return Add(new BoolNode(false));
                    if (Match(TokenKind.LParen)) return ParseCall(token.Text);
                    if (!HudFields.Contains(token.Text) && !HudClockVariables.Contains(token.Text)
                        && !token.Text.Equals("accel", StringComparison.OrdinalIgnoreCase)
                        && _extraFields?.Contains(token.Text) != true)
                        throw Error("未知字段: " + token.Text, token.Pos);
                    return Add(new FieldNode(token.Text));
                case TokenKind.LParen:
                    Advance();
                    var inner = ParseExpression();
                    Expect(TokenKind.RParen, ")");
                    return inner;
                default:
                    throw Error("期望数字、字符串、字段或括号，实际 " + token.Text, token.Pos);
            }
        }

        private Node ParseCall(string name)
        {
            var args = new List<Node>();
            if (!Match(TokenKind.RParen))
            {
                do
                {
                    args.Add(ParseExpression());
                } while (Match(TokenKind.Comma));
                Expect(TokenKind.RParen, ")");
            }
            if (!KnownFunction(name)) throw Error("未知函数: " + name, Current.Pos);
            return Add(new CallNode(name, args.ToArray()));
        }

        private static bool KnownFunction(string name) => name is
            "abs" or "floor" or "ceil" or "sqrt" or "sign" or "min" or "max" or "clamp"
            or "pow" or "round" or "if" or "fmt" or "str" or "upper" or "lower" or "len";

        private static HudExpressionException Error(string message, int pos) => new(message, pos);

        private static List<Token> Lex(string text)
        {
            var tokens = new List<Token>();
            var i = 0;
            while (i < text.Length)
            {
                var c = text[i];
                if (char.IsWhiteSpace(c)) { i++; continue; }
                var start = i;
                if (char.IsDigit(c) || (c == '.' && i + 1 < text.Length && char.IsDigit(text[i + 1])))
                {
                    var sb = new StringBuilder();
                    while (i < text.Length && (char.IsDigit(text[i]) || text[i] == '.')) sb.Append(text[i++]);
                    if (i < text.Length && (text[i] == 'e' || text[i] == 'E'))
                    {
                        sb.Append(text[i++]);
                        if (i < text.Length && (text[i] == '+' || text[i] == '-')) sb.Append(text[i++]);
                        while (i < text.Length && char.IsDigit(text[i])) sb.Append(text[i++]);
                    }
                    var raw = sb.ToString();
                    if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                        throw new HudExpressionException("非法数字: " + raw, start);
                    tokens.Add(new Token(TokenKind.Number, raw, number, start));
                    continue;
                }
                if (char.IsLetter(c) || c == '_')
                {
                    while (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] == '_')) i++;
                    // Telemetry fields mirrored from both 8111 endpoints use a single dotted
                    // source suffix (e.g. mach.state / mach.indicators).  Only letters/underscore
                    // may start the suffix so numeric literals like 1.0 are untouched.
                    if (i + 1 < text.Length && text[i] == '.'
                        && (char.IsLetter(text[i + 1]) || text[i + 1] == '_'))
                    {
                        i++;
                        while (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] == '_')) i++;
                    }
                    tokens.Add(new Token(TokenKind.Ident, text[start..i], 0, start));
                    continue;
                }
                if (c is '"' or '\'')
                {
                    var quote = c;
                    i++;
                    var sb = new StringBuilder();
                    while (i < text.Length && text[i] != quote)
                    {
                        if (text[i] == '\\' && i + 1 < text.Length)
                        {
                            i++;
                            sb.Append(text[i] switch
                            {
                                'n' => '\n',
                                't' => '\t',
                                'r' => '\r',
                                _ => text[i],
                            });
                            i++;
                        }
                        else
                        {
                            sb.Append(text[i++]);
                        }
                    }
                    if (i >= text.Length) throw new HudExpressionException("字符串未闭合", start);
                    i++;
                    tokens.Add(new Token(TokenKind.String, sb.ToString(), 0, start));
                    continue;
                }

                TokenKind kind;
                var len = 1;
                switch (c)
                {
                    case '+': kind = TokenKind.Plus; break;
                    case '-': kind = TokenKind.Minus; break;
                    case '*': kind = TokenKind.Star; break;
                    case '/': kind = TokenKind.Slash; break;
                    case '%': kind = TokenKind.Percent; break;
                    case '(': kind = TokenKind.LParen; break;
                    case ')': kind = TokenKind.RParen; break;
                    case ',': kind = TokenKind.Comma; break;
                    case '?': kind = TokenKind.Question; break;
                    case ':': kind = TokenKind.Colon; break;
                    case '!':
                        if (i + 1 < text.Length && text[i + 1] == '=')
                        { kind = TokenKind.NotEq; len = 2; }
                        else kind = TokenKind.Bang;
                        break;
                    case '<':
                        if (i + 1 < text.Length && text[i + 1] == '=')
                        { kind = TokenKind.Le; len = 2; }
                        else kind = TokenKind.Lt;
                        break;
                    case '>':
                        if (i + 1 < text.Length && text[i + 1] == '=')
                        { kind = TokenKind.Ge; len = 2; }
                        else kind = TokenKind.Gt;
                        break;
                    case '=':
                        if (i + 1 < text.Length && text[i + 1] == '=')
                        { kind = TokenKind.EqEq; len = 2; }
                        else throw new HudExpressionException("使用 == 比较，不支持单个 =", start);
                        break;
                    case '&':
                        if (i + 1 < text.Length && text[i + 1] == '&')
                        { kind = TokenKind.AndAnd; len = 2; }
                        else throw new HudExpressionException("使用 && 表示逻辑与", start);
                        break;
                    case '|':
                        if (i + 1 < text.Length && text[i + 1] == '|')
                        { kind = TokenKind.OrOr; len = 2; }
                        else throw new HudExpressionException("使用 || 表示逻辑或", start);
                        break;
                    default:
                        throw new HudExpressionException("非法字符: " + c, start);
                }
                tokens.Add(new Token(kind, text.Substring(i, len), 0, start));
                i += len;
            }
            tokens.Add(new Token(TokenKind.End, "<end>", 0, text.Length));
            return tokens;
        }
    }
}
