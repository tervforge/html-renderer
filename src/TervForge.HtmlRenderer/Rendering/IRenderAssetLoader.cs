namespace TervForge.HtmlRenderer.Rendering;

using TervForge.HtmlRenderer.HtmlParser.Dom;

/// <summary>Decodes raster and SVG resources for a rendering backend.</summary>
public interface IRenderAssetLoader
{
    bool TryDecode(ReadOnlyMemory<byte> bytes, string? mimeType, out RenderedImage image);

    bool TryDecodeSvg(IElement element, RenderSvgStyle? style, out RenderedImage image);
}

/// <summary>Neutral page styles supplied to an SVG asset loader.</summary>
public sealed record RenderSvgStyle(
    IReadOnlyDictionary<string, string> Inherited,
    IReadOnlyDictionary<IElement, IReadOnlyDictionary<string, string>> Declarations);

