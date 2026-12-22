using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;

namespace TervForge.HtmlRenderer.Tests;

public sealed class FlexWrapGeometryTests
{
    [Fact]
    public async Task RowWrap_WithFixedItemsAndGaps_PlacesItemsOnExpectedLines()
    {
        var document = await ParseAsync("""
            <html><body style="margin:0">
              <div id="container" style="display:flex; flex-wrap:wrap; width:100px; gap:10px 5px; align-items:flex-start">
                <div id="first" style="flex:0 0 40px; height:20px"></div>
                <div id="second" style="flex:0 0 40px; height:20px"></div>
                <div id="third" style="flex:0 0 40px; height:20px"></div>
              </div>
            </body></html>
            """);

        var first = document.GetElementById("first")!.GetBoundingClientRect();
        var second = document.GetElementById("second")!.GetBoundingClientRect();
        var third = document.GetElementById("third")!.GetBoundingClientRect();

        Assert.Equal(0d, first.Left, 3);
        Assert.Equal(0d, first.Top, 3);
        Assert.Equal(45d, second.Left, 3);
        Assert.Equal(0d, second.Top, 3);
        Assert.Equal(0d, third.Left, 3);
        Assert.Equal(30d, third.Top, 3);
    }

    [Fact]
    public async Task ColumnWrap_WithRowAndColumnGaps_PlacesWrappedItemsOnExpectedCrossAxis()
    {
        var document = await ParseAsync("""
            <html><body style="margin:0">
              <div id="container" style="display:flex; flex-direction:column; flex-wrap:wrap; width:60px; height:45px; gap:5px 7px; align-items:flex-start; align-content:flex-start">
                <div id="first" style="flex:0 0 20px; width:20px"></div>
                <div id="second" style="flex:0 0 20px; width:20px"></div>
                <div id="third" style="flex:0 0 20px; width:20px"></div>
              </div>
            </body></html>
            """);

        var first = document.GetElementById("first")!.GetBoundingClientRect();
        var second = document.GetElementById("second")!.GetBoundingClientRect();
        var third = document.GetElementById("third")!.GetBoundingClientRect();

        Assert.Equal(0d, first.Left, 3);
        Assert.Equal(0d, first.Top, 3);
        Assert.Equal(0d, second.Left, 3);
        Assert.Equal(25d, second.Top, 3);
        Assert.Equal(27d, third.Left, 3);
        Assert.Equal(0d, third.Top, 3);
    }

    [Fact]
    public async Task WrappedRows_WithDefiniteCrossSizeAndAlignContentSpaceBetween_DistributeLines()
    {
        var document = await ParseAsync("""
            <html><body style="margin:0">
              <div id="container" style="display:flex; flex-wrap:wrap; width:100px; height:100px; gap:10px 5px; align-content:space-between; align-items:flex-start">
                <div id="first" style="flex:0 0 40px; height:20px"></div>
                <div id="second" style="flex:0 0 40px; height:20px"></div>
                <div id="third" style="flex:0 0 40px; height:20px"></div>
                <div id="fourth" style="flex:0 0 40px; height:20px"></div>
              </div>
            </body></html>
            """);

        var first = document.GetElementById("first")!.GetBoundingClientRect();
        var third = document.GetElementById("third")!.GetBoundingClientRect();

        Assert.Equal(0d, first.Top, 3);
        Assert.Equal(80d, third.Top, 3);
    }

    [Fact]
    public async Task WrappedItems_WithMinimumInlineAndBlockSizes_PreserveThoseMinimums()
    {
        var document = await ParseAsync("""
            <html><body style="margin:0">
              <div id="container" style="display:flex; flex-wrap:wrap; width:50px; align-items:flex-start">
                <div id="minimum" style="width:10px; min-width:30px; height:10px; min-height:25px"></div>
                <div id="wrapped" style="width:30px; height:10px"></div>
              </div>
            </body></html>
            """);

        var minimum = document.GetElementById("minimum")!.GetBoundingClientRect();
        var wrapped = document.GetElementById("wrapped")!.GetBoundingClientRect();

        Assert.Equal(30d, minimum.Width, 3);
        Assert.Equal(25d, minimum.Height, 3);
        Assert.Equal(0d, wrapped.Left, 3);
        Assert.Equal(25d, wrapped.Top, 3);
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
