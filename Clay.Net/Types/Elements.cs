// Ported from Clay (https://github.com/nicbarker/clay), (c) 2024 Nic Barker, zlib licence.
// This is an altered C# version of clay.h, not the original. See PORTING.md for the source map.

namespace Clay.Net;

// clay.h: Clay_AspectRatioElementConfig (width / height; 0 = off)
public record struct AspectRatioElementConfig(float AspectRatio);

// clay.h: Clay_ImageElementConfig. ImageData is passed through to IMAGE render commands.
public record struct ImageElementConfig(object? ImageData);

// clay.h: Clay_CustomElementConfig. CustomData is passed through to CUSTOM render commands.
public record struct CustomElementConfig(object? CustomData);

// clay.h: Clay_ClipElementConfig
public struct ClipElementConfig
{
    public bool Horizontal;
    public bool Vertical;
    public Vector2 ChildOffset; // offsets all children; used for scrolling.
}

// clay.h: Clay_BorderWidth
public record struct BorderWidth(ushort Left, ushort Right, ushort Top, ushort Bottom, ushort BetweenChildren)
{
    public static BorderWidth Outside(ushort width) => new(width, width, width, width, 0);
    public static BorderWidth All(ushort width) => new(width, width, width, width, width);
}

// clay.h: Clay_BorderElementConfig
public struct BorderElementConfig
{
    public Color Color;
    public BorderWidth Width;
}

// clay.h: Clay_ElementDeclaration
public struct ElementDeclaration
{
    public LayoutConfig Layout;
    public Color BackgroundColor;
    public Color OverlayColor;
    public CornerRadius CornerRadius;
    public AspectRatioElementConfig AspectRatio;
    public ImageElementConfig Image;
    public FloatingElementConfig Floating;
    public CustomElementConfig Custom;
    public ClipElementConfig Clip;
    public BorderElementConfig Border;
    public TransitionElementConfig Transition;
    public object? UserData;
}
