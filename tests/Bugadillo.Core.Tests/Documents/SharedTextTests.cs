using System.Text.Json;
using Bugadillo.Core.Documents;

namespace Bugadillo.Core.Tests.Documents;

public sealed class ChangeSetJsonTests
{
    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement;

    [Fact]
    public void Apply_KeepsDeletesAndReplaces_AsCodeMirrorWritesThem()
    {
        // From ChangeSet.of([{ from: 0, to: 1, insert: "J" }, { from: 5, insert: "!\nnew" }, { from: 7, to: 11 }]).toJSON().
        var changes = Json("""[[1,"J"],4,[0,"!","new"],2,[4]]""");

        Assert.Equal("Jello!\nnew\nw", ChangeSetJson.Apply("hello\nworld", changes));
    }

    [Fact]
    public void Apply_RejectsChangesForAnotherLengthOfText() =>
        Assert.Throws<ArgumentException>(() => ChangeSetJson.Apply("hello", Json("[3]")));

    [Theory]
    [InlineData("old", "one\ntwo")]
    [InlineData("", "")]
    public void ReplaceAll_ReplacesTheWholeText(string text, string replacement) =>
        Assert.Equal(replacement, ChangeSetJson.Apply(text, ChangeSetJson.ReplaceAll(text.Length, replacement)));
}

public sealed class SharedTextTests
{
    private static TextUpdate Insert(string client, int at, int length, string text) =>
        new(client, JsonDocument.Parse($"[{(at > 0 ? at + "," : "")}[0,{JsonSerializer.Serialize(text)}]{(length - at > 0 ? "," + (length - at) : "")}]").RootElement);

    [Fact]
    public void Push_AcceptsUpdatesMadeOnTheLatestVersion_AndTellsEveryEditor()
    {
        var text = new SharedText("ab");
        var updated = 0;
        var edits = new List<bool>();
        text.Updated += () => updated++;
        text.Edited += edits.Add;

        Assert.True(text.Push(0, [Insert("left", 1, 2, "X")]));
        Assert.False(text.Push(0, [Insert("right", 0, 2, "Y")]));
        Assert.True(text.Push(1, []));

        Assert.Equal("aXb", text.Text);
        Assert.Equal(1, text.Version);
        Assert.Equal(1, updated);
        Assert.Equal([true], edits);
        Assert.Equal("left", Assert.Single(text.Pull(0)).ClientId);
        Assert.Empty(text.Pull(1));
    }

    [Fact]
    public void Load_ReplacesTheText_AsAnUpdate_AndCountsAsSaved()
    {
        var text = new SharedText("old");
        var updated = 0;
        text.Updated += () => updated++;

        text.Load("new");
        text.Load("new");

        Assert.Equal("new", text.Text);
        Assert.False(text.IsDirty);
        Assert.Equal(1, updated);
        Assert.Equal(SharedText.HostClientId, text.Pull(0).Single().ClientId);
    }

    [Fact]
    public void UnsavedChanges_AreMeasuredAgainstTheTextLastSaved()
    {
        var text = new SharedText("a");
        Assert.True(text.Push(0, [Insert("editor", 1, 1, "b")]));
        Assert.True(text.IsDirty);

        text.MarkSaved("ab");
        Assert.False(text.IsDirty);

        text.MarkUnsaved();
        Assert.True(text.IsDirty);
    }
}
