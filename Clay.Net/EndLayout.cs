// Ported from Clay (https://github.com/nicbarker/clay), (c) 2024 Nic Barker, zlib licence.
// This is an altered C# version of clay.h, not the original. See PORTING.md for the source map.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Clay.Net.Internal;

namespace Clay.Net;

// Clay_EndLayout and transitions: clay.h lines 4374-4817.
public sealed partial class ClayContext
{
    private readonly List<uint> elementIdsToRemoveTransitions = [];
    private readonly List<uint> staleHashMapIds = [];
    private readonly ElementList exitBfsBuffer = new(16);

    // clay.h: Clay_EndLayout. Returns the render commands, valid until the next BeginLayout.
    public ReadOnlySpan<RenderCommand> EndLayout(float deltaTime = 0)
    {
        CloseElement();
        if (openLayoutElementStack.Count > 1)
        {
            Error(ErrorType.UnbalancedOpenClose, "There were still open layout elements when EndLayout was called. This results from an unequal number of calls to Clay__OpenElement and Clay__CloseElement.");
        }

        // Prune non exiting transitions
        for (int i = 0; i < transitionDatas.Count; ++i)
        {
            TransitionDataInternal data = transitionDatas[i];
            HashMapItem hashMapItem = GetHashMapItem(data.ElementId);
            // Transition element exited and doesn't have an exit handler defined
            // Or, the user deleted the transition handler from one frame to the next
            if (!data.TransitionOut && (hashMapItem.Generation <= generation || hashMapItem.LayoutElement?.Config.Transition.Handler is null))
            {
                RemoveSwapback(transitionDatas, i);
                i--;
            }
        }

        elementIdsToRemoveTransitions.Clear();
        for (int i = 0; i < transitionDatas.Count; ++i)
        {
            TransitionDataInternal data = transitionDatas[i];
            HashMapItem hashMapItem = GetHashMapItem(data.ElementId);
            if (!data.TransitionOut)
            {
                continue;
            }
            TransitionElementConfig config = data.ElementThisFrame.Config.Transition;
            // Element wasn't found this frame - either delete transition data or transition out
            if (hashMapItem.Generation > generation)
            {
                continue;
            }
            HashMapItem parentHashMapItem = GetHashMapItem(data.ParentId);
            // Don't exit transition if the parent has also exited and SKIP_WHEN_PARENT_EXITS is used
            if (config.Exit.Trigger == TransitionExitTriggerType.TriggerWhenParentExits || parentHashMapItem.Generation > generation)
            {
                // This only runs one single time when the element first starts exiting
                if (data.State != TransitionState.Exiting)
                {
                    LayoutElement exiting = data.ElementThisFrame;
                    if (parentHashMapItem.Generation <= generation)
                    {
                        exiting.Config.Floating.AttachTo = FloatingAttachToElement.Root;
                        exiting.Config.Floating.Offset = new Vector2(hashMapItem.BoundingBox.X, hashMapItem.BoundingBox.Y);
                        exiting.Config.Floating.ParentId = RootContainerId;
                    }
                    hashMapItem.AppearedThisFrame = false;
                    exiting.Exiting = true;
                    exiting.Config.Layout.Sizing.Width = SizingAxis.Fixed(exiting.Dimensions.Width);
                    exiting.Config.Layout.Sizing.Height = SizingAxis.Fixed(exiting.Dimensions.Height);
                    data.State = TransitionState.Exiting;
                    data.ActiveProperties = config.Properties;
                    data.ElapsedTime = 0;
                    data.TargetState = config.Exit.SetFinalState!(data.TargetState, config.Properties);
                }

                // Below this line runs every frame while element is exiting -----------
                // Clone the entire subtree back into the main UI layout tree
                ElementList bfs = exitBfsBuffer;
                bfs.Clear();
                data.ElementThisFrame = AddLayoutElementCopy(data.ElementThisFrame);
                LayoutElement exitingElement = data.ElementThisFrame;
                bfs.Add(exitingElement);
                int bufferIndex = 0;
                while (bufferIndex < bfs.Count)
                {
                    LayoutElement layoutElement = bfs[bufferIndex];
                    HashMapItem bfsMapItem = GetHashMapItem(layoutElement.Id);
                    // Children of exiting elements may have been moved elsewhere in the layout, this prevents a duplicate ID error if they still exist.
                    if (bfsMapItem.Generation <= generation)
                    {
                        AddHashMapItem(new ElementId(layoutElement.Id, 0, 0, null), layoutElement);
                        int firstChildSlot = layoutElementChildren.Count;
                        int newChildrenLength = layoutElement.ChildCount;
                        for (int j = 0; j < layoutElement.ChildCount; ++j)
                        {
                            LayoutElement childElement = layoutElement.Child(j);
                            HashMapItem childMapItem = GetHashMapItem(childElement.Id);
                            if (childMapItem.Generation <= generation)
                            {
                                // Remove any nested transitions inside exiting trees
                                if (!childElement.IsTextElement && childElement.Config.Transition.Handler is not null)
                                {
                                    elementIdsToRemoveTransitions.Add(childElement.Id);
                                }
                                LayoutElement newChildElement = AddLayoutElementCopy(childElement);
                                bfs.Add(newChildElement);
                                if (newChildElement.IsTextElement)
                                {
                                    newChildElement.WrappedLinesLength = 0;
                                }
                                layoutElementChildren.Add(newChildElement);
                            }
                            else
                            {
                                newChildrenLength--;
                            }
                        }
                        layoutElement.ChildStore = layoutElementChildren;
                        layoutElement.ChildStart = firstChildSlot;
                        layoutElement.ChildCount = newChildrenLength;
                    }
                    bufferIndex++;
                }
                hashMapItem.LayoutElement = exitingElement;

                // Reattach the inserted subtree to its previous parent if it still exists and the exiting element is not floating
                FloatingElementConfig floatingConfig = exitingElement.Config.Floating;
                if (parentHashMapItem.Generation > generation && floatingConfig.AttachTo == FloatingAttachToElement.None && parentHashMapItem.LayoutElement is { } parentElement)
                {
                    int newChildrenStartIndex = layoutElementChildren.Count;
                    bool found = false;
                    if (config.Exit.SiblingOrdering == ExitTransitionSiblingOrdering.UnderneathSiblings)
                    {
                        layoutElementChildren.Add(exitingElement);
                        found = true;
                    }
                    for (int j = 0; j < parentElement.ChildCount; ++j)
                    {
                        if (config.Exit.SiblingOrdering == ExitTransitionSiblingOrdering.NaturalOrder && j == data.SiblingIndex)
                        {
                            layoutElementChildren.Add(exitingElement);
                            found = true;
                        }
                        layoutElementChildren.Add(parentElement.Child(j));
                    }
                    if (!found)
                    {
                        layoutElementChildren.Add(exitingElement);
                    }
                    parentElement.ChildCount++;
                    parentElement.ChildStore = layoutElementChildren;
                    parentElement.ChildStart = newChildrenStartIndex;
                }
                // Otherwise, create the tree root for the floating element (needs to be created every frame)
                else
                {
                    layoutElementTreeRoots.Add(new LayoutElementTreeRoot
                    {
                        LayoutElement = exitingElement,
                        ParentId = floatingConfig.ParentId,
                        ZIndex = floatingConfig.ZIndex,
                    });
                }
            }
            // Parent exited, just delete child without exit transition
            else
            {
                RemoveSwapback(transitionDatas, i);
                i--;
            }
        }

        foreach (uint id in elementIdsToRemoveTransitions)
        {
            for (int j = 0; j < transitionDatas.Count; ++j)
            {
                if (transitionDatas[j].ElementId == id)
                {
                    RemoveSwapback(transitionDatas, j);
                    break;
                }
            }
        }

        if (transitionDatas.Count > 0)
        {
            CalculateFinalLayout(deltaTime, false, false);
            UpdateTransitions(deltaTime);
            CalculateFinalLayout(deltaTime, true, true);
            CloneElementsWithExitTransition();
        }
        else
        {
            CalculateFinalLayout(deltaTime, false, true);
        }

        // Prune hash map items that were not declared this frame
        staleHashMapIds.Clear();
        foreach (KeyValuePair<uint, HashMapItem> entry in layoutElementsHashMap)
        {
            if (entry.Value.Generation <= generation)
            {
                staleHashMapIds.Add(entry.Key);
            }
        }
        foreach (uint id in staleHashMapIds)
        {
            layoutElementsHashMap.Remove(id);
        }

        return CollectionsMarshal.AsSpan(renderCommands);
    }

    // The per-transition block of Clay_EndLayout between the two Clay__CalculateFinalLayout calls (lines 4610-4745).
    private void UpdateTransitions(float deltaTime)
    {
        for (int i = 0; i < transitionDatas.Count; ++i)
        {
            TransitionDataInternal transitionData = transitionDatas[i];
            LayoutElement currentElement = transitionData.ElementThisFrame;
            HashMapItem mapItem = GetHashMapItem(transitionData.ElementId);
            HashMapItem parentMapItem = GetHashMapItem(transitionData.ParentId);
            TransitionData targetState = transitionData.TargetState;
            if (transitionData.State != TransitionState.Exiting)
            {
                targetState = new TransitionData
                {
                    BoundingBox = mapItem.BoundingBox,
                    BackgroundColor = currentElement.Config.BackgroundColor,
                    OverlayColor = currentElement.Config.OverlayColor,
                    BorderColor = currentElement.Config.Border.Color,
                    BorderWidth = currentElement.Config.Border.Width,
                };
            }
            TransitionData oldTargetState = transitionData.TargetState;
            transitionData.TargetState = targetState;
            ref TransitionElementConfig config = ref currentElement.Config.Transition;
            if (mapItem.AppearedThisFrame)
            {
                if (config.Enter.SetInitialState is not null &&
                    !(parentMapItem.AppearedThisFrame && config.Enter.Trigger == TransitionEnterTriggerType.SkipOnFirstParentFrame))
                {
                    transitionData.State = TransitionState.Entering;
                    transitionData.InitialState = config.Enter.SetInitialState(transitionData.TargetState, config.Properties);
                    transitionData.CurrentState = transitionData.InitialState;
                    transitionData.ActiveProperties = config.Properties;
                    ApplyTransitionedPropertiesToElement(currentElement, config.Properties, transitionData.InitialState, ref mapItem.BoundingBox, transitionData.Reparented);
                }
                else
                {
                    transitionData.InitialState = targetState;
                    transitionData.CurrentState = targetState;
                    transitionData.ActiveProperties = TransitionProperty.None;
                }
                continue;
            }

            if (transitionData.State != TransitionState.Exiting)
            {
                Vector2 parentScrollOffset = parentMapItem.LayoutElement?.Config.Clip.ChildOffset ?? default;
                Vector2 newRelativePosition = new(
                    mapItem.BoundingBox.X - parentMapItem.BoundingBox.X - parentScrollOffset.X,
                    mapItem.BoundingBox.Y - parentMapItem.BoundingBox.Y - parentScrollOffset.Y);
                Vector2 oldRelativePosition = transitionData.OldParentRelativePosition;
                transitionData.OldParentRelativePosition = newRelativePosition;
                TransitionProperty properties = config.Properties;
                TransitionProperty newActiveProperties = TransitionProperty.None;
                if ((properties & TransitionProperty.X) != 0)
                {
                    // Don't trigger a transition if the absolute position didn't change, the parent-relative position didn't
                    // change (parent moved), or the change was caused by the outer window resizing.
                    if (!FloatEqual(oldTargetState.BoundingBox.X, targetState.BoundingBox.X)
                        && (!FloatEqual(oldRelativePosition.X, newRelativePosition.X) || transitionData.Reparented)
                        && !rootResizedLastFrame)
                    {
                        newActiveProperties |= TransitionProperty.X;
                    }
                }
                if ((properties & TransitionProperty.Y) != 0)
                {
                    if (!FloatEqual(oldTargetState.BoundingBox.Y, targetState.BoundingBox.Y)
                        && (!FloatEqual(oldRelativePosition.Y, newRelativePosition.Y) || transitionData.Reparented)
                        && !rootResizedLastFrame)
                    {
                        newActiveProperties |= TransitionProperty.Y;
                    }
                }
                if ((properties & TransitionProperty.Width) != 0 && !FloatEqual(oldTargetState.BoundingBox.Width, targetState.BoundingBox.Width) && !rootResizedLastFrame)
                {
                    newActiveProperties |= TransitionProperty.Width;
                }
                if ((properties & TransitionProperty.Height) != 0 && !FloatEqual(oldTargetState.BoundingBox.Height, targetState.BoundingBox.Height) && !rootResizedLastFrame)
                {
                    newActiveProperties |= TransitionProperty.Height;
                }
                if ((properties & TransitionProperty.BackgroundColor) != 0 && !BitwiseEqual(oldTargetState.BackgroundColor, targetState.BackgroundColor))
                {
                    newActiveProperties |= TransitionProperty.BackgroundColor;
                }
                if ((properties & TransitionProperty.OverlayColor) != 0 && !BitwiseEqual(oldTargetState.OverlayColor, targetState.OverlayColor))
                {
                    newActiveProperties |= TransitionProperty.OverlayColor;
                }
                if ((properties & TransitionProperty.BorderColor) != 0 && !BitwiseEqual(oldTargetState.BorderColor, targetState.BorderColor))
                {
                    newActiveProperties |= TransitionProperty.BorderColor;
                }
                if ((properties & TransitionProperty.BorderWidth) != 0 && oldTargetState.BorderWidth != targetState.BorderWidth)
                {
                    newActiveProperties |= TransitionProperty.BorderWidth;
                }
                if (newActiveProperties != TransitionProperty.None)
                {
                    transitionData.ElapsedTime = 0;
                    transitionData.InitialState = transitionData.CurrentState;
                    transitionData.State = TransitionState.Transitioning;
                    transitionData.ActiveProperties |= newActiveProperties;
                }
            }

            if (transitionData.State == TransitionState.Idle)
            {
                transitionData.InitialState = targetState;
                transitionData.CurrentState = targetState;
                transitionData.TargetState = targetState;
                transitionData.ActiveProperties = TransitionProperty.None;
            }
            else
            {
                bool transitionComplete = config.Handler!(new TransitionCallbackArguments
                {
                    TransitionState = transitionData.State,
                    Initial = transitionData.InitialState,
                    Current = ref transitionData.CurrentState,
                    Target = targetState,
                    ElapsedTime = transitionData.ElapsedTime,
                    Duration = config.Duration,
                    Properties = transitionData.ActiveProperties,
                });
                ApplyTransitionedPropertiesToElement(currentElement, transitionData.ActiveProperties, transitionData.CurrentState, ref mapItem.BoundingBox, transitionData.Reparented);
                transitionData.ElapsedTime += deltaTime;
                if (transitionComplete)
                {
                    if (transitionData.State is TransitionState.Entering or TransitionState.Transitioning)
                    {
                        transitionData.State = TransitionState.Idle;
                        transitionData.ElapsedTime = 0;
                        transitionData.Reparented = false;
                        transitionData.ActiveProperties = TransitionProperty.None;
                    }
                    else if (transitionData.State == TransitionState.Exiting)
                    {
                        // Upstream removes without revisiting index i, so the element swapped into i is skipped this frame.
                        RemoveSwapback(transitionDatas, i);
                    }
                }
            }
        }
    }

    // clay.h: Clay__MemCmp on two Clay_Colors
    private static bool BitwiseEqual(Color a, Color b) =>
        BitConverter.SingleToInt32Bits(a.R) == BitConverter.SingleToInt32Bits(b.R) &&
        BitConverter.SingleToInt32Bits(a.G) == BitConverter.SingleToInt32Bits(b.G) &&
        BitConverter.SingleToInt32Bits(a.B) == BitConverter.SingleToInt32Bits(b.B) &&
        BitConverter.SingleToInt32Bits(a.A) == BitConverter.SingleToInt32Bits(b.A);

    // clay.h: Clay_ApplyTransitionedPropertiesToElement
    private static void ApplyTransitionedPropertiesToElement(LayoutElement currentElement, TransitionProperty properties, TransitionData currentTransitionData, ref BoundingBox boundingBox, bool reparented)
    {
        if ((properties & TransitionProperty.Width) != 0)
        {
            if (!reparented)
            {
                currentElement.Dimensions.Width = currentTransitionData.BoundingBox.Width;
                currentElement.Config.Layout.Sizing.Width = SizingAxis.Fixed(currentTransitionData.BoundingBox.Width);
            }
            else
            {
                boundingBox.Width = currentTransitionData.BoundingBox.Width;
            }
        }
        if ((properties & TransitionProperty.Height) != 0)
        {
            if (!reparented)
            {
                currentElement.Dimensions.Height = currentTransitionData.BoundingBox.Height;
                currentElement.Config.Layout.Sizing.Height = SizingAxis.Fixed(currentTransitionData.BoundingBox.Height);
            }
            else
            {
                boundingBox.Height = currentTransitionData.BoundingBox.Height;
            }
        }
        if ((properties & TransitionProperty.X) != 0)
        {
            boundingBox.X = currentTransitionData.BoundingBox.X;
        }
        if ((properties & TransitionProperty.Y) != 0)
        {
            boundingBox.Y = currentTransitionData.BoundingBox.Y;
        }
        if ((properties & TransitionProperty.OverlayColor) != 0)
        {
            currentElement.Config.OverlayColor = currentTransitionData.OverlayColor;
        }
        if ((properties & TransitionProperty.BackgroundColor) != 0)
        {
            currentElement.Config.BackgroundColor = currentTransitionData.BackgroundColor;
        }
        if ((properties & TransitionProperty.BorderColor) != 0)
        {
            currentElement.Config.Border.Color = currentTransitionData.BorderColor;
        }
        if ((properties & TransitionProperty.BorderWidth) != 0)
        {
            currentElement.Config.Border.Width = currentTransitionData.BorderWidth;
        }
    }

    // clay.h: Clay__CloneElementsWithExitTransition. Upstream copies each subtree into the top of the
    // element arrays so it survives the next frame; the port deep-copies it into fresh objects.
    private void CloneElementsWithExitTransition()
    {
        foreach (TransitionDataInternal data in transitionDatas)
        {
            if (data.TransitionOut)
            {
                data.ElementThisFrame = DeepClone(data.ElementThisFrame);
            }
        }
    }

    private static LayoutElement DeepClone(LayoutElement source)
    {
        LayoutElement root = new();
        root.CopyFrom(source);
        Queue<LayoutElement> pending = new();
        pending.Enqueue(root);
        while (pending.Count > 0)
        {
            LayoutElement element = pending.Dequeue();
            if (element.ChildCount == 0)
            {
                element.ChildStore = null;
                element.ChildStart = 0;
                continue;
            }
            ElementList store = new(element.ChildCount);
            for (int j = 0; j < element.ChildCount; j++)
            {
                LayoutElement child = new();
                child.CopyFrom(element.Child(j));
                store.Add(child);
                pending.Enqueue(child);
            }
            element.ChildStore = store;
            element.ChildStart = 0;
        }
        return root;
    }
}
