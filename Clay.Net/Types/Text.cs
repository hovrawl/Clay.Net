// Ported from Clay (https://github.com/nicbarker/clay), (c) 2024 Nic Barker, zlib licence.
// This is an altered C# version of clay.h, not the original. See PORTING.md for the source map.

using System;

namespace Clay.Net;

// clay.h: Clay_TextElementConfigWrapMode
public enum TextWrapMode : byte
{
    Words, // (default) breaks on whitespace characters.
    Newlines, // only breaks on newlines.
    None, // no wrapping.
}

// clay.h: Clay_TextAlignment
public enum TextAlignment : byte
{
    Left,
    Center,
    Right,
}

// clay.h: Clay_TextElementConfig
public struct TextElementConfig
{
    public object? UserData;
    public Color TextColor;
    public ushort FontId;
    public ushort FontSize;
    public ushort LetterSpacing;
    public ushort LineHeight;
    public TextWrapMode WrapMode;
    public TextAlignment TextAlignment;
}

// clay.h: Clay_StringSlice. A slice of Base; upstream's baseChars pointer becomes the Base string.
public readonly record struct TextSlice(string Base, int Start, int Length)
{
    public ReadOnlySpan<char> Span => Base.AsSpan(Start, Length);

    public override string ToString() => Base.Substring(Start, Length);
}

// clay.h: Clay_SetMeasureTextFunction's callback. Must return the unwrapped size of the slice.
public delegate Dimensions MeasureTextFunction(TextSlice text, in TextElementConfig config, object? userData);

// clay.h: Clay_SetQueryScrollOffsetFunction's callback, used with external scroll handling.
public delegate Vector2 QueryScrollOffsetFunction(uint elementId, object? userData);
