using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer.Tests;

/// <summary>
/// The height of the page, which a host scrolls, is that of its content: what is in fixed boxes
/// and what boxes clip away do not make it longer.
/// </summary>
public sealed class PageHeightTests
{
    [Theory]
    // a fixed menu whose list overflows it
    [InlineData("<nav style='position:fixed;top:0;left:0;width:100px;height:50px'><div style='height:2000px'></div></nav>")]
    // a box positioned in a fixed one
    [InlineData("<nav style='position:fixed;top:0;left:0;width:100px;height:50px'><div style='position:absolute;top:1500px;height:10px'></div></nav>")]
    // a fixed panel waiting below the viewport
    [InlineData("<div style='position:fixed;top:100%;left:0;width:100px;height:500px'><p>Menu</p></div>")]
    // an off-canvas menu
    [InlineData("<div style='position:fixed;inset:0;transform:translateX(-100%)'><div style='height:1500px'></div></div>")]
    // content that its box clips
    [InlineData("<div style='height:50px;overflow:hidden;position:relative'><div style='position:absolute;top:0;height:1500px'></div></div>", 150)]
    [InlineData("<div style='height:50px;overflow:auto'><div style='height:1500px'></div></div>", 150)]
    public async Task ContentHeight_IsThatOfThePageContent(string extra, int expected = 100)
    {
        var device = CreateDevice();
        var document = await ParseAsync($"<body style='margin:0'><div style='height:100px'></div>{extra}</body>", device);
        var renderer = new HtmlRenderer();

        var (_, height) = renderer.BuildFullPageLayout(document, device);

        Assert.Equal(expected, height);
        Assert.Equal(expected, renderer.MeasureContentHeight(document, device));
    }

    [Fact]
    public async Task ContentHeight_CountsContentReachingOutOfItsBox()
    {
        var device = CreateDevice();
        var document = await ParseAsync("<body style='margin:0'><div style='height:100px'><div style='height:1500px'></div></div></body>", device);

        var (_, height) = new HtmlRenderer().BuildFullPageLayout(document, device);

        Assert.Equal(1500, height);
    }

    [Fact]
    public async Task CanvasBackground_CoversContentReachingPastTheRoot()
    {
        // the MkDocs Material pattern: a viewport-tall root and a taller body whose background is the canvas's
        var device = CreateDevice();
        var document = await ParseAsync("<html style='height:100%'><body style='margin:0;min-height:100%;background:#112233'><div style='height:2000px'></div></body></html>", device);

        var (list, height) = new HtmlRenderer().BuildFullPageLayout(document, device);

        Assert.Equal(2000, height);
        var canvas = list.Commands.OfType<FillRectCommand>().Where(fill => fill.Color == new RenderColor(0x11, 0x22, 0x33));
        Assert.Contains(canvas, fill => fill.Rect.Y <= 0 && fill.Rect.Y + fill.Rect.Height >= 2000);
    }

    private static DefaultRenderDevice CreateDevice() =>
        new() { ViewPortWidth = 800, ViewPortHeight = 600, DeviceWidth = 800, DeviceHeight = 600, FontSize = 16 };

    private static Task<IDocument> ParseAsync(string html, DefaultRenderDevice device) =>
        BrowsingContext.New(Configuration.Default.WithCss().WithRenderDevice(device)).OpenAsync(request => request.Content(html));
}
