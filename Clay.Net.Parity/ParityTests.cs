using Clay.Net;
using Xunit;
using Xunit.Abstractions;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Clay.Net.Parity;

// Runs identical layouts through upstream Clay (native, via the binding) and the C# port, and requires
// identical output: every render command (type, id, box, z, text), every queried element box, the
// hovered ids and scroll state, and the errors raised.
public sealed class ParityTests(ITestOutputHelper output)
{
    private const float Tolerance = 0.001f;

    public static IEnumerable<object[]> Seeds() => Enumerable.Range(1, int.TryParse(Environment.GetEnvironmentVariable("CLAY_PARITY_SEEDS"), out int n) ? n : 300).Select(i => new object[] { i });

    [Theory]
    [MemberData(nameof(Seeds))]
    public void RandomTreeMatchesNative(int seed)
    {
        Generator generator = new(seed);
        List<Node> tree = generator.Tree();
        Random random = new(seed * 7919);
        Dimensions size = new(random.Next(200, 1000), random.Next(150, 800));
        FrameInput[] frames =
        [
            new(size, new Vector2(-1, -1), false, default),
            new(size, new Vector2(random.Next(0, (int)size.Width), random.Next(0, (int)size.Height)), false, default),
            new(size, new Vector2(random.Next(0, (int)size.Width), random.Next(0, (int)size.Height)), false, new Vector2(0, -random.Next(1, 4))),
            new(new Dimensions(size.Width * 0.6f, size.Height * 1.1f), new Vector2(size.Width / 3, size.Height / 3), true, default),
        ];
        AssertSame(tree, frames, generator.Ids, $"seed {seed}");
    }

    // Seed 4133 makes upstream Clay spin forever in the shrink loop of Clay__SizeContainersAlongAxis
    // (a percent child of a parent smaller than its own padding ends up with a negative height).
    [Fact]
    public void PortTerminatesWhereUpstreamHangs()
    {
        Generator generator = new(4133);
        List<Node> tree = generator.Tree();
        using PortEngine port = new(new Dimensions(800, 600));
        Random random = new(4133 * 7919);
        Dimensions size = new(random.Next(200, 1000), random.Next(150, 800));
        port.Run(tree, new FrameInput(size, new Vector2(-1, -1), false, default), generator.Ids);
        Assert.True(port.Context.upstreamHangGuardTrips > 0);
    }

    [Fact]
    public void ShrinkingGrowAndFitSiblings()
    {
        ElementDeclaration row = default;
        row.Layout.Sizing = new Sizing(SizingAxis.Fixed(300), SizingAxis.Fit());
        row.Layout.ChildGap = 8;
        row.Layout.Padding = Padding.All(4);
        ElementDeclaration grow = default;
        grow.Layout.Sizing = new Sizing(SizingAxis.Grow(), SizingAxis.Fixed(20));
        grow.BackgroundColor = new Color(1, 2, 3, 255);
        ElementDeclaration fit = default;
        fit.Layout.Sizing = new Sizing(SizingAxis.Fit(), SizingAxis.Fit());
        fit.BackgroundColor = new Color(1, 2, 3, 255);
        TextElementConfig text = new() { FontSize = 16 };
        List<Node> tree =
        [
            Node.El("row", row,
                Node.El("grow", grow),
                Node.El("fit", fit, Node.Txt("a long label that will have to wrap somewhere", text)),
                Node.El("grow2", grow)),
        ];
        AssertSame(tree, [new(new Dimensions(800, 600), default, false, default)], ["row", "grow", "fit", "grow2"], "shrink");
    }

    [Fact]
    public void ScrollContainerKeepsPositionAcrossFrames()
    {
        ElementDeclaration scroll = default;
        scroll.Layout.Sizing = new Sizing(SizingAxis.Fixed(200), SizingAxis.Fixed(100));
        scroll.Layout.LayoutDirection = LayoutDirection.TopToBottom;
        scroll.Clip = new ClipElementConfig { Vertical = true, ChildOffset = new Vector2(0, -30) };
        ElementDeclaration item = default;
        item.Layout.Sizing = new Sizing(SizingAxis.Grow(), SizingAxis.Fixed(40));
        item.BackgroundColor = new Color(9, 9, 9, 255);
        Node list = Node.El("list", scroll);
        for (int i = 0; i < 10; i++)
        {
            list.Children.Add(Node.El("item" + i, item));
        }
        FrameInput[] frames =
        [
            new(new Dimensions(400, 300), new Vector2(50, 50), false, default),
            new(new Dimensions(400, 300), new Vector2(50, 50), false, new Vector2(0, -2)),
            new(new Dimensions(400, 300), new Vector2(50, 50), false, new Vector2(0, -2)),
        ];
        AssertSame([list], frames, ["list", "item0", "item9"], "scroll");
    }

    [Theory]
    [InlineData(TransitionPreset.EaseOut)]
    [InlineData(TransitionPreset.EaseOutEnterExit)]
    public void TransitionsMatchNative(TransitionPreset preset)
    {
        ElementDeclaration column = default;
        column.Layout.Sizing = new Sizing(SizingAxis.Fixed(300), SizingAxis.Grow());
        column.Layout.LayoutDirection = LayoutDirection.TopToBottom;
        column.Layout.ChildGap = 6;
        column.Layout.Padding = Padding.All(10);
        List<Node> Tree(string[] items, float wideWidth)
        {
            Node root = Node.El("column", column);
            foreach (string item in items)
            {
                ElementDeclaration d = default;
                d.Layout.Sizing = new Sizing(item == "c" ? SizingAxis.Fixed(wideWidth) : SizingAxis.Grow(), SizingAxis.Fixed(30));
                d.BackgroundColor = item == "c" && wideWidth > 100 ? new Color(200, 10, 10, 255) : new Color(10, 200, 10, 255);
                Node child = Node.El(item, d, Node.El(item + "-inner", new ElementDeclaration { BackgroundColor = new Color(1, 1, 1, 255), Layout = new LayoutConfig { Sizing = new Sizing(SizingAxis.Fixed(10), SizingAxis.Fixed(10)) } }));
                child.Transition = preset;
                root.Children.Add(child);
            }
            return [root];
        }
        string[][] script = [["a", "b", "c"], ["a", "b", "c"], ["a", "c"], ["a", "c"], ["a", "c"], ["c", "a", "d"], ["c", "a", "d"], ["c", "a", "d"], ["c", "a", "d"], ["c", "d"], ["c", "d"], ["c", "d"], ["c", "d"], ["c", "d"], ["c", "d"]];
        using NativeEngine native = new(new Dimensions(500, 400));
        using PortEngine port = new(new Dimensions(500, 400));
        string[] ids = ["column", "a", "b", "c", "d", "a-inner", "c-inner"];
        for (int f = 0; f < script.Length; f++)
        {
            List<Node> tree = Tree(script[f], f >= 3 ? 220 : 80);
            FrameInput input = new(new Dimensions(500, 400), new Vector2(40, 40), false, default, 0.05f);
            CompareFrame(native.Run(tree, input, ids), port.Run(tree, input, ids), $"{preset}, frame {f}");
            Assert.Equal(NativeHasActiveTransitions(), port.Context.HasActiveTransitions);
        }
    }

    private static bool NativeHasActiveTransitions() => Clay_cs.Clay.HasActiveTransitions();

    private void AssertSame(List<Node> tree, FrameInput[] frames, IReadOnlyCollection<string> ids, string label)
    {
        using NativeEngine native = new(frames[0].Size);
        using PortEngine port = new(frames[0].Size);
        for (int f = 0; f < frames.Length; f++)
        {
            FrameResult actual = port.Run(tree, frames[f], ids);
            string where = $"{label}, frame {f}";
            if (port.Context.upstreamHangGuardTrips > 0)
            {
                // Upstream Clay never returns from this layout (PORTING.md D5), so there is nothing to compare.
                output.WriteLine($"{where}: upstream would hang here; the port terminated. Remaining frames skipped.");
                return;
            }
            FrameResult expected = native.Run(tree, frames[f], ids);
            CompareFrame(expected, actual, where);
        }
    }

    private void CompareFrame(FrameResult expected, FrameResult actual, string where)
    {
        Assert.True(expected.Errors.SequenceEqual(actual.Errors), $"{where}: errors native=[{string.Join(",", expected.Errors)}] port=[{string.Join(",", actual.Errors)}]");
        if (expected.Commands.Count != actual.Commands.Count)
        {
            Dump(expected, actual);
        }
        Assert.True(expected.Commands.Count == actual.Commands.Count, $"{where}: command count native={expected.Commands.Count} port={actual.Commands.Count}");
        for (int i = 0; i < expected.Commands.Count; i++)
        {
            Command e = expected.Commands[i];
            Command a = actual.Commands[i];
            bool same = e.Type == a.Type && e.Id == a.Id && e.Z == a.Z && e.Text == a.Text &&
                        Near(e.X, a.X) && Near(e.Y, a.Y) && Near(e.W, a.W) && Near(e.H, a.H);
            if (!same)
            {
                Dump(expected, actual);
            }
            Assert.True(same, $"{where}: command {i} native={e} port={a}");
        }
        foreach ((string id, (bool found, BoundingBox box)) in expected.Elements)
        {
            (bool found, BoundingBox box) other = actual.Elements[id];
            Assert.True(found == other.found && Near(box, other.box), $"{where}: element {id} native={box} ({found}) port={other.box} ({other.found})");
        }
        Assert.True(expected.Scroll.Keys.SequenceEqual(actual.Scroll.Keys), $"{where}: scroll containers differ");
        foreach ((string id, var s) in expected.Scroll)
        {
            var other = actual.Scroll[id];
            Assert.True(Near(s.Position.X, other.Position.X) && Near(s.Position.Y, other.Position.Y) &&
                        Near(s.Content.Width, other.Content.Width) && Near(s.Content.Height, other.Content.Height),
                $"{where}: scroll {id} native={s} port={other}");
        }
        Assert.True(expected.PointerOver.SequenceEqual(actual.PointerOver),
            $"{where}: pointer over native=[{string.Join(",", expected.PointerOver)}] port=[{string.Join(",", actual.PointerOver)}]");
    }

    private void Dump(FrameResult expected, FrameResult actual)
    {
        int n = Math.Max(expected.Commands.Count, actual.Commands.Count);
        for (int i = 0; i < n; i++)
        {
            string e = i < expected.Commands.Count ? expected.Commands[i].ToString() : "-";
            string a = i < actual.Commands.Count ? actual.Commands[i].ToString() : "-";
            output.WriteLine($"{i,3} {(e == a ? "  " : "!!")} native {e}\n           port   {a}");
        }
    }

    private static bool Near(float a, float b) =>
        a == b || MathF.Abs(a - b) <= Tolerance * MathF.Max(1, MathF.Max(MathF.Abs(a), MathF.Abs(b))) || (float.IsNaN(a) && float.IsNaN(b));

    private static bool Near(BoundingBox a, BoundingBox b) => Near(a.X, b.X) && Near(a.Y, b.Y) && Near(a.Width, b.Width) && Near(a.Height, b.Height);
}
