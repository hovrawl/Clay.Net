// Ported from Clay (https://github.com/nicbarker/clay), (c) 2024 Nic Barker, zlib licence.
// This is an altered C# version of clay.h, not the original. See PORTING.md for the source map.

namespace Clay.Net;

// clay.h: Clay_LayoutDirection
public enum LayoutDirection : byte
{
    LeftToRight, // (default)
    TopToBottom,
}

// clay.h: Clay_LayoutAlignmentX
public enum LayoutAlignmentX : byte
{
    Left, // (default)
    Right,
    Center,
}

// clay.h: Clay_LayoutAlignmentY
public enum LayoutAlignmentY : byte
{
    Top, // (default)
    Bottom,
    Center,
}

// clay.h: Clay__SizingType
public enum SizingType : byte
{
    Fit, // (default) wraps tightly to the size of the element's contents.
    Grow, // expands to fill available space, sharing it with other Grow siblings.
    Percent, // 0-1 of the parent's size minus padding and child gaps.
    Fixed, // exact size in pixels.
}

// clay.h: Clay_ChildAlignment
public record struct ChildAlignment(LayoutAlignmentX X, LayoutAlignmentY Y);

// clay.h: Clay_SizingAxis. Upstream stores min/max and percent in a union, so Percent shares storage with Min.
// The port keeps that aliasing because a few code paths read Min/Max of a Percent axis.
public struct SizingAxis
{
    public SizingType Type;
    public float Min;
    public float Max;

    // Extension (not in upstream Clay, PORTING.md D4). When true, the element can shrink below the minimum
    // size of its contents, down to Min, like a CSS flex item with min-width set explicitly. The contents keep
    // their size and overflow; draw them clipped or ellipsized. False (the default) is upstream behaviour.
    public bool ShrinkPastContent;

    public float Percent
    {
        readonly get => Min;
        set => Min = value;
    }

    // clay.h: CLAY_SIZING_FIT(min, max)
    public static SizingAxis Fit(float min = 0, float max = 0) => new() { Type = SizingType.Fit, Min = min, Max = max };

    // clay.h: CLAY_SIZING_GROW(min, max)
    public static SizingAxis Grow(float min = 0, float max = 0) => new() { Type = SizingType.Grow, Min = min, Max = max };

    // Extension: sized to its contents like Fit, but can shrink below them down to min when space runs out.
    // The equivalent of CSS "flex: 0 1 auto; min-width: <min>".
    public static SizingAxis FitShrink(float min = 0, float max = 0) => new() { Type = SizingType.Fit, Min = min, Max = max, ShrinkPastContent = true };

    // Extension: fills free space like Grow, and can shrink below its contents down to min.
    // The equivalent of CSS "flex: 1 1 auto; min-width: <min>".
    public static SizingAxis GrowShrink(float min = 0, float max = 0) => new() { Type = SizingType.Grow, Min = min, Max = max, ShrinkPastContent = true };

    // clay.h: CLAY_SIZING_FIXED(size)
    public static SizingAxis Fixed(float size) => new() { Type = SizingType.Fixed, Min = size, Max = size };

    // clay.h: CLAY_SIZING_PERCENT(percentOfParent), expects 0-1.
    public static SizingAxis PercentOf(float percentOfParent) => new() { Type = SizingType.Percent, Min = percentOfParent };

    public override readonly string ToString() => Type == SizingType.Percent ? $"Percent({Percent})" : $"{Type}{(ShrinkPastContent ? "Shrink" : "")}({Min}, {Max})";
}

// clay.h: Clay_Sizing
public struct Sizing
{
    public SizingAxis Width;
    public SizingAxis Height;

    public Sizing(SizingAxis width, SizingAxis height)
    {
        Width = width;
        Height = height;
    }
}

// clay.h: Clay_Padding
public record struct Padding(ushort Left, ushort Right, ushort Top, ushort Bottom)
{
    public static Padding All(ushort padding) => new(padding, padding, padding, padding);
    public static Padding Axes(ushort horizontal, ushort vertical) => new(horizontal, horizontal, vertical, vertical);
}

// clay.h: Clay_LayoutConfig
public struct LayoutConfig
{
    public Sizing Sizing;
    public Padding Padding;
    public ushort ChildGap;
    public ChildAlignment ChildAlignment;
    public LayoutDirection LayoutDirection;
}
