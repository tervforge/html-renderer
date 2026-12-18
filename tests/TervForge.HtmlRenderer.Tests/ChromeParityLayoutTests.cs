using AngleSharp;
using AngleSharp.Css;
using AngleSharp.Dom;

namespace TervForge.HtmlRenderer.Tests;

/// <summary>
/// Layout differences from Chrome found by rendering the same pages in both and comparing the
/// element boxes. Each test pins the box Chrome produces.
/// </summary>
public sealed class ChromeParityLayoutTests
{
    [Theory]
    [InlineData("text after")]
    [InlineData("<span id='after'>span after</span>")]
    [InlineData("<img id='after' style='display:inline-block;width:10px;height:10px'>")]
    public async Task BottomMargin_OfBlockBeforeInlineContent_IsKept(string inlineContent)
    {
        var document = await ParseAsync($"""
            <html><body style="margin:0">
              <div id="container"><p id="para" style="margin:0 0 16px; height:20px">para</p>{inlineContent}</div>
            </body></html>
            """);

        var para = document.GetElementById("para")!.GetBoundingClientRect();
        var container = document.GetElementById("container")!.GetBoundingClientRect();

        Assert.True(container.Height > 36d + 1d, $"container height {container.Height}");

        if (document.GetElementById("after") is { } after)
        {
            Assert.True(after.GetBoundingClientRect().Bottom > para.Bottom + 16d, $"inline content at {after.GetBoundingClientRect().Top}");
            Assert.True(after.GetBoundingClientRect().Top >= para.Bottom + 16d - 0.01d);
        }
    }

    [Fact]
    public async Task BottomMargin_BeforeInlineContent_CollapsesWithBlockNestedInIt()
    {
        var document = await ParseAsync("""
            <html><body style="margin:0">
              <div><p id="para" style="margin:0 0 16px; height:20px">para</p><span><div id="nested" style="margin-top:10px; height:5px"></div></span></div>
            </body></html>
            """);

        var para = document.GetElementById("para")!.GetBoundingClientRect();
        var nested = document.GetElementById("nested")!.GetBoundingClientRect();

        Assert.Equal(para.Bottom + 16d, nested.Top, 3);
    }

    [Fact]
    public async Task BottomMargin_CollapsesThroughEmptyInlineContent()
    {
        var document = await ParseAsync("""
            <html><body style="margin:0">
              <div><p id="first" style="margin:0 0 16px; height:20px"></p> <span></span> <p id="second" style="margin:8px 0; height:20px"></p></div>
            </body></html>
            """);

        var first = document.GetElementById("first")!.GetBoundingClientRect();
        var second = document.GetElementById("second")!.GetBoundingClientRect();

        Assert.Equal(first.Bottom + 16d, second.Top, 3);
    }

    [Theory]
    [InlineData("display:grid", 82d)]
    [InlineData("display:grid; grid-template-columns:1fr 2fr", 164d)]
    public async Task GridItem_ThatIsItselfAGrid_IsStretchedToItsRow(string innerStyle, double cellHeight)
    {
        var document = await ParseAsync($"""
            <html><body style="margin:0">
              <div style="display:grid; grid-template-rows:24px 1fr; gap:12px; width:200px; height:200px">
                <div></div>
                <div id="inner" style="{innerStyle}"><div id="cell"></div><div></div></div>
              </div>
            </body></html>
            """);

        var inner = document.GetElementById("inner")!.GetBoundingClientRect();
        var cell = document.GetElementById("cell")!.GetBoundingClientRect();

        Assert.Equal(36d, inner.Top, 3);
        Assert.Equal(164d, inner.Height, 3);
        Assert.Equal(cellHeight, cell.Height, 3);
    }

    [Fact]
    public async Task FlexItem_ThatIsAGrid_SharesItsStretchedHeightAmongFrRows()
    {
        var document = await ParseAsync("""
            <html><body style="margin:0">
              <div style="display:flex; height:100px">
                <div id="inner" style="display:grid; grid-template-rows:1fr 3fr; width:50px"><div id="top"></div><div id="bottom"></div></div>
              </div>
            </body></html>
            """);

        Assert.Equal(25d, document.GetElementById("top")!.GetBoundingClientRect().Height, 3);
        Assert.Equal(75d, document.GetElementById("bottom")!.GetBoundingClientRect().Height, 3);
    }

    [Theory]
    [InlineData("", 230d, 175d, 145d)]
    [InlineData("justify-content:space-between", 230d, 102.5d, 0d)]
    [InlineData("justify-content:flex-end", 85d, 30d, 0d)]
    public async Task RowReverse_PlacesTheFirstItemAtTheEnd(string justify, double first, double second, double third)
    {
        var document = await ParseAsync($"""
            <html><body style="margin:0">
              <div style="display:flex; flex-direction:row-reverse; width:300px; {justify}">
                <i id="first" style="display:block; width:50px; height:10px; margin-left:5px; margin-right:20px"></i>
                <i id="second" style="display:block; width:50px; height:10px"></i>
                <i id="third" style="display:block; width:30px; height:10px"></i>
              </div>
            </body></html>
            """);

        Assert.Equal(first, document.GetElementById("first")!.GetBoundingClientRect().Left, 3);
        Assert.Equal(second, document.GetElementById("second")!.GetBoundingClientRect().Left, 3);
        Assert.Equal(third, document.GetElementById("third")!.GetBoundingClientRect().Left, 3);
    }

    [Fact]
    public async Task RowReverse_WithWrap_ReversesEachLine()
    {
        var document = await ParseAsync("""
            <html><body style="margin:0">
              <div style="display:flex; flex-direction:row-reverse; flex-wrap:wrap; width:120px">
                <i id="a" style="display:block; width:50px; height:10px"></i>
                <i id="b" style="display:block; width:50px; height:10px"></i>
                <i id="c" style="display:block; width:50px; height:10px"></i>
              </div>
            </body></html>
            """);

        var a = document.GetElementById("a")!.GetBoundingClientRect();
        var b = document.GetElementById("b")!.GetBoundingClientRect();
        var c = document.GetElementById("c")!.GetBoundingClientRect();

        Assert.Equal((70d, 0d), (a.Left, a.Top));
        Assert.Equal((20d, 0d), (b.Left, b.Top));
        Assert.Equal((70d, 10d), (c.Left, c.Top));
    }

    [Fact]
    public async Task ColumnReverse_PlacesTheFirstItemAtTheBottom()
    {
        var document = await ParseAsync("""
            <html><body style="margin:0">
              <div style="display:flex; flex-direction:column-reverse; height:100px">
                <i id="a" style="display:block; height:20px"></i>
                <i id="b" style="display:block; height:30px; margin-top:4px"></i>
              </div>
            </body></html>
            """);

        Assert.Equal(80d, document.GetElementById("a")!.GetBoundingClientRect().Top, 3);
        Assert.Equal(50d, document.GetElementById("b")!.GetBoundingClientRect().Top, 3);
    }

    private static async Task<IDocument> ParseAsync(string html)
    {
        var context = BrowsingContext.New(Configuration.Default
            .WithCss()
            .WithRenderDevice(new DefaultRenderDevice
            {
                ViewPortWidth = 400,
                ViewPortHeight = 400,
                DeviceWidth = 400,
                DeviceHeight = 400,
                FontSize = 16,
            }));

        return await context.OpenAsync(request => request.Content(html));
    }
}
