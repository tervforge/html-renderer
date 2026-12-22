using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.HtmlParser.Io;
using TervForge.HtmlRenderer.Rendering;
using TervForge.HtmlRenderer.Skia.Skia;

namespace TervForge.HtmlRenderer.Tests;

public sealed class CustomScrollbarConformanceTests
{
    [Fact]
    public async Task ScrollbarWidth_None_IsAccepted_AndRemovesTheReservedScrollbarSpace()
    {
        var fixture = new CustomScrollbarFixture();
        var document = await fixture.CreateDocumentAsync("""
            <style>
              textarea { display: block; font: 16px monospace; padding: 0; border: 0; }
              #none { scrollbar-width: none; }
            </style>
            <textarea id="default"></textarea>
            <textarea id="none"></textarea>
            """);

        var defaultWidth = document.GetElementById("default")!.GetBoundingClientRect().Width;
        var noneWidth = document.GetElementById("none")!.GetBoundingClientRect().Width;

        Assert.Equal(15, defaultWidth - noneWidth, precision: 0);
    }

    [Fact]
    public async Task WebkitScrollbarPseudoStyles_AreIgnored_AndDoNotChangeTheScrollContainer()
    {
        var fixture = new CustomScrollbarFixture();
        var document = await fixture.CreateDocumentAsync("""
            <style>
              html, body { margin: 0; padding: 0; }
              #scroll { width: 100px; height: 40px; overflow: auto; }
              #scroll::-webkit-scrollbar { width: 37px; height: 37px; }
              #scroll::-webkit-scrollbar-thumb { background: rgb(255, 0, 0); }
              #scroll::-webkit-scrollbar-track { background: rgb(0, 255, 0); }
            </style>
            <div id="scroll"><div id="content" style="width: 80px; height: 100px"></div></div>
            """);

        var scroll = document.GetElementById("scroll")!;
        var rect = scroll.GetBoundingClientRect();

        Assert.Equal(100, rect.Width, precision: 0);
        Assert.Equal(40, rect.Height, precision: 0);
        Assert.Equal(100, scroll.GetScrollWidth());
        Assert.Equal(100, scroll.GetScrollHeight());
    }

    [Fact]
    public async Task WebkitScrollbarPseudoStyles_AreIgnored_WhileOverflowContentRemainsClipped()
    {
        var fixture = new CustomScrollbarFixture();
        var document = await fixture.CreateDocumentAsync("""
            <style>
              html, body { margin: 0; padding: 0; }
              #scroll { width: 100px; height: 40px; overflow: auto; }
              #scroll::-webkit-scrollbar { width: 37px; }
              #scroll::-webkit-scrollbar-thumb { background: rgb(255, 0, 0); }
              #content { width: 80px; height: 100px; background: rgb(0, 0, 255); }
            </style>
            <div id="scroll"><div id="content"></div></div>
            """);

        var displayList = fixture.CreateRenderer().BuildDisplayList(document, fixture.CreateDevice());
        var clip = Assert.Single(displayList.Commands.OfType<PushClipCommand>());

        Assert.Equal(100, clip.Rect.Width, precision: 0);
        Assert.Equal(40, clip.Rect.Height, precision: 0);
        Assert.Single(displayList.Commands.OfType<PopClipCommand>());
    }

    private sealed class CustomScrollbarFixture
    {
        public async Task<IDocument> CreateDocumentAsync(string html)
        {
            var context = BrowsingContext.New(
                Configuration.Default
                    .WithCss()
                    .WithRenderDevice(CreateDevice()));

            return await context.OpenAsync(request => request.Content(html));
        }

        public DefaultRenderDevice CreateDevice() => new()
        {
            ViewPortWidth = 240,
            ViewPortHeight = 160,
            DeviceWidth = 240,
            DeviceHeight = 160,
            FontSize = 16,
        };

        public HtmlRenderer CreateRenderer() => new();
    }
}
