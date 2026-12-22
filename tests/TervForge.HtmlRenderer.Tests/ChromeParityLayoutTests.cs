using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.Rendering;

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

    // MkDocs Material's header title: the page title under the site name, both at their static position
    [Theory]
    [InlineData("display:flex")]
    [InlineData("display:flex; z-index:-1")]
    [InlineData("display:flex; opacity:0")]
    public async Task AbsolutelyPositionedFlexContainer_LeavesTheStaticPositionOfItsSiblings(string style)
    {
        var document = await ParseAsync($"""
            <html><body style="margin:0">
              <div style="position:relative; height:48px; line-height:48px"><div id="first" style="position:absolute; left:100px; {style}">Tour</div><div id="second" style="position:absolute">Invoklet</div></div>
              <p id="after" style="margin:0; height:10px"></p>
            </body></html>
            """);

        Assert.Equal(0d, document.GetElementById("first")!.GetBoundingClientRect().Top, 3);
        Assert.Equal(0d, document.GetElementById("second")!.GetBoundingClientRect().Top, 3);
        Assert.Equal(48d, document.GetElementById("after")!.GetBoundingClientRect().Top, 3);
    }

    // MkDocs Material's search field: an input of `height: 100%` in a form of a fixed height
    [Fact]
    public async Task InlineBlock_WithPercentageHeight_SitsOnItsLineAtItsUsedHeight()
    {
        var document = await ParseAsync("""
            <!doctype html><html><body style="margin:0; font:10px sans-serif">
              <form id="form" style="height:36px; border:1px solid; box-sizing:border-box"><input id="input" style="height:100%; font-size:16px; border:0; padding:0 10px; box-sizing:border-box" placeholder="Search"></form>
            </body></html>
            """);

        var input = document.GetElementById("input")!.GetBoundingClientRect();

        Assert.Equal(34d, input.Height, 3);
        Assert.Equal(1d, input.Top, 3);
    }

    // an absolutely positioned box at its static position is offset by its margins, like one placed by offsets
    [Theory]
    // block-level, after a block
    [InlineData("<div style=\"height:10px\"></div>", "", false, 15d)]
    // inline-level, on the line after the text
    [InlineData("text ", "", true, 5d)]
    // block-level, below the line before it
    [InlineData("text ", "display:block", false, 25d)]
    public async Task AbsolutelyPositionedBox_AtItsStaticPosition_IsOffsetByItsMargins(string before, string display, bool onTheLine, double top)
    {
        var document = await ParseAsync($"""
            <html><body style="margin:0; font:16px/20px sans-serif">
              <div style="width:300px">{before}<span id="mark"></span><span id="abs" style="position:absolute; {display}; margin:5px 0 0 7px; width:20px; height:10px"></span>x</div>
            </body></html>
            """);

        var staticLeft = onTheLine ? document.GetElementById("mark")!.GetBoundingClientRect().Left : 0d;
        var abs = document.GetElementById("abs")!.GetBoundingClientRect();

        Assert.Equal(staticLeft + 7d, abs.Left, 1);
        Assert.Equal(top, abs.Top, 1);
    }

    // a negative z-index changes where a box paints (below the in-flow content), never where it is
    [Fact]
    public async Task NegativeZIndex_InFlowBlock_KeepsItsPlaceAndPaintsBelowTheFlow()
    {
        var document = await ParseAsync("""
            <html><body style="margin:0">
              <div style="position:relative">
                <p id="first" style="margin:0; height:20px; background:#ff0000"></p>
                <div id="negative" style="position:relative; z-index:-1; top:-10px; height:20px; background:#0000ff"></div>
                <p id="last" style="margin:0; height:20px; background:#00ff00"></p>
              </div>
            </body></html>
            """);

        Assert.Equal(0d, document.GetElementById("first")!.GetBoundingClientRect().Top, 3);
        Assert.Equal(10d, document.GetElementById("negative")!.GetBoundingClientRect().Top, 3);
        Assert.Equal(40d, document.GetElementById("last")!.GetBoundingClientRect().Top, 3);
        AssertPaintedBefore(document, new RenderColor(0, 0, 255), new RenderColor(255, 0, 0), new RenderColor(0, 255, 0));
    }

    [Fact]
    public async Task NegativeZIndex_FlexItem_KeepsItsPlaceInTheRowAndPaintsBelowItsSiblings()
    {
        var document = await ParseAsync("""
            <html><body style="margin:0">
              <div style="display:flex">
                <div id="first" style="width:50px; height:20px; background:#ff0000"></div>
                <div id="negative" style="width:50px; height:20px; margin-left:-10px; position:relative; z-index:-1; background:#0000ff"></div>
                <div id="last" style="width:50px; height:20px; background:#00ff00"></div>
              </div>
            </body></html>
            """);

        Assert.Equal(0d, document.GetElementById("first")!.GetBoundingClientRect().Left, 3);
        Assert.Equal(40d, document.GetElementById("negative")!.GetBoundingClientRect().Left, 3);
        Assert.Equal(90d, document.GetElementById("last")!.GetBoundingClientRect().Left, 3);
        AssertPaintedBefore(document, new RenderColor(0, 0, 255), new RenderColor(255, 0, 0), new RenderColor(0, 255, 0));
    }

    [Theory]
    [InlineData("")]
    [InlineData("z-index:-1")]
    public async Task AbsolutelyPositionedBox_AfterInFlowContent_GetsTheSameStaticPositionWhateverItsZIndex(string style)
    {
        var document = await ParseAsync($"""
            <html><body style="margin:0; font:16px/20px sans-serif">
              <div style="position:relative; height:60px"><p style="margin:0; height:20px"></p><div id="block" style="position:absolute; {style}">block</div></div>
              <div>text before <span id="inline" style="position:absolute; {style}">inline</span>text after</div>
              <div><span id="reference">text before </span>text after</div>
            </body></html>
            """);

        Assert.Equal(20d, document.GetElementById("block")!.GetBoundingClientRect().Top, 3);
        var inline = document.GetElementById("inline")!.GetBoundingClientRect();
        Assert.Equal(60d, inline.Top, 3);
        Assert.Equal(document.GetElementById("reference")!.GetBoundingClientRect().Right, inline.Left, 1);
    }

    // a run of text in a grid is an anonymous item, as tall as its lines
    [Theory]
    [InlineData("display:grid")]
    [InlineData("display:grid; position:absolute; top:100px")]
    [InlineData("display:inline-grid")]
    public async Task Grid_WithOnlyText_IsAsTallAsTheText(string style)
    {
        var document = await ParseAsync($"""
            <html><body style="margin:0; font:16px/20px sans-serif">
              <div id="grid" style="{style}">grid text</div>
              <p id="after" style="margin:0">after</p>
            </body></html>
            """);

        Assert.Equal(20d, document.GetElementById("grid")!.GetBoundingClientRect().Height, 3);

        if (!style.Contains("absolute", StringComparison.Ordinal))
        {
            Assert.Equal(20d, document.GetElementById("after")!.GetBoundingClientRect().Top, 3);
        }
    }

    private static void AssertPaintedBefore(IDocument document, params RenderColor[] colors)
    {
        var displayList = new HtmlRenderer().BuildDisplayList(document, new DefaultRenderDevice
        {
            ViewPortWidth = 400,
            ViewPortHeight = 400,
        });
        var fills = displayList.Commands.OfType<FillRectCommand>().ToArray();
        var indices = colors.Select(color => Array.FindIndex(fills, fill => fill.Color.Equals(color))).ToArray();

        Assert.DoesNotContain(-1, indices);
        Assert.All(indices.Skip(1), index => Assert.True(index > indices[0], $"fill order {string.Join(", ", indices)}"));
    }

    [Theory]
    [InlineData("width:150px", 50d, 0d)]
    [InlineData("width:80px", 0d, 200d)]
    [InlineData("", 0d, 200d)]
    public async Task NewFormattingContext_BesideAFloat_DropsBelowItWhenItDoesNotFit(string style, double top, double left)
    {
        var document = await ParseAsync($"""
            <html><body style="margin:0">
              <div style="width:300px">
                <div style="float:left; width:200px; height:50px"></div>
                <div id="bfc" style="overflow:hidden; height:20px; {style}"></div>
              </div>
            </body></html>
            """);

        var bfc = document.GetElementById("bfc")!.GetBoundingClientRect();

        Assert.Equal(top, bfc.Top, 3);
        Assert.Equal(left, bfc.Left, 3);
    }

    [Theory]
    [InlineData("<code>c1</code>", "c1", 13f)]
    [InlineData("<p style='font-size:20px'><code>c2</code></p>", "c2", 20f)]
    [InlineData("<code style='font-size:0.9em'>c3</code>", "c3", 11.7f)]
    [InlineData("<div style='font-size:1.25em'><code>c6</code></div>", "c6", 16.25f)]
    [InlineData("<code style='font-size:16px'>c7</code>", "c7", 16f)]
    [InlineData("<code><span style='font-family:sans-serif'>c8</span></code>", "c8", 16f)]
    [InlineData("<code style='font-size:larger'>c9</code>", "c9", 15.6f)]
    public async Task Monospace_WithKeywordDerivedSize_UsesThirteenSixteenths(string bodyHtml, string text, float fontSize)
    {
        var command = await LayoutTextAsync(bodyHtml, text);

        Assert.Equal(fontSize, command.FontSize, tolerance: 0.01f);
    }

    [Fact]
    public async Task DefaultFontFamily_IsSerif()
    {
        var command = await LayoutTextAsync("<p>plain</p>", "plain");

        Assert.Equal("serif", command.FontFamily);
    }

    [Theory]
    [InlineData("")]
    [InlineData("font-family:monospace")]
    [InlineData("font-family:monospace; font-size:20px")]
    public async Task ChUnit_IsTheAdvanceOfZero(string fontStyle)
    {
        var document = await ParseAsync($"""
            <html><body style="margin:0">
              <div style="{fontStyle}">
                <div id="box" style="width:10ch; height:5px"></div>
                <span id="zeros" style="display:inline-block">0000000000</span>
              </div>
            </body></html>
            """);

        var box = document.GetElementById("box")!.GetBoundingClientRect();
        var zeros = document.GetElementById("zeros")!.GetBoundingClientRect();

        Assert.Equal(zeros.Width, box.Width, 2);
    }

    private static async Task<DrawTextCommand> LayoutTextAsync(string bodyHtml, string text)
    {
        var document = await ParseAsync($"<html><body>{bodyHtml}</body></html>");

        return new HtmlRenderer()
            .BuildDisplayList(document, new DefaultRenderDevice { ViewPortWidth = 400, ViewPortHeight = 400, FontSize = 16f })
            .Commands.OfType<DrawTextCommand>()
            .Single(command => command.Text == text);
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
