// Ported from Clay (https://github.com/nicbarker/clay), (c) 2024 Nic Barker, zlib licence.
// This is an altered C# version of clay.h, not the original. See PORTING.md for the source map.

namespace Clay.Net.Internal;

// clay.h: Clay_LayoutElementHashMapItem. Persistent across frames; keyed by element id.
internal sealed class HashMapItem
{
    public BoundingBox BoundingBox;
    public ElementId ElementId;
    public LayoutElement? LayoutElement;
    public OnHoverFunction? OnHoverFunction;
    public object? HoverFunctionUserData;
    public uint Generation;
    public bool AppearedThisFrame;
}

// clay.h: Clay__ScrollContainerDataInternal
internal sealed class ScrollContainerDataInternal
{
    public LayoutElement? LayoutElement;
    public BoundingBox BoundingBox;
    public Dimensions ContentSize;
    public Vector2 ScrollOrigin;
    public Vector2 PointerOrigin;
    public Vector2 ScrollMomentum;
    public Vector2 ScrollPosition;
    public Vector2 PreviousDelta;
    public float MomentumTime;
    public uint ElementId;
    public bool OpenThisFrame;
    public bool PointerScrollActive;
}

// clay.h: Clay__TransitionDataInternal
internal sealed class TransitionDataInternal
{
    public TransitionData InitialState;
    public TransitionData CurrentState;
    public TransitionData TargetState;
    public LayoutElement ElementThisFrame = null!;
    public Vector2 OldParentRelativePosition;
    public uint ElementId;
    public uint ParentId;
    public int SiblingIndex;
    public float ElapsedTime;
    public TransitionState State;
    public bool TransitionOut;
    public bool Reparented;
    public TransitionProperty ActiveProperties;
}

// clay.h: Clay__MeasuredWord. Upstream links words through "next" indices; the port keeps an array per item.
internal struct MeasuredWord
{
    public int StartOffset;
    public int Length; // 0 means a newline
    public float Width;
}

// clay.h: Clay__MeasureTextCacheItem
internal sealed class MeasureTextCacheItem
{
    public Dimensions UnwrappedDimensions;
    public MeasuredWord[] Words = [];
    public int WordCount;
    public float MinWidth;
    public bool ContainsNewlines;
    public uint Generation;
}

internal readonly record struct MeasureTextCacheKey(string Text, ushort FontId, ushort FontSize, ushort LetterSpacing);

// clay.h: Clay__LayoutElementTreeNode
internal struct LayoutElementTreeNode
{
    public LayoutElement LayoutElement;
    public Vector2 Position;
    public Vector2 NextChildOffset;
}

// clay.h: Clay__LayoutElementTreeRoot (pointerOffset is always zero upstream and is dropped).
internal struct LayoutElementTreeRoot
{
    public LayoutElement LayoutElement;
    public uint ParentId;
    public uint ClipElementId;
    public short ZIndex;
}
