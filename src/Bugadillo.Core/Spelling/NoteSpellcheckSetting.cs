using System.Text.RegularExpressions;
using Bugadillo.Core.Markdown;
using Markdig.Extensions.Yaml;
using Markdig.Syntax;

namespace Bugadillo.Core.Spelling;

// A note's own spellcheck setting, "spellcheck: true" or "spellcheck: false" in its front matter. It wins over the
// project and program settings. Only a top-level line with a plain true or false counts. The editor's text always
// uses "\n" line endings.
public static partial class NoteSpellcheckSetting
{
    public const string Key = "spellcheck";

    [GeneratedRegex(@"^spellcheck:[ \t]*(true|false)[ \t]*(?:#.*)?$", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex SettingLinePattern();

    public static bool? Read(string text) =>
        SettingLine(text) is { } line ? bool.Parse(line.Groups[1].Value) : null;

    public static TextEdit Set(string text, bool enabled)
    {
        var value = enabled ? "true" : "false";
        if (SettingLine(text) is { } line)
        {
            var current = line.Groups[1];
            return new TextEdit(current.Index, current.Index + current.Length, value);
        }

        if (FrontMatter(text) is not { } block)
        {
            return new TextEdit(0, 0, $"---\n{Key}: {value}\n---\n");
        }

        var closingFence = ClosingFenceStart(text, block);
        return new TextEdit(closingFence, closingFence, $"{Key}: {value}\n");
    }

    // Removes the setting's line, and the front matter too if nothing else is left in it. Null without a setting.
    public static TextEdit? Remove(string text)
    {
        if (SettingLine(text) is not { } line || FrontMatter(text) is not { } block)
        {
            return null;
        }

        var lineEnd = Math.Min(line.Index + line.Length + 1, text.Length);
        var blockStart = block.Span.Start;
        var closingFence = ClosingFenceStart(text, block);
        var openingFenceEnd = text.IndexOf('\n', blockStart) + 1;
        var isOnlyEntry = string.IsNullOrWhiteSpace(text[openingFenceEnd..line.Index] + text[lineEnd..closingFence]);
        if (!isOnlyEntry)
        {
            return new TextEdit(line.Index, lineEnd, "");
        }

        var blockEnd = block.Span.End + 1;
        if (blockEnd < text.Length && text[blockEnd] == '\n')
        {
            blockEnd++;
        }

        return new TextEdit(blockStart, blockEnd, "");
    }

    private static Match? SettingLine(string text)
    {
        if (FrontMatter(text) is not { } block)
        {
            return null;
        }

        var inside = text[..ClosingFenceStart(text, block)];
        var match = SettingLinePattern().Match(inside, block.Span.Start);
        return match.Success ? match : null;
    }

    private static YamlFrontMatterBlock? FrontMatter(string text) =>
        LiteralRegions.Parse(text).Descendants<YamlFrontMatterBlock>().FirstOrDefault();

    private static int ClosingFenceStart(string text, YamlFrontMatterBlock block) =>
        text.LastIndexOf('\n', block.Span.End) + 1;
}
