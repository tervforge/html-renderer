using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.Rendering;
using TervForge.HtmlRenderer.Skia;

namespace TervForge.HtmlRenderer.Tests;

/// <summary>
/// Paint and default-style differences from Chrome found by rendering the same pages in both:
/// 3D and double borders, the order floats paint in, the default style sheet, the theme look of
/// text fields and buttons, the baseline of a text area and Chrome's rounding of font heights on
/// Linux. The colors and sizes are the ones Chrome 158 paints.
/// </summary>
public sealed class ChromeParityPaintTests
{
    private static readonly RenderColor Gray = new(0x88, 0x88, 0x88);
    private static readonly RenderColor DarkGray = new(52, 52, 52);
    private static readonly RenderColor LightGray = new(221, 221, 221);

    [Theory]
    [InlineData("inset", true)]
    [InlineData("outset", false)]
    public async Task InsetAndOutset_ShadeTheEdgesAsChromeDoes(string style, bool topIsDark)
    {
        var rings = await PaintBorderAsync($"border:10px {style} #888");

        // top, right, bottom, left
        Assert.Equal(4, rings.Count);
        Assert.Equal(topIsDark ? DarkGray : LightGray, rings[0].Color);
        Assert.Equal(topIsDark ? LightGray : DarkGray, rings[1].Color);
        Assert.Equal(topIsDark ? LightGray : DarkGray, rings[2].Color);
        Assert.Equal(topIsDark ? DarkGray : LightGray, rings[3].Color);
    }

    [Theory]
    [InlineData("groove", true)]
    [InlineData("ridge", false)]
    public async Task GrooveAndRidge_SplitEachEdgeIntoAWholePixelOuterHalf(string style, bool outerTopIsDark)
    {
        var rings = await PaintBorderAsync($"border:7px {style} #888");

        Assert.Equal(8, rings.Count);
        Assert.Equal(outerTopIsDark ? DarkGray : LightGray, rings[0].Color);
        Assert.Equal(outerTopIsDark ? LightGray : DarkGray, rings[1].Color);
        // the outer half of a 7px edge is 4px, as in Chrome
        Assert.Equal(4f, rings[0].Inner.Y - rings[0].Outer.Y, 0.001f);
        Assert.Equal(outerTopIsDark ? LightGray : DarkGray, rings[2].Color);
    }

    [Theory]
    [InlineData("#000", 84, 168)]
    [InlineData("#fff", 171, 255)]
    [InlineData("#c00", 120, 255)]
    [InlineData("#222", 0, 118)]
    public async Task ShadesOf3DBorders_AreChromes(string color, int dark, int light)
    {
        var rings = await PaintBorderAsync($"border:10px inset {color}");

        Assert.Equal(dark, Math.Max(rings[0].Color.R, Math.Max(rings[0].Color.G, rings[0].Color.B)));
        Assert.Equal(light, Math.Max(rings[2].Color.R, Math.Max(rings[2].Color.G, rings[2].Color.B)));
    }

    [Theory]
    [InlineData(8, 3f, 3f)]
    [InlineData(7, 2f, 2f)]
    [InlineData(4, 1f, 1f)]
    public async Task DoubleBorder_SplitsWholePixels(int width, float outer, float inner)
    {
        var document = await ParseAsync($"<html><body style='margin:0'><div style='width:40px;height:40px;border:{width}px double #333'></div></body></html>");

        var bands = BuildDisplayList(document).Commands.OfType<FillRectCommand>()
            .Where(fill => fill.Color == new RenderColor(0x33, 0x33, 0x33) && fill.Rect.Width > 40f && fill.Rect.Y < width).ToList();

        Assert.Equal(2, bands.Count);
        Assert.Equal(outer, bands[0].Rect.Height, 0.001f);
        Assert.Equal(inner, bands[1].Rect.Height, 0.001f);
        Assert.Equal(width - inner, bands[1].Rect.Y, 0.001f);
    }

    [Fact]
    public async Task Float_PaintsAboveTheBackgroundOfTheBlockBesideIt()
    {
        var document = await ParseAsync("""
            <html><body style="margin:0">
              <div style="float:left;width:50px;height:50px;background:rgb(255,0,0)"></div>
              <div style="background:rgb(204,204,204);height:30px">text</div>
            </body></html>
            """);

        var commands = BuildDisplayList(document).Commands;

        Assert.True(IndexOfFill(commands, new RenderColor(255, 0, 0)) > IndexOfFill(commands, new RenderColor(204, 204, 204)));
    }

    [Fact]
    public async Task Float_OverflowingItsBlock_PaintsAboveTheBackgroundOfTheNextBlock()
    {
        var document = await ParseAsync("""
            <html><body style="margin:0">
              <div id="wrap"><div style="float:left;width:50px;height:50px;background:rgb(0,0,255)"></div>short</div>
              <div style="background:rgb(204,204,204);height:30px">next</div>
              <div style="position:relative;background:rgb(0,128,0);height:40px;margin-top:-40px;width:20px"></div>
            </body></html>
            """);

        var commands = BuildDisplayList(document).Commands;
        var floatIndex = IndexOfFill(commands, new RenderColor(0, 0, 255));

        Assert.True(floatIndex > IndexOfFill(commands, new RenderColor(204, 204, 204)));
        // a positioned box still paints above it
        Assert.True(IndexOfFill(commands, new RenderColor(0, 128, 0)) > floatIndex);
    }

    [Fact]
    public async Task Float_WithNothingPaintedOverIt_KeepsItsPlace()
    {
        var document = await ParseAsync("""
            <html><body style="margin:0">
              <div><div style="float:left;width:50px;height:20px;background:rgb(0,0,255)"></div>short</div>
              <div style="clear:both;background:rgb(204,204,204);height:30px">next</div>
            </body></html>
            """);

        var commands = BuildDisplayList(document).Commands;

        Assert.True(IndexOfFill(commands, new RenderColor(0, 0, 255)) < IndexOfFill(commands, new RenderColor(204, 204, 204)));
    }

    [Fact]
    public async Task Float_InAStickyHeader_ScrollsWithTheHeaderAndLeavesTheNextBlockInPlace()
    {
        // a float overflowing a sticky header stays in it: the commands after the header kept
        // its range, so on scroll the next block moved with the header and the logo stayed
        var document = await ParseAsync("""
            <html><body style="margin:0">
              <header style="position:sticky;top:0;height:30px;background:rgb(238,238,238)"><div style="float:left;width:40px;height:60px;background:rgb(0,0,255)"></div>Head</header>
              <main style="background:rgb(204,204,204);height:2000px">Para</main>
            </body></html>
            """);
        var snapshot = HtmlRenderer.LayoutSnapshot.LayOut(document, document.Context.GetService<IRenderDevice>()!, RendererServices.TextMeasurer, 0f, 0, isFrame: false, out var list);

        var scrolled = snapshot.WithStickyOffsets(list, 200f).Commands;
        var sticky = scrolled.OfType<PushTransformCommand>().Single(push => push.Transform.F == 200f);
        var stickyStart = IndexOfCommand(scrolled, sticky);
        var stickyEnd = stickyStart + scrolled.Skip(stickyStart).TakeWhile(command => command is not PopTransformCommand).Count();

        Assert.InRange(IndexOfFill(scrolled, new RenderColor(0, 0, 255)), stickyStart, stickyEnd);
        Assert.NotInRange(IndexOfFill(scrolled, new RenderColor(204, 204, 204)), stickyStart, stickyEnd);
        Assert.NotInRange(IndexOfCommand(scrolled, scrolled.OfType<DrawTextCommand>().Single(text => text.Text == "Para")), stickyStart, stickyEnd);
    }

    [Theory]
    [InlineData("position:relative")]
    [InlineData("opacity:0.5")]
    [InlineData("transform:translateX(1px)")]
    public async Task Float_InABoxPaintedAsOne_StaysInIt(string style)
    {
        var document = await ParseAsync($$"""
            <html><body style="margin:0">
              <div style="{{style}};background:rgb(238,238,238)"><div style="float:left;width:40px;height:60px;background:rgb(0,0,255)"></div>Head</div>
              <div style="background:rgb(204,204,204);height:100px">next</div>
            </body></html>
            """);

        var commands = BuildDisplayList(document).Commands;
        var floatIndex = IndexOfFill(commands, new RenderColor(0, 0, 255));

        // painted right after the box's own background, as part of the box, which like Chrome
        // paints above the block after it
        Assert.Equal(IndexOfFill(commands, new RenderColor(238, 238, 238)), commands.Take(floatIndex).ToList().FindLastIndex(command => command is FillRectCommand));
        Assert.True(floatIndex > IndexOfFill(commands, new RenderColor(204, 204, 204)));
    }

    private static int IndexOfCommand(IReadOnlyList<RenderCommand> commands, RenderCommand command)
    {
        for (var index = 0; index < commands.Count; index++)
        {
            if (ReferenceEquals(commands[index], command))
            {
                return index;
            }
        }

        return -1;
    }

    public static TheoryData<string, Action<IDocument>> FloatPageChanges => new()
    {
        { "text in the block of the float", document => document.GetElementById("text")!.TextContent = "Some more text that wraps beside the float onto a second line" },
        { "text of the block painted over the float", document => document.GetElementById("next")!.TextContent = "changed next text" },
        { "a block before them growing", document => document.GetElementById("first")!.TextContent = "A first paragraph that is now long enough to wrap onto a second line of text" },
        { "a paragraph after them", document => document.GetElementById("last")!.TextContent = "Last paragraph that now wraps onto a second line of text in the page" },
        { "the float growing", document => document.GetElementById("float")!.SetAttribute("style", "float:left;width:50px;height:90px;background:rgb(0,0,255)") },
    };

    [Theory]
    [MemberData(nameof(FloatPageChanges))]
    public Task AChangeNearARaisedFloat_PaintsTheFrameOfAFullLayout(string change, Action<IDocument> apply) =>
        AssertChangePaintsFullLayoutFrameAsync(change, apply, string.Empty);

    [Theory]
    [MemberData(nameof(FloatPageChanges))]
    public Task AChangeNearAFloatInAnOpacityGroup_PaintsTheFrameOfAFullLayout(string change, Action<IDocument> apply) =>
        AssertChangePaintsFullLayoutFrameAsync(change, apply, "opacity:0.5");

    [Theory]
    [MemberData(nameof(FloatPageChanges))]
    public Task AChangeNearAFloatInARelativeBox_PaintsTheFrameOfAFullLayout(string change, Action<IDocument> apply) =>
        AssertChangePaintsFullLayoutFrameAsync(change, apply, "position:relative");

    private static async Task AssertChangePaintsFullLayoutFrameAsync(string change, Action<IDocument> apply, string wrapStyle)
    {
        var context = BrowsingContext.New(Configuration.Default.WithCss().WithRenderDevice(new DefaultRenderDevice
        {
            ViewPortWidth = 300, ViewPortHeight = 400, DeviceWidth = 300, DeviceHeight = 400, FontSize = 16,
        }));
        var document = await context.OpenAsync(request => request.Content($$"""
            <html><body style="margin:0;font:14px sans-serif">
              <p id="first" style="margin:0">First</p>
              <div id="wrap" style="{{wrapStyle}}"><div id="float" style="float:left;width:50px;height:50px;background:rgb(0,0,255)"></div><span id="text">short</span></div>
              <div id="next" style="background:rgb(204,204,204);height:30px">next</div>
              <p id="last">Last</p>
            </body></html>
            """));
        var harness = context.GetDomHarness();
        harness.PrepareFrame();

        apply(document);

        var patched = harness.UpdateFrame();
        var expected = harness.PrepareFrame();
        Assert.False(expected.Metrics.IsIncremental);

        if (patched is not null)
        {
            Assert.True(expected.Rasterize().Data.SequenceEqual(patched.Rasterize().Data), change);
        }
    }

    [Fact]
    public async Task TextArea_SitsOnTheBaselineWithItsBottomEdge()
    {
        var document = await ParseAsync("""
            <html><body style="margin:0;font:16px serif">
              <div id="line"><span id="text">Xy</span><textarea rows="2" cols="10">a</textarea></div>
            </body></html>
            """);

        var text = document.GetElementById("text")!.GetBoundingClientRect();
        var textArea = document.QuerySelector("textarea")!.GetBoundingClientRect();

        // the text's baseline is the bottom of the text area: the text ends below it
        Assert.True(text.Bottom > textArea.Bottom, $"text {text.Top}..{text.Bottom}, textarea {textArea.Top}..{textArea.Bottom}");
        Assert.Equal(0d, textArea.Top, 3);
    }

    [Fact]
    public async Task DefaultStyles_GiveHeadingsAndSmallTextChromesSizes()
    {
        var document = await ParseWithRenderingAsync("""
            <html><body style="margin:0;font-size:16px">
              <h2 id="h2">a</h2><h3 id="h3">a</h3><h4 id="h4">a</h4><h5 id="h5">a</h5><h6 id="h6">a</h6>
              <p><small id="small">a</small><big id="big">a</big><sub id="sub">a</sub><hr id="hr"></p>
            </body></html>
            """);
        var window = document.DefaultView!;

        string Style(string id, string property) => window.GetComputedStyle(document.GetElementById(id)!).GetPropertyValue(property);

        Assert.Equal("19.92px", Style("h2", "margin-top"));
        Assert.Equal("18.72px", Style("h3", "margin-bottom"));
        Assert.Equal("21.28px", Style("h4", "margin-top"));
        Assert.Equal("13.28px", Style("h5", "font-size"));
        Assert.Equal("10.72px", Style("h6", "font-size"));
        Assert.StartsWith("13.33", Style("small", "font-size"));
        Assert.StartsWith("13.33", Style("sub", "font-size"));
        Assert.Equal("19.2px", Style("big", "font-size"));
        Assert.Equal("rgba(128, 128, 128, 1)", Style("hr", "color"));
    }

    [Fact]
    public async Task DefaultStyles_GiveTextFieldsAndButtonsChromesBorders_PaintedAsTheThemesFrame()
    {
        var document = await ParseWithRenderingAsync("""
            <html><body style="margin:0;font:14px sans-serif">
              <input id="field" type="text"><button id="button">Go</button><input id="box" type="checkbox"><textarea id="area"></textarea>
              <button id="plain" style="background:rgb(255,0,0)">Plain</button>
            </body></html>
            """);
        var window = document.DefaultView!;

        string Style(string id, string property) => window.GetComputedStyle(document.GetElementById(id)!).GetPropertyValue(property);

        Assert.Equal("2px", Style("field", "border-top-width"));
        Assert.Equal("inset", Style("field", "border-top-style"));
        Assert.Equal("2px", Style("button", "border-top-width"));
        Assert.Equal("outset", Style("button", "border-top-style"));
        Assert.Equal("1px", Style("box", "border-top-width"));
        Assert.Equal("1px", Style("area", "border-top-width"));
        Assert.Equal("monospace", Style("area", "font-family"));
        Assert.Equal(21d, document.GetElementById("button")!.GetBoundingClientRect().Height, 0);

        var commands = BuildDisplayList(document).Commands;
        var button = document.GetElementById("button")!.GetBoundingClientRect();
        var plain = document.GetElementById("plain")!.GetBoundingClientRect();

        // the theme's frame: a 1px rounded ring of the border color, no shaded edges
        Assert.Contains(commands.OfType<StrokeRoundedRectCommand>(), stroke =>
            Math.Abs(stroke.Rect.X - (button.Left + 0.5d)) < 0.01d && stroke.StrokeWidth == 1f && stroke.Color == new RenderColor(118, 118, 118));
        // a button with a background of the page's has the 3D border of its style
        Assert.Contains(commands.OfType<FillRingCommand>(), ring => Math.Abs(ring.Outer.X - plain.Left) < 0.01d && ring.Color == LightenedButtonBorder);
    }

    // #767676 lit as Chrome lights an outset border's top and left edges
    private static readonly RenderColor LightenedButtonBorder = new(202, 202, 202);

    [Fact]
    public async Task FontHeights_OnLinux_MoveAPixelToARoundedDownDescent()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        // DejaVu Sans at 14px: ascent 12.99, descent 3.30, painted by Chrome on Linux as 12 + 4
        var document = await ParseAsync("""
            <!doctype html><html><body style="margin:0;font:14px 'DejaVu Sans'">
              <div id="line"><span id="block" style="display:inline-block;width:10px;height:40px"></span></div>
            </body></html>
            """);

        Assert.Equal(44d, document.GetElementById("line")!.GetBoundingClientRect().Height, 3);
    }

    private static async Task<List<FillRingCommand>> PaintBorderAsync(string border)
    {
        var document = await ParseAsync($"<html><body style='margin:0'><div style='width:40px;height:40px;{border}'></div></body></html>");
        return BuildDisplayList(document).Commands.OfType<FillRingCommand>().ToList();
    }

    private static int IndexOfFill(IReadOnlyList<RenderCommand> commands, RenderColor color)
    {
        for (var index = 0; index < commands.Count; index++)
        {
            if (commands[index] is FillRectCommand fill && fill.Color == color)
            {
                return index;
            }
        }

        Assert.Fail($"no fill of {color}");
        return -1;
    }

    private static DisplayList BuildDisplayList(IDocument document) =>
        new HtmlRenderer().BuildDisplayList(document, new DefaultRenderDevice { ViewPortWidth = 400, ViewPortHeight = 400, FontSize = 16f });

    private static Task<IDocument> ParseAsync(string html) => OpenAsync(Configuration.Default.WithCss(), html);

    private static Task<IDocument> ParseWithRenderingAsync(string html) => OpenAsync(Configuration.Default.WithCss().WithRendering(), html);

    private static async Task<IDocument> OpenAsync(IConfiguration configuration, string html)
    {
        var context = BrowsingContext.New(configuration.WithRenderDevice(new DefaultRenderDevice
        {
            ViewPortWidth = 400,
            ViewPortHeight = 400,
            DeviceWidth = 400,
            DeviceHeight = 400,
            FontSize = 16,
        }));

        return await context.OpenAsync(request => request.Content(html));
    }
}
