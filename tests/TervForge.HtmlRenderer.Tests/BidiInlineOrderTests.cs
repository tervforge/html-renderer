using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer.Tests;

/// <summary>
/// Bidirectional inline layout and selection: the paragraph "שלום 123 abc עולם" is
/// right-to-left, its digits stay left-to-right inside it, and "abc" is an inline link. Layout has
/// to paint the runs in visual order, and the pointer has to map back to the logical text,
/// including across the visual boundary between the link and the Hebrew word.
/// </summary>
public sealed class BidiInlineOrderTests
{
    private const string Paragraph =
        "<p id='p' style='font:20px/30px monospace;direction:rtl;margin:0'>" +
        "שלום 123 <a id='link' href='#x'>abc</a> עולם</p>";

    // the bundled monospace font at 20px, as in TextSelectionTests
    private const float CharWidth = 12.04f;

    private static readonly DefaultRenderDevice Device = new() { ViewPortWidth = 600, ViewPortHeight = 200, FontSize = 16 };

    [Fact]
    public async Task MixedDirectionParagraph_PaintsRunsInVisualOrder()
    {
        var (_, commands) = await OpenAsync();

        var visual = commands
            .Where(command => command.Text.Trim().Length > 0)
            .OrderBy(command => command.X)
            .ToList();

        // The paragraph is right-to-left, so "שלום" (first in logical order) ends up rightmost.
        // The digits keep their own left-to-right order, and the link text sits between them.
        Assert.Equal(["עולם", "abc", "123", "שלום"], visual.Select(command => command.Text));
        Assert.Equal([true, false, false, true], visual.Select(command => command.IsRightToLeft));
        Assert.True(visual.Zip(visual.Skip(1)).All(pair => pair.First.X < pair.Second.X));
        Assert.All(visual, command => Assert.Equal(visual[0].Y, command.Y, tolerance: 0.01f));
    }

    [Fact]
    public async Task PointerSelectionWithinTheLink_SelectsItsLogicalCharacters()
    {
        var (document, commands) = await OpenAsync();
        var link = commands.Single(command => command.Text == "abc");

        var harness = document.Context.GetDomHarness();
        harness.BeginTextSelection(link.X + 2f, 15f);
        harness.ExtendTextSelection(link.X + 20f, 15f);
        harness.EndTextSelection();

        var selection = document.GetSelection();

        Assert.Equal("ab", harness.SelectedText);
        Assert.Equal("ab", selection.ToString());
        Assert.Equal("abc", selection.AnchorNode!.TextContent);
        Assert.Equal(0, selection.AnchorOffset);
        Assert.Equal(2, selection.FocusOffset);
        Assert.Equal("forward", selection.Direction);
    }

    [Fact]
    public async Task PointerSelectionAcrossTheVisualBoundary_SelectsTheLogicalRange()
    {
        var (document, commands) = await OpenAsync();
        var link = commands.Single(command => command.Text == "abc");
        var world = commands.Single(command => command.Text == "עולם");

        // "עולם" is visually left of the link but follows it in logical order, so dragging left
        // from the link selects the link and then the rest of the paragraph, not the text before it.
        var harness = document.Context.GetDomHarness();
        harness.BeginTextSelection(link.X + 2f, 15f);
        harness.ExtendTextSelection(world.X + 2f, 15f);
        harness.EndTextSelection();

        var selection = document.GetSelection();

        Assert.Equal("abc עולם", harness.SelectedText);
        Assert.Equal("abc עולם", selection.ToString());
        Assert.Equal("abc", selection.AnchorNode!.TextContent);
        Assert.Equal(0, selection.AnchorOffset);
        Assert.Equal(" עולם", selection.FocusNode!.TextContent);
        Assert.Equal(5, selection.FocusOffset);
        // The drag moves left physically, but the anchor is earlier in the DOM than the focus.
        Assert.Equal("forward", selection.Direction);
    }

    [Fact]
    public async Task PointerSelectionOverDigitsInRightToLeftText_SelectsTheDigits()
    {
        var (document, commands) = await OpenAsync();
        var digits = commands.Single(command => command.Text == "123");

        var harness = document.Context.GetDomHarness();
        harness.BeginTextSelection(digits.X + CharWidth + 2f, 15f);
        harness.ExtendTextSelection(digits.X + (3f * CharWidth) - 2f, 15f);
        harness.EndTextSelection();

        var selection = document.GetSelection();

        // "23" are offsets 6 and 8 of the logical text node "שלום 123 ", not a visual index.
        Assert.Equal("23", harness.SelectedText);
        Assert.Equal("23", selection.ToString());
        Assert.Equal("שלום 123 ", selection.AnchorNode!.TextContent);
        Assert.Equal(6, selection.AnchorOffset);
        Assert.Equal(8, selection.FocusOffset);
        Assert.Equal("forward", selection.Direction);
    }

    private static async Task<(IDocument Document, List<DrawTextCommand> Commands)> OpenAsync()
    {
        var context = BrowsingContext.New(Configuration.Default.WithCss().WithRenderDevice(Device));
        var document = await context.OpenAsync(request => request.Content(
            $"<html><head><style>html, body {{ margin: 0; padding: 0; }}</style></head><body>{Paragraph}</body></html>"));

        document.Context.GetDomHarness().PrepareFrame();

        var commands = new HtmlRenderer()
            .BuildDisplayList(document, Device)
            .Commands
            .OfType<DrawTextCommand>()
            .ToList();

        return (document, commands);
    }
}
