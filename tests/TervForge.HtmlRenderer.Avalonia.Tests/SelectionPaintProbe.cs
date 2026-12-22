using System.Diagnostics;
using System.Text;
using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using SkiaSharp;
using TervForge.HtmlRenderer.Skia.Skia;
using Xunit.Abstractions;

namespace TervForge.HtmlRenderer.Avalonia.Tests;

/// <summary>
/// Measures what dragging a selection over a long page costs per pointer move, by phase, with the calls the
/// Avalonia control makes: the harness extends the selection, the selection is painted onto the page's list,
/// and that list is drawn into the viewport. Runs only when SELECTION_PROBE is set (to the number of sections):
/// SELECTION_PROBE=3000 dotnet test -c Release --filter SelectionPaintProbe --logger "console;verbosity=detailed"
/// </summary>
public sealed class SelectionPaintProbe(ITestOutputHelper output)
{
    private const int Width = 1200, Height = 800, Moves = 50;

    [Theory]
    [InlineData("paragraphs", false)]
    [InlineData("paragraphs", true)]
    [InlineData("article", false)]
    [InlineData("article", true)]
    public async Task SelectionPaintProbe_ReportsMoveCost(string page, bool wholePage)
    {
        if (!int.TryParse(Environment.GetEnvironmentVariable("SELECTION_PROBE"), out var sections))
        {
            return;
        }

        AvaloniaRendererComposition.Configure();
        var device = new DefaultRenderDevice { ViewPortWidth = Width, ViewPortHeight = Height, FontSize = 16 };
        using var context = BrowsingContext.New(Configuration.Default.WithCss().WithRenderDevice(device));
        var document = await context.OpenAsync(request => request.Content(page == "article" ? BuildArticle(sections / 10) : BuildParagraphs(sections)));
        var harness = document.Context.GetDomHarness();
        var watch = Stopwatch.StartNew();
        var frame = harness.PrepareFrame();
        var pageHeight = frame.ContentHeight;
        var list = frame.DisplayList;
        output.WriteLine($"{page}, {(wholePage ? "sweep over the whole page" : "drag inside one screen")}: {document.All.Length} elements, {list.Commands.Count} commands, height {pageHeight:F0}, layout {watch.ElapsedMilliseconds} ms");

        var backend = new SkiaRenderBackend();
        using var surface = SKSurface.Create(new SKImageInfo(Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul))!;
        var top = wholePage ? 20 : pageHeight / 2;
        var distance = wholePage ? pageHeight - 40 : Height - 40;
        var scroll = wholePage ? 0 : top - 20;
        var phases = new List<double>[] { [], [], [], [] };

        Draw(list);
        watch.Restart();
        Assert.True(harness.BeginTextSelection(100, top));
        Draw(HtmlRenderer.WithSelection(document, list));
        output.WriteLine($"press: {watch.Elapsed.TotalMilliseconds:F1} ms");

        for (var move = 1; move <= Moves; move++)
        {
            var start = Stopwatch.GetTimestamp();
            harness.ExtendTextSelection(100 + (move * 7 % 600), top + (distance * move / Moves));
            var extended = Stopwatch.GetTimestamp();
            var painted = HtmlRenderer.WithSelection(document, list);
            var selected = Stopwatch.GetTimestamp();
            Draw(painted);
            var drawn = Stopwatch.GetTimestamp();
            phases[0].Add(Stopwatch.GetElapsedTime(start, extended).TotalMilliseconds);
            phases[1].Add(Stopwatch.GetElapsedTime(extended, selected).TotalMilliseconds);
            phases[2].Add(Stopwatch.GetElapsedTime(selected, drawn).TotalMilliseconds);
            phases[3].Add(Stopwatch.GetElapsedTime(start, drawn).TotalMilliseconds);
        }

        Assert.NotEmpty(document.GetSelection().ToString());

        foreach (var (name, times) in new[] { "extend", "paint selection", "draw viewport", "total per move" }.Zip(phases))
        {
            times.Sort();
            output.WriteLine($"{name}: median {times[Moves / 2]:F2} ms, p95 {times[(int)(Moves * 0.95)]:F2} ms");
        }

        void Draw(Rendering.DisplayList shown)
        {
            var canvas = surface.Canvas;
            canvas.Clear(SKColors.White);
            var save = canvas.Save();
            canvas.ClipRect(new SKRect(0, 0, Width, Height));
            canvas.Translate(0, -(float)scroll);
            backend.RenderToCanvas(shown, canvas, surface);
            canvas.RestoreToCount(save);
            surface.Flush();
        }
    }

    private static string BuildParagraphs(int count)
    {
        var page = new StringBuilder("<html><head><style>body{margin:8px;font:15px sans-serif} code{font-family:monospace} .note{color:#555}</style></head><body>");
        for (var index = 0; index < count; index++)
        {
            page.Append($"<p>Paragraph {index} has <b>bold</b>, <i>italic <a href=\"#{index}\">linked</a></i> and <code>code_{index}()</code> text, <span class=\"note\">with a note that is long enough to wrap the paragraph over a few lines of the page</span>, and then some more plain words to select.</p>");
        }
        return page.Append("</body></html>").ToString();
    }

    // like an encyclopedia article: many rules, nested wrappers, lists, tables, and references
    private static string BuildArticle(int sections)
    {
        var page = new StringBuilder("<html><head><style>body{margin:0;font:14px/1.6 sans-serif} .content{margin-left:176px;padding:20px} .infobox{float:right;width:270px;border:1px solid #aaa} table{border-collapse:collapse} td,th{border:1px solid #a2a9b1;padding:3px 6px} sup{font-size:80%} .edit{user-select:none}");
        for (var rule = 0; rule < 300; rule++)
        {
            page.Append($".skin .mw-{rule} > a, .content .c{rule} span {{ color: #{rule:x3}; }} ");
        }
        page.Append("</style></head><body class=\"skin\"><div><div class=\"content\"><div><div class=\"output\">");
        for (var section = 0; section < sections; section++)
        {
            page.Append($"<section class=\"mw-{section % 300}\"><h2>Section {section} <span class=\"edit\">[edit]</span></h2>");
            if (section % 10 == 0)
            {
                page.Append("<table class=\"infobox\">").Append(string.Concat(Enumerable.Range(0, 8).Select(row => $"<tr><th>Fact {row}</th><td>Value <a href=\"#\">{row}</a></td></tr>"))).Append("</table>");
            }
            for (var paragraph = 0; paragraph < 4; paragraph++)
            {
                page.Append("<p class=\"c").Append(paragraph).Append("\">").Append(string.Concat(Enumerable.Range(0, 6).Select(part => $"Sentence {part} of the text mentions <a href=\"#\">another article</a> and <i>a term</i> in some detail.<sup><a href=\"#\">[{part}]</a></sup> "))).Append("</p>");
            }
            page.Append("<ul>").Append(string.Concat(Enumerable.Range(0, 5).Select(item => $"<li>Item {item} with <a href=\"#\">a link</a></li>"))).Append("</ul></section>");
        }
        return page.Append("</div></div></div></div></body></html>").ToString();
    }
}
