using System.Text;
using Bugadillo.Core.Dialogs;
using Bugadillo.Core.Projects;
using Bugadillo.Core.Settings;
using Bugadillo.Tests.Fakes;
using static Bugadillo.Tests.Fakes.WorkspaceHarness;

namespace Bugadillo.Core.Tests.Projects;

public sealed class ExplorerOperationsTests : IAsyncLifetime
{
    private readonly List<WorkspaceHarness> harnesses = [];
    private WorkspaceHarness harness = null!;
    private string project = null!;

    private ExplorerOperations Operations => harness.Operations;

    private DialogAnswers Answers => harness.Answers;

    public async Task InitializeAsync()
    {
        harness = await WorkspaceHarness.CreateAsync(notesFolderIsProject: false);
        harnesses.Add(harness);
        harness.Restore.TakeWindows();
        await harness.StartAsync();
        project = Path.Combine(harness.Notes.Path, "Project");
        Directory.CreateDirectory(Path.Combine(project, "Sub"));
        await harness.Workspace.OpenProjectAsync(project);
    }

    public Task DisposeAsync()
    {
        foreach (var opened in Enumerable.Reverse(harnesses))
        {
            opened.Dispose();
        }

        return Task.CompletedTask;
    }

    private string In(string relative) => Path.Combine(project, relative);

    private static async Task<string> WriteAsync(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, text, new UTF8Encoding(false));
        return path;
    }

    private string[] Titles => Answers.Shown.Select(request => request.Title).ToArray();

    [Fact]
    public async Task ANewFile_GetsMdWithoutAnExtension_IsSelected_AndUndoAndRedoRecycleAndRestoreIt()
    {
        var path = await Operations.CreateFileAsync(project, "plan");
        var text = await Operations.CreateFileAsync(project, "list.txt");

        Assert.Equal(In("plan.md"), path);
        Assert.True(File.Exists(In("list.txt")));
        Assert.Equal(In("list.txt"), text);
        Assert.Equal([In("list.txt")], harness.Explorer.SelectedPaths);

        await Operations.UndoAsync();
        Assert.False(File.Exists(In("list.txt")));
        Assert.True(Operations.CanRedo);

        await Operations.RedoAsync();
        Assert.True(File.Exists(In("list.txt")));
        Assert.False(Operations.CanRedo);
    }

    [Fact]
    public async Task ANewFolder_CanBeUndone_AndANameThatsTakenIsReported()
    {
        Assert.Equal(In("Notes"), await Operations.CreateFolderAsync(project, "Notes"));
        await WriteAsync(In("taken.md"), "");
        Answers.Then("ok").Then("ok");

        Assert.Null(await Operations.CreateFolderAsync(project, "Notes"));
        Assert.Null(await Operations.CreateFileAsync(project, "taken"));
        await Operations.UndoAsync();
        await Operations.UndoAsync();

        Assert.Equal(["Couldn't Create", "Couldn't Create"], Titles);
        Assert.False(Directory.Exists(In("Notes")));
    }

    [Fact]
    public async Task Renaming_MovesTheOpenNote_UpdatesLinksBothWays_AndUndoPutsEverythingBack()
    {
        var target = await WriteAsync(In("target.md"), "# Target\n\n[back](Sub/reader.md)");
        var reader = await WriteAsync(In(@"Sub\reader.md"), "[t](../target.md)\r\n[x](<../target.md#part>)");
        File.WriteAllBytes(reader, [0xEF, 0xBB, 0xBF, .. File.ReadAllBytes(reader)]);
        var open = await harness.OpenAsync(target);
        Answers.Then("update");

        await Operations.RenameAsync(target, "renamed.md");

        Assert.Equal("Update Links to \"renamed.md\"?", Assert.Single(Titles));
        Assert.Equal(In("renamed.md"), open.NotePath);
        Assert.True(File.Exists(In("renamed.md")));
        Assert.Equal([0xEF, 0xBB, 0xBF], File.ReadAllBytes(reader)[..3]);
        Assert.Equal("[t](../renamed.md)\r\n[x](<../renamed.md#part>)", (await File.ReadAllTextAsync(reader)).TrimStart('﻿'));
        Assert.Equal([In("renamed.md")], harness.Explorer.SelectedPaths);

        await Operations.UndoAsync();

        Assert.Equal(target, open.NotePath);
        Assert.True(File.Exists(target));
        Assert.Equal("[t](../target.md)\r\n[x](<../target.md#part>)", (await File.ReadAllTextAsync(reader)).TrimStart('﻿'));
        Assert.Single(Titles);
    }

    [Fact]
    public async Task AMovedNote_HasItsOwnLinksWorkedOutAgain_AsAnUnsavedEditWhenOpen()
    {
        var note = await WriteAsync(In("note.md"), "[s](Sub/other.md)");
        await WriteAsync(In(@"Sub\other.md"), "plain");
        var open = await harness.OpenAsync(note);
        Answers.Then("update");

        await Operations.MoveAsync([note], In("Sub"));

        Assert.Equal(In(@"Sub\note.md"), open.NotePath);
        Assert.Equal("[s](other.md)", open.Text.Text);
        Assert.True(open.IsDirty);
        Assert.Equal("[s](Sub/other.md)", await File.ReadAllTextAsync(In(@"Sub\note.md")));
    }

    [Theory]
    [InlineData("update", "[t](moved.md)")]
    [InlineData("dontUpdate", "[t](target.md)")]
    public async Task TheLinkAnswer_CanBeRememberedForTheProject(string answer, string expected)
    {
        var reader = await WriteAsync(In("reader.md"), "[t](target.md)");
        await WriteAsync(In("target.md"), "");
        Answers.Then(answer, ExplorerDialogs.DoNotAskAgain);

        await Operations.RenameAsync(In("target.md"), "moved.md");
        await Operations.RenameAsync(In("moved.md"), "target.md");

        Assert.Single(Titles);
        Assert.Equal(answer == "update" ? "[t](target.md)" : "[t](target.md)", await File.ReadAllTextAsync(reader));
        await Operations.UndoAsync();
        Assert.Equal(expected, await File.ReadAllTextAsync(reader));
    }

    [Fact]
    public async Task TheQuestionComesBeforeLooking_EvenWithNoLinksToChange_AndClosingItLeavesThem()
    {
        await WriteAsync(In("alone.md"), "no links");
        await WriteAsync(In(@".git\readme.md"), "[a](../alone.md)");
        Answers.Then("update");
        await Operations.RenameAsync(In("alone.md"), "still alone.md");
        Assert.Equal(["Update Links to \"still alone.md\"?"], Titles);
        Assert.Equal("[a](../alone.md)", await File.ReadAllTextAsync(In(@".git\readme.md")));
        await Operations.UndoAsync();
        Assert.Single(Titles);
        await Operations.RedoAsync();

        var reader = await WriteAsync(In("reader.md"), "[a](still%20alone.md)");
        Answers.Then(null);
        await Operations.RenameAsync(In("still alone.md"), "x.md");
        Assert.Equal("[a](still%20alone.md)", await File.ReadAllTextAsync(reader));
    }

    [Fact]
    public async Task MovingAFolder_TakesItsOpenNotesAndExpansionAlong_ButNotIntoItself()
    {
        var inner = await WriteAsync(In(@"Sub\Deep\inner.md"), "inner");
        var open = await harness.OpenAsync(inner);
        Directory.CreateDirectory(In("Target"));
        harness.Explorer.Toggle(In("Sub"));
        harness.Explorer.Toggle(In(@"Sub\Deep"));

        await Operations.MoveAsync([In("Sub")], In(@"Sub\Deep"));
        await Operations.MoveAsync([In("Sub")], project);
        Assert.True(Directory.Exists(In("Sub")));

        await Operations.MoveAsync([In("Sub")], In("Target"));

        Assert.Equal(In(@"Target\Sub\Deep\inner.md"), open.NotePath);
        Assert.Contains(@"Target\Sub\Deep", harness.Explorer.ExpandedFolders);
        Assert.True(harness.Explorer.IsExpanded(In("Target")));
        Assert.Equal(["Update Links to \"Sub\"?"], Titles);
    }

    [Fact]
    public async Task CopyingIntoTheSameFolder_NumbersTheName()
    {
        await WriteAsync(In("a.md"), "a");

        await Operations.CopyAsync([In("a.md"), In("Sub")], project);
        await Operations.CopyAsync([In("a.md")], project);

        Assert.True(File.Exists(In("a (2).md")));
        Assert.True(File.Exists(In("a (3).md")));
        Assert.True(Directory.Exists(In("Sub (2)")));
        Assert.Empty(Titles);
        await Operations.UndoAsync();
        Assert.False(File.Exists(In("a (3).md")));
    }

    [Fact]
    public async Task ANameClash_AsksToReplaceSkipOrKeepBoth_WithApplyToAllWhenMoreFollow()
    {
        var outside = Directory.CreateDirectory(Path.Combine(harness.Notes.Path, "Outside")).FullName;
        foreach (var name in new[] { "a.md", "b.md", "c.md" })
        {
            await WriteAsync(Path.Combine(outside, name), "new " + name);
            await WriteAsync(In(name), "old " + name);
        }

        Answers.Then("replace").Then("keepBoth", ExplorerDialogs.ApplyToAll);

        await Operations.CopyAsync([Path.Combine(outside, "a.md"), Path.Combine(outside, "b.md"), Path.Combine(outside, "c.md")], project);

        Assert.Equal(["\"a.md\" Already Exists", "\"b.md\" Already Exists"], Titles);
        Assert.Equal([ExplorerDialogs.ApplyToAll], Answers.Shown[0].CheckboxFields.Select(box => box.Id));
        Assert.Equal("new a.md", await File.ReadAllTextAsync(In("a.md")));
        Assert.Equal("old b.md", await File.ReadAllTextAsync(In("b.md")));
        Assert.Equal("new c.md", await File.ReadAllTextAsync(In("c (2).md")));

        await Operations.UndoAsync();
        Assert.Equal("old a.md", await File.ReadAllTextAsync(In("a.md")));
        Assert.False(File.Exists(In("b (2).md")));
        await Operations.RedoAsync();
        Assert.Equal("new a.md", await File.ReadAllTextAsync(In("a.md")));
    }

    [Fact]
    public async Task ANameClash_CanBeSkipped_OrCanceled()
    {
        var outside = await WriteAsync(Path.Combine(harness.Notes.Path, "Outside", "a.md"), "new");
        await WriteAsync(In("a.md"), "old");
        Answers.Then("skip").Then("cancel");

        await Operations.CopyAsync([outside], project);
        await Operations.MoveAsync([outside], project);

        Assert.Equal("old", await File.ReadAllTextAsync(In("a.md")));
        Assert.True(File.Exists(outside));
        Assert.Empty(Answers.Shown[1].CheckboxFields);
    }

    [Fact]
    public async Task MovingOverAnItem_RecyclesIt_AndUndoBringsItBack()
    {
        var moving = await WriteAsync(In(@"Sub\a.md"), "moving");
        await WriteAsync(In("a.md"), "replaced");
        Answers.Then("replace");

        await Operations.MoveAsync([moving], project);
        Assert.Equal("moving", await File.ReadAllTextAsync(In("a.md")));

        await Operations.UndoAsync();
        Assert.Equal("replaced", await File.ReadAllTextAsync(In("a.md")));
        Assert.Equal("moving", await File.ReadAllTextAsync(moving));

        await Operations.RedoAsync();
        Assert.Equal("moving", await File.ReadAllTextAsync(In("a.md")));
    }

    [Fact]
    public async Task Delete_AsksNamingTheItems_RecyclesThem_AndCanStopAsking()
    {
        await WriteAsync(In("a.md"), "a");
        await WriteAsync(In("b.md"), "b");
        Answers.Then("cancel").Then("recycle", ExplorerDialogs.DoNotAskAgain);

        await Operations.DeleteAsync([In("a.md"), In("b.md")], permanently: false);
        Assert.True(File.Exists(In("a.md")));
        await Operations.DeleteAsync([In("a.md"), In("b.md")], permanently: false);
        await Operations.DeleteAsync([In("Sub")], permanently: false);

        Assert.Equal(["Move 2 Items to the Recycle Bin?", "Move 2 Items to the Recycle Bin?"], Titles);
        Assert.Equal("true", harness.UserData.State.Get(UserData.RecycleWithoutAskingKey));
        Assert.Equal([In("a.md"), In("b.md"), In("Sub")], harness.RecycleBin.Recycled);

        await Operations.UndoAsync();
        await Operations.UndoAsync();
        Assert.True(File.Exists(In("a.md")) && Directory.Exists(In("Sub")));
        await Operations.RedoAsync();
        Assert.False(File.Exists(In("b.md")));
    }

    [Fact]
    public async Task ANoteDeletedInTheExplorer_IsCrossedOutWithoutAMessage_AndUndoBringsItBack()
    {
        var path = await WriteAsync(In("open.md"), "# Open");
        var open = await harness.OpenAsync(path);
        harness.UserData.State.Set(UserData.RecycleWithoutAskingKey, "true");

        await Operations.DeleteAsync([path], permanently: false);
        harness.Watcher.Gone!();
        await harness.SettleAsync();

        Assert.True(open.IsMissing);
        Assert.Empty(Titles);
        await Operations.UndoAsync();
        harness.Watcher.Changed!();
        await harness.SettleAsync();
        Assert.False(open.IsMissing);

        await Operations.RedoAsync();
        Assert.True(open.IsMissing);
        Assert.Empty(Titles);
    }

    [Fact]
    public async Task DeletingForGood_AsksWithCancelAsTheDefault_AndCantBeUndone()
    {
        await WriteAsync(In("a.md"), "a");
        Answers.Then("delete", ExplorerDialogs.DoNotAskAgain);

        await Operations.DeleteAsync([In("a.md")], permanently: true);
        await Operations.DeleteAsync([In("Sub")], permanently: true);
        await Operations.DeleteAsync([], permanently: true);

        var asked = Assert.Single(Answers.Shown);
        Assert.Equal("Permanently Delete \"a.md\"?", asked.Title);
        Assert.Equal("cancel", asked.Choices.Single(choice => choice.IsDefault).Id);
        Assert.False(File.Exists(In("a.md")) || Directory.Exists(In("Sub")));
        Assert.Empty(harness.RecycleBin.Recycled);
        Assert.False(Operations.CanUndo);
    }

    [Fact]
    public async Task ADeleteThatFails_IsReported_AndAnUndoThatFails_StaysUndoable()
    {
        await WriteAsync(In("a.md"), "a");
        harness.UserData.State.Set(UserData.RecycleWithoutAskingKey, "true");
        harness.RecycleBin.Fails = true;
        Answers.Then("ok").Then("ok");

        await Operations.DeleteAsync([In("a.md")], permanently: false);
        harness.RecycleBin.Fails = false;
        await Operations.DeleteAsync([In("a.md")], permanently: false);
        harness.RecycleBin.Empty();
        await Operations.UndoAsync();

        Assert.Equal(["Couldn't Delete", "Couldn't Undo"], Titles);
        Assert.True(Operations.CanUndo);
    }

    [Fact]
    public async Task TheClipboard_CutsAndPastesOnce_AndCopiesAsOftenAsPasted()
    {
        var a = await WriteAsync(In("a.md"), "a");
        await Operations.CopyToClipboardAsync([], cut: true);
        Assert.Null(harness.Clipboard.Content);

        await Operations.CopyToClipboardAsync([a], cut: true);
        await Operations.PasteAsync(In("Sub"));
        Assert.True(File.Exists(In(@"Sub\a.md")));
        Assert.Null(harness.Clipboard.Content);
        await Operations.PasteAsync(project);

        await Operations.CopyToClipboardAsync([In(@"Sub\a.md")], cut: false);
        await Operations.PasteAsync(project);
        Answers.Then("keepBoth");
        await Operations.PasteAsync(project);
        Assert.True(File.Exists(In("a.md")) && File.Exists(In("a (2).md")));
        Assert.Equal([In(@"Sub\a.md")], harness.Clipboard.Content!.Paths);
        Assert.False(harness.Clipboard.Content.IsCut);
    }

    [Fact]
    public async Task TheHistory_IsSharedByWindowsShowingTheProject()
    {
        await Operations.CreateFolderAsync(project, "Made");
        var second = harness.OpenAnotherWindow();
        harnesses.Add(second);
        await second.StartAsync();
        Assert.False(second.Operations.CanUndo);

        second.Explorer.Open(project, []);
        await second.Operations.UndoAsync();

        Assert.False(Directory.Exists(In("Made")));
        Assert.True(Operations.CanRedo);
    }
}
