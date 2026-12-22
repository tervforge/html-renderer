namespace TervForge.HtmlRenderer.Tests;

using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;

/// <summary>
/// Regression coverage for layout observer scheduling when a document has no event loop.
/// </summary>
public sealed class LayoutObserverSchedulerTests
{
    private static readonly DefaultRenderDevice Device = new()
    {
        ViewPortWidth = 300,
        ViewPortHeight = 200,
        FontSize = 16
    };

    [Fact]
    public async Task DocumentMutationWithoutEventLoop_DeliversResizeObserverCallbackWithoutPreparingFrame()
    {
        var context = BrowsingContext.New(Configuration.Default.WithCss().WithRenderDevice(Device));
        var document = await context.OpenAsync(request => request.Content("""
            <!doctype html><html><head><style>html, body { margin: 0; padding: 0; }</style></head>
            <body><div id="target" style="height: 50px"></div></body></html>
            """));
        var target = document.GetElementById("target")!;
        var callbacks = 0;
        var observer = new ResizeObserver(document.DefaultView!, (_, _) => callbacks++);

        observer.Observe(target);
        Assert.Equal(1, callbacks);

        target.SetAttribute("style", "height: 70px");
        document.Body!.AppendChild(document.CreateElement("div"));

        Assert.Equal(2, callbacks);
    }
}
