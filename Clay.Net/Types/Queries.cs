// Ported from Clay (https://github.com/nicbarker/clay), (c) 2024 Nic Barker, zlib licence.
// This is an altered C# version of clay.h, not the original. See PORTING.md for the source map.

namespace Clay.Net;

// clay.h: Clay_ElementData
public readonly record struct ElementData(BoundingBox BoundingBox, bool Found);

// clay.h: Clay_ScrollContainerData. Upstream hands out a pointer to the scroll position; here use
// ClayContext.SetScrollPosition to change it.
public readonly record struct ScrollContainerData(
    Vector2 ScrollPosition,
    Dimensions ScrollContainerDimensions,
    Dimensions ContentDimensions,
    ClipElementConfig Config,
    bool Found);

// clay.h: Clay_PointerDataInteractionState
public enum PointerDataInteractionState : byte
{
    PressedThisFrame,
    Pressed,
    ReleasedThisFrame,
    Released,
}

// clay.h: Clay_PointerData
public record struct PointerData(Vector2 Position, PointerDataInteractionState State);

public delegate void OnHoverFunction(ElementId elementId, PointerData pointerInfo, object? userData);
