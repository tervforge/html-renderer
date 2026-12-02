namespace TervForge.HtmlRenderer.Tests;

using AngleSharp;
using AngleSharp.Css;
using AngleSharp.Dom;

/// <summary>
/// A host that reads the size of a page and then prepares it to be shown gets the layout that
/// answered the read, which must be the page as laid out from scratch.
/// </summary>
public sealed class MeasuredLayoutReuseTests
{
    private const string Page = """
        <style>body { margin: 0; font: 14px sans-serif } td { border: 1px solid #888; padding: 2px }</style>
        <p>Text <b>bold</b></p><table><tr><td>1</td><td>two</td></tr><tr><td>3</td><td>four</td></tr></table>
        """;

    [Fact]
    public async Task TheLayoutThatMeasuredThePageIsThePageAsLaidOut()
    {
        var (document, device) = await OpenAsync(Page);
        _ = document.DocumentElement!.GetScrollWidth();

        var measured = State(document).TakeFullPageLayout(document);
        var (list, height) = new HtmlRenderer().BuildFullPageLayoutWithoutSelection(document, device);

        Assert.NotNull(measured);
        Assert.Equal(height, measured.Value.ContentHeight);
        Assert.Equal(Describe(list), Describe(measured.Value.DisplayList));
    }

    [Fact]
    public async Task AChangeAfterTheMeasureIsLaidOut()
    {
        var (document, device) = await OpenAsync(Page);
        _ = document.DocumentElement!.GetScrollWidth();
        document.Body!.AppendChild(document.CreateElement("div")).TextContent = "added";

        var measured = State(document).TakeFullPageLayout(document);
        var (list, height) = new HtmlRenderer().BuildFullPageLayoutWithoutSelection(document, device);

        if (measured is { } layout)
        {
            Assert.Equal(height, layout.ContentHeight);
            Assert.Equal(Describe(list), Describe(layout.DisplayList));
        }

        // taken once: kept no longer than it is needed
        Assert.Null(State(document).TakeFullPageLayout(document));
    }

    private static InteractiveHtmlRendererState State(IDocument document) =>
        (InteractiveHtmlRendererState)document.Context.GetDomHarness();

    private static string Describe(Rendering.DisplayList list) => string.Join('\n', list.Commands.Select(command => command.ToString()));

    private static async Task<(IDocument Document, DefaultRenderDevice Device)> OpenAsync(string body)
    {
        var device = new DefaultRenderDevice { ViewPortWidth = 500, ViewPortHeight = 300, FontSize = 16 };
        var context = BrowsingContext.New(Configuration.Default.WithCss().WithRenderDevice(device));
        var document = await context.OpenAsync(request => request.Content($"<html><body>{body}</body></html>"));
        context.GetDomHarness().IsTextSelectionEnabled = false;
        return (document, device);
    }
}
