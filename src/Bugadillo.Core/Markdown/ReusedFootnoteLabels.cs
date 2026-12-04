using System.Text;
using Markdig.Extensions.Footnotes;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Bugadillo.Core.Markdown;

// Markdig links every reference with a label to a single definition and drops the rest. To pair reused
// labels in order instead, each definition of a reused label gets its own internal label before parsing,
// and each reference takes the label of the definition it pairs with. A definition left over after the
// references run out gets a marker reference placed right after the last reference, so Markdig keeps and
// numbers it; after parsing, the marker is removed and the definition's back link points at that reference.
public sealed class ReusedFootnoteLabels
{
    private const string MarkerSeparator = "\u200B";

    private readonly Dictionary<string, string> extraDefinitionTargets;

    private ReusedFootnoteLabels(string text, Dictionary<string, string> extraDefinitionTargets)
    {
        Text = text;
        this.extraDefinitionTargets = extraDefinitionTargets;
    }

    public string Text { get; }

    public static ReusedFootnoteLabels Prepare(string markdown)
    {
        var tokens = FootnoteScanner.Scan(markdown);
        var usedLabels = tokens.Select(token => token.Label).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var replacements = new List<(int Start, int Length, string Text)>();
        var extraDefinitionTargets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var group in FootnotePairs.Group(tokens).Where(group => group.References.Count > 0 && group.Definitions.Count > 0))
        {
            var definitionLabels = group.Definitions
                .Select((_, index) => index == 0 ? group.Label : UniqueLabel(group.Label, index, usedLabels))
                .ToList();

            for (var index = 0; index < group.Definitions.Count; index++)
            {
                replacements.Add(LabelReplacement(group.Definitions[index], definitionLabels[index]));
            }

            for (var index = 0; index < group.References.Count; index++)
            {
                replacements.Add(LabelReplacement(group.References[index], definitionLabels[FootnotePairs.PartnerIndex(index, group.Definitions.Count)]));
            }

            var lastReference = group.References[^1];
            var extraLabels = definitionLabels.Skip(group.References.Count).ToList();
            if (extraLabels.Count > 0)
            {
                var markers = string.Concat(extraLabels.Select(label => $"{MarkerSeparator}[^{label}]"));
                replacements.Add((lastReference.End, 0, markers));
                var lastReferenceLabel = definitionLabels[group.References.Count - 1];
                extraLabels.ForEach(label => extraDefinitionTargets[label] = lastReferenceLabel);
            }
        }

        var builder = new StringBuilder(markdown);
        foreach (var (start, length, text) in replacements.OrderByDescending(replacement => replacement.Start))
        {
            builder.Remove(start, length).Insert(start, text);
        }

        return new ReusedFootnoteLabels(builder.ToString(), extraDefinitionTargets);
    }

    public void LinkExtraDefinitions(MarkdownDocument document)
    {
        var footnotes = document.Descendants<Footnote>().ToDictionary(footnote => footnote.Label!, StringComparer.OrdinalIgnoreCase);

        foreach (var (label, targetLabel) in extraDefinitionTargets)
        {
            if (!footnotes.TryGetValue("^" + label, out var extra) || !footnotes.TryGetValue("^" + targetLabel, out var target))
            {
                continue;
            }

            var marker = extra.Links[0];
            if (marker.PreviousSibling is LiteralInline { Content: var content } separator && content.ToString() == MarkerSeparator)
            {
                separator.Remove();
            }

            marker.Remove();
            foreach (var backLink in extra.Descendants<FootnoteLink>().Where(link => link.IsBackLink))
            {
                backLink.Index = target.Links[^1].Index;
            }
        }
    }

    private static (int Start, int Length, string Text) LabelReplacement(FootnoteToken token, string label) =>
        (token.LabelStart, token.Label.Length, label);

    private static string UniqueLabel(string label, int index, HashSet<string> usedLabels)
    {
        var candidate = $"{label}-{index + 1}";
        while (!usedLabels.Add(candidate))
        {
            candidate += "-";
        }

        return candidate;
    }
}
