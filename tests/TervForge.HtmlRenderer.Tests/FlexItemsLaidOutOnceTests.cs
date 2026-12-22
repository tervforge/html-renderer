using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer.Tests;

/// <summary>
/// The items of a row as tall as its lines are laid out once, at their automatic heights, and
/// their boxes grow to the height of their line afterwards, instead of each being measured by a
/// trial layout first (see HtmlRenderer.LayoutFlexContainer). Where an item's content reads its
/// height, it is still measured first. Either way the page looks the same.
/// </summary>
public sealed class FlexItemsLaidOutOnceTests
{
    private const string LongText = "A description that runs over a number of lines in the narrow card, and on.";

    private static string Page(string cardStyle = "", string extraCard = "") => $$"""
        <html>
          <head>
            <style>
              html, body { margin: 0; padding: 0; font-family: sans-serif; font-size: 14px; }
              body { background: rgb(240, 240, 250); }
              .cards { display: flex; flex-wrap: wrap; gap: 8px; padding: 6px; background: rgb(230, 250, 230); }
              .card { width: 110px; padding: 4px; border: 2px solid rgb(0, 0, 0); background: rgb(250, 240, 200); border-radius: 10%;
                      box-shadow: 2px 2px 0 rgb(120, 120, 120); outline: 1px solid rgb(200, 0, 0); outline-offset: 2px; {{cardStyle}} }
              .card p { margin: 2px 0; }
              .row { display: flex; gap: 2px; }
              .row span { background: rgb(200, 220, 250); border: 1px solid rgb(0, 0, 200); }
              .float { float: left; width: 20px; height: 50px; background: rgb(0, 150, 0); }
            </style>
          </head>
          <body>
            <div id="cards" class="cards">
              <div id="c1" class="card"><b>One</b><p>First card.</p></div>
              <div id="c2" class="card"><b>Two</b><p>{{LongText}}</p></div>
              <div id="c3" class="card" style="visibility: hidden">Three <span style="visibility: visible">shown</span></div>
              <ul id="c4" class="card"><li>Four</li><li>A list item that wraps in the card.</li></ul>
              <div id="c5" class="card" style="display: flow-root"><div class="float"></div>Five</div>
              <div id="c6" class="card"><div class="row"><span>a</span><span>b c d e f g h</span></div></div>
              <a id="c7" class="card" href="#">Seven, a link</a>
              <div id="c8" class="card" style="align-self: flex-start">Eight</div>
              {{extraCard}}
            </div>
            <p id="after">After the cards.</p>
          </body>
        </html>
        """;

    private static readonly string[] s_ids = ["cards", "c1", "c2", "c3", "c4", "c5", "c6", "c7", "c8", "c9", "after"];

    [Fact]
    public async Task ARowOfCardsLaysOutEachCardOnce()
    {
        var (document, harness) = await ParseAsync(Page());

        var frame = harness.PrepareFrame();

        Assert.Equal(0, frame.Metrics.TrialLayouts);

        // the stretched cards of a line are as tall as its tallest card
        var c1 = document.GetElementById("c1")!.GetBoundingClientRect();
        var c2 = document.GetElementById("c2")!.GetBoundingClientRect();
        Assert.Equal(c1.Top, c2.Top, 3);
        Assert.Equal(c2.Height, c1.Height, 3);
        Assert.True(c2.Height > 60f, $"{c2.Height}");

        // ... but one at the start of its line keeps its own height
        Assert.True(document.GetElementById("c8")!.GetBoundingClientRect().Height < c2.Height);
    }

    [Fact]
    public async Task CardsLaidOutOnceLookAsWhenMeasuredFirst()
    {
        // a z-index makes a card a stacking context, which keeps the row measuring its cards
        // first; it paints nothing differently for cards that do not overlap
        var (once, onceHarness) = await ParseAsync(Page());
        var (measured, measuredHarness) = await ParseAsync(Page(cardStyle: "z-index: 0;"));

        var onceFrame = onceHarness.PrepareFrame();
        var measuredFrame = measuredHarness.PrepareFrame();

        Assert.Equal(0, onceFrame.Metrics.TrialLayouts);
        Assert.True(measuredFrame.Metrics.TrialLayouts > 0);
        Assert.Equal(Describe(measured), Describe(once));
        Assert.True(measuredFrame.Rasterize().Data.SequenceEqual(onceFrame.Rasterize().Data));
    }

    [Fact]
    public async Task AnItemWhoseContentReadsItsHeightIsMeasuredFirst()
    {
        var (document, harness) = await ParseAsync(Page(extraCard: "<div id='c9' class='card'><div id='half' style='height: 50%; background: rgb(0, 0, 255)'></div></div>"));

        var frame = harness.PrepareFrame();

        Assert.True(frame.Metrics.TrialLayouts > 0);

        // the percentage resolves against the height the card is stretched to
        var card = document.GetElementById("c9")!.GetBoundingClientRect();
        var half = document.GetElementById("half")!.GetBoundingClientRect();
        Assert.Equal((card.Height - 12f) / 2f, half.Height, 2);
        Assert.True(half.Height > 10f, $"{half.Height}");
    }

    [Theory]
    [InlineData("opacity: 0.5")]
    [InlineData("mix-blend-mode: multiply")]
    [InlineData("overflow: hidden")]
    [InlineData("position: relative")]
    [InlineData("min-height: 30px")]
    [InlineData("columns: 2")]
    public async Task AnItemWhoseBoxDoesMoreThanPaintIsMeasuredFirst(string style)
    {
        var (once, onceHarness) = await ParseAsync(Page(extraCard: $"<div id='c9' class='card' style='{style}'>Nine nine nine</div>"));
        var (measured, measuredHarness) = await ParseAsync(Page(cardStyle: "z-index: 0;", extraCard: $"<div id='c9' class='card' style='{style}'>Nine nine nine</div>"));

        Assert.True(onceHarness.PrepareFrame().Metrics.TrialLayouts > 0, style);
        measuredHarness.PrepareFrame();

        Assert.Equal(Describe(measured), Describe(once));
    }

    [Fact]
    public async Task ACardCutOffAtTheViewportIsStillAsTallAsItsLine()
    {
        // the viewport ends inside the first line, where content below it is not laid out
        var (document, _) = await ParseAsync(Page(), viewportHeight: 40);
        var device = document.Context.GetService<TervForge.HtmlRenderer.CssParser.IRenderDevice>()!;

        var displayList = new HtmlRenderer().BuildDisplayList(document, device);

        var expected = document.GetElementById("c2")!.GetBoundingClientRect();
        var cardBackgrounds = displayList.Commands.OfType<FillRectCommand>()
            .Where(command => command.Paint is RenderColorPaint { Color: { R: 250, G: 240, B: 200 } })
            .ToList();
        Assert.NotEmpty(cardBackgrounds);
        Assert.All(cardBackgrounds.Take(2), command => Assert.Equal(expected.Height, command.Rect.Height, 2));
    }

    [Fact]
    public async Task ATextChangeInACardLaidOutOnceLooksAsAFullLayout()
    {
        var (document, harness) = await ParseAsync(Page());
        harness.PrepareFrame();

        document.GetElementById("c1")!.QuerySelector("p")!.TextContent = LongText + " " + LongText;
        var patched = harness.UpdateFrame();
        var incremental = Describe(document);
        var expected = harness.PrepareFrame();

        Assert.Equal(Describe(document), incremental);

        if (patched is not null)
        {
            Assert.True(expected.Rasterize().Data.SequenceEqual(patched.Rasterize().Data));
        }
    }

    // compared in thousandths, as two layouts already differ in the last bits of a float
    private static List<string> Describe(IDocument document) => s_ids.Select(id =>
    {
        if (document.GetElementById(id) is not { } element)
        {
            return id;
        }

        var rect = element.GetBoundingClientRect();
        return FormattableString.Invariant($"{id}: {rect.Left:F3},{rect.Top:F3},{rect.Width:F3},{rect.Height:F3}");
    }).ToList();

    private static async Task<(IDocument Document, IDomHarness Harness)> ParseAsync(string html, int viewportHeight = 800)
    {
        var context = BrowsingContext.New(Configuration.Default
            .WithCss()
            .WithRenderDevice(new DefaultRenderDevice
            {
                ViewPortWidth = 400,
                ViewPortHeight = viewportHeight,
                DeviceWidth = 400,
                DeviceHeight = viewportHeight,
                FontSize = 16,
            }));
        var document = await context.OpenAsync(request => request.Content(html));
        return (document, context.GetDomHarness());
    }
}
