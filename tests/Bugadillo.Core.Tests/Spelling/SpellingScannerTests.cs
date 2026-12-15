using Bugadillo.Core.Spelling;

namespace Bugadillo.Core.Tests.Spelling;

public sealed class SpellingScannerTests
{
    private static IEnumerable<string> Words(string text, SpellingOptions? options = null) =>
        SpellingScanner.Words(text, options ?? SpellingOptions.Default).Select(word => word.Text);

    [Fact]
    public void Words_KeepTheirPositions_AndInnerApostrophes()
    {
        var words = SpellingScanner.Words("Don’t stop — it's 'quoted' re-use.", SpellingOptions.Default);

        Assert.Equal(["Don’t", "stop", "it's", "quoted", "re", "use"], words.Select(word => word.Text));
        Assert.Equal(new(0, 5), words[0].Range);
        Assert.Equal(new(30, 33), words[^1].Range);
    }

    [Fact]
    public void ALeadingApostrophe_IsNotedButNotPartOfTheWord()
    {
        var words = SpellingScanner.Words("'Tis ’twas don't 'quoted'", SpellingOptions.Default);

        Assert.Equal(
            [("Tis", true), ("twas", true), ("don't", false), ("quoted", true)],
            words.Select(word => (word.Text, word.HasLeadingApostrophe)));
        Assert.Equal(new(1, 4), words[0].Range);
    }

    [Fact]
    public void Code_IsSkipped()
    {
        const string text = "Prose `inlyne` here.\n\n```\nfensed codde\n```\n\n    indentted code\n";

        Assert.Equal(["Prose", "here"], Words(text));
    }

    [Fact]
    public void LinkTargetsTitlesAndLabels_AreSkipped_ButTheirTextIsChecked()
    {
        const string text = "[Linc text](docs/pagge.md \"Titel\") ![Alt wurds](imgs/pik.png) [Ref][labbel] [Colapsed][] [Shortcutt] <https://exampel.com>\n\n[labbel]: https://definitionn.com\n[colapsed]: https://a.com\n[shortcutt]: https://b.com";

        Assert.Equal(["Linc", "text", "Alt", "wurds", "Ref", "Colapsed", "Shortcutt"], Words(text));
    }

    [Fact]
    public void HtmlTagsAndFootnoteLabels_AreSkipped_ButTheTextBetweenTagsIsChecked()
    {
        const string text = "<span class=\"klass\">Inner wurd</span> note[^footnoot]\n\n[^footnoot]: Definition texxt";

        Assert.Equal(["Inner", "wurd", "note", "Definition", "texxt"], Words(text));
    }

    [Fact]
    public void Numbers_AreAlwaysSkipped_AndWordsWithDigitsByDefault()
    {
        Assert.Equal(["Version", "and"], Words("Version 2026 v2 and 3rd"));
        Assert.Equal(["Version", "v2", "and", "3rd"], Words("Version 2026 v2 and 3rd", SpellingOptions.Default with { SkipWordsWithDigits = false }));
    }

    [Fact]
    public void AllCaps_AreCheckedUnlessSkipped()
    {
        Assert.Equal(["NASA", "said", "A"], Words("NASA said A"));
        Assert.Equal(["said", "A"], Words("NASA said A", SpellingOptions.Default with { SkipAllCaps = true }));
    }

    [Fact]
    public void Comments_AreCheckedUnlessSkipped()
    {
        const string text = "Before <!-- hiddenn note --> after\n\n<!--\nblock commment\n-->";

        Assert.Equal(["Before", "hiddenn", "note", "after", "block", "commment"], Words(text));
        Assert.Equal(["Before", "after"], Words(text, SpellingOptions.Default with { SkipComments = true }));
    }

    [Fact]
    public void FrontMatter_IsCheckedUnlessSkipped()
    {
        const string text = "---\ntitel: Sumthing\n---\nBody";

        Assert.Equal(["titel", "Sumthing", "Body"], Words(text));
        Assert.Equal(["Body"], Words(text, SpellingOptions.Default with { SkipFrontMatter = true }));
    }

    [Fact]
    public void Addresses_AreCheckedUnlessSkipped()
    {
        const string text = "See https://exampel.com/pagge or www.sitte.org or mee@exampel.com now";

        Assert.Equal(["See", "or", "or", "now"], Words(text, SpellingOptions.Default with { SkipAddresses = true }));
        Assert.Contains("exampel", Words(text));
    }

    [Fact]
    public void MarkdownInsideMarkdownHtmlBlocks_IsParsed_WithPositionsInTheNote()
    {
        const string text = "<div markdown=\"1\">\n\nSee [linc](targget.md) `codde`\n\n</div>";

        var words = SpellingScanner.Words(text, SpellingOptions.Default);

        Assert.Equal(["See", "linc"], words.Select(word => word.Text));
        Assert.Equal("linc", text[words[1].Range.Start..words[1].Range.End]);
    }
}
