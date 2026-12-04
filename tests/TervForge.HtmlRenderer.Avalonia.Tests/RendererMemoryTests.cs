using System.Runtime.CompilerServices;
using SkiaSharp;
using TervForge.HtmlRenderer.Rendering;
using TervForge.HtmlRenderer.Skia.Skia;

namespace TervForge.HtmlRenderer.Avalonia.Tests;

public sealed class RendererMemoryTests
{
    [Fact]
    public void RenderToCanvas_DiscardedPage_ReleasesTextAndFontDataWithoutAnotherFrame()
    {
        var (list, command, fontData) = DrawPage();

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(list.IsAlive);
        Assert.False(command.IsAlive);
        Assert.False(fontData.IsAlive);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference List, WeakReference Command, WeakReference FontData) DrawPage()
    {
        using var fontStream = typeof(SkiaRenderBackend).Assembly.GetManifestResourceStream(
            "TervForge.HtmlRenderer.Resources.Fonts.DejaVuSans.ttf")!;
        using var buffer = new MemoryStream();
        fontStream.CopyTo(buffer);
        var bytes = buffer.ToArray();
        var face = new FontFace("Embedded", 400, false, [FontFaceSource.FromData(bytes)]);
        var list = new DisplayList { Fonts = new FontFaceSet([face]) };
        list.DrawText("Visible text", 8, 28, new RenderColor(0, 0, 0, 255), 16, "Embedded");
        using var surface = SKSurface.Create(new SKImageInfo(320, 160))!;
        var backend = new SkiaRenderBackend();
        backend.MeasureWidth("Visible text", new RenderFont("Embedded", 16, 400, false, 0, list.Fonts));
        backend.RenderToCanvas(list, surface.Canvas, surface);
        return (new WeakReference(list), new WeakReference(list.Commands[0]), new WeakReference(bytes));
    }
}
