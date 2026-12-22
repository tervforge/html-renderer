namespace TervForge.HtmlRenderer.Tests;

using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using SkiaSharp;
using TervForge.HtmlRenderer;
using TervForge.HtmlRenderer.Rendering;

public sealed class TextDecorationConformanceTests
{
    [Fact]
    public async Task Underline_WrappedTextKeepsInheritedDecorationAndChildColorOverride()
    {
        var document = await ParseAsync("""
            <html>
              <head><style>html, body { margin: 0; padding: 0; }</style></head>
              <body>
                <p style="margin: 0; width: 90px; font-family: monospace; color: #0000ff; text-decoration-line: underline; text-decoration-color: #ff0000">
                  one two <span style="color: #00ff00">three four five</span> six seven
                </p>
                <p style="margin: 0">plain</p>
              </body>
            </html>
            """);

        var displayList = new HtmlRenderer().BuildDisplayList(document, new DefaultRenderDevice
        {
            ViewPortWidth = 160,
            ViewPortHeight = 160,
            FontSize = 16,
        });
        var text = displayList.Commands.OfType<DrawTextCommand>().ToArray();
        var wrapped = text.Where(command => command.Text is not "plain").ToArray();

        Assert.True(wrapped.Length >= 2);
        Assert.True(wrapped.Select(command => command.Y).Distinct().Count() >= 2);
        Assert.All(wrapped, command =>
        {
            Assert.True(command.Underline);
            Assert.Equal(new RenderColor(255, 0, 0), command.DecorationColor);
        });
        Assert.Contains(wrapped, command => command.Text.Contains("three", StringComparison.Ordinal));
        Assert.Contains(wrapped, command => command.Color == new RenderColor(0, 255, 0));

        var plain = Assert.Single(text.Where(command => command.Text == "plain"));
        Assert.False(plain.Underline);
    }

    [Fact]
    public async Task Underline_ThicknessAndOffsetChangePaintGeometry()
    {
        var defaultThickness = await RenderDecorationAsync("1px", "0px");
        var thick = await RenderDecorationAsync("4px", "0px");
        var offset = await RenderDecorationAsync("1px", "6px");

        var defaultBounds = RedBounds(defaultThickness);
        var thickBounds = RedBounds(thick);
        var offsetBounds = RedBounds(offset);

        Assert.True(defaultBounds.Height > 0);
        Assert.True(thickBounds.Height > defaultBounds.Height);
        Assert.True(offsetBounds.MinY >= defaultBounds.MinY + 5);
    }

    private static async Task<RenderedImage> RenderDecorationAsync(string thickness, string offset)
    {
        var document = await ParseAsync($$"""
            <html>
              <head><style>html, body { margin: 0; padding: 0; }</style></head>
              <body>
                <p style="margin: 0; font-family: monospace; font-size: 20px; color: #000000; text-decoration-line: underline; text-decoration-color: #ff0000; text-decoration-thickness: {{thickness}}; text-underline-offset: {{offset}}">underline</p>
              </body>
            </html>
            """);

        return new HtmlRenderer().RenderToPng(document, new DefaultRenderDevice
        {
            ViewPortWidth = 180,
            ViewPortHeight = 80,
            FontSize = 20,
        });
    }

    private static (int MinY, int MaxY, int Height) RedBounds(RenderedImage image)
    {
        using var bitmap = SKBitmap.Decode(image.Data);
        var rows = Enumerable.Range(0, bitmap.Height)
            .Where(y => Enumerable.Range(0, bitmap.Width).Any(x => IsDecorationPixel(bitmap.GetPixel(x, y))))
            .ToArray();

        Assert.NotEmpty(rows);
        return (rows[0], rows[^1], rows[^1] - rows[0] + 1);
    }

    private static bool IsDecorationPixel(SKColor color) =>
        color.Alpha > 0 && color.Red > 160 && color.Green < 120 && color.Blue < 120;

    private static async Task<TervForge.HtmlRenderer.HtmlParser.Dom.IDocument> ParseAsync(string html)
    {
        var context = BrowsingContext.New(Configuration.Default.WithCss());
        return await context.OpenAsync(request => request.Content(html));
    }
}
