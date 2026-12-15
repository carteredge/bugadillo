namespace Bugadillo.Core.Files;

public static class FileNames
{
    public const string NoteExtension = ".md";

    // A file name for Save As to suggest: the title without characters Windows doesn't allow, plus ".md".
    public static string FromTitle(string title)
    {
        var invalid = Path.GetInvalidFileNameChars().Concat(['<', '>', ':', '"', '/', '\\', '|', '?', '*']).ToHashSet();
        var cleaned = new string(title.Select(character => invalid.Contains(character) ? ' ' : character).ToArray()).Trim().TrimEnd('.');
        return (cleaned.Length == 0 ? NoteTitle.Untitled : cleaned) + NoteExtension;
    }
}
