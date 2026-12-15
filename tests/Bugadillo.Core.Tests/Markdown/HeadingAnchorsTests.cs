using Bugadillo.Core.Markdown;

namespace Bugadillo.Core.Tests.Markdown;

public sealed class HeadingAnchorsTests
{
    private const string Note = "---\ntitle: x\n---\n# Intro\n\nText.\n\n## Part Two: Details!\n\n## Intro\n";

    [Fact]
    public void FindsAHeading_ByThePreviewsIdentifier()
    {
        var anchor = HeadingAnchors.Find(Note, "part-two-details");

        Assert.Equal(new HeadingAnchor(Note.IndexOf("## Part", StringComparison.Ordinal), "part-two-details"), anchor);
    }

    [Fact]
    public void RepeatedHeadings_AreNumbered_AndCaseIsIgnored()
    {
        Assert.Equal(Note.IndexOf("# Intro", StringComparison.Ordinal), HeadingAnchors.Find(Note, "INTRO")!.Position);
        Assert.Equal(Note.LastIndexOf("## Intro", StringComparison.Ordinal), HeadingAnchors.Find(Note, "intro-1")!.Position);
    }

    [Fact]
    public void AMissingHeading_IsNull()
    {
        Assert.Null(HeadingAnchors.Find(Note, "nowhere"));
    }
}
