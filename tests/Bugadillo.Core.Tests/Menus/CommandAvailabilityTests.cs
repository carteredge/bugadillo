using Bugadillo.Core.Display;
using Bugadillo.Core.Keyboard;
using Bugadillo.Core.Menus;

namespace Bugadillo.Core.Tests.Menus;

public sealed class CommandAvailabilityTests
{
    private static readonly EditorState Editing = new(IsPreview: false, CanUndo: true, CanRedo: false, CanComment: true, CanUncomment: false, WordWrap: true);
    private static readonly EditorState Previewing = Editing with { IsPreview = true };

    [Theory]
    [InlineData(Commands.Undo, true)]
    [InlineData(Commands.Redo, false)]
    [InlineData(Commands.Comment, true)]
    [InlineData(Commands.Uncomment, false)]
    [InlineData(Commands.Paste, true)]
    [InlineData(Commands.ZoomIn, true)]
    public void For_WhileEditing_FollowsTheEditor(string command, bool enabled) =>
        Assert.Equal(enabled, CommandAvailability.For(command, Editing, new WindowLayout()).Enabled);

    [Theory]
    [InlineData(Commands.Undo, false)]
    [InlineData(Commands.Find, false)]
    [InlineData(Commands.InsertTable, false)]
    [InlineData(Commands.SortListDeepAscending, false)]
    [InlineData(Commands.SortListCustom, false)]
    [InlineData(Commands.ZoomIn, true)]
    [InlineData(Commands.TogglePreview, true)]
    public void For_WhilePreviewing_DisablesTextCommands(string command, bool enabled) =>
        Assert.Equal(enabled, CommandAvailability.For(command, Previewing, new WindowLayout()).Enabled);

    [Fact]
    public void For_Toggles_ReportTheirState()
    {
        var layout = new WindowLayout();
        layout.ToggleStatusBar();

        Assert.True(CommandAvailability.For(Commands.TogglePreview, Previewing, layout).Checked);
        Assert.True(CommandAvailability.For(Commands.ToggleWordWrap, Editing, layout).Checked);
        Assert.False(CommandAvailability.For(Commands.ToggleStatusBar, Editing, layout).Checked);
        Assert.Null(CommandAvailability.For(Commands.Undo, Editing, layout).Checked);
    }

    [Fact]
    public void IsEnabled_CoversSeparatorsPlaceholdersAndSubmenus()
    {
        var layout = new WindowLayout();

        Assert.False(CommandAvailability.IsEnabled(MenuItem.Separator, Editing, layout));
        Assert.False(CommandAvailability.IsEnabled(MenuItem.Action("Later"), Editing, layout));
        Assert.True(CommandAvailability.IsEnabled(MenuItem.Submenu("Sort", MenuItem.Action("A-Z", Commands.SortAscending)), Editing, layout));
        Assert.False(CommandAvailability.IsEnabled(MenuItem.Submenu("Sort", MenuItem.Action("A-Z", Commands.SortAscending)), Previewing, layout));
    }

    [Fact]
    public void EditorState_FromSnapshot_ChecksCommentsInC()
    {
        var plain = EditorState.From(new EditorSnapshot("text", 0, 4, UndoDepth: 2, RedoDepth: 0, WordWrap: false), isPreview: false);
        var commented = EditorState.From(new EditorSnapshot("<!-- text -->", 5, 9, UndoDepth: 0, RedoDepth: 1, WordWrap: true), isPreview: true);

        Assert.Equal(new EditorState(false, true, false, true, false, false), plain);
        Assert.Equal(new EditorState(true, false, true, false, true, true), commented);
    }

    [Theory]
    [InlineData("text\n- item", 0, false)]
    [InlineData("text\n- item", 6, true)]
    public void EditorState_FromSnapshot_KnowsWhetherTheCursorIsInAList(string text, int cursor, bool isInList) =>
        Assert.Equal(isInList, EditorState.From(new EditorSnapshot(text, cursor, cursor, 0, 0, true), isPreview: false).IsInList);

    [Fact]
    public void EditorState_Unavailable_AllowsNothingThatNeedsTheEditor()
    {
        Assert.False(EditorState.Unavailable.CanUndo);
        Assert.False(EditorState.Unavailable.CanComment);
    }
}
