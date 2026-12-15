namespace Bugadillo.Core.Spelling;

// Words the user added, one per line in a UTF-8 text file. The file is read again whenever it changes, so words
// removed by editing it by hand stop counting without a restart. As in Hunspell, a word added in lowercase also
// matches when capitalized or in all capitals, but a capitalized word only matches as written or in all capitals.
public sealed class WordListFile(string path)
{
    private HashSet<string> words = new(StringComparer.Ordinal);
    private HashSet<string> upperCaseWords = new(StringComparer.Ordinal);
    private DateTime? loadedWriteTime;

    public string Path { get; } = path;

    // Throws IOException or UnauthorizedAccessException when the file can't be read; the caller logs it.
    public bool Contains(string word)
    {
        Refresh();
        var normalized = SpellingWords.Normalize(word);
        return words.Contains(normalized)
            || words.Contains(SpellingWords.Uncapitalize(normalized))
            || (SpellingWords.IsAllCaps(normalized) && upperCaseWords.Contains(normalized));
    }

    public async Task AddAsync(string word)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path))!);
        var startsOnNewLine = !File.Exists(Path) || EndsWithNewLine();
        await File.AppendAllTextAsync(Path, (startsOnNewLine ? "" : "\n") + SpellingWords.Normalize(word) + "\n");
        loadedWriteTime = null;
    }

    private bool EndsWithNewLine()
    {
        var text = File.ReadAllText(Path);
        return text.Length == 0 || text.EndsWith('\n');
    }

    private void Refresh()
    {
        DateTime? writeTime = File.Exists(Path) ? File.GetLastWriteTimeUtc(Path) : null;
        if (writeTime == loadedWriteTime && loadedWriteTime is not null)
        {
            return;
        }

        var lines = writeTime is null ? [] : File.ReadAllLines(Path);
        words = lines.Select(line => SpellingWords.Normalize(line.Trim())).Where(line => line.Length > 0).ToHashSet(StringComparer.Ordinal);
        upperCaseWords = words.Select(entry => entry.ToUpperInvariant()).ToHashSet(StringComparer.Ordinal);
        loadedWriteTime = writeTime ?? DateTime.MinValue;
    }
}
