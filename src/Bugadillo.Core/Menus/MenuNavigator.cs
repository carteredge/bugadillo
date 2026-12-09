namespace Bugadillo.Core.Menus;

public enum MenuResultKind
{
    Unhandled,
    Handled,
    Run,
    Closed,
}

public sealed record MenuResult(MenuResultKind Kind, MenuItem? Item = null)
{
    public static MenuResult Unhandled { get; } = new(MenuResultKind.Unhandled);

    public static MenuResult Handled { get; } = new(MenuResultKind.Handled);

    public static MenuResult Closed { get; } = new(MenuResultKind.Closed);
}

// Keyboard and pointer navigation through a menu bar, following Windows conventions. Path[0] is the focused
// menu on the bar; each later entry is the highlighted item in the menu opened from the entry before it
// (-1 when nothing is highlighted). Separators and disabled items are skipped.
// A context menu is navigated as a bar with one menu that is never shown: Esc in its top menu closes it, and
// Left and Right don't move between menus.
public sealed class MenuNavigator(IReadOnlyList<MenuItem> menus, Func<MenuItem, bool> isEnabled, bool isContextMenu = false)
{
    private const int None = -1;

    private readonly List<int> path = [];

    public IReadOnlyList<int> Path => path;

    public bool IsActive => path.Count > 0;

    public bool IsMenuOpen => path.Count > 1;

    public bool ShowAccessKeys { get; private set; }

    public int? FocusedMenu => IsActive ? path[0] : null;

    // The items of the menu open at the given depth: 1 is a menu from the bar, 2 a submenu, and so on.
    public IReadOnlyList<MenuItem> ItemsAt(int depth)
    {
        var items = menus[path[0]].Items;
        for (var level = 1; level < depth; level++)
        {
            items = items[path[level]].Items;
        }

        return items;
    }

    public int HighlightedAt(int depth) => depth < path.Count ? path[depth] : None;

    public void Activate(bool showAccessKeys)
    {
        path.Clear();
        path.Add(0);
        ShowAccessKeys = showAccessKeys;
    }

    public void Deactivate()
    {
        path.Clear();
        ShowAccessKeys = false;
    }

    public void OpenMenu(int menu, bool highlightFirst)
    {
        path.Clear();
        path.Add(menu);
        path.Add(None);
        if (highlightFirst)
        {
            path[1] = Step(menus[menu].Items, None, forward: true);
        }
    }

    public MenuResult ToggleMenu(int menu)
    {
        if (IsMenuOpen && path[0] == menu)
        {
            Deactivate();
            return MenuResult.Closed;
        }

        OpenMenu(menu, highlightFirst: false);
        return MenuResult.Handled;
    }

    public void HoverMenu(int menu)
    {
        if (IsMenuOpen && path[0] != menu)
        {
            OpenMenu(menu, highlightFirst: false);
        }
    }

    public void HoverItem(int depth, int index)
    {
        Truncate(depth + 1);
        path[depth] = index;
        var item = ItemsAt(depth)[index];
        if (item.Kind == MenuItemKind.Submenu && isEnabled(item))
        {
            path.Add(None);
        }
    }

    public MenuResult Choose(int depth, int index)
    {
        HoverItem(depth, index);
        return ChooseHighlighted(depth);
    }

    public MenuResult HandleKey(string key)
    {
        if (!IsActive)
        {
            return MenuResult.Unhandled;
        }

        var depth = path.Count - 1;
        return key switch
        {
            "ArrowDown" => depth == 0 ? Open(highlightLast: false) : Move(depth, forward: true),
            "ArrowUp" => depth == 0 ? Open(highlightLast: true) : Move(depth, forward: false),
            "ArrowRight" => Right(depth),
            "ArrowLeft" => Left(depth),
            "Home" when depth > 0 => Highlight(depth, Step(ItemsAt(depth), None, forward: true)),
            "End" when depth > 0 => Highlight(depth, Step(ItemsAt(depth), None, forward: false)),
            "Enter" or " " => depth == 0 ? Open(highlightLast: false) : ChooseHighlighted(depth),
            "Escape" => Escape(depth),
            "Tab" => Close(),
            _ when key.Length == 1 && char.IsLetterOrDigit(key[0]) => AccessKey(depth, char.ToUpperInvariant(key[0])),
            _ => MenuResult.Unhandled,
        };
    }

    public bool OpenByAccessKey(char key)
    {
        var menu = IndexOfAccessKey(menus, char.ToUpperInvariant(key));
        if (menu == None)
        {
            return false;
        }

        OpenMenu(menu, highlightFirst: true);
        ShowAccessKeys = true;
        return true;
    }

    private MenuResult Open(bool highlightLast)
    {
        OpenMenu(path[0], highlightFirst: !highlightLast);
        if (highlightLast)
        {
            path[1] = Step(ItemsAt(1), None, forward: false);
        }

        return MenuResult.Handled;
    }

    private MenuResult Move(int depth, bool forward) => Highlight(depth, Step(ItemsAt(depth), path[depth], forward));

    private MenuResult Highlight(int depth, int index)
    {
        Truncate(depth + 1);
        path[depth] = index;
        return MenuResult.Handled;
    }

    private MenuResult Right(int depth)
    {
        if (depth > 0 && Highlighted(depth) is { Kind: MenuItemKind.Submenu } item && isEnabled(item))
        {
            path.Add(Step(item.Items, None, forward: true));
            return MenuResult.Handled;
        }

        return SwitchMenu(forward: true);
    }

    private MenuResult Left(int depth)
    {
        if (depth > 1)
        {
            Truncate(depth);
            return MenuResult.Handled;
        }

        return SwitchMenu(forward: false);
    }

    private MenuResult SwitchMenu(bool forward)
    {
        if (isContextMenu)
        {
            return MenuResult.Handled;
        }

        var next = (path[0] + (forward ? 1 : menus.Count - 1)) % menus.Count;
        if (IsMenuOpen)
        {
            OpenMenu(next, highlightFirst: true);
        }
        else
        {
            path[0] = next;
        }

        return MenuResult.Handled;
    }

    private MenuResult Escape(int depth)
    {
        if (depth == 0 || (isContextMenu && depth == 1))
        {
            return Close();
        }

        Truncate(depth);
        return MenuResult.Handled;
    }

    private MenuResult Close()
    {
        Deactivate();
        return MenuResult.Closed;
    }

    private MenuResult ChooseHighlighted(int depth)
    {
        if (Highlighted(depth) is not { } item || !isEnabled(item))
        {
            return MenuResult.Handled;
        }

        if (item.Kind == MenuItemKind.Submenu)
        {
            Truncate(depth + 1);
            path.Add(Step(item.Items, None, forward: true));
            return MenuResult.Handled;
        }

        Deactivate();
        return new MenuResult(MenuResultKind.Run, item);
    }

    // On the bar, a letter opens the menu it belongs to. In a menu, a letter used by one item chooses it, and a
    // letter used by several moves between them.
    private MenuResult AccessKey(int depth, char key)
    {
        if (depth == 0)
        {
            var menu = IndexOfAccessKey(menus, key);
            if (menu != None)
            {
                OpenMenu(menu, highlightFirst: true);
            }

            return MenuResult.Handled;
        }

        var items = ItemsAt(depth);
        var matches = Enumerable.Range(0, items.Count).Where(index => items[index].AccessKey == key && isEnabled(items[index])).ToList();
        if (matches.Count == 0)
        {
            return MenuResult.Handled;
        }

        if (matches.Count == 1)
        {
            return Choose(depth, matches[0]);
        }

        var next = matches.FirstOrDefault(index => index > path[depth], matches[0]);
        return Highlight(depth, next);
    }

    private static int IndexOfAccessKey(IReadOnlyList<MenuItem> items, char key)
    {
        for (var index = 0; index < items.Count; index++)
        {
            if (items[index].AccessKey == key)
            {
                return index;
            }
        }

        return None;
    }

    private MenuItem? Highlighted(int depth)
    {
        var index = path[depth];
        return index == None ? null : ItemsAt(depth)[index];
    }

    // The next enabled item after (or before) the given one, wrapping around; None if the menu has none.
    private int Step(IReadOnlyList<MenuItem> items, int from, bool forward)
    {
        for (var offset = 1; offset <= items.Count; offset++)
        {
            var start = from == None ? (forward ? -1 : items.Count) : from;
            var index = ((start + (forward ? offset : -offset)) % items.Count + items.Count) % items.Count;
            if (items[index].Kind != MenuItemKind.Separator && isEnabled(items[index]))
            {
                return index;
            }
        }

        return None;
    }

    // Closes every menu below the given depth.
    private void Truncate(int length)
    {
        if (path.Count > length)
        {
            path.RemoveRange(length, path.Count - length);
        }
    }
}
