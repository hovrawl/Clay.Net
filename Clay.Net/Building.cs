// Ported from Clay (https://github.com/nicbarker/clay), (c) 2024 Nic Barker, zlib licence.
// This is an altered C# version of clay.h, not the original. See PORTING.md for the source map.

using System;
using Clay.Net.Internal;

namespace Clay.Net;

// Element tree building: clay.h lines 1867-2218 and Clay_BeginLayout (4355).
public sealed partial class ClayContext
{
    // Closes the element when disposed; the C# shape of upstream's CLAY(...) { ... } macro.
    public readonly ref struct ElementScope
    {
        private readonly ClayContext context;

        internal ElementScope(ClayContext context) => this.context = context;

        public void Dispose() => context.CloseElement();
    }

    // clay.h: CLAY(id, { ... }) - open, configure, and close on Dispose.
    public ElementScope Element(ElementId id, in ElementDeclaration declaration)
    {
        OpenElement(id);
        ConfigureOpenElement(declaration);
        return new ElementScope(this);
    }

    // clay.h: CLAY_AUTO_ID({ ... })
    public ElementScope Element(in ElementDeclaration declaration)
    {
        OpenElement();
        ConfigureOpenElement(declaration);
        return new ElementScope(this);
    }

    // clay.h: Clay_BeginLayout
    public void BeginLayout()
    {
        // clay.h: Clay__InitializeEphemeralMemory
        layoutElementCount = 0;
        openLayoutElementStack.Clear();
        layoutElementChildren.Clear();
        layoutElementChildrenBuffer.Clear();
        wrappedTextLines.Clear();
        layoutElementTreeRoots.Clear();
        openClipElementStack.Clear();
        renderCommands.Clear();

        generation++;
        textMeasurementFunctionNotSetWarned = false; // clay.h: booleanWarnings reset
        if ((generation & 63) == 0)
        {
            PruneMeasureTextCache();
        }
        // Set up the root container that covers the entire window
        Dimensions rootDimensions = layoutDimensions;
        OpenElement(ElementId.From("Clay__RootContainer"));
        ElementDeclaration root = default;
        root.Layout.Sizing = new Sizing(SizingAxis.Fixed(rootDimensions.Width), SizingAxis.Fixed(rootDimensions.Height));
        ConfigureOpenElement(root);
        openLayoutElementStack.Add(elementPool[0]);
        layoutElementTreeRoots.Add(new LayoutElementTreeRoot { LayoutElement = elementPool[0] });
    }

    // clay.h: Clay__OpenElement (id derived from the parent id and sibling index)
    public void OpenElement()
    {
        LayoutElement openLayoutElement = AddLayoutElement();
        openLayoutElementStack.Add(openLayoutElement);
        LayoutElement parentElement = GetParentElement();
        uint offset = (uint)(parentElement.ChildCount + parentElement.FloatingChildrenCount);
        ElementId elementId = Hashing.HashNumber(offset, parentElement.Id);
        openLayoutElement.Id = elementId.Id;
        AddHashMapItem(elementId, openLayoutElement);
        openLayoutElement.IdString = elementId.StringId;
        openLayoutElement.ClipElementId = openClipElementStack.Count > 0 ? openClipElementStack[^1] : 0;
    }

    // clay.h: Clay__OpenElementWithId
    public void OpenElement(ElementId elementId)
    {
        LayoutElement openLayoutElement = AddLayoutElement();
        openLayoutElement.Id = elementId.Id;
        openLayoutElementStack.Add(openLayoutElement);
        AddHashMapItem(elementId, openLayoutElement);
        openLayoutElement.IdString = elementId.StringId;
        openLayoutElement.ClipElementId = openClipElementStack.Count > 0 ? openClipElementStack[^1] : 0;
    }

    // clay.h: Clay__OpenTextElement / CLAY_TEXT. Text elements have no children and need no Close.
    public void Text(string text, in TextElementConfig textConfig)
    {
        LayoutElement parentElement = GetOpenLayoutElement();
        LayoutElement textElement = AddLayoutElement();
        textElement.TextConfig = textConfig;
        textElement.IsTextElement = true;
        textElement.ClipElementId = openClipElementStack.Count > 0 ? openClipElementStack[^1] : 0;
        layoutElementChildrenBuffer.Add(textElement);
        MeasureTextCacheItem textMeasured = MeasureTextCached(text, textConfig);
        ElementId elementId = Hashing.HashNumber((uint)(parentElement.ChildCount + parentElement.FloatingChildrenCount), parentElement.Id);
        textElement.Id = elementId.Id;
        AddHashMapItem(elementId, textElement);
        textElement.IdString = elementId.StringId;
        Dimensions textDimensions = new(
            textMeasured.UnwrappedDimensions.Width,
            textConfig.LineHeight > 0 ? textConfig.LineHeight : textMeasured.UnwrappedDimensions.Height);
        textElement.Dimensions = textDimensions;
        textElement.MinDimensions = new Dimensions(textMeasured.MinWidth, textDimensions.Height);
        textElement.Text = text;
        textElement.PreferredDimensions = textMeasured.UnwrappedDimensions;
        parentElement.ChildCount++;
    }

    // clay.h: Clay__ConfigureOpenElementPtr
    public void ConfigureOpenElement(in ElementDeclaration declaration)
    {
        LayoutElement openLayoutElement = GetOpenLayoutElement();
        openLayoutElement.Config = declaration;
        if ((declaration.Layout.Sizing.Width.Type == SizingType.Percent && declaration.Layout.Sizing.Width.Percent > 1) ||
            (declaration.Layout.Sizing.Height.Type == SizingType.Percent && declaration.Layout.Sizing.Height.Percent > 1))
        {
            Error(ErrorType.PercentageOver1, "An element was configured with CLAY_SIZING_PERCENT, but the provided percentage value was over 1.0. Clay expects a value between 0 and 1, i.e. 20% is 0.2.");
        }

        if (declaration.Floating.AttachTo != FloatingAttachToElement.None)
        {
            ref FloatingElementConfig floatingConfig = ref openLayoutElement.Config.Floating;
            // Because of the auto generated root element the depth of the tree will always be at least 2 here
            LayoutElement hierarchicalParent = GetParentElement();
            uint clipElementId = 0;
            if (declaration.Floating.AttachTo == FloatingAttachToElement.Parent)
            {
                // Attach to the element's direct hierarchical parent
                floatingConfig.ParentId = hierarchicalParent.Id;
                if (openClipElementStack.Count > 0)
                {
                    clipElementId = openClipElementStack[^1];
                }
            }
            else if (declaration.Floating.AttachTo == FloatingAttachToElement.ElementWithId)
            {
                HashMapItem parentItem = GetHashMapItem(floatingConfig.ParentId);
                if (parentItem == defaultHashMapItem)
                {
                    Error(ErrorType.FloatingContainerParentNotFound, "A floating element was declared with a parentId, but no element with that ID was found.");
                }
                else
                {
                    clipElementId = parentItem.LayoutElement!.ClipElementId;
                }
            }
            else if (declaration.Floating.AttachTo == FloatingAttachToElement.Root)
            {
                floatingConfig.ParentId = RootContainerId;
            }
            if (declaration.Floating.ClipTo == FloatingClipToElement.None)
            {
                clipElementId = 0;
            }
            openLayoutElement.ClipElementId = clipElementId;
            openClipElementStack.Add(clipElementId);
            layoutElementTreeRoots.Add(new LayoutElementTreeRoot
            {
                LayoutElement = openLayoutElement,
                ParentId = floatingConfig.ParentId,
                ClipElementId = clipElementId,
                ZIndex = floatingConfig.ZIndex,
            });
        }

        if (declaration.Clip.Horizontal || declaration.Clip.Vertical)
        {
            openClipElementStack.Add(openLayoutElement.Id);
            // Retrieve or create cached data to track scroll position across frames
            ScrollContainerDataInternal? scrollOffset = null;
            foreach (ScrollContainerDataInternal mapping in scrollContainerDatas)
            {
                if (openLayoutElement.Id == mapping.ElementId)
                {
                    scrollOffset = mapping;
                    scrollOffset.LayoutElement = openLayoutElement;
                    scrollOffset.OpenThisFrame = true;
                }
            }
            if (scrollOffset is null)
            {
                scrollOffset = new ScrollContainerDataInternal
                {
                    LayoutElement = openLayoutElement,
                    ScrollOrigin = new Vector2(-1, -1),
                    ElementId = openLayoutElement.Id,
                    OpenThisFrame = true,
                };
                scrollContainerDatas.Add(scrollOffset);
            }
            if (externalScrollHandlingEnabled && queryScrollOffset is not null)
            {
                scrollOffset.ScrollPosition = queryScrollOffset(scrollOffset.ElementId, queryScrollOffsetUserData);
            }
        }

        // Setup data to track transitions across frames
        if (declaration.Transition.Handler is not null)
        {
            TransitionDataInternal? transitionData = null;
            LayoutElement parentElement = GetParentElement();
            foreach (TransitionDataInternal existingData in transitionDatas)
            {
                if (openLayoutElement.Id == existingData.ElementId)
                {
                    if (existingData.State == TransitionState.Exiting)
                    {
                        existingData.State = TransitionState.Idle;
                        HashMapItem hashMapItem = GetHashMapItem(openLayoutElement.Id);
                        hashMapItem.AppearedThisFrame = false;
                    }
                    transitionData = existingData;
                    transitionData.ElementThisFrame = openLayoutElement;
                    if (transitionData.ParentId != parentElement.Id)
                    {
                        transitionData.Reparented = true;
                    }
                    transitionData.ParentId = parentElement.Id;
                    transitionData.SiblingIndex = parentElement.ChildCount;
                    transitionData.TransitionOut = declaration.Transition.Exit.SetFinalState is not null;
                }
            }
            if (transitionData is null)
            {
                transitionDatas.Add(new TransitionDataInternal
                {
                    ElementThisFrame = openLayoutElement,
                    ElementId = openLayoutElement.Id,
                    ParentId = parentElement.Id,
                    SiblingIndex = parentElement.ChildCount,
                    TransitionOut = declaration.Transition.Exit.SetFinalState is not null,
                });
            }
        }
    }

    // clay.h: Clay__CloseElement
    public void CloseElement()
    {
        LayoutElement openLayoutElement = GetOpenLayoutElement();
        ref LayoutConfig layoutConfig = ref openLayoutElement.Config.Layout;
        bool elementHasClipHorizontal = openLayoutElement.Config.Clip.Horizontal;
        bool elementHasClipVertical = openLayoutElement.Config.Clip.Vertical;
        if (elementHasClipHorizontal || elementHasClipVertical || openLayoutElement.Config.Floating.AttachTo != FloatingAttachToElement.None)
        {
            openClipElementStack.RemoveAt(openClipElementStack.Count - 1);
        }

        float leftRightPadding = layoutConfig.Padding.Left + layoutConfig.Padding.Right;
        float topBottomPadding = layoutConfig.Padding.Top + layoutConfig.Padding.Bottom;

        // Attach children to the current open element
        openLayoutElement.ChildStore = layoutElementChildren;
        openLayoutElement.ChildStart = layoutElementChildren.Count;
        int bufferStart = layoutElementChildrenBuffer.Count - openLayoutElement.ChildCount;
        if (layoutConfig.LayoutDirection == LayoutDirection.LeftToRight)
        {
            openLayoutElement.Dimensions.Width = leftRightPadding;
            openLayoutElement.MinDimensions.Width = leftRightPadding;
            for (int i = 0; i < openLayoutElement.ChildCount; i++)
            {
                LayoutElement child = layoutElementChildrenBuffer[bufferStart + i];
                openLayoutElement.Dimensions.Width += child.Dimensions.Width;
                openLayoutElement.Dimensions.Height = Max(openLayoutElement.Dimensions.Height, child.Dimensions.Height + topBottomPadding);
                // Minimum size of child elements doesn't matter to clip containers as they can shrink and hide their contents
                if (!elementHasClipHorizontal)
                {
                    openLayoutElement.MinDimensions.Width += child.MinDimensions.Width;
                }
                if (!elementHasClipVertical)
                {
                    openLayoutElement.MinDimensions.Height = Max(openLayoutElement.MinDimensions.Height, child.MinDimensions.Height + topBottomPadding);
                }
                layoutElementChildren.Add(child);
            }
            float childGap = Math.Max(openLayoutElement.ChildCount - 1, 0) * layoutConfig.ChildGap;
            openLayoutElement.Dimensions.Width += childGap;
            if (!elementHasClipHorizontal)
            {
                openLayoutElement.MinDimensions.Width += childGap;
            }
        }
        else if (layoutConfig.LayoutDirection == LayoutDirection.TopToBottom)
        {
            openLayoutElement.Dimensions.Height = topBottomPadding;
            openLayoutElement.MinDimensions.Height = topBottomPadding;
            for (int i = 0; i < openLayoutElement.ChildCount; i++)
            {
                LayoutElement child = layoutElementChildrenBuffer[bufferStart + i];
                openLayoutElement.Dimensions.Height += child.Dimensions.Height;
                openLayoutElement.Dimensions.Width = Max(openLayoutElement.Dimensions.Width, child.Dimensions.Width + leftRightPadding);
                // Minimum size of child elements doesn't matter to clip containers as they can shrink and hide their contents
                if (!elementHasClipVertical)
                {
                    openLayoutElement.MinDimensions.Height += child.MinDimensions.Height;
                }
                if (!elementHasClipHorizontal)
                {
                    openLayoutElement.MinDimensions.Width = Max(openLayoutElement.MinDimensions.Width, child.MinDimensions.Width + leftRightPadding);
                }
                layoutElementChildren.Add(child);
            }
            float childGap = Math.Max(openLayoutElement.ChildCount - 1, 0) * layoutConfig.ChildGap;
            openLayoutElement.Dimensions.Height += childGap;
            if (!elementHasClipVertical)
            {
                openLayoutElement.MinDimensions.Height += childGap;
            }
        }
        layoutElementChildrenBuffer.Count -= openLayoutElement.ChildCount;

        // Clamp element min and max width to the values configured in the layout
        if (layoutConfig.Sizing.Width.Type != SizingType.Percent)
        {
            if (layoutConfig.Sizing.Width.Max <= 0) // Set the max size if the user didn't specify, makes calculations easier
            {
                layoutConfig.Sizing.Width.Max = MaxFloat;
            }
            openLayoutElement.Dimensions.Width = Min(Max(openLayoutElement.Dimensions.Width, layoutConfig.Sizing.Width.Min), layoutConfig.Sizing.Width.Max);
            openLayoutElement.MinDimensions.Width = Min(Max(openLayoutElement.MinDimensions.Width, layoutConfig.Sizing.Width.Min), layoutConfig.Sizing.Width.Max);
        }
        else
        {
            openLayoutElement.Dimensions.Width = 0;
        }

        // Clamp element min and max height to the values configured in the layout
        if (layoutConfig.Sizing.Height.Type != SizingType.Percent)
        {
            if (layoutConfig.Sizing.Height.Max <= 0)
            {
                layoutConfig.Sizing.Height.Max = MaxFloat;
            }
            openLayoutElement.Dimensions.Height = Min(Max(openLayoutElement.Dimensions.Height, layoutConfig.Sizing.Height.Min), layoutConfig.Sizing.Height.Max);
            openLayoutElement.MinDimensions.Height = Min(Max(openLayoutElement.MinDimensions.Height, layoutConfig.Sizing.Height.Min), layoutConfig.Sizing.Height.Max);
        }
        else
        {
            openLayoutElement.Dimensions.Height = 0;
        }

        // Extension (PORTING.md D4): let the element shrink below its contents, down to the configured minimum.
        if (layoutConfig.Sizing.Width.ShrinkPastContent && layoutConfig.Sizing.Width.Type != SizingType.Percent)
        {
            openLayoutElement.MinDimensions.Width = Min(layoutConfig.Sizing.Width.Min, layoutConfig.Sizing.Width.Max);
        }
        if (layoutConfig.Sizing.Height.ShrinkPastContent && layoutConfig.Sizing.Height.Type != SizingType.Percent)
        {
            openLayoutElement.MinDimensions.Height = Min(layoutConfig.Sizing.Height.Min, layoutConfig.Sizing.Height.Max);
        }

        UpdateAspectRatioBox(openLayoutElement);

        bool elementIsFloating = openLayoutElement.Config.Floating.AttachTo != FloatingAttachToElement.None;

        // Close the currently open element
        LayoutElement closingElement = openLayoutElementStack.RemoveSwapback(openLayoutElementStack.Count - 1);

        // Get the currently open parent
        openLayoutElement = GetOpenLayoutElement();
        if (openLayoutElementStack.Count > 1)
        {
            if (elementIsFloating)
            {
                openLayoutElement.FloatingChildrenCount++;
                return;
            }
            openLayoutElement.ChildCount++;
            layoutElementChildrenBuffer.Add(closingElement);
        }
    }

    // clay.h: Clay__UpdateAspectRatioBox
    private static void UpdateAspectRatioBox(LayoutElement layoutElement)
    {
        float aspectRatio = layoutElement.Config.AspectRatio.AspectRatio;
        if (aspectRatio != 0)
        {
            if (layoutElement.Dimensions.Width == 0 && layoutElement.Dimensions.Height != 0)
            {
                layoutElement.Dimensions.Width = layoutElement.Dimensions.Height * aspectRatio;
            }
            else if (layoutElement.Dimensions.Width != 0 && layoutElement.Dimensions.Height == 0)
            {
                layoutElement.Dimensions.Height = layoutElement.Dimensions.Width * (1 / aspectRatio);
            }
        }
    }

    // clay.h: Clay_GetScrollOffset
    public Vector2 GetScrollOffset()
    {
        LayoutElement openLayoutElement = GetOpenLayoutElement();
        foreach (ScrollContainerDataInternal mapping in scrollContainerDatas)
        {
            if (mapping.ElementId == openLayoutElement.Id)
            {
                return mapping.ScrollPosition;
            }
        }
        return default;
    }

    // clay.h: Clay_Hovered (for the currently open element)
    public bool Hovered()
    {
        LayoutElement openLayoutElement = GetOpenLayoutElement();
        foreach (ElementId id in pointerOverIds)
        {
            if (id.Id == openLayoutElement.Id)
            {
                return true;
            }
        }
        return false;
    }

    // clay.h: Clay_OnHover (for the currently open element)
    public void OnHover(OnHoverFunction? onHoverFunction, object? userData = null)
    {
        LayoutElement openLayoutElement = GetOpenLayoutElement();
        HashMapItem hashMapItem = GetHashMapItem(openLayoutElement.Id);
        hashMapItem.OnHoverFunction = onHoverFunction;
        hashMapItem.HoverFunctionUserData = userData;
    }
}
