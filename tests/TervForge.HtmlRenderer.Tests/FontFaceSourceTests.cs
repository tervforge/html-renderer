namespace TervForge.HtmlRenderer.Tests;

using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.Rendering;
using TervForge.HtmlRenderer.Skia.Skia;

/// <summary>
/// The sources of an <c>@font-face</c> rule are read from its parsed src value, in order, with the
/// fonts inlined as data URIs decoded and the formats that cannot be drawn skipped.
/// </summary>
public sealed class FontFaceSourceTests
{
    private static readonly byte[] Font = ReadFont();

    [Fact]
    public async Task TheSourcesAreTakenInOrderAndUnsupportedFormatsAreSkipped()
    {
        var uri = $"data:font/ttf;base64,{Convert.ToBase64String(Font)}";
        var faces = await LoadAsync($$"""
            @font-face {
                font-family: "My Face";
                src: url(z.svg) format("svg"), url({{uri}}) format('truetype'), local("Serif"), local("Sans Bold");
                font-display: swap;
            }
            """);

        var face = Assert.Single(faces);
        Assert.Equal("My Face", face.Family);
        Assert.Equal("swap", face.Display);
        Assert.Collection(
            face.Sources,
            source => Assert.Equal(Font, source.Data),
            source => Assert.Equal("Serif", source.LocalFamily),
            source => Assert.Equal("Sans Bold", source.LocalFamily));
    }

    [Theory]
    [InlineData("url('{0}')")]
    [InlineData("url(\"{0}\") format(\"truetype\")")]
    [InlineData("url({0})")]
    public async Task AFontInlinedAsADataUriIsDecoded(string source)
    {
        var uri = $"data:font/ttf;base64,{Convert.ToBase64String(Font)}";
        var faces = await LoadAsync($"@font-face {{ font-family: Inline; src: {string.Format(source, uri)} }}");

        var face = Assert.Single(faces);
        Assert.Equal("auto", face.Display);
        Assert.Equal(Font, Assert.Single(face.Sources).Data);
    }

    [Fact]
    public async Task ABase64PayloadWithSpacesIsDecoded()
    {
        var base64 = Convert.ToBase64String(Font);
        var spaced = string.Join(' ', Enumerable.Range(0, (base64.Length + 75) / 76).Select(index => base64.Substring(index * 76, Math.Min(76, base64.Length - index * 76))));
        var faces = await LoadAsync($"@font-face {{ font-family: Spaced; src: url(\"data:font/ttf;base64,{spaced}\") }}");

        Assert.Equal(Font, Assert.Single(Assert.Single(faces).Sources).Data);
    }

    [Theory]
    [InlineData("url(\"data:font/ttf;base64,!!!!\")")]
    [InlineData("url(\"data:font/ttf;base64,\")")]
    [InlineData("url(z.svg) format(\"svg\")")]
    public async Task ARuleWithNoUsableSourceGivesNoFace(string source)
    {
        Assert.Empty(await LoadAsync($"@font-face {{ font-family: Broken; src: {source} }}"));
    }

    private static async Task<IReadOnlyList<FontFace>> LoadAsync(string css)
    {
        var context = BrowsingContext.New(Configuration.Default.WithCss());
        var document = await context.OpenAsync(request => request.Content($"<html><head><style>{css}</style></head><body>text</body></html>"));
        return FontFaceLoader.LoadCss(document);
    }

    private static byte[] ReadFont()
    {
        using var stream = typeof(SkiaRenderBackend).Assembly.GetManifestResourceStream("TervForge.HtmlRenderer.Resources.Fonts.DejaVuSerif.ttf")!;
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}
