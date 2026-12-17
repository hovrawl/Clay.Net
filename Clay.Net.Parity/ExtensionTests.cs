using Clay.Net;
using Xunit;

namespace Clay.Net.Parity;

// Behaviour the port adds on top of upstream Clay (PORTING.md D4). No native comparison is possible.
public sealed class ExtensionTests
{
    private static readonly TextElementConfig NoWrap = new() { FontSize = 16, WrapMode = TextWrapMode.None };
    private const string LongWord = "abcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyz"; // one word: min width == full width

    private static (BoundingBox Label, BoundingBox Fixed) RowWithLabel(float rowWidth, SizingAxis labelWidth)
    {
        using PortEngine engine = new(new Dimensions(800, 600));
        ClayContext clay = engine.Context;
        clay.BeginLayout();
        ElementDeclaration row = default;
        row.Layout.Sizing = new Sizing(SizingAxis.Fixed(rowWidth), SizingAxis.Fit());
        using (clay.Element(ElementId.From("row"), row))
        {
            ElementDeclaration label = default;
            label.Layout.Sizing = new Sizing(labelWidth, SizingAxis.Fit());
            using (clay.Element(ElementId.From("label"), label))
            {
                clay.Text(LongWord, NoWrap);
            }
            ElementDeclaration icon = default;
            icon.Layout.Sizing = new Sizing(SizingAxis.Fixed(50), SizingAxis.Fixed(20));
            using (clay.Element(ElementId.From("icon"), icon))
            {
            }
        }
        clay.EndLayout();
        return (clay.GetElementData(ElementId.From("label")).BoundingBox, clay.GetElementData(ElementId.From("icon")).BoundingBox);
    }

    private static float TextWidth => FakeFont.Measure(LongWord, 16, 0).Width;

    [Fact]
    public void FitKeepsItsContentWidthWhenSpaceRunsOut()
    {
        (BoundingBox label, BoundingBox icon) = RowWithLabel(200, SizingAxis.Fit());
        Assert.Equal(TextWidth, label.Width, 3);
        Assert.Equal(TextWidth, icon.X, 3); // the icon is pushed out of the row
    }

    [Fact]
    public void FitShrinkGivesUpSpaceToItsSiblings()
    {
        (BoundingBox label, BoundingBox icon) = RowWithLabel(200, SizingAxis.FitShrink());
        Assert.Equal(150, label.Width, 3);
        Assert.Equal(150, icon.X, 3);
        Assert.Equal(50, icon.Width, 3);
    }

    [Fact]
    public void FitShrinkStopsAtItsMinimum()
    {
        (BoundingBox label, _) = RowWithLabel(100, SizingAxis.FitShrink(80));
        Assert.Equal(80, label.Width, 3);
    }

    [Fact]
    public void FitShrinkKeepsContentWidthWhenThereIsRoom()
    {
        (BoundingBox label, _) = RowWithLabel(2000, SizingAxis.FitShrink());
        Assert.Equal(TextWidth, label.Width, 3);
    }

    [Fact]
    public void GrowShrinkFillsAndShrinks()
    {
        (BoundingBox wide, _) = RowWithLabel(2000, SizingAxis.GrowShrink());
        Assert.Equal(1950, wide.Width, 3);
        (BoundingBox narrow, _) = RowWithLabel(200, SizingAxis.GrowShrink());
        Assert.Equal(150, narrow.Width, 3);
    }

    [Fact]
    public void ShrinkablesNestInsidePlainFitParents()
    {
        using PortEngine engine = new(new Dimensions(800, 600));
        ClayContext clay = engine.Context;
        clay.BeginLayout();
        ElementDeclaration row = default;
        row.Layout.Sizing = new Sizing(SizingAxis.Fixed(120), SizingAxis.Fit());
        using (clay.Element(ElementId.From("row"), row))
        {
            ElementDeclaration wrapper = default;
            wrapper.Layout.Sizing = new Sizing(SizingAxis.Fit(), SizingAxis.Fit());
            wrapper.Layout.Padding = new Padding(5, 5, 0, 0);
            using (clay.Element(ElementId.From("wrapper"), wrapper))
            {
                ElementDeclaration label = default;
                label.Layout.Sizing = new Sizing(SizingAxis.FitShrink(), SizingAxis.Fit());
                using (clay.Element(ElementId.From("label"), label))
                {
                    clay.Text(LongWord, NoWrap);
                }
            }
        }
        clay.EndLayout();
        Assert.Equal(120, clay.GetElementData(ElementId.From("wrapper")).BoundingBox.Width, 3);
        Assert.Equal(110, clay.GetElementData(ElementId.From("label")).BoundingBox.Width, 3);
    }
}
