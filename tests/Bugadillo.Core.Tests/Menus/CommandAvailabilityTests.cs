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
    [InlineData(Commands.TogglePreview, false)]
    [InlineData(Commands.ToggleSpellcheck, false)]
    [InlineData(Commands.ClearFormatting, false)]
    [InlineData(Commands.ToggleComment, false)]
    [InlineData(Commands.InsertTable, false)]
    [InlineData(Commands.SortListCustom, false)]
    [InlineData(Commands.SortAscending, true)]
    [InlineData(Commands.Find, true)]
    [InlineData(Commands.Undo, true)]
    public void For_APlainTextFile_DisablesMarkdownCommands(string command, bool enabled) =>
        Assert.Equal(enabled, CommandAvailability.For(command, Editing with { IsPlainText = true }, new WindowLayout()).Enabled);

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
        Assert.Equal(new CommandStatus(true, true), CommandAvailability.For(Commands.ToggleSpellcheck, Editing with { Spellcheck = true }, layout));
        Assert.Equal(new CommandStatus(false, false), CommandAvailability.For(Commands.ToggleSpellcheck, Editing with { IsOtherPage = true }, layout));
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

    [Theory]
    [InlineData(Commands.Undo, false)]
    [InlineData(Commands.InsertTable, false)]
    [InlineData(Commands.TogglePreview, false)]
    [InlineData(Commands.Save, false)]
    [InlineData(Commands.SaveAs, false)]
    [InlineData(Commands.ProjectSettings, false)]
    [InlineData(Commands.SaveAll, true)]
    [InlineData(Commands.ZoomIn, true)]
    public void For_OnAPageOtherThanANote_DisablesEditingAndSaving(string command, bool enabled) =>
        Assert.Equal(enabled, CommandAvailability.For(command, Editing with { IsOtherPage = true }, new WindowLayout()).Enabled);

    [Fact]
    public void Save_IsDisabledForAReadOnlyFile_AndSaysWhy()
    {
        var readOnly = FileStatus.Default with { IsReadOnly = true };

        var save = CommandAvailability.For(Commands.Save, Editing, new WindowLayout(), readOnly);

        Assert.False(save.Enabled);
        Assert.Equal(FileStatus.ReadOnlyReason, save.Reason);
        Assert.True(CommandAvailability.For(Commands.SaveAll, Editing, new WindowLayout(), readOnly).Enabled);
        Assert.True(CommandAvailability.For(Commands.SaveAs, Editing, new WindowLayout(), readOnly).Enabled);
        Assert.Null(CommandAvailability.For(Commands.Save, Editing, new WindowLayout()).Reason);
    }

    [Fact]
    public void ProjectSettings_NeedsTheNoteToBeInAProject_AndCloseFolder_AnOpenFolder()
    {
        Assert.False(CommandAvailability.For(Commands.ProjectSettings, Editing, new WindowLayout()).Enabled);
        Assert.True(CommandAvailability.For(Commands.ProjectSettings, Editing, new WindowLayout(), FileStatus.Default with { HasProject = true }).Enabled);
        Assert.False(CommandAvailability.For(Commands.ProjectSettings, Editing with { IsOtherPage = true }, new WindowLayout(), FileStatus.Default with { HasProject = true }).Enabled);
        Assert.False(CommandAvailability.For(Commands.CloseProject, Editing, new WindowLayout()).Enabled);
        Assert.True(CommandAvailability.For(Commands.CloseProject, Editing, new WindowLayout(), FileStatus.Default with { IsProjectOpen = true }).Enabled);
    }

    [Fact]
    public void TheExplorerToggles_ShowTheLayoutsState()
    {
        var layout = new WindowLayout();
        layout.ToggleShowAllFiles();

        Assert.Equal(new CommandStatus(true, true), CommandAvailability.For(Commands.ToggleExplorer, Editing, layout));
        Assert.Equal(new CommandStatus(true, true), CommandAvailability.For(Commands.ToggleShowAllFiles, Editing, layout));
        layout.ToggleExplorer();
        Assert.Equal(new CommandStatus(true, false), CommandAvailability.For(Commands.ToggleExplorer, Editing, layout));
    }

    [Fact]
    public void AutoSave_ShowsItsState_AndIsAlwaysEnabled()
    {
        var on = CommandAvailability.For(Commands.ToggleAutoSave, Editing, new WindowLayout(), FileStatus.Default with { AutoSave = true });

        Assert.Equal(new CommandStatus(true, true), on);
        Assert.Equal(new CommandStatus(true, false), CommandAvailability.For(Commands.ToggleAutoSave, Editing, new WindowLayout()));
    }

    [Fact]
    public void Splits_AreAvailable_ExceptOnProjectSettings()
    {
        Assert.True(CommandAvailability.For(Commands.SplitRight, Editing, new WindowLayout()).Enabled);
        Assert.True(CommandAvailability.For(Commands.SplitDown, EditorState.Unavailable with { IsOtherPage = true }, new WindowLayout()).Enabled);
        Assert.False(CommandAvailability.For(Commands.SplitUp, Editing with { CanSplit = false }, new WindowLayout()).Enabled);

        var split = MenuBar.Menus.Single(menu => menu.Label == "View").Items.Single(item => item.Label == "Split");
        Assert.Equal([Commands.SplitRight, Commands.SplitLeft, Commands.SplitUp, Commands.SplitDown], split.Items.Select(item => item.Command));
        Assert.Equal("Ctrl+\\", split.Items[0].ShortcutLabel);
    }

    [Fact]
    public void TabMenuItems_DuplicateNotesOnly_SplitAndMoveWhereAllowed()
    {
        var menu = ContextMenus.Tab("id", isPinned: false);
        MenuItem Item(string label) => menu.Items.Single(item => item.Label == label);
        var note = new TabMenuState(IsNote: true, CanSplit: true, CanMoveToNewWindow: true);
        var page = new TabMenuState(IsNote: false, CanSplit: true, CanMoveToNewWindow: true);
        var settings = new TabMenuState(IsNote: false, CanSplit: false, CanMoveToNewWindow: false);

        Assert.True(ContextMenus.IsTabItemEnabled(Item("Duplicate Tab"), note));
        Assert.False(ContextMenus.IsTabItemEnabled(Item("Duplicate Tab"), page));
        Assert.False(ContextMenus.IsTabItemEnabled(Item("Split Left"), settings));
        Assert.True(ContextMenus.IsTabItemEnabled(Item("Split Left"), page));
        Assert.True(ContextMenus.IsTabItemEnabled(Item("Move to New Window"), note));
        Assert.False(ContextMenus.IsTabItemEnabled(Item("Move to New Window"), note with { CanMoveToNewWindow = false }));
        Assert.False(ContextMenus.IsTabItemEnabled(Item("Select All Tabs"), note));
        Assert.True(ContextMenus.IsTabItemEnabled(Item("New Tab"), note));
        Assert.Equal("id", Item("Move to New Window").Argument);
        Assert.Equal(Commands.MoveToNewWindow, Item("Move to New Window").Command);
        Assert.Equal("id", Item("New Tab").Argument);
    }

    [Fact]
    public void ASubmenuWithAMessage_Opens_ThoughTheMessageCantBeChosen()
    {
        var recent = MenuBar.Create([], [])[0].Items.Single(item => item.Label == "Open Recent File");

        Assert.True(CommandAvailability.IsEnabled(recent, Editing, new WindowLayout()));
        Assert.False(CommandAvailability.IsEnabled(recent.Items[0], Editing, new WindowLayout()));
    }

    [Fact]
    public void IsEnabled_PassesTheFileStatusToSubmenus()
    {
        var submenu = MenuItem.Submenu("&Files", MenuItem.Action("&Save", Commands.Save));

        Assert.False(CommandAvailability.IsEnabled(submenu, Editing, new WindowLayout(), FileStatus.Default with { IsReadOnly = true }));
        Assert.True(CommandAvailability.IsEnabled(submenu, Editing, new WindowLayout()));
    }
}
