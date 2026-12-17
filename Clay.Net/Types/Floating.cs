// Ported from Clay (https://github.com/nicbarker/clay), (c) 2024 Nic Barker, zlib licence.
// This is an altered C# version of clay.h, not the original. See PORTING.md for the source map.

namespace Clay.Net;

// clay.h: Clay_FloatingAttachPointType
public enum FloatingAttachPointType : byte
{
    LeftTop,
    LeftCenter,
    LeftBottom,
    CenterTop,
    CenterCenter,
    CenterBottom,
    RightTop,
    RightCenter,
    RightBottom,
}

// clay.h: Clay_FloatingAttachPoints
public record struct FloatingAttachPoints(FloatingAttachPointType Element, FloatingAttachPointType Parent);

// clay.h: Clay_PointerCaptureMode
public enum PointerCaptureMode : byte
{
    Capture, // (default)
    Passthrough,
}

// clay.h: Clay_FloatingAttachToElement
public enum FloatingAttachToElement : byte
{
    None, // (default) not floating.
    Parent,
    ElementWithId,
    Root,
}

// clay.h: Clay_FloatingClipToElement
public enum FloatingClipToElement : byte
{
    None, // (default)
    AttachedParent,
}

// clay.h: Clay_FloatingElementConfig
public struct FloatingElementConfig
{
    public Vector2 Offset;
    public Dimensions Expand;
    public uint ParentId;
    public short ZIndex;
    public FloatingAttachPoints AttachPoints;
    public PointerCaptureMode PointerCaptureMode;
    public FloatingAttachToElement AttachTo;
    public FloatingClipToElement ClipTo;
}
