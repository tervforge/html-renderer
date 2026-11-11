namespace TervForge.HtmlRenderer.Rendering;

/// <summary>
/// Renders a backend-neutral display list into a supplied drawing surface.
/// </summary>
public interface IRenderBackend
{
    /// <summary>Paints the display list without requiring a raster or encoded image result.</summary>
    void Render(DisplayList displayList, IRenderCanvas canvas);
}

/// <summary>
/// Drawing surface consumed by a direct renderer backend.
/// </summary>
public interface IRenderCanvas
{
    /// <summary>Paints a display-list command.</summary>
    void Draw(RenderCommand command, FontFaceSet fonts);
}

