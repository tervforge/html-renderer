using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.Rendering;
using SkiaSharp;
using TervForge.HtmlRenderer.Skia.Skia;
using TervForge.HtmlRenderer.Skia.Skia.Svg;

namespace TervForge.HtmlRenderer.Skia;

/// <summary>Skia implementation of the backend-neutral image and SVG asset contract.</summary>
#if !TERVFORGE_SKIA_INTERNAL
public
#endif
sealed class SkiaRenderAssetLoader : IRenderAssetLoader
{
    /// <summary>
    /// The most pixels a raster image may have (100 megapixels, 400 MB decoded). A compressed
    /// image is tiny next to its pixels: a few kilobytes of PNG can describe a 30000 x 30000
    /// image, which would need 3.6 GB once painted. Larger images count as broken.
    /// </summary>
    internal const long MaxImagePixels = 100_000_000;

    public bool TryDecode(ReadOnlyMemory<byte> bytes, string? mimeType, out RenderedImage image)
    {
        image = null!;

        if (bytes.Length == 0)
        {
            return false;
        }

        var payload = bytes.ToArray();

        if (SvgRasterizer.IsSvg(payload) && SvgRasterizer.TryRecordMarkup(payload, out var vectorImage))
        {
            image = new RenderedImage(vectorImage!, vectorImage!.NaturalWidth, vectorImage.NaturalHeight);
            return true;
        }

        using var encoded = SKData.CreateCopy(payload);
        using var decoded = SKImage.FromEncodedData(encoded);

        if (decoded is null || (long)decoded.Width * decoded.Height > MaxImagePixels)
        {
            return false;
        }

        image = new RenderedImage(payload, decoded.Width, decoded.Height, mimeType ?? "image/unknown");
        return true;
    }

    public bool TryDecodeSvg(IElement element, RenderSvgStyle? style, out RenderedImage image)
    {
        image = null!;
        var pageStyle = style is null ? null : new SvgPageStyle(style.Inherited, style.Declarations);

        if (!SvgRasterizer.TryRecordElement(element, out var vectorImage, pageStyle))
        {
            return false;
        }

        image = new RenderedImage(vectorImage!, vectorImage!.NaturalWidth, vectorImage.NaturalHeight);
        return true;
    }
}

