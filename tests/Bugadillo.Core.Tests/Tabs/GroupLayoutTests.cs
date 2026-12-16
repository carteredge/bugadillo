using Bugadillo.Core.Tabs;

namespace Bugadillo.Core.Tests.Tabs;

public sealed class GroupLayoutTests
{
    private readonly TabGroup first = new();
    private readonly GroupLayout layout;

    public GroupLayoutTests() => layout = new GroupLayout(first);

    private Bounds BoundsOf(TabGroup group) => layout.GroupBounds().Single(entry => entry.Group == group).Bounds;

    private static void AssertBounds(Bounds expected, Bounds actual)
    {
        Assert.Equal(expected.Left, actual.Left, 6);
        Assert.Equal(expected.Top, actual.Top, 6);
        Assert.Equal(expected.Width, actual.Width, 6);
        Assert.Equal(expected.Height, actual.Height, 6);
    }

    [Fact]
    public void OneGroup_FillsTheArea_WithNoDividers()
    {
        Assert.Same(first, layout.Root);
        AssertBounds(Bounds.Whole, BoundsOf(first));
        Assert.Empty(layout.Dividers());
        Assert.Null(layout.Neighbor(first, SplitSide.Right));
    }

    [Fact]
    public void SplittingRightAndLeft_PutsGroupsSideBySide_EachHalvingTheTarget()
    {
        var right = new TabGroup();
        var left = new TabGroup();

        layout.Split(first, right, SplitSide.Right);
        layout.Split(first, left, SplitSide.Left);

        Assert.Equal([left, first, right], layout.Groups);
        AssertBounds(new Bounds(0, 0, 0.25, 1), BoundsOf(left));
        AssertBounds(new Bounds(0.25, 0, 0.25, 1), BoundsOf(first));
        AssertBounds(new Bounds(0.5, 0, 0.5, 1), BoundsOf(right));
        var root = Assert.IsType<LayoutSplit>(layout.Root);
        Assert.Equal(SplitOrientation.Row, root.Orientation);
        Assert.Equal([0.25, 0.5], layout.Dividers().Select(divider => divider.Bounds.Left));
    }

    [Fact]
    public void SplittingDownInsideARow_NestsAColumn()
    {
        var right = new TabGroup();
        var below = new TabGroup();
        var above = new TabGroup();
        layout.Split(first, right, SplitSide.Right);

        layout.Split(right, below, SplitSide.Down);
        layout.Split(right, above, SplitSide.Up);

        Assert.Equal([first, above, right, below], layout.Groups);
        AssertBounds(new Bounds(0.5, 0, 0.5, 0.25), BoundsOf(above));
        AssertBounds(new Bounds(0.5, 0.25, 0.5, 0.25), BoundsOf(right));
        AssertBounds(new Bounds(0.5, 0.5, 0.5, 0.5), BoundsOf(below));
        var column = layout.Dividers().Where(divider => divider.Split.Orientation == SplitOrientation.Column).ToList();
        Assert.Equal([0.25, 0.5], column.Select(divider => divider.Bounds.Top));
        Assert.All(column, divider => Assert.Equal((0.5, 0.5, 0.0), (divider.Bounds.Left, divider.Bounds.Width, divider.Bounds.Height)));
    }

    [Fact]
    public void RemovingAGroup_GivesItsSpaceToTheOthers_AndCollapsesASplitLeftWithOne()
    {
        var right = new TabGroup();
        var third = new TabGroup();
        layout.Split(first, right, SplitSide.Right);
        layout.Split(right, third, SplitSide.Right);

        layout.Remove(right);
        AssertBounds(new Bounds(0, 0, 2.0 / 3, 1), BoundsOf(first));
        AssertBounds(new Bounds(2.0 / 3, 0, 1.0 / 3, 1), BoundsOf(third));

        layout.Remove(third);
        Assert.Same(first, layout.Root);
        Assert.Null(first.Parent);
        AssertBounds(Bounds.Whole, BoundsOf(first));

        layout.Remove(first);
        Assert.Same(first, layout.Root);
    }

    [Fact]
    public void RemovingTheOtherHalfOfANestedSplit_JoinsItsChildrenToARunningTheSameWay()
    {
        var below = new TabGroup();
        var belowRight = new TabGroup();
        var topRight = new TabGroup();
        layout.Split(first, below, SplitSide.Down);
        layout.Split(below, belowRight, SplitSide.Right);
        var row = Assert.IsType<LayoutSplit>(below.Parent);
        var column = Assert.IsType<LayoutSplit>(layout.Root);
        layout.Split(first, topRight, SplitSide.Right);

        // first and topRight form a row above the lower row; removing first leaves the upper row with one group.
        layout.Remove(first);
        Assert.Equal([topRight, below, belowRight], layout.Groups);
        Assert.Same(column, layout.Root);
        Assert.Same(column, topRight.Parent);

        // Removing topRight leaves the column with only the lower row, whose children become the root's.
        layout.Remove(topRight);
        Assert.Same(row, layout.Root);
        Assert.Null(row.Parent);
        AssertBounds(new Bounds(0, 0, 0.5, 1), BoundsOf(below));
    }

    [Fact]
    public void ACollapsedSplitRunningTheSameWayAsItsParent_JoinsItWithItsSizes()
    {
        var right = new TabGroup();
        var rightBelow = new TabGroup();
        var rightBelowRight = new TabGroup();
        layout.Split(first, right, SplitSide.Right);
        layout.Split(right, rightBelow, SplitSide.Down);
        layout.Split(rightBelow, rightBelowRight, SplitSide.Right);

        layout.Remove(right);

        var root = Assert.IsType<LayoutSplit>(layout.Root);
        Assert.Equal(SplitOrientation.Row, root.Orientation);
        Assert.Equal([first, rightBelow, rightBelowRight], layout.Groups);
        Assert.Equal([0.5, 0.25, 0.25], root.ChildSizes);
        Assert.All(layout.Groups, group => Assert.Same(root, group.Parent));
    }

    [Fact]
    public void MovingADivider_ResizesItsNeighbors_WithinTheMinimum()
    {
        var right = new TabGroup();
        var below = new TabGroup();
        layout.Split(first, right, SplitSide.Right);
        layout.Split(right, below, SplitSide.Down);
        var row = (LayoutSplit)layout.Root;
        var column = (LayoutSplit)right.Parent!;

        layout.MoveDivider(row, 0, 0.3, 0.1);
        Assert.Equal([0.3, 0.7], row.ChildSizes.Select(size => Math.Round(size, 6)));

        layout.MoveDivider(row, 0, 0.95, 0.1);
        Assert.Equal([0.9, 0.1], row.ChildSizes.Select(size => Math.Round(size, 6)));

        layout.MoveDivider(column, 0, 0.25, 0.1);
        Assert.Equal([0.25, 0.75], column.ChildSizes.Select(size => Math.Round(size, 6)));
        layout.MoveDivider(column, 0, 0, 0.1);
        Assert.Equal([0.1, 0.9], column.ChildSizes.Select(size => Math.Round(size, 6)));

        layout.MoveDivider(row, 0, 0.5, 0.6);
        layout.MoveDivider(row, 1, 0.5, 0.1);
        layout.MoveDivider(row, -1, 0.5, 0.1);
        Assert.Equal([0.9, 0.1], row.ChildSizes.Select(size => Math.Round(size, 6)));
    }

    [Fact]
    public void EvenOut_SharesTheSpaceOfTheTwoGroupsBesideADivider()
    {
        var second = new TabGroup();
        var third = new TabGroup();
        layout.Split(first, second, SplitSide.Right);
        layout.Split(second, third, SplitSide.Right);
        var row = (LayoutSplit)layout.Root;
        layout.MoveDivider(row, 0, 0.2, 0.05);

        layout.EvenOut(row, 0);
        Assert.Equal([0.375, 0.375, 0.25], row.ChildSizes.Select(size => Math.Round(size, 6)));

        layout.EvenOut(row, 2);
        layout.EvenOut(row, -1);
        Assert.Equal([0.375, 0.375, 0.25], row.ChildSizes.Select(size => Math.Round(size, 6)));
    }

    [Fact]
    public void Neighbors_AreAcrossTheEdge_PreferringTheOneBesideItsMiddle()
    {
        var right = new TabGroup();
        var rightBelow = new TabGroup();
        var below = new TabGroup();
        layout.Split(first, right, SplitSide.Right);
        layout.Split(right, rightBelow, SplitSide.Down);
        layout.Split(first, below, SplitSide.Down);
        layout.MoveDivider((LayoutSplit)right.Parent!, 0, 0.7, 0.05);

        Assert.Same(right, layout.Neighbor(first, SplitSide.Right));
        Assert.Same(rightBelow, layout.Neighbor(below, SplitSide.Right));
        Assert.Same(first, layout.Neighbor(right, SplitSide.Left));
        Assert.Same(below, layout.Neighbor(rightBelow, SplitSide.Left));
        Assert.Same(rightBelow, layout.Neighbor(right, SplitSide.Down));
        Assert.Same(first, layout.Neighbor(below, SplitSide.Up));
        Assert.Null(layout.Neighbor(first, SplitSide.Up));
        Assert.Null(layout.Neighbor(right, SplitSide.Right));
    }

    [Fact]
    public void AMiddleOnADivider_PicksTheGroupAfterIt()
    {
        var right = new TabGroup();
        var rightBelow = new TabGroup();
        layout.Split(first, right, SplitSide.Right);
        layout.Split(right, rightBelow, SplitSide.Down);

        Assert.Same(rightBelow, layout.Neighbor(first, SplitSide.Right));
    }

    [Fact]
    public void Splits_AreFoundById()
    {
        layout.Split(first, new TabGroup(), SplitSide.Down);
        var root = (LayoutSplit)layout.Root;

        Assert.Same(root, layout.FindSplit(root.Id));
        Assert.Null(layout.FindSplit("gone"));
    }
}
