using Bugadillo.Core.Spelling;
using Bugadillo.Tests.Fakes;

namespace Bugadillo.Core.Tests.Spelling;

public sealed class WordListFileTests : IDisposable
{
    private readonly TemporaryFolder folder = new();

    public void Dispose() => folder.Dispose();

    [Fact]
    public void AMissingFile_HasNoWords() =>
        Assert.False(new WordListFile(folder.File("missing.txt")).Contains("word"));

    [Theory]
    [InlineData("bugadillo", true)]
    [InlineData("Bugadillo", true)]
    [InlineData("BUGADILLO", true)]
    [InlineData("bugadilloo", false)]
    [InlineData("Kevin", true)]
    [InlineData("KEVIN", true)]
    [InlineData("kevin", false)]
    [InlineData("can’t", true)]
    [InlineData("'Tis", true)]
    [InlineData("’tis", true)]
    [InlineData("'Twere", true)]
    [InlineData("'twere", false)]
    public void Words_MatchAsHunspellWould(string word, bool expected)
    {
        var path = folder.File("words.txt");
        File.WriteAllLines(path, ["bugadillo", "  Kevin  ", "", "can't", "'tis", "'Twere"]);

        Assert.Equal(expected, new WordListFile(path).Contains(word));
    }

    [Fact]
    public async Task Add_CreatesTheFolderAndFile_AndKeepsEachWordOnItsOwnLine()
    {
        var path = Path.Combine(folder.Path, ".bdproj", "dictionary.txt");
        var list = new WordListFile(path);

        await list.AddAsync("Zorblat");
        File.AppendAllText(path, "Quix");
        await list.AddAsync("can’t");

        Assert.Equal("Zorblat\nQuix\ncan't\n", File.ReadAllText(path));
        Assert.True(list.Contains("Quix"));
    }

    [Fact]
    public async Task EditingTheFile_IsPickedUpWithoutARestart()
    {
        var path = folder.File("words.txt");
        var list = new WordListFile(path);
        await list.AddAsync("Zorblat");
        Assert.True(list.Contains("Zorblat"));

        File.WriteAllText(path, "Other\n");
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(1));

        Assert.False(list.Contains("Zorblat"));
        Assert.True(list.Contains("Other"));
    }
}
