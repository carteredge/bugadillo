using Bugadillo.Core.Markdown;
using Bugadillo.Core.Projects;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Bugadillo.Core.Files;

// A file or folder that was renamed or moved.
public sealed record PathMove(string From, string To);

// Rewrites a note's links after files were renamed or moved (docs/design.md, "Updating links"): links to a moved file,
// or to anything in a moved folder, point to its new place, and when the note itself moved, its relative links are
// worked out again from its new folder. Inline links, images, and reference definitions are covered; web links,
// headings in the same note, and links in code are left alone. A link's #heading and angle brackets are kept.
public static class LinkRewriter
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UsePreciseSourceLocation()
        .UseYamlFrontMatter()
        .UsePipeTables()
        .UseFootnotes()
        .Build();

    // The edits to make, in order; none if nothing links to what moved. The links are read from where the note was.
    public static IReadOnlyList<TextEdit> Edits(string text, string oldNotePath, string newNotePath, IReadOnlyList<PathMove> moves)
    {
        var noteMoved = !ProjectPaths.Same(oldNotePath, newNotePath);
        var newFolder = Path.GetDirectoryName(Path.GetFullPath(newNotePath))!;
        var edits = new List<TextEdit>();
        foreach (var span in LinkSpans(Markdig.Markdown.Parse(text, Pipeline)))
        {
            var raw = text[span.Start..(span.End + 1)];
            if (Rewritten(raw, oldNotePath, newFolder, moves, noteMoved) is { } link)
            {
                edits.Add(new TextEdit(span.Start, span.End + 1, link));
            }
        }

        return edits.OrderBy(edit => edit.From).ToList();
    }

    public static string Rewrite(string text, string oldNotePath, string newNotePath, IReadOnlyList<PathMove> moves)
    {
        var result = text;
        foreach (var edit in Edits(text, oldNotePath, newNotePath, moves).Reverse())
        {
            result = result[..edit.From] + edit.Insert + result[edit.To..];
        }

        return result;
    }

    // Where a path is now, after the moves.
    public static string Moved(string path, IReadOnlyList<PathMove> moves)
    {
        foreach (var move in moves)
        {
            if (ProjectPaths.Same(path, move.From))
            {
                return move.To;
            }

            if (ProjectPaths.IsWithin(path, move.From))
            {
                return Path.Combine(move.To, Path.GetRelativePath(move.From, path));
            }
        }

        return path;
    }

    private static IEnumerable<SourceSpan> LinkSpans(MarkdownDocument document)
    {
        foreach (var node in document.Descendants())
        {
            switch (node)
            {
                case LinkInline { IsAutoLink: false, UrlSpan: { IsEmpty: false } url }:
                    yield return url;
                    break;
                case LinkReferenceDefinition { UrlSpan: { IsEmpty: false } url }:
                    yield return url;
                    break;
            }
        }
    }

    // Null when the link stays as it is.
    private static string? Rewritten(string raw, string oldNotePath, string newFolder, IReadOnlyList<PathMove> moves, bool noteMoved)
    {
        if (NoteLinks.LocalPath(oldNotePath, raw) is not { } target)
        {
            return null;
        }

        var movedTarget = Moved(target, moves);
        var isAbsolute = IsAbsolute(raw);
        if (ProjectPaths.Same(movedTarget, target) && (isAbsolute || !noteMoved))
        {
            return null;
        }

        var bracketed = raw.StartsWith('<') && raw.EndsWith('>');
        var inner = bracketed ? raw[1..^1] : raw;
        var hash = inner.IndexOf('#');
        var heading = hash < 0 ? "" : inner[hash..];
        var link = (isAbsolute ? NoteLinks.FileAddress(movedTarget) : NoteLinks.LinkFrom(newFolder, movedTarget)) + heading;
        return bracketed ? $"<{link}>" : link;
    }

    private static bool IsAbsolute(string raw)
    {
        var inner = raw.Trim('<', '>');
        return Uri.TryCreate(inner, UriKind.Absolute, out var uri) && uri.IsFile;
    }
}
