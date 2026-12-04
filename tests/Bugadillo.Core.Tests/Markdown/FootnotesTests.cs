using Bugadillo.Core.Markdown;

namespace Bugadillo.Core.Tests.Markdown;

public sealed class FootnotesTests
{
    private static (string Text, int Cursor) Insert(string text, int replaceStart, int? replaceEnd = null)
    {
        var insertion = Footnotes.Insert(text, replaceStart, replaceEnd ?? replaceStart);
        var referenced = insertion.Reference.ApplyTo(text);
        return (insertion.Definition.ApplyTo(referenced), insertion.Definition.Cursor!.Value);
    }

    private static string CleanUp(string text, string textBeforeDeletion, FootnoteDeletionBehavior behavior) =>
        Footnotes.CleanUp(text, textBeforeDeletion, behavior)?.ApplyTo(text) ?? text;

    [Fact]
    public void Insert_IntoTextWithoutFootnotes_AddsReferenceAndDefinition()
    {
        var (text, cursor) = Insert("A claim.", 7);

        Assert.Equal("A claim[^1].\n\n[^1]: ", text);
        Assert.Equal(text.Length, cursor);
    }

    [Fact]
    public void Insert_IntoEmptyText_SeparatesDefinitionWithBlankLine()
    {
        var (text, _) = Insert(string.Empty, 0);

        Assert.Equal("[^1]\n\n[^1]: ", text);
    }

    [Fact]
    public void Insert_TextEndingWithNewline_AddsOneBlankLine()
    {
        var (text, _) = Insert("A claim.\n", 7);

        Assert.Equal("A claim[^1].\n\n[^1]: ", text);
    }

    [Fact]
    public void Insert_TextEndingWithBlankLine_DoesNotAddAnother()
    {
        var (text, _) = Insert("A claim.\n\n", 7);

        Assert.Equal("A claim[^1].\n\n[^1]: ", text);
    }

    [Fact]
    public void Insert_AfterExistingDefinitions_AppendsDirectlyBelowThem()
    {
        var (text, _) = Insert("One[^1]. Two.\n\n[^1]: First.", 12);

        Assert.Equal("One[^1]. Two[^2].\n\n[^1]: First.\n[^2]: ", text);
    }

    [Fact]
    public void Insert_BeforeExistingFootnote_RenumbersAndPlacesDefinitionInOrder()
    {
        const string original = "One. Two[^1].\n\n[^1]: Second claim.";

        var (text, cursor) = Insert(original, 3);

        Assert.Equal("One[^1]. Two[^2].\n\n[^1]: \n[^2]: Second claim.", text);
        Assert.Equal(text.IndexOf("[^1]: ", StringComparison.Ordinal) + "[^1]: ".Length, cursor);
    }

    [Fact]
    public void Insert_BetweenMultiLineDefinitions_MovesWholeDefinitions()
    {
        const string original = "A[^1] B[^2]\n\n[^1]: First\n    more first\n[^2]: Second";

        var (text, _) = Insert(original, original.IndexOf('B'));

        Assert.Equal("A[^1] [^2]B[^3]\n\n[^1]: First\n    more first\n[^2]: \n[^3]: Second", text);
    }

    [Fact]
    public void Insert_ReferenceStepAlone_CompletesAndRenumbersWithoutDefinition()
    {
        const string original = "One [^. Two[^1].\n\n[^1]: Second claim.";

        var insertion = Footnotes.Insert(original, 4, 6);
        var referenced = insertion.Reference.ApplyTo(original);

        Assert.Equal("One [^1]. Two[^2].\n\n[^2]: Second claim.", referenced);
        Assert.Equal(referenced.IndexOf("[^1]", StringComparison.Ordinal) + "[^1]".Length, insertion.Reference.Cursor);
    }

    [Fact]
    public void Insert_DefinitionStep_AppliesToReferencedText()
    {
        const string original = "One [^. Two[^1].\n\n[^1]: Second claim.";

        var insertion = Footnotes.Insert(original, 4, 6);
        var defined = insertion.Definition.ApplyTo(insertion.Reference.ApplyTo(original));

        Assert.Equal("One [^1]. Two[^2].\n\n[^1]: \n[^2]: Second claim.", defined);
    }

    [Fact]
    public void Insert_ReplacesSelection()
    {
        var (text, _) = Insert("A [ claim.", 2, 3);

        Assert.Equal("A [^1] claim.\n\n[^1]: ", text);
    }

    [Fact]
    public void Insert_WithLabelTooLargeForAnInteger_StillNumbersInReadingOrder()
    {
        var (text, _) = Insert("A[^99999999999].\n\n[^99999999999]: a", 16);

        Assert.Equal("A[^1].[^2]\n\n[^1]: a\n[^2]: ", text);
    }

    [Fact]
    public void CleanUp_ReferenceDeletedWhileItsDefinitionBecameCode_LeavesTheCode()
    {
        const string before = "A[^1]\n\n[^1]: one";
        const string after = "```\n\n[^1]: one";

        Assert.Equal(after, CleanUp(after, before, FootnoteDeletionBehavior.Delete));
    }

    [Theory]
    [InlineData("[^1]: one", "A[^1]\n\n[^1]: one")]
    [InlineData("A[^1]", "A[^1]\n\n[^1]: one")]
    public void CleanUp_MissingPartAdded_PairsWithTheExistingPart(string before, string after) =>
        Assert.Equal(after, CleanUp(after, before, FootnoteDeletionBehavior.Delete));

    [Fact]
    public void CleanUp_NothingChanged_ReturnsNull()
    {
        const string text = "A[^1] B[^2]\n\n[^1]: a\n[^2]: b";

        Assert.Null(Footnotes.CleanUp(text, text, FootnoteDeletionBehavior.Comment));
    }

    [Fact]
    public void CleanUp_RenumbersAndOrdersDefinitions()
    {
        const string text = "B[^2] C[^3]\n\n[^3]: c\n[^2]: b";

        Assert.Equal("B[^1] C[^2]\n\n[^1]: b\n[^2]: c", CleanUp(text, text, FootnoteDeletionBehavior.Nothing));
    }

    [Fact]
    public void CleanUp_RepeatedReferenceKeepsOneNumber()
    {
        const string text = "A[^5] B[^9] C[^5]\n\n[^5]: a\n[^9]: b";

        Assert.Equal("A[^1] B[^2] C[^1]\n\n[^1]: a\n[^2]: b", CleanUp(text, text, FootnoteDeletionBehavior.Nothing));
    }

    [Fact]
    public void CleanUp_LeavesNamedFootnotesAlone()
    {
        const string text = "A[^note] B[^4]\n\n[^note]: n\n[^4]: b";

        Assert.Equal("A[^note] B[^1]\n\n[^note]: n\n[^1]: b", CleanUp(text, text, FootnoteDeletionBehavior.Nothing));
    }

    [Fact]
    public void CleanUp_KeepsScatteredDefinitionsInPlace()
    {
        const string text = "A[^2]\n\n[^1]: one\n\nB[^1]\n\n[^2]: two";

        Assert.Equal("A[^1]\n\n[^1]: two\n\nB[^2]\n\n[^2]: one", CleanUp(text, text, FootnoteDeletionBehavior.Nothing));
    }

    [Theory]
    [InlineData(FootnoteDeletionBehavior.Comment, "A B[^1]\n\n<!-- [^1]: a -->\n[^1]: b")]
    [InlineData(FootnoteDeletionBehavior.Delete, "A B[^1]\n\n[^1]: b")]
    [InlineData(FootnoteDeletionBehavior.Nothing, "A B[^2]\n\n[^1]: a\n[^2]: b")]
    public void CleanUp_ReferenceDeleted_HandlesOrphanedDefinition(FootnoteDeletionBehavior behavior, string expected)
    {
        const string before = "A[^1] B[^2]\n\n[^1]: a\n[^2]: b";
        const string after = "A B[^2]\n\n[^1]: a\n[^2]: b";

        Assert.Equal(expected, CleanUp(after, before, behavior));
    }

    [Theory]
    [InlineData(FootnoteDeletionBehavior.Comment, "A<!--[^1]--> B[^1]\n\n[^1]: b")]
    [InlineData(FootnoteDeletionBehavior.Delete, "A B[^1]\n\n[^1]: b")]
    [InlineData(FootnoteDeletionBehavior.Nothing, "A[^1] B[^2]\n\n[^2]: b")]
    public void CleanUp_DefinitionDeleted_HandlesOrphanedReference(FootnoteDeletionBehavior behavior, string expected)
    {
        const string before = "A[^1] B[^2]\n\n[^1]: a\n[^2]: b";
        const string after = "A[^1] B[^2]\n\n[^2]: b";

        Assert.Equal(expected, CleanUp(after, before, behavior));
    }

    [Theory]
    [InlineData(FootnoteDeletionBehavior.Comment)]
    [InlineData(FootnoteDeletionBehavior.Delete)]
    public void CleanUp_DefinitionCommentedOut_CommentsReference(FootnoteDeletionBehavior behavior)
    {
        const string before = "A[^1] B[^2]\n\n[^1]: a\n[^2]: b";
        const string after = "A[^1] B[^2]\n\n<!-- [^1]: a -->\n[^2]: b";

        Assert.Equal("A<!--[^1]--> B[^1]\n\n<!-- [^1]: a -->\n[^1]: b", CleanUp(after, before, behavior));
    }

    [Theory]
    [InlineData(FootnoteDeletionBehavior.Comment)]
    [InlineData(FootnoteDeletionBehavior.Delete)]
    public void CleanUp_ReferenceCommentedOut_CommentsDefinition(FootnoteDeletionBehavior behavior)
    {
        const string before = "A[^1]\n\n[^1]: a";
        const string after = "A<!--[^1]-->\n\n[^1]: a";

        Assert.Equal("A<!--[^1]-->\n\n<!-- [^1]: a -->", CleanUp(after, before, behavior));
    }

    [Fact]
    public void CleanUp_PartCommentedOutWithNothingBehavior_LeavesPartner()
    {
        const string before = "A[^1]\n\n[^1]: a";
        const string after = "A<!--[^1]-->\n\n[^1]: a";

        Assert.Equal(after, CleanUp(after, before, FootnoteDeletionBehavior.Nothing));
    }

    [Fact]
    public void CleanUp_CommentsWholeMultiLineDefinition()
    {
        const string before = "A[^1]\n\n[^1]: First line\n    second line\n\n    second paragraph\n\nAfter.";
        const string after = "A\n\n[^1]: First line\n    second line\n\n    second paragraph\n\nAfter.";

        Assert.Equal(
            "A\n\n<!-- [^1]: First line\n    second line\n\n    second paragraph -->\n\nAfter.",
            CleanUp(after, before, FootnoteDeletionBehavior.Comment));
    }

    [Fact]
    public void CleanUp_DeleteLastDefinition_RemovesItToEndOfText()
    {
        const string before = "A[^1] B[^2]\n\n[^1]: a\n[^2]: b";
        const string after = "A[^1] B\n\n[^1]: a\n[^2]: b";

        Assert.Equal("A[^1] B\n\n[^1]: a\n", CleanUp(after, before, FootnoteDeletionBehavior.Delete));
    }

    [Fact]
    public void CleanUp_WindowsLineEndings_CommentsDefinitionWithoutCarriageReturn()
    {
        const string before = "A[^1]\r\n\r\n[^1]: a\r\n\r\nB";
        const string after = "A\r\n\r\n[^1]: a\r\n\r\nB";

        Assert.Equal("A\r\n\r\n<!-- [^1]: a -->\r\n\r\nB", CleanUp(after, before, FootnoteDeletionBehavior.Comment));
    }

    [Fact]
    public void CleanUp_OnlyAffectsFootnotesTheDeletionChanged()
    {
        const string before = "A[^1] Draft[^2]\n\n[^1]: a";
        const string after = "A Draft[^2]\n\n[^1]: a";

        Assert.Equal("A Draft[^1]\n\n<!-- [^1]: a -->", CleanUp(after, before, FootnoteDeletionBehavior.Comment));
    }

    [Fact]
    public void CleanUp_ReferenceStillUsedElsewhere_KeepsDefinition()
    {
        const string before = "A[^1] B[^1]\n\n[^1]: a";
        const string after = "A B[^1]\n\n[^1]: a";

        Assert.Equal(after, CleanUp(after, before, FootnoteDeletionBehavior.Comment));
    }

    [Fact]
    public void CleanUp_IgnoresFootnoteSyntaxInCode()
    {
        const string text = "A[^2] `[^7]`\n\n[^2]: a";

        Assert.Equal("A[^1] `[^7]`\n\n[^1]: a", CleanUp(text, text, FootnoteDeletionBehavior.Nothing));
    }

    [Theory]
    [InlineData("One[^1] two[^2].\n\n[^1]: first\n[^2]: second", "One two[^2].\n\n[^1]: first\n[^2]: second", "One two[^1].\n\n<!-- [^1]: first -->\n[^1]: second")]
    [InlineData("One[^1] two[^2].\n\n[^1]: first\n[^2]: second", "One[^1 two[^2].\n\n[^1]: first\n[^2]: second", "One[^1 two[^1].\n\n<!-- [^1]: first -->\n[^1]: second")]
    [InlineData("One[^1] two[^2].\n\n[^1]: first\n[^2]: second", "One[^ two[^2].\n\n[^1]: first\n[^2]: second", "One[^ two[^1].\n\n<!-- [^1]: first -->\n[^1]: second")]
    [InlineData("# T\n\nOne[^1] two[^2].\n\n[^1]: first\n[^2]: second\n", "# T\n\nOne two[^2].\n\n[^1]: first\n[^2]: second\n", "# T\n\nOne two[^1].\n\n<!-- [^1]: first -->\n[^1]: second\n")]
    [InlineData("One[^1] two[^2].\n\n[^1]: first\n\n[^2]: second", "One two[^2].\n\n[^1]: first\n\n[^2]: second", "One two[^1].\n\n<!-- [^1]: first -->\n\n[^1]: second")]
    public void CleanUp_FirstReferenceDeleted_CommentsItsDefinitionAndRenumbersTheRest(string before, string after, string expected)
    {
        Assert.Equal(expected, CleanUp(after, before, FootnoteDeletionBehavior.Comment));
    }

    [Fact]
    public void CleanUp_LeavesCommentedFootnotesAsTheyAre()
    {
        const string text = "A<!--[^5]--> B[^9]\n\n<!-- [^5]: a -->\n[^9]: b";

        Assert.Equal("A<!--[^5]--> B[^1]\n\n<!-- [^5]: a -->\n[^1]: b", CleanUp(text, text, FootnoteDeletionBehavior.Nothing));
    }

    [Fact]
    public void Rebinding_NewReferenceThenUncommentedDefinition_RestoresBothFootnotes()
    {
        const string commented = "One two[^1].\n\n<!-- [^1]: first -->\n[^1]: second";

        var referenced = Footnotes.Insert(commented, 3, 3).Reference.ApplyTo(commented);
        var uncommented = referenced.Replace("<!-- [^1]: first -->", "[^1]: first", StringComparison.Ordinal);

        Assert.Equal("One[^1] two[^2].\n\n<!-- [^1]: first -->\n[^2]: second", referenced);
        Assert.Null(Footnotes.CleanUp(uncommented, referenced, FootnoteDeletionBehavior.Comment));
    }

    [Theory]
    [InlineData(FootnoteDeletionBehavior.Comment)]
    [InlineData(FootnoteDeletionBehavior.Delete)]
    [InlineData(FootnoteDeletionBehavior.Nothing)]
    public void CleanUp_DefinitionUncommentedBeforeAnother_TakesItsNumberBack(FootnoteDeletionBehavior behavior)
    {
        const string commented = "One two[^1].\n\n<!-- [^1]: first -->\n[^1]: second";
        const string uncommented = "One two[^1].\n\n[^1]: first\n[^1]: second";

        Assert.Equal("One two[^2].\n\n[^1]: first\n[^2]: second", CleanUp(uncommented, commented, behavior));
    }

    [Fact]
    public void CleanUp_ReferenceMovedPastAnother_KeepsDefinitionAndRenumbers()
    {
        const string before = "A[^1] B[^2] C.\n\n[^1]: a\n[^2]: b";
        const string after = "A B[^2] C[^1].\n\n[^1]: a\n[^2]: b";

        Assert.Equal("A B[^1] C[^2].\n\n[^1]: b\n[^2]: a", CleanUp(after, before, FootnoteDeletionBehavior.Comment));
    }

    [Fact]
    public void CleanUp_ReferenceMovedWithoutReordering_KeepsItsNumber()
    {
        const string before = "A[^1] B[^2].\n\n[^1]: a\n[^2]: b";
        const string after = "[^1]A B[^2].\n\n[^1]: a\n[^2]: b";

        Assert.Null(Footnotes.CleanUp(after, before, FootnoteDeletionBehavior.Comment));
    }

    [Fact]
    public void CleanUp_ReferenceUncommentedBesideLiveFootnote_BecomesItsOwnFootnote()
    {
        const string commented = "One<!--[^1]--> two[^1].\n\n[^1]: second";
        const string uncommented = "One[^1] two[^1].\n\n[^1]: second";

        Assert.Equal("One[^1] two[^2].\n\n[^2]: second", CleanUp(uncommented, commented, FootnoteDeletionBehavior.Nothing));
    }

    [Fact]
    public void CleanUp_UnreferencedDefinitionAfterOthers_NumberedLast()
    {
        const string text = "A[^7] B[^8]\n\n[^7]: a\n[^8]: b\n[^5]: spare";

        Assert.Equal("A[^1] B[^2]\n\n[^1]: a\n[^2]: b\n[^3]: spare", CleanUp(text, text, FootnoteDeletionBehavior.Nothing));
    }

    [Fact]
    public void CleanUp_TwoFootnotesSharingALabel_GetTheirOwnNumbers()
    {
        const string text = "A[^1] B[^2]\n\nC[^1] D[^2]\n\n[^1]: a\n[^1]: c\n[^2]: b\n[^2]: d";

        Assert.Equal(
            "A[^1] B[^2]\n\nC[^3] D[^4]\n\n[^1]: a\n[^2]: b\n[^3]: c\n[^4]: d",
            CleanUp(text, text, FootnoteDeletionBehavior.Nothing));
    }

    [Fact]
    public void Insert_BeforeCommentedFootnote_LeavesItInPlace()
    {
        var (text, _) = Insert("A B[^1]\n\n[^1]: b\n<!-- [^2]: a -->", 1);

        Assert.Equal("A[^1] B[^2]\n\n[^1]: \n<!-- [^2]: a -->\n[^2]: b", text);
    }
    [Fact]
    public void CleanUp_ReusedLabelReferenceDeleted_CommentsOnlyItsOwnDefinition()
    {
        const string before = "A[^1] C[^1]\n\n[^1]: a\n[^1]: c";
        const string after = "A C[^1]\n\n[^1]: a\n[^1]: c";

        Assert.Equal("A C[^1]\n\n<!-- [^1]: a -->\n[^1]: c", CleanUp(after, before, FootnoteDeletionBehavior.Comment));
    }

    [Fact]
    public void CleanUp_ReusedLabelDefinitionDeleted_DeletesOnlyItsOwnReference()
    {
        const string before = "A[^1] C[^1]\n\n[^1]: a\n[^1]: c";
        const string after = "A[^1] C[^1]\n\n[^1]: a\n";

        Assert.Equal("A[^1] C\n\n[^1]: a\n", CleanUp(after, before, FootnoteDeletionBehavior.Delete));
    }

    [Fact]
    public void CleanUp_ExtraReferencesSharingLastDefinition_KeepItWhileOneRemains()
    {
        const string before = "A[^1] B[^1] C[^1]\n\n[^1]: a";
        const string after = "A[^1] B C[^1]\n\n[^1]: a";

        Assert.Equal(after, CleanUp(after, before, FootnoteDeletionBehavior.Delete));
    }

    [Fact]
    public void CleanUp_EditInsideReference_TreatsItAsLost()
    {
        const string before = "A[^1]\n\n[^1]: a";
        const string after = "A[^ 1]\n\n[^1]: a";

        Assert.Equal("A[^ 1]\n\n", CleanUp(after, before, FootnoteDeletionBehavior.Delete));
    }

    [Fact]
    public void CleanUp_WholeFootnoteDeleted_LeavesOthersAlone()
    {
        const string before = "A[^1] B[^2]\n\n[^1]: a\n[^2]: b";
        const string after = "A B[^2]\n\n[^2]: b";

        Assert.Equal("A B[^1]\n\n[^1]: b", CleanUp(after, before, FootnoteDeletionBehavior.Comment));
    }

    [Fact]
    public void CleanUp_DefinitionEditedInSamePauseAsReferenceDeleted_StillCommentsIt()
    {
        const string before = "A[^1]\n\n[^1]: a";
        const string after = "A\n\n[^1]: ab";

        Assert.Equal("A\n\n<!-- [^1]: ab -->", CleanUp(after, before, FootnoteDeletionBehavior.Comment));
    }

    [Fact]
    public void ReferenceEndForDefinitionAt_ReusedLabel_ReturnsPairedReference()
    {
        const string text = "A[^1] B[^1]\n\n[^1]: a\n[^1]: b";

        Assert.Equal(text.IndexOf("B[^1]", StringComparison.Ordinal) + "B[^1]".Length, Footnotes.ReferenceEndForDefinitionAt(text, text.Length));
    }

    [Fact]
    public void ReferenceEndForDefinitionAt_OnDefinitionLine_ReturnsPositionAfterReference()
    {
        const string text = "A claim[^1] here.\n\n[^1]: The note.";

        Assert.Equal(11, Footnotes.ReferenceEndForDefinitionAt(text, text.Length));
    }

    [Fact]
    public void ReferenceEndForDefinitionAt_OnContinuationLine_FindsDefinition()
    {
        const string text = "A[^1] B[^2]\n\n[^1]: a\n[^2]: First line\n    second line";

        Assert.Equal(11, Footnotes.ReferenceEndForDefinitionAt(text, text.Length - 2));
    }

    [Fact]
    public void ReferenceEndForDefinitionAt_OutsideDefinition_ReturnsNull()
    {
        const string text = "A claim[^1] here.\n\n[^1]: The note.";

        Assert.Null(Footnotes.ReferenceEndForDefinitionAt(text, 3));
    }

    [Fact]
    public void ReferenceEndForDefinitionAt_DefinitionWithoutReference_ReturnsNull()
    {
        const string text = "No references.\n\n[^1]: Orphan.";

        Assert.Null(Footnotes.ReferenceEndForDefinitionAt(text, text.Length));
    }

    [Fact]
    public void ReferenceEndForDefinitionAt_ParagraphAfterBlankLine_ReturnsNull()
    {
        const string text = "A[^1]\n\n[^1]: Note.\n\nNew paragraph.";

        Assert.Null(Footnotes.ReferenceEndForDefinitionAt(text, text.Length));
    }
}
