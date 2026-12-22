using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.Skia;

namespace TervForge.HtmlRenderer.Avalonia.Tests;

public sealed class IntrinsicHeightTests
{
    [Fact]
    public async Task MeasureContentHeight_DoesNotUseViewportHeightForShortContent()
    {
        AvaloniaRendererComposition.Configure();
        const string html = "<html><body><div style='height:80px;background:red'>Short page</div></body></html>";
        var device = new DefaultRenderDevice { ViewPortWidth = 800, ViewPortHeight = 900, FontSize = 16 };
        var configuration = Configuration.Default.WithCss().WithRendering().WithRenderDevice(device);
        var document = await BrowsingContext.New(configuration).OpenAsync(request => request.Content(html));

        var renderer = new HtmlRenderer();
        var expectedHeight = renderer.MeasureContentHeight(document, device);
        var (displayList, height) = renderer.BuildFullPageLayout(document, device);

        Assert.InRange(height, 80, 200);
        Assert.Equal(expectedHeight, height);
        Assert.NotEmpty(displayList.Commands);
    }
}

