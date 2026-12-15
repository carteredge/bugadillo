using Bugadillo.Core.Dialogs;
using Bugadillo.Core.Files;
using Bugadillo.Tests.Fakes;

namespace Bugadillo.Core.Tests.Files;

public sealed class RecoveryStoreTests : IDisposable
{
    private readonly TemporaryFolder folder = new();
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Newest_IsNullWithoutCopies()
    {
        Assert.Null(await new RecoveryStore(Path.Combine(folder.Path, "missing")).NewestAsync());
        Assert.Null(await new RecoveryStore(folder.Path).NewestAsync());
    }

    [Fact]
    public async Task Newest_SkipsCopiesItCantUse()
    {
        var store = new RecoveryStore(folder.Path);
        await store.WriteAsync(new RecoveryKey(@"C:\a.md", "good"), "good", Now);
        await File.WriteAllTextAsync(folder.File("orphan.yaml"), "path: x\nsaved: 2030-01-01T00:00:00Z\n");
        await File.WriteAllTextAsync(folder.File("undated.yaml"), "path: x\n");
        await File.WriteAllTextAsync(folder.File("undated.md"), "x");

        var newest = await store.NewestAsync();

        Assert.Equal("good", newest!.Text);
        Assert.Equal(@"C:\a.md", newest.Key.NotePath);
        Assert.Equal(Now, newest.SavedAt);
    }

    [Fact]
    public async Task Delete_RemovesBothFiles_AndIgnoresMissingOnes()
    {
        var store = new RecoveryStore(folder.Path);
        var key = RecoveryKey.ForUntitled();
        await store.WriteAsync(key, "x", Now);

        store.Delete(key);
        store.Delete(key);
        new RecoveryStore(Path.Combine(folder.Path, "missing")).Delete(key);

        Assert.Empty(Directory.GetFiles(folder.Path));
    }

    [Fact]
    public void Keys_ForTheSameNote_Match_WhateverTheCase()
    {
        Assert.Equal(RecoveryKey.ForNote(@"C:\Notes\A.md").Id, RecoveryKey.ForNote(@"c:\notes\a.md").Id);
        Assert.NotEqual(RecoveryKey.ForUntitled().Id, RecoveryKey.ForUntitled().Id);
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
    public async Task ReportsChanges_AndAFileGoneOrRenamedAway()
    {
        var path = folder.File("note.md");
        await File.WriteAllTextAsync(path, "a");
        var changed = 0;
        var gone = 0;
        using (new FileWatcher().Watch(path, () => Interlocked.Increment(ref changed), () => Interlocked.Increment(ref gone)))
        {
            await File.WriteAllTextAsync(path, "b");
            await WaitForAsync(() => changed > 0);

            File.Move(path, folder.File("moved.md"));
            await WaitForAsync(() => gone > 0);

            File.Move(folder.File("moved.md"), path);
            var changedBefore = changed;
            await WaitForAsync(() => changed > changedBefore);
        }

        Assert.True(changed >= 2);
        Assert.True(gone >= 1);
    }

    [Fact]
    public async Task ReportsADeletedFile()
    {
        var path = folder.File("note.md");
        await File.WriteAllTextAsync(path, "a");
        var gone = 0;
        using var watch = new FileWatcher().Watch(path, () => { }, () => Interlocked.Increment(ref gone));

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
    public void RestoreRecovery_MapsTheChoices()
    {
        Assert.Equal(RecoveryAnswer.Restore, FileDialogs.ToRestoreRecovery(Result("restore")));
        Assert.Equal(RecoveryAnswer.Discard, FileDialogs.ToRestoreRecovery(Result("discard")));
        Assert.Null(FileDialogs.ToRestoreRecovery(null));
        Assert.False(FileDialogs.ToSaveFirst(null));
        Assert.Equal("OK", FileDialogs.Message("T", "M").Choices.Single().Label);
    }
}
