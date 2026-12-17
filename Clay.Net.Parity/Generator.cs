using Clay.Net;

namespace Clay.Net.Parity;

// Random layout trees covering every feature both engines share.
public sealed class Generator(int seed)
{
    private static readonly string[] Words = ["a", "clay", "layout", "engine", "port", "x", "wrapping", "is", "fun", "supercalifragilistic", "ok"];
    private readonly Random random = new(seed);
    private int nextId;
    public readonly List<string> Ids = [];

    public List<Node> Tree(int maxDepth = 4)
    {
        List<Node> roots = [];
        int count = random.Next(1, 4);
        for (int i = 0; i < count; i++)
        {
            roots.Add(Element(maxDepth, allowFloating: true));
        }
        return roots;
    }

    private bool Chance(double p) => random.NextDouble() < p;

    private T Pick<T>(params T[] items) => items[random.Next(items.Length)];

    private float F(int min, int max) => random.Next(min, max + 1);

    private SizingAxis Axis()
    {
        return random.Next(10) switch
        {
            0 or 1 or 2 => SizingAxis.Fit(Chance(0.2) ? F(0, 60) : 0, Chance(0.2) ? F(40, 300) : 0),
            3 or 4 or 5 => SizingAxis.Grow(Chance(0.2) ? F(0, 60) : 0, Chance(0.2) ? F(40, 300) : 0),
            6 or 7 => SizingAxis.Fixed(F(0, 250)),
            _ => SizingAxis.PercentOf(Pick(0.1f, 0.25f, 0.333f, 0.5f, 0.75f, 1f)),
        };
    }

    private Node Element(int depth, bool allowFloating)
    {
        ElementDeclaration d = default;
        d.Layout.Sizing = new Sizing(Axis(), Axis());
        if (Chance(0.6))
        {
            d.Layout.Padding = new Padding((ushort)random.Next(0, 12), (ushort)random.Next(0, 12), (ushort)random.Next(0, 12), (ushort)random.Next(0, 12));
        }
        d.Layout.ChildGap = (ushort)(Chance(0.6) ? random.Next(0, 16) : 0);
        d.Layout.LayoutDirection = Pick(LayoutDirection.LeftToRight, LayoutDirection.TopToBottom);
        d.Layout.ChildAlignment = new ChildAlignment(Pick(LayoutAlignmentX.Left, LayoutAlignmentX.Center, LayoutAlignmentX.Right), Pick(LayoutAlignmentY.Top, LayoutAlignmentY.Center, LayoutAlignmentY.Bottom));
        d.BackgroundColor = new Color(random.Next(256), random.Next(256), random.Next(256), 255);
        if (Chance(0.15))
        {
            d.Clip = new ClipElementConfig { Horizontal = Chance(0.6), Vertical = Chance(0.6), ChildOffset = Chance(0.5) ? new Vector2(-F(0, 40), -F(0, 40)) : default };
        }
        if (Chance(0.15))
        {
            d.Border = new BorderElementConfig { Color = new Color(10, 20, 30, 255), Width = new BorderWidth((ushort)random.Next(0, 4), (ushort)random.Next(0, 4), (ushort)random.Next(0, 4), (ushort)random.Next(0, 4), (ushort)random.Next(0, 5)) };
        }
        if (Chance(0.05))
        {
            d.AspectRatio = new AspectRatioElementConfig(Pick(0.5f, 1f, 1.5f, 16f / 9));
        }
        if (Chance(0.05))
        {
            d.OverlayColor = new Color(0, 0, 0, 128);
        }
        if (Chance(0.05))
        {
            d.Image = new ImageElementConfig("image");
        }
        if (allowFloating && Chance(0.1))
        {
            d.Floating = new FloatingElementConfig
            {
                AttachTo = Pick(FloatingAttachToElement.Parent, FloatingAttachToElement.Root, FloatingAttachToElement.Parent),
                AttachPoints = new FloatingAttachPoints((FloatingAttachPointType)random.Next(9), (FloatingAttachPointType)random.Next(9)),
                Offset = new Vector2(F(-20, 20), F(-20, 20)),
                Expand = Chance(0.3) ? new Dimensions(F(0, 5), F(0, 5)) : default,
                ZIndex = (short)random.Next(-2, 5),
                PointerCaptureMode = Pick(PointerCaptureMode.Capture, PointerCaptureMode.Passthrough),
                ClipTo = Pick(FloatingClipToElement.None, FloatingClipToElement.AttachedParent),
            };
        }

        string? id = null;
        if (Chance(0.5))
        {
            id = "el" + nextId++;
            Ids.Add(id);
        }
        Node node = Node.El(id, d);
        if (depth > 0)
        {
            int children = random.Next(0, 5);
            for (int i = 0; i < children; i++)
            {
                node.Children.Add(Chance(0.3) ? Text() : Element(depth - 1, allowFloating: true));
            }
        }
        return node;
    }

    private Node Text()
    {
        int words = random.Next(1, 12);
        List<string> parts = [];
        for (int i = 0; i < words; i++)
        {
            parts.Add(Pick(Words));
        }
        string text = string.Join(Chance(0.1) ? "\n" : " ", parts);
        if (Chance(0.1))
        {
            text += " ";
        }
        TextElementConfig config = new()
        {
            FontSize = Pick<ushort>(12, 16, 20),
            LetterSpacing = (ushort)(Chance(0.2) ? random.Next(0, 3) : 0),
            LineHeight = (ushort)(Chance(0.2) ? random.Next(14, 30) : 0),
            WrapMode = Pick(TextWrapMode.Words, TextWrapMode.Words, TextWrapMode.Newlines, TextWrapMode.None),
            TextAlignment = Pick(TextAlignment.Left, TextAlignment.Center, TextAlignment.Right),
            TextColor = new Color(255, 255, 255, 255),
        };
        return Node.Txt(text, config);
    }
}
