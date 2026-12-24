using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.CssParser.Dom;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.HtmlParser.Html.Dom;

namespace TervForge.HtmlRenderer.Tests;

/// <summary>
/// A rule inserted into a style sheet (what CSS-in-JS libraries do) changes no element, so only
/// <see cref="DocumentStyleSheetChanges.NotifyStyleSheetsChanged"/> tells the layout kept since to go.
/// </summary>
public sealed class StyleSheetChangeTests
{
    [Fact]
    public async Task NotifiedRuleChangeLaysThePageOutAgain()
    {
        var context = BrowsingContext.New(Configuration.Default.WithCss().WithRenderDevice(new DefaultRenderDevice
        {
            ViewPortWidth = 400, ViewPortHeight = 300, DeviceWidth = 400, DeviceHeight = 300, FontSize = 16,
        }));
        var document = await context.OpenAsync(request => request.Content("""
            <style id="sheet">body { margin: 0 }</style><div id="box" class="css-a">box</div>
            """));
        var box = document.GetElementById("box")!;
        Assert.Equal(400, box.GetBoundingClientRect().Width, 0.5);

        var sheet = (ICssStyleSheet)((IHtmlStyleElement)document.GetElementById("sheet")!).Sheet!;
        sheet.Insert(".css-a { width: 123px }", sheet.Rules.Length);
        Assert.Equal(400, box.GetBoundingClientRect().Width, 0.5);

        document.NotifyStyleSheetsChanged();
        Assert.Equal(123, box.GetBoundingClientRect().Width, 0.5);
    }
}
