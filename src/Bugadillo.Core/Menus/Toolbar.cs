using Bugadillo.Core.Keyboard;

namespace Bugadillo.Core.Menus;

public enum ToolbarButtonKind
{
    Command,
    Toggle,
    Menu,
    TablePicker,
}

// Icon names are files in the UI's wwwroot/icons folder.
public sealed record ToolbarButton(string Tooltip, string Icon, ToolbarButtonKind Kind, string? Command = null, IReadOnlyList<MenuItem>? Menu = null)
{
    public bool IsPlaceholder => Kind switch
    {
        ToolbarButtonKind.Menu => Menu is null || Menu.All(item => item.IsPlaceholder),
        _ => Command is null,
    };
}

// The center buttons from concept.md's "Header Toolbars" section.
public static class Toolbar
{
    public static IReadOnlyList<ToolbarButton> Buttons { get; } =
    [
        new("View", "eye", ToolbarButtonKind.Menu, Menu:
        [
            MenuItem.Action("&List", icon: "list"),
            MenuItem.Action("&Table", icon: "table"),
            MenuItem.Action("&Cards", icon: "cards"),
            MenuItem.Action("&Board", icon: "board"),
            MenuItem.Action("T&imeline", icon: "calendar"),
        ]),
        new("Toggle Preview", "document", ToolbarButtonKind.Toggle, Commands.TogglePreview),
        new("Insert Table", "table", ToolbarButtonKind.TablePicker, Commands.InsertTable),
        new("Insert Footnote", "footnote", ToolbarButtonKind.Command, Commands.InsertFootnote),
        new("Bookmark", "star", ToolbarButtonKind.Command),
    ];
}
