namespace TervForge.HtmlRenderer.Tests;

using TervForge.HtmlRenderer.CssParser.Values;
using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;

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

    [Fact]
    public async Task KeptInPlace_IsCopiedWhereKeptBeforeAChange_AndAChangeWithoutThatIsSeen()
    {
        var context = BrowsingContext.New(Configuration.Default);
        var document = await context.OpenAsync(response => response.Content("<p></p><div></div>"));
        var kept = new Dictionary<IElement, HtmlRenderer.StyleMap>(ReferenceEqualityComparer.Instance);
        var p = document.QuerySelector("p")!;
        var div = document.QuerySelector("div")!;

        var preserved = new HtmlRenderer.StyleMap { ["color"] = "red" };
        preserved.SetRawLength("width", new CssLengthValue(10, CssLengthValue.Unit.Px));
        preserved.KeepIn(kept, p);
        Assert.Same(preserved, kept[p]);
        Assert.True(preserved.IsAsKept);

        preserved.PreserveKept();
        preserved["color"] = "blue";
        preserved.SetRawLength("width", new CssLengthValue(20, CssLengthValue.Unit.Px));

        Assert.NotSame(preserved, kept[p]);
        Assert.Equal("red", kept[p]["color"]);
        Assert.Equal(10, Pixels(kept[p], "width"));
        Assert.True(kept[p].IsAsKept);

        var changed = new HtmlRenderer.StyleMap { ["color"] = "red" };
        changed.KeepIn(kept, div);
        changed["color"] = "green";

        Assert.Same(changed, kept[div]);
        Assert.False(changed.IsAsKept);
    }
}
