using Markdig;
using Markdig.Parsers;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;

namespace Bugadillo.Core.Markdown;

public sealed class PageBreakBlock(BlockParser parser) : LeafBlock(parser);

public sealed class PageBreakParser : BlockParser
{
    public const string Marker = @"\\\";

    public PageBreakParser()
    {
        OpeningCharacters = ['\\'];
    }

    public override BlockState TryOpen(BlockProcessor processor)
    {
        if (processor.Indent > 0 || processor.Line.ToString() != Marker)
        {
            return BlockState.None;
        }

        processor.NewBlocks.Push(new PageBreakBlock(this)
        {
            Line = processor.LineIndex,
            Column = processor.Column,
            Span = new SourceSpan(processor.Start, processor.Line.End),
        });
        return BlockState.BreakDiscard;
    }
}

public sealed class PageBreakRenderer : HtmlObjectRenderer<PageBreakBlock>
{
    protected override void Write(HtmlRenderer renderer, PageBreakBlock block) =>
        renderer.EnsureLine().WriteLine("<div class=\"page-break\"></div>");
}

public sealed class PageBreakExtension : IMarkdownExtension
{
    public void Setup(MarkdownPipelineBuilder pipeline)
    {
        if (!pipeline.BlockParsers.Contains<PageBreakParser>())
        {
            pipeline.BlockParsers.Insert(0, new PageBreakParser());
        }
    }

    public void Setup(MarkdownPipeline pipeline, IMarkdownRenderer renderer)
    {
        if (renderer is HtmlRenderer htmlRenderer && !htmlRenderer.ObjectRenderers.Contains<PageBreakRenderer>())
        {
            htmlRenderer.ObjectRenderers.Add(new PageBreakRenderer());
        }
    }
}
