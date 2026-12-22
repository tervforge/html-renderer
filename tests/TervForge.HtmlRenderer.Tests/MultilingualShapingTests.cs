using TervForge.HtmlRenderer.Skia.Skia;

namespace TervForge.HtmlRenderer.Tests;

using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using SkiaSharp;
using SkiaSharp.HarfBuzz;
using TervForge.HtmlRenderer.Rendering;

/// <summary>
/// A deterministic mixed-script fixture: Latin, Cyrillic and Devanagari in text measured and laid
/// out with the bundled fonts. Glyph coverage and geometry are asserted separately, so a missing
/// glyph (a box) fails on its own terms while line metrics and line positions fail on theirs.
/// The fonts are embedded resources of the Skia assembly, so none of this depends on what the host
/// has installed.
/// </summary>
public sealed class MultilingualShapingTests
{
    private const string Latin = "Handgloves";
    private const string Cyrillic = "Привет";
    private const string Devanagari = "नमस्ते";
    private const string Mixed = Latin + " " + Cyrillic + " " + Devanagari;

    private static readonly SkiaTextMeasurer Measurer = new();

    [Fact]
    public void BundledFacesCoverTheFixtureScripts()
    {
        using var latinFace = LoadBundledTypeface("DejaVuSans.ttf");
        using var devanagariFace = LoadBundledTypeface("NotoSansDevanagari-Regular.ttf");

        AssertAllCovered(latinFace, Latin);
        AssertAllCovered(latinFace, Cyrillic);
        AssertAllCovered(devanagariFace, Devanagari);
    }

    [Fact]
    public void MixedScriptText_UsesTheBundledFallbackForTheShapedScript()
    {
        using var primaryFace = LoadBundledTypeface("DejaVuSans.ttf");
        using var devanagariFace = LoadBundledTypeface("NotoSansDevanagari-Regular.ttf");
        var sans = Font("sans-serif");

        // The generic family resolves to the bundled DejaVu, which has no glyph for the shaped
        // script: a correct fallback therefore has to leave it for the bundled Devanagari face.
        foreach (var rune in Devanagari.EnumerateRunes())
        {
            Assert.Equal(0, primaryFace.GetGlyph(rune.Value));
            Assert.NotEqual(0, devanagariFace.GetGlyph(rune.Value));
        }

        // The renderer measures the shaped script exactly as shaping it with that face does.
        using var shaper = new SKShaper(devanagariFace);
        using var paint = new SKPaint { Typeface = devanagariFace, TextSize = 20f };
        var independentlyShaped = shaper.Shape(Devanagari, paint).Width;
        var fallbackWidth = Measurer.MeasureWidth(Devanagari, sans);

        Assert.True(fallbackWidth > 0f, $"Expected the fallback to measure \"{Devanagari}\".");
        Assert.Equal(independentlyShaped, fallbackWidth, tolerance: 0.05f);

        // Runs of one typeface and one script are shaped separately, so the whole line is exactly
        // its three script widths plus the two spaces the primary font supplies between them.
        var expected = Measurer.MeasureWidth(Latin, sans) +
            Measurer.MeasureWidth(" ", sans) +
            Measurer.MeasureWidth(Cyrillic, sans) +
            Measurer.MeasureWidth(" ", sans) +
            Measurer.MeasureWidth(Devanagari, sans);

        Assert.Equal(expected, Measurer.MeasureWidth(Mixed, sans), tolerance: 0.1f);
    }

    [Fact]
    public async Task MixedScriptParagraph_ShapesAsOneLineWithItsMeasuredGlyphWidth()
    {
        var context = BrowsingContext.New(Configuration.Default.WithCss());
        var document = await context.OpenAsync(request => request.Content(
            $"<html><body style='margin:0'><p style='font-family:sans-serif;font-size:20px'>{Mixed}</p></body></html>"));

        var commands = new HtmlRenderer()
            .BuildDisplayList(document, new DefaultRenderDevice { ViewPortWidth = 600, ViewPortHeight = 200, FontSize = 20f })
            .Commands;

        var text = Assert.Single(commands.OfType<DrawTextCommand>());
        Assert.Equal(Mixed, text.Text);
        Assert.Equal(0f, text.X, tolerance: 0.01f);

        // What layout measured and what painting will shape are the same run with the same font.
        var measured = Measurer.MeasureWidth(text.Text, ToFont(text));
        var direct = Measurer.MeasureWidth(Mixed, new RenderFont("sans-serif", 20f, 400f, false, 0f));

        Assert.True(measured > 0f, $"Expected \"{Mixed}\" to have a non-zero width.");
        Assert.Equal(direct, measured, tolerance: 0.01f);

        var boundaries = Measurer.GetClusterBoundaries(text.Text, ToFont(text));

        Assert.Equal(0, boundaries[0]);
        Assert.Equal(Mixed.Length, boundaries[^1]);

        for (var index = 1; index < boundaries.Count; index++)
        {
            Assert.True(boundaries[index] > boundaries[index - 1],
                $"Cluster boundaries are not strictly ascending at {index}: {string.Join(", ", boundaries)}.");
        }
    }

    [Fact]
    public async Task MixedScriptText_DoesNotChangeLineGeometry()
    {
        var latinOnly = await LayoutDocumentAsync($"<html><body style='margin:0'><p style=\"font-family:sans-serif;font-size:20px\">{Latin}</p><div style=\"height:10px;background:rgb(255,0,0)\"></div></body></html>");
        var mixed = await LayoutDocumentAsync($"<html><body style='margin:0'><p style=\"font-family:sans-serif;font-size:20px\">{Mixed}</p><div style=\"height:10px;background:rgb(255,0,0)\"></div></body></html>");

        // The baseline the text sits on and the following block's top are the line metrics: a
        // fallback that changed them would move both.
        Assert.Equal(SingleText(latinOnly).Y, SingleText(mixed).Y, tolerance: 0.01f);
        Assert.Equal(RedBlock(latinOnly).Rect.Y, RedBlock(mixed).Rect.Y, tolerance: 0.01f);
    }

    [Fact]
    public async Task ExplicitLineHeight_PlacesMixedScriptLinesAtTheAuthoredDistance()
    {
        var commands = await LayoutDocumentAsync(
            "<html><body style='margin:0'><p style='font-family:sans-serif;font-size:20px;line-height:30px'>Hello Привет<br>नमस्ते</p></body></html>");

        var texts = commands.OfType<DrawTextCommand>().ToList();

        Assert.Equal(2, texts.Count);
        Assert.Equal("Hello Привет", texts[0].Text);
        Assert.Equal("नमस्ते", texts[1].Text);
        Assert.Equal(0f, texts[0].X, tolerance: 0.01f);
        Assert.Equal(0f, texts[1].X, tolerance: 0.01f);
        Assert.Equal(30f, texts[1].Y - texts[0].Y, tolerance: 0.01f);

        Assert.Equal("sans-serif", texts[0].FontFamily);
        Assert.True(Measurer.MeasureWidth(texts[0].Text, ToFont(texts[0])) > 0f);
        Assert.True(Measurer.MeasureWidth(texts[1].Text, ToFont(texts[1])) > 0f);
    }

    private static void AssertAllCovered(SKTypeface typeface, string text)
    {
        foreach (var rune in text.EnumerateRunes())
        {
            Assert.True(typeface.GetGlyph(rune.Value) != 0,
                $"U+{rune.Value:X4} ('{rune}') has no glyph in {typeface.FamilyName}.");
        }
    }

    private static SKTypeface LoadBundledTypeface(string fileName)
    {
        var resource = $"TervForge.HtmlRenderer.Resources.Fonts.{fileName}";
        using var stream = typeof(SkiaRenderBackend).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Bundled font resource not found: {resource}");

        return SKTypeface.FromStream(stream)
            ?? throw new InvalidOperationException($"Unable to load bundled font resource: {resource}");
    }

    private static RenderFont Font(string family) => new(family, 20f, 400f, false, 0f);

    private static RenderFont ToFont(DrawTextCommand command) =>
        new(command.FontFamily, command.FontSize, command.FontWeight, command.IsItalic, command.LetterSpacing,
            null, command.FontStretch, command.IsRightToLeft, command.FontFeatures);

    private static async Task<List<RenderCommand>> LayoutDocumentAsync(string html)
    {
        var context = BrowsingContext.New(Configuration.Default.WithCss());
        var document = await context.OpenAsync(request => request.Content(html));

        return new HtmlRenderer()
            .BuildDisplayList(document, new DefaultRenderDevice { ViewPortWidth = 600, ViewPortHeight = 200, FontSize = 20f })
            .Commands
            .ToList();
    }

    private static DrawTextCommand SingleText(List<RenderCommand> commands) =>
        Assert.Single(commands.OfType<DrawTextCommand>());

    private static FillRectCommand RedBlock(List<RenderCommand> commands) =>
        Assert.Single(commands.OfType<FillRectCommand>().Where(command =>
            command.Paint is RenderColorPaint && command.Color == new RenderColor(255, 0, 0)));
}
