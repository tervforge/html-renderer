using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom.Geometry;
using TervForge.HtmlRenderer.HtmlParser.Dom;

namespace TervForge.HtmlRenderer.Tests;

/// <summary>
/// In the collapsing border model every grid line takes the widest border on it (a hidden one
/// takes them all away), and each cell gets half of each of its lines (see
/// HtmlRenderer.ResolveCollapsedBorders); the boxes of the cells are hit where they are.
/// </summary>
public sealed class CollapsedTableBorderTests
{
    private const string Page = """
        <html>
          <head>
            <style>
              html, body { margin: 0; padding: 0; font-family: sans-serif; font-size: 14px; }
              table { border-collapse: collapse; border: 4px solid rgb(0, 0, 0); }
              td { padding: 0; width: 50px; height: 20px; border: 2px solid rgb(0, 0, 0); }
              #b { border: 6px solid rgb(200, 0, 0); }
              #c { border-top: 3px hidden; }
            </style>
          </head>
          <body>
            <table id="t">
              <tr><td id="a">a</td><td id="b">b</td><td id="x">x</td></tr>
              <tr><td id="c">c</td><td id="d">d</td><td id="y">y</td></tr>
              <tr><td id="e">e</td><td id="f">f</td><td id="z">z</td></tr>
            </table>
          </body>
        </html>
        """;

    [Fact]
    public async Task EachGridLineTakesItsWidestBorderAndEachCellHalfOfIt()
    {
        var (document, harness) = await ParseAsync(Page);
        harness.PrepareFrame();

        var a = Box(document, "a");
        var b = Box(document, "b");
        var x = Box(document, "x");
        var c = Box(document, "c");
        var d = Box(document, "d");
        var e = Box(document, "e");
        var f = Box(document, "f");

        // the cells of a row and of a column meet in the middle of their line
        Assert.Equal(a.Right, b.Left, 3);
        Assert.Equal(b.Right, x.Left, 3);
        Assert.Equal(a.Bottom, c.Top, 3);
        Assert.Equal(c.Bottom, e.Top, 3);

        // b's 6px line under it makes the first two rows taller than the last, whose lines are
        // 2px, but the hidden line above c takes nothing from the second row, where d has b's line
        Assert.True(a.Height > e.Height, $"{a.Height} {e.Height}");
        Assert.True(d.Height > f.Height, $"{d.Height} {f.Height}");
        Assert.Equal(d.Height, c.Height, 3);
        Assert.Equal(d.Top, c.Top, 3);
        Assert.Equal(e.Width, a.Width, 3);
        Assert.Equal(x.Width, Box(document, "z").Width, 3);
    }

    [Fact]
    public async Task TheCellsOfACollapsedTableAreHitWhereTheyAre()
    {
        var (document, harness) = await ParseAsync(Page);
        harness.PrepareFrame();

        foreach (var id in new[] { "a", "b", "d", "z" })
        {
            var box = Box(document, id);
            Assert.Equal(id, document.ElementFromPoint(box.Left + box.Width / 2, box.Top + box.Height / 2)!.Id);
        }
    }

    private static IDomRect Box(IDocument document, string id) => document.GetElementById(id)!.GetBoundingClientRect();

    private static async Task<(IDocument Document, IDomHarness Harness)> ParseAsync(string html)
    {
        var context = BrowsingContext.New(Configuration.Default
            .WithCss()
            .WithRenderDevice(new DefaultRenderDevice
            {
                ViewPortWidth = 320,
                ViewPortHeight = 400,
                DeviceWidth = 320,
                DeviceHeight = 400,
                FontSize = 16,
            }));
        var document = await context.OpenAsync(request => request.Content(html));
        return (document, context.GetDomHarness());
    }
}
