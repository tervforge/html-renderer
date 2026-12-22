using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;

namespace TervForge.HtmlRenderer.Tests;

public sealed class IntrinsicSizingConformanceTests
{
    [Fact]
    public async Task MinContentBlock_Card_MatchesTheWidestWordAndWrapsToMultipleLines()
    {
        var document = await ParseAsync("""
            <html><body style="margin:0; font:10px sans-serif">
              <div id="card" style="width:min-content">intrinsicwork alpha beta</div>
              <div id="word" style="display:inline-block">intrinsicwork</div>
              <div id="wrapped" style="white-space:nowrap">intrinsicwork<br>alpha beta</div>
            </body></html>
            """);

        AssertSameWidth(document, "word", "card");
        AssertSameHeight(document, "wrapped", "card");
        Assert.True(RectOf(document, "card").Height > RectOf(document, "word").Height);
    }

    [Fact]
    public async Task MaxContentBlock_Card_MatchesTheUnwrappedLineInASingleLine()
    {
        var document = await ParseAsync("""
            <html><body style="margin:0; font:10px sans-serif">
              <div id="card" style="width:max-content">intrinsicwork alpha beta</div>
              <div id="line" style="white-space:nowrap">intrinsicwork alpha beta</div>
              <div id="reference" style="display:inline-block; white-space:nowrap">intrinsicwork alpha beta</div>
            </body></html>
            """);

        AssertSameWidth(document, "reference", "card");
        AssertSameHeight(document, "line", "card");
    }

    [Fact]
    public async Task FitContentBlock_UsesMaxContentAvailableOrMinContentDependingOnItsContainer()
    {
        var document = await ParseAsync("""
            <html><body style="margin:0; font:10px sans-serif">
              <div id="wide" style="width:220px"><div id="wide-card" style="width:fit-content">intrinsicwork alpha beta</div></div>
              <div id="middle" style="width:90px"><div id="middle-card" style="width:fit-content">intrinsicwork alpha beta</div></div>
              <div id="narrow" style="width:40px"><div id="narrow-card" style="width:fit-content">intrinsicwork alpha beta</div></div>
              <div id="max-reference" style="display:inline-block; white-space:nowrap">intrinsicwork alpha beta</div>
              <div id="min-reference" style="display:inline-block">intrinsicwork</div>
            </body></html>
            """);

        Assert.Equal(220, RectOf(document, "wide").Width, 3);
        Assert.Equal(90, RectOf(document, "middle").Width, 3);
        Assert.Equal(40, RectOf(document, "narrow").Width, 3);

        AssertSameWidth(document, "max-reference", "wide-card");
        Assert.Equal(90, RectOf(document, "middle-card").Width, 3);
        AssertSameWidth(document, "min-reference", "narrow-card");
    }

    [Fact]
    public async Task Grid_ContentSizedTracks_MatchIntrinsicReferencesAndFitContentLimit()
    {
        var document = await ParseAsync("""
            <html><body style="margin:0; font:10px sans-serif">
              <div id="grid" style="display:grid; width:420px; grid-template-columns:min-content max-content fit-content(120px) 50px; column-gap:10px; justify-content:start">
                <div id="min-column">intrinsicwork alpha beta</div>
                <div id="max-column">intrinsicwork alpha beta</div>
                <div id="fit-column">extraordinary alpha beta gamma delta</div>
                <div id="fixed-column"></div>
              </div>
              <div id="min-reference" style="display:inline-block">intrinsicwork</div>
              <div id="max-reference" style="display:inline-block; white-space:nowrap">intrinsicwork alpha beta</div>
            </body></html>
            """);

        Assert.Equal(420, RectOf(document, "grid").Width, 3);
        AssertSameWidth(document, "min-reference", "min-column");
        AssertSameWidth(document, "max-reference", "max-column");
        Assert.Equal(120, RectOf(document, "fit-column").Width, 3);
        Assert.Equal(50, RectOf(document, "fixed-column").Width, 3);

        var minColumn = RectOf(document, "min-column");
        var maxColumn = RectOf(document, "max-column");
        var fitColumn = RectOf(document, "fit-column");
        Assert.Equal(minColumn.Width + 10, maxColumn.Left, 3);
        Assert.Equal(maxColumn.Left + maxColumn.Width + 10, fitColumn.Left, 3);
        Assert.Equal(fitColumn.Left + fitColumn.Width + 10, RectOf(document, "fixed-column").Left, 3);
    }

    [Fact]
    public async Task FixedWidthBoxes_KeepTheirExactWidthBesideIntrinsicContent()
    {
        var document = await ParseAsync("""
            <html><body style="margin:0; font:10px sans-serif">
              <div id="fixed" style="width:120px">intrinsicwork alpha beta gamma delta</div>
              <div id="single-line" style="white-space:nowrap">intrinsicwork alpha beta gamma delta</div>
              <div id="grid" style="display:grid; width:260px; grid-template-columns:50px 120px; column-gap:10px; justify-content:start">
                <div id="fixed-track">intrinsicwork alpha beta</div>
                <div id="fixed-track-second">intrinsicwork alpha beta</div>
              </div>
            </body></html>
            """);

        AssertRect(document, "fixed", left: 0, top: 0, width: 120);
        Assert.Equal(50, RectOf(document, "fixed-track").Width, 3);
        Assert.Equal(120, RectOf(document, "fixed-track-second").Width, 3);
        Assert.Equal(60, RectOf(document, "fixed-track-second").Left, 3);
        Assert.True(RectOf(document, "fixed").Height > RectOf(document, "single-line").Height);
    }

    private static (double Left, double Top, double Width, double Height) RectOf(IDocument document, string id)
    {
        var rect = document.GetElementById(id)!.GetBoundingClientRect();
        return (rect.Left, rect.Top, rect.Width, rect.Height);
    }

    private static void AssertRect(IDocument document, string id, double left, double top, double width)
    {
        var rect = RectOf(document, id);
        Assert.Equal(left, rect.Left, 3);
        Assert.Equal(top, rect.Top, 3);
        Assert.Equal(width, rect.Width, 3);
    }

    private static void AssertSameWidth(IDocument document, string expectedId, string actualId) =>
        Assert.Equal(RectOf(document, expectedId).Width, RectOf(document, actualId).Width, 3);

    private static void AssertSameHeight(IDocument document, string expectedId, string actualId) =>
        Assert.Equal(RectOf(document, expectedId).Height, RectOf(document, actualId).Height, 3);

    private static async Task<IDocument> ParseAsync(string html)
    {
        var context = BrowsingContext.New(Configuration.Default
            .WithCss()
            .WithRenderDevice(new DefaultRenderDevice
            {
                ViewPortWidth = 200,
                ViewPortHeight = 200,
                DeviceWidth = 200,
                DeviceHeight = 200,
                FontSize = 16,
            }));

        return await context.OpenAsync(request => request.Content(html));
    }
}
