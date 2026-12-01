using Bugadillo.Core.Markdown;
using Markdig;
using Markdig.Renderers;

namespace Bugadillo.Core.Tests.Markdown;

public sealed class PageBreakExtensionTests
{
    [Fact]
    public void Setup_CalledTwice_RegistersParserAndRendererOnce()
    {
        var extension = new PageBreakExtension();
        var builder = new MarkdownPipelineBuilder();
        var renderer = new HtmlRenderer(new StringWriter());

        extension.Setup(builder);
        extension.Setup(builder);
        var pipeline = builder.Build();
        extension.Setup(pipeline, renderer);
        extension.Setup(pipeline, renderer);

        Assert.Single(builder.BlockParsers.OfType<PageBreakParser>());
        Assert.Single(renderer.ObjectRenderers.OfType<PageBreakRenderer>());
    }

    [Fact]
    public void Setup_WithNonHtmlRenderer_AddsNoRenderer()
    {
        var renderer = new Markdig.Renderers.Normalize.NormalizeRenderer(new StringWriter());

        new PageBreakExtension().Setup(new MarkdownPipelineBuilder().Build(), renderer);

        Assert.Empty(renderer.ObjectRenderers.OfType<PageBreakRenderer>());
    }
}
