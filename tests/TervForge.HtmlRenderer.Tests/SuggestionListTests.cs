namespace TervForge.HtmlRenderer.Tests;

using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;

/// <summary>
/// What a search box with suggestions changes on every key typed: the list of suggestions written
/// anew (its options told apart by ids, data and accessibility attributes) and the attributes of
/// scripts. The frames laid out from these changes alone show what a full layout shows.
/// </summary>
public sealed class SuggestionListTests
{
    private const string Page = """
        <style>
          body { margin: 0; font: 16px sans-serif }
          .box { position: relative; display: flex; align-items: center; gap: 8px; width: 300px; margin: 20px; border: 1px solid #888 }
          .box input { flex: 1; border: 0; font: inherit }
          #sugg { position: absolute; left: 0; right: 0; top: 100%; margin: 0; padding: 4px 0; list-style: none; background: #fff }
          #sugg li { display: flex; align-items: center; gap: 6px; padding: 2px 8px }
          #sugg .ic { width: 10px; height: 10px; background: rgb(0, 0, 200) }
          /* rules that tell options apart by what is otherwise left out of their kind */
          #s2 { color: rgb(255, 0, 0) }
          li[data-kind="ad"] { background: rgb(255, 255, 0) }
          li[aria-selected="true"] .ic { background: rgb(0, 160, 0) }
          input[aria-expanded="true"] { background: rgb(230, 230, 230) }
          .count::after { content: attr(data-n) }
        </style>
        <div class="box"><input value="kad" aria-expanded="false"><span class="count" data-n="0"></span><ul id="sugg"></ul></div>
        <p id="flow">The results of the search come here.</p>
        """;

    private static readonly string[] Words = ["kadoty", "kadoty browser", "kadoty github", "kadoty release", "kadoty vs chrome", "kadoty on linux"];

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public async Task SuggestionsWrittenAnewShowWhatAFullLayoutShows(int selected)
    {
        var (document, harness) = await ParseAsync(Page);
        harness.PrepareFrame();
        var list = document.GetElementById("sugg")!;

        list.InnerHtml = string.Concat(Words.Select((word, i) =>
            $"""<li id="s{i}" role="option" tabindex="-1" aria-selected="{(i == selected ? "true" : "false")}" data-index="{i}"{(i == 4 ? " data-kind=\"ad\"" : "")}><span class="ic"></span><span><b>kad</b>{word[3..]}</span></li>"""));

        var patched = harness.UpdateFrame();
        Assert.NotNull(patched);
        Assert.True(patched!.Metrics.IsIncremental, patched.Metrics.ToString());
        var expected = harness.PrepareFrame();
        Assert.False(expected.Metrics.IsIncremental);
        Assert.Equal(expected.Rasterize().Data, patched.Rasterize().Data);
    }

    [Theory]
    [InlineData("data-len", "3")]
    [InlineData("aria-activedescendant", "s1")]
    [InlineData("role", "searchbox")]
    [InlineData("tabindex", "2")]
    public async Task AnAttributeNoRuleReadsLaysOutNothing(string name, string value)
    {
        var (document, harness) = await ParseAsync(Page);
        var frame = harness.PrepareFrame();

        document.QuerySelector("input")!.SetAttribute(name, value);
        document.GetElementById("flow")!.SetAttribute(name, value);

        var patched = harness.UpdateFrame();
        Assert.True(ReferenceEquals(frame, patched), patched?.Metrics.ToString());
    }

    [Theory]
    // matched by a rule of the page
    [InlineData("input", "aria-expanded", "true")]
    // read by `attr()`
    [InlineData(".count", "data-n", "6")]
    public async Task AnAttributeARuleReadsShowsWhatAFullLayoutShows(string selector, string name, string value)
    {
        var (document, harness) = await ParseAsync(Page);
        var frame = harness.PrepareFrame();

        document.QuerySelector(selector)!.SetAttribute(name, value);

        var patched = harness.UpdateFrame();
        Assert.NotNull(patched);
        Assert.NotEqual(frame.Rasterize().Data, patched!.Rasterize().Data);
        Assert.Equal(harness.PrepareFrame().Rasterize().Data, patched.Rasterize().Data);
    }

    private static async Task<(IDocument Document, IDomHarness Harness)> ParseAsync(string html)
    {
        var context = BrowsingContext.New(Configuration.Default
            .WithCss()
            .WithRenderDevice(new DefaultRenderDevice
            {
                ViewPortWidth = 400,
                ViewPortHeight = 300,
                DeviceWidth = 400,
                DeviceHeight = 300,
                FontSize = 16,
            }));
        var document = await context.OpenAsync(request => request.Content(html));
        return (document, context.GetDomHarness());
    }
}
