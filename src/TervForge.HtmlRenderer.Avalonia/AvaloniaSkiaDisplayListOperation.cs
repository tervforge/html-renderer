using TervForge.HtmlRenderer.Rendering;
using Avalonia;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using TervForge.HtmlRenderer.Skia.Skia;

namespace TervForge.HtmlRenderer.Avalonia;

/// <summary>
/// Bridges a neutral display list to the Skia canvas owned by Avalonia's compositor.
/// </summary>
internal sealed class AvaloniaSkiaDisplayListOperation : ICustomDrawOperation
{
    private readonly DisplayList _displayList;
    private readonly SkiaRenderBackend _backend;

    public AvaloniaSkiaDisplayListOperation(Rect bounds, DisplayList displayList, SkiaRenderBackend backend)
    {
        Bounds = bounds;
        _displayList = displayList ?? throw new ArgumentNullException(nameof(displayList));
        _backend = backend ?? throw new ArgumentNullException(nameof(backend));
    }

    public Rect Bounds { get; }

    public bool HitTest(Point p) => Bounds.Contains(p);

    public void Render(ImmediateDrawingContext context)
    {
        var feature = context.TryGetFeature(typeof(ISkiaSharpApiLeaseFeature)) as ISkiaSharpApiLeaseFeature;
        if (feature is null)
        {
            return;
        }

        using var lease = feature.Lease();
        _backend.RenderToCanvas(_displayList, lease.SkCanvas, lease.SkSurface!);
    }

    public void Dispose()
    {
    }

    public bool Equals(ICustomDrawOperation? other) =>
        other is AvaloniaSkiaDisplayListOperation operation &&
        ReferenceEquals(_displayList, operation._displayList) &&
        Bounds == operation.Bounds;

    public override bool Equals(object? obj) => obj is ICustomDrawOperation operation && Equals(operation);

    public override int GetHashCode() => HashCode.Combine(Bounds, _displayList);
}

