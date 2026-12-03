using AngleSharp;
using AngleSharp.Css;
using SkiaSharp;
using TervForge.HtmlRenderer.Skia.Skia;

namespace TervForge.HtmlRenderer.Avalonia.Tests;

public sealed class PaintCullingTests
{
    [Fact]
    public async Task RenderToCanvas_SkippingWhatIsOffScreen_PaintsTheSamePixelsAsTheWholePage()
    {
        AvaloniaRendererComposition.Configure();

        var html = """
            <!doctype html>
            <html><head><style>
              body { margin: 0; font: 15px sans-serif; }
              .box { margin: 10px; padding: 8px; border: 2px solid #345; border-radius: 6px; background: #eef; }
              .rot { transform: rotate(30deg); transform-origin: 0 0; }
              .scaled { transform: translate(200px, -60px) scale(1.8); }
              .clip { height: 40px; overflow: hidden; }
              .scroll { height: 60px; overflow: auto; }
              .faded { opacity: .5; mix-blend-mode: multiply; }
              .shadow { box-shadow: 30px 40px 12px 6px rgba(0,0,0,.4); text-shadow: 6px 9px 3px #c33; }
              u { text-decoration: underline wavy 3px red; }
            </style></head><body>
            """ + string.Concat(Enumerable.Range(0, 30).Select(index => $"""
              <div class="box {(index % 5) switch { 0 => "rot", 1 => "scaled", 2 => "clip", 3 => "faded", _ => "shadow" }}">
                <b>Block {index}</b> some <u>decorated</u> <i>italic text</i> ﷽ that runs along the line
                <div class="scroll"><p>first</p><p>second</p><p>third</p><p>fourth</p></div>
              </div>
            """)) + "</body></html>";

        var device = new DefaultRenderDevice { ViewPortWidth = 500, ViewPortHeight = 300, FontSize = 16 };
        using var context = BrowsingContext.New(Configuration.Default.WithCss().WithRenderDevice(device));
        var document = await context.OpenAsync(request => request.Content(html));
        var (list, height) = new HtmlRenderer().BuildFullPageLayoutWithoutSelection(document, device);
        var backend = new SkiaRenderBackend();
        Assert.True(height > 1000);

        // the whole page on one canvas, where nothing is off-screen
        using var pageSurface = SKSurface.Create(new SKImageInfo(500, (int)Math.Ceiling(height), SKColorType.Rgba8888, SKAlphaType.Premul))!;
        pageSurface.Canvas.Clear(SKColors.Transparent);
        backend.RenderToCanvas(list, pageSurface.Canvas, pageSurface);
        using var pageImage = pageSurface.Snapshot();
        using var page = pageImage.PeekPixels();

        // windows of the page, as a scrolled host hands the canvas over: translated and clipped
        foreach (var (left, top) in new[] { (0, 0), (0, 157), (40, 333), (0, 777), (0, (int)height - 300) })
        {
            using var surface = SKSurface.Create(new SKImageInfo(300, 300, SKColorType.Rgba8888, SKAlphaType.Premul))!;
            surface.Canvas.Clear(SKColors.Transparent);
            surface.Canvas.ClipRect(new SKRect(0, 0, 300, 300));
            surface.Canvas.Translate(-left, -top);
            backend.RenderToCanvas(list, surface.Canvas, surface);
            using var image = surface.Snapshot();
            using var pixels = image.PeekPixels();

            var differing = 0;
            for (var y = 0; y < 300; y++)
            {
                for (var x = 0; x < 300; x++)
                {
                    // a smaller canvas anti-aliases a few slanted edge pixels differently
                    var (actual, expected) = (pixels.GetPixelColor(x, y), page.GetPixelColor(left + x, top + y));
                    if (Math.Abs(actual.Red - expected.Red) > 8 || Math.Abs(actual.Green - expected.Green) > 8 || Math.Abs(actual.Blue - expected.Blue) > 8 || Math.Abs(actual.Alpha - expected.Alpha) > 8)
                    {
                        differing++;
                    }
                }
            }

            // the same few edge pixels differ when nothing is skipped; anything skipped wrongly
            // (a glyph, a box) differs by many more
            Assert.True(differing <= 16, $"{differing} pixels differ in the window at {left},{top}");
        }
    }
}
