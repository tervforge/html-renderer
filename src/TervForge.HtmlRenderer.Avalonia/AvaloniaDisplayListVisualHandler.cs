using Avalonia;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.Skia;
using TervForge.HtmlRenderer.Rendering;
using TervForge.HtmlRenderer.Skia.Skia;

namespace TervForge.HtmlRenderer.Avalonia;

/// <summary>
/// Paints the page of the control in its composition visual, so a frame that changes a part of
/// the page only (e.g. a spinner turning) has the compositor paint that part again, not the
/// whole window.
/// </summary>
internal sealed class AvaloniaDisplayListVisualHandler(SkiaRenderBackend backend) : CompositionCustomVisualHandler
{
    private DisplayList? _displayList;

    /// <summary>
    /// The page to paint, and where it changed since the one before (all of it when null).
    /// </summary>
    internal sealed record Frame(DisplayList? DisplayList, Rect? Changed);

    public override void OnMessage(object message)
    {
        if (message is not Frame frame)
        {
            return;
        }

        _displayList = frame.DisplayList;

        if (frame.Changed is not { } changed)
        {
            Invalidate();
        }
        else if (changed.Width > 0 && changed.Height > 0)
        {
            Invalidate(changed);
        }
    }

    public override void OnRender(ImmediateDrawingContext context)
    {
        if (_displayList is not { } displayList ||
            context.TryGetFeature(typeof(ISkiaSharpApiLeaseFeature)) is not ISkiaSharpApiLeaseFeature feature)
        {
            return;
        }

        using var lease = feature.Lease();
        backend.RenderToCanvas(displayList, lease.SkCanvas, lease.SkSurface!);
    }
}
