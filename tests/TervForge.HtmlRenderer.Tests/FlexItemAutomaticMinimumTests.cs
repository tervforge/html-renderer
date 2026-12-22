using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;

namespace TervForge.HtmlRenderer.Tests;

/// <summary>
/// An item of a row with a definite width measures its content for its automatic minimum width
/// only when its line has to shrink (see HtmlRenderer.ResolveDeferredFlexMinimums): it does not
/// shrink below the smaller of its width and its min-content width either way.
/// </summary>
public sealed class FlexItemAutomaticMinimumTests
{
    private const string Word = "Unbreakablewordthatislong";

    private static string Page(string rowStyle, string itemStyle = "") => $$"""
        <html>
          <head>
            <style>
              html, body { margin: 0; font-family: sans-serif; font-size: 14px; }
              .row { display: flex; {{rowStyle}} }
              .row > div { width: 200px; border: 1px solid black; padding: 2px; {{itemStyle}} }
              #word { white-space: nowrap; }
            </style>
          </head>
          <body>
            <div id="row" class="row">
              <div id="a">Some words that wrap</div>
              <div id="b">{{Word}}</div>
              <div id="c">More words</div>
            </div>
            <span id="word">{{Word}}</span>
          </body>
        </html>
        """;

    [Fact]
    public async Task AShrunkItemStopsAtItsMinContentWidth()
    {
        var document = await RenderAsync(Page("width: 300px"));

        var word = document.GetElementById("word")!.GetBoundingClientRect().Width;
        var b = document.GetElementById("b")!.GetBoundingClientRect().Width;
        var a = document.GetElementById("a")!.GetBoundingClientRect().Width;

        // the word does not fit a third of the row, so its item keeps it (with its border and padding)
        Assert.True(word > 94f, $"{word}");
        Assert.Equal(word + 6f, b, 0.5f);
        Assert.True(a < b, $"{a} {b}");
    }

    [Fact]
    public async Task ItemsOfLinesThatFitKeepTheirWidth()
    {
        var document = await RenderAsync(Page("flex-wrap: wrap; width: 450px"));

        foreach (var id in new[] { "a", "b", "c" })
        {
            Assert.Equal(206f, document.GetElementById(id)!.GetBoundingClientRect().Width, 0.01f);
        }
    }

    [Fact]
    public async Task AScrollContainerShrinksBelowItsContent()
    {
        var document = await RenderAsync(Page("width: 300px", "overflow: hidden"));

        Assert.Equal(100f, document.GetElementById("b")!.GetBoundingClientRect().Width, 0.5f);
    }

    [Fact]
    public async Task AnItemNarrowerThanItsContentKeepsItsWidthAsItsMinimum()
    {
        var document = await RenderAsync(Page("width: 120px", "width: 30px"));

        // the automatic minimum is the smaller of the width and the min-content width
        foreach (var id in new[] { "a", "b", "c" })
        {
            Assert.Equal(36f, document.GetElementById(id)!.GetBoundingClientRect().Width, 0.01f);
        }
    }

    private static async Task<IDocument> RenderAsync(string html)
    {
        var context = BrowsingContext.New(Configuration.Default
            .WithCss()
            .WithRenderDevice(new DefaultRenderDevice
            {
                ViewPortWidth = 600,
                ViewPortHeight = 400,
                DeviceWidth = 600,
                DeviceHeight = 400,
                FontSize = 16,
            }));
        var document = await context.OpenAsync(request => request.Content(html));
        context.GetDomHarness().PrepareFrame();
        return document;
    }
}
