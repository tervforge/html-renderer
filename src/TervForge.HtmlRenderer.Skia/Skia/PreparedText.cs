using SkiaSharp;

namespace TervForge.HtmlRenderer.Skia.Skia;

/// <summary>
/// A line of text shaped into text blobs (see <see cref="SkiaTextShaping.PrepareText"/>), each
/// with the paint it draws with, to be drawn at any position.
/// </summary>
internal sealed class PreparedText(SKPaint paint, bool ownsPaint, List<(SKTextBlob Blob, SKPaint Paint)> runs, float width) : IDisposable
{
    /// <summary>The paint of the text's own typeface.</summary>
    public SKPaint Paint { get; } = paint;

    /// <summary>The advance width of the text.</summary>
    public float Width { get; } = width;

    public void Draw(SKCanvas canvas, float x, float y)
    {
        foreach (var (blob, runPaint) in runs)
        {
            canvas.DrawText(blob, x, y, runPaint);
        }
    }

    public void Dispose()
    {
        foreach (var (blob, runPaint) in runs)
        {
            blob.Dispose();

            if (!ReferenceEquals(runPaint, Paint))
            {
                runPaint.Dispose();
            }
        }

        runs.Clear();

        if (ownsPaint)
        {
            Paint.Dispose();
        }
    }
}
