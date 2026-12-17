using Clay.Net;

namespace Clay.Net.Parity;

// A layout tree described once and replayed through both engines.
public sealed class Node
{
    public string? Id;
    public ElementDeclaration Decl;
    public List<Node> Children = [];
    public string? Text; // non-null => text leaf
    public TextElementConfig TextConfig;
    public TransitionPreset Transition; // applied on top of Decl.Transition by each engine

    public static Node El(string? id, ElementDeclaration decl, params Node[] children) =>
        new() { Id = id, Decl = decl, Children = [.. children] };

    public static Node Txt(string text, TextElementConfig config) => new() { Text = text, TextConfig = config };
}

// One frame of input.
public sealed record FrameInput(Dimensions Size, Vector2 Pointer, bool PointerDown, Vector2 ScrollDelta, float DeltaTime = 1f / 60);

public readonly record struct Command(RenderCommandType Type, uint Id, float X, float Y, float W, float H, short Z, string? Text);

public sealed class FrameResult
{
    public List<Command> Commands = [];
    public List<uint> PointerOver = [];
    public SortedDictionary<string, (bool Found, BoundingBox Box)> Elements = new(StringComparer.Ordinal);
    public SortedDictionary<string, (bool Found, Vector2 Position, Dimensions Content)> Scroll = new(StringComparer.Ordinal);
    public List<ErrorType> Errors = [];
}

public interface IEngine : IDisposable
{
    FrameResult Run(IReadOnlyList<Node> roots, FrameInput input, IReadOnlyCollection<string> queryIds);
}

// Deterministic fake font shared by both engines: per-character advance depends on the character.
public static class FakeFont
{
    public static Dimensions Measure(ReadOnlySpan<char> text, ushort fontSize, ushort letterSpacing)
    {
        float scale = (fontSize == 0 ? 16 : fontSize) / 16f;
        float width = 0;
        foreach (char c in text)
        {
            width += (5 + (c % 7)) * scale + letterSpacing;
        }
        return new Dimensions(width, MathF.Round(20 * scale));
    }
}

// Transition callbacks can't be shared between engines as delegates, so trees name a preset and each
// engine supplies its own equivalent callbacks (managed for the port, unmanaged for native Clay).
public enum TransitionPreset
{
    None,
    EaseOut, // handler only: animates moves, resizes and colour changes
    EaseOutEnterExit, // also slides in from the left on enter and shrinks to nothing on exit
}

public static class TransitionStates
{
    public const TransitionProperty Properties = TransitionProperty.BoundingBox | TransitionProperty.BackgroundColor;
    public const float Duration = 0.2f;

    public static TransitionData Enter(TransitionData target, TransitionProperty properties)
    {
        target.BoundingBox.X -= 50;
        target.BackgroundColor.A = 0;
        return target;
    }

    public static TransitionData Exit(TransitionData initial, TransitionProperty properties)
    {
        initial.BoundingBox.Width = 0;
        initial.BoundingBox.Height = 0;
        initial.BackgroundColor.A = 0;
        return initial;
    }
}
