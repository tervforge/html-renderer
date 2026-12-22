namespace TervForge.HtmlRenderer.Tests;

using System.Text;
using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Html.Dom;

/// <summary>
/// Elements styled alike share the creation of their style maps, which must give the same frame
/// as creating each of them.
/// </summary>
public sealed class StyleSharingTests
{
    private const string Switch = "TervForge.HtmlRenderer.DisableStyleSharing";
    private static readonly DefaultRenderDevice Device = new() { ViewPortWidth = 800, ViewPortHeight = 600, FontSize = 16 };

    [Theory]
    // rows told apart by position, cells by their attributes, collapsed borders changing the maps of cells
    [InlineData("tr:nth-child(even) td { background: #eee } td.n { color: blue; text-align: right } li:first-child { font-weight: bold }")]
    // a sibling combinator turns sharing off
    [InlineData("td + td { border-left: 3px solid red } tr ~ tr td { padding-top: 5px }")]
    [InlineData(":focus { color: red; outline: 2px solid red } a:link { color: green }")]
    public async Task SharingStyleMapsGivesTheSameFrame(string css)
    {
        var html = new StringBuilder($$"""
            <style>
              body { margin: 0; font: 14px sans-serif }
              table { border-collapse: collapse } td { border: 1px solid #888; padding: 2px 6px }
              .wide td { border-width: 3px }
              {{css}}
            </style>
            """);

        for (var i = 0; i < 20; i++)
        {
            html.Append($"""<table class="{(i % 3 == 0 ? "wide" : "")}"><tbody>""");

            for (var row = 0; row < 4; row++)
            {
                html.Append($"""<tr><td class="n">{row}</td><td>name {i}</td><td style="{(row == 2 ? "color: red" : "")}">x</td></tr>""");
            }

            html.Append($"""</tbody></table><ul><li>a</li><li>b <a href="#x">link</a></li><li lang="de">c</li></ul>""");
        }

        var shared = await LayOutAsync(html.ToString());

        AppContext.SetSwitch(Switch, true);

        try
        {
            var created = await LayOutAsync(html.ToString());

            Assert.Equal(created.Boxes, shared.Boxes);
            Assert.Equal(created.Pixels, shared.Pixels);
        }
        finally
        {
            AppContext.SetSwitch(Switch, false);
        }
    }

    private static async Task<(string Boxes, byte[] Pixels)> LayOutAsync(string body)
    {
        var context = BrowsingContext.New(Configuration.Default.WithCss().WithRenderDevice(Device));
        var document = await context.OpenAsync(request => request.Content($"<html><body>{body}</body></html>"));
        // one of the links has focus, which only it is styled with
        (document.QuerySelectorAll("a")[3] as IHtmlElement)?.DoFocus();
        var harness = document.Context.GetDomHarness();
        var pixels = harness.PrepareFrame().Rasterize().Data;
        var boxes = string.Join('\n', document.All.Select(element => element.GetBoundingClientRect()).Select(rect => $"{rect.Left} {rect.Top} {rect.Width} {rect.Height}"));
        return (boxes, pixels);
    }
}
