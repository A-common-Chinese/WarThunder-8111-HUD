// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

namespace WtHud;

/// <summary>把 Console 输出同时写到控制台和日志文件；控制台被隐藏时文件仍持续记录。</summary>
internal sealed class TeeTextWriter(TextWriter console, TextWriter file) : TextWriter
{
    public override System.Text.Encoding Encoding => console.Encoding;

    public override void Write(char value)
    {
        console.Write(value);
        file.Write(value);
    }

    public override void Write(string? value)
    {
        console.Write(value);
        file.Write(value);
    }

    public override void Write(ReadOnlySpan<char> buffer)
    {
        console.Write(buffer);
        file.Write(buffer);
    }

    public override void WriteLine(string? value)
    {
        console.WriteLine(value);
        file.WriteLine(value);
    }

    public override void Flush()
    {
        console.Flush();
        file.Flush();
    }
}
