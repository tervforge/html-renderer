using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using SkiaSharp;
using TervForge.HtmlRenderer.Rendering;
using TervForge.HtmlRenderer.Skia.Skia;

namespace TervForge.HtmlRenderer.Tests;

public sealed class SvgCssStyleParityTests
{
    [Fact]
    public async Task PresentationAttributes_FillMatchEquivalentStyleDeclarations()
    {
        using var attributes = await RenderAsync(
            """<svg width="20" height="20"><rect x="2" y="2" width="16" height="16" fill="rgb(255, 0, 0)"/></svg>""");
        using var style = await RenderAsync(
            """<svg width="20" height="20"><rect x="2" y="2" width="16" height="16" style="fill: rgb(255, 0, 0)"/></svg>""");

        AssertColor(SKColors.Red, attributes.GetPixel(10, 10));
        Assert.Equal(attributes.GetPixel(10, 10), style.GetPixel(10, 10));
    }

    [Fact]
    public async Task PresentationAttributes_StrokeMatchEquivalentStyleDeclarations()
    {
        using var attributes = await RenderAsync(
            """<svg width="20" height="20"><rect x="3" y="3" width="14" height="14" fill="none" stroke="rgb(0, 0, 255)" stroke-width="2"/></svg>""");
        using var style = await RenderAsync(
            """<svg width="20" height="20"><rect x="3" y="3" width="14" height="14" style="fill: none; stroke: rgb(0, 0, 255); stroke-width: 2"/></svg>""");

        AssertColor(SKColors.Blue, attributes.GetPixel(3, 10));
        Assert.Equal(attributes.GetPixel(3, 10), style.GetPixel(3, 10));
    }

    [Fact]
    public async Task PresentationAttributes_OpacityMatchEquivalentStyleDeclarations()
    {
        using var attributes = await RenderAsync(
            """<svg width="20" height="20"><rect width="20" height="20" fill="rgb(255, 0, 0)" opacity="0.5"/></svg>""");
        using var style = await RenderAsync(
            """<svg width="20" height="20"><rect width="20" height="20" style="fill: rgb(255, 0, 0); opacity: 0.5"/></svg>""");

        Assert.Equal(attributes.GetPixel(10, 10), style.GetPixel(10, 10));
        Assert.InRange(attributes.GetPixel(10, 10).Red, (byte)252, (byte)255);
        Assert.InRange(attributes.GetPixel(10, 10).Green, (byte)126, (byte)129);
    }

    [Fact]
    public async Task GroupStyle_InheritedByChildShape_MatchesEquivalentChildStyle()
    {
        using var inherited = await RenderAsync(
            """<svg width="20" height="20"><g style="fill: rgb(255, 0, 0); stroke: rgb(0, 0, 255); stroke-width: 2; opacity: 0.5"><rect x="3" y="3" width="14" height="14"/></g></svg>""");
        using var direct = await RenderAsync(
            """<svg width="20" height="20"><rect x="3" y="3" width="14" height="14" style="fill: rgb(255, 0, 0); stroke: rgb(0, 0, 255); stroke-width: 2; opacity: 0.5"/></svg>""");

        Assert.Equal(inherited.GetPixel(10, 10), direct.GetPixel(10, 10));
        Assert.Equal(inherited.GetPixel(3, 10), direct.GetPixel(3, 10));
        Assert.InRange(inherited.GetPixel(10, 10).Red, (byte)252, (byte)255);
        Assert.InRange(inherited.GetPixel(3, 10).Blue, (byte)189, (byte)193);
    }

    private static async Task<SKBitmap> RenderAsync(string svg)
    {
        var context = BrowsingContext.New(Configuration.Default.WithCss());
        var document = await context.OpenAsync(request => request.Content(
            $"""<html><body style="margin: 0; background: white">{svg}</body></html>"""));
        var device = new DefaultRenderDevice { ViewPortWidth = 20, ViewPortHeight = 20, FontSize = 16 };
        return SKBitmap.Decode(new HtmlRenderer().RenderToPng(document, device).Data.ToArray());
    }

    private static void AssertColor(SKColor expected, SKColor actual)
    {
        Assert.InRange(actual.Red, (byte)Math.Max(0, expected.Red - 3), (byte)Math.Min(255, expected.Red + 3));
        Assert.InRange(actual.Green, (byte)Math.Max(0, expected.Green - 3), (byte)Math.Min(255, expected.Green + 3));
        Assert.InRange(actual.Blue, (byte)Math.Max(0, expected.Blue - 3), (byte)Math.Min(255, expected.Blue + 3));
        Assert.True(actual.Alpha >= 250, $"expected {expected}, got {actual}");
    }
}
