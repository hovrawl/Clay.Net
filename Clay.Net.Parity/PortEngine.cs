using Clay.Net;

namespace Clay.Net.Parity;

public sealed class PortEngine : IEngine
{
    private readonly ClayContext context;
    private readonly List<ErrorType> errors = [];

    public PortEngine(Dimensions size)
    {
        context = new ClayContext(size, e => errors.Add(e.ErrorType));
        context.SetMeasureTextFunction(static (TextSlice text, in TextElementConfig config, object? _) =>
            FakeFont.Measure(text.Span, config.FontSize, config.LetterSpacing));
    }

    public ClayContext Context => context;

    public FrameResult Run(IReadOnlyList<Node> roots, FrameInput input, IReadOnlyCollection<string> queryIds)
    {
        errors.Clear();
        FrameResult result = new();
        context.LayoutDimensions = input.Size;
        context.SetPointerState(input.Pointer, input.PointerDown);
        result.PointerOver.AddRange(context.PointerOverIds.Select(id => id.Id));
        context.UpdateScrollContainers(false, input.ScrollDelta, input.DeltaTime);
        context.BeginLayout();
        foreach (Node node in roots)
        {
            Emit(node);
        }
        ReadOnlySpan<RenderCommand> commands = context.EndLayout(input.DeltaTime);
        foreach (RenderCommand c in commands)
        {
            string? text = c.CommandType == RenderCommandType.Text ? c.RenderData.Text.StringContents.ToString() : null;
            result.Commands.Add(new Command(c.CommandType, c.Id, c.BoundingBox.X, c.BoundingBox.Y, c.BoundingBox.Width, c.BoundingBox.Height, c.ZIndex, text));
        }
        foreach (string id in queryIds)
        {
            ElementData data = context.GetElementData(ElementId.From(id));
            result.Elements[id] = (data.Found, data.BoundingBox);
            ScrollContainerData scroll = context.GetScrollContainerData(ElementId.From(id));
            if (scroll.Found)
            {
                result.Scroll[id] = (true, scroll.ScrollPosition, scroll.ContentDimensions);
            }
        }
        result.Errors.AddRange(errors);
        return result;
    }

    private void Emit(Node node)
    {
        if (node.Text is not null)
        {
            context.Text(node.Text, node.TextConfig);
            return;
        }
        if (node.Id is not null)
        {
            context.OpenElement(ElementId.From(node.Id));
        }
        else
        {
            context.OpenElement();
        }
        ElementDeclaration decl = node.Decl;
        if (node.Transition != TransitionPreset.None)
        {
            decl.Transition.Handler = Transitions.EaseOut;
            decl.Transition.Duration = TransitionStates.Duration;
            decl.Transition.Properties = TransitionStates.Properties;
            if (node.Transition == TransitionPreset.EaseOutEnterExit)
            {
                decl.Transition.Enter.SetInitialState = TransitionStates.Enter;
                decl.Transition.Enter.Trigger = TransitionEnterTriggerType.TriggerOnFirstParentFrame;
                decl.Transition.Exit.SetFinalState = TransitionStates.Exit;
                decl.Transition.Exit.SiblingOrdering = ExitTransitionSiblingOrdering.NaturalOrder;
            }
        }
        context.ConfigureOpenElement(decl);
        foreach (Node child in node.Children)
        {
            Emit(child);
        }
        context.CloseElement();
    }

    public void Dispose()
    {
    }
}
