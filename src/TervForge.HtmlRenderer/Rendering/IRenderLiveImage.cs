namespace TervForge.HtmlRenderer.Rendering;

/// <summary>
/// An image whose picture is replaced while a display list shows it, such as a video. A new picture
/// needs a repaint of the image, not a layout.
/// </summary>
public interface IRenderLiveImage : IRenderVectorImage
{
    /// <summary>Changes with every new picture. May be read from any thread.</summary>
    long Version { get; }
}
