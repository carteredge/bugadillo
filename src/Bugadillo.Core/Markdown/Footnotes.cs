using System.Globalization;
using System.Text;

namespace Bugadillo.Core.Markdown;

public sealed record FootnoteInsertion(TextEdit Reference, TextEdit Definition);

public static class Footnotes
{
    private const string CommentEnd = "-->";

    // Two edits, so they can be undone separately: first the completed reference (with any renumbering),
    // then the generated definition. Undoing only the definition leaves a reference to bind by hand.
    public static FootnoteInsertion Insert(string text, int replaceStart, int replaceEnd)
    {
        var temporaryLabel = (HighestNumericLabel(text) + 1).ToString(CultureInfo.InvariantCulture);
        var withReference = text[..replaceStart] + $"[^{temporaryLabel}]" + text[replaceEnd..];
        var (renumbered, newLabelsByPosition) = Renumber(withReference);
        var referenced = OrderDefinitions(renumbered);
        var label = newLabelsByPosition[replaceStart + 2];

        var reference = FootnoteScanner.Scan(referenced).First(token => !token.IsDefinition && token.Label == label);
        var referenceEdit = TextEdit.Between(text, referenced, cursor: reference.End)!;

        var defined = OrderDefinitions(AppendDefinition(referenced, label));
        var definition = FootnoteScanner.Scan(defined).First(token => token.IsDefinition && token.Label == label);
        var definitionEdit = TextEdit.Between(referenced, defined, cursor: LineEnd(defined, definition.LabelStart))!;

        return new FootnoteInsertion(referenceEdit, definitionEdit);
    }

    public static TextEdit? CleanUp(string text, string textBeforeChange, FootnoteDeletionBehavior behavior)
    {
        var separated = SeparateAddedParts(text, textBeforeChange);
        var resolved = behavior == FootnoteDeletionBehavior.Nothing
            ? separated
            : ResolveOrphans(separated, textBeforeChange, behavior);

        return TextEdit.Between(text, OrderDefinitions(Renumber(resolved).Text));
    }

    public static int? ReferenceEndForDefinitionAt(string text, int position)
    {
        var tokens = FootnoteScanner.Scan(text);
        var definition = DefinitionAt(text, position, tokens);
        if (definition is null)
        {
            return null;
        }

        var group = FootnotePairs.Group(tokens).First(group => group.Label == definition.Label);
        return group.ReferenceFor(IndexOf(group.Definitions, definition))?.End;
    }

    // A part that reappears (typed, pasted, or uncommented) under a label that already has a reference and a
    // definition would otherwise take over that pair, because pairing goes by reading order. It gets a label of
    // its own instead, so it becomes a separate footnote and the existing pair is undisturbed.
    private static string SeparateAddedParts(string text, string textBeforeChange)
    {
        var change = TextEdit.Between(textBeforeChange, text);
        if (change is null)
        {
            return text;
        }

        var beforeGroups = FootnotePairs.Group(FootnoteScanner.Scan(textBeforeChange)).ToDictionary(group => group.Label, StringComparer.Ordinal);
        var added = new List<FootnoteToken>();
        foreach (var group in FootnotePairs.Group(FootnoteScanner.Scan(text)).Where(group => IsNumeric(group.Label)))
        {
            if (beforeGroups.TryGetValue(group.Label, out var before) && before.References.Count > 0 && before.Definitions.Count > 0)
            {
                added.AddRange(AddedTokens(before.References, group.References, change));
                added.AddRange(AddedTokens(before.Definitions, group.Definitions, change));
            }
        }

        var nextLabel = HighestNumericLabel(text);
        var builder = new StringBuilder(text);
        foreach (var token in added.OrderByDescending(token => token.LabelStart))
        {
            nextLabel++;
            builder.Remove(token.LabelStart, token.Label.Length).Insert(token.LabelStart, nextLabel.ToString(CultureInfo.InvariantCulture));
        }

        return builder.ToString();
    }

    // The mirror of LostIndices: tokens in the changed part of the new text beyond those that were there before.
    private static IEnumerable<FootnoteToken> AddedTokens(IReadOnlyList<FootnoteToken> before, IReadOnlyList<FootnoteToken> after, TextEdit change)
    {
        var touched = after.Where(token => Overlaps(token, change.From, change.From + change.Insert.Length)).ToList();
        var previously = before.Count(token => Overlaps(token, change.From, change.To));
        return touched.Take(touched.Count - previously);
    }

    // Each footnote (a reference and the definition it pairs with) gets its own number, so two footnotes
    // sharing a label are told apart, and references sharing one definition keep sharing a number. Footnotes
    // with a reference are numbered in the order of their first reference. A footnote with only a definition
    // is numbered just before the first referenced footnote whose definition comes after it. Commented-out
    // footnotes are left exactly as they are.
    private static (string Text, Dictionary<int, string> NewLabelsByPosition) Renumber(string text)
    {
        var all = FootnotePairs.Group(FootnoteScanner.Scan(text))
            .Where(group => IsNumeric(group.Label))
            .SelectMany(SeparateFootnotes)
            .ToList();
        var referenced = all.Where(footnote => footnote.References.Count > 0).OrderBy(footnote => footnote.References[0].LabelStart);
        var unreferenced = all.Where(footnote => footnote.References.Count == 0).OrderBy(footnote => footnote.Definitions[0].LabelStart);
        var footnotes = MergeByDefinitionPosition(referenced.ToList(), unreferenced.ToList());

        var newLabelsByPosition = new Dictionary<int, string>();
        for (var index = 0; index < footnotes.Count; index++)
        {
            var label = (index + 1).ToString(CultureInfo.InvariantCulture);
            foreach (var token in footnotes[index].References.Concat(footnotes[index].Definitions))
            {
                newLabelsByPosition[token.LabelStart] = label;
            }
        }

        var builder = new StringBuilder(text);
        foreach (var token in footnotes.SelectMany(footnote => footnote.References.Concat(footnote.Definitions)).OrderByDescending(token => token.LabelStart))
        {
            builder.Remove(token.LabelStart, token.Label.Length).Insert(token.LabelStart, newLabelsByPosition[token.LabelStart]);
        }

        return (builder.ToString(), newLabelsByPosition);
    }

    private static List<(List<FootnoteToken> References, List<FootnoteToken> Definitions)> MergeByDefinitionPosition(
        List<(List<FootnoteToken> References, List<FootnoteToken> Definitions)> referenced,
        List<(List<FootnoteToken> References, List<FootnoteToken> Definitions)> unreferenced)
    {
        var merged = new List<(List<FootnoteToken> References, List<FootnoteToken> Definitions)>();
        var next = 0;
        foreach (var footnote in referenced)
        {
            var definitionStart = footnote.Definitions.FirstOrDefault()?.LabelStart;
            while (next < unreferenced.Count && unreferenced[next].Definitions[0].LabelStart < definitionStart)
            {
                merged.Add(unreferenced[next++]);
            }

            merged.Add(footnote);
        }

        merged.AddRange(unreferenced.Skip(next));
        return merged;
    }

    // Splits a label's references and definitions into separate footnotes by the pairing rules. Leftovers on
    // the longer side belong to the last footnote; a label with only one side is a single footnote.
    private static IEnumerable<(List<FootnoteToken> References, List<FootnoteToken> Definitions)> SeparateFootnotes(FootnoteLabelGroup group)
    {
        var count = Math.Max(1, Math.Min(group.References.Count, group.Definitions.Count));
        return Enumerable.Range(0, count).Select(footnote => (
            group.References.Where((_, index) => FootnotePairs.PartnerIndex(index, count) == footnote).ToList(),
            group.Definitions.Where((_, index) => FootnotePairs.PartnerIndex(index, count) == footnote).ToList()));
    }

    // Numeric definitions are put in number order by swapping their contents between the places definitions
    // already occupy, so definitions kept together stay together and scattered ones stay where they are.
    // Definitions sharing a number keep their reading order.
    private static string OrderDefinitions(string text)
    {
        var lines = FootnoteScanner.Lines(text);
        var definitions = FootnoteScanner.Scan(text)
            .Where(token => token.IsDefinition && IsNumeric(token.Label))
            .Select(definition => (Definition: definition, Extent: DefinitionExtent(text, lines, definition)))
            .ToList();

        var ordered = definitions
            .OrderBy(pair => pair.Definition.Label.Length)
            .ThenBy(pair => pair.Definition.Label, StringComparer.Ordinal)
            .ToList();

        var builder = new StringBuilder(text);
        for (var index = definitions.Count - 1; index >= 0; index--)
        {
            var slot = definitions[index].Extent;
            var content = ordered[index].Extent;
            builder.Remove(slot.Start, slot.End - slot.Start).Insert(slot.Start, text[content.Start..content.End]);
        }

        return builder.ToString();
    }

    private static string ResolveOrphans(string text, string textBeforeChange, FootnoteDeletionBehavior behavior)
    {
        var change = TextEdit.Between(textBeforeChange, text);
        if (change is null)
        {
            return text;
        }

        var after = FootnoteScanner.Scan(text);
        var afterGroups = FootnotePairs.Group(after).ToDictionary(group => group.Label, StringComparer.Ordinal);
        var commentedBefore = CommentedTokens(textBeforeChange);
        var commentedAfter = CommentedTokens(text);

        var orphans = new List<(FootnoteToken Token, bool PartnerWasCommented)>();
        foreach (var group in FootnotePairs.Group(FootnoteScanner.Scan(textBeforeChange)))
        {
            var afterGroup = afterGroups.GetValueOrDefault(group.Label);
            var lostReferences = LostIndices(group.References, afterGroup?.References ?? [], change);
            var lostDefinitions = LostIndices(group.Definitions, afterGroup?.Definitions ?? [], change);

            var survivingDefinitions = OrphanedIndices(group.Definitions.Count, lostDefinitions, lostReferences, group.ReferencesLinkedTo)
                .Select(index => Survivor(index, lostDefinitions, afterGroup?.Definitions));
            var survivingReferences = OrphanedIndices(group.References.Count, lostReferences, lostDefinitions, group.DefinitionsLinkedTo)
                .Select(index => Survivor(index, lostReferences, afterGroup?.References));

            foreach (var survivor in survivingDefinitions.Concat(survivingReferences).OfType<FootnoteToken>())
            {
                var partnerWasCommented = CountOf(commentedAfter, survivor.Label, !survivor.IsDefinition)
                    > CountOf(commentedBefore, survivor.Label, !survivor.IsDefinition);
                orphans.Add((survivor, partnerWasCommented));
            }
        }

        var lines = FootnoteScanner.Lines(text);
        var builder = new StringBuilder(text);
        foreach (var (orphan, partnerWasCommented) in orphans.OrderByDescending(orphan => orphan.Token.Start))
        {
            // A part that was commented out rather than deleted takes its partner with it into a comment.
            var (start, end) = orphan.IsDefinition ? DefinitionExtent(text, lines, orphan) : (orphan.Start, orphan.End);
            if (partnerWasCommented || behavior == FootnoteDeletionBehavior.Comment)
            {
                var separator = orphan.IsDefinition ? " " : string.Empty;
                builder.Insert(end, separator + CommentEnd).Insert(start, FootnoteScanner.CommentStart + separator);
            }
            else
            {
                var removeLineBreak = orphan.IsDefinition && end < text.Length && text[end] == '\n';
                builder.Remove(start, end - start + (removeLineBreak ? 1 : 0));
            }
        }

        return builder.ToString();
    }

    // A surviving part is orphaned when every part it was linked to was lost.
    private static IEnumerable<int> OrphanedIndices(int count, HashSet<int> lost, HashSet<int> lostPartners, Func<int, IReadOnlyList<int>> partnersOf) =>
        Enumerable.Range(0, count).Where(index =>
        {
            var partners = partnersOf(index);
            return !lost.Contains(index) && partners.Count > 0 && partners.All(lostPartners.Contains);
        });

    // Tokens touched by the change that no longer appear there were lost. With a reused label, which of the
    // touched tokens went can't be told apart, so the first ones are taken.
    private static HashSet<int> LostIndices(IReadOnlyList<FootnoteToken> before, IReadOnlyList<FootnoteToken> after, TextEdit change)
    {
        var touched = Enumerable.Range(0, before.Count).Where(index => Overlaps(before[index], change.From, change.To)).ToList();
        var remaining = after.Count(token => Overlaps(token, change.From, change.From + change.Insert.Length));
        return touched.Take(touched.Count - remaining).ToHashSet();
    }

    private static bool Overlaps(FootnoteToken token, int from, int to) => token.Start < to && token.End > from;

    // A part that wasn't lost keeps its place in its label's order, less the parts lost before it.
    private static FootnoteToken? Survivor(int index, HashSet<int> lost, IReadOnlyList<FootnoteToken>? after)
    {
        var afterIndex = index - lost.Count(lostIndex => lostIndex < index);
        return after?.ElementAtOrDefault(afterIndex);
    }

    private static List<FootnoteToken> CommentedTokens(string text)
    {
        var liveStarts = FootnoteScanner.Scan(text).Select(token => token.LabelStart).ToHashSet();
        return FootnoteScanner.Scan(text, includeComments: true).Where(token => !liveStarts.Contains(token.LabelStart)).ToList();
    }

    private static int CountOf(IEnumerable<FootnoteToken> tokens, string label, bool isDefinition) =>
        tokens.Count(token => token.Label == label && token.IsDefinition == isDefinition);

    // A definition continues over following non-blank lines, and over blank lines followed by an indented line.
    private static (int Start, int End) DefinitionExtent(string text, IReadOnlyList<(int Start, string Text)> lines, FootnoteToken definition)
    {
        var first = LineIndexAt(lines, definition.Start);
        var last = first;
        var next = first + 1;

        while (next < lines.Count)
        {
            if (IsBlank(lines[next].Text))
            {
                var following = next;
                while (following < lines.Count && IsBlank(lines[following].Text))
                {
                    following++;
                }

                if (following == lines.Count || !IsIndented(lines[following].Text))
                {
                    break;
                }

                next = following;
            }
            else if (FootnoteScanner.IsDefinitionLine(lines[next].Text))
            {
                break;
            }

            last = next;
            next++;
        }

        return (lines[first].Start, LineEnd(text, lines[last].Start));
    }

    private static string AppendDefinition(string textWithReference, string label)
    {
        var builder = new StringBuilder(textWithReference);
        if (!textWithReference.EndsWith('\n'))
        {
            builder.Append('\n');
        }

        var lastLine = FootnoteScanner.Lines(textWithReference).Last(line => !IsBlank(line.Text));
        var followsDefinition = FootnoteScanner.IsDefinitionLine(lastLine.Text);
        if (!followsDefinition && !textWithReference.EndsWith("\n\n", StringComparison.Ordinal))
        {
            builder.Append('\n');
        }

        return builder.Append($"[^{label}]: ").ToString();
    }

    private static FootnoteToken? DefinitionAt(string text, int position, IReadOnlyList<FootnoteToken> tokens)
    {
        var lines = FootnoteScanner.Lines(text).TakeWhile(line => line.Start <= position).Reverse();
        var definitions = tokens.Where(token => token.IsDefinition).ToList();

        foreach (var line in lines)
        {
            if (IsBlank(line.Text))
            {
                return null;
            }

            var definition = definitions.FirstOrDefault(token => token.Start >= line.Start && token.Start <= line.Start + 3);
            if (definition is not null)
            {
                return definition;
            }
        }

        return null;
    }

    private static int IndexOf(IReadOnlyList<FootnoteToken> tokens, FootnoteToken token) =>
        tokens.Select((candidate, index) => (candidate, index)).First(pair => pair.candidate == token).index;

    private static int HighestNumericLabel(string text) =>
        FootnoteScanner.Scan(text, includeComments: true)
            .Where(token => IsNumeric(token.Label))
            .Select(token => int.TryParse(token.Label, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : 0)
            .DefaultIfEmpty(0)
            .Max();

    private static int LineIndexAt(IReadOnlyList<(int Start, string Text)> lines, int position) =>
        lines.Count(line => line.Start <= position) - 1;

    private static int LineEnd(string text, int position)
    {
        var newline = text.IndexOf('\n', position);
        var end = newline < 0 ? text.Length : newline;
        return end > position && text[end - 1] == '\r' ? end - 1 : end;
    }

    private static bool IsBlank(string line) => line.Trim().Length == 0;

    private static bool IsIndented(string line) => line.StartsWith("    ", StringComparison.Ordinal) || line.StartsWith('\t');

    private static bool IsNumeric(string label) => label.All(char.IsAsciiDigit);
}
