namespace TervForge.HtmlRenderer.Rendering;

/// <summary>
/// Compatibility backend that rasterizes a display list into an encoded image.
/// </summary>
public interface IRasterRenderBackend
{
    /// <summary>Rasterizes the display list into a PNG image.</summary>
    RenderedImage RenderToPng(DisplayList displayList, RenderViewport viewport);
}

