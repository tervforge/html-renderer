using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer.Tests;

/// <summary>
/// The cells of a table of an automatic height are laid out once, row after row, at the top of
/// their row: a cell as tall as its row, or whose own box only grows to it, keeps that layout,
/// and only a cell whose content moves down in its row (or the cells after it) is laid out again
/// at the row's height, instead of every cell being measured by a trial layout first (see
/// HtmlRenderer.LayoutTable). Either way the page looks the same.
/// </summary>
public sealed class TableCellsLaidOutOnceTests
{
    private static string Page(string tableStyle = "", string extraRow = "", string cellStyle = "", bool inlineTable = true) => $$"""
        <html>
          <head>
            <style>
              html, body { margin: 0; padding: 0; font-family: sans-serif; font-size: 14px; }
              table { border-spacing: 2px; background: rgb(230, 250, 230); {{tableStyle}} }
              td, th { padding: 2px; background: rgb(250, 240, 200); {{cellStyle}} }
              .big { font-size: 22px; }
              .arrow { width: 10px; height: 10px; margin: 3px 2px 6px; background: rgb(150, 150, 150); }
              .collapse { border-collapse: collapse; }
              .collapse td { border: 1px solid rgb(0, 0, 0); }
            </style>
          </head>
          <body>
            <table id="news">
              <colgroup><col style="background: rgb(200, 200, 250)"><col><col></colgroup>
              <tr id="r1"><td id="rank" style="vertical-align: top">1.</td><td id="vote" style="vertical-align: top"><div class="arrow"></div></td><td id="title">A title that runs over the width of the narrow cell</td></tr>
              <tr id="r2" style="background: rgb(250, 200, 200)"><td id="empty" colspan="2"></td><td id="sub" style="font-size: 10px">12 points by someone 3 hours ago</td></tr>
              <tr id="r3"><td id="base1">small</td><td id="base2" class="big" style="vertical-align: baseline">Big</td><td id="base3" style="vertical-align: baseline">base</td></tr>
              <tr id="r4" style="height: 40px"><td id="tall1" style="vertical-align: bottom">bottom</td><td id="tall2" style="border: 3px solid rgb(0, 0, 200)">two</td><td id="tall3">three</td></tr>
              <tr id="r5"><td id="nest" colspan="3"><table id="inner"><tr><td id="i1" style="vertical-align: top">one</td><td id="i2">two lines of text in the inner cell</td></tr></table></td></tr>
              {{extraRow}}
            </table>
            {{(inlineTable ? InlineTable : "")}}
            <table id="grid" class="collapse"><tr><td id="g1">one</td><td id="g2">two words</td></tr><tr><td id="g3" style="visibility: hidden">hidden</td><td id="g4"></td></tr></table>
            <p id="after">After the tables.</p>
          </body>
        </html>
        """;

    // an inline table is measured for its line as any atomic inline is
    private const string InlineTable = """<p id="line">Before <table id="inline" style="display: inline-table"><tr><td id="l1">a</td><td id="l2" class="big">b</td></tr></table> after.</p>""";

    private static readonly string[] s_ids =
    [
        "news", "r1", "rank", "vote", "title", "r2", "empty", "sub", "r3", "base1", "base2", "base3", "r4", "tall1", "tall2", "tall3",
        "r5", "nest", "inner", "i1", "i2", "x1", "x2", "half", "line", "inline", "l1", "l2", "grid", "g1", "g2", "g3", "g4", "after",
    ];

    // a table of a definite height measures its cells first; one smaller than its rows changes nothing else
    private const string Measured = "height: 1px;";

    [Fact]
    public async Task TheCellsOfATableAreLaidOutOnce()
    {
        var (document, harness) = await ParseAsync(Page(inlineTable: false));

        var frame = harness.PrepareFrame();

        Assert.Equal(0, frame.Metrics.TrialLayouts);

        // a cell at the top of a taller row grows to it, one in its middle has its content moved down
        var rank = document.GetElementById("rank")!.GetBoundingClientRect();
        var vote = document.GetElementById("vote")!.GetBoundingClientRect();
        var title = document.GetElementById("title")!;
        Assert.Equal(title.GetBoundingClientRect().Height, rank.Height, 3);
        Assert.Equal(title.GetBoundingClientRect().Height, vote.Height, 3);
        Assert.True(rank.Height > 30f, $"{rank.Height}");

        var empty = document.GetElementById("empty")!.GetBoundingClientRect();
        Assert.Equal(document.GetElementById("sub")!.GetBoundingClientRect().Height, empty.Height, 3);
    }

    [Fact]
    public async Task CellsLaidOutOnceLookAsWhenMeasuredFirst()
    {
        var (once, onceHarness) = await ParseAsync(Page());
        var (measured, measuredHarness) = await ParseAsync(Page(tableStyle: Measured));

        var onceFrame = onceHarness.PrepareFrame();
        var measuredFrame = measuredHarness.PrepareFrame();

        // the inline table alone
        Assert.Equal(1, onceFrame.Metrics.TrialLayouts);
        Assert.True(measuredFrame.Metrics.TrialLayouts > 10);
        Assert.Equal(Describe(measured), Describe(once));
        Assert.True(measuredFrame.Rasterize().Data.SequenceEqual(onceFrame.Rasterize().Data));
    }

    [Fact]
    public async Task ACellWhoseContentReadsItsHeightIsMeasuredFirst()
    {
        const string row = "<tr><td id='x1' style='height: 60px'>tall</td><td id='x2'><div id='half' style='height: 50%; background: rgb(0, 0, 255)'>half</div></td><td>c</td></tr>";
        var (once, onceHarness) = await ParseAsync(Page(extraRow: row));
        var (measured, measuredHarness) = await ParseAsync(Page(tableStyle: Measured, extraRow: row));

        Assert.True(onceHarness.PrepareFrame().Metrics.TrialLayouts > 0);
        measuredHarness.PrepareFrame();

        Assert.Equal(Describe(measured), Describe(once));
    }

    [Theory]
    [InlineData("position: relative")]
    [InlineData("overflow: hidden")]
    [InlineData("opacity: 0.5")]
    [InlineData("min-height: 30px")]
    [InlineData("max-height: 10px")]
    [InlineData("columns: 2")]
    public async Task CellsWhoseBoxesDoMoreThanPaintLookAsWhenMeasuredFirst(string style)
    {
        var (once, onceHarness) = await ParseAsync(Page(cellStyle: style));
        var (measured, measuredHarness) = await ParseAsync(Page(tableStyle: Measured, cellStyle: style));

        var onceFrame = onceHarness.PrepareFrame();
        var measuredFrame = measuredHarness.PrepareFrame();

        Assert.Equal(Describe(measured), Describe(once));
        Assert.True(measuredFrame.Rasterize().Data.SequenceEqual(onceFrame.Rasterize().Data), style);
    }

    [Fact]
    public async Task ARowCutOffAtTheViewportIsStillAsTallAsItsCells()
    {
        // the viewport ends inside the first row, where content below it is not laid out
        var (document, _) = await ParseAsync(Page(), viewportHeight: 20);
        var device = document.Context.GetService<IRenderDevice>()!;

        var displayList = new HtmlRenderer().BuildDisplayList(document, device);

        var expected = document.GetElementById("title")!.GetBoundingClientRect();
        var cellBackgrounds = displayList.Commands.OfType<FillRectCommand>()
            .Where(command => command.Paint is RenderColorPaint { Color: { R: 250, G: 240, B: 200 } })
            .ToList();
        Assert.True(cellBackgrounds.Count >= 3);
        Assert.All(cellBackgrounds.Take(3), command => Assert.Equal(expected.Height, command.Rect.Height, 2));
    }

    [Fact]
    public async Task ATextChangeInACellLaidOutOnceLooksAsAFullLayout()
    {
        var (document, harness) = await ParseAsync(Page());
        harness.PrepareFrame();

        document.GetElementById("i2")!.TextContent = "now a good deal more text in the inner cell, over more lines than before";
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
                ViewPortWidth = 320,
                ViewPortHeight = viewportHeight,
                DeviceWidth = 320,
                DeviceHeight = viewportHeight,
                FontSize = 16,
            }));
        var document = await context.OpenAsync(request => request.Content(html));
        return (document, context.GetDomHarness());
    }
}
