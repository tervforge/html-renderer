using System.Runtime.InteropServices;
using SkiaSharp;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.Rendering;
using TervForge.HtmlRenderer.Skia.Skia;

namespace TervForge.HtmlRenderer.Avalonia.Tests;

public sealed class LiveImageTests
{
    private static readonly DefaultRenderDevice Device = new() { ViewPortWidth = 300, ViewPortHeight = 200, FontSize = 16 };

    [Fact]
    public async Task Present_NewPicture_ShowsInTheSameDisplayList()
    {
        var (document, image) = await OpenAsync("width: 200px; height: 200px");
        Present(image, 0xFFFF0000);
        var (list, _) = new HtmlRenderer().BuildFullPageLayoutWithoutSelection(document, Device);
        var backend = AvaloniaRendererComposition.SkiaBackend;
        var before = PixelAt(backend.RenderToPixels(list, new RenderViewport(300, 200)), 100, 100);
        var version = image.Version;

        Present(image, 0xFF0000FF);

        var pixels = backend.RenderToPixels(list, new RenderViewport(300, 200));
        Assert.Equal((255, 0, 0), before);
        Assert.Equal((0, 0, 255), PixelAt(pixels, 100, 100));
        // 40x20 is fitted into the box, not stretched
        Assert.NotEqual((0, 0, 255), PixelAt(pixels, 100, 20));
        Assert.NotEqual(version, image.Version);
    }

    [Fact]
    public async Task GetLiveImages_InATransformedAndClippedBox_GivesWhereItPaints()
    {
        var (document, image) = await OpenAsync("width: 40px; height: 20px; transform: translate(50px, 30px)");
        Present(image, 0xFFFF0000);
        var (list, _) = new HtmlRenderer().BuildFullPageLayoutWithoutSelection(document, Device);

        var live = Assert.Single(SkiaRenderBackend.GetLiveImages(list));

        Assert.Same(image, live.Image);
        var bounds = live.Bounds!.Value;
        Assert.InRange(bounds.X, 47, 50);
        Assert.InRange(bounds.Y, 27, 30);
        Assert.InRange(bounds.Width, 40, 46);
    }

    [Fact]
    public async Task SetLiveImage_Null_MakesTheElementOrdinaryAgain()
    {
        var (document, _) = await OpenAsync("");
        HtmlRenderer.SetLiveImage(document.QuerySelector("video")!, null);

        var (list, _) = new HtmlRenderer().BuildFullPageLayoutWithoutSelection(document, Device);

        Assert.Empty(SkiaRenderBackend.GetLiveImages(list));
    }

    private static async Task<(IDocument Document, SkiaLiveImage Image)> OpenAsync(string style)
    {
        AvaloniaRendererComposition.Configure();
        var context = BrowsingContext.New(Configuration.Default.WithCss().WithRenderDevice(Device));
        var document = await context.OpenAsync(request => request.Content(
            $"<!doctype html><style>body {{ margin: 0 }} video {{ display: block; {style} }}</style><video></video>"));
        var image = new SkiaLiveImage();
        HtmlRenderer.SetLiveImage(document.QuerySelector("video")!, image, 40, 20);
        return (document, image);
    }

    private static void Present(SkiaLiveImage image, uint bgra)
    {
        var pixels = new uint[40 * 20];
        Array.Fill(pixels, bgra);
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        image.Present(handle.AddrOfPinnedObject(), 40, 20, 40 * 4);
        handle.Free();
    }

    private static (int R, int G, int B) PixelAt(RenderedPixels pixels, int x, int y)
    {
        var offset = ((y * pixels.Width) + x) * 4;
        return (pixels.Data[offset], pixels.Data[offset + 1], pixels.Data[offset + 2]);
    }
}
