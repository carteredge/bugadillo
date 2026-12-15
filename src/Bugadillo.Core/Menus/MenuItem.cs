using Bugadillo.Core.Keyboard;

namespace Bugadillo.Core.Menus;

public enum MenuItemKind
{
    Command,
    Toggle,
    Submenu,
    Separator,
    Message,
}

// Text marks its access key with "&" before the letter, as in Windows menus ("&File" is opened with Alt + F), and
// "&&" stands for a literal "&". An item without a command is a placeholder for a feature that isn't built yet;
// it is shown disabled. A message is text that can't be chosen, such as "No recent files"; unlike a placeholder, it
// lets its submenu open. Argument goes with the command, such as the path of a recent file.
public sealed record MenuItem(
    string Text,
    MenuItemKind Kind,
    string? Command = null,
    IReadOnlyList<MenuItem>? Children = null,
    string? Icon = null,
    string? Argument = null)
{
    private const char AccessKeyMarker = '&';

    public static MenuItem Separator { get; } = new("", MenuItemKind.Separator);

    public static MenuItem Action(string text, string? command = null, string? icon = null, string? argument = null) =>
        new(text, MenuItemKind.Command, command, Icon: icon, Argument: argument);

    public static MenuItem Toggle(string text, string? command = null) => new(text, MenuItemKind.Toggle, command);

    public static MenuItem Message(string text) => new(text, MenuItemKind.Message);

    public static MenuItem Submenu(string text, params MenuItem[] items) => new(text, MenuItemKind.Submenu, Children: items);

    // Text that shows as written, with any "&" kept rather than read as an access key marker.
    public static string Literal(string text) => text.Replace("&", "&&", StringComparison.Ordinal);

    public IReadOnlyList<MenuItem> Items => Children ?? [];

    public string Label => Parse().Label;

    // The access key's position in Label, or -1 when the item has none.
    public int AccessKeyIndex => Parse().AccessKeyIndex;

    public char? AccessKey => AccessKeyIndex >= 0 && AccessKeyIndex < Label.Length ? char.ToUpperInvariant(Label[AccessKeyIndex]) : null;

    public string? ShortcutLabel => Command is null ? null : Shortcuts.LabelFor(Command);

    public bool IsPlaceholder => Kind switch
    {
        MenuItemKind.Separator or MenuItemKind.Message => false,
        MenuItemKind.Submenu => Items.Where(item => item.Kind != MenuItemKind.Separator).All(item => item.IsPlaceholder),
        _ => Command is null,
    };

    private (string Label, int AccessKeyIndex) Parse()
    {
        var label = new System.Text.StringBuilder(Text.Length);
        var accessKeyIndex = -1;
        for (var index = 0; index < Text.Length; index++)
        {
            if (Text[index] != AccessKeyMarker)
            {
                label.Append(Text[index]);
            }
            else if (index + 1 < Text.Length && Text[index + 1] == AccessKeyMarker)
            {
                label.Append(AccessKeyMarker);
                index++;
            }
            else if (accessKeyIndex < 0)
            {
                accessKeyIndex = label.Length;
            }
        }

        return (label.ToString(), accessKeyIndex);
    }
}
