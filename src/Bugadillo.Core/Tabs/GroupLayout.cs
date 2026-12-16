namespace Bugadillo.Core.Tabs;

public enum SplitSide
{
    Left,
    Right,
    Up,
    Down,
}

// Row: the children sit side by side. Column: they're stacked.
public enum SplitOrientation
{
    Row,
    Column,
}

// A rectangle as fractions of the whole group area, from its top left corner.
public sealed record Bounds(double Left, double Top, double Width, double Height)
{
    public static Bounds Whole { get; } = new(0, 0, 1, 1);

    public double Right => Left + Width;

    public double Bottom => Top + Height;
}

public sealed record GroupBounds(TabGroup Group, Bounds Bounds);

// The line between two children of a split; Index is the child before it. A row's dividers are vertical lines (no
// width), a column's horizontal ones (no height).
public sealed record DividerBounds(LayoutSplit Split, int Index, Bounds Bounds);

public abstract class LayoutNode
{
    public LayoutSplit? Parent { get; internal set; }
}

public sealed class LayoutSplit : LayoutNode
{
    internal LayoutSplit(SplitOrientation orientation) => Orientation = orientation;

    public string Id { get; } = Guid.NewGuid().ToString("N");

    public SplitOrientation Orientation { get; }

    internal List<LayoutNode> Children { get; } = [];

    // Each child's share of the split, adding up to 1.
    internal List<double> Sizes { get; } = [];

    public IReadOnlyList<double> ChildSizes => Sizes;

    internal void Insert(int index, LayoutNode child, double size)
    {
        Children.Insert(index, child);
        Sizes.Insert(index, size);
        child.Parent = this;
    }
}

// The groups of a window as a tree of splits, like VS Code's editor groups: a split is a row or a column of groups
// and other splits. Sizes are fractions, so the UI scales them to the window.
public sealed class GroupLayout
{
    private const double Tolerance = 1e-9;

    public GroupLayout(TabGroup first) => Root = first;

    public LayoutNode Root { get; private set; }

    // Left to right, top to bottom, as Ctrl + 1 to 8 count them.
    public IReadOnlyList<TabGroup> Groups => Leaves(Root).ToList();

    public LayoutSplit? FindSplit(string id) => Splits(Root).FirstOrDefault(split => split.Id == id);

    // Replaces the whole layout, as when a window is reopened from the session.
    internal void Reset(LayoutNode root)
    {
        Root = root;
        root.Parent = null;
    }

    // Puts a new group beside the target, which gives it half its space.
    public void Split(TabGroup target, TabGroup added, SplitSide side)
    {
        var orientation = side is SplitSide.Left or SplitSide.Right ? SplitOrientation.Row : SplitOrientation.Column;
        var before = side is SplitSide.Left or SplitSide.Up;
        if (target.Parent is { } parent && parent.Orientation == orientation)
        {
            var index = parent.Children.IndexOf(target);
            var half = parent.Sizes[index] / 2;
            parent.Sizes[index] = half;
            parent.Insert(before ? index : index + 1, added, half);
            return;
        }

        var split = new LayoutSplit(orientation);
        Replace(target, split);
        split.Insert(0, before ? added : target, 0.5);
        split.Insert(1, before ? target : added, 0.5);
    }

    // Takes a group out; its space goes to the others in its split, in proportion to their sizes. A split left with
    // one child is replaced by that child.
    public void Remove(TabGroup group)
    {
        if (group.Parent is not { } parent)
        {
            return;
        }

        var index = parent.Children.IndexOf(group);
        var freed = parent.Sizes[index];
        parent.Children.RemoveAt(index);
        parent.Sizes.RemoveAt(index);
        group.Parent = null;
        for (var other = 0; other < parent.Sizes.Count; other++)
        {
            parent.Sizes[other] /= 1 - freed;
        }

        if (parent.Children.Count == 1)
        {
            Collapse(parent);
        }
    }

    // Moves a divider to a position given as a fraction of the whole area, keeping both children at least the
    // minimum size (also a fraction of the whole area, along the split's direction).
    public void MoveDivider(LayoutSplit split, int index, double position, double minimumSize)
    {
        var splitBounds = BoundsOf(split);
        var (start, extent) = split.Orientation == SplitOrientation.Row
            ? (splitBounds.Left, splitBounds.Width)
            : (splitBounds.Top, splitBounds.Height);
        if (extent <= Tolerance || index < 0 || index >= split.Children.Count - 1)
        {
            return;
        }

        var before = split.Sizes.Take(index).Sum();
        var after = before + split.Sizes[index] + split.Sizes[index + 1];
        var minimum = minimumSize / extent;
        var target = (position - start) / extent;
        if (before + minimum > after - minimum)
        {
            return;
        }

        var clamped = Math.Clamp(target, before + minimum, after - minimum);
        split.Sizes[index] = clamped - before;
        split.Sizes[index + 1] = after - clamped;
    }

    // Gives the two children on either side of a divider equal shares of their space.
    public void EvenOut(LayoutSplit split, int index)
    {
        if (index < 0 || index >= split.Children.Count - 1)
        {
            return;
        }

        var half = (split.Sizes[index] + split.Sizes[index + 1]) / 2;
        split.Sizes[index] = half;
        split.Sizes[index + 1] = half;
    }

    public IReadOnlyList<GroupBounds> GroupBounds()
    {
        var all = new List<GroupBounds>();
        Walk(Root, Bounds.Whole, (node, bounds) =>
        {
            if (node is TabGroup group)
            {
                all.Add(new GroupBounds(group, bounds));
            }
        });
        return all;
    }

    public IReadOnlyList<DividerBounds> Dividers()
    {
        var all = new List<DividerBounds>();
        Walk(Root, Bounds.Whole, (node, bounds) =>
        {
            if (node is not LayoutSplit split)
            {
                return;
            }

            var offset = 0.0;
            for (var index = 0; index < split.Children.Count - 1; index++)
            {
                offset += split.Sizes[index];
                all.Add(new DividerBounds(split, index, split.Orientation == SplitOrientation.Row
                    ? new Bounds(bounds.Left + offset * bounds.Width, bounds.Top, 0, bounds.Height)
                    : new Bounds(bounds.Left, bounds.Top + offset * bounds.Height, bounds.Width, 0)));
            }
        });
        return all;
    }

    // The group across the edge on that side, beside the middle of this group's edge (the later one when the
    // middle falls on a divider). Null at the window's edge.
    public TabGroup? Neighbor(TabGroup from, SplitSide side)
    {
        var all = GroupBounds();
        var origin = all.First(entry => entry.Group == from).Bounds;
        var horizontal = side is SplitSide.Left or SplitSide.Right;
        var middle = horizontal ? origin.Top + origin.Height / 2 : origin.Left + origin.Width / 2;
        return all.FirstOrDefault(entry => entry.Group != from && Touches(origin, entry.Bounds, side) && (horizontal
            ? entry.Bounds.Top <= middle + Tolerance && middle + Tolerance < entry.Bounds.Bottom
            : entry.Bounds.Left <= middle + Tolerance && middle + Tolerance < entry.Bounds.Right))?.Group;
    }

    private static bool Touches(Bounds from, Bounds other, SplitSide side) => side switch
    {
        SplitSide.Left => Math.Abs(other.Right - from.Left) < Tolerance,
        SplitSide.Right => Math.Abs(other.Left - from.Right) < Tolerance,
        SplitSide.Up => Math.Abs(other.Bottom - from.Top) < Tolerance,
        _ => Math.Abs(other.Top - from.Bottom) < Tolerance,
    };

    private Bounds BoundsOf(LayoutNode target)
    {
        var found = Bounds.Whole;
        Walk(Root, Bounds.Whole, (node, bounds) =>
        {
            if (node == target)
            {
                found = bounds;
            }
        });
        return found;
    }

    private static void Walk(LayoutNode node, Bounds bounds, Action<LayoutNode, Bounds> visit)
    {
        visit(node, bounds);
        if (node is not LayoutSplit split)
        {
            return;
        }

        var offset = 0.0;
        for (var index = 0; index < split.Children.Count; index++)
        {
            var size = split.Sizes[index];
            var childBounds = split.Orientation == SplitOrientation.Row
                ? new Bounds(bounds.Left + offset * bounds.Width, bounds.Top, size * bounds.Width, bounds.Height)
                : new Bounds(bounds.Left, bounds.Top + offset * bounds.Height, bounds.Width, size * bounds.Height);
            Walk(split.Children[index], childBounds, visit);
            offset += size;
        }
    }

    private static IEnumerable<TabGroup> Leaves(LayoutNode node) => node switch
    {
        TabGroup group => [group],
        LayoutSplit split => split.Children.SelectMany(Leaves),
        _ => [],
    };

    private static IEnumerable<LayoutSplit> Splits(LayoutNode node) => node is LayoutSplit split
        ? [split, .. split.Children.SelectMany(Splits)]
        : [];

    // Puts a node where another was, with the same share of its parent.
    private void Replace(LayoutNode old, LayoutNode replacement)
    {
        if (old.Parent is not { } parent)
        {
            Root = replacement;
            replacement.Parent = null;
            return;
        }

        var index = parent.Children.IndexOf(old);
        parent.Children[index] = replacement;
        replacement.Parent = parent;
        old.Parent = null;
    }

    // A split with one child left gives its place to that child. If the child is a split running the same way as
    // the split's parent, its children join the parent directly, keeping their sizes.
    private void Collapse(LayoutSplit split)
    {
        var child = split.Children[0];
        if (child is LayoutSplit inner && split.Parent is { } parent && parent.Orientation == inner.Orientation)
        {
            var index = parent.Children.IndexOf(split);
            var share = parent.Sizes[index];
            parent.Children.RemoveAt(index);
            parent.Sizes.RemoveAt(index);
            for (var offset = 0; offset < inner.Children.Count; offset++)
            {
                parent.Insert(index + offset, inner.Children[offset], inner.Sizes[offset] * share);
            }

            split.Parent = null;
            return;
        }

        split.Children.Clear();
        split.Sizes.Clear();
        Replace(split, child);
    }
}
