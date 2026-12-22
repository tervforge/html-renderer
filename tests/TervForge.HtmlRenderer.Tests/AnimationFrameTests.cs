using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer.Tests;

/// <summary>
/// The frames of a page whose animations or transitions run, as the clock moves on: the boxes
/// of animated elements are painted again, without laying out the page, and the frames show
/// what a layout at the same time shows.
/// </summary>
public sealed class AnimationFrameTests
{
    private static readonly DefaultRenderDevice Device = new() { ViewPortWidth = 300, ViewPortHeight = 200, FontSize = 16 };

    private const string Page = """
        <p>Some text before</p>
        <div id="box">Loading</div>
        <p>Some text after, which the animation does not move</p>
        <div class="row"><span>one</span> <span>two</span> <span>three</span></div>
        """;

    [Theory]
    [InlineData("@keyframes spin { to { transform: rotate(360deg) } } #box { width: 40px; height: 40px; border: 4px solid rgb(200, 200, 200); border-top-color: rgb(0, 0, 200); border-radius: 50%; animation: spin 1s linear infinite }")]
    [InlineData("@keyframes pulse { 50% { opacity: .2 } } #box { width: 80px; height: 30px; background: rgb(0, 0, 200); animation: pulse 1s ease-in-out infinite }")]
    [InlineData("@keyframes glow { to { background-color: rgb(250, 200, 0); border-color: rgb(200, 0, 0) } } #box { width: 80px; height: 30px; border: 3px solid black; background: white; animation: glow 1s infinite alternate }")]
    [InlineData("@keyframes text { to { color: rgb(200, 0, 0) } } #box { height: 30px; animation: text 1s infinite alternate }")]
    [InlineData("@keyframes slide { from { transform: translateX(0) scale(1) } to { transform: translateX(150px) scale(1.5) } } #box { width: 30px; height: 30px; background: rgb(0, 150, 0); animation: slide 700ms ease infinite alternate }")]
    public async Task AnAnimationOfHowABoxIsPaintedPaintsItsFramesWithoutALayout(string css)
    {
        var (_, patchedHarness) = await OpenAsync(css);
        var (_, laidOutHarness) = await OpenAsync(css);
        var first = patchedHarness.PrepareFrame();
        laidOutHarness.PrepareFrame();
        var changed = false;

        for (var step = 0; step < 8; step++)
        {
            patchedHarness.AdvanceTime(TimeSpan.FromMilliseconds(130));
            laidOutHarness.AdvanceTime(TimeSpan.FromMilliseconds(130));
            var patched = patchedHarness.UpdateFrame();

            Assert.NotNull(patched);
            Assert.True(patched!.Metrics.IsIncremental);
            Assert.Equal(0, patched.Metrics.Boxes - first.Metrics.Boxes);
            Assert.True(patched.IsAnimating);
            Assert.Equal(laidOutHarness.PrepareFrame().Rasterize().Data, patched.Rasterize().Data);
            changed |= !first.Rasterize().Data.AsSpan().SequenceEqual(patched.Rasterize().Data);
        }

        Assert.True(changed);
    }

    // a transition starts from no transform at all (no scope to paint under yet), and an
    // animation that moves boxes is laid out: the frames still show what a layout does
    [Theory]
    [InlineData("#box { width: 40px; height: 40px; background: rgb(0, 0, 200); transition: transform 1s linear } #box.on { transform: rotate(45deg) translateX(30px) }")]
    [InlineData("#box { width: 40px; height: 40px; background: rgb(0, 0, 200); opacity: 1; transition: opacity 1s linear } #box.on { opacity: .1 }")]
    [InlineData("@keyframes text { to { color: rgb(200, 0, 0) } } #box { height: 30px; animation: text 1s infinite alternate } #box::after { content: ' more' }")]
    [InlineData("@keyframes grow { to { height: 90px } } #box { width: 40px; height: 20px; background: rgb(0, 0, 200); animation: grow 1s linear infinite alternate } #box.on { width: 50px }")]
    public async Task FramesOfAnimationsThatAreLaidOutShowWhatALayoutShows(string css)
    {
        var (patchedDocument, patchedHarness) = await OpenAsync(css);
        var (laidOutDocument, laidOutHarness) = await OpenAsync(css);
        patchedHarness.PrepareFrame();
        laidOutHarness.PrepareFrame();
        patchedDocument.GetElementById("box")!.ClassList.Add("on");
        laidOutDocument.GetElementById("box")!.ClassList.Add("on");

        for (var step = 0; step < 8; step++)
        {
            var patched = patchedHarness.UpdateFrame() ?? patchedHarness.PrepareFrame();
            Assert.Equal(laidOutHarness.PrepareFrame().Rasterize().Data, patched.Rasterize().Data);
            patchedHarness.AdvanceTime(TimeSpan.FromMilliseconds(170));
            laidOutHarness.AdvanceTime(TimeSpan.FromMilliseconds(170));
        }
    }

    // keyframes without a start (or an end) go from (or to) the element's own value, as with
    // the most common spinner, `@keyframes spin { to { transform: rotate(360deg) } }`
    [Theory]
    [InlineData("to { transform: rotate(360deg) }", "transform", "rotate(90deg)")]
    [InlineData("from { transform: rotate(-90deg) }", "transform", "rotate(-67.5deg)")]
    [InlineData("to { opacity: 0 }", "opacity", "0.75")]
    [InlineData("50% { opacity: 0 }", "opacity", "0.5")]
    [InlineData("to { color: rgb(200, 0, 0) }", "color", "rgba(50, 0, 0, 1)")]
    public async Task KeyframesWithoutAStartOrEndTakeTheValueOfTheElement(string keyframes, string property, string expected)
    {
        var (document, harness) = await OpenAsync($"@keyframes k {{ {keyframes} }} #box {{ animation: k 1s linear infinite }}");
        harness.PrepareFrame();

        harness.AdvanceTime(TimeSpan.FromMilliseconds(250));

        Assert.Equal(expected, harness.GetAnimatedValue(document.GetElementById("box")!, property));
    }

    [Fact]
    public async Task APatchedFrameTellsTheEventsOfTheAnimation()
    {
        var (document, harness) = await OpenAsync("@keyframes fade { from { opacity: 0 } to { opacity: 1 } } #box { height: 20px; animation: fade 100ms linear 2 }");
        var events = new List<string>();

        foreach (var type in new[] { "animationstart", "animationiteration", "animationend" })
        {
            document.GetElementById("box")!.AddEventListener(type, (_, ev) => events.Add(ev.Type));
        }

        harness.PrepareFrame();
        RenderedFrame? frame = null;

        for (var step = 0; step < 5; step++)
        {
            harness.AdvanceTime(TimeSpan.FromMilliseconds(60));
            frame = harness.UpdateFrame();
            Assert.NotNull(frame);
        }

        Assert.Equal(["animationstart", "animationiteration", "animationend"], events);
        Assert.False(frame!.IsAnimating);
    }

    // geometry read by script follows the clock, too
    [Fact]
    public async Task GeometryReadAfterTheClockMovedIsOfTheAnimatedBoxes()
    {
        var (document, harness) = await OpenAsync("@keyframes grow { from { height: 10px } to { height: 110px } } #box { animation: grow 1s linear }");
        var box = document.GetElementById("box")!;
        harness.PrepareFrame();

        harness.AdvanceTime(TimeSpan.FromMilliseconds(500));

        Assert.Equal(60, box.GetBoundingClientRect().Height, 0.5);
    }

    private static async Task<(IDocument Document, IDomHarness Harness)> OpenAsync(string css)
    {
        var configuration = Configuration.Default.WithCss().WithRenderDevice(Device);
        var context = BrowsingContext.New(configuration);
        var document = await context.OpenAsync(request => request.Content($$"""
            <html><head><style>html, body { margin: 0; padding: 0; font: 14px sans-serif } {{css}}</style></head>
            <body>{{Page}}</body></html>
            """));
        return (document, document.Context.GetDomHarness());
    }
}
