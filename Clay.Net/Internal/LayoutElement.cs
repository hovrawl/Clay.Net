// Ported from Clay (https://github.com/nicbarker/clay), (c) 2024 Nic Barker, zlib licence.
// This is an altered C# version of clay.h, not the original. See PORTING.md for the source map.

namespace Clay.Net.Internal;

// clay.h: Clay__WrappedTextLine. The line is a range of the element's text.
internal struct WrappedTextLine
{
    public Dimensions Dimensions;
    public int Start;
    public int Length;
}

// clay.h: Clay_LayoutElement (+ the per-element entries of layoutElementClipElementIds and layoutElementIdStrings).
// Upstream stores the declaration and the text config in a union; the port keeps both as separate fields and
// leaves Config at its default for text elements.
internal sealed class LayoutElement
{
    // clay.h: Clay__LayoutElementChildren { elements, length }. Elements live in ChildStore[ChildStart..].
    public ElementList? ChildStore;
    public int ChildStart;
    public int ChildCount;

    public Dimensions Dimensions;
    public Dimensions MinDimensions;
    public ElementDeclaration Config;

    public TextElementConfig TextConfig;
    // clay.h: Clay__TextElementData
    public string Text = string.Empty;
    public Dimensions PreferredDimensions;
    public int WrappedLinesStart;
    public int WrappedLinesLength;

    public uint Id;
    public int FloatingChildrenCount;
    public bool IsTextElement;
    public bool Exiting;

    // clay.h: context->layoutElementClipElementIds[index]
    public uint ClipElementId;
    // clay.h: context->layoutElementIdStrings[index]
    public string? IdString;

    public LayoutElement Child(int i) => ChildStore!.Items[ChildStart + i];

    public void Reset()
    {
        ChildStore = null;
        ChildStart = 0;
        ChildCount = 0;
        Dimensions = default;
        MinDimensions = default;
        Config = default;
        TextConfig = default;
        Text = string.Empty;
        PreferredDimensions = default;
        WrappedLinesStart = 0;
        WrappedLinesLength = 0;
        Id = 0;
        FloatingChildrenCount = 0;
        IsTextElement = false;
        Exiting = false;
        ClipElementId = 0;
        IdString = null;
    }

    // Equivalent of upstream's struct copy "*dst = *src".
    public void CopyFrom(LayoutElement other)
    {
        ChildStore = other.ChildStore;
        ChildStart = other.ChildStart;
        ChildCount = other.ChildCount;
        Dimensions = other.Dimensions;
        MinDimensions = other.MinDimensions;
        Config = other.Config;
        TextConfig = other.TextConfig;
        Text = other.Text;
        PreferredDimensions = other.PreferredDimensions;
        WrappedLinesStart = other.WrappedLinesStart;
        WrappedLinesLength = other.WrappedLinesLength;
        Id = other.Id;
        FloatingChildrenCount = other.FloatingChildrenCount;
        IsTextElement = other.IsTextElement;
        Exiting = other.Exiting;
        ClipElementId = other.ClipElementId;
        IdString = other.IdString;
    }
}
