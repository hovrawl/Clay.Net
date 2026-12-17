using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Clay_cs;
using Native = Clay_cs.Clay;

namespace Clay.Net.Parity;

// Drives the upstream C implementation through the Hovrawl.Clay.Net binding. Native Clay has one global
// "current context", so engines must not be used concurrently (xunit runs this collection serially).
public sealed unsafe class NativeEngine : IEngine
{
    private static readonly ClayErrorDelegate ErrorDelegate = OnError;
    private static readonly ClayMeasureTextDelegate MeasureDelegate = Measure;
    private static readonly List<ErrorType> Errors = [];

    private readonly ClayArenaHandle arena;
    private readonly Clay_Context* context;

    public NativeEngine(Clay.Net.Dimensions size)
    {
        arena = Native.CreateArena(Native.MinMemorySize());
        context = Native.Initialize(arena, new Clay_Dimensions { width = size.Width, height = size.Height }, ErrorDelegate);
        Native.SetMeasureTextFunction(MeasureDelegate);
    }

    private static void OnError(Clay_ErrorData data) => Errors.Add((ErrorType)data.errorType);

    private static Clay_Dimensions Measure(Clay_StringSlice slice, Clay_TextElementConfig* config, void* userData)
    {
        string text = Encoding.UTF8.GetString((byte*)slice.chars, slice.length);
        Clay.Net.Dimensions d = FakeFont.Measure(text, config->fontSize, config->letterSpacing);
        return new Clay_Dimensions { width = d.Width, height = d.Height };
    }

    public FrameResult Run(IReadOnlyList<Node> roots, FrameInput input, IReadOnlyCollection<string> queryIds)
    {
        Native.SetCurrentContext(context);
        Native.SetMeasureTextFunction(MeasureDelegate);
        Errors.Clear();
        FrameResult result = new();
        Native.SetLayoutDimensions(new Clay_Dimensions { width = input.Size.Width, height = input.Size.Height });
        Native.SetPointerState(new System.Numerics.Vector2(input.Pointer.X, input.Pointer.Y), input.PointerDown);
        Clay_ElementIdArray over = Native.GetPointerOverIds();
        for (int i = 0; i < over.length; i++)
        {
            result.PointerOver.Add(over.internalArray[i].id);
        }
        Native.UpdateScrollContainers(false, new System.Numerics.Vector2(input.ScrollDelta.X, input.ScrollDelta.Y), input.DeltaTime);
        Native.BeginLayout();
        foreach (Node node in roots)
        {
            Emit(node);
        }
        Clay_RenderCommandArray commands = Native.EndLayout(input.DeltaTime);
        for (int i = 0; i < commands.length; i++)
        {
            Clay_RenderCommand c = commands.internalArray[i];
            string? text = c.commandType == Clay_RenderCommandType.CLAY_RENDER_COMMAND_TYPE_TEXT
                ? Encoding.UTF8.GetString((byte*)c.renderData.text.stringContents.chars, c.renderData.text.stringContents.length)
                : null;
            result.Commands.Add(new Command((Clay.Net.RenderCommandType)c.commandType, c.id, c.boundingBox.x, c.boundingBox.y, c.boundingBox.width, c.boundingBox.height, c.zIndex, text));
        }
        foreach (string id in queryIds)
        {
            Clay_ElementId elementId = Native.Id(id);
            Clay_ElementData data = Native.GetElementData(elementId);
            result.Elements[id] = (data.found, new Clay.Net.BoundingBox(data.boundingBox.x, data.boundingBox.y, data.boundingBox.width, data.boundingBox.height));
            Clay_ScrollContainerData scroll = Native.GetScrollContainerData(elementId);
            if (scroll.found)
            {
                result.Scroll[id] = (true, new Clay.Net.Vector2(scroll.scrollPosition->x, scroll.scrollPosition->y),
                    new Clay.Net.Dimensions(scroll.contentDimensions.width, scroll.contentDimensions.height));
            }
        }
        result.Errors.AddRange(Errors);
        return result;
    }

    private static void Emit(Node node)
    {
        if (node.Text is not null)
        {
            Native.TextElement(node.Text, ToNative(node.TextConfig));
            return;
        }
        using ClayElement element = node.Id is not null ? Native.OpenElement(Native.Id(node.Id)) : Native.OpenElement();
        Clay_ElementDeclaration decl = ToNative(node.Decl);
        if (node.Transition != TransitionPreset.None)
        {
            decl.transition.handler = Native.EaseOutHandler;
            decl.transition.duration = TransitionStates.Duration;
            decl.transition.properties = (Clay_TransitionProperty)TransitionStates.Properties;
            if (node.Transition == TransitionPreset.EaseOutEnterExit)
            {
                decl.transition.enter.setInitialState = &EnterState;
                decl.transition.enter.trigger = Clay_TransitionEnterTriggerType.CLAY_TRANSITION_ENTER_TRIGGER_ON_FIRST_PARENT_FRAME;
                decl.transition.exit.setFinalState = &ExitState;
                decl.transition.exit.siblingOrdering = Clay_ExitTransitionSiblingOrdering.CLAY_EXIT_TRANSITION_ORDERING_NATURAL_ORDER;
            }
        }
        Native.ConfigureOpenElement(decl);
        foreach (Node child in node.Children)
        {
            Emit(child);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static Clay_TransitionData EnterState(Clay_TransitionData target, Clay_TransitionProperty properties) =>
        ToNative(TransitionStates.Enter(FromNative(target), (TransitionProperty)properties));

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static Clay_TransitionData ExitState(Clay_TransitionData initial, Clay_TransitionProperty properties) =>
        ToNative(TransitionStates.Exit(FromNative(initial), (TransitionProperty)properties));

    private static TransitionData FromNative(Clay_TransitionData d) => new()
    {
        BoundingBox = new Clay.Net.BoundingBox(d.boundingBox.x, d.boundingBox.y, d.boundingBox.width, d.boundingBox.height),
        BackgroundColor = new Clay.Net.Color(d.backgroundColor.r, d.backgroundColor.g, d.backgroundColor.b, d.backgroundColor.a),
        OverlayColor = new Clay.Net.Color(d.overlayColor.r, d.overlayColor.g, d.overlayColor.b, d.overlayColor.a),
        BorderColor = new Clay.Net.Color(d.borderColor.r, d.borderColor.g, d.borderColor.b, d.borderColor.a),
        BorderWidth = new BorderWidth(d.borderWidth.left, d.borderWidth.right, d.borderWidth.top, d.borderWidth.bottom, d.borderWidth.betweenChildren),
    };

    private static Clay_TransitionData ToNative(TransitionData d) => new()
    {
        boundingBox = new Clay_BoundingBox { x = d.BoundingBox.X, y = d.BoundingBox.Y, width = d.BoundingBox.Width, height = d.BoundingBox.Height },
        backgroundColor = C(d.BackgroundColor),
        overlayColor = C(d.OverlayColor),
        borderColor = C(d.BorderColor),
        borderWidth = new Clay_BorderWidth { left = d.BorderWidth.Left, right = d.BorderWidth.Right, top = d.BorderWidth.Top, bottom = d.BorderWidth.Bottom, betweenChildren = d.BorderWidth.BetweenChildren },
    };

    private static Clay_Color C(Clay.Net.Color c) => new() { r = c.R, g = c.G, b = c.B, a = c.A };

    private static Clay_SizingAxis S(SizingAxis a)
    {
        Clay_SizingAxis n = new() { type = (Clay__SizingType)a.Type };
        if (a.Type == SizingType.Percent)
        {
            n.size.percent = a.Percent;
        }
        else
        {
            n.size.minMax = new Clay_SizingMinMax { min = a.Min, max = a.Max };
        }
        return n;
    }

    public static Clay_TextElementConfig ToNative(TextElementConfig t) => new()
    {
        textColor = C(t.TextColor),
        fontId = t.FontId,
        fontSize = t.FontSize,
        letterSpacing = t.LetterSpacing,
        lineHeight = t.LineHeight,
        wrapMode = (Clay_TextElementConfigWrapMode)t.WrapMode,
        textAlignment = (Clay_TextAlignment)t.TextAlignment,
    };

    public static Clay_ElementDeclaration ToNative(in ElementDeclaration d)
    {
        Clay_ElementDeclaration n = default;
        n.layout.sizing.width = S(d.Layout.Sizing.Width);
        n.layout.sizing.height = S(d.Layout.Sizing.Height);
        n.layout.padding = new Clay_Padding { left = d.Layout.Padding.Left, right = d.Layout.Padding.Right, top = d.Layout.Padding.Top, bottom = d.Layout.Padding.Bottom };
        n.layout.childGap = d.Layout.ChildGap;
        n.layout.childAlignment = new Clay_ChildAlignment { x = (Clay_LayoutAlignmentX)d.Layout.ChildAlignment.X, y = (Clay_LayoutAlignmentY)d.Layout.ChildAlignment.Y };
        n.layout.layoutDirection = (Clay_LayoutDirection)d.Layout.LayoutDirection;
        n.backgroundColor = C(d.BackgroundColor);
        n.overlayColor = C(d.OverlayColor);
        n.cornerRadius = new Clay_CornerRadius { topLeft = d.CornerRadius.TopLeft, topRight = d.CornerRadius.TopRight, bottomLeft = d.CornerRadius.BottomLeft, bottomRight = d.CornerRadius.BottomRight };
        n.aspectRatio.aspectRatio = d.AspectRatio.AspectRatio;
        n.image.imageData = d.Image.ImageData is null ? null : (void*)1;
        n.custom.customData = d.Custom.CustomData is null ? null : (void*)1;
        n.floating = new Clay_FloatingElementConfig
        {
            offset = new Clay_Vector2 { x = d.Floating.Offset.X, y = d.Floating.Offset.Y },
            expand = new Clay_Dimensions { width = d.Floating.Expand.Width, height = d.Floating.Expand.Height },
            parentId = d.Floating.ParentId,
            zIndex = d.Floating.ZIndex,
            attachPoints = new Clay_FloatingAttachPoints { element = (Clay_FloatingAttachPointType)d.Floating.AttachPoints.Element, parent = (Clay_FloatingAttachPointType)d.Floating.AttachPoints.Parent },
            pointerCaptureMode = (Clay_PointerCaptureMode)d.Floating.PointerCaptureMode,
            attachTo = (Clay_FloatingAttachToElement)d.Floating.AttachTo,
            clipTo = (Clay_FloatingClipToElement)d.Floating.ClipTo,
        };
        n.clip = new Clay_ClipElementConfig { horizontal = d.Clip.Horizontal, vertical = d.Clip.Vertical, childOffset = new Clay_Vector2 { x = d.Clip.ChildOffset.X, y = d.Clip.ChildOffset.Y } };
        n.border = new Clay_BorderElementConfig
        {
            color = C(d.Border.Color),
            width = new Clay_BorderWidth { left = d.Border.Width.Left, right = d.Border.Width.Right, top = d.Border.Width.Top, bottom = d.Border.Width.Bottom, betweenChildren = d.Border.Width.BetweenChildren },
        };
        return n;
    }

    public void Dispose()
    {
        // Clay_Initialize and Clay_MinMemorySize read the current context, so never leave it dangling.
        Native.SetCurrentContext(null);
        arena.Dispose();
    }
}
