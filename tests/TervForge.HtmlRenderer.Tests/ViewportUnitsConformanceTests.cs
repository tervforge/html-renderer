using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;

namespace TervForge.HtmlRenderer.Tests;

public sealed class ViewportUnitsConformanceTests
{
    [Theory]
    [InlineData(800, 600, 200, 300)]
    [InlineData(320, 240, 80, 120)]
    public async Task ViewportUnits_ResolveAgainstControlledViewport(int viewportWidth, int viewportHeight, int expectedWidth, int expectedHeight)
    {
        var document = await ParseAsync($$"""
            <html><body style="margin:0">
              <div id="box" style="width:25vw; height:50vh"></div>
            </body></html>
            """, viewportWidth, viewportHeight);

        var rect = document.GetElementById("box")!.GetBoundingClientRect();

        Assert.Equal(expectedWidth, rect.Width, 3);
        Assert.Equal(expectedHeight, rect.Height, 3);
    }

    [Theory]
    [InlineData(800, 600, 500, 180)]
    [InlineData(320, 240, 256, 180)]
    public async Task MinAndMaxViewportUnits_SelectTheConstrainedGeometry(int viewportWidth, int viewportHeight, int expectedWidth, int expectedHeight)
    {
        var document = await ParseAsync("""
            <html><body style="margin:0">
              <div id="box" style="width:min(80vw, 500px); height:max(20vh, 180px)"></div>
            </body></html>
            """, viewportWidth, viewportHeight);

        var rect = document.GetElementById("box")!.GetBoundingClientRect();

        Assert.Equal(expectedWidth, rect.Width, 3);
        Assert.Equal(expectedHeight, rect.Height, 3);
    }

    [Fact]
    public async Task VminAndVmax_UseTheSmallerAndLargerViewportDimensions()
    {
        var document = await ParseAsync("""
            <html><body style="margin:0">
              <div id="box" style="width:10vmin; height:10vmax"></div>
            </body></html>
            """, viewportWidth: 320, viewportHeight: 240);

        var rect = document.GetElementById("box")!.GetBoundingClientRect();

        Assert.Equal(24, rect.Width, 3);
        Assert.Equal(32, rect.Height, 3);
    }

    private static async Task<IDocument> ParseAsync(string html, int viewportWidth, int viewportHeight)
    {
        var device = new DefaultRenderDevice
        {
            ViewPortWidth = viewportWidth,
            ViewPortHeight = viewportHeight,
            DeviceWidth = viewportWidth,
            DeviceHeight = viewportHeight,
            FontSize = 16,
        };
        var context = BrowsingContext.New(Configuration.Default
            .WithCss()
            .WithRenderDevice(device));

        return await context.OpenAsync(request => request.Content(html));
    }
}
