// Ported from Clay (https://github.com/nicbarker/clay), (c) 2024 Nic Barker, zlib licence.
// This is an altered C# version of clay.h, not the original. See PORTING.md for the source map.

using Clay.Net.Internal;

namespace Clay.Net;

// Pointer hit-testing and scroll containers: clay.h lines 4084-4353 and 4859-4889.
public sealed partial class ClayContext
{
    // clay.h: Clay_SetPointerState. Uses the bounding boxes from the last EndLayout.
    public void SetPointerState(Vector2 position, bool isPointerDown)
    {
        pointerInfo.Position = position;
        pointerOverIds.Clear();
        EnsureTreeNodeCapacity();
        ElementList dfsBuffer = bfsBuffer;
        for (int rootIndex = layoutElementTreeRoots.Count - 1; rootIndex >= 0; --rootIndex)
        {
            dfsBuffer.Clear();
            LayoutElementTreeRoot root = layoutElementTreeRoots[rootIndex];
            dfsBuffer.Add(root.LayoutElement);
            treeNodeVisited[0] = false;
            bool found = false;
            bool skipTree = false;
            while (dfsBuffer.Count > 0)
            {
                if (treeNodeVisited[dfsBuffer.Count - 1])
                {
                    dfsBuffer.Count--;
                    continue;
                }
                treeNodeVisited[dfsBuffer.Count - 1] = true;
                LayoutElement currentElement = dfsBuffer[dfsBuffer.Count - 1];
                HashMapItem mapItem = GetHashMapItem(currentElement.Id);
                uint clipElementId = currentElement.ClipElementId;
                HashMapItem clipItem = GetHashMapItem(clipElementId);
                if (mapItem.Generation > generation)
                {
                    // Conditionally skip mouse interactions on non-exit transitions, based on user config
                    if (!currentElement.IsTextElement && currentElement.Config.Transition.Handler is not null)
                    {
                        foreach (TransitionDataInternal data in transitionDatas)
                        {
                            if (data.ElementId == currentElement.Id)
                            {
                                if (currentElement.Config.Transition.InteractionHandling == TransitionInteractionHandlingType.DisableInteractionsWhileTransitioningPosition)
                                {
                                    if (data.State is TransitionState.Exiting or TransitionState.Entering ||
                                        ((data.ActiveProperties & TransitionProperty.Position) != 0 && data.State == TransitionState.Transitioning))
                                    {
                                        skipTree = true;
                                    }
                                }
                                else if (currentElement.Config.Transition.InteractionHandling == TransitionInteractionHandlingType.AllowInteractionsWhileTransitioningPosition)
                                {
                                    if (data.State == TransitionState.Exiting)
                                    {
                                        skipTree = true;
                                    }
                                }
                            }
                        }
                    }
                    if (skipTree)
                    {
                        dfsBuffer.Count--;
                        continue;
                    }
                    BoundingBox elementBox = mapItem.BoundingBox;
                    if (PointIsInsideRect(position, elementBox) &&
                        (clipElementId == 0 || PointIsInsideRect(position, clipItem.BoundingBox) || externalScrollHandlingEnabled))
                    {
                        mapItem.OnHoverFunction?.Invoke(mapItem.ElementId, pointerInfo, mapItem.HoverFunctionUserData);
                        pointerOverIds.Add(mapItem.ElementId);
                        found = true;
                    }
                    for (int i = currentElement.ChildCount - 1; i >= 0; --i)
                    {
                        dfsBuffer.Add(currentElement.Child(i));
                        if (dfsBuffer.Count > treeNodeVisited.Length)
                        {
                            System.Array.Resize(ref treeNodeVisited, treeNodeVisited.Length * 2);
                        }
                        treeNodeVisited[dfsBuffer.Count - 1] = false;
                    }
                }
                else
                {
                    dfsBuffer.Count--;
                }
            }
            LayoutElement rootElement = root.LayoutElement;
            if (found && rootElement.Config.Floating.AttachTo != FloatingAttachToElement.None &&
                rootElement.Config.Floating.PointerCaptureMode == PointerCaptureMode.Capture)
            {
                break;
            }
        }

        if (isPointerDown)
        {
            if (pointerInfo.State == PointerDataInteractionState.PressedThisFrame)
            {
                pointerInfo.State = PointerDataInteractionState.Pressed;
            }
            else if (pointerInfo.State != PointerDataInteractionState.Pressed)
            {
                pointerInfo.State = PointerDataInteractionState.PressedThisFrame;
            }
        }
        else
        {
            if (pointerInfo.State == PointerDataInteractionState.ReleasedThisFrame)
            {
                pointerInfo.State = PointerDataInteractionState.Released;
            }
            else if (pointerInfo.State != PointerDataInteractionState.Released)
            {
                pointerInfo.State = PointerDataInteractionState.ReleasedThisFrame;
            }
        }
    }

    // clay.h: Clay__PointIsInsideRect
    private static bool PointIsInsideRect(Vector2 point, BoundingBox rect) =>
        point.X >= rect.X && point.X <= rect.X + rect.Width && point.Y >= rect.Y && point.Y <= rect.Y + rect.Height;

    // clay.h: Clay_PointerOver
    public bool PointerOver(ElementId elementId)
    {
        foreach (ElementId id in pointerOverIds)
        {
            if (id.Id == elementId.Id)
            {
                return true;
            }
        }
        return false;
    }

    // clay.h: Clay_UpdateScrollContainers
    public void UpdateScrollContainers(bool enableDragScrolling, Vector2 scrollDelta, float deltaTime)
    {
        bool isPointerActive = enableDragScrolling &&
            (pointerInfo.State == PointerDataInteractionState.Pressed || pointerInfo.State == PointerDataInteractionState.PressedThisFrame);
        // Don't apply scroll events to ancestors of the inner element
        int highestPriorityElementIndex = -1;
        ScrollContainerDataInternal? highestPriorityScrollData = null;
        for (int i = 0; i < scrollContainerDatas.Count; i++)
        {
            ScrollContainerDataInternal scrollData = scrollContainerDatas[i];
            if (!scrollData.OpenThisFrame)
            {
                // Upstream removes without revisiting index i, so the entry swapped into i is skipped this call.
                RemoveSwapback(scrollContainerDatas, i);
                continue;
            }
            scrollData.OpenThisFrame = false;
            LayoutElement scrollElement = scrollData.LayoutElement!;

            // Touch / click is released
            if (!isPointerActive && scrollData.PointerScrollActive)
            {
                float xDiff = scrollData.ScrollPosition.X - scrollData.ScrollOrigin.X;
                if (xDiff < -10 || xDiff > 10)
                {
                    scrollData.ScrollMomentum.X = (scrollData.ScrollPosition.X - scrollData.ScrollOrigin.X) / (scrollData.MomentumTime * 25);
                }
                float yDiff = scrollData.ScrollPosition.Y - scrollData.ScrollOrigin.Y;
                if (yDiff < -10 || yDiff > 10)
                {
                    scrollData.ScrollMomentum.Y = (scrollData.ScrollPosition.Y - scrollData.ScrollOrigin.Y) / (scrollData.MomentumTime * 25);
                }
                scrollData.PointerScrollActive = false;
                scrollData.PointerOrigin = default;
                scrollData.ScrollOrigin = default;
                scrollData.MomentumTime = 0;
            }

            // Apply existing momentum
            scrollData.ScrollPosition.X += scrollData.ScrollMomentum.X;
            scrollData.ScrollMomentum.X *= 0.95f;
            bool scrollOccurred = scrollDelta.X != 0 || scrollDelta.Y != 0;
            if ((scrollData.ScrollMomentum.X > -0.1f && scrollData.ScrollMomentum.X < 0.1f) || scrollOccurred)
            {
                scrollData.ScrollMomentum.X = 0;
            }
            scrollData.ScrollPosition.X = Min(Max(scrollData.ScrollPosition.X, -Max(scrollData.ContentSize.Width - scrollElement.Dimensions.Width, 0)), 0);

            scrollData.ScrollPosition.Y += scrollData.ScrollMomentum.Y;
            scrollData.ScrollMomentum.Y *= 0.95f;
            if ((scrollData.ScrollMomentum.Y > -0.1f && scrollData.ScrollMomentum.Y < 0.1f) || scrollOccurred)
            {
                scrollData.ScrollMomentum.Y = 0;
            }
            scrollData.ScrollPosition.Y = Min(Max(scrollData.ScrollPosition.Y, -Max(scrollData.ContentSize.Height - scrollElement.Dimensions.Height, 0)), 0);

            for (int j = 0; j < pointerOverIds.Count; ++j)
            {
                if (scrollElement.Id == pointerOverIds[j].Id)
                {
                    highestPriorityElementIndex = j;
                    highestPriorityScrollData = scrollData;
                }
            }
        }

        if (highestPriorityElementIndex > -1 && highestPriorityScrollData is not null)
        {
            ScrollContainerDataInternal data = highestPriorityScrollData;
            LayoutElement scrollElement = data.LayoutElement!;
            ClipElementConfig clipConfig = scrollElement.Config.Clip;
            bool canScrollVertically = clipConfig.Vertical && data.ContentSize.Height > scrollElement.Dimensions.Height;
            bool canScrollHorizontally = clipConfig.Horizontal && data.ContentSize.Width > scrollElement.Dimensions.Width;
            // Handle wheel scroll
            if (canScrollVertically)
            {
                data.ScrollPosition.Y = data.ScrollPosition.Y + scrollDelta.Y * 10;
            }
            if (canScrollHorizontally)
            {
                data.ScrollPosition.X = data.ScrollPosition.X + scrollDelta.X * 10;
            }
            // Handle click / touch scroll
            if (isPointerActive)
            {
                data.ScrollMomentum = default;
                if (!data.PointerScrollActive)
                {
                    data.PointerOrigin = pointerInfo.Position;
                    data.ScrollOrigin = data.ScrollPosition;
                    data.PointerScrollActive = true;
                }
                else
                {
                    float scrollDeltaX = 0, scrollDeltaY = 0;
                    if (canScrollHorizontally)
                    {
                        float oldXScrollPosition = data.ScrollPosition.X;
                        data.ScrollPosition.X = data.ScrollOrigin.X + (pointerInfo.Position.X - data.PointerOrigin.X);
                        data.ScrollPosition.X = Max(Min(data.ScrollPosition.X, 0), -(data.ContentSize.Width - data.BoundingBox.Width));
                        scrollDeltaX = data.ScrollPosition.X - oldXScrollPosition;
                    }
                    if (canScrollVertically)
                    {
                        float oldYScrollPosition = data.ScrollPosition.Y;
                        data.ScrollPosition.Y = data.ScrollOrigin.Y + (pointerInfo.Position.Y - data.PointerOrigin.Y);
                        data.ScrollPosition.Y = Max(Min(data.ScrollPosition.Y, 0), -(data.ContentSize.Height - data.BoundingBox.Height));
                        scrollDeltaY = data.ScrollPosition.Y - oldYScrollPosition;
                    }
                    if (scrollDeltaX > -0.1f && scrollDeltaX < 0.1f && scrollDeltaY > -0.1f && scrollDeltaY < 0.1f && data.MomentumTime > 0.15f)
                    {
                        data.MomentumTime = 0;
                        data.PointerOrigin = pointerInfo.Position;
                        data.ScrollOrigin = data.ScrollPosition;
                    }
                    else
                    {
                        data.MomentumTime += deltaTime;
                    }
                }
            }
            // Clamp any changes to scroll position to the maximum size of the contents
            if (canScrollVertically)
            {
                data.ScrollPosition.Y = Max(Min(data.ScrollPosition.Y, 0), -(data.ContentSize.Height - scrollElement.Dimensions.Height));
            }
            if (canScrollHorizontally)
            {
                data.ScrollPosition.X = Max(Min(data.ScrollPosition.X, 0), -(data.ContentSize.Width - scrollElement.Dimensions.Width));
            }
        }
    }

    // clay.h: Clay_GetScrollContainerData
    public ScrollContainerData GetScrollContainerData(ElementId id)
    {
        foreach (ScrollContainerDataInternal data in scrollContainerDatas)
        {
            if (data.ElementId == id.Id)
            {
                if (data.LayoutElement is null) // This can happen on the first frame before a scroll container is declared
                {
                    return default;
                }
                return new ScrollContainerData(
                    data.ScrollPosition,
                    new Dimensions(data.BoundingBox.Width, data.BoundingBox.Height),
                    data.ContentSize,
                    data.LayoutElement.Config.Clip,
                    true);
            }
        }
        return default;
    }

    // Replaces writing through Clay_ScrollContainerData.scrollPosition (a pointer upstream).
    public bool SetScrollPosition(ElementId id, Vector2 scrollPosition)
    {
        foreach (ScrollContainerDataInternal data in scrollContainerDatas)
        {
            if (data.ElementId == id.Id)
            {
                data.ScrollPosition = scrollPosition;
                return true;
            }
        }
        return false;
    }

    // clay.c (fork export): Clay_ClearScrollContainers. Forgets all retained scroll state.
    public void ClearScrollContainers() => scrollContainerDatas.Clear();
}
