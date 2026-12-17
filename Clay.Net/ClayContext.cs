// Ported from Clay (https://github.com/nicbarker/clay), (c) 2024 Nic Barker, zlib licence.
// This is an altered C# version of clay.h, not the original. See PORTING.md for the source map.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Clay.Net.Internal;

namespace Clay.Net;

// clay.h: struct Clay_Context plus the public functions that act on the current context.
// Upstream keeps one global "current context"; the port makes each context an object (PORTING.md D2).
// A context is not thread-safe: build and query one layout at a time.
public sealed partial class ClayContext
{
    private static readonly uint RootContainerId = Hashing.HashString("Clay__RootContainer", 0).Id;
    private const float Epsilon = 0.01f; // clay.h: CLAY__EPSILON
    private const float MaxFloat = float.MaxValue; // clay.h: CLAY__MAXFLOAT

    private readonly ErrorHandler errorHandler;
    private readonly object? errorUserData;

    private Dimensions layoutDimensions;
    private bool rootResizedLastFrame;
    private PointerData pointerInfo = new(default, PointerDataInteractionState.Released);
    private bool disableCulling;
    private bool externalScrollHandlingEnabled;
    private uint generation;

    private MeasureTextFunction? measureText;
    private object? measureTextUserData;
    private QueryScrollOffsetFunction? queryScrollOffset;
    private object? queryScrollOffsetUserData;
    private bool textMeasurementFunctionNotSetWarned; // clay.h: booleanWarnings.textMeasurementFunctionNotSet

    // Ephemeral (reset every frame). clay.h: Clay__InitializeEphemeralMemory
    private readonly List<LayoutElement> elementPool = [];
    private int layoutElementCount;
    private readonly ElementList openLayoutElementStack = new();
    private readonly ElementList layoutElementChildren = new(256);
    private readonly ElementList layoutElementChildrenBuffer = new(256);
    private readonly List<WrappedTextLine> wrappedTextLines = [];
    private readonly List<LayoutElementTreeRoot> layoutElementTreeRoots = [];
    private readonly List<uint> openClipElementStack = [];
    private readonly List<RenderCommand> renderCommands = [];
    private LayoutElementTreeNode[] treeNodes = new LayoutElementTreeNode[256];
    private bool[] treeNodeVisited = new bool[256];
    private readonly ElementList bfsBuffer = new(256);
    private readonly ElementList resizableContainerBuffer = new(64);
    private readonly ElementList textElementsBuffer = new(64);
    private readonly ElementList aspectRatioElementsBuffer = new(16);

    // Persistent. clay.h: Clay__InitializePersistentMemory
    private readonly Dictionary<uint, HashMapItem> layoutElementsHashMap = [];
    private readonly HashMapItem defaultHashMapItem = new(); // clay.h: Clay_LayoutElementHashMapItem_DEFAULT
    private readonly Dictionary<MeasureTextCacheKey, MeasureTextCacheItem> measureTextCache = [];
    private readonly MeasureTextCacheItem defaultMeasureTextCacheItem = new();
    private readonly List<ElementId> pointerOverIds = [];
    private readonly List<ScrollContainerDataInternal> scrollContainerDatas = [];
    private readonly List<TransitionDataInternal> transitionDatas = [];

    // clay.h: Clay_Initialize
    public ClayContext(Dimensions layoutDimensions, ErrorHandler? errorHandler = null, object? errorUserData = null)
    {
        this.layoutDimensions = layoutDimensions;
        this.errorHandler = errorHandler ?? (static _ => { }); // clay.h: Clay__ErrorHandlerFunctionDefault
        this.errorUserData = errorUserData;
    }

    // clay.h: Clay_SetLayoutDimensions / Clay_GetLayoutDimensions
    public Dimensions LayoutDimensions
    {
        get => layoutDimensions;
        set
        {
            rootResizedLastFrame = !FloatEqual(layoutDimensions.Width, value.Width) || !FloatEqual(layoutDimensions.Height, value.Height);
            layoutDimensions = value;
        }
    }

    // clay.h: Clay_SetMeasureTextFunction
    public void SetMeasureTextFunction(MeasureTextFunction? function, object? userData = null)
    {
        measureText = function;
        measureTextUserData = userData;
    }

    // clay.h: Clay_SetQueryScrollOffsetFunction
    public void SetQueryScrollOffsetFunction(QueryScrollOffsetFunction? function, object? userData = null)
    {
        queryScrollOffset = function;
        queryScrollOffsetUserData = userData;
    }

    // clay.h: Clay_SetCullingEnabled (culling is on by default)
    public bool CullingEnabled
    {
        get => !disableCulling;
        set => disableCulling = !value;
    }

    // clay.h: Clay_SetExternalScrollHandlingEnabled
    public bool ExternalScrollHandlingEnabled
    {
        get => externalScrollHandlingEnabled;
        set => externalScrollHandlingEnabled = value;
    }

    // clay.h: Clay_GetPointerState
    public PointerData PointerState => pointerInfo;

    // clay.h: Clay_GetPointerOverIds
    public IReadOnlyList<ElementId> PointerOverIds => pointerOverIds;

    // The render commands produced by the last EndLayout.
    public ReadOnlySpan<RenderCommand> RenderCommands => CollectionsMarshal.AsSpan(renderCommands);

    // clay.h: Clay_GetOpenElementId
    public uint OpenElementId => GetOpenLayoutElement().Id;

    // clay.h: Clay_GetElementData
    public ElementData GetElementData(ElementId id) => GetElementData(id.Id);

    public ElementData GetElementData(uint id)
    {
        HashMapItem item = GetHashMapItem(id);
        if (item == defaultHashMapItem)
        {
            return default;
        }
        return new ElementData(item.BoundingBox, true);
    }

    // clay.h: Clay_ResetMeasureTextCache
    public void ResetMeasureTextCache() => measureTextCache.Clear();

    // clay.c (fork export): Clay_HasActiveTransitions
    public bool HasActiveTransitions
    {
        get
        {
            foreach (TransitionDataInternal data in transitionDatas)
            {
                if (data.State != TransitionState.Idle)
                {
                    return true;
                }
            }
            return false;
        }
    }

    private void Error(ErrorType type, string text) => errorHandler(new ErrorData(type, text, errorUserData));

    // clay.h: Clay__FloatEqual
    private static bool FloatEqual(float left, float right)
    {
        float subtracted = left - right;
        return subtracted < Epsilon && subtracted > -Epsilon;
    }

    // clay.h: CLAY__MAX / CLAY__MIN (ternaries: on equal or NaN inputs they return the second argument)
    private static float Max(float x, float y) => x > y ? x : y;
    private static float Min(float x, float y) => x < y ? x : y;

    private static void RemoveSwapback<T>(List<T> list, int index)
    {
        int last = list.Count - 1;
        list[index] = list[last];
        list.RemoveAt(last);
    }

    private LayoutElement GetOpenLayoutElement() => openLayoutElementStack[openLayoutElementStack.Count - 1];

    private LayoutElement GetParentElement() => openLayoutElementStack[openLayoutElementStack.Count - 2];

    // clay.h: Clay_LayoutElementArray_Add for an empty element. Elements are pooled across frames.
    private LayoutElement AddLayoutElement()
    {
        LayoutElement element;
        if (layoutElementCount < elementPool.Count)
        {
            element = elementPool[layoutElementCount];
            element.Reset();
        }
        else
        {
            element = new LayoutElement();
            elementPool.Add(element);
        }
        layoutElementCount++;
        return element;
    }

    private LayoutElement AddLayoutElementCopy(LayoutElement source)
    {
        LayoutElement element = AddLayoutElement();
        element.CopyFrom(source);
        return element;
    }

    // clay.h: Clay__GetHashMapItem
    private HashMapItem GetHashMapItem(uint id) =>
        layoutElementsHashMap.TryGetValue(id, out HashMapItem? item) ? item : defaultHashMapItem;

    // clay.h: Clay__AddHashMapItem
    private HashMapItem AddHashMapItem(ElementId elementId, LayoutElement layoutElement)
    {
        if (layoutElementsHashMap.TryGetValue(elementId.Id, out HashMapItem? hashItem))
        {
            if (hashItem.Generation <= generation) // First collision - assume this is the "same" element
            {
                hashItem.AppearedThisFrame = hashItem.Generation < generation;
                hashItem.ElementId = elementId;
                hashItem.Generation = generation + 1;
                hashItem.LayoutElement = layoutElement;
                hashItem.OnHoverFunction = null;
                hashItem.HoverFunctionUserData = null;
            }
            else // Multiple collisions this frame - two elements have the same ID
            {
                Error(ErrorType.DuplicateId, "An element with this ID was already previously declared during this layout.");
            }
            return hashItem;
        }
        hashItem = new HashMapItem
        {
            ElementId = elementId,
            LayoutElement = layoutElement,
            Generation = generation + 1,
            AppearedThisFrame = true,
        };
        layoutElementsHashMap.Add(elementId.Id, hashItem);
        return hashItem;
    }
}
