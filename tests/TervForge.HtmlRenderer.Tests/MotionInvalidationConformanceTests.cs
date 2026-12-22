using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer.Tests;

public sealed class MotionInvalidationConformanceTests
{
    [Fact]
    public async Task OpacityTransition_AdvancingTheClockRepaintsEachFrame()
    {
        var fixture = new MotionInvalidationFixture();
        var (document, harness) = await fixture.CreateSutAsync("""
            #target { opacity: 0; transition: opacity 1s linear; }
            #target.on { opacity: 1; }
            """);
        var target = document.GetElementById("target")!;

        var initial = harness.PrepareFrame();
        target.ClassList.Add("on");
        harness.PrepareFrame();

        harness.AdvanceTime(TimeSpan.FromMilliseconds(250));
        var quarter = harness.PrepareFrame();
        var quarterOpacity = fixture.Opacity(document);
        harness.AdvanceTime(TimeSpan.FromMilliseconds(250));
        var halfway = harness.PrepareFrame();
        var halfwayOpacity = fixture.Opacity(document);
        harness.AdvanceTime(TimeSpan.FromMilliseconds(500));
        var final = harness.PrepareFrame();
        var finalOpacity = fixture.Opacity(document);

        Assert.False(initial.IsAnimating);
        Assert.True(quarter.IsAnimating);
        Assert.True(halfway.IsAnimating);
        Assert.False(final.IsAnimating);
        Assert.Equal(0.25f, quarterOpacity, precision: 2);
        Assert.Equal(0.5f, halfwayOpacity, precision: 2);
        Assert.Equal(1f, finalOpacity, precision: 2);
        Assert.NotEqual(initial.Rasterize().Data, quarter.Rasterize().Data);
        Assert.NotEqual(quarter.Rasterize().Data, halfway.Rasterize().Data);
        Assert.NotEqual(halfway.Rasterize().Data, final.Rasterize().Data);
    }

    [Fact]
    public async Task TransformAnimation_AdvancingTheClockRepaintsEachFrame()
    {
        var fixture = new MotionInvalidationFixture();
        var (document, harness) = await fixture.CreateSutAsync("""
            @keyframes slide { from { transform: translateX(0px); } to { transform: translateX(80px); } }
            #target { animation: slide 1s linear forwards; }
            """);

        var initial = harness.PrepareFrame();
        var initialTransform = fixture.Transform(document);
        harness.AdvanceTime(TimeSpan.FromMilliseconds(250));
        var quarter = harness.PrepareFrame();
        var quarterTransform = fixture.Transform(document);
        harness.AdvanceTime(TimeSpan.FromMilliseconds(250));
        var halfway = harness.PrepareFrame();
        var halfwayTransform = fixture.Transform(document);
        harness.AdvanceTime(TimeSpan.FromMilliseconds(250));
        var threeQuarter = harness.PrepareFrame();
        var threeQuarterTransform = fixture.Transform(document);
        harness.AdvanceTime(TimeSpan.FromMilliseconds(250));
        var final = harness.PrepareFrame();
        var finalTransform = fixture.Transform(document);

        Assert.Equal(0f, initialTransform.E, precision: 2);
        Assert.Equal(20f, quarterTransform.E, precision: 2);
        Assert.Equal(40f, halfwayTransform.E, precision: 2);
        Assert.Equal(60f, threeQuarterTransform.E, precision: 2);
        Assert.Equal(80f, finalTransform.E, precision: 2);
        Assert.True(initial.IsAnimating);
        Assert.True(quarter.IsAnimating);
        Assert.True(halfway.IsAnimating);
        Assert.True(threeQuarter.IsAnimating);
        Assert.False(final.IsAnimating);
        Assert.NotEqual(initial.Rasterize().Data, quarter.Rasterize().Data);
        Assert.NotEqual(quarter.Rasterize().Data, halfway.Rasterize().Data);
        Assert.NotEqual(halfway.Rasterize().Data, threeQuarter.Rasterize().Data);
        Assert.NotEqual(threeQuarter.Rasterize().Data, final.Rasterize().Data);
    }

    [Fact]
    public async Task AnimationRemovedWhileRunning_SettlesOnBaseStyleWithoutStaleFrames()
    {
        var fixture = new MotionInvalidationFixture();
        var (document, harness) = await fixture.CreateSutAsync("""
            @keyframes fade { from { opacity: 0; } to { opacity: 1; } }
            #target { opacity: .25; animation: fade 1s linear; }
            """);
        var target = document.GetElementById("target")!;

        harness.PrepareFrame();
        harness.AdvanceTime(TimeSpan.FromMilliseconds(400));
        var running = harness.PrepareFrame();
        target.SetAttribute("style", "width: 40px; height: 20px; background: red; opacity: .25");
        var settled = harness.PrepareFrame();

        harness.AdvanceTime(TimeSpan.FromSeconds(2));
        var afterClock = harness.PrepareFrame();

        Assert.True(running.IsAnimating);
        Assert.False(settled.IsAnimating);
        Assert.False(afterClock.IsAnimating);
        Assert.Equal(.25f, fixture.Opacity(document), precision: 2);
        Assert.Equal(settled.Rasterize().Data, afterClock.Rasterize().Data);
    }
}

internal sealed class MotionInvalidationFixture
{
    private static readonly DefaultRenderDevice Device = new()
    {
        ViewPortWidth = 160,
        ViewPortHeight = 100,
        FontSize = 16,
    };

    public async Task<(IDocument Document, IDomHarness Harness)> CreateSutAsync(string css)
    {
        var context = BrowsingContext.New(Configuration.Default.WithCss().WithRenderDevice(Device));
        var document = await context.OpenAsync(request => request.Content($$"""
            <!doctype html>
            <html><head><style>
                html, body { margin: 0; padding: 0; }
                {{css}}
            </style></head><body>
                <div id="target" style="width: 40px; height: 20px; background: red"></div>
            </body></html>
            """));
        return (document, document.Context.GetDomHarness());
    }

    public float Opacity(IDocument document) =>
        Assert.Single(new HtmlRenderer().BuildDisplayList(document, Device).Commands.OfType<PushOpacityCommand>()).Alpha;

    public RenderTransform2D Transform(IDocument document) =>
        Assert.Single(new HtmlRenderer().BuildDisplayList(document, Device).Commands.OfType<PushTransformCommand>()).Transform;
}
