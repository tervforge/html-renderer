using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;

namespace TervForge.HtmlRenderer.Tests;

/// <summary>
/// A block of a block flow whose text change only makes it taller or shorter is laid out on its
/// own, and the boxes after it (up to the body) are moved instead of laid out again (see
/// HtmlRenderer.LayoutSnapshot.TryMoveFollowing); the geometry and the frame have to be the ones
/// of a full layout, also where something after it keeps it from moving them and the full layout
/// is the one taken.
/// </summary>
public sealed class MovingFollowingBoxesTests
{
    // the viewport is tall, so the moved boxes are painted in the frames
    private const int ViewportHeight = 1200;

    private const string Page = """
        <html>
          <head>
            <style>
              html, body { margin: 0; padding: 0; font-family: sans-serif; font-size: 14px; }
              body { background: rgb(240, 240, 250); }
              p { margin: 6px 0; }
              .note { border: 2px solid rgb(200, 0, 0); background: rgb(255, 230, 230); padding: 4px; border-radius: 6px; }
              .shadow { box-shadow: 2px 3px 4px rgb(0, 0, 0); }
              .turned { transform: rotate(10deg); width: 120px; background: rgb(0, 150, 0); }
              .clipped { overflow: hidden; height: 30px; }
              .round { clip-path: circle(20px); width: 60px; height: 60px; background: rgb(0, 0, 200); }
              .faded { opacity: 0.5; }
            </style>
          </head>
          <body>
            <header id="header"><b id="title">Title</b></header>
            <article id="article">
              <section id="section">
                <p id="p1">First paragraph with a few words.</p>
                <p id="p2">Second paragraph, <span id="word">short</span>.</p>
                <p id="p3">Third paragraph.</p>
              </section>
              <div id="note" class="note">A note with a <a id="link" href="#">link</a> and a border.</div>
              <div id="shadowed" class="shadow">Shadowed</div>
              <div id="turned" class="turned">Turned box</div>
              <div id="clipped" class="clipped"><p id="inner">Clipped content that goes on</p><p id="hidden-line">and on</p></div>
              <div id="round" class="round"></div>
              <ul id="list"><li id="li1">One</li><li id="li2">Two</li></ul>
              <div id="faded" class="faded">Faded <i id="em">text</i></div>
            </article>
            <footer id="footer">Footer</footer>
          </body>
        </html>
        """;

    private static readonly string[] s_pageIds =
        ["header", "title", "article", "section", "p1", "p2", "word", "p3", "note", "link", "shadowed", "turned", "clipped", "inner", "hidden-line", "round", "list", "li1", "li2", "faded", "em", "footer"];

    private const string LongText = "Second paragraph that now runs over a number of lines, as it has more words than fit the width of the page, and goes on.";

    public static TheoryData<string, Action<IDocument>> Changes => new()
    {
        { "a paragraph growing", document => document.GetElementById("p2")!.TextContent = LongText },
        { "a word growing", document => document.GetElementById("word")!.TextContent = LongText },
        { "a paragraph shrinking", document => document.GetElementById("p1")!.TextContent = "" },
        { "a text node changing", document => document.GetElementById("p3")!.FirstChild!.TextContent = LongText + " " + LongText },
        { "the last paragraph of a box growing", document => document.GetElementById("li2")!.TextContent = LongText },
        { "a box after the moved ones growing", document => document.GetElementById("footer")!.TextContent = LongText },
    };

    [Theory]
    [MemberData(nameof(Changes))]
    public async Task ABlockOnlyChangingItsHeightMovesTheBoxesAfterIt(string change, Action<IDocument> apply)
    {
        var (document, harness) = await ParseAsync(Page);
        harness.PrepareFrame();

        apply(document);

        AssertPatchedLikeFullLayout(document, harness, s_pageIds, expectPatched: true, change);
    }

    // a long list getting longer is laid out with the box around it that can stay as it is, if there is one
    [Theory]
    [InlineData("height: 200px; overflow: auto", "", true)]
    [InlineData("", "", true)]
    [InlineData("display: flex; flex-direction: column", "", true)]
    [InlineData("display: flex", "height: 300px; overflow: hidden", false)]
    public async Task ALongListGettingLongerIsLaidOutLikeThePage(string box, string item, bool expectPatched)
    {
        var rows = string.Concat(Enumerable.Range(0, 260).Select(index => $"<p>{index}</p>"));
        var (document, harness) = await ParseAsync(
            $"<!doctype html><body><div id='page'>{string.Concat(Enumerable.Repeat("<p>x</p>", 700))}</div>" +
            $"<div id='box' style='{box}'><div id='item' style='{item}'><div id='wrap'><div id='list'>{rows}</div></div></div></div><p id='after'>after</p>");
        harness.PrepareFrame();

        var row = document.CreateElement("p");
        row.TextContent = "one more";
        document.GetElementById("list")!.AppendChild(row);

        AssertPatchedLikeFullLayout(document, harness, ["page", "box", "item", "wrap", "list", "after"], expectPatched, box + "|" + item);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(120)]
    public async Task ChangesOneAfterAnotherMoveTheBoxesAfterThem(int scrollTop)
    {
        var (document, harness) = await ParseAsync(Page);
        var spacer = document.CreateElement("div");
        spacer.SetAttribute("style", "height: 2000px");
        document.Body!.AppendChild(spacer);
        document.DocumentElement.SetScrollTop(scrollTop);
        harness.PrepareFrame();
        Assert.Equal(scrollTop, document.DocumentElement.GetScrollTop());

        document.GetElementById("p2")!.TextContent = LongText;
        AssertPatchedLikeFullLayout(document, harness, s_pageIds, expectPatched: true, "first");

        document.GetElementById("p1")!.TextContent = LongText;
        AssertPatchedLikeFullLayout(document, harness, s_pageIds, expectPatched: true, "second");

        document.GetElementById("p2")!.TextContent = "Short again.";
        AssertPatchedLikeFullLayout(document, harness, s_pageIds, expectPatched: true, "third");

        // the moved boxes can be laid out on their own again
        document.GetElementById("link")!.TextContent = "longer link text that wraps";
        AssertPatchedLikeFullLayout(document, harness, s_pageIds, expectPatched: true, "fourth");
    }

    public static TheoryData<string, Action<IDocument>> ChangesTogether => new()
    {
        // the box laid out with it before, after it, inside what moves, or what moves itself
        { "a word before, then a paragraph", document => { document.GetElementById("title")!.TextContent = "Other"; document.GetElementById("p2")!.TextContent = LongText; } },
        { "a paragraph, then a word before", document => { document.GetElementById("p2")!.TextContent = LongText; document.GetElementById("title")!.TextContent = "Other"; } },
        { "a word in what moves, then a paragraph", document => { document.GetElementById("link")!.TextContent = "anchor"; document.GetElementById("p1")!.TextContent = LongText; } },
        { "a paragraph, then a word in what moves", document => { document.GetElementById("p1")!.TextContent = LongText; document.GetElementById("link")!.TextContent = "anchor"; } },
        { "a moved box, then a paragraph", document => { document.GetElementById("p3")!.TextContent = "Third one."; document.GetElementById("p2")!.TextContent = LongText; } },
        { "a paragraph, then a moved box", document => { document.GetElementById("p2")!.TextContent = LongText; document.GetElementById("p3")!.TextContent = "Third one."; } },
        { "two paragraphs growing", document => { document.GetElementById("p1")!.TextContent = LongText; document.GetElementById("p3")!.TextContent = LongText; } },
    };

    [Theory]
    [MemberData(nameof(ChangesTogether))]
    public async Task OtherChangesOfTheSameFrameAreLaidOutWhereTheBoxesMoved(string change, Action<IDocument> apply)
    {
        var (document, harness) = await ParseAsync(Page);
        harness.PrepareFrame();

        apply(document);

        var incremental = Describe(document, s_pageIds);
        var patched = harness.UpdateFrame();
        var expected = harness.PrepareFrame();
        Assert.Equal(Describe(document, s_pageIds), incremental);

        if (patched is not null)
        {
            Assert.Equal(expected.Rasterize().Data, patched.Rasterize().Data);
        }
        else
        {
            Assert.Equal("two paragraphs growing", change);
        }
    }

    public static TheoryData<string, string> Blockers => new()
    {
        // what is painted above the flow or placed by its own rules
        { "a positioned box after it", "<div id='after' style='position: relative; top: 4px'>After</div>" },
        { "an absolutely positioned box in a box after it", "<div id='after'>After <b style='position: absolute; left: 0'>x</b></div>" },
        { "a sticky box after it", "<div id='after' style='position: sticky; top: 0'>After</div>" },
        { "a float after it", "<div id='after' style='float: left; width: 40px'>After</div>" },
        { "an inline box after it", "<span id='after'>After</span>" },
        { "an inline-block after it", "<span id='after' style='display: inline-block'>After</span>" },
    };

    [Theory]
    [MemberData(nameof(Blockers))]
    public async Task WhatComesAfterTheBlockCanKeepItFromMovingIt(string change, string after)
    {
        var (document, harness) = await ParseAsync($$"""
            <html>
              <head><style>html, body { margin: 0; font-family: sans-serif; font-size: 14px; } p { margin: 4px 0; }</style></head>
              <body><p id="text">Text</p>{{after}}<p id="last">Last</p></body>
            </html>
            """);
        harness.PrepareFrame();

        document.GetElementById("text")!.TextContent = LongText;

        AssertPatchedLikeFullLayout(document, harness, ["text", "after", "last"], expectPatched: false, change);
    }

    public static TheoryData<string, string> Enclosing => new()
    {
        { "a background", "background: rgb(0, 200, 0)" },
        { "a border", "border-bottom: 2px solid rgb(0, 0, 0)" },
        { "a height", "height: 100px" },
        { "a min-height", "min-height: 10px" },
        { "a clip", "overflow: hidden" },
        { "a transform", "transform: translateX(4px)" },
        { "flex", "display: flex; flex-direction: column" },
    };

    [Theory]
    [MemberData(nameof(Enclosing))]
    public async Task ABoxAroundTheBlockPaintingByItsHeightIsLaidOutAgain(string change, string style)
    {
        var (document, harness) = await ParseAsync($$"""
            <html>
              <head><style>html, body { margin: 0; font-family: sans-serif; font-size: 14px; } p { margin: 4px 0; }</style></head>
              <body><div id="outer" style="{{style}}"><p id="text">Text</p><p id="next">Next</p></div><p id="last">Last</p></body>
            </html>
            """);
        harness.PrepareFrame();

        document.GetElementById("text")!.TextContent = LongText;

        var incremental = Describe(document, ["outer", "text", "next", "last"]);
        var patched = harness.UpdateFrame();
        var expected = harness.PrepareFrame();
        Assert.Equal(Describe(document, ["outer", "text", "next", "last"]), incremental);

        if (patched is not null)
        {
            Assert.Equal(expected.Rasterize().Data, patched.Rasterize().Data);
        }
    }

    [Fact]
    public async Task ABodyAsTallAsTheViewportGrowsTheCanvas()
    {
        // the canvas takes the background of the body, the root has its own
        var (document, harness) = await ParseAsync("""
            <html>
              <head><style>html, body { margin: 0; font-family: sans-serif; font-size: 14px; } body { background: rgb(250, 200, 0); } p { margin: 4px 0; }</style></head>
              <body><p id="text">Text</p><p id="last">Last</p></body>
            </html>
            """);
        harness.PrepareFrame();

        document.GetElementById("text")!.TextContent = string.Join(' ', Enumerable.Repeat(LongText, 40));

        AssertPatchedLikeFullLayout(document, harness, ["text", "last"], expectPatched: true, "taller than the viewport");

        document.GetElementById("text")!.TextContent = "Short";

        AssertPatchedLikeFullLayout(document, harness, ["text", "last"], expectPatched: true, "shorter again");
    }

    private static void AssertPatchedLikeFullLayout(IDocument document, IDomHarness harness, string[] ids, bool expectPatched, string change)
    {
        var incremental = Describe(document, ids);
        var patched = harness.UpdateFrame();
        // what could not be patched was laid out whole by reading the geometry, and the frame shows that layout
        Assert.NotNull(patched);
        Assert.True(expectPatched == patched.Metrics.IsIncremental, change);
        var expected = harness.PrepareFrame();
        Assert.False(expected.Metrics.IsIncremental);
        Assert.Equal(Describe(document, ids), incremental);
        Assert.Equal(expected.Rasterize().Data, patched.Rasterize().Data);
    }

    // compared in thousandths, as two full layouts already differ in the last bits of a float
    private static List<string> Describe(IDocument document, string[] ids) => ids.Select(id =>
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
