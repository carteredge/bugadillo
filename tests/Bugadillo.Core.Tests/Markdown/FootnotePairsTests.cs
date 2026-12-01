using Bugadillo.Core.Markdown;

namespace Bugadillo.Core.Tests.Markdown;

public sealed class FootnotePairsTests
{
    private static FootnoteLabelGroup GroupOf(string text) => Assert.Single(FootnotePairs.Group(FootnoteScanner.Scan(text)));

    [Fact]
    public void Group_SeparatesReferencesAndDefinitionsInReadingOrder()
    {
        var group = GroupOf("A[^1] B[^1]\n\n[^1]: a\n[^1]: b");

        Assert.Equal("1", group.Label);
        Assert.Equal(2, group.References.Count);
        Assert.Equal(2, group.Definitions.Count);
        Assert.True(group.References[0].LabelStart < group.References[1].LabelStart);
    }

    [Fact]
    public void Group_KeepsLabelsApart()
    {
        var groups = FootnotePairs.Group(FootnoteScanner.Scan("A[^1] B[^2]"));

        Assert.Equal(["1", "2"], groups.Select(group => group.Label));
    }

    [Fact]
    public void ReusedLabel_PairsInOrder()
    {
        var group = GroupOf("A[^1] B[^1]\n\n[^1]: a\n[^1]: b");

        Assert.Equal(group.Definitions[1], group.DefinitionFor(1));
        Assert.Equal(group.References[1], group.ReferenceFor(1));
        Assert.Equal([1], group.ReferencesLinkedTo(1));
        Assert.Equal([0], group.DefinitionsLinkedTo(0));
    }

    [Fact]
    public void ExtraReferences_LinkToLastDefinition()
    {
        var group = GroupOf("A[^1] B[^1] C[^1]\n\n[^1]: a");

        Assert.Equal(group.Definitions[0], group.DefinitionFor(2));
        Assert.Equal([0, 1, 2], group.ReferencesLinkedTo(0));
        Assert.Equal([0], group.DefinitionsLinkedTo(2));
    }

    [Fact]
    public void ExtraDefinitions_LinkToLastReference()
    {
        var group = GroupOf("A[^1]\n\n[^1]: a\n[^1]: b\n[^1]: c");

        Assert.Equal(group.References[0], group.ReferenceFor(2));
        Assert.Equal([0, 1, 2], group.DefinitionsLinkedTo(0));
        Assert.Equal([0], group.ReferencesLinkedTo(2));
    }

    [Fact]
    public void MissingSide_HasNoPartner()
    {
        var group = GroupOf("Only[^1] a reference.");

        Assert.Null(group.DefinitionFor(0));
        Assert.Empty(group.DefinitionsLinkedTo(0));
        Assert.Null(GroupOf("[^1]: Only a definition.").ReferenceFor(0));
    }
}
