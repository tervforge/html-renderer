using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.HtmlParser.Io;
using TervForge.HtmlRenderer.Rendering;
using TervForge.HtmlRenderer.Skia;
using SkiaSharp;
using System.Net;
using TervForge.HtmlRenderer.Skia.Skia;

namespace TervForge.HtmlRenderer.Avalonia.Tests;

public sealed class LocalImageRenderingTests
{
    [Fact]
    public async Task LocalImageResponse_IsDecodedByConfiguredRenderAssetLoader()
    {
        AvaloniaRendererComposition.Configure();
        using var source = new SKBitmap(20, 20);
        source.Erase(SKColors.Red);
        var png = source.Encode(SKEncodedImageFormat.Png, 100).ToArray();
        var device = new DefaultRenderDevice { ViewPortWidth = 80, ViewPortHeight = 60, FontSize = 16 };
        var configuration = Configuration.Default
            .WithCss()
            .WithRendering()
            .WithRenderDevice(device)
            .WithDefaultLoader(new LoaderOptions { IsResourceLoadingEnabled = true })
            .With(new LocalImageRequester(png));

        var document = await BrowsingContext.New(configuration).OpenAsync(request => request.Content(
            "<html><body style='margin:0'><img src='kadoty://red.png' width='20' height='20'></body></html>"));
        await document.WaitForReadyAsync();

        var displayList = new HtmlRenderer().BuildDisplayList(document, device);
        var imageCommand = Assert.Single(displayList.Commands.OfType<DrawImageCommand>());
        Assert.Equal(20, imageCommand.Image.Width);
        Assert.Equal(20, imageCommand.Image.Height);

        using var surface = SKSurface.Create(new SKImageInfo(80, 60, SKColorType.Rgba8888, SKAlphaType.Premul));
        Assert.NotNull(surface);
        new SkiaRenderBackend().RenderToCanvas(displayList, surface!.Canvas, surface);
        using var rendered = surface.Snapshot();
        using var pixel = new SKBitmap(new SKImageInfo(1, 1, SKColorType.Rgba8888, SKAlphaType.Premul));
        Assert.True(rendered.ReadPixels(pixel.Info, pixel.GetPixels(), pixel.RowBytes, 10, 10));
        Assert.Equal(SKColors.Red, pixel.GetPixel(0, 0));
    }

    private sealed class LocalImageRequester(byte[] png) : BaseRequester
    {
        public override bool SupportsProtocol(string protocol) => protocol == "kadoty";

        protected override Task<IResponse?> PerformRequestAsync(Request request, CancellationToken cancel) =>
            Task.FromResult<IResponse?>(new DefaultResponse
            {
                Address = request.Address,
                StatusCode = HttpStatusCode.OK,
                Headers = new Dictionary<string, string> { ["Content-Type"] = "image/png" },
                Content = new MemoryStream(png),
            });
    }
}

