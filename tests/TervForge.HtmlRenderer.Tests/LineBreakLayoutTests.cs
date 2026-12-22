using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer.Tests;

/// <summary>
/// Lines break at the wrap opportunities of the Unicode line breaking algorithm, as in Chrome:
/// between ideographs, after a hyphen, and between the text of two elements. A 1px wide box
/// takes every opportunity, so each test reads the lines straight from the painted text.
/// </summary>
public sealed class LineBreakLayoutTests
{
    [Theory]
    [InlineData("中文字", "中|文|字")]
    [InlineData("你好。世界", "你|好。|世|界")]
    [InlineData("「東京」へ", "「東|京」|へ")]
    [InlineData("ちょっと", "ち|ょ|っ|と")]
    [InlineData("well-known", "well-|known")]
    [InlineData("and/or", "and/or")]
    [InlineData("Hello 世界", "Hello|世|界")]
    public async Task Text_BreaksAtEveryOpportunityInANarrowBox(string text, string expected)
    {
        var lines = await GetLinesAsync($"<div style='width:1px'>{text}</div>");

        Assert.Equal(expected, string.Join("|", lines));
    }

    [Theory]
    [InlineData("中文<b>字</b>", "中|文|字")]
    [InlineData("abc<b>中</b>def", "abc|中|def")]
    [InlineData("<b>东</b><i>京</i>", "东|京")]
    [InlineData("abc<b>def</b>", "abcdef")]
    [InlineData("well-<b>known</b>", "well-|known")]
    public async Task InlineContent_BreaksBetweenTheTextOfTwoElements(string html, string expected)
    {
        var lines = await GetLinesAsync($"<div style='width:1px'>{html} <span>x</span></div>");

        Assert.Equal(expected + "|x", string.Join("|", lines));
    }

    [Fact]
    public async Task InlineContent_KeepsAnEndingBoxOnTheLineAndMovesAStartingOne()
    {
        var document = await ParseAsync("""
            <html><body style="margin:0"><div style="width:1px">中<span id="a" style="padding-right:5px">文</span><span id="b" style="padding-left:5px">字</span></div></body></html>
            """);

        var a = document.GetElementById("a")!.GetBoundingClientRect();
        var b = document.GetElementById("b")!.GetBoundingClientRect();

        Assert.True(b.Top >= a.Bottom - 0.5, $"a {a.Top}-{a.Bottom}, b {b.Top}-{b.Bottom}");
        Assert.Equal(0d, b.Left, 1);
    }

    [Theory]
    [InlineData("white-space:nowrap")]
    [InlineData("white-space:pre")]
    public async Task Text_DoesNotBreakWhereWrappingIsOff(string style)
    {
        var lines = await GetLinesAsync($"<div style='width:1px;{style}'>中文字</div>");

        Assert.Equal("中文字", string.Join("|", lines));
    }

    [Fact]
    public async Task MinContentWidth_IsTheWidestPartBetweenOpportunities()
    {
        var document = await ParseAsync("""
            <html><body style="margin:0">
              <span id="one" style="display:inline-block;width:min-content">中</span><br>
              <span id="three" style="display:inline-block;width:min-content">中文字</span><br>
              <span id="word" style="display:inline-block;width:min-content">known</span><br>
              <span id="hyphenated" style="display:inline-block;width:min-content">well-known</span>
            </body></html>
            """);

        double Width(string id) => document.GetElementById(id)!.GetBoundingClientRect().Width;

        Assert.Equal(Width("one"), Width("three"), 1);
        Assert.Equal(Width("word"), Width("hyphenated"), 1);
    }

    private static async Task<string[]> GetLinesAsync(string bodyHtml)
    {
        var document = await ParseAsync($"<html><body style='margin:0'>{bodyHtml}</body></html>");
        var commands = new HtmlRenderer()
            .BuildDisplayList(document, new DefaultRenderDevice { ViewPortWidth = 400, ViewPortHeight = 400, FontSize = 16f })
            .Commands.OfType<DrawTextCommand>();

        // the text painted on one line, in runs of one style, joined in order
        return [.. commands
            .GroupBy(command => MathF.Round(command.Y))
            .OrderBy(line => line.Key)
            .Select(line => string.Concat(line.OrderBy(command => command.X).Select(command => command.Text)).Trim())];
    }

    private static async Task<IDocument> ParseAsync(string html)
    {
        var context = BrowsingContext.New(Configuration.Default
            .WithCss()
            .WithRenderDevice(new DefaultRenderDevice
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
