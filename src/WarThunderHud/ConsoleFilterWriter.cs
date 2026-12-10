// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Text;

namespace WtHud;

/// <summary>
/// 控制台只保留启动、配置、数据链、热键、保存、更新和真正的 WARN/ERROR。
/// 完整的逐帧/窗口/几何诊断仍然写入日志文件。
/// </summary>
internal sealed class ConsoleFilterWriter(TextWriter inner, bool verbose) : TextWriter
{
    private readonly StringBuilder _line = new();

    public override Encoding Encoding => inner.Encoding;

    public override void Write(char value)
    {
        _line.Append(value);
        if (value == '\n') Emit();
    }

    public override void Write(string? value)
    {
        if (string.IsNullOrEmpty(value)) return;
        foreach (var ch in value)
        {
            _line.Append(ch);
            if (ch == '\n') Emit();
        }
    }

    public override void Write(ReadOnlySpan<char> buffer)
    {
        foreach (var ch in buffer)
        {
            _line.Append(ch);
            if (ch == '\n') Emit();
        }
    }

    public override void Flush()
    {
        if (_line.Length > 0) Emit();
        inner.Flush();
    }

    private void Emit()
    {
        var text = _line.ToString();
        _line.Clear();
        if (ShouldShow(text)) inner.Write(text);
    }

    private bool ShouldShow(string text)
    {
        if (verbose) return true;
        var line = text.TrimEnd('\r', '\n', ' ');
        if (line.Length == 0) return true;

        if (line.StartsWith("INFO: ", StringComparison.Ordinal)
            || line.StartsWith("WARN: ", StringComparison.Ordinal)
            || line.StartsWith("ERROR: ", StringComparison.Ordinal))
            return true;

        if (line.StartsWith("WtHud ", StringComparison.Ordinal)
            || line.StartsWith("overlay start ", StringComparison.Ordinal)
            || line.StartsWith("overlay region:", StringComparison.Ordinal)
            || line.StartsWith("overlay closed ", StringComparison.Ordinal)
            || line.StartsWith("cfg: ", StringComparison.Ordinal)
            || line.StartsWith("keys: ", StringComparison.Ordinal)
            || line.StartsWith("config link:", StringComparison.Ordinal)
            || line.StartsWith("data link:", StringComparison.Ordinal)
            || line.StartsWith("geometry -> ", StringComparison.Ordinal))
            return true;

        if (line.Contains("FAILED", StringComparison.OrdinalIgnoreCase)
            || line.Contains("ERROR", StringComparison.OrdinalIgnoreCase)
            || line.Contains("WARN", StringComparison.OrdinalIgnoreCase)
            || line.Contains("失败", StringComparison.Ordinal))
            return true;

        // Everything else is per-frame / window / geometry diagnostic noise.
        return false;
    }
}
