using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;

namespace TervForge.HtmlRenderer.Tests;

public sealed class GridAutoPlacementConformanceTests
{
    [Fact]
    public async Task ExplicitAndAutoItems_WithImplicitTracks_UseExpectedCellGeometry()
    {
        var document = await ParseAsync("""
            <html><body style="margin:0">
              <div id="grid" style="display:grid; width:200px; grid-template-columns:30px 40px; grid-template-rows:20px; grid-auto-columns:25px; grid-auto-rows:15px; column-gap:5px; row-gap:5px; justify-content:start; align-content:start">
                <div id="auto-first"></div>
                <div id="explicit" style="grid-column:2; grid-row:1"></div>
                <div id="implicit" style="grid-column:4; grid-row:3"></div>
              </div>
            </body></html>
            """);

        AssertRect(document, "auto-first", left: 0, top: 0, width: 30, height: 20);
        AssertRect(document, "explicit", left: 35, top: 0, width: 40, height: 20);
        AssertRect(document, "implicit", left: 110, top: 45, width: 25, height: 15);
    }

    [Theory]
    [InlineData("sparse", 25)]
    [InlineData("dense", 0)]
    public async Task AutoFlow_WithAPlacementHole_UsesSparseOrDenseCursor(string flow, double expectedSmallTop)
    {
        var document = await ParseAsync($"""
            <html><body style="margin:0">
              <div id="grid" style="display:grid; grid-template-columns:20px 20px 20px; grid-template-rows:20px 20px; grid-auto-flow:{flow}; column-gap:5px; row-gap:5px; align-content:start">
                <div id="fixed" style="grid-column:2; grid-row:1"></div>
                <div id="wide" style="grid-column:span 2"></div>
                <div id="small"></div>
              </div>
            </body></html>
            """);

        AssertRect(document, "fixed", left: 25, top: 0, width: 20, height: 20);
        AssertRect(document, "wide", left: 0, top: 25, width: 45, height: 20);
        AssertRect(document, "small", left: flow == "dense" ? 0 : 50, top: expectedSmallTop, width: 20, height: 20);
    }

    [Fact]
    public async Task ExplicitSpan_WithAutoItems_CoversTheExpectedCellsWithoutChangingTrackSizing()
    {
        var document = await ParseAsync("""
            <html><body style="margin:0">
              <div id="grid" style="display:grid; grid-template-columns:30px 40px 25px; grid-template-rows:18px 22px; column-gap:5px; row-gap:5px; align-content:start">
                <div id="span" style="grid-column:1 / span 2; grid-row:1"></div>
                <div id="auto-first"></div>
                <div id="auto-second"></div>
              </div>
            </body></html>
            """);

        AssertRect(document, "span", left: 0, top: 0, width: 75, height: 18);
        AssertRect(document, "auto-first", left: 80, top: 0, width: 25, height: 18);
        AssertRect(document, "auto-second", left: 0, top: 23, width: 30, height: 22);
    }

    private static void AssertRect(IDocument document, string id, double left, double top, double width, double height)
    {
        var rect = document.GetElementById(id)!.GetBoundingClientRect();
        Assert.Equal(left, rect.Left, 3);
        Assert.Equal(top, rect.Top, 3);
        Assert.Equal(width, rect.Width, 3);
        Assert.Equal(height, rect.Height, 3);
    }

    private static async Task<IDocument> ParseAsync(string html)
    {
        var context = BrowsingContext.New(Configuration.Default
            .WithCss()
            .WithRenderDevice(new DefaultRenderDevice
            {
                ViewPortWidth = 200,
                ViewPortHeight = 200,
                DeviceWidth = 200,
                DeviceHeight = 200,
                FontSize = 16,
            }));

        return await context.OpenAsync(request => request.Content(html));
    }
}
