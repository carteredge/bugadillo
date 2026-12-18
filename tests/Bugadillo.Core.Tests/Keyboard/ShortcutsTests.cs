using Bugadillo.Core.Keyboard;

namespace Bugadillo.Core.Tests.Keyboard;

public sealed class ShortcutsTests
{
    [Theory]
    [InlineData("z", true, false, false, "Ctrl+Z", "Ctrl-z")]
    [InlineData("z", true, true, false, "Ctrl+Shift+Z", "Ctrl-Shift-z")]
    [InlineData("ArrowUp", false, false, true, "Alt+Up", "Alt-ArrowUp")]
    [InlineData("ArrowDown", false, false, true, "Alt+Down", "Alt-ArrowDown")]
    [InlineData("ArrowLeft", true, false, false, "Ctrl+Left", "Ctrl-ArrowLeft")]
    [InlineData("ArrowRight", true, false, false, "Ctrl+Right", "Ctrl-ArrowRight")]
    [InlineData("+", true, false, false, "Ctrl+Plus", "Ctrl-+")]
    [InlineData("-", true, false, false, "Ctrl+Minus", "Ctrl--")]
    [InlineData("/", true, false, false, "Ctrl+/", "Ctrl-/")]
    [InlineData("F3", false, true, false, "Shift+F3", "Shift-F3")]
    [InlineData("a", true, true, true, "Ctrl+Shift+Alt+A", "Ctrl-Shift-Alt-a")]
    public void KeyChord_FormatsLabelAndCodeMirrorName(string key, bool control, bool shift, bool alt, string label, string codeMirrorName)
    {
        var chord = new KeyChord(key, control, shift, alt);

        Assert.Equal(label, chord.Label);
        Assert.Equal(codeMirrorName, chord.CodeMirrorName);
    }

    [Theory]
    [InlineData(Commands.Undo, "Ctrl+Z")]
    [InlineData(Commands.Redo, "Ctrl+Y")]
    [InlineData(Commands.Cut, "Ctrl+X")]
    [InlineData(Commands.Copy, "Ctrl+C")]
    [InlineData(Commands.Paste, "Ctrl+V")]
    [InlineData(Commands.SelectAll, "Ctrl+A")]
    [InlineData(Commands.ToggleComment, "Ctrl+/")]
    [InlineData(Commands.MoveLinesUp, "Alt+Up")]
    [InlineData(Commands.MoveLinesDown, "Alt+Down")]
    [InlineData(Commands.Find, "Ctrl+F")]
    [InlineData(Commands.Replace, "Ctrl+H")]
    [InlineData(Commands.FindNext, "F3")]
    [InlineData(Commands.FindPrevious, "Shift+F3")]
    [InlineData(Commands.ZoomIn, "Ctrl+Plus")]
    [InlineData(Commands.ZoomOut, "Ctrl+Minus")]
    [InlineData(Commands.ZoomReset, "Ctrl+0")]
    public void LabelFor_GivesTheSpecifiedShortcut(string command, string label) =>
        Assert.Equal(label, Shortcuts.LabelFor(command));

    [Fact]
    public void LabelFor_UnknownCommand_IsNull() =>
        Assert.Null(Shortcuts.LabelFor("unknown"));

    [Fact]
    public void Redo_HasBothSpecifiedKeys()
    {
        var redo = Assert.Single(Shortcuts.EditorBindings(), binding => binding.Command == Commands.Redo);

        Assert.Equal(["Ctrl-y", "Ctrl-Shift-z"], redo.Keys);
        Assert.Equal("Ctrl+Y", redo.Label);
    }

    [Fact]
    public void EditorBindings_ExcludeApplicationAndNativeShortcuts()
    {
        var commands = Shortcuts.EditorBindings().Select(binding => binding.Command).ToList();

        Assert.Contains(Commands.ToggleComment, commands);
        Assert.DoesNotContain(Commands.ZoomIn, commands);
        Assert.DoesNotContain(Commands.Copy, commands);
    }

    [Fact]
    public void ApplicationBindings_HaveOneEntryPerChord()
    {
        var zoomIn = Shortcuts.ApplicationBindings().Where(binding => binding.Command == Commands.ZoomIn).ToList();

        Assert.Equal(["+", "="], zoomIn.Select(binding => binding.Key));
        Assert.All(zoomIn, binding => Assert.True(binding.Control && !binding.Shift && !binding.Alt));
        Assert.Equal(
            [
                Commands.ZoomIn, Commands.ZoomOut, Commands.ZoomReset, Commands.Save, Commands.SaveAll, Commands.NewTab, Commands.NewWindow,
                Commands.ToggleExplorer, Commands.FocusExplorer, Commands.CloseTab,
                Commands.ReopenClosedTab, Commands.NextTab, Commands.PreviousTab, Commands.NextRecentTab, Commands.PreviousRecentTab,
                Commands.SplitRight, .. Commands.FocusGroups,
                Commands.FocusGroupLeft, Commands.FocusGroupRight, Commands.FocusGroupAbove, Commands.FocusGroupBelow,
            ],
            Shortcuts.ApplicationBindings().Select(binding => binding.Command).Distinct());
    }

    [Fact]
    public void GroupShortcuts_SplitWithCtrlBackslash_FocusWithCtrlNumbers_AndCtrlKArrows()
    {
        Assert.Equal(@"Ctrl+\", Shortcuts.LabelFor(Commands.SplitRight));
        Assert.Equal("Ctrl+Shift+N", Shortcuts.LabelFor(Commands.NewWindow));
        Assert.Equal(["Ctrl+1", "Ctrl+8"], new[] { Commands.FocusGroup1, Commands.FocusGroup8 }.Select(Shortcuts.LabelFor));
        Assert.Equal("Ctrl+K Left", Shortcuts.LabelFor(Commands.FocusGroupLeft));

        var below = Shortcuts.ApplicationBindings().Where(binding => binding.Command == Commands.FocusGroupBelow).ToList();
        Assert.Equal([("ArrowDown", false), ("ArrowDown", true)], below.Select(binding => (binding.Key, binding.Control)));
        Assert.All(below, binding => Assert.Equal(new ApplicationKeyChord("k", Control: true, Shift: false, Alt: false), binding.Prefix));
        Assert.Null(Shortcuts.ApplicationBindings().First(binding => binding.Command == Commands.SplitRight).Prefix);
    }

    [Fact]
    public void Save_IsCtrlS_AndSaveAll_IsCtrlShiftS()
    {
        Assert.Equal("Ctrl+S", Shortcuts.LabelFor(Commands.Save));
        Assert.Equal("Ctrl+Shift+S", Shortcuts.LabelFor(Commands.SaveAll));
        Assert.Contains(Shortcuts.ApplicationBindings(), binding => binding is { Command: Commands.SaveAll, Key: "s", Control: true, Shift: true });
    }

    [Fact]
    public void EveryCommandHasOneShortcutEntry() =>
        Assert.Equal(Shortcuts.All.Count, Shortcuts.All.Select(shortcut => shortcut.Command).Distinct().Count());

    // The explorer's keys apply only in its tree, so they may repeat keys used elsewhere, but not each other.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NoKeyIsBoundTwice_InTheTreeOrElsewhere(bool inTheTree)
    {
        var chords = Shortcuts.All.Where(shortcut => (shortcut.Scope == ShortcutScope.Explorer) == inTheTree).SelectMany(shortcut => shortcut.Chords).ToList();

        Assert.Equal(chords.Count, chords.Distinct().Count());
    }

    [Fact]
    public void APlainTextFile_HasNoCommentKey() =>
        Assert.Equal(
            Shortcuts.EditorBindings().Where(binding => binding.Command != Commands.ToggleComment).Select(binding => binding.Command),
            Shortcuts.EditorBindings(plainText: true).Select(binding => binding.Command));

    [Fact]
    public void TheTreesKeys_FindTheirCommands()
    {
        Assert.Equal(Commands.ExplorerNewFile, Shortcuts.ExplorerCommandFor("N", control: true, shift: false, alt: false));
        Assert.Equal(Commands.ExplorerDeletePermanently, Shortcuts.ExplorerCommandFor("Delete", control: false, shift: true, alt: false));
        Assert.Equal(Commands.ExplorerRedo, Shortcuts.ExplorerCommandFor("z", control: true, shift: true, alt: false));
        Assert.Null(Shortcuts.ExplorerCommandFor("n", control: false, shift: false, alt: false));
        Assert.Equal("F2", Shortcuts.LabelFor(Commands.ExplorerRename));
        Assert.All(Shortcuts.ExplorerBindings(), binding => Assert.DoesNotContain(binding, Shortcuts.ApplicationBindings()));
    }
}
