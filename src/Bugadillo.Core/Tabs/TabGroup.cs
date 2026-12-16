namespace Bugadillo.Core.Tabs;

// A tab strip and the tab it shows, one group in the window's layout. Pinned tabs come first. Recent lists the
// tabs from most to least recently active, for Ctrl + Tab and for choosing the tab shown after one closes.
public sealed class TabGroup : LayoutNode
{
    private readonly List<Tab> tabs = [];
    private readonly List<Tab> recent = [];

    public string Id { get; } = Guid.NewGuid().ToString("N");

    public IReadOnlyList<Tab> Tabs => tabs;

    public IReadOnlyList<Tab> Recent => recent;

    public Tab? Active { get; private set; }

    public int IndexOf(Tab tab) => tabs.IndexOf(tab);

    public bool Contains(Tab tab) => tabs.Contains(tab);

    // Adds a tab just after another (after the last tab if none is given), but never among the pinned tabs.
    internal void Insert(Tab tab, Tab? after)
    {
        var index = after is null ? tabs.Count : tabs.IndexOf(after) + 1;
        tabs.Insert(Math.Max(index, PinnedCount), tab);
    }

    internal void Replace(Tab old, Tab replacement)
    {
        tabs[tabs.IndexOf(old)] = replacement;
        var recentIndex = recent.IndexOf(old);
        if (recentIndex >= 0)
        {
            recent[recentIndex] = replacement;
        }

        if (Active == old)
        {
            Active = replacement;
        }
    }

    // Recent order isn't changed while the user is still choosing a tab with Ctrl + Tab.
    internal void Activate(Tab tab, bool remember = true)
    {
        Active = tab;
        if (remember)
        {
            recent.Remove(tab);
            recent.Insert(0, tab);
        }
    }

    // The tab to show next is the most recently used one left.
    internal void Remove(Tab tab)
    {
        tabs.Remove(tab);
        recent.Remove(tab);
        if (Active == tab)
        {
            Active = recent.FirstOrDefault() ?? tabs.FirstOrDefault();
        }
    }

    // Moves a tab to a position in the strip, kept within its own section: pinned tabs stay before the others.
    internal void Move(Tab tab, int index)
    {
        tabs.Remove(tab);
        InsertAt(tab, index);
    }

    // Adds a tab brought from another group at a position, kept within its own section. A negative index is the
    // end of the strip.
    internal void InsertAt(Tab tab, int index)
    {
        var first = tab.IsPinned ? 0 : PinnedCount;
        var last = tab.IsPinned ? PinnedCount : tabs.Count;
        tabs.Insert(index < 0 ? last : Math.Clamp(index, first, last), tab);
    }

    internal void SetPinned(Tab tab, bool isPinned)
    {
        tabs.Remove(tab);
        var pinnedCount = PinnedCount;
        tab.IsPinned = isPinned;
        tabs.Insert(pinnedCount, tab);
    }

    private int PinnedCount => tabs.Count(tab => tab.IsPinned);
}
