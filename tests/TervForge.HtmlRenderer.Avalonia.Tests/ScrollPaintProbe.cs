using System.Diagnostics;
using System.Text;
using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using SkiaSharp;
using TervForge.HtmlRenderer.Skia.Skia;
using Xunit.Abstractions;

namespace TervForge.HtmlRenderer.Avalonia.Tests;

/// <summary>
/// Measures what scrolling a long page costs per frame: the page is laid out once, as the Avalonia
/// control does, then its display list is replayed into a viewport-sized surface at a moving
/// scroll offset, the way the control's draw operation replays it every frame. Runs only when
/// PAINT_PROBE is set (PAINT_PROBE=3000 dumps by default, PAINT_PROBE_FRAMES=200):
/// PAINT_PROBE=1 dotnet test -c Release --filter ScrollPaintProbe --logger "console;verbosity=detailed"
/// </summary>
public sealed class ScrollPaintProbe(ITestOutputHelper output)
{
    private const int Width = 1200, Height = 800;

    [Fact]
    public async Task ScrollPaintProbe_ReportsFrameCost()
    {
        if (Environment.GetEnvironmentVariable("PAINT_PROBE") is not { } setting)
        {
            return;
        }

        var dumps = int.TryParse(setting, out var count) && count > 1 ? count : 3000;
        var frames = int.TryParse(Environment.GetEnvironmentVariable("PAINT_PROBE_FRAMES"), out var frameCount) ? frameCount : 200;


        AvaloniaRendererComposition.Configure();
        var device = new DefaultRenderDevice { ViewPortWidth = Width, ViewPortHeight = Height, FontSize = 16 };
        using var context = BrowsingContext.New(Configuration.Default.WithCss().WithRenderDevice(device));
        var document = await context.OpenAsync(request => request.Content(BuildPage(dumps)));

        var watch = Stopwatch.StartNew();
        var (list, pageHeight) = new HtmlRenderer().BuildFullPageLayoutWithoutSelection(document, device);
        output.WriteLine($"elements: {document.All.Length}, layout: {watch.ElapsedMilliseconds} ms, page height: {pageHeight:F0}");
        output.WriteLine("commands: " + string.Join(", ", list.Commands.GroupBy(c => c.GetType().Name).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}")));

        var backend = new SkiaRenderBackend();
        using var surface = SKSurface.Create(new SKImageInfo(Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul))!;
        var canvas = surface.Canvas;

        double Frame(float scrollY)
        {
            var start = Stopwatch.GetTimestamp();
            canvas.Clear(SKColors.White);
            // as Avalonia hands the canvas over: clipped to the visible area, translated by the scroll
            var save = canvas.Save();
            canvas.ClipRect(new SKRect(0, 0, Width, Height));
            canvas.Translate(0, -scrollY);
            backend.RenderToCanvas(list, canvas, surface);
            canvas.RestoreToCount(save);
            surface.Flush();
            return Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }

        static double Rss()
        {
            using var process = Process.GetCurrentProcess();
            return process.WorkingSet64 / 1048576.0;
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();
        var rssBefore = Rss();
        var first = Frame(0);
        GC.Collect();
        var gen0 = GC.CollectionCount(0);
        var gen1 = GC.CollectionCount(1);
        var gen2 = GC.CollectionCount(2);
        var allocatedBefore = GC.GetTotalAllocatedBytes(true);
        var times = new List<double>();
        var bytes = new List<long>();
        var scroll = (float)(pageHeight / 3);

        for (var frame = 0; frame < frames; frame++)
        {
            var before = GC.GetTotalAllocatedBytes(true);
            times.Add(Frame(scroll));
            bytes.Add(GC.GetTotalAllocatedBytes(true) - before);
            scroll += 60;
        }

        var allocated = GC.GetTotalAllocatedBytes(true) - allocatedBefore;
        times.Sort();
        bytes.Sort();
        var rssAfter = Rss();
        output.WriteLine($"first frame: {first:F1} ms");
        output.WriteLine($"frames: {frames}, time median {times[frames / 2]:F2} ms, p95 {times[(int)(frames * 0.95)]:F2} ms");
        output.WriteLine($"managed alloc/frame: median {bytes[frames / 2] / 1024.0:F0} KB, total {allocated / 1048576.0:F1} MB");
        output.WriteLine($"gen0: {GC.CollectionCount(0) - gen0}, gen1: {GC.CollectionCount(1) - gen1}, gen2: {GC.CollectionCount(2) - gen2}");
        GC.Collect();
        GC.WaitForPendingFinalizers();
        output.WriteLine($"RSS before frames {rssBefore:F0} MB, after {rssAfter:F0} MB, after a full GC {Rss():F0} MB; managed heap {GC.GetTotalMemory(false) / 1048576.0:F0} MB");
    }

    static string BuildPage(int dumps)
    {
        var page = new StringBuilder("<html><head><style>");
        page.Append("body{margin:0;font-family:sans-serif;font-size:13px;color:#222;background:#fafafa}");
        for (var rule = 0; rule < 40; rule++)
        {
            page.Append($".theme-{rule} .k{{color:#{rule * 6:x2}3355;padding:1px {rule % 5}px}} .theme-{rule} td.v{{border-bottom:1px solid #ddd;font-weight:{(rule % 2 == 0 ? 400 : 600)}}}\n");
        }
        page.Append(".dump{margin:6px 8px;border:1px solid #ccc;border-radius:3px;background:#fff}");
        page.Append(".dump>.h{background:#eef;padding:2px 6px;font-weight:bold}");
        page.Append(".dump table{border-collapse:collapse;width:100%} .dump th{text-align:left;color:#555;width:30%} .dump td{padding:1px 4px}");
        page.Append("</style></head><body>");
        for (var dump = 0; dump < dumps; dump++)
        {
            page.Append($"<div class=\"dump theme-{dump % 40}\"><div class=\"h\">Result #{dump} <span>Dictionary&lt;string, object&gt;</span></div><table>");
            for (var row = 0; row < 10; row++)
            {
                page.Append($"<tr><th class=\"k\">Property{row}</th><td class=\"v\">value {dump * 10 + row} of the dump, text</td></tr>");
            }
            page.Append("</table></div>");
        }
        return page.Append("</body></html>").ToString();
    }
}
