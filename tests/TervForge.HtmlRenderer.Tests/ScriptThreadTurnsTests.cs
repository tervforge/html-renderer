namespace TervForge.HtmlRenderer.Tests;

using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;

/// <summary>
/// A host may run the scripts of a page on a thread of their own (see <see cref="DocumentLock"/>):
/// their turns move boxes and read the layout there while the UI thread makes frames.
/// </summary>
public sealed class ScriptThreadTurnsTests
{
    [Fact]
    public async Task Frames_WhileTurnsOnAnotherThreadMoveAnAbsoluteBox_StayWholeAndEndWhereTheBoxIs()
    {
        var device = new DefaultRenderDevice { ViewPortWidth = 400, ViewPortHeight = 300, FontSize = 16 };
        var context = BrowsingContext.New(Configuration.Default.WithCss().WithRenderDevice(device));
        var rows = string.Concat(Enumerable.Range(0, 200).Select(i => $"<p>row {i}</p>"));
        var document = await context.OpenAsync(request => request.Content(
            $"<html><body style='margin:0'><div id=box style='position:absolute;top:0;left:0;width:50px;height:20px'></div>{rows}</body></html>"));
        var harness = (InteractiveHtmlRendererState)document.Context.GetDomHarness();
        harness.PrepareFrame();
        var box = document.GetElementById("box")!;
        var pageLock = context.GetDocumentLock();
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        var lastTop = 0;

        // a scroll handler of the page: moves the box and reads where it is, in turns
        var turns = Task.Run(() =>
        {
            for (var i = 1; !stop.IsCancellationRequested; i++)
            {
                lock (pageLock)
                {
                    box.SetAttribute("style", $"position:absolute;top:{i % 500}px;left:0;width:50px;height:20px");
                    Assert.Equal(i % 500, box.GetBoundingClientRect().Top);
                    lastTop = i % 500;
                }
            }
        });
        var frames = Task.Run(() =>
        {
            while (!stop.IsCancellationRequested)
            {
                if (harness.TryUpdateFullPageFrame() is null)
                {
                    harness.PrepareFrame();
                }
            }
        });

        await Task.WhenAll(turns, frames);

        var (frame, _) = harness.TryUpdateFullPageFrame() ?? harness.PrepareFullPageLayout();
        Assert.Same(box, frame.HitTestMap.HitTest(10, lastTop + 10)?.Element);
    }
}
