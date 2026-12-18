using Bugadillo.Core.Dialogs;
using Bugadillo.Core.Files;
using Bugadillo.Tests.Fakes;

namespace Bugadillo.Core.Tests.Files;

public sealed class RecoveryStoreTests : IDisposable
{
    private readonly TemporaryFolder folder = new();
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task All_IsEmptyWithoutCopies()
    {
        Assert.Empty(await new RecoveryStore(Path.Combine(folder.Path, "missing")).AllAsync());
        Assert.Empty(await new RecoveryStore(folder.Path).AllAsync());
    }

    [Fact]
    public async Task All_ListsEveryCopyNewestFirst_SkippingCopiesItCantUse()
    {
        var store = new RecoveryStore(folder.Path);
        await store.WriteAsync(new RecoveryKey(@"C:\a.md", "good"), "good", Now);
        await store.WriteAsync(RecoveryKey.For(null), "older", Now.AddMinutes(-1));
        await store.WriteAsync(RecoveryKey.For(null), "newer", Now.AddMinutes(1));
        await File.WriteAllTextAsync(folder.File("orphan.yaml"), "path: x\nsaved: 2030-01-01T00:00:00Z\n");
        await File.WriteAllTextAsync(folder.File("undated.yaml"), "path: x\n");
        await File.WriteAllTextAsync(folder.File("undated.md"), "x");

        var copies = await store.AllAsync();

        Assert.Equal(["newer", "good", "older"], copies.Select(copy => copy.Text));
        Assert.Equal(@"C:\a.md", copies[1].Key.NotePath);
        Assert.Null(copies[0].Key.NotePath);
        Assert.Equal(Now, copies[1].SavedAt);
    }

    [Fact]
    public async Task Delete_RemovesBothFiles_AndIgnoresMissingOnes()
    {
        var store = new RecoveryStore(folder.Path);
        var key = RecoveryKey.For(null);
        await store.WriteAsync(key, "x", Now);

        store.Delete(key);
        store.Delete(key);
        new RecoveryStore(Path.Combine(folder.Path, "missing")).Delete(key);

        Assert.Empty(Directory.GetFiles(folder.Path));
    }

    [Fact]
    public void Keys_AreUnique_EvenForTheSameNote()
    {
        Assert.NotEqual(RecoveryKey.For(@"C:\Notes\A.md").Id, RecoveryKey.For(@"C:\Notes\A.md").Id);
        Assert.Equal(@"C:\Notes\A.md", RecoveryKey.For(@"C:\Notes\A.md").NotePath);
    }

    [Fact]
    public async Task TheList_KnowsWhichNotesHaveOtherChanges_AndForgetsCopiesTakenDiscardedOrKept()
    {
        var store = new RecoveryStore(folder.Path);
        await store.WriteAsync(RecoveryKey.For(@"C:\Notes\A.md"), "copy", Now);
        await store.WriteAsync(RecoveryKey.For(null), "untitled", Now.AddMinutes(-1));
        var list = new RecoveryList(store);

        await list.LoadAsync();

        var (saved, untitled) = (list.Copies[0], list.Copies[1]);
        Assert.True(list.HasOtherChanges(@"c:\notes\a.md", "mine"));
        Assert.False(list.HasOtherChanges(@"C:\Notes\A.md", "copy"));
        Assert.False(list.HasOtherChanges(@"C:\Notes\B.md", "mine"));

        list.Take(saved);
        Assert.False(list.Contains(saved));
        Assert.False(list.HasOtherChanges(@"C:\Notes\A.md", "mine"));
        Assert.Equal(4, Directory.GetFiles(folder.Path).Length);

        list.Discard(untitled);
        Assert.Empty(list.Copies);
        Assert.Equal(2, Directory.GetFiles(folder.Path).Length);

        await list.LoadAsync();
        list.Keep();
        Assert.Empty(list.Copies);
        Assert.Equal(2, Directory.GetFiles(folder.Path).Length);
    }

    public void Dispose() => folder.Dispose();
}

public sealed class FileWatcherTests : IDisposable
{
    private readonly TemporaryFolder folder = new();

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 100 && !condition(); attempt++)
        {
            await Task.Delay(50);
        }
    }

    [Fact]
    public async Task ReportsChanges_ARenameWithItsNewPath_AndAFileMovedAway()
    {
        var path = folder.File("note.md");
        var otherFolder = Directory.CreateDirectory(folder.File("other")).FullName;
        await File.WriteAllTextAsync(path, "a");
        var changed = 0;
        var gone = 0;
        string? renamedTo = null;
        using (new FileWatcher().Watch(path, () => Interlocked.Increment(ref changed), () => Interlocked.Increment(ref gone), newPath => renamedTo = newPath))
        {
            await File.WriteAllTextAsync(path, "b");
            await WaitForAsync(() => changed > 0);

            File.Move(path, folder.File("renamed.md"));
            await WaitForAsync(() => renamedTo is not null);

            File.Move(folder.File("renamed.md"), path);
            var changedBefore = changed;
            await WaitForAsync(() => changed > changedBefore);

            File.Move(path, Path.Combine(otherFolder, "note.md"));
            await WaitForAsync(() => gone > 0);
        }

        Assert.Equal(folder.File("renamed.md"), renamedTo);
        Assert.True(changed >= 2);
        Assert.True(gone >= 1);
    }

    [Fact]
    public async Task ReportsADeletedFile()
    {
        var path = folder.File("note.md");
        await File.WriteAllTextAsync(path, "a");
        var gone = 0;
        using var watch = new FileWatcher().Watch(path, () => { }, () => Interlocked.Increment(ref gone), _ => { });

        File.Delete(path);
        await WaitForAsync(() => gone > 0);

        Assert.True(gone >= 1);
    }

    public void Dispose() => folder.Dispose();
}

public sealed class FileDialogsTests
{
    private static DialogResult Result(string choice, bool remember = false) =>
        new(choice, new Dictionary<string, int>(), new Dictionary<string, bool> { [FileDialogs.DoNotAskAgain] = remember });

    [Fact]
    public void UnsavedChanges_MapsTheChoices()
    {
        Assert.Equal(UnsavedChangesAnswer.Save, FileDialogs.ToUnsavedChanges(Result("save")));
        Assert.Equal(UnsavedChangesAnswer.DontSave, FileDialogs.ToUnsavedChanges(Result("dontSave")));
        Assert.Null(FileDialogs.ToUnsavedChanges(Result("cancel")));
        Assert.Null(FileDialogs.ToUnsavedChanges(null));
        Assert.Contains("\"Plan\"", FileDialogs.UnsavedChanges("Plan").Message);
    }

    [Fact]
    public void LineEndingMismatch_ConvertsOrKeeps_AndRemembers()
    {
        Assert.Equal(new LineEndingAnswer(LineEnding.Lf, true), FileDialogs.ToLineEndingMismatch(Result("convert", true), LineEnding.CrLf, LineEnding.Lf));
        Assert.Equal(new LineEndingAnswer(LineEnding.CrLf, false), FileDialogs.ToLineEndingMismatch(Result("keep"), LineEnding.CrLf, LineEnding.Lf));
        Assert.Null(FileDialogs.ToLineEndingMismatch(null, LineEnding.CrLf, LineEnding.Lf));
        Assert.Equal(["Convert to LF", "Keep CRLF", "Cancel"], FileDialogs.LineEndingMismatch(LineEnding.CrLf, LineEnding.Lf).Choices.Select(choice => choice.Label));
        Assert.True(FileDialogs.FromRememberedMismatch(FileDialogs.ToRememberedMismatch(true)));
        Assert.False(FileDialogs.FromRememberedMismatch(FileDialogs.ToRememberedMismatch(false)));
        Assert.Null(FileDialogs.FromRememberedMismatch("other"));
    }

    [Fact]
    public void MixedLineEndings_OffersLfCrLfAndDefault()
    {
        Assert.Equal("crlf", FileDialogs.ToMixedLineEndings(Result("crlf")));
        Assert.Null(FileDialogs.ToMixedLineEndings(Result("cancel")));
        Assert.Equal(LineEnding.CrLf, FileDialogs.ResolveMixedAnswer("default", LineEnding.CrLf));
        Assert.Equal(LineEnding.Lf, FileDialogs.ResolveMixedAnswer("lf", LineEnding.CrLf));
        Assert.False(FileDialogs.IsMixedAnswer(null));
    }

    [Fact]
    public void OutsideChange_KeepsMyVersionUnlessReloadIsChosen()
    {
        Assert.Equal(OutsideChangeAnswer.Reload, FileDialogs.ToOutsideChange(Result("reload")));
        Assert.Equal(OutsideChangeAnswer.KeepMine, FileDialogs.ToOutsideChange(null));
        Assert.True(FileDialogs.OutsideChange("Plan").Choices.Single(choice => choice.IsDefault).Id == "keepMine");
    }

    [Fact]
    public void RecoveryDialogs_AreTitlesWithLinks_AndMapTheirChoices()
    {
        Assert.Equal(UnrestoredCopiesAnswer.Delete, FileDialogs.ToUnrestoredCopies(Result("delete")));
        Assert.Equal(UnrestoredCopiesAnswer.Keep, FileDialogs.ToUnrestoredCopies(Result("keep")));
        Assert.Null(FileDialogs.ToUnrestoredCopies(null));
        Assert.Equal(OtherChangesAnswer.Save, FileDialogs.ToOtherChanges(Result("save")));
        Assert.Equal(OtherChangesAnswer.SaveAs, FileDialogs.ToOtherChanges(Result("saveAs")));
        Assert.Null(FileDialogs.ToOtherChanges(Result("cancel")));
        foreach (var request in new[] { FileDialogs.UnrestoredCopies(), FileDialogs.ListedCopyHasOtherChanges(), FileDialogs.FileChangedAfterCopy() })
        {
            Assert.Null(request.Message);
            Assert.Equal(DialogLayout.Links, request.Layout);
        }

        Assert.False(FileDialogs.ToSaveFirst(null));
        Assert.Equal("OK", FileDialogs.Message("T", "M").Choices.Single().Label);
    }
}
