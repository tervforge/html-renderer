using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer.Tests;

/// <summary>
/// An atomic inline is measured once per layout (see HtmlRenderer.MeasureAtomicInline): the trial
/// layout of an inline-block lays out the inline-blocks in it, which used to measure theirs again,
/// so every level of nesting doubled the work.
/// </summary>
public sealed class NestedAtomicInlineTests
{
    [Fact]
    public async Task NestedInlineBlocksAreMeasuredOncePerLevel()
    {
        const int depth = 16;
        var open = string.Concat(Enumerable.Repeat("<div style='display: inline-block; border: 1px solid'>", depth));
        var close = string.Concat(Enumerable.Repeat("</div>", depth));
        var (document, harness) = await ParseAsync($"<body>{open}<span id='inner'>hello world</span>{close}</body>");

        var frame = harness.PrepareFrame();

        // one trial per level, where it took 2^16 before
        Assert.Equal(depth, frame.Metrics.TrialLayouts);

        // each level adds its border on both sides around the text
        var inner = document.GetElementById("inner")!.GetBoundingClientRect();
        var outer = document.Body!.FirstElementChild!.GetBoundingClientRect();
        Assert.Equal(inner.Width + 2 * depth, outer.Width, 3);
    }

    [Fact]
    public async Task TheTextAroundAnInlineGridSitsOnTheBaselineOfItsText()
    {
        // The grid measures its anonymous item's height by laying it out, whose lines must not
        // count as the grid's: its first baseline is that of the item as placed, below the border.
        var (_, harness) = await ParseAsync(
            "<body><p>x <span style='display: inline-block'><span style='display: inline-grid; border: 3px solid'>alpha beta</span></span> y</p></body>");

        var texts = harness.PrepareFrame().DisplayList.Commands.OfType<DrawTextCommand>().ToList();

        var grid = texts.Single(text => text.Text == "alpha beta");
        Assert.Equal(grid.Y, texts.Single(text => text.Text == "x").Y, 0.01f);
        Assert.Equal(grid.Y, texts.Single(text => text.Text == "y").Y, 0.01f);
    }

    private static async Task<(IDocument Document, IDomHarness Harness)> ParseAsync(string html)
    {
        var context = BrowsingContext.New(Configuration.Default
            .WithCss()
            .WithRenderDevice(new DefaultRenderDevice
            {
                ViewPortWidth = 800,
                ViewPortHeight = 600,
                DeviceWidth = 800,
                DeviceHeight = 600,
                FontSize = 16,
            }));
        var document = await context.OpenAsync(request => request.Content(html));
        return (document, context.GetDomHarness());
    }
}
