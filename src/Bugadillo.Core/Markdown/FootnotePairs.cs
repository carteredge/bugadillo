namespace Bugadillo.Core.Markdown;

// A label may be reused. Its references and definitions pair up in reading order, and when one side runs
// out, the remaining items on the other side all pair with the last item of the shorter side.
public sealed record FootnoteLabelGroup(string Label, IReadOnlyList<FootnoteToken> References, IReadOnlyList<FootnoteToken> Definitions)
{
    public FootnoteToken? DefinitionFor(int referenceIndex) =>
        Definitions.Count == 0 ? null : Definitions[FootnotePairs.PartnerIndex(referenceIndex, Definitions.Count)];

    public FootnoteToken? ReferenceFor(int definitionIndex) =>
        References.Count == 0 ? null : References[FootnotePairs.PartnerIndex(definitionIndex, References.Count)];

    public IReadOnlyList<int> ReferencesLinkedTo(int definitionIndex) =>
        FootnotePairs.Partners(definitionIndex, Definitions.Count, References.Count);

    public IReadOnlyList<int> DefinitionsLinkedTo(int referenceIndex) =>
        FootnotePairs.Partners(referenceIndex, References.Count, Definitions.Count);
}

public static class FootnotePairs
{
    public static IReadOnlyList<FootnoteLabelGroup> Group(IEnumerable<FootnoteToken> tokens) =>
        tokens
            .GroupBy(token => token.Label, StringComparer.Ordinal)
            .Select(group => new FootnoteLabelGroup(
                group.Key,
                group.Where(token => !token.IsDefinition).OrderBy(token => token.LabelStart).ToList(),
                group.Where(token => token.IsDefinition).OrderBy(token => token.LabelStart).ToList()))
            .ToList();

    public static int PartnerIndex(int index, int partnerCount) => Math.Min(index, partnerCount - 1);

    // Every item on the other side linked to this one, in either direction.
    public static IReadOnlyList<int> Partners(int index, int count, int partnerCount) =>
        Enumerable.Range(0, partnerCount)
            .Where(partner => PartnerIndex(partner, count) == index || partner == PartnerIndex(index, partnerCount))
            .ToList();
}
