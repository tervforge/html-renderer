using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;

namespace TervForge.HtmlRenderer.Tests;

/// <summary>
/// What a layout keeps for the next measurements (the captures of height-only trial layouts, the
/// widths of the spaces between two characters in a text style) changes nothing a page shows: a
/// page laid out after others, or after a style change, looks as it does laid out on its own.
/// </summary>
public sealed class LayoutCacheReuseTests
{
    private const string NestedFlex = """
        <html><head><style>
          body { margin: 0; font-family: sans-serif; font-size: 14px; }
          .cards { display: flex; flex-wrap: wrap; gap: 6px; }
          .card { width: 120px; border: 1px solid black; padding: 3px; }
          .row { display: flex; gap: 4px; }
          .row span { flex: 1; background: rgb(220, 230, 250); }
          .big { font-size: 22px; word-spacing: 3px; }
        </style></head><body>
          <div class="cards">
            <div class="card"><div class="row"><span>alpha beta</span><span>gamma</span></div><p>One two three four five six.</p></div>
            <div class="card"><div class="row"><span>delta</span></div><p id="text">Seven eight nine ten eleven twelve thirteen.</p></div>
            <div class="card"><p>Fourteen <b>fifteen</b> sixteen <i>seventeen</i> eighteen.</p></div>
          </div>
          <p>After the cards, a paragraph of words that wraps over the lines of the page.</p>
        </body></html>
        """;

    private const string OtherPage = """
        <html><head><style>
          body { margin: 0; font-family: serif; font-size: 18px; }
          .grid { display: flex; flex-direction: column; }
          .grid div { display: flex; }
          .grid span { width: 70px; border: 2px solid red; }
        </style></head><body>
          <div class="grid"><div><span>Other words here</span><span>and there</span></div><div><span>more text to lay out</span></div></div>
        </body></html>
        """;

    [Fact]
    public async Task APageLaidOutAfterAnotherLooksAsOnItsOwn()
    {
        var alone = await RasterizeAsync(NestedFlex);

        await RasterizeAsync(OtherPage);
        await RasterizeAsync(NestedFlex.Replace("font-size: 14px", "font-size: 17px"));
        var afterOthers = await RasterizeAsync(NestedFlex);

        Assert.True(alone.SequenceEqual(afterOthers));
    }

    [Fact]
    public async Task TextInAStyleSetLaterLooksAsInThatStyleFromTheStart()
    {
        var (document, harness) = await ParseAsync(NestedFlex);
        harness.PrepareFrame();

        document.GetElementById("text")!.ClassName = "big";
        var changed = harness.PrepareFrame().Rasterize().Data;

        var fromTheStart = await RasterizeAsync(NestedFlex.Replace("<p id=\"text\">", "<p id=\"text\" class=\"big\">"));
        Assert.True(fromTheStart.SequenceEqual(changed));
    }

    private static async Task<byte[]> RasterizeAsync(string html)
    {
        var (_, harness) = await ParseAsync(html);
        return harness.PrepareFrame().Rasterize().Data.ToArray();
    }

    private static async Task<(IDocument Document, IDomHarness Harness)> ParseAsync(string html)
    {
        var context = BrowsingContext.New(Configuration.Default
            .WithCss()
            .WithRenderDevice(new DefaultRenderDevice
            {
                ViewPortWidth = 400,
                ViewPortHeight = 500,
                DeviceWidth = 400,
                DeviceHeight = 500,
                FontSize = 16,
            }));
        var document = await context.OpenAsync(request => request.Content(html));
        return (document, context.GetDomHarness());
    }
}
