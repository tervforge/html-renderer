using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer.Tests;

/// <summary>
/// Differences from Chrome found by comparing pages with common patterns of real sites
/// (a site header, a GitHub repository page) in both engines.
/// </summary>
public sealed class ChromeParityRealSiteTests
{
    private const string ThreeByTwo = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAMAAAACCAIAAAASFvFNAAAAEUlEQVR4nGNkaGCAACYGGAAACTwAhPqAFNAAAAAASUVORK5CYII=";

    private const string Pixel = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAACklEQVR4nGMAAQABAA4A4cQTmwAAAABJRU5ErkJggg==";

    [Fact]
    public async Task TheMarginsOfInlineElementsCountInTheMaxContentWidth()
    {
        // a site header: links with a margin in a nav that is a flex item
        var (document, harness) = await ParseAsync(
            "<body><div style='display: flex'><nav><a id='a' style='margin-left: 16px'>Docs</a><a id='b' style='margin-left: 16px; padding: 0 6px'>Sign up</a></nav></div></body>");
        harness.PrepareFrame();

        var a = document.GetElementById("a")!.GetBoundingClientRect();
        var b = document.GetElementById("b")!.GetBoundingClientRect();
        var nav = document.QuerySelector("nav")!.GetBoundingClientRect();

        Assert.Equal(a.Top, b.Top, 0.01);
        Assert.Equal(16 + a.Width + 16 + b.Width, nav.Width, 0.05);
    }

    [Fact]
    public async Task ASummaryHasATriangleForItsMarker()
    {
        var (_, harness) = await ParseAsync(
            "<body><details><summary>Closed</summary>x</details><details open><summary>Open</summary>y</details></body>");

        var texts = harness.PrepareFrame().DisplayList.Commands.OfType<DrawTextCommand>().Select(text => text.Text).ToList();

        Assert.Contains("\u25B6", texts);
        Assert.Contains("\u25BC", texts);
        Assert.DoesNotContain("1.", texts);
    }

    [Fact]
    public async Task TextIndentShortensTheFirstLineOfPlainText()
    {
        // the block's only child is a text node, which is wrapped without the inline layout
        const string text = "Indented first line of a paragraph";
        var (document, harness) = await ParseAsync($"<body><span id='probe'>{text}</span><div id='one'>{text}</div></body>");
        harness.PrepareFrame();
        var width = document.GetElementById("probe")!.GetBoundingClientRect().Width;
        var lineHeight = document.GetElementById("one")!.GetBoundingClientRect().Height;

        var (indented, indentedHarness) = await ParseAsync($"<body><div id='indented' style='width: {width + 10}px; text-indent: 30px'>{text}</div></body>");
        indentedHarness.PrepareFrame();

        Assert.Equal(2 * lineHeight, indented.GetElementById("indented")!.GetBoundingClientRect().Height, 0.05);
    }

    [Fact]
    public async Task AFlexItemWithAHeightAndAnAspectRatioIsAsWideAsItsRatio()
    {
        var (document, harness) = await ParseAsync(
            "<body><div style='display: flex'><div id='square' style='height: 40px; aspect-ratio: 1'></div><div id='wide' style='height: 30px; aspect-ratio: 2 / 1; padding: 5px; box-sizing: border-box'></div></div></body>");
        harness.PrepareFrame();

        Assert.Equal(40, document.GetElementById("square")!.GetBoundingClientRect().Width, 0.01);
        Assert.Equal(60, document.GetElementById("wide")!.GetBoundingClientRect().Width, 0.01);
    }

    [Theory]
    [InlineData("right 10px bottom 5px", 1f, -10f, 1f, -5f)]
    [InlineData("left 20% top 4px", 0.2f, 0f, 0f, 4f)]
    [InlineData("center bottom 10%", 0.5f, 0f, 0.9f, 0f)]
    [InlineData("top right", 1f, 0f, 0f, 0f)]
    [InlineData("bottom left", 0f, 0f, 1f, 0f)]
    [InlineData("right 30%", 1f, 0f, 0.3f, 0f)]
    public async Task BackgroundPositionTakesItsSidesInAnyOrderAndOffsetsFromThem(string position, float x, float xOffset, float y, float yOffset)
    {
        var (_, harness) = await ParseAsync(
            $"<body><div style='width: 80px; height: 60px; background: url({Pixel}) no-repeat; background-position: {position}'></div></body>");

        var paint = harness.PrepareFrame().DisplayList.Commands.OfType<FillRectCommand>().Select(fill => fill.Paint).OfType<RenderImagePaint>().Single();

        Assert.Equal(x, paint.PositionX.Percentage, 0.001f);
        Assert.Equal(xOffset, paint.PositionX.OffsetPixels, 0.001f);
        Assert.Equal(y, paint.PositionY.Percentage, 0.001f);
        Assert.Equal(yOffset, paint.PositionY.OffsetPixels, 0.001f);
    }

    [Fact]
    public async Task AnEmptyInlineWithOnlyABackgroundMakesNoLine()
    {
        // a progress bar of empty spans whose classes have no rules yet
        var (document, harness) = await ParseAsync(
            "<body><div id='empty'><span style='margin-bottom: 8px'><span style='background: green; width: 50%'></span></span></div>" +
            "<div id='edged'><span style='padding-right: 1px'></span></div></body>");
        harness.PrepareFrame();

        Assert.Equal(0, document.GetElementById("empty")!.GetBoundingClientRect().Height);
        // an inline-axis padding still makes a line (CSS Inline 3 §2.1)
        Assert.True(document.GetElementById("edged")!.GetBoundingClientRect().Height > 0);
    }

    [Fact]
    public async Task TheWidthAndHeightAttributesOfAnSvgSizeItLikeCss()
    {
        // an icon in a flex row keeps its size instead of stretching to the row's height
        var (document, harness) = await ParseAsync(
            "<body><div style='display: flex; height: 30px'><svg id='icon' width='16' height='16'><rect width='16' height='16'/></svg>" +
            "<svg id='em' width='1em' height='50%'></svg></div></body>");
        harness.PrepareFrame();

        var icon = document.GetElementById("icon")!.GetBoundingClientRect();
        var em = document.GetElementById("em")!.GetBoundingClientRect();

        Assert.Equal(16, icon.Width, 0.01);
        Assert.Equal(16, icon.Height, 0.01);
        Assert.Equal(16, em.Width, 0.01);
        Assert.Equal(15, em.Height, 0.01);
    }

    [Fact]
    public async Task AnImageInAGridKeepsItsProportions()
    {
        var (document, harness) = await ParseAsync(
            $"<body><div style='display: grid; grid-template-columns: 40px 40px; height: 50px'><img id='image' src='{Pixel}' width='20'><div id='box'></div></div></body>");
        harness.PrepareFrame();

        var image = document.GetElementById("image")!.GetBoundingClientRect();

        Assert.Equal(20, image.Width, 0.01);
        Assert.Equal(20, image.Height, 0.01);
        // a box without a natural size or ratio still stretches
        Assert.Equal(50, document.GetElementById("box")!.GetBoundingClientRect().Height, 0.01);
    }

    [Fact]
    public async Task ARuleNamingChromesOwnPseudoElementsIsKept()
    {
        // Tailwind's reset starts `*, ::after, ::before, ::backdrop, ::file-selector-button`
        var (document, harness) = await ParseAsync(
            "<head><style>#a, ::file-selector-button { margin-left: 10px } #b, ::-webkit-search-decoration { margin-left: 10px } #c, ::-moz-focus-inner { margin-left: 10px }</style></head>" +
            "<body style='margin: 0'><div id='a'>a</div><div id='b'>b</div><div id='c'>c</div></body>");
        harness.PrepareFrame();

        Assert.Equal(10, document.GetElementById("a")!.GetBoundingClientRect().Left);
        Assert.Equal(10, document.GetElementById("b")!.GetBoundingClientRect().Left);
        // Chrome drops a rule naming a pseudo-element of another engine
        Assert.Equal(0, document.GetElementById("c")!.GetBoundingClientRect().Left);
    }

    [Fact]
    public async Task LineClampCascadesFromLayersAsAnyProperty()
    {
        const string text = "one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen";
        var (document, harness) = await ParseAsync(
            "<head><style>@layer utilities { .clamp { overflow: hidden; display: -webkit-box; -webkit-box-orient: vertical; -webkit-line-clamp: 2 } }</style></head>" +
            $"<body><div id='line' style='width: 100px'>x</div><p id='clamped' class='clamp' style='width: 100px; margin: 0'>{text}</p></body>");
        harness.PrepareFrame();

        var line = document.GetElementById("line")!.GetBoundingClientRect().Height;
        Assert.Equal(2 * line, document.GetElementById("clamped")!.GetBoundingClientRect().Height, 0.05);
    }

    [Fact]
    public async Task CalcKnowsItsConstants()
    {
        // Tailwind's `rounded-full` is `calc(infinity * 1px)`
        var (document, harness) = await ParseAsync(
            "<body><div id='infinite' style='width: calc(infinity * 1px); max-width: 120px; height: 10px'></div>" +
            "<div id='pi' style='width: calc(pi * 10px); height: 10px'></div></body>");
        harness.PrepareFrame();

        Assert.Equal(120, document.GetElementById("infinite")!.GetBoundingClientRect().Width, 0.01);
        Assert.Equal(Math.PI * 10, document.GetElementById("pi")!.GetBoundingClientRect().Width, 0.01);
    }

    [Fact]
    public async Task TheItemsOfAColumnFlexContainerStackInItsIntrinsicWidths()
    {
        // a search result's site name over its address, which is cut at 50px
        var (document, harness) = await ParseAsync(
            "<body><div id='min' style='width: min-content'><div style='display: flex; flex-direction: column'><b>ab</b><cite style='max-width: 50px; white-space: nowrap; overflow: hidden'>a very long address</cite></div></div>" +
            "<div id='max' style='width: max-content'><div style='display: flex; flex-direction: column'><b id='name'>name</b><cite id='address'>address</cite></div></div></body>");
        harness.PrepareFrame();

        Assert.Equal(50, document.GetElementById("min")!.GetBoundingClientRect().Width, 0.01);
        var wider = Math.Max(document.GetElementById("name")!.GetBoundingClientRect().Width, document.GetElementById("address")!.GetBoundingClientRect().Width);
        Assert.Equal(wider, document.GetElementById("max")!.GetBoundingClientRect().Width, 0.05);
    }

    [Fact]
    public async Task AtMaxContentTheFrColumnsOfAGridShareTheirSize()
    {
        var (document, harness) = await ParseAsync(
            "<body><span id='long'>a longer label</span><div id='grid' style='width: max-content; display: grid; grid-template-columns: 1fr 1fr; column-gap: 10px'><span>a longer label</span><span>b</span></div></body>");
        harness.PrepareFrame();

        var longWidth = document.GetElementById("long")!.GetBoundingClientRect().Width;
        Assert.Equal(2 * longWidth + 10, document.GetElementById("grid")!.GetBoundingClientRect().Width, 0.05);
    }

    [Fact]
    public async Task TheFontShorthandResetsWhatItLeavesOut()
    {
        var (document, harness) = await ParseAsync(
            "<body style='line-height: 3; font-weight: bold; font-style: italic'><div id='normal' style='font: 16px serif'>a</div><div id='tall' style='font-size: 16px'>a</div></body>");
        harness.PrepareFrame();

        Assert.True(document.GetElementById("normal")!.GetBoundingClientRect().Height < 30);
        Assert.Equal(48, document.GetElementById("tall")!.GetBoundingClientRect().Height, 0.05);
        var style = document.DefaultView!.GetComputedStyle(document.GetElementById("normal")!);
        Assert.Equal("normal", style.GetPropertyValue("font-style"));
    }

    [Fact]
    public async Task TheBordersOfRowsTakePartInCollapsedTables()
    {
        // Tailwind's `divide-y` puts the lines between rows on the rows
        var (document, harness) = await ParseAsync(
            "<!doctype html><body><table id='table' style='border-collapse: collapse'><tr id='first' style='border-bottom: 3px solid blue'><td style='padding: 0; height: 20px'>a</td></tr><tr><td style='padding: 0; height: 20px'>b</td></tr></table></body>");
        harness.PrepareFrame();

        Assert.Equal(43, document.GetElementById("table")!.GetBoundingClientRect().Height, 0.05);
        Assert.Equal(21.5, document.GetElementById("first")!.GetBoundingClientRect().Height, 0.05);
    }

    [Fact]
    public async Task ABackgroundClippedToTheTextShowsThroughItsGlyphs()
    {
        // gradient headings (Tailwind's bg-clip-text, often with only the prefixed property)
        var (_, harness) = await ParseAsync(
            "<body><h1 style='background: linear-gradient(90deg, red, blue); -webkit-background-clip: text; color: transparent'>Gradient</h1>" +
            "<p>Build <span style='background-image: linear-gradient(red, blue); background-clip: text; color: transparent'>faster</span></p></body>");

        var masks = harness.PrepareFrame().DisplayList.Commands.OfType<PushMaskCommand>().ToList();

        Assert.Equal(2, masks.Count);
        Assert.Equal("Gradient", Assert.Single(masks[0].Text!).Text);
        Assert.Equal("faster", Assert.Single(masks[1].Text!).Text);
    }

    [Fact]
    public async Task ThePrefixedNamesChromeStillTakesAreItsStandardProperties()
    {
        var (document, harness) = await ParseAsync("<body><div id='box' style='-webkit-box-shadow: 0 0 0 4px red; -webkit-user-select: none'></div></body>");
        harness.PrepareFrame();

        var style = document.DefaultView!.GetComputedStyle(document.GetElementById("box")!);

        Assert.Equal("none", style.GetPropertyValue("user-select"));
        Assert.Contains("4px", style.GetPropertyValue("box-shadow"));
    }

    [Fact]
    public async Task TheTextFillColorPaintsTheGlyphsAndTheirLines()
    {
        var (_, harness) = await ParseAsync(
            "<body><a href='#' style='color: blue; -webkit-text-fill-color: rgb(0, 128, 0)'>link</a><span style='color: red'>plain</span></body>");

        var texts = harness.PrepareFrame().DisplayList.Commands.OfType<DrawTextCommand>().ToList();
        var link = texts.Single(text => text.Text == "link");

        Assert.Equal(new RenderColor(0, 128, 0), link.Color);
        Assert.Equal(new RenderColor(0, 128, 0), link.DecorationColor);
        Assert.Equal(new RenderColor(255, 0, 0), texts.Single(text => text.Text == "plain").Color);
    }

    [Fact]
    public async Task TheMinWidthOfACellHoldsItsColumn()
    {
        // GitHub's line numbers: width 1%, min-width 50px
        var (document, harness) = await ParseAsync(
            "<body><table style='width: 100%; border-collapse: collapse'><tr><td id='number' style='width: 1%; min-width: 50px; padding: 0'>1</td><td>code</td></tr></table></body>");
        harness.PrepareFrame();

        Assert.Equal(50, document.GetElementById("number")!.GetBoundingClientRect().Width, 0.05);
    }

    [Fact]
    public async Task AFieldsetShowsItsLegendInItsTopBorder()
    {
        var (document, harness) = await ParseAsync(
            "<body style='margin: 0'><fieldset id='set' style='margin: 0; border: 2px solid; padding: 10px'><legend id='legend' style='padding: 0; height: 20px'>Account</legend><p id='content' style='margin: 0'>x</p></fieldset></body>");
        var frame = harness.PrepareFrame();

        var set = document.GetElementById("set")!.GetBoundingClientRect();
        var legend = document.GetElementById("legend")!.GetBoundingClientRect();
        var content = document.GetElementById("content")!.GetBoundingClientRect();

        // at the top, as wide as its text, and the content below it
        Assert.Equal(set.Top, legend.Top, 0.01);
        Assert.True(legend.Width < set.Width / 2);
        Assert.Equal(set.Top + 20 + 10, content.Top, 0.05);
        // the top border runs through the legend's middle, cut where the legend is
        var clips = frame.DisplayList.Commands.OfType<PushClipCommand>().Select(clip => clip.Rect).ToList();
        Assert.Contains(clips, clip => Math.Abs(clip.X - (legend.Left + legend.Width)) < 0.05);
        Assert.Contains(frame.DisplayList.Commands.OfType<FillRectCommand>(), fill => Math.Abs(fill.Rect.Y - (set.Top + 9)) < 0.05);
    }

    [Theory]
    [InlineData(13.333333f)]
    [InlineData(14f)]
    [InlineData(15f)]
    [InlineData(32f)]
    public void TheCharacterWidthsOfATextFieldAreRoundedAsInChrome(float fontSize)
    {
        IFontMetricsMeasurer measurer = new TervForge.HtmlRenderer.Skia.Skia.SkiaTextMeasurer();

        var (average, maximum) = measurer.MeasureCharacterWidths(new RenderFont("sans-serif", fontSize, 400f, false, 0f));

        // the widest glyph in whole pixels; an average with a fraction of a half or more rounded up
        Assert.Equal(MathF.Round(maximum), maximum);
        Assert.True(average == MathF.Round(average) || average - MathF.Floor(average) < 0.5f, $"average {average}");
    }

    [Fact]
    public async Task TheLengthOfABlurIsItsStandardDeviation()
    {
        var document = await BrowsingContext.New(Configuration.Default.WithCss()).OpenAsync(request => request.Content(
            "<body style='margin: 0'><div style='margin: 30px; width: 40px; height: 40px; background: rgb(0, 0, 255); filter: blur(4px)'></div></body>"));

        var image = new HtmlRenderer().RenderToPng(document, new DefaultRenderDevice { ViewPortWidth = 100, ViewPortHeight = 100 });
        using var bitmap = SkiaSharp.SKBitmap.Decode(image.Data);

        // 8px (two deviations) out from the edge some blue still shows; half as much blur leaves none
        Assert.InRange(bitmap.GetPixel(22, 50).Red, 200, 252);
    }

    [Fact]
    public async Task AnImageSizedInPercentLetsItsTableKeepItsWidth()
    {
        // a wiki infobox: a floated table 200px wide with an image at 100% of it
        var (document, harness) = await ParseAsync(
            $"<body style='margin: 0; width: 600px'><table id='box' style='float: right; width: 200px; border-spacing: 0'><tr><td style='padding: 0'><img src='{ThreeByTwo}' width='320' height='180' style='width: 100%; height: auto; display: block'></td></tr></table><p id='text'>beside</p></body>");
        harness.PrepareFrame();

        var box = document.GetElementById("box")!.GetBoundingClientRect();

        Assert.Equal(200, box.Width, 0.05);
        Assert.Equal(400, box.Left, 0.05);
        Assert.InRange(document.GetElementById("text")!.GetBoundingClientRect().Top, 0, 16);
    }

    [Fact]
    public async Task APercentColumnTakesItsShareOfTheTableBeforeTheOthers()
    {
        // the label column of an infobox: 40% of a table whose first row spans both columns
        var (document, harness) = await ParseAsync(
            "<body style='margin: 0'><table style='width: 300px; border-spacing: 0'><tr><td colspan='2' style='padding: 0'><div style='width: 280px'>a wide first row</div></td></tr><tr><th id='label' style='width: 40%; padding: 0'>Developer</th><td style='padding: 0'>html-renderer and its script engine</td></tr></table></body>");
        harness.PrepareFrame();

        Assert.Equal(120, document.GetElementById("label")!.GetBoundingClientRect().Width, 0.05);
    }

    [Fact]
    public async Task TheFirstLetterGetsABoxOfItsOwn()
    {
        var (_, harness) = await ParseAsync(
            "<style>p::first-letter { float: left; font-size: 44px }</style><body><p>\u201CHello world</p><p id='second'>x</p></body>");

        var texts = harness.PrepareFrame().DisplayList.Commands.OfType<DrawTextCommand>().ToList();

        // with the punctuation before it, in its own style; the rest of the text keeps the paragraph's
        Assert.Contains(texts, text => text.Text == "\u201CH" && text.FontSize == 44f);
        Assert.Contains(texts, text => text.Text.StartsWith("ello", StringComparison.Ordinal) && text.FontSize == 16f);
        Assert.Contains(texts, text => text.Text == "x" && text.FontSize == 44f);
    }

    [Theory]
    [InlineData("width: 150px; aspect-ratio: 1", 150, 150)]
    [InlineData("height: 50px; aspect-ratio: 2", 100, 50)]
    [InlineData("width: 150px; aspect-ratio: auto 1", 150, 100)]
    public async Task AnImagesAspectRatioSizesWhatIsPainted(string style, float width, float height)
    {
        var (document, harness) = await ParseAsync($"<body style='margin: 0'><img id='image' src='{ThreeByTwo}' style='display: block; {style}'></body>");
        var frame = harness.PrepareFrame();

        var box = document.GetElementById("image")!.GetBoundingClientRect();
        var painted = Assert.Single(frame.DisplayList.Commands.OfType<DrawImageCommand>()).Rect;

        Assert.Equal(width, box.Width, 0.05);
        Assert.Equal(height, box.Height, 0.05);
        Assert.Equal(width, painted.Width, 0.05);
        Assert.Equal(height, painted.Height, 0.05);
    }

    [Fact]
    public async Task TheBordersOfRowGroupsAndColumnsTakePartInCollapsedTables()
    {
        // Tailwind's `divide-y` on a table puts the line under the header on the thead
        var (document, harness) = await ParseAsync(
            "<!doctype html><body><table id='rows' style='border-collapse: collapse'><thead style='border-bottom: 3px solid blue'><tr><td style='padding: 0; height: 20px'>a</td></tr></thead><tbody><tr><td style='padding: 0; height: 20px'>b</td></tr></tbody></table>" +
            "<table id='columns' style='border-collapse: collapse'><col style='border-right: 4px solid red'><tr><td style='padding: 0; width: 20px'>a</td><td style='padding: 0; width: 20px'>b</td></tr></table></body>");
        harness.PrepareFrame();

        Assert.Equal(43, document.GetElementById("rows")!.GetBoundingClientRect().Height, 0.05);
        Assert.Equal(44, document.GetElementById("columns")!.GetBoundingClientRect().Width, 0.05);
    }

    [Fact]
    public async Task BalancedColumnsKeepTheOrphansAndWidowsOfAParagraphTogether()
    {
        // Tailwind's `columns-3` with a two-line paragraph: Chrome makes the columns two lines
        // tall rather than leaving one line of it in each column
        const string line = "<span style='display: inline-block; width: 100px; height: 10px'></span>";
        var (document, harness) = await ParseAsync(
            $"<!doctype html><body><div id='columns' style='columns: 3; column-gap: 0; width: 300px; font: 10px/20px sans-serif'><p id='first' style='margin: 0'>{line}{line}</p><p style='margin: 0'>{line}</p></div></body>");
        harness.PrepareFrame();

        Assert.Equal(40, document.GetElementById("columns")!.GetBoundingClientRect().Height, 0.05);
        Assert.Equal(100, document.GetElementById("first")!.GetBoundingClientRect().Width, 0.05);
    }

    [Fact]
    public async Task ANormalLineHeightPutsTheBaselineAtTheRoundedAscent()
    {
        // 11px DejaVu Sans: ascent 10.21 and descent 2.59 make a line of 13 with its baseline at
        // 10; the line height 13 / 11 * 11 is 12.99999, which used to put the baseline at 9
        var (document, harness) = await ParseAsync("<!doctype html><body style='margin: 0'><div style='font: 11px sans-serif'>A</div></body>");
        var text = harness.PrepareFrame().DisplayList.Commands.OfType<DrawTextCommand>().Single(command => command.Text == "A");

        Assert.Equal(10, text.Y, 0.05);
    }

    [Fact]
    public async Task ADashedBorderStartsAndEndsWithADashLikeChromes()
    {
        // 6px dashes are 12 long and the gaps are stretched from 6 so 7 dashes fill 122px
        var (_, harness) = await ParseAsync(
            "<!doctype html><body style='margin: 0'><div style='width: 122px; height: 20px; border: 6px dashed rgb(0, 102, 204); border-bottom: 0; border-left: 0; border-right: 0'></div></body>");
        var dashes = harness.PrepareFrame().DisplayList.Commands.OfType<FillRectCommand>()
            .Where(command => command.Rect.Height == 6 && command.Color == new RenderColor(0, 102, 204))
            .Select(command => command.Rect)
            .OrderBy(rect => rect.X)
            .ToList();

        Assert.Equal(7, dashes.Count);
        Assert.All(dashes, dash => Assert.Equal(12, dash.Width, 0.01));
        Assert.Equal(0, dashes[0].X, 0.01);
        Assert.Equal(122, dashes[^1].X + dashes[^1].Width, 0.01);
    }

    private static async Task<(IDocument Document, IDomHarness Harness)> ParseAsync(string html)
    {
        var context = BrowsingContext.New(Configuration.Default
            .WithCss()
            .WithRenderDevice(new DefaultRenderDevice
            {
                ViewPortWidth = 800,
                ViewPortHeight = 600,
                DeviceWidth = 800,
                DeviceHeight = 600,
                FontSize = 16,
            }));
        var document = await context.OpenAsync(request => request.Content(html));
        return (document, context.GetDomHarness());
    }
}
