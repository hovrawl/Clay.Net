// Ported from Clay (https://github.com/nicbarker/clay), (c) 2024 Nic Barker, zlib licence.
// This is an altered C# version of clay.h, not the original. See PORTING.md for the source map.

using Clay.Net.Internal;

namespace Clay.Net;

// Grow / shrink / percent sizing: clay.h lines 2272-2513.
public sealed partial class ClayContext
{
    // Counts layouts where upstream Clay would not terminate (PORTING.md D5). Parity tests use it to
    // skip the native run, which would hang.
    internal int upstreamHangGuardTrips;

    // clay.h: Clay__GetElementSizing
    private static SizingAxis GetElementSizing(LayoutElement element, bool xAxis)
    {
        if (element.IsTextElement)
        {
            return default;
        }
        return xAxis ? element.Config.Layout.Sizing.Width : element.Config.Layout.Sizing.Height;
    }

    private static ref float AxisSize(LayoutElement element, bool xAxis) =>
        ref xAxis ? ref element.Dimensions.Width : ref element.Dimensions.Height;

    // clay.h: Clay__SizeContainersAlongAxis
    private void SizeContainersAlongAxis(bool xAxis, ElementList? textElementsOut, ElementList? aspectRatioElementsOut)
    {
        ElementList resizableContainerBuffer = this.resizableContainerBuffer;
        for (int rootIndex = 0; rootIndex < layoutElementTreeRoots.Count; ++rootIndex)
        {
            bfsBuffer.Clear();
            LayoutElementTreeRoot root = layoutElementTreeRoots[rootIndex];
            LayoutElement rootElement = root.LayoutElement;
            bfsBuffer.Add(rootElement);

            // Size floating containers to their parents
            if (rootElement.Config.Floating.AttachTo != FloatingAttachToElement.None)
            {
                HashMapItem parentItem = GetHashMapItem(rootElement.Config.Floating.ParentId);
                if (parentItem != defaultHashMapItem && parentItem.LayoutElement is { } parentLayoutElement)
                {
                    switch (rootElement.Config.Layout.Sizing.Width.Type)
                    {
                        case SizingType.Grow:
                            rootElement.Dimensions.Width = parentLayoutElement.Dimensions.Width;
                            break;
                        case SizingType.Percent:
                            rootElement.Dimensions.Width = parentLayoutElement.Dimensions.Width * rootElement.Config.Layout.Sizing.Width.Percent;
                            break;
                    }
                    switch (rootElement.Config.Layout.Sizing.Height.Type)
                    {
                        case SizingType.Grow:
                            rootElement.Dimensions.Height = parentLayoutElement.Dimensions.Height;
                            break;
                        case SizingType.Percent:
                            rootElement.Dimensions.Height = parentLayoutElement.Dimensions.Height * rootElement.Config.Layout.Sizing.Height.Percent;
                            break;
                    }
                }
            }

            if (rootElement.Config.Layout.Sizing.Width.Type != SizingType.Percent)
            {
                rootElement.Dimensions.Width = Min(Max(rootElement.Dimensions.Width, rootElement.Config.Layout.Sizing.Width.Min), rootElement.Config.Layout.Sizing.Width.Max);
            }
            if (rootElement.Config.Layout.Sizing.Height.Type != SizingType.Percent)
            {
                rootElement.Dimensions.Height = Min(Max(rootElement.Dimensions.Height, rootElement.Config.Layout.Sizing.Height.Min), rootElement.Config.Layout.Sizing.Height.Max);
            }

            for (int i = 0; i < bfsBuffer.Count; ++i)
            {
                LayoutElement parent = bfsBuffer[i];
                ref LayoutConfig parentLayoutConfig = ref parent.Config.Layout;
                int growContainerCount = 0;
                float parentSize = xAxis ? parent.Dimensions.Width : parent.Dimensions.Height;
                float parentPadding = xAxis
                    ? parentLayoutConfig.Padding.Left + parentLayoutConfig.Padding.Right
                    : parentLayoutConfig.Padding.Top + parentLayoutConfig.Padding.Bottom;
                float innerContentSize = 0, totalPaddingAndChildGaps = parentPadding;
                bool sizingAlongAxis = (xAxis && parentLayoutConfig.LayoutDirection == LayoutDirection.LeftToRight) ||
                                       (!xAxis && parentLayoutConfig.LayoutDirection == LayoutDirection.TopToBottom);
                resizableContainerBuffer.Clear();
                float parentChildGap = parentLayoutConfig.ChildGap;
                bool isFirstChild = true;

                for (int childOffset = 0; childOffset < parent.ChildCount; childOffset++)
                {
                    LayoutElement childElement = parent.Child(childOffset);
                    SizingAxis childSizing = GetElementSizing(childElement, xAxis);
                    float childSize = xAxis ? childElement.Dimensions.Width : childElement.Dimensions.Height;

                    if (textElementsOut is not null && childElement.IsTextElement)
                    {
                        textElementsOut.Add(childElement);
                    }
                    else if (childElement.ChildCount > 0)
                    {
                        bfsBuffer.Add(childElement);
                    }

                    if (!childElement.IsTextElement && aspectRatioElementsOut is not null && childElement.Config.AspectRatio.AspectRatio != 0)
                    {
                        aspectRatioElementsOut.Add(childElement);
                    }

                    // Note: setting isFirstChild = false is skipped here
                    if (childElement.Exiting)
                    {
                        continue;
                    }

                    if (childSizing.Type != SizingType.Percent
                        && childSizing.Type != SizingType.Fixed
                        && (!childElement.IsTextElement || childElement.TextConfig.WrapMode == TextWrapMode.Words))
                    {
                        resizableContainerBuffer.Add(childElement);
                    }

                    if (sizingAlongAxis)
                    {
                        innerContentSize += childSizing.Type == SizingType.Percent ? 0 : childSize;
                        if (childSizing.Type == SizingType.Grow)
                        {
                            growContainerCount++;
                        }
                        if (!isFirstChild)
                        {
                            innerContentSize += parentChildGap; // For children after index 0, the childAxisOffset is the gap from the previous child
                            totalPaddingAndChildGaps += parentChildGap;
                        }
                    }
                    else
                    {
                        innerContentSize = Max(childSize, innerContentSize);
                    }
                    isFirstChild = false;
                }

                // Expand percentage containers to size
                for (int childOffset = 0; childOffset < parent.ChildCount; childOffset++)
                {
                    LayoutElement childElement = parent.Child(childOffset);
                    SizingAxis childSizing = GetElementSizing(childElement, xAxis);
                    if (childSizing.Type == SizingType.Percent)
                    {
                        ref float childSize = ref AxisSize(childElement, xAxis);
                        childSize = (parentSize - totalPaddingAndChildGaps) * childSizing.Percent;
                        if (sizingAlongAxis)
                        {
                            innerContentSize += childSize;
                        }
                        UpdateAspectRatioBox(childElement);
                    }
                }

                if (sizingAlongAxis)
                {
                    float sizeToDistribute = parentSize - parentPadding - innerContentSize;
                    // The content is too large, compress the children as much as possible
                    if (sizeToDistribute < 0)
                    {
                        // If the parent clips content in this axis direction, don't compress children, just leave them alone
                        if ((xAxis && parent.Config.Clip.Horizontal) || (!xAxis && parent.Config.Clip.Vertical))
                        {
                            continue;
                        }
                        // Scrolling containers preferentially compress before others
                        while (sizeToDistribute < -Epsilon && resizableContainerBuffer.Count > 0)
                        {
                            float largest = 0;
                            float secondLargest = 0;
                            float widthToAdd = sizeToDistribute;
                            for (int childIndex = 0; childIndex < resizableContainerBuffer.Count; childIndex++)
                            {
                                LayoutElement child = resizableContainerBuffer[childIndex];
                                float childSize = xAxis ? child.Dimensions.Width : child.Dimensions.Height;
                                if (FloatEqual(childSize, largest))
                                {
                                    continue;
                                }
                                if (childSize > largest)
                                {
                                    secondLargest = largest;
                                    largest = childSize;
                                }
                                if (childSize < largest)
                                {
                                    secondLargest = Max(secondLargest, childSize);
                                    widthToAdd = secondLargest - largest;
                                }
                            }
                            widthToAdd = Max(widthToAdd, sizeToDistribute / resizableContainerBuffer.Count);
                            float distributeBefore = sizeToDistribute;
                            int countBefore = resizableContainerBuffer.Count;
                            for (int childIndex = 0; childIndex < resizableContainerBuffer.Count; childIndex++)
                            {
                                LayoutElement child = resizableContainerBuffer[childIndex];
                                ref float childSize = ref AxisSize(child, xAxis);
                                float minSize = xAxis ? child.MinDimensions.Width : child.MinDimensions.Height;
                                float previousWidth = childSize;
                                if (FloatEqual(childSize, largest))
                                {
                                    childSize += widthToAdd;
                                    if (childSize <= minSize)
                                    {
                                        childSize = minSize;
                                        resizableContainerBuffer.RemoveSwapback(childIndex--);
                                    }
                                    sizeToDistribute -= childSize - previousWidth;
                                }
                            }
                            if (sizeToDistribute == distributeBefore && resizableContainerBuffer.Count == countBefore)
                            {
                                // PORTING.md D5: an iteration that changes nothing repeats forever upstream. This happens
                                // when a resizable child has a negative size (e.g. a percent child of a parent smaller
                                // than its own padding): it pins widthToAdd at zero or matches no child at all.
                                upstreamHangGuardTrips++;
                                break;
                            }
                        }
                    }
                    // The content is too small, allow SIZING_GROW containers to expand
                    else if (sizeToDistribute > 0 && growContainerCount > 0)
                    {
                        for (int childIndex = 0; childIndex < resizableContainerBuffer.Count; childIndex++)
                        {
                            LayoutElement child = resizableContainerBuffer[childIndex];
                            if (GetElementSizing(child, xAxis).Type != SizingType.Grow)
                            {
                                resizableContainerBuffer.RemoveSwapback(childIndex--);
                            }
                        }
                        while (sizeToDistribute > Epsilon && resizableContainerBuffer.Count > 0)
                        {
                            float smallest = MaxFloat;
                            float secondSmallest = MaxFloat;
                            float widthToAdd = sizeToDistribute;
                            for (int childIndex = 0; childIndex < resizableContainerBuffer.Count; childIndex++)
                            {
                                LayoutElement child = resizableContainerBuffer[childIndex];
                                float childSize = xAxis ? child.Dimensions.Width : child.Dimensions.Height;
                                if (FloatEqual(childSize, smallest))
                                {
                                    continue;
                                }
                                if (childSize < smallest)
                                {
                                    secondSmallest = smallest;
                                    smallest = childSize;
                                }
                                if (childSize > smallest)
                                {
                                    secondSmallest = Min(secondSmallest, childSize);
                                    widthToAdd = secondSmallest - smallest;
                                }
                            }
                            widthToAdd = Min(widthToAdd, sizeToDistribute / resizableContainerBuffer.Count);
                            float distributeBefore = sizeToDistribute;
                            int countBefore = resizableContainerBuffer.Count;
                            for (int childIndex = 0; childIndex < resizableContainerBuffer.Count; childIndex++)
                            {
                                LayoutElement child = resizableContainerBuffer[childIndex];
                                ref float childSize = ref AxisSize(child, xAxis);
                                float maxSize = GetElementSizing(child, xAxis).Max;
                                float previousWidth = childSize;
                                if (FloatEqual(childSize, smallest))
                                {
                                    childSize += widthToAdd;
                                    if (childSize >= maxSize)
                                    {
                                        childSize = maxSize;
                                        resizableContainerBuffer.RemoveSwapback(childIndex--);
                                    }
                                    sizeToDistribute -= childSize - previousWidth;
                                }
                            }
                            if (sizeToDistribute == distributeBefore && resizableContainerBuffer.Count == countBefore)
                            {
                                upstreamHangGuardTrips++; // PORTING.md D5
                                break;
                            }
                        }
                    }
                }
                // Sizing along the non layout axis ("off axis")
                else
                {
                    for (int childOffset = 0; childOffset < resizableContainerBuffer.Count; childOffset++)
                    {
                        LayoutElement childElement = resizableContainerBuffer[childOffset];
                        SizingAxis childSizing = GetElementSizing(childElement, xAxis);
                        float minSize = xAxis ? childElement.MinDimensions.Width : childElement.MinDimensions.Height;
                        ref float childSize = ref AxisSize(childElement, xAxis);
                        float maxSize = parentSize - parentPadding;
                        // If we're laying out the children of a scroll panel, grow containers expand to the size of the inner content, not the outer container
                        if ((xAxis && parent.Config.Clip.Horizontal) || (!xAxis && parent.Config.Clip.Vertical))
                        {
                            maxSize = Max(maxSize, innerContentSize);
                        }
                        if (childSizing.Type == SizingType.Grow)
                        {
                            childSize = Min(maxSize, childSizing.Max);
                        }
                        childSize = Max(minSize, Min(childSize, maxSize));
                    }
                }
            }
        }
    }
}
