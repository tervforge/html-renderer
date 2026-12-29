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

    // the videos on the page, with the picture of each that was last painted
    private (IRenderLiveImage Image, RenderRect? Bounds, long Version)[] _liveImages = [];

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
        _liveImages = _displayList is null
            ? []
            : [.. SkiaRenderBackend.GetLiveImages(_displayList).Select(live => (live.Image, live.Bounds, live.Image.Version))];

        // shortcut: a paused video is looked at every frame too, have it announce its pictures if that shows up in a profile
        if (_liveImages.Length > 0)
        {
            RegisterForNextAnimationFrameUpdate();
        }

        if (frame.Changed is not { } changed)
        {
            Invalidate();
        }
        else if (changed.Width > 0 && changed.Height > 0)
        {
            Invalidate(changed);
        }
    }

    /// <summary>Repaints the videos with a new picture, without the UI thread or a layout.</summary>
    public override void OnAnimationFrameUpdate()
    {
        foreach (ref var live in _liveImages.AsSpan())
        {
            var version = live.Image.Version;

            if (live.Version == version)
            {
                continue;
            }

            live.Version = version;

            if (live.Bounds is not { } bounds)
            {
                Invalidate();
            }
            else if (bounds.Width > 0 && bounds.Height > 0)
            {
                Invalidate(new Rect(bounds.X, bounds.Y, bounds.Width, bounds.Height));
            }
        }

        if (_liveImages.Length > 0)
        {
            RegisterForNextAnimationFrameUpdate();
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
