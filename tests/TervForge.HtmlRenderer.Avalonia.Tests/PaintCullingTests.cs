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

        // Both passes use the same clip and surface dimensions so Skia rasterizes edges identically.
        var info = new SKImageInfo(300, 300, SKColorType.Rgba8888, SKAlphaType.Premul);
        foreach (var (left, top) in new[] { (0, 0), (0, 157), (40, 333), (0, 777), (0, (int)height - 300) })
        {
            using var expectedSurface = SKSurface.Create(info)!;
            using var actualSurface = SKSurface.Create(info)!;
            PrepareCanvas(expectedSurface.Canvas, left, top);
            PrepareCanvas(actualSurface.Canvas, left, top);
            backend.RenderToCanvas(list, expectedSurface.Canvas, expectedSurface, cull: false);
            backend.RenderToCanvas(list, actualSurface.Canvas, actualSurface);

            using var expectedImage = expectedSurface.Snapshot();
            using var actualImage = actualSurface.Snapshot();
            using var expected = expectedImage.PeekPixels();
            using var actual = actualImage.PeekPixels();

            for (var y = 0; y < info.Height; y++)
            {
                for (var x = 0; x < info.Width; x++)
                {
                    var expectedColor = expected.GetPixelColor(x, y);
                    var actualColor = actual.GetPixelColor(x, y);
                    if (expectedColor != actualColor)
                    {
                        Assert.Fail($"Pixel at {x},{y} in the window at {left},{top}: expected {expectedColor}, got {actualColor}.");
                    }
                }
            }
        }
    }

    private static void PrepareCanvas(SKCanvas canvas, int left, int top)
    {
        canvas.Clear(SKColors.Transparent);
        canvas.ClipRect(new SKRect(0, 0, 300, 300));
        canvas.Translate(-left, -top);
    }
}
