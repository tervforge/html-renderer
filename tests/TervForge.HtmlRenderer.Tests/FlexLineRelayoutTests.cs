using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;

namespace TervForge.HtmlRenderer.Tests;

/// <summary>
/// A text change inside an item of a row flex container, whose outer size stays what the
/// container gave it, is laid out with the item alone, and only its line around it: the
/// stretched items of that line take the new height of the line, the lines after it and the
/// boxes after the container move (see HtmlRenderer.LayoutSnapshot.TryPlanFlexLine). The
/// geometry and the frame have to be the ones of a full layout, also where the line or its
/// items keep it from that and a larger layout is the one taken.
/// </summary>
public sealed class FlexLineRelayoutTests
{
    private const int ViewportHeight = 1200;

    private const string LongText = "A description that now runs over a number of lines in the narrow card.";

    private static string Page(string cardsStyle = "", string cardStyle = "") => $$"""
        <html>
          <head>
            <style>
              html, body { margin: 0; padding: 0; font-family: sans-serif; font-size: 14px; }
              body { background: rgb(240, 240, 250); }
              .cards { display: flex; flex-wrap: wrap; gap: 8px; padding: 6px; {{cardsStyle}} }
              .card { width: 110px; padding: 4px; border: 1px solid rgb(0, 0, 0); background: rgb(250, 250, 250); border-radius: 4px; {{cardStyle}} }
              .card p { margin: 2px 0; }
            </style>
          </head>
          <body>
            <header id="header">Header</header>
            <div id="cards" class="cards">
              <div id="c1" class="card"><b id="t1">One</b><p id="p1">First card.</p></div>
              <div id="c2" class="card"><b id="t2">Two</b><p id="p2">Second card with more words.</p></div>
              <div id="c3" class="card"><b id="t3">Three</b><p id="p3">Third.</p></div>
              <div id="c4" class="card"><b id="t4">Four</b><p id="p4">Fourth card.</p></div>
              <div id="c5" class="card"><b id="t5">Five</b><p id="p5">Fifth card, <span id="word">word</span>.</p></div>
              <div id="c6" class="card"><b id="t6">Six</b><p id="p6">Sixth.</p></div>
              <div id="c7" class="card"><b id="t7">Seven</b><p id="p7">Seventh card.</p></div>
            </div>
            <p id="after">After the cards.</p>
            <footer id="footer">Footer</footer>
          </body>
        </html>
        """;

    private static readonly string[] s_ids =
        ["header", "cards", "c1", "t1", "p1", "c2", "t2", "p2", "c3", "p3", "c4", "p4", "c5", "p5", "word", "c6", "p6", "c7", "p7", "after", "footer"];

    public static TheoryData<string, Action<IDocument>> Changes => new()
    {
        { "a card growing its line", document => document.GetElementById("p1")!.TextContent = LongText },
        { "a card shrinking its line", document => document.GetElementById("p2")!.TextContent = "Two." },
        { "a card staying inside its line", document => document.GetElementById("p3")!.TextContent = "Third card, longer." },
        { "a word growing a card", document => document.GetElementById("word")!.TextContent = LongText },
        { "a card of the last line growing", document => document.GetElementById("p7")!.TextContent = LongText },
        { "a text node changing", document => document.GetElementById("p4")!.FirstChild!.TextContent = LongText },
    };

    [Theory]
    [MemberData(nameof(Changes))]
    public async Task ATextChangeInACardLaysOutItsLineAlone(string change, Action<IDocument> apply)
    {
        var (document, harness) = await ParseAsync(Page());
        harness.PrepareFrame();

        apply(document);

        // the card (and the cards of its line) are laid out again, not the container with all its cards
        AssertPatchedLikeFullLayout(document, harness, expectPatched: true, change, maxElements: 12);
    }

    [Theory]
    [MemberData(nameof(Changes))]
    public async Task ItemsAtTheStartOfTheirLineAreNotStretched(string change, Action<IDocument> apply)
    {
        var (document, harness) = await ParseAsync(Page(cardsStyle: "align-items: flex-start;"));
        harness.PrepareFrame();

        apply(document);

        AssertPatchedLikeFullLayout(document, harness, expectPatched: true, change);
    }

    [Fact]
    public async Task ChangesOneAfterAnotherLayOutTheirLines()
    {
        var (document, harness) = await ParseAsync(Page());
        harness.PrepareFrame();

        document.GetElementById("p1")!.TextContent = LongText;
        AssertPatchedLikeFullLayout(document, harness, expectPatched: true, "first");

        document.GetElementById("p5")!.TextContent = LongText + " " + LongText;
        AssertPatchedLikeFullLayout(document, harness, expectPatched: true, "second");

        document.GetElementById("p1")!.TextContent = "Short again.";
        AssertPatchedLikeFullLayout(document, harness, expectPatched: true, "third");

        // a card whose line moved can be laid out on its own again
        document.GetElementById("p6")!.TextContent = LongText;
        AssertPatchedLikeFullLayout(document, harness, expectPatched: true, "fourth");
    }

    [Fact]
    public async Task TwoCardsOfDifferentLinesChangingTogether()
    {
        var (document, harness) = await ParseAsync(Page());
        harness.PrepareFrame();

        document.GetElementById("p1")!.TextContent = LongText;
        document.GetElementById("p4")!.TextContent = LongText;

        AssertLikeFullLayout(document, harness);
    }

    public static TheoryData<string, string, string> Blockers => new()
    {
        // what the container or the items read of the line besides its height
        { "centered items", "align-items: center;", "" },
        { "items aligned by their baselines", "align-items: baseline;", "" },
        { "a container of fixed height", "height: 400px;", "" },
        { "a column container", "flex-direction: column;", "" },
        { "lines spread over the container", "height: 500px; align-content: space-between;", "" },
        { "growing items", "", "flex: 1 1 90px; width: auto;" },
        { "items with a percentage height", "", "height: 20%;" },
        { "items centered by margins", "", "margin: auto;" },
    };

    [Theory]
    [MemberData(nameof(Blockers))]
    public async Task WhatTheLineDependsOnKeepsItFromLayingOutTheCardAlone(string change, string cardsStyle, string cardStyle)
    {
        var (document, harness) = await ParseAsync(Page(cardsStyle, cardStyle));
        harness.PrepareFrame();

        document.GetElementById("p1")!.TextContent = LongText + " Unbreakablewordthatisverylong";
        AssertLikeFullLayout(document, harness, change);

        document.GetElementById("p2")!.TextContent = "Two.";
        AssertLikeFullLayout(document, harness, change);
    }

    [Theory]
    [InlineData("a positioned box after the cards", "<div id='extra' style='position: relative; top: 3px'>Extra</div>")]
    [InlineData("a float after the cards", "<div id='extra' style='float: left; width: 50px'>Extra</div>")]
    public async Task WhatComesAfterTheContainerIsStillWhereAFullLayoutPutsIt(string change, string extra)
    {
        var (document, harness) = await ParseAsync(Page().Replace("<p id=\"after\">", extra + "<p id=\"after\">"));
        harness.PrepareFrame();

        document.GetElementById("p1")!.TextContent = LongText;

        AssertLikeFullLayout(document, harness, change);
    }

    private static void AssertPatchedLikeFullLayout(IDocument document, IDomHarness harness, bool expectPatched, string change, int maxElements = int.MaxValue)
    {
        var incremental = Describe(document);
        var patched = harness.UpdateFrame();
        Assert.True(expectPatched == patched is not null, change);
        Assert.True(patched is null || patched.Metrics.Elements <= maxElements, $"{change}: {patched?.Metrics}");
        var expected = harness.PrepareFrame();
        Assert.False(expected.Metrics.IsIncremental);
        Assert.Equal(Describe(document), incremental);

        if (patched is not null)
        {
            Assert.Equal(expected.Rasterize().Data, patched.Rasterize().Data);
        }
    }

    private static void AssertLikeFullLayout(IDocument document, IDomHarness harness, string change = "")
    {
        var incremental = Describe(document);
        var patched = harness.UpdateFrame();
        var expected = harness.PrepareFrame();
        Assert.Equal(Describe(document), incremental);

        if (patched is not null)
        {
            Assert.True(expected.Rasterize().Data.SequenceEqual(patched.Rasterize().Data), change);
        }
    }

    // compared in thousandths, as two full layouts already differ in the last bits of a float
    private static List<string> Describe(IDocument document) => s_ids.Append("extra").Select(id =>
    {
        if (document.GetElementById(id) is not { } element)
        {
            return id;
        }

        var rect = element.GetBoundingClientRect();
        return FormattableString.Invariant($"{id}: {rect.Left:F3},{rect.Top:F3},{rect.Width:F3},{rect.Height:F3}");
    }).ToList();

    private static async Task<(IDocument Document, IDomHarness Harness)> ParseAsync(string html)
    {
        var context = BrowsingContext.New(Configuration.Default
            .WithCss()
            .WithRenderDevice(new DefaultRenderDevice
            {
                ViewPortWidth = 400,
                ViewPortHeight = ViewportHeight,
                DeviceWidth = 400,
                DeviceHeight = ViewportHeight,
                FontSize = 16,
            }));
        var document = await context.OpenAsync(request => request.Content(html));
        return (document, context.GetDomHarness());
    }
}
