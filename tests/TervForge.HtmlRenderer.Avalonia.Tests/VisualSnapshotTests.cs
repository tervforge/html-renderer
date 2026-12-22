using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.Skia;
using SkiaSharp;
using TervForge.HtmlRenderer.Skia.Skia;

namespace TervForge.HtmlRenderer.Avalonia.Tests;

public sealed class VisualSnapshotTests
{
    [Fact]
    public async Task TablePage_MatchesVisualSnapshot()
    {
        AvaloniaRendererComposition.Configure();
        const int width = 860;
        const int height = 420;
        const string html = """
            <!doctype html><html><head><style>
              html, body { margin: 0; padding: 0; }
              body { background: #10182e; color: #f4f7ff; font-family: Arial; }
              .wrap { width: 760px; padding: 24px; }
              h1 { color: #46d9e8; font-size: 28px; }
              table { width: 100%; border-collapse: collapse; table-layout: fixed; }
              th, td { padding: 12px 16px; border: 1px solid #52668e; text-align: left; }
              th { background: #18223b; color: #46d9e8; }
              td { background: #11182b; }
            </style></head><body><div class='wrap'>
              <h1>Renderer snapshot</h1>
              <table><thead><tr><th>Module</th><th>Purpose</th><th>Status</th></tr></thead>
              <tbody><tr><td>HTML</td><td>Document tree</td><td>Ready</td></tr>
              <tr><td>CSS</td><td>Layout and paint</td><td>Ready</td></tr></tbody></table>
            </div></body></html>
            """;

        var device = new DefaultRenderDevice { ViewPortWidth = width, ViewPortHeight = height, FontSize = 16 };
        var configuration = Configuration.Default.WithCss().WithRendering().WithRenderDevice(device);
        var document = await BrowsingContext.New(configuration).OpenAsync(request => request.Content(html));
        var displayList = new HtmlRenderer().BuildDisplayList(document, device);

        using var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        Assert.NotNull(surface);
        new SkiaRenderBackend().RenderToCanvas(displayList, surface!.Canvas, surface);
        using var image = surface.Snapshot();
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        Assert.NotNull(encoded);

        // The platform text rasterizer changes glyph pixels even with the same layout.
        var snapshotName = OperatingSystem.IsLinux() ? "table-page.linux.png"
            : OperatingSystem.IsMacOS() ? "table-page.macos.png"
            : "table-page.png";
        var snapshotPath = Path.Combine(AppContext.BaseDirectory, "verification-assets", snapshotName);
        if (Environment.GetEnvironmentVariable("KADOTY_UPDATE_SNAPSHOTS") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(snapshotPath)!);
            await File.WriteAllBytesAsync(snapshotPath, encoded!.ToArray());
            return;
        }

        Assert.True(File.Exists(snapshotPath), $"Missing visual snapshot: {snapshotPath}");
        using var expected = SKBitmap.Decode(snapshotPath);
        using var actual = SKBitmap.Decode(encoded!.ToArray());
        Assert.NotNull(expected);
        Assert.NotNull(actual);
        Assert.Equal(expected!.Width, actual!.Width);
        Assert.Equal(expected.Height, actual.Height);
        var differentPixels = 0;
        for (var y = 0; y < actual.Height; y++)
        for (var x = 0; x < actual.Width; x++)
            if (expected.GetPixel(x, y) != actual.GetPixel(x, y)) differentPixels++;

        Assert.True(differentPixels <= 4, $"Visual snapshot differs in {differentPixels} pixels.");
    }
}

