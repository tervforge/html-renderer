namespace TervForge.HtmlRenderer.Tests;

using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;

/// <summary>
/// Blocks appended to the end of the body are laid out on their own, which must give the page
/// as laid out from scratch.
/// </summary>
public sealed class AppendedLayoutTests
{
    private const string Style = """
        <style>
          body { background: #1e1e1e; color: #ccc; font: 13px monospace; margin: 8px }
          .out { white-space: pre; width: max-content; min-width: 100%; box-sizing: border-box }
          .box { margin: 6px 0 10px; padding: 2px; border: 1px solid #456 }
          td { border: 1px solid #888; padding: 1px 4px } tr:nth-child(even) td { background: #252525 }
          .raised { position: relative; z-index: 1; color: red }
          .shell { position: relative } .shell a { position: absolute; top: 2px; right: 2px; z-index: 1 }
        </style>
        """;

    private static readonly string[] Blocks =
    [
        "\n<div class=\"out\">line one</div>",
        "\n<div class=\"box\"><table><tr><td>1</td><td>alpha</td></tr><tr><td>2</td><td>beta</td></tr></table></div>",
        "\n<div class=\"box shell\"><pre>code</pre><a href=\"#\">copy</a></div>\n<div class=\"out\">a much longer line that is wider than the others</div>",
        "\n<p>paragraph with <b>bold</b> text</p>",
    ];

    [Theory]
    [InlineData("<div class=\"out\">first</div>", false)]
    // the body raised a child to the end of its flow: the appended blocks paint before it
    [InlineData("<div class=\"out\">first</div><div class=\"raised\">raised</div>", false)]
    // laid out with the geometry of its text, for selecting it
    [InlineData("<div class=\"out\">first</div>", true)]
    public async Task AppendedBlocksAreThePageAsLaidOut(string start, bool isSelectable)
    {
        var (document, device) = await OpenAsync(start, isSelectable);
        var state = State(document);
        _ = document.DocumentElement!.GetScrollWidth();
        var layout = state.GetLayoutSnapshot(document);

        // down past the viewport, which the canvas background covers then
        foreach (var block in Enumerable.Repeat(Blocks, 4).SelectMany(blocks => blocks))
        {
            Append(document, block);
            var appended = state.TakeFullPageLayout(document);

            // laid out on its own: the layout that measured the page is kept
            Assert.Same(layout, state.GetLayoutSnapshot(document));
            await AssertLaidOutAsync(document, device, appended);
        }
    }

    // a host shows the prepared page: selecting text on it takes the text from that layout, which then lays out what is appended
    [Fact]
    public async Task SelectingTextKeepsTheLayoutOfThePage()
    {
        var (document, _) = await OpenAsync("<div class=\"out\">first line</div><div class=\"out\">second line</div>", isSelectable: true);
        var state = State(document);
        _ = document.DocumentElement!.GetScrollWidth();
        var layout = state.GetLayoutSnapshot(document);
        Assert.NotNull(state.TakeFullPageLayout(document));
        var first = document.Body!.Children[0].GetBoundingClientRect();
        var second = document.Body.Children[1].GetBoundingClientRect();

        Assert.True(state.BeginTextSelection(first.Left + 1, first.Top + (first.Height / 2)));
        state.ExtendTextSelection(second.Right - 1, second.Top + (second.Height / 2));
        state.EndTextSelection();

        Assert.Equal("first line\nsecond line", document.GetSelection().ToString());
        Assert.Same(layout, state.GetLayoutSnapshot(document));
        Append(document, Blocks[0]);
        Assert.NotNull(state.TryUpdateFullPageLayout(document));
        Assert.Same(layout, state.GetLayoutSnapshot(document));

        // the text appended is selectable as laid out
        var appended = document.Body.Children[2].GetBoundingClientRect();
        Assert.True(state.BeginTextSelection(appended.Left + 1, appended.Top + (appended.Height / 2)));
        state.ExtendTextSelection(appended.Right - 1, appended.Top + (appended.Height / 2));
        state.EndTextSelection();
        Assert.Equal("line one", document.GetSelection().ToString());
    }

    [Fact]
    public async Task AnAppendedBlockStylingTheOnesBeforeIsLaidOutWithThem()
    {
        var (document, device) = await OpenAsync("<style>.out:last-child { color: red }</style><div class=\"out\">first</div>");
        var state = State(document);
        _ = document.DocumentElement!.GetScrollWidth();
        var layout = state.GetLayoutSnapshot(document);

        Append(document, Blocks[0]);
        var appended = state.TakeFullPageLayout(document);

        Assert.NotSame(layout, state.GetLayoutSnapshot(document));
        await AssertLaidOutAsync(document, device, appended);
    }

    [Fact]
    public async Task AnAppendedBlockWiderThanTheViewportIsLaidOutWithThePage()
    {
        var (document, device) = await OpenAsync("<div class=\"out\">first</div>");
        var state = State(document);
        _ = document.DocumentElement!.GetScrollWidth();
        var layout = state.GetLayoutSnapshot(document);

        Append(document, $"<div class=\"out\">{new string('w', 200)}</div>");
        var appended = state.TakeFullPageLayout(document);

        Assert.NotSame(layout, state.GetLayoutSnapshot(document));
        await AssertLaidOutAsync(document, device, appended);
    }

    [Fact]
    public async Task AppendedBlocksArePaintedWhereTheyAreScrolledTo()
    {
        var (document, _) = await OpenAsync("<div class=\"out\">first</div>");
        var state = State(document);
        _ = document.DocumentElement!.GetScrollWidth();
        var backend = new Skia.Skia.SkiaRenderBackend();
        var first = state.TryUpdateFullPageLayout(document);
        Assert.NotNull(first);
        // painted before the blocks are appended, as a host shows the page meanwhile
        _ = RenderWindow(backend, first.Value.DisplayList, 0);

        foreach (var block in Enumerable.Repeat(Blocks, 6).SelectMany(blocks => blocks))
        {
            Append(document, block);
        }

        var appended = state.TryUpdateFullPageLayout(document);
        Assert.NotNull(appended);
        var (expected, expectedDevice) = await OpenAsync(document.Body!.InnerHtml);
        var (list, height) = new HtmlRenderer().BuildFullPageLayoutWithoutSelection(expected, expectedDevice);
        var top = (int)height - 300;
        Assert.True(top > 300);

        // what a list skips off-screen must follow the commands appended to it
        Assert.Equal(RenderWindow(backend, list, top), RenderWindow(backend, appended.Value.DisplayList, top));
    }

    private static byte[] RenderWindow(Skia.Skia.SkiaRenderBackend backend, Rendering.DisplayList list, int top)
    {
        using var surface = SkiaSharp.SKSurface.Create(new SkiaSharp.SKImageInfo(500, 300, SkiaSharp.SKColorType.Rgba8888, SkiaSharp.SKAlphaType.Premul))!;
        surface.Canvas.Clear(SkiaSharp.SKColors.Transparent);
        surface.Canvas.Translate(0, -top);
        backend.RenderToCanvas(list, surface.Canvas, surface);
        using var image = surface.Snapshot();
        return image.PeekPixels().GetPixelSpan().ToArray();
    }

    [Fact]
    public async Task AFrameShowsTheAppendedBlocks()
    {
        var (document, device) = await OpenAsync("<div class=\"out\">first</div>");
        var harness = document.Context.GetDomHarness();
        harness.PrepareFrame();

        foreach (var block in Blocks)
        {
            Append(document, block);
            var updated = harness.UpdateFrame();

            Assert.NotNull(updated);
            var (expected, _) = await OpenAsync("<div class=\"out\">first</div>" + string.Concat(Blocks.TakeWhile(other => other != block)) + block);
            Assert.Equal(expected.Context.GetDomHarness().PrepareFrame().Rasterize().Data, updated.Rasterize().Data);
        }
    }

    // pages append blocks to measure them, and remove them again
    [Theory]
    [InlineData("<div class=\"out\">first</div>", "<div class=\"box\">measured</div>", true)]
    [InlineData("<div class=\"out\">first</div>", "<div></div>", true)]
    [InlineData("<div class=\"out\">first</div>", "<div class=\"box\">one</div>\n<div></div><p>two</p>", true)]
    // a rule for the last child that matches neither the blocks that stay
    [InlineData("<style>p b:last-child, .box:last-child, div:not(:last-child).x, .box > :last-child, p :nth-last-child(2n + 1) { color: red }</style><div class=\"out\">first</div>", "<div class=\"box\">measured</div>", true)]
    // nor may it match them, before or after
    [InlineData("<style>.out:last-child { color: red }</style><div class=\"out\">first</div>", "<div class=\"box\">measured</div>", false)]
    [InlineData("<style>.out:not(.x:last-child b) { color: red }</style><div class=\"out\">first</div>", "<div class=\"box\">measured</div>", false)]
    // the boxes after a removed one move
    [InlineData("<div class=\"out\">first</div>", "<div class=\"box\" id=\"gone\">one</div><p>stays</p>", false)]
    [InlineData("<div class=\"out\">first</div>", "<div id=\"gone\"></div><p>stays</p>", true)]
    public async Task RemovedBlocksLeaveThePageAsLaidOut(string start, string added, bool isKept)
    {
        var (document, device) = await OpenAsync(start);
        var state = State(document);
        _ = document.DocumentElement!.GetScrollWidth();
        var layout = state.GetLayoutSnapshot(document);
        var count = document.Body!.ChildNodes.Length;

        for (var round = 0; round < 3; round++)
        {
            Append(document, added);
            await AssertLaidOutAsync(document, device, state.TakeFullPageLayout(document));
            Remove(document, count);
            await AssertLaidOutAsync(document, device, state.TakeFullPageLayout(document));

            while (document.Body.ChildNodes.Length > count)
            {
                document.Body.LastChild!.RemoveFromParent();
            }

            await AssertLaidOutAsync(document, device, state.TakeFullPageLayout(document));
        }

        Assert.Equal(isKept, ReferenceEquals(layout, state.GetLayoutSnapshot(document)));
    }

    // shown for a frame in between, or never
    [Theory]
    [InlineData(true, "<div class=\"out\">first</div>")]
    [InlineData(false, "<div class=\"out\">first</div>")]
    // the only blocks of the flow, as in an app whose root is positioned
    [InlineData(true, "<style>body { margin: 0 !important }</style><div class=\"raised\" style=\"position: absolute; top: 100px\">app</div>")]
    [InlineData(false, "<style>body { margin: 0 !important }</style><div class=\"raised\" style=\"position: absolute; top: 100px\">app</div>")]
    public async Task AFrameShowsTheBlocksLeft(bool isShown, string start)
    {
        var (document, _) = await OpenAsync(start);
        var harness = document.Context.GetDomHarness();
        harness.PrepareFrame();
        var count = document.Body!.ChildNodes.Length;

        foreach (var added in new[] { "<div style=\"background: red\">one</div><div></div>", "<div style=\"height: 400px\"></div>", "<div class=\"out\">two</div>" })
        {
            Append(document, added);
            await AssertShownAsync(isShown);
            document.Body.LastChild!.RemoveFromParent();
            await AssertShownAsync(isShown);
            Append(document, "<div>three</div>");
            await AssertShownAsync(isShown);

            while (document.Body.ChildNodes.Length > count)
            {
                document.Body.LastChild!.RemoveFromParent();
                _ = document.Body.GetBoundingClientRect();
            }

            await AssertShownAsync(true);
        }

        async Task AssertShownAsync(bool isFrame)
        {
            var (expected, _) = await OpenAsync(document.Body!.InnerHtml);
            Assert.Equal(Boxes(expected), Boxes(document));

            if (isFrame)
            {
                var updated = harness.UpdateFrame();
                Assert.NotNull(updated);
                Assert.Equal(expected.Context.GetDomHarness().PrepareFrame().Rasterize().Data, updated.Rasterize().Data);
            }
        }
    }

    private static void Remove(IDocument document, int count)
    {
        var gone = document.GetElementById("gone");

        if (gone is not null)
        {
            gone.RemoveFromParent();
        }
        else if (document.Body!.ChildNodes.Length > count)
        {
            document.Body.LastChild!.RemoveFromParent();
        }
    }

    private static async Task AssertLaidOutAsync(IDocument document, DefaultRenderDevice device, (Rendering.DisplayList DisplayList, double ContentHeight)? appended)
    {
        var (expected, expectedDevice) = await OpenAsync(document.Body!.InnerHtml, document.Context.GetDomHarness().IsTextSelectionEnabled);
        var (list, height) = new HtmlRenderer().BuildFullPageLayoutWithoutSelection(expected, expectedDevice);

        Assert.NotNull(appended);
        Assert.Equal(height, appended.Value.ContentHeight);
        Assert.Equal(Describe(list), Describe(appended.Value.DisplayList));
        Assert.Equal(Boxes(expected), Boxes(document));
        Assert.Equal(expected.DocumentElement!.GetScrollHeight(), document.DocumentElement!.GetScrollHeight());
    }

    private static void Append(IDocument document, string html)
    {
        var template = document.CreateElement("template");
        template.InnerHtml = html;

        foreach (var node in ((TervForge.HtmlRenderer.HtmlParser.Html.Dom.IHtmlTemplateElement)template).Content.ChildNodes.ToArray())
        {
            document.Body!.AppendChild(node);
        }
    }

    private static string Boxes(IDocument document) => string.Join('\n', document.Body!.QuerySelectorAll("*").Prepend(document.Body).Append(document.DocumentElement!)
        .Select(element => element.GetBoundingClientRect()).Select(rect => $"{rect.Left} {rect.Top} {rect.Width} {rect.Height}"));

    private static InteractiveHtmlRendererState State(IDocument document) =>
        (InteractiveHtmlRendererState)document.Context.GetDomHarness();

    // the commands without the elements they refer to, which are of another document
    private static string Describe(Rendering.DisplayList list) => string.Join('\n', list.Commands.Select(command => command.ToString()));

    private static async Task<(IDocument Document, DefaultRenderDevice Device)> OpenAsync(string body, bool isSelectable = false)
    {
        var device = new DefaultRenderDevice { ViewPortWidth = 500, ViewPortHeight = 300, FontSize = 16 };
        var context = BrowsingContext.New(Configuration.Default.WithCss().WithRenderDevice(device));
        var document = await context.OpenAsync(request => request.Content($"<html><head>{Style}</head><body>{body}</body></html>"));
        context.GetDomHarness().IsTextSelectionEnabled = isSelectable;
        return (document, device);
    }
}
