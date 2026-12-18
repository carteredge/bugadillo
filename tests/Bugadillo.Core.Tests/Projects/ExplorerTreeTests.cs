using Bugadillo.Core.Display;
using Bugadillo.Core.Files;
using Bugadillo.Core.Projects;
using Bugadillo.Tests.Fakes;

namespace Bugadillo.Core.Tests.Projects;

public sealed class ExplorerTreeTests : IDisposable
{
    private readonly TemporaryFolder folder = new();
    private readonly FakeFolderWatcher watcher = new();
    private readonly WindowLayout layout = new();
    private readonly ExplorerTree tree;
    private int changes;

    public ExplorerTreeTests()
    {
        tree = new ExplorerTree(watcher, layout);
        tree.Changed += () => changes++;
        foreach (var path in new[] { "b.md", "a.txt", "note 10.md", "note 2.md", "index.yaml", ".hidden", "Chapters/one.md", "Chapters/Part 2/deep.md", "Chapters/Part 10/x.md", "tags/idea.md", ".git/config", "media/map.png" })
        {
            Write(path);
        }
    }

    public void Dispose()
    {
        tree.Dispose();
        folder.Dispose();
    }

    private string Write(string relative, string text = "")
    {
        var path = folder.File(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    private string P(string relative) => folder.File(relative);

    private string[] Rows() => tree.Items().Select(item => new string(' ', item.Depth * 2) + item.Name + (item.IsFolder ? (item.IsExpanded ? "/-" : "/+") : "")).ToArray();

    [Fact]
    public void AnOpenFolder_ListsFoldersFirst_ThenFiles_InNaturalOrder_WithoutHiddenItems()
    {
        tree.Open(folder.Path, []);

        Assert.Equal(["Chapters/+", "media/+", "a.txt", "b.md", "note 2.md", "note 10.md"], Rows());
        Assert.Equal(ProjectPaths.Normalize(folder.Path), tree.Root);
        Assert.Equal(tree.Root, watcher.WatchedFolder);
        Assert.Equal(Path.GetFileName(folder.Path), tree.Title);
    }

    [Fact]
    public void ShowAllFiles_ComesFromTheWindowLayout()
    {
        tree.Open(folder.Path, []);
        changes = 0;

        layout.SetShowAllFiles(true);
        Assert.Equal([".git/+", "Chapters/+", "media/+", "tags/+", ".hidden", "a.txt", "b.md", "index.yaml", "note 2.md", "note 10.md"], Rows());

        layout.SetStatusBarVisible(false);
        Assert.Equal(1, changes);
    }

    [Fact]
    public void ExpandedFolders_AreKeptRelativeToTheRoot_AndCanBeGivenWhenOpening()
    {
        tree.Open(folder.Path, ["Chapters"]);

        Assert.Equal(["Chapters/-", "  Part 2/+", "  Part 10/+", "  one.md", "media/+", "a.txt", "b.md", "note 2.md", "note 10.md"], Rows());
        tree.Toggle(P(@"Chapters\Part 2"));
        Assert.Equal([@"Chapters", @"Chapters\Part 2"], tree.ExpandedFolders);
        Assert.True(tree.IsExpanded(P(@"Chapters\Part 2")));
        tree.Toggle(P("Chapters"));
        Assert.Equal(["Chapters/+", "media/+", "a.txt", "b.md", "note 2.md", "note 10.md"], Rows());
    }

    [Fact]
    public void ExpandAll_OpensEveryFolder_AndCollapseAll_ClosesThem_MovingTheSelectionToItsTopFolder()
    {
        tree.Open(folder.Path, []);

        tree.ExpandAll();
        Assert.Contains("    deep.md", Rows());
        tree.Select(P(@"Chapters\Part 2\deep.md"));

        tree.CollapseAll();
        Assert.Empty(tree.ExpandedFolders);
        Assert.Equal(P("Chapters"), tree.Selected);
        tree.Select(P("b.md"));
        tree.CollapseAll();
        Assert.Equal(P("b.md"), tree.Selected);
    }

    [Fact]
    public void TheFilter_ShowsMatchingNames_AndTheFoldersLeadingToThem()
    {
        tree.Open(folder.Path, []);

        tree.SetFilter(" DEEP ");
        Assert.Equal(["Chapters/-", "  Part 2/-", "    deep.md"], Rows());
        tree.SetFilter("part");
        Assert.Equal(["Chapters/-", "  Part 2/+", "  Part 10/+"], Rows());
        tree.SetFilter("nothing like it");
        Assert.Empty(Rows());
        tree.SetFilter("");
        Assert.Equal("", tree.Filter);
        Assert.Equal(6, Rows().Length);
    }

    [Fact]
    public void UpDownHomeAndEnd_MoveTheSelectionThroughTheRows()
    {
        tree.Open(folder.Path, []);

        tree.SelectNext();
        Assert.Equal(P("Chapters"), tree.Selected);
        tree.SelectNext();
        tree.SelectNext();
        Assert.Equal(P("a.txt"), tree.Selected);
        tree.SelectPrevious();
        Assert.Equal(P("media"), tree.Selected);
        tree.SelectLast();
        Assert.Equal(P("note 10.md"), tree.Selected);
        tree.SelectNext();
        Assert.Equal(P("note 10.md"), tree.Selected);
        tree.SelectFirst();
        tree.SelectPrevious();
        Assert.Equal(P("Chapters"), tree.Selected);
    }

    [Fact]
    public void Right_ExpandsAFolder_OrMovesOn_AndLeft_CollapsesItOrGoesToItsFolder()
    {
        tree.Open(folder.Path, []);
        tree.SelectRight();
        Assert.Equal(P("Chapters"), tree.Selected);

        tree.SelectRight();
        Assert.True(tree.IsExpanded(P("Chapters")));
        tree.SelectRight();
        Assert.Equal(P(@"Chapters\Part 2"), tree.Selected);
        tree.SelectLeft();
        Assert.Equal(P("Chapters"), tree.Selected);
        tree.SelectLeft();
        Assert.False(tree.IsExpanded(P("Chapters")));
        tree.SelectLeft();
        Assert.Equal(P("Chapters"), tree.Selected);
        tree.SelectLast();
        tree.SelectRight();
        Assert.Equal(P("note 10.md"), tree.Selected);
    }

    [Fact]
    public void WhileFiltered_LeftAndRightOnlyMove()
    {
        tree.Open(folder.Path, []);
        tree.SetFilter("deep");
        tree.Select(P("Chapters"));

        tree.SelectRight();
        Assert.Equal(P(@"Chapters\Part 2"), tree.Selected);
        tree.SelectLeft();
        Assert.Equal(P("Chapters"), tree.Selected);
        Assert.Empty(tree.ExpandedFolders);
    }

    [Fact]
    public void ASelectionThatsGone_StartsAgainAtTheTop()
    {
        tree.Open(folder.Path, []);
        tree.Select(P("gone.md"));

        tree.SelectNext();
        Assert.Equal(P("Chapters"), tree.Selected);
        tree.Select(P("gone.md"));
        tree.SelectLeft();
        Assert.Equal(P("Chapters"), tree.Selected);
    }

    [Fact]
    public void AFolderThatChangedOnDisk_IsReadAgain_AndTheRootAlsoRereadsTheTitle()
    {
        tree.Open(folder.Path, ["Chapters"]);
        _ = tree.Items();
        Write(@"Chapters\two.md");
        Write("c.md");
        changes = 0;

        watcher.Change(P("Chapters"));
        Assert.Contains("  two.md", Rows());
        Assert.DoesNotContain("c.md", Rows());

        Write("project.bdproj", "title: My Notes\n");
        watcher.Change(folder.Path);
        Assert.Contains("c.md", Rows());
        Assert.Equal("My Notes", tree.Title);
        Assert.Equal(2, changes);
    }

    [Theory]
    [InlineData("title: Field Notes\n", "Field Notes")]
    [InlineData("version: 1\n", null)]
    [InlineData("[broken", null)]
    public void TheTitle_IsTheProjectFilesTitle_OrTheFoldersName(string projectFile, string? title)
    {
        Write("project.bdproj", projectFile);

        tree.Open(folder.Path, []);

        Assert.Equal(title ?? Path.GetFileName(folder.Path), tree.Title);
    }

    [Fact]
    public void AProjectFileThatCantBeRead_LeavesTheFoldersName()
    {
        var projectFile = Write("project.bdproj", "title: Locked\n");
        using var locked = new FileStream(projectFile, FileMode.Open, FileAccess.Read, FileShare.None);

        tree.Open(folder.Path, []);

        Assert.Equal(Path.GetFileName(folder.Path), tree.Title);
    }

    [Fact]
    public void AFolderThatCantBeRead_IsEmpty()
    {
        tree.Open(folder.Path, ["Chapters"]);
        _ = tree.Items();
        Directory.Delete(P("Chapters"), recursive: true);
        watcher.Change(P("Chapters"));

        Assert.Equal(["Chapters/-", "media/+", "a.txt", "b.md", "note 2.md", "note 10.md"], Rows());
    }

    [Fact]
    public void ClosingIt_ForgetsTheFolder_AndStopsWatching()
    {
        tree.Open(folder.Path, ["Chapters"]);
        tree.Select(P("b.md"));
        tree.SetFilter("b");

        tree.Close();

        Assert.Equal((null, "", null, ""), (tree.Root, tree.Title, tree.Selected, tree.Filter));
        Assert.Empty(tree.Items());
        Assert.Empty(tree.ExpandedFolders);
        Assert.Null(watcher.WatchedFolder);
    }

    private string[] SelectedNames() => tree.SelectedPaths.Select(Path.GetFileName).ToArray()!;

    [Fact]
    public void CtrlClicks_AddAndRemove_ShiftSelectsARange_AndSelectAllTakesEveryRow()
    {
        tree.Open(folder.Path, []);
        tree.Select(P("a.txt"));
        tree.ToggleSelected(P("note 2.md"));
        Assert.Equal(["a.txt", "note 2.md"], SelectedNames());

        tree.ToggleSelected(P("a.txt"));
        Assert.Equal(["note 2.md"], SelectedNames());
        Assert.False(tree.IsSelected(P("a.txt")));

        tree.SelectRange(P("media"));
        Assert.Equal(["media", "a.txt"], SelectedNames());
        Assert.Equal(P("media"), tree.Selected);

        tree.SelectAll();
        Assert.Equal(6, tree.SelectedPaths.Count);
    }

    [Fact]
    public void Esc_ClearsTheSelectionButKeepsTheCursor_AndAnEmptySpaceClickClearsBoth()
    {
        tree.Open(folder.Path, []);
        tree.Select(P("a.txt"));
        tree.ToggleSelected(P("b.md"));

        tree.ClearSelection();
        Assert.Empty(tree.SelectedPaths);
        Assert.Equal(P("b.md"), tree.Selected);

        tree.ClearCursor();
        Assert.Null(tree.Selected);
        tree.SelectRange(P("b.md"));
        Assert.Equal(["b.md"], SelectedNames());
    }

    [Fact]
    public void CtrlWithTheArrows_MovesOnlyTheCursor_StartingAtTheTop()
    {
        tree.MoveCursor(1);
        Assert.Null(tree.Selected);
        tree.Open(folder.Path, []);

        tree.MoveCursor(1);
        Assert.Equal(P("Chapters"), tree.Selected);
        tree.Select(P("b.md"));
        tree.MoveCursor(1);
        tree.MoveCursor(9);
        Assert.Equal(P("note 10.md"), tree.Selected);
        tree.MoveCursor(-1);
        Assert.Equal(["b.md"], SelectedNames());
        Assert.Equal(P("note 2.md"), tree.Selected);
    }

    [Fact]
    public void ShiftWithTheKeys_ExtendsFromTheAnchor_AndARangeWithoutOne_SelectsTheItem()
    {
        tree.Open(folder.Path, []);
        tree.SelectRange(P("b.md"));
        Assert.Equal(["b.md"], SelectedNames());

        tree.SelectNext(extend: true);
        tree.SelectNext(extend: true);
        tree.SelectPrevious(extend: true);
        Assert.Equal(["b.md", "note 2.md"], SelectedNames());

        tree.SelectPrevious();
        Assert.Equal(["b.md"], SelectedNames());
    }

    [Fact]
    public void SelectingSeveral_RevealsThem_AndAMoveCarriesTheSelectionAndExpansionAlong()
    {
        tree.Open(folder.Path, []);
        tree.Select([]);
        Assert.Empty(tree.SelectedPaths);

        tree.Select([P("Chapters/Part 2/deep.md"), P("b.md")]);
        Assert.Equal(["deep.md", "b.md"], SelectedNames());
        Assert.True(tree.IsExpanded(P("Chapters/Part 2")));
        tree.Reveal(Path.GetTempPath());

        Directory.Move(P("Chapters"), P("Book"));
        tree.Refresh(folder.Path);
        tree.Moved(P("Chapters"), P("Book"));

        Assert.Equal(["deep.md", "b.md"], SelectedNames());
        Assert.Equal(P(@"Book\Part 2\deep.md"), tree.Selected);
        Assert.Equal([Path.Combine("Book", "Part 2"), "Book"], tree.ExpandedFolders.Order().Reverse());
    }

    [Fact]
    public void WithNoFolderOpen_NothingMoves()
    {
        tree.SelectNext();
        tree.SelectLeft();
        tree.ExpandAll();

        Assert.Null(tree.Selected);
        Assert.Empty(tree.Items());
    }

    [Fact]
    public void OnceDisposed_TheLayoutNoLongerChangesIt()
    {
        tree.Open(folder.Path, []);
        tree.Dispose();
        changes = 0;

        layout.SetShowAllFiles(true);

        Assert.Equal(0, changes);
        Assert.Null(watcher.WatchedFolder);
    }
}

public sealed class FolderWatcherTests : IDisposable
{
    private readonly TemporaryFolder folder = new();

    public void Dispose() => folder.Dispose();

    [Fact]
    public async Task AddingRemovingOrRenaming_ReportsTheFolderThatChanged()
    {
        Directory.CreateDirectory(folder.File("Sub"));
        var reported = new System.Collections.Concurrent.ConcurrentQueue<string>();
        using (new FolderWatcher().Watch(folder.Path, reported.Enqueue))
        {
            File.WriteAllText(folder.File(@"Sub\a.md"), "a");
            File.Move(folder.File(@"Sub\a.md"), folder.File("b.md"));
            File.Delete(folder.File("b.md"));
            for (var attempt = 0; attempt < 100 && reported.Count < 4; attempt++)
            {
                await Task.Delay(50);
            }
        }

        Assert.Contains(folder.File("Sub"), reported);
        Assert.Contains(folder.Path, reported);
    }
}
