namespace TervForge.HtmlRenderer.Rendering;

/// <summary>
/// Backend-neutral vector image payload. The renderer core only needs a fallback raster payload;
/// a concrete backend may preserve and paint the vector representation natively.
/// </summary>
public interface IRenderVectorImage
{
    /// <summary>Gets a raster fallback for consumers that cannot paint vectors directly.</summary>
    byte[] Png { get; }
}

