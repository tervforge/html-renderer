using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer.Tests;

/// <summary>
/// Differences from Chrome found by comparing pages with common patterns of real sites
/// (a site header, a GitHub repository page) in both engines.
/// </summary>
public sealed class ChromeParityRealSiteTests
{
    private const string Pixel = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAACklEQVR4nGMAAQABAA4A4cQTmwAAAABJRU5ErkJggg==";

    [Fact]
    public async Task TheMarginsOfInlineElementsCountInTheMaxContentWidth()
    {
        // a site header: links with a margin in a nav that is a flex item
        var (document, harness) = await ParseAsync(
            "<body><div style='display: flex'><nav><a id='a' style='margin-left: 16px'>Docs</a><a id='b' style='margin-left: 16px; padding: 0 6px'>Sign up</a></nav></div></body>");
        harness.PrepareFrame();

        var a = document.GetElementById("a")!.GetBoundingClientRect();
        var b = document.GetElementById("b")!.GetBoundingClientRect();
        var nav = document.QuerySelector("nav")!.GetBoundingClientRect();

        Assert.Equal(a.Top, b.Top, 0.01);
        Assert.Equal(16 + a.Width + 16 + b.Width, nav.Width, 0.05);
    }

    [Fact]
    public async Task ASummaryHasATriangleForItsMarker()
    {
        var (_, harness) = await ParseAsync(
            "<body><details><summary>Closed</summary>x</details><details open><summary>Open</summary>y</details></body>");

        var texts = harness.PrepareFrame().DisplayList.Commands.OfType<DrawTextCommand>().Select(text => text.Text).ToList();

        Assert.Contains("\u25B6", texts);
        Assert.Contains("\u25BC", texts);
        Assert.DoesNotContain("1.", texts);
    }

    [Fact]
    public async Task TextIndentShortensTheFirstLineOfPlainText()
    {
        // the block's only child is a text node, which is wrapped without the inline layout
        const string text = "Indented first line of a paragraph";
        var (document, harness) = await ParseAsync($"<body><span id='probe'>{text}</span><div id='one'>{text}</div></body>");
        harness.PrepareFrame();
        var width = document.GetElementById("probe")!.GetBoundingClientRect().Width;
        var lineHeight = document.GetElementById("one")!.GetBoundingClientRect().Height;

        var (indented, indentedHarness) = await ParseAsync($"<body><div id='indented' style='width: {width + 10}px; text-indent: 30px'>{text}</div></body>");
        indentedHarness.PrepareFrame();

        Assert.Equal(2 * lineHeight, indented.GetElementById("indented")!.GetBoundingClientRect().Height, 0.05);
    }

    [Fact]
    public async Task AFlexItemWithAHeightAndAnAspectRatioIsAsWideAsItsRatio()
    {
        var (document, harness) = await ParseAsync(
            "<body><div style='display: flex'><div id='square' style='height: 40px; aspect-ratio: 1'></div><div id='wide' style='height: 30px; aspect-ratio: 2 / 1; padding: 5px; box-sizing: border-box'></div></div></body>");
        harness.PrepareFrame();

        Assert.Equal(40, document.GetElementById("square")!.GetBoundingClientRect().Width, 0.01);
        Assert.Equal(60, document.GetElementById("wide")!.GetBoundingClientRect().Width, 0.01);
    }

    [Theory]
    [InlineData("right 10px bottom 5px", 1f, -10f, 1f, -5f)]
    [InlineData("left 20% top 4px", 0.2f, 0f, 0f, 4f)]
    [InlineData("center bottom 10%", 0.5f, 0f, 0.9f, 0f)]
    [InlineData("top right", 1f, 0f, 0f, 0f)]
    [InlineData("bottom left", 0f, 0f, 1f, 0f)]
    [InlineData("right 30%", 1f, 0f, 0.3f, 0f)]
    public async Task BackgroundPositionTakesItsSidesInAnyOrderAndOffsetsFromThem(string position, float x, float xOffset, float y, float yOffset)
    {
        var (_, harness) = await ParseAsync(
            $"<body><div style='width: 80px; height: 60px; background: url({Pixel}) no-repeat; background-position: {position}'></div></body>");

        var paint = harness.PrepareFrame().DisplayList.Commands.OfType<FillRectCommand>().Select(fill => fill.Paint).OfType<RenderImagePaint>().Single();

        Assert.Equal(x, paint.PositionX.Percentage, 0.001f);
        Assert.Equal(xOffset, paint.PositionX.OffsetPixels, 0.001f);
        Assert.Equal(y, paint.PositionY.Percentage, 0.001f);
        Assert.Equal(yOffset, paint.PositionY.OffsetPixels, 0.001f);
    }

    [Fact]
    public async Task AnEmptyInlineWithOnlyABackgroundMakesNoLine()
    {
        // a progress bar of empty spans whose classes have no rules yet
        var (document, harness) = await ParseAsync(
            "<body><div id='empty'><span style='margin-bottom: 8px'><span style='background: green; width: 50%'></span></span></div>" +
            "<div id='edged'><span style='padding-right: 1px'></span></div></body>");
        harness.PrepareFrame();

        Assert.Equal(0, document.GetElementById("empty")!.GetBoundingClientRect().Height);
        // an inline-axis padding still makes a line (CSS Inline 3 §2.1)
        Assert.True(document.GetElementById("edged")!.GetBoundingClientRect().Height > 0);
    }

    [Fact]
    public async Task TheWidthAndHeightAttributesOfAnSvgSizeItLikeCss()
    {
        // an icon in a flex row keeps its size instead of stretching to the row's height
        var (document, harness) = await ParseAsync(
            "<body><div style='display: flex; height: 30px'><svg id='icon' width='16' height='16'><rect width='16' height='16'/></svg>" +
            "<svg id='em' width='1em' height='50%'></svg></div></body>");
        harness.PrepareFrame();

        var icon = document.GetElementById("icon")!.GetBoundingClientRect();
        var em = document.GetElementById("em")!.GetBoundingClientRect();

        Assert.Equal(16, icon.Width, 0.01);
        Assert.Equal(16, icon.Height, 0.01);
        Assert.Equal(16, em.Width, 0.01);
        Assert.Equal(15, em.Height, 0.01);
    }

    [Fact]
    public async Task AnImageInAGridKeepsItsProportions()
    {
        var (document, harness) = await ParseAsync(
            $"<body><div style='display: grid; grid-template-columns: 40px 40px; height: 50px'><img id='image' src='{Pixel}' width='20'><div id='box'></div></div></body>");
        harness.PrepareFrame();

        var image = document.GetElementById("image")!.GetBoundingClientRect();

        Assert.Equal(20, image.Width, 0.01);
        Assert.Equal(20, image.Height, 0.01);
        // a box without a natural size or ratio still stretches
        Assert.Equal(50, document.GetElementById("box")!.GetBoundingClientRect().Height, 0.01);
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
