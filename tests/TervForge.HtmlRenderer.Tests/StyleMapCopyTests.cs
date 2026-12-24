namespace TervForge.HtmlRenderer.Tests;

using TervForge.HtmlRenderer.CssParser.Values;

/// <summary>
/// A copy of a style map shares the raw lengths with its source until either changes them.
/// </summary>
public sealed class StyleMapCopyTests
{
    [Fact]
    public void Copy_ChangingTheRawLengthsOfEither_LeavesTheOtherAsItWas()
    {
        var source = new HtmlRenderer.StyleMap();
        source.SetRawLength("width", new CssLengthValue(10, CssLengthValue.Unit.Px));
        source.SetRawLength("height", new CssLengthValue(20, CssLengthValue.Unit.Px));

        var copy = source.Copy();
        copy.SetRawLength("width", new CssLengthValue(30, CssLengthValue.Unit.Px));
        copy.ClearRawLength("height");
        copy.SetRawLength("top", new CssLengthValue(5, CssLengthValue.Unit.Px));
        source.SetRawLength("left", new CssLengthValue(7, CssLengthValue.Unit.Px));

        Assert.Equal(10, Pixels(source, "width"));
        Assert.Equal(20, Pixels(source, "height"));
        Assert.Equal(7, Pixels(source, "left"));
        Assert.False(source.TryGetRawLength("top", out _));

        Assert.Equal(30, Pixels(copy, "width"));
        Assert.False(copy.TryGetRawLength("height", out _));
        Assert.Equal(5, Pixels(copy, "top"));
        Assert.False(copy.TryGetRawLength("left", out _));
    }

    [Fact]
    public void Reset_OfASharedSource_LeavesTheCopyAsItWas()
    {
        var source = new HtmlRenderer.StyleMap();
        source.SetRawLength("width", new CssLengthValue(10, CssLengthValue.Unit.Px));

        var copy = source.Copy();
        source.Reset();
        source.SetRawLength("width", new CssLengthValue(40, CssLengthValue.Unit.Px));

        Assert.Equal(10, Pixels(copy, "width"));
        Assert.Equal(40, Pixels(source, "width"));
    }

    private static double Pixels(HtmlRenderer.StyleMap map, string name) =>
        map.TryGetRawLength(name, out var value) ? value.Value : double.NaN;
}
