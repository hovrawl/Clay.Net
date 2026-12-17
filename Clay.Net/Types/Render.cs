// Ported from Clay (https://github.com/nicbarker/clay), (c) 2024 Nic Barker, zlib licence.
// This is an altered C# version of clay.h, not the original. See PORTING.md for the source map.

namespace Clay.Net;

// clay.h: Clay_RenderCommandType
public enum RenderCommandType : byte
{
    None,
    Rectangle,
    Border,
    Text,
    Image,
    ScissorStart,
    ScissorEnd,
    OverlayColorStart,
    OverlayColorEnd,
    Custom,
}

// clay.h: Clay_TextRenderData
public struct TextRenderData
{
    public TextSlice StringContents;
    public Color TextColor;
    public ushort FontId;
    public ushort FontSize;
    public ushort LetterSpacing;
    public ushort LineHeight;
}

// clay.h: Clay_RenderData. Upstream is a union; here every member has its own field and only the one
// matching CommandType is meaningful (Rectangle also carries IMAGE/CUSTOM background + radius).
public struct RenderData
{
    // RECTANGLE, IMAGE, CUSTOM
    public Color BackgroundColor;
    // RECTANGLE, IMAGE, CUSTOM, BORDER
    public CornerRadius CornerRadius;
    // TEXT
    public TextRenderData Text;
    // IMAGE
    public object? ImageData;
    // CUSTOM
    public object? CustomData;
    // BORDER
    public Color BorderColor;
    public BorderWidth BorderWidth;
    // SCISSOR_START / SCISSOR_END
    public bool ClipHorizontal;
    public bool ClipVertical;
    // OVERLAY_COLOR_START
    public Color OverlayColor;
}

// clay.h: Clay_RenderCommand
public struct RenderCommand
{
    public BoundingBox BoundingBox;
    public RenderData RenderData;
    public object? UserData;
    public uint Id;
    public short ZIndex;
    public RenderCommandType CommandType;
}
