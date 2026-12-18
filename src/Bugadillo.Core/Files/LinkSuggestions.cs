using Bugadillo.Core.Documents;
using Bugadillo.Core.Markdown;
using Bugadillo.Core.Projects;

namespace Bugadillo.Core.Files;

// Location is where the note is, relative to the folder suggestions come from, for telling apart notes with the same
// title. Link is what goes between the parentheses: relative to the note being written in, with "#anchor" for a heading.
public sealed record NoteSuggestion(string Title, string Location, string Link);

public sealed record HeadingSuggestion(string Text, string Location, string Link);

// What the editor suggests while a link is typed (docs/design.md, "Link suggestions"). Suggestions come from the note's
// project, or from the note's own folder and its subfolders when it isn't in an open project. An untitled note has
// no folder for relative links, so it's only offered its own headings.
public sealed class LinkSuggestions(NoteTexts texts)
{
    public async Task<IReadOnlyList<NoteSuggestion>> NotesAsync(NoteDocument note)
    {
        if (Scope(note) is not { } scope)
        {
            return [];
        }

        var suggestions = new List<NoteSuggestion>();
        foreach (var path in OtherNotes(note, scope.Root))
        {
            if (await texts.ReadAsync(path) is { } text)
            {
                var title = NoteTitle.For(text, path, note.Settings.LowestTitleHeadingLevel);
                suggestions.Add(new NoteSuggestion(title, Location(scope.Root, path), NoteLinks.LinkFrom(scope.Folder, path)));
            }
        }

        return suggestions;
    }

    // The headings of notes whose title or file name is noteName, as typed after "[" and before "#". An empty name
    // means the note being written in, whose current text is given.
    public async Task<IReadOnlyList<HeadingSuggestion>> HeadingsByNameAsync(NoteDocument note, string text, string noteName)
    {
        var name = noteName.Trim();
        if (name.Length == 0)
        {
            return OwnHeadings(text);
        }

        if (Scope(note) is not { } scope)
        {
            return [];
        }

        var suggestions = new List<HeadingSuggestion>();
        foreach (var path in OtherNotes(note, scope.Root))
        {
            if (await texts.ReadAsync(path) is not { } other || !IsNamed(other, path, name, note.Settings.LowestTitleHeadingLevel))
            {
                continue;
            }

            suggestions.AddRange(HeadingsOf(other, Location(scope.Root, path), NoteLinks.LinkFrom(scope.Folder, path)));
        }

        return suggestions;
    }

    // The headings of the note a link names, as typed between "](" and "#". An empty link means the note being
    // written in.
    public async Task<IReadOnlyList<HeadingSuggestion>> HeadingsByLinkAsync(NoteDocument note, string text, string link)
    {
        if (link.Trim().Length == 0)
        {
            return OwnHeadings(text);
        }

        var target = NoteLinks.Resolve(note.NotePath, link);
        if (target.Kind != LinkKind.Note || await texts.ReadAsync(target.Target) is not { } other)
        {
            return [];
        }

        return HeadingsOf(other, Location(Scope(note)?.Root, target.Target), link.Trim());
    }

    private static IReadOnlyList<HeadingSuggestion> OwnHeadings(string text) => HeadingsOf(text, "", "");

    private static List<HeadingSuggestion> HeadingsOf(string text, string location, string link) =>
        HeadingAnchors.All(text)
            .Where(anchor => anchor.Id.Length > 0)
            .Select(anchor => new HeadingSuggestion(anchor.Text, location, $"{link}#{anchor.Id}"))
            .ToList();

    private static bool IsNamed(string text, string path, string name, int lowestTitleLevel) =>
        string.Equals(NoteTitle.For(text, path, lowestTitleLevel), name, StringComparison.OrdinalIgnoreCase)
        || string.Equals(Path.GetFileNameWithoutExtension(path), name, StringComparison.OrdinalIgnoreCase)
        || string.Equals(Path.GetFileName(path), name, StringComparison.OrdinalIgnoreCase);

    // Root is where notes are looked for; Folder is the note's own, which links are relative to.
    private static (string Root, string Folder)? Scope(NoteDocument note)
    {
        if (note.NotePath is not { } path)
        {
            return null;
        }

        var folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
        return (note.ProjectRoot ?? folder, folder);
    }

    private static IEnumerable<string> OtherNotes(NoteDocument note, string root) =>
        Directory.Exists(root)
            ? NoteFiles.In(root).Where(path => !ProjectPaths.Same(path, note.NotePath!))
            : [];

    private static string Location(string? root, string path) =>
        root is not null && ProjectPaths.IsWithin(path, root) ? Path.GetRelativePath(root, path) : path;
}
