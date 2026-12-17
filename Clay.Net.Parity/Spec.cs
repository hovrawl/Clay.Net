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
