namespace TervForge.HtmlRenderer.Skia;

using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.HtmlParser.Io;
using TervForge.HtmlRenderer.HtmlParser.Media;
using TervForge.HtmlRenderer.Rendering;

/// <summary>
/// Buffers image responses while AngleSharp's request processor still owns them. The processor
/// disposes a response (closing its content stream and clearing its headers) right after
/// processing it, so an <c>&lt;img&gt;</c>'s <c>CurrentDownload</c> can no longer be read when the
/// document is painted later; the renderer looks the bytes up here by the response instead.
/// </summary>
internal sealed class ImageResourceService : IResourceService<IImageInfo>
{
    public static ImageResourceService Instance { get; } = new();

    private ImageResourceService()
    {
    }

    public bool SupportsType(string mimeType) =>
        mimeType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) == true;

    public async Task<IImageInfo> CreateAsync(IResponse response, CancellationToken cancel)
    {
        using var buffer = new MemoryStream();

        if (response.Content is not null)
        {
            await response.Content.CopyToAsync(buffer, cancel).ConfigureAwait(false);
        }

        var bytes = buffer.ToArray();
        var mimeType = response.Headers?.TryGetValue("Content-Type", out var contentType) == true && !string.IsNullOrWhiteSpace(contentType)
            ? contentType
            : "image/unknown";
        RenderImageResponseStore.Store(response, bytes, mimeType);

        return new ImageInfo { Source = response.Address, Width = 0, Height = 0 };
    }

    /// <summary>
    /// The bytes and content type of a response this service processed.
    /// </summary>
    public static bool TryGetCaptured(IResponse response, out byte[] bytes, out string mimeType)
    {
        return RenderImageResponseStore.TryGet(response, out bytes, out mimeType);
    }

    private sealed class ImageInfo : IImageInfo
    {
        public required Url Source { get; set; }

        public int Width { get; init; }

        public int Height { get; init; }
    }
}

