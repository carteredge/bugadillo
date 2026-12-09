using Bugadillo.Core.Keyboard;

namespace Bugadillo.Core.Menus;

public enum MenuItemKind
{
    Command,
    Toggle,
    Submenu,
    Separator,
}

// Text marks its access key with "&" before the letter, as in Windows menus ("&File" is opened with Alt + F).
// An item without a command is a placeholder for a feature that isn't built yet; it is shown disabled.
public sealed record MenuItem(string Text, MenuItemKind Kind, string? Command = null, IReadOnlyList<MenuItem>? Children = null, string? Icon = null)
{
    private const char AccessKeyMarker = '&';

    public static MenuItem Separator { get; } = new("", MenuItemKind.Separator);

    public static MenuItem Action(string text, string? command = null, string? icon = null) => new(text, MenuItemKind.Command, command, Icon: icon);

    public static MenuItem Toggle(string text, string? command = null) => new(text, MenuItemKind.Toggle, command);

    public static MenuItem Submenu(string text, params MenuItem[] items) => new(text, MenuItemKind.Submenu, Children: items);

    public IReadOnlyList<MenuItem> Items => Children ?? [];

    public string Label => Text.Replace(AccessKeyMarker.ToString(), "", StringComparison.Ordinal);

    // The access key's position in Label, or -1 when the item has none.
    public int AccessKeyIndex => Text.IndexOf(AccessKeyMarker);

    public char? AccessKey => AccessKeyIndex >= 0 && AccessKeyIndex + 1 < Text.Length ? char.ToUpperInvariant(Text[AccessKeyIndex + 1]) : null;

    public string? ShortcutLabel => Command is null ? null : Shortcuts.LabelFor(Command);

    public bool IsPlaceholder => Kind switch
    {
        MenuItemKind.Separator => false,
        MenuItemKind.Submenu => Items.Where(item => item.Kind != MenuItemKind.Separator).All(item => item.IsPlaceholder),
        _ => Command is null,
    };
}
