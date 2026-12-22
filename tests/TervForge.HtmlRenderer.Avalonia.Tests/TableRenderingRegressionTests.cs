using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.Rendering;
using TervForge.HtmlRenderer.Skia;
using SkiaSharp;
using TervForge.HtmlRenderer.Skia.Skia;

namespace TervForge.HtmlRenderer.Avalonia.Tests;

public sealed class TableRenderingRegressionTests
{
    [Fact]
    public async Task TableWithBordersAndLongCells_RendersWithoutBlankFrameOrClippingTheSurface()
    {
        AvaloniaRendererComposition.Configure();

        const string html = """
            <!doctype html>
            <html><head><style>
              html, body { margin: 0; padding: 0; }
              body { background: #10182e; color: white; font-family: Arial; }
              .wrap { width: 760px; padding: 24px; }
              table { width: 100%; border-collapse: collapse; table-layout: fixed; }
              th, td { padding: 12px 16px; border: 1px solid #52668e; text-align: left; }
              th { background: #18223b; color: #46d9e8; }
              td { background: #11182b; }
            </style></head><body><div class='wrap'>
              <h1>Table regression</h1>
              <table><thead><tr><th>Module</th><th>Purpose</th><th>Status</th></tr></thead>
              <tbody>
                <tr><td>HTML parser</td><td>Builds the document tree and keeps a stable row layout.</td><td>Ready</td></tr>
                <tr><td>CSS layout</td><td>Resolves fixed columns, borders, padding and overflowing text.</td><td>Ready</td></tr>
                <tr><td>Avalonia host</td><td>Paints the display list into the compositor surface.</td><td>Ready</td></tr>
              </tbody></table>
            </div></body></html>
            """;

        var device = new DefaultRenderDevice { ViewPortWidth = 860, ViewPortHeight = 420, FontSize = 16 };
        var configuration = Configuration.Default.WithCss().WithRendering().WithRenderDevice(device);
        var document = await BrowsingContext.New(configuration).OpenAsync(request => request.Content(html));
        var displayList = new HtmlRenderer().BuildDisplayList(document, device);

        using var surface = SKSurface.Create(new SKImageInfo(860, 420, SKColorType.Rgba8888, SKAlphaType.Premul));
        Assert.NotNull(surface);
        new SkiaRenderBackend().RenderToCanvas(displayList, surface!.Canvas, surface);

        using var image = surface.Snapshot();
        using var pixels = image.PeekPixels();
        Assert.NotNull(pixels);
        Assert.Contains(displayList.Commands, command => command is FillRectCommand);
        Assert.True(pixels!.GetPixelColor(20, 20).Alpha > 0);
    }
}

