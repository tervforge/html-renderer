namespace TervForge.HtmlRenderer.Tests;

using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.CssParser.Dom;
using TervForge.HtmlRenderer.HtmlParser.Dom;

/// <summary>
/// The faces of an <c>@font-face</c> rule are created once and kept while the rule says the same:
/// a rule changed through the CSSOM, added or removed is read anew.
/// </summary>
public sealed class FontFaceCacheTests
{
    private const string Rules = """
        @font-face { font-family: First; src: local("Serif"); font-weight: 700; font-display: swap }
        @font-face { font-family: Second; src: local("Sans"), local("Serif") }
        """;

    [Fact]
    public async Task AnUnchangedRuleKeepsItsFace()
    {
        var (document, _) = await OpenAsync();

        var first = FontFaceLoader.LoadCss(document);
        var second = FontFaceLoader.LoadCss(document);

        Assert.Equal(2, first.Count);
        Assert.Same(first[0], second[0]);
        Assert.Same(first[1], second[1]);
        Assert.Equal("swap", first[0].Display);
        Assert.Equal(700f, first[0].Weight);
    }

    [Fact]
    public async Task ARuleChangedThroughTheCssomGetsANewFace()
    {
        var (document, sheet) = await OpenAsync();
        var before = FontFaceLoader.LoadCss(document);
        var rule = sheet.Rules.OfType<ICssFontFaceRule>().First();

        rule.Family = "Renamed";
        rule.Source = "local(\"Mono\")";
        var after = FontFaceLoader.LoadCss(document);

        Assert.NotSame(before[0], after[0]);
        Assert.Equal("Renamed", after[0].Family);
        Assert.Equal("Mono", Assert.Single(after[0].Sources).LocalFamily);
        Assert.Same(before[1], after[1]);
    }

    [Fact]
    public async Task ARuleChangedByADescriptorAloneGetsANewFace()
    {
        var (document, sheet) = await OpenAsync();
        var before = FontFaceLoader.LoadCss(document);

        sheet.Rules.OfType<ICssFontFaceRule>().First().Weight = "300";
        var after = FontFaceLoader.LoadCss(document);

        Assert.Equal(300f, after[0].Weight);
    }

    [Fact]
    public async Task RulesAddedAndRemovedAreReadAnew()
    {
        var (document, sheet) = await OpenAsync();
        FontFaceLoader.LoadCss(document);

        sheet.RemoveAt(0);
        sheet.Insert("@font-face { font-family: Third; src: local(\"Mono\") }", sheet.Rules.Length);
        var after = FontFaceLoader.LoadCss(document);

        Assert.Equal(["Second", "Third"], after.Select(face => face.Family));
    }

    [Fact]
    public async Task TheSameRulesInAnotherDocumentGetTheirOwnFaces()
    {
        var (first, _) = await OpenAsync();
        var (second, _) = await OpenAsync();

        Assert.NotSame(FontFaceLoader.LoadCss(first)[0], FontFaceLoader.LoadCss(second)[0]);
    }

    private static async Task<(IDocument Document, ICssStyleSheet Sheet)> OpenAsync()
    {
        var context = BrowsingContext.New(Configuration.Default.WithCss());
        var document = await context.OpenAsync(request => request.Content($"<html><head><style>{Rules}</style></head><body>text</body></html>"));
        return (document, (ICssStyleSheet)document.StyleSheets[0]);
    }
}
