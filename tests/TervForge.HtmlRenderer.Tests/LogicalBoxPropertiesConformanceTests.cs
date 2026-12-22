using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer.Tests;

/// <summary>
/// Logical box properties (<c>margin-inline-*</c>, <c>padding-block-*</c>, <c>border-inline-*</c> and
/// their shorthands) are resolved by AngleSharp.Css into physical computed longhands, which the
/// renderer then consumes. These checks pin that reduction for each flow direction against fixed-size
/// boxes, so no font metric or authored text length can move the expected geometry.
/// </summary>
public sealed class LogicalBoxPropertiesConformanceTests
{
    private static readonly RenderColor Red = new(255, 0, 0);
    private static readonly RenderColor Green = new(0, 255, 0);
    private static readonly RenderColor Blue = new(0, 0, 255);

    [Fact]
    public async Task Horizontal_Ltr_Longhands_PlaceMarginsPaddingAndBordersOnTheExpectedSides()
    {
        var document = await ParseAsync("""
            <div id="target" style="box-sizing:content-box; width:50px; height:40px; margin-inline-start:13px; margin-inline-end:4px; margin-block-start:9px; margin-block-end:2px; padding-inline-start:7px; padding-inline-end:3px; padding-block-start:5px; padding-block-end:1px; border-inline-start:2px solid red; border-inline-end:4px solid green; border-block-start:3px solid blue; border-block-end:1px solid black"></div>
            <div id="sibling"></div>
            """);

        var target = RectOf(document, "target");

        // inline-start is left and block-start is top in horizontal-ltr content
        Assert.Equal(13, target.Left, 3);
        Assert.Equal(9, target.Top, 3);
        Assert.Equal(66, target.Width, 3);
        Assert.Equal(50, target.Height, 3);

        // the sibling starts after the border box plus the block-end margin
        Assert.Equal(61, RectOf(document, "sibling").Top, 3);
    }

    [Fact]
    public async Task Horizontal_Rtl_MapsInlineSidesToTheRight()
    {
        var document = await ParseAsync("""
            <div style="direction:rtl; font-size:0; width:300px; height:20px"><span id="a" style="display:inline-block; width:20px; height:10px; margin-inline-start:13px; padding-inline-start:7px; border-inline-start:2px solid red"></span><span id="b" style="display:inline-block; width:20px; height:10px"></span></div>
            """);

        var first = RectOf(document, "a");
        var second = RectOf(document, "b");

        // inline-start is right in rtl content: the margin is outside the border box, padding and border inside it
        Assert.Equal(258, first.Left, 3);
        Assert.Equal(0, first.Top, 3);
        Assert.Equal(29, first.Width, 3);
        Assert.Equal(10, first.Height, 3);

        Assert.Equal(238, second.Left, 3);
        Assert.Equal(20, second.Width, 3);
    }

    [Fact]
    public async Task Horizontal_Ltr_InlineElement_TakesLogicalPaddingAndBorder()
    {
        var document = await ParseAsync("""
            <div style="direction:ltr; font-size:0; width:300px; height:20px"><span id="a" style="display:inline-block; width:20px; height:10px; margin-inline-start:13px; padding-inline-start:7px; border-inline-start:2px solid red"></span><span id="b" style="display:inline-block; width:20px; height:10px"></span></div>
            """);

        var first = RectOf(document, "a");
        var second = RectOf(document, "b");

        // inline-start is left in ltr content: padding and border widen the border box, and the
        // inline-start margin offsets the whole box from the container's left content edge
        Assert.Equal(13, first.Left, 3);
        Assert.Equal(29, first.Width, 3);
        Assert.Equal(42, second.Left, 3);
    }

    [Fact]
    public async Task Shorthands_MatchTheirLonghandsInHorizontalLayout()
    {
        var document = await ParseAsync("""
            <div id="target" style="margin-inline:5px 15px; margin-block:7px 11px; padding-inline:3px 9px; padding-block:2px 6px; border-inline:2px solid red; border-block:3px dashed blue; width:50px; height:40px; box-sizing:content-box"></div>
            """);

        var target = RectOf(document, "target");

        // 50 + 3 + 9 padding + 2 + 2 border, 40 + 2 + 6 padding + 3 + 3 border
        Assert.Equal(5, target.Left, 3);
        Assert.Equal(7, target.Top, 3);
        Assert.Equal(66, target.Width, 3);
        Assert.Equal(54, target.Height, 3);
    }

    [Fact]
    public async Task VerticalWritingMode_PutsBlockStartOnTheRightAndInlineStartOnTheTop()
    {
        var displayList = await LayoutAsync("""
            <div style="writing-mode:vertical-rl; width:200px; height:200px; margin:0; background-color:#0000ff">
                <div id="target" style="width:20px; height:30px; box-sizing:content-box; border-inline-start:10px solid #ff0000; border-block-start:6px solid #00ff00"></div>
            </div>
            """);

        var container = PhysicalRect(displayList, SingleFill(displayList, Blue));

        // mixed edge colors are painted as one clipped ring per edge, so the ring geometry plus the
        // edge band it is clipped to is the painted strip in the flow's own coordinates
        var inlineStartRing = SingleRing(displayList, Red);
        var blockStartRing = SingleRing(displayList, Green);

        // inline-start is the physical top in vertical-rl: a horizontal strip at the box's top edge
        var inlineStartStrip = PhysicalRect(displayList, inlineStartRing, new RenderRect(
            inlineStartRing.Outer.X,
            inlineStartRing.Outer.Y,
            inlineStartRing.Inner.X - inlineStartRing.Outer.X,
            inlineStartRing.Outer.Height));

        Assert.Equal(10f, inlineStartStrip.Height, precision: 3);
        Assert.Equal(container.Y, inlineStartStrip.Y, precision: 3);

        // block-start is the physical right in vertical-rl: a vertical strip at the container's right edge
        var blockStartStrip = PhysicalRect(displayList, blockStartRing, new RenderRect(
            blockStartRing.Outer.X,
            blockStartRing.Outer.Y,
            blockStartRing.Outer.Width,
            blockStartRing.Inner.Y - blockStartRing.Outer.Y));

        Assert.Equal(6f, blockStartStrip.Width, precision: 3);
        Assert.Equal(container.X + container.Width, blockStartStrip.X + blockStartStrip.Width, precision: 3);
    }

    /// <summary>
    /// Records how this renderer resolves an element that carries both a physical and a logical
    /// declaration of the same box side: the declarations reduce to one longhand and the later
    /// declaration in the authored order wins, matching browsers. The task's expectation that the
    /// physical declaration wins regardless of order does not hold here.
    /// </summary>
    [Fact]
    public async Task LaterDeclarationWins_WhenPhysicalAndLogicalFormsConflict()
    {
        var document = await ParseAsync("""
            <div style="font-size:0; width:300px; height:20px"><span id="a" style="display:inline-block; width:20px; height:10px; margin-left:20px; margin-inline-start:13px"></span></div>
            <div style="font-size:0; width:300px; height:20px"><span id="b" style="display:inline-block; width:20px; height:10px; margin-inline-start:13px; margin-left:20px"></span></div>
            """);

        Assert.Equal(13, RectOf(document, "a").Left, 3);
        Assert.Equal(20, RectOf(document, "b").Left, 3);
    }

    private static (double Left, double Top, double Width, double Height) RectOf(IDocument document, string id)
    {
        var rect = document.GetElementById(id)!.GetBoundingClientRect();
        return (rect.Left, rect.Top, rect.Width, rect.Height);
    }

    private static async Task<IDocument> ParseAsync(string bodyHtml)
    {
        var context = BrowsingContext.New(Configuration.Default
            .WithCss()
            .WithRenderDevice(CreateDevice()));

        return await context.OpenAsync(request => request.Content($"<html><body style=\"margin:0\">{bodyHtml}</body></html>"));
    }

    private static async Task<DisplayList> LayoutAsync(string bodyHtml)
    {
        var renderer = new HtmlRenderer();
        var device = CreateDevice();
        var context = BrowsingContext.New(Configuration.Default.WithCss().WithRenderDevice(device));
        var document = await context.OpenAsync(request => request.Content($"<html><body style=\"margin:0\">{bodyHtml}</body></html>"));

        return renderer.BuildDisplayList(document, device);
    }

    private static DefaultRenderDevice CreateDevice() => new()
    {
        ViewPortWidth = 400,
        ViewPortHeight = 300,
        DeviceWidth = 400,
        DeviceHeight = 300,
        FontSize = 16f,
    };

    /// <summary>The composition of every transform open around <paramref name="target"/>.</summary>
    private static RenderTransform2D Composite(DisplayList displayList, RenderCommand target)
    {
        var stack = new Stack<RenderTransform2D>();
        var current = RenderTransform2D.Translate(0f, 0f);

        foreach (var command in displayList.Commands)
        {
            if (ReferenceEquals(command, target))
            {
                return current;
            }

            switch (command)
            {
                case PushTransformCommand push:
                    stack.Push(current);
                    current = Multiply(current, push.Transform);
                    break;
                case PopTransformCommand:
                    current = stack.Pop();
                    break;
            }
        }

        throw new InvalidOperationException("The command is not part of the display list.");
    }

    private static RenderTransform2D Multiply(RenderTransform2D outer, RenderTransform2D inner) => new(
        (outer.A * inner.A) + (outer.C * inner.B),
        (outer.B * inner.A) + (outer.D * inner.B),
        (outer.A * inner.C) + (outer.C * inner.D),
        (outer.B * inner.C) + (outer.D * inner.D),
        (outer.A * inner.E) + (outer.C * inner.F) + outer.E,
        (outer.B * inner.E) + (outer.D * inner.F) + outer.F);

    private static RenderRect PhysicalRect(DisplayList displayList, FillRectCommand fill) =>
        PhysicalRect(displayList, fill, fill.Rect);

    private static RenderRect PhysicalRect(DisplayList displayList, RenderCommand command, RenderRect rect)
    {
        var transform = Composite(displayList, command);
        var corners = new[] { (rect.X, rect.Y), (rect.X + rect.Width, rect.Y), (rect.X, rect.Y + rect.Height), (rect.X + rect.Width, rect.Y + rect.Height) }
            .Select(corner => ((transform.A * corner.Item1) + (transform.C * corner.Item2) + transform.E, (transform.B * corner.Item1) + (transform.D * corner.Item2) + transform.F))
            .ToArray();
        var left = corners.Min(corner => corner.Item1);
        var top = corners.Min(corner => corner.Item2);

        return new RenderRect(
            MathF.Round(left, 2),
            MathF.Round(top, 2),
            MathF.Round(corners.Max(corner => corner.Item1) - left, 2),
            MathF.Round(corners.Max(corner => corner.Item2) - top, 2));
    }

    private static FillRectCommand SingleFill(DisplayList displayList, RenderColor color) =>
        Assert.Single(displayList.Commands.OfType<FillRectCommand>().Where(fill => fill.Color.Equals(color)));

    private static FillRingCommand SingleRing(DisplayList displayList, RenderColor color) =>
        Assert.Single(displayList.Commands.OfType<FillRingCommand>().Where(ring => ring.Color.Equals(color)));
}
