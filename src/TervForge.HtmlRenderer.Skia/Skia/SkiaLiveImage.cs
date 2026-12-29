using SkiaSharp;
using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer.Skia.Skia;

/// <summary>
/// Shows the latest of the pictures given to it. One thread may present while another paints.
/// </summary>
public sealed class SkiaLiveImage : IRenderLiveImage, IDisposable
{
    private readonly object _gate = new();
    private SKImage? _picture;
    private long _version;

    /// <inheritdoc />
    public long Version => Interlocked.Read(ref _version);

    /// <inheritdoc />
    public byte[] Png
    {
        get
        {
            lock (_gate)
            {
                using var data = _picture?.Encode(SKEncodedImageFormat.Png, 100);
                return data?.ToArray() ?? [];
            }
        }
    }

    /// <summary>Copies opaque BGRA pixels as the picture shown from now on.</summary>
    public void Present(IntPtr pixels, int width, int height, int rowBytes)
    {
        var picture = SKImage.FromPixelCopy(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Opaque), pixels, rowBytes);
        lock (_gate)
        {
            _picture?.Dispose();
            _picture = picture;
        }

        Interlocked.Increment(ref _version);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_gate)
        {
            _picture?.Dispose();
            _picture = null;
        }

        Interlocked.Increment(ref _version);
    }

    internal void Draw(SKCanvas canvas, SKRect destination)
    {
        lock (_gate)
        {
            if (_picture is null)
            {
                return;
            }

            using var paint = new SKPaint { IsAntialias = true, FilterQuality = SKFilterQuality.Low };
            canvas.DrawImage(_picture, destination, paint);
        }
    }
}
