// Ported from Clay (https://github.com/nicbarker/clay), (c) 2024 Nic Barker, zlib licence.
// This is an altered C# version of clay.h, not the original. See PORTING.md for the source map.

using System;
using Clay.Net.Internal;

namespace Clay.Net;

// Final layout pass: clay.h lines 2546-3194 (Clay__AddRenderCommand, Clay__ElementIsOffscreen,
// Clay__CalculateFinalLayout).
public sealed partial class ClayContext
{
    private static readonly LayoutConfig DefaultLayout = default; // clay.h: CLAY_LAYOUT_DEFAULT

    // clay.h: Clay__AddRenderCommand
    private void AddRenderCommand(in RenderCommand renderCommand) => renderCommands.Add(renderCommand);

    // clay.h: Clay__BorderHasAnyWidth
    private static bool BorderHasAnyWidth(in BorderElementConfig borderConfig) =>
        borderConfig.Width.BetweenChildren > 0 || borderConfig.Width.Left > 0 || borderConfig.Width.Right > 0 ||
        borderConfig.Width.Top > 0 || borderConfig.Width.Bottom > 0;

    // clay.h: Clay__ElementIsOffscreen
    private bool ElementIsOffscreen(in BoundingBox boundingBox)
    {
        if (disableCulling)
        {
            return false;
        }
        return boundingBox.X > layoutDimensions.Width ||
               boundingBox.Y > layoutDimensions.Height ||
               boundingBox.X + boundingBox.Width < 0 ||
               boundingBox.Y + boundingBox.Height < 0;
    }

    private void EnsureTreeNodeCapacity()
    {
        int needed = layoutElementCount + layoutElementTreeRoots.Count + 1;
        if (treeNodes.Length < needed)
        {
            int size = Math.Max(needed, treeNodes.Length * 2);
            Array.Resize(ref treeNodes, size);
            Array.Resize(ref treeNodeVisited, size);
        }
    }

    // clay.h: Clay__CalculateFinalLayout
    private void CalculateFinalLayout(float deltaTime, bool useStoredBoundingBoxes, bool generateRenderCommands)
    {
        _ = deltaTime;
        // Calculate sizing along the X axis
        ElementList textElements = textElementsBuffer;
        textElements.Clear();
        ElementList aspectRatioElements = aspectRatioElementsBuffer;
        aspectRatioElements.Clear();
        SizeContainersAlongAxis(true, textElements, aspectRatioElements);

        // Wrap text
        WrapText(textElements);

        // Scale vertical heights according to aspect ratio
        for (int i = 0; i < aspectRatioElements.Count; ++i)
        {
            LayoutElement aspectElement = aspectRatioElements[i];
            aspectElement.Dimensions.Height = (1 / aspectElement.Config.AspectRatio.AspectRatio) * aspectElement.Dimensions.Width;
            aspectElement.Config.Layout.Sizing.Height.Max = aspectElement.Dimensions.Height;
        }

        // Propagate effect of text wrapping, aspect scaling etc. on height of parents
        EnsureTreeNodeCapacity();
        LayoutElementTreeNode[] dfsBuffer = treeNodes;
        int dfsLength = 0;
        for (int i = 0; i < layoutElementTreeRoots.Count; ++i)
        {
            treeNodeVisited[dfsLength] = false;
            dfsBuffer[dfsLength++] = new LayoutElementTreeNode { LayoutElement = layoutElementTreeRoots[i].LayoutElement };
        }
        while (dfsLength > 0)
        {
            LayoutElement currentElement = dfsBuffer[dfsLength - 1].LayoutElement;
            if (!treeNodeVisited[dfsLength - 1])
            {
                treeNodeVisited[dfsLength - 1] = true;
                // If the element has no children or is the container for a text element, don't bother inspecting it
                if (currentElement.IsTextElement || currentElement.ChildCount == 0)
                {
                    dfsLength--;
                    continue;
                }
                // Add the children to the DFS buffer
                for (int i = 0; i < currentElement.ChildCount; i++)
                {
                    treeNodeVisited[dfsLength] = false;
                    dfsBuffer[dfsLength++] = new LayoutElementTreeNode { LayoutElement = currentElement.Child(i) };
                }
                continue;
            }
            dfsLength--;

            // DFS node has been visited, this is on the way back up to the root
            ref LayoutConfig layoutConfig = ref currentElement.Config.Layout;
            if (layoutConfig.LayoutDirection == LayoutDirection.LeftToRight)
            {
                // Resize any parent containers that have grown in height along their non layout axis
                for (int j = 0; j < currentElement.ChildCount; ++j)
                {
                    LayoutElement childElement = currentElement.Child(j);
                    float childHeightWithPadding = Max(childElement.Dimensions.Height + layoutConfig.Padding.Top + layoutConfig.Padding.Bottom, currentElement.Dimensions.Height);
                    currentElement.Dimensions.Height = Min(Max(childHeightWithPadding, layoutConfig.Sizing.Height.Min), layoutConfig.Sizing.Height.Max);
                }
            }
            else if (layoutConfig.LayoutDirection == LayoutDirection.TopToBottom)
            {
                // Resizing along the layout axis
                float contentHeight = layoutConfig.Padding.Top + layoutConfig.Padding.Bottom;
                for (int j = 0; j < currentElement.ChildCount; ++j)
                {
                    contentHeight += currentElement.Child(j).Dimensions.Height;
                }
                contentHeight += Math.Max(currentElement.ChildCount - 1, 0) * layoutConfig.ChildGap;
                currentElement.Dimensions.Height = Min(Max(contentHeight, layoutConfig.Sizing.Height.Min), layoutConfig.Sizing.Height.Max);
            }
        }

        // Calculate sizing along the Y axis
        SizeContainersAlongAxis(false, null, null);

        // Scale horizontal widths according to aspect ratio
        for (int i = 0; i < aspectRatioElements.Count; ++i)
        {
            LayoutElement aspectElement = aspectRatioElements[i];
            aspectElement.Dimensions.Width = aspectElement.Config.AspectRatio.AspectRatio * aspectElement.Dimensions.Height;
        }

        // Sort tree roots by z-index (upstream: bubble sort, which is stable)
        int sortMax = layoutElementTreeRoots.Count - 1;
        while (sortMax > 0)
        {
            for (int i = 0; i < sortMax; ++i)
            {
                LayoutElementTreeRoot current = layoutElementTreeRoots[i];
                LayoutElementTreeRoot next = layoutElementTreeRoots[i + 1];
                if (next.ZIndex < current.ZIndex)
                {
                    layoutElementTreeRoots[i] = next;
                    layoutElementTreeRoots[i + 1] = current;
                }
            }
            sortMax--;
        }

        // Calculate final positions and generate render commands
        renderCommands.Clear();
        dfsLength = 0;
        for (int rootIndex = 0; rootIndex < layoutElementTreeRoots.Count; ++rootIndex)
        {
            dfsLength = 0;
            LayoutElementTreeRoot root = layoutElementTreeRoots[rootIndex];
            LayoutElement rootElement = root.LayoutElement;
            Vector2 rootPosition = default;
            HashMapItem parentHashMapItem = GetHashMapItem(root.ParentId);

            // Position root floating containers
            if (rootElement.Config.Floating.AttachTo != FloatingAttachToElement.None)
            {
                ref FloatingElementConfig config = ref rootElement.Config.Floating;
                Dimensions rootDimensions = rootElement.Dimensions;
                BoundingBox parentBoundingBox = parentHashMapItem.BoundingBox;
                Vector2 targetAttachPosition = default;
                switch (config.AttachPoints.Parent)
                {
                    case FloatingAttachPointType.LeftTop:
                    case FloatingAttachPointType.LeftCenter:
                    case FloatingAttachPointType.LeftBottom: targetAttachPosition.X = parentBoundingBox.X; break;
                    case FloatingAttachPointType.CenterTop:
                    case FloatingAttachPointType.CenterCenter:
                    case FloatingAttachPointType.CenterBottom: targetAttachPosition.X = parentBoundingBox.X + parentBoundingBox.Width / 2; break;
                    case FloatingAttachPointType.RightTop:
                    case FloatingAttachPointType.RightCenter:
                    case FloatingAttachPointType.RightBottom: targetAttachPosition.X = parentBoundingBox.X + parentBoundingBox.Width; break;
                }
                switch (config.AttachPoints.Element)
                {
                    case FloatingAttachPointType.CenterTop:
                    case FloatingAttachPointType.CenterCenter:
                    case FloatingAttachPointType.CenterBottom: targetAttachPosition.X -= rootDimensions.Width / 2; break;
                    case FloatingAttachPointType.RightTop:
                    case FloatingAttachPointType.RightCenter:
                    case FloatingAttachPointType.RightBottom: targetAttachPosition.X -= rootDimensions.Width; break;
                }
                switch (config.AttachPoints.Parent)
                {
                    case FloatingAttachPointType.LeftTop:
                    case FloatingAttachPointType.RightTop:
                    case FloatingAttachPointType.CenterTop: targetAttachPosition.Y = parentBoundingBox.Y; break;
                    case FloatingAttachPointType.LeftCenter:
                    case FloatingAttachPointType.CenterCenter:
                    case FloatingAttachPointType.RightCenter: targetAttachPosition.Y = parentBoundingBox.Y + parentBoundingBox.Height / 2; break;
                    case FloatingAttachPointType.LeftBottom:
                    case FloatingAttachPointType.CenterBottom:
                    case FloatingAttachPointType.RightBottom: targetAttachPosition.Y = parentBoundingBox.Y + parentBoundingBox.Height; break;
                }
                switch (config.AttachPoints.Element)
                {
                    case FloatingAttachPointType.LeftCenter:
                    case FloatingAttachPointType.CenterCenter:
                    case FloatingAttachPointType.RightCenter: targetAttachPosition.Y -= rootDimensions.Height / 2; break;
                    case FloatingAttachPointType.LeftBottom:
                    case FloatingAttachPointType.CenterBottom:
                    case FloatingAttachPointType.RightBottom: targetAttachPosition.Y -= rootDimensions.Height; break;
                }
                targetAttachPosition.X += config.Offset.X;
                targetAttachPosition.Y += config.Offset.Y;
                rootPosition = targetAttachPosition;
            }

            if (root.ClipElementId != 0)
            {
                HashMapItem clipHashMapItem = GetHashMapItem(root.ClipElementId);
                if (!ElementIsOffscreen(clipHashMapItem.BoundingBox))
                {
                    // Floating elements that are attached to scrolling contents won't be correctly positioned if external scroll handling is enabled, fix here
                    if (externalScrollHandlingEnabled && clipHashMapItem.LayoutElement is { } clipElement)
                    {
                        if (clipElement.Config.Clip.Horizontal)
                        {
                            rootPosition.X += clipElement.Config.Clip.ChildOffset.X;
                        }
                        if (clipElement.Config.Clip.Vertical)
                        {
                            rootPosition.Y += clipElement.Config.Clip.ChildOffset.Y;
                        }
                    }
                    if (generateRenderCommands)
                    {
                        AddRenderCommand(new RenderCommand
                        {
                            BoundingBox = clipHashMapItem.BoundingBox,
                            Id = Hashing.HashNumber(rootElement.Id, (uint)(rootElement.ChildCount + 10)).Id, // TODO need a better strategy for managing derived ids
                            ZIndex = root.ZIndex,
                            CommandType = RenderCommandType.ScissorStart,
                        });
                    }
                }
            }

            dfsBuffer[dfsLength++] = new LayoutElementTreeNode
            {
                LayoutElement = rootElement,
                Position = rootPosition,
                NextChildOffset = new Vector2(rootElement.Config.Layout.Padding.Left, rootElement.Config.Layout.Padding.Top),
            };
            treeNodeVisited[0] = false;

            while (dfsLength > 0)
            {
                ref LayoutElementTreeNode currentElementTreeNode = ref dfsBuffer[dfsLength - 1];
                LayoutElement currentElement = currentElementTreeNode.LayoutElement;
                ref readonly LayoutConfig layoutConfig = ref currentElement.IsTextElement ? ref DefaultLayout : ref currentElement.Config.Layout;
                Vector2 scrollOffset = default;

                // DFS is returning back upwards
                if (treeNodeVisited[dfsLength - 1])
                {
                    if (currentElement.IsTextElement)
                    {
                        dfsLength--;
                        continue;
                    }
                    HashMapItem currentElementData = GetHashMapItem(currentElement.Id);
                    if (generateRenderCommands && !ElementIsOffscreen(currentElementData.BoundingBox))
                    {
                        bool closeClipElement = false;
                        if (currentElement.Config.Clip.Horizontal || currentElement.Config.Clip.Vertical)
                        {
                            closeClipElement = true;
                            foreach (ScrollContainerDataInternal mapping in scrollContainerDatas)
                            {
                                if (mapping.LayoutElement == currentElement)
                                {
                                    scrollOffset = currentElement.Config.Clip.ChildOffset;
                                    if (externalScrollHandlingEnabled)
                                    {
                                        scrollOffset = default;
                                    }
                                    break;
                                }
                            }
                        }

                        if (BorderHasAnyWidth(currentElement.Config.Border))
                        {
                            BoundingBox currentElementBoundingBox = currentElementData.BoundingBox;
                            ref BorderElementConfig borderConfig = ref currentElement.Config.Border;
                            AddRenderCommand(new RenderCommand
                            {
                                BoundingBox = currentElementBoundingBox,
                                RenderData = new RenderData
                                {
                                    BorderColor = borderConfig.Color,
                                    CornerRadius = currentElement.Config.CornerRadius,
                                    BorderWidth = borderConfig.Width,
                                },
                                UserData = currentElement.Config.UserData,
                                Id = Hashing.HashNumber(currentElement.Id, (uint)currentElement.ChildCount).Id,
                                CommandType = RenderCommandType.Border,
                            });
                            if (borderConfig.Width.BetweenChildren > 0 && borderConfig.Color.A > 0)
                            {
                                float halfGap = layoutConfig.ChildGap / 2; // integer division upstream
                                float halfWidth = borderConfig.Width.BetweenChildren / 2; // integer division upstream
                                Vector2 borderOffset = new(layoutConfig.Padding.Left - halfGap, layoutConfig.Padding.Top - halfGap);
                                if (layoutConfig.LayoutDirection == LayoutDirection.LeftToRight)
                                {
                                    for (int i = 0; i < currentElement.ChildCount; ++i)
                                    {
                                        LayoutElement childElement = currentElement.Child(i);
                                        if (i > 0)
                                        {
                                            AddRenderCommand(new RenderCommand
                                            {
                                                BoundingBox = new BoundingBox(currentElementBoundingBox.X + borderOffset.X + scrollOffset.X - halfWidth, currentElementBoundingBox.Y + scrollOffset.Y, borderConfig.Width.BetweenChildren, currentElement.Dimensions.Height),
                                                RenderData = new RenderData { BackgroundColor = borderConfig.Color },
                                                UserData = currentElement.Config.UserData,
                                                Id = Hashing.HashNumber(currentElement.Id, (uint)(currentElement.ChildCount + 1 + i)).Id,
                                                CommandType = RenderCommandType.Rectangle,
                                            });
                                        }
                                        borderOffset.X += childElement.Dimensions.Width + layoutConfig.ChildGap;
                                    }
                                }
                                else
                                {
                                    for (int i = 0; i < currentElement.ChildCount; ++i)
                                    {
                                        LayoutElement childElement = currentElement.Child(i);
                                        if (i > 0)
                                        {
                                            AddRenderCommand(new RenderCommand
                                            {
                                                BoundingBox = new BoundingBox(currentElementBoundingBox.X + scrollOffset.X, currentElementBoundingBox.Y + borderOffset.Y + scrollOffset.Y - halfWidth, currentElement.Dimensions.Width, borderConfig.Width.BetweenChildren),
                                                RenderData = new RenderData { BackgroundColor = borderConfig.Color },
                                                UserData = currentElement.Config.UserData,
                                                Id = Hashing.HashNumber(currentElement.Id, (uint)(currentElement.ChildCount + 1 + i)).Id,
                                                CommandType = RenderCommandType.Rectangle,
                                            });
                                        }
                                        borderOffset.Y += childElement.Dimensions.Height + layoutConfig.ChildGap;
                                    }
                                }
                            }
                        }
                        if (currentElement.Config.OverlayColor.A > 0)
                        {
                            AddRenderCommand(new RenderCommand
                            {
                                UserData = currentElement.Config.UserData,
                                Id = currentElement.Id,
                                ZIndex = root.ZIndex,
                                CommandType = RenderCommandType.OverlayColorEnd,
                            });
                        }
                        // This exists because the scissor needs to end _after_ borders between elements
                        if (closeClipElement)
                        {
                            AddRenderCommand(new RenderCommand
                            {
                                Id = Hashing.HashNumber(currentElement.Id, (uint)(rootElement.ChildCount + 11)).Id,
                                CommandType = RenderCommandType.ScissorEnd,
                            });
                        }
                    }
                    dfsLength--;
                    continue;
                }

                // This will only be run a single time for each element in downwards DFS order
                treeNodeVisited[dfsLength - 1] = true;
                BoundingBox currentBox = new(currentElementTreeNode.Position.X, currentElementTreeNode.Position.Y, currentElement.Dimensions.Width, currentElement.Dimensions.Height);
                ScrollContainerDataInternal? scrollContainerData = null;
                if (!currentElement.IsTextElement)
                {
                    if (useStoredBoundingBoxes && currentElement.Config.Transition.Handler is not null)
                    {
                        bool found = false;
                        foreach (TransitionDataInternal transitionData in transitionDatas)
                        {
                            if (transitionData.ElementId == currentElement.Id)
                            {
                                found = true;
                                if (transitionData.State != TransitionState.Idle)
                                {
                                    if ((transitionData.ActiveProperties & TransitionProperty.X) != 0) currentBox.X = transitionData.CurrentState.BoundingBox.X;
                                    if ((transitionData.ActiveProperties & TransitionProperty.Y) != 0) currentBox.Y = transitionData.CurrentState.BoundingBox.Y;
                                    if ((transitionData.ActiveProperties & TransitionProperty.Width) != 0) currentBox.Width = transitionData.CurrentState.BoundingBox.Width;
                                    if ((transitionData.ActiveProperties & TransitionProperty.Height) != 0) currentBox.Height = transitionData.CurrentState.BoundingBox.Height;
                                }
                                break;
                            }
                        }
                        // An exiting element that completed its transition this frame - skip tree
                        if (!found && currentElement.Config.Transition.Exit.SetFinalState is not null)
                        {
                            dfsLength--;
                            continue;
                        }
                    }

                    if (currentElement.Config.Floating.AttachTo != FloatingAttachToElement.None)
                    {
                        Dimensions expand = currentElement.Config.Floating.Expand;
                        currentBox.X -= expand.Width;
                        currentBox.Width += expand.Width * 2;
                        currentBox.Y -= expand.Height;
                        currentBox.Height += expand.Height * 2;
                    }

                    // Apply scroll offsets to container
                    if (currentElement.Config.Clip.Horizontal || currentElement.Config.Clip.Vertical)
                    {
                        foreach (ScrollContainerDataInternal mapping in scrollContainerDatas)
                        {
                            if (mapping.LayoutElement == currentElement)
                            {
                                scrollContainerData = mapping;
                                mapping.BoundingBox = currentBox;
                                scrollOffset = currentElement.Config.Clip.ChildOffset;
                                if (externalScrollHandlingEnabled)
                                {
                                    scrollOffset = default;
                                }
                                break;
                            }
                        }
                    }
                }

                bool offscreen = ElementIsOffscreen(currentBox);
                // Generate render commands for current element
                if (generateRenderCommands && !offscreen)
                {
                    if (currentElement.IsTextElement)
                    {
                        ref TextElementConfig textElementConfig = ref currentElement.TextConfig;
                        float naturalLineHeight = currentElement.PreferredDimensions.Height;
                        float finalLineHeight = textElementConfig.LineHeight > 0 ? textElementConfig.LineHeight : naturalLineHeight;
                        float lineHeightOffset = (finalLineHeight - naturalLineHeight) / 2;
                        float yPosition = lineHeightOffset;
                        for (int lineIndex = 0; lineIndex < currentElement.WrappedLinesLength; ++lineIndex)
                        {
                            WrappedTextLine wrappedLine = wrappedTextLines[currentElement.WrappedLinesStart + lineIndex];
                            if (wrappedLine.Length == 0)
                            {
                                yPosition += finalLineHeight;
                                continue;
                            }
                            float offset = currentBox.Width - wrappedLine.Dimensions.Width;
                            if (textElementConfig.TextAlignment == TextAlignment.Left)
                            {
                                offset = 0;
                            }
                            if (textElementConfig.TextAlignment == TextAlignment.Center)
                            {
                                offset /= 2;
                            }
                            AddRenderCommand(new RenderCommand
                            {
                                BoundingBox = new BoundingBox(currentBox.X + offset, currentBox.Y + yPosition, wrappedLine.Dimensions.Width, wrappedLine.Dimensions.Height),
                                RenderData = new RenderData
                                {
                                    Text = new TextRenderData
                                    {
                                        StringContents = new TextSlice(currentElement.Text, wrappedLine.Start, wrappedLine.Length),
                                        TextColor = textElementConfig.TextColor,
                                        FontId = textElementConfig.FontId,
                                        FontSize = textElementConfig.FontSize,
                                        LetterSpacing = textElementConfig.LetterSpacing,
                                        LineHeight = textElementConfig.LineHeight,
                                    },
                                },
                                UserData = textElementConfig.UserData,
                                Id = Hashing.HashNumber((uint)lineIndex, currentElement.Id).Id,
                                ZIndex = root.ZIndex,
                                CommandType = RenderCommandType.Text,
                            });
                            yPosition += finalLineHeight;
                            if (!disableCulling && currentBox.Y + yPosition > layoutDimensions.Height)
                            {
                                break;
                            }
                        }
                    }
                    else
                    {
                        if (currentElement.Config.OverlayColor.A > 0)
                        {
                            AddRenderCommand(new RenderCommand
                            {
                                RenderData = new RenderData { OverlayColor = currentElement.Config.OverlayColor },
                                UserData = currentElement.Config.UserData,
                                Id = currentElement.Id,
                                ZIndex = root.ZIndex,
                                CommandType = RenderCommandType.OverlayColorStart,
                            });
                        }
                        if (currentElement.Config.Image.ImageData is not null)
                        {
                            AddRenderCommand(new RenderCommand
                            {
                                BoundingBox = currentBox,
                                RenderData = new RenderData
                                {
                                    BackgroundColor = currentElement.Config.BackgroundColor,
                                    CornerRadius = currentElement.Config.CornerRadius,
                                    ImageData = currentElement.Config.Image.ImageData,
                                },
                                UserData = currentElement.Config.UserData,
                                Id = currentElement.Id,
                                ZIndex = root.ZIndex,
                                CommandType = RenderCommandType.Image,
                            });
                        }
                        if (currentElement.Config.Custom.CustomData is not null)
                        {
                            AddRenderCommand(new RenderCommand
                            {
                                BoundingBox = currentBox,
                                RenderData = new RenderData
                                {
                                    BackgroundColor = currentElement.Config.BackgroundColor,
                                    CornerRadius = currentElement.Config.CornerRadius,
                                    CustomData = currentElement.Config.Custom.CustomData,
                                },
                                UserData = currentElement.Config.UserData,
                                Id = currentElement.Id,
                                ZIndex = root.ZIndex,
                                CommandType = RenderCommandType.Custom,
                            });
                        }
                        if (currentElement.Config.Clip.Horizontal || currentElement.Config.Clip.Vertical)
                        {
                            AddRenderCommand(new RenderCommand
                            {
                                BoundingBox = currentBox,
                                RenderData = new RenderData
                                {
                                    ClipHorizontal = currentElement.Config.Clip.Horizontal,
                                    ClipVertical = currentElement.Config.Clip.Vertical,
                                },
                                UserData = currentElement.Config.UserData,
                                Id = currentElement.Id,
                                ZIndex = root.ZIndex,
                                CommandType = RenderCommandType.ScissorStart,
                            });
                        }
                        if (currentElement.Config.BackgroundColor.A > 0)
                        {
                            AddRenderCommand(new RenderCommand
                            {
                                BoundingBox = currentBox,
                                RenderData = new RenderData
                                {
                                    BackgroundColor = currentElement.Config.BackgroundColor,
                                    CornerRadius = currentElement.Config.CornerRadius,
                                },
                                UserData = currentElement.Config.UserData,
                                Id = currentElement.Id,
                                ZIndex = root.ZIndex,
                                CommandType = RenderCommandType.Rectangle,
                            });
                        }
                    }
                }

                HashMapItem hashMapItem = GetHashMapItem(currentElement.Id);
                if (hashMapItem != defaultHashMapItem)
                {
                    hashMapItem.BoundingBox = currentBox;
                }
                if (currentElement.IsTextElement)
                {
                    continue;
                }

                // Setup positions for child elements and add to DFS buffer ----------
                // On-axis alignment
                Dimensions contentSizeCurrent = default;
                if (layoutConfig.LayoutDirection == LayoutDirection.LeftToRight)
                {
                    for (int i = 0; i < currentElement.ChildCount; ++i)
                    {
                        LayoutElement childElement = currentElement.Child(i);
                        if (childElement.Exiting) continue;
                        contentSizeCurrent.Width += childElement.Dimensions.Width;
                        contentSizeCurrent.Height = Max(contentSizeCurrent.Height, childElement.Dimensions.Height);
                    }
                    contentSizeCurrent.Width += Math.Max(currentElement.ChildCount - 1, 0) * layoutConfig.ChildGap;
                    float extraSpace = currentElement.Dimensions.Width - (layoutConfig.Padding.Left + layoutConfig.Padding.Right) - contentSizeCurrent.Width;
                    switch (layoutConfig.ChildAlignment.X)
                    {
                        case LayoutAlignmentX.Left: extraSpace = 0; break;
                        case LayoutAlignmentX.Center: extraSpace /= 2; break;
                    }
                    extraSpace = Max(0, extraSpace);
                    currentElementTreeNode.NextChildOffset.X += extraSpace;
                }
                else if (layoutConfig.LayoutDirection == LayoutDirection.TopToBottom)
                {
                    for (int i = 0; i < currentElement.ChildCount; ++i)
                    {
                        LayoutElement childElement = currentElement.Child(i);
                        if (childElement.Exiting) continue;
                        contentSizeCurrent.Width = Max(contentSizeCurrent.Width, childElement.Dimensions.Width);
                        contentSizeCurrent.Height += childElement.Dimensions.Height;
                    }
                    contentSizeCurrent.Height += Math.Max(currentElement.ChildCount - 1, 0) * layoutConfig.ChildGap;
                    float extraSpace = currentElement.Dimensions.Height - (layoutConfig.Padding.Top + layoutConfig.Padding.Bottom) - contentSizeCurrent.Height;
                    switch (layoutConfig.ChildAlignment.Y)
                    {
                        case LayoutAlignmentY.Top: extraSpace = 0; break;
                        case LayoutAlignmentY.Center: extraSpace /= 2; break;
                    }
                    extraSpace = Max(0, extraSpace);
                    currentElementTreeNode.NextChildOffset.Y += extraSpace;
                }

                if (scrollContainerData is not null)
                {
                    scrollContainerData.ContentSize = new Dimensions(
                        contentSizeCurrent.Width + (layoutConfig.Padding.Left + layoutConfig.Padding.Right),
                        contentSizeCurrent.Height + (layoutConfig.Padding.Top + layoutConfig.Padding.Bottom));
                }

                // Add children to the DFS buffer
                int childCount = currentElement.ChildCount;
                dfsLength += childCount;
                for (int i = 0; i < childCount; ++i)
                {
                    LayoutElement childElement = currentElement.Child(i);
                    // Alignment along non layout axis
                    if (layoutConfig.LayoutDirection == LayoutDirection.LeftToRight)
                    {
                        currentElementTreeNode.NextChildOffset.Y = currentElement.Config.Layout.Padding.Top;
                        float whiteSpaceAroundChild = currentElement.Dimensions.Height - (layoutConfig.Padding.Top + layoutConfig.Padding.Bottom) - childElement.Dimensions.Height;
                        switch (layoutConfig.ChildAlignment.Y)
                        {
                            case LayoutAlignmentY.Center: currentElementTreeNode.NextChildOffset.Y += whiteSpaceAroundChild / 2; break;
                            case LayoutAlignmentY.Bottom: currentElementTreeNode.NextChildOffset.Y += whiteSpaceAroundChild; break;
                        }
                    }
                    else
                    {
                        currentElementTreeNode.NextChildOffset.X = currentElement.Config.Layout.Padding.Left;
                        float whiteSpaceAroundChild = currentElement.Dimensions.Width - (layoutConfig.Padding.Left + layoutConfig.Padding.Right) - childElement.Dimensions.Width;
                        switch (layoutConfig.ChildAlignment.X)
                        {
                            case LayoutAlignmentX.Center: currentElementTreeNode.NextChildOffset.X += whiteSpaceAroundChild / 2; break;
                            case LayoutAlignmentX.Right: currentElementTreeNode.NextChildOffset.X += whiteSpaceAroundChild; break;
                        }
                    }

                    Vector2 childPosition = new(
                        currentBox.X + currentElementTreeNode.NextChildOffset.X + scrollOffset.X,
                        currentBox.Y + currentElementTreeNode.NextChildOffset.Y + scrollOffset.Y);

                    // DFS buffer elements need to be added in reverse because stack traversal happens backwards
                    int newNodeIndex = dfsLength - 1 - i;
                    dfsBuffer[newNodeIndex] = new LayoutElementTreeNode
                    {
                        LayoutElement = childElement,
                        Position = childPosition,
                        NextChildOffset = childElement.IsTextElement
                            ? default
                            : new Vector2(childElement.Config.Layout.Padding.Left, childElement.Config.Layout.Padding.Top),
                    };
                    treeNodeVisited[newNodeIndex] = false;

                    // Update parent offsets
                    if (!childElement.Exiting)
                    {
                        if (layoutConfig.LayoutDirection == LayoutDirection.LeftToRight)
                        {
                            currentElementTreeNode.NextChildOffset.X += childElement.Dimensions.Width + layoutConfig.ChildGap;
                        }
                        else
                        {
                            currentElementTreeNode.NextChildOffset.Y += childElement.Dimensions.Height + layoutConfig.ChildGap;
                        }
                    }
                }
            }

            if (root.ClipElementId != 0)
            {
                HashMapItem clipHashMapItem = GetHashMapItem(root.ClipElementId);
                if (!ElementIsOffscreen(clipHashMapItem.BoundingBox))
                {
                    AddRenderCommand(new RenderCommand
                    {
                        Id = Hashing.HashNumber(rootElement.Id, (uint)(rootElement.ChildCount + 11)).Id,
                        CommandType = RenderCommandType.ScissorEnd,
                    });
                }
            }
        }
    }
}
