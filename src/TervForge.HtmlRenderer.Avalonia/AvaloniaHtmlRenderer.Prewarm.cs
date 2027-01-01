using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.Rendering;
using TervForge.HtmlRenderer.Skia;

namespace TervForge.HtmlRenderer.Avalonia;

public sealed partial class AvaloniaHtmlRenderer
{
    // the kinds of boxes most pages have: text in several fonts, a flex row, a table, a list, form controls
    private const string PrewarmHtml = """
        <!doctype html><html><head><style>
        body { font-family: sans-serif; margin: 8px; } .row { display: flex; gap: 8px; align-items: center; }
        .card { border: 1px solid #ccd; border-radius: 6px; padding: 4px 8px; background: #f4f6fa; box-shadow: 0 1px 2px #0002; }
        table { border-collapse: collapse; } td { border: 1px solid #ddd; padding: 2px 4px; } a:hover { color: red; }
        </style></head><body>
        <h1>Title</h1><p>Some <b>bold</b>, <i>italic</i> and <code>code</code> text with a <a href="#x">link</a>.</p>
        <div class="row"><div class="card">One</div><div class="card">Two</div><button>Go</button><input value="text"></div>
        <ul><li>First</li><li>Second</li></ul>
        <table><tr><td>1</td><td>2</td></tr><tr><td>3</td><td>4</td></tr></table>
        </body></html>
        """;

    /// <summary>
    /// Lays out, paints and rasterizes a small page on a pool thread, so that the first page an application shows
    /// finds the renderer's code and its text and drawing caches already used once. An application can start it while
    /// it builds its window. Failures are ignored; the real page reports its own.
    /// </summary>
    public static Task PrewarmAsync() => Task.Run(async () =>
    {
        try
        {
            await PrewarmCoreAsync();
        }
        catch (Exception)
        {
        }
    });

    /// <summary>What <see cref="PrewarmAsync"/> does, with its failures; answers the frame's pixels.</summary>
    internal static async Task<RenderedPixels> PrewarmCoreAsync()
    {
        AvaloniaRendererComposition.EnsureConfigured();
        var device = new DefaultRenderDevice { ViewPortWidth = 800, ViewPortHeight = 600, DeviceWidth = 800, DeviceHeight = 600, FontSize = 16 };
        var context = BrowsingContext.New(Configuration.Default.WithCss().WithRendering().WithRenderDevice(device));
        using var document = await context.OpenAsync(request => request.Content(PrewarmHtml));
        return context.GetDomHarness().PrepareFrame().Rasterize();
    }
}
