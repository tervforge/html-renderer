using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.Skia;
using SkiaSharp;
using TervForge.HtmlRenderer.Skia.Skia;

namespace TervForge.HtmlRenderer.Avalonia.Tests;

public sealed class SamplePageRenderingTests
{
    [Fact]
    public async Task SamplePage_RendersToNonBlankPng()
    {
        AvaloniaRendererComposition.Configure();
        var htmlPath = Path.Combine(AppContext.BaseDirectory, "test-page.html");
        Assert.True(File.Exists(htmlPath), $"Missing test page: {htmlPath}");
        var html = await File.ReadAllTextAsync(htmlPath);
        var device = new DefaultRenderDevice { ViewPortWidth = 860, ViewPortHeight = 600, FontSize = 16 };
        var configuration = Configuration.Default.WithCss().WithRendering().WithRenderDevice(device);
        var document = await BrowsingContext.New(configuration).OpenAsync(request => request.Content(html));
        var renderer = new HtmlRenderer();
        var displayList = renderer.BuildFullPageDisplayList(document, device);
        var contentHeight = renderer.MeasureContentHeight(document, device);
        Assert.True(contentHeight > device.ViewPortHeight);

        using var surface = SKSurface.Create(new SKImageInfo(860, (int)Math.Ceiling(contentHeight), SKColorType.Rgba8888, SKAlphaType.Premul));
        Assert.NotNull(surface);
        new SkiaRenderBackend().RenderToCanvas(displayList, surface!.Canvas, surface);

        using var image = surface.Snapshot();
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        Assert.NotNull(encoded);
        await File.WriteAllBytesAsync(Path.Combine(Path.GetTempPath(), "kadoty-sample-render.png"), encoded!.ToArray());
        Assert.True(encoded.Size > 100);
    }
}

