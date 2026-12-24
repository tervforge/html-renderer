using System.Runtime.CompilerServices;
using SkiaSharp;
using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer.Skia.Skia;

/// <summary>
/// Measures text with the same typefaces and paint settings <see cref="SkiaRenderBackend"/> paints with.
/// </summary>
#if !TERVFORGE_SKIA_INTERNAL
public
#endif
sealed class SkiaTextMeasurer : ITextMeasurer, IFontMetricsMeasurer
{
    private const int MaxCachedPaints = 256;
    private const int MaxCachedWidths = 16384;
    private const int MaxCachedTextLength = 256;

    // SKPaint cannot be shared between threads. Weak keys also keep a worker from retaining
    // a closed document's font bytes and native paints after it goes back to the pool.
    [ThreadStatic]
    private static ConditionalWeakTable<FontFaceSet, Measurements>? t_measurements;

    private sealed class Measurements
    {
        public Dictionary<RenderFont, SKPaint> Paints { get; } = [];
        public Dictionary<(string Text, RenderFont Font), float> Widths { get; } = [];
        public Dictionary<RenderFont, float> XHeights { get; } = [];
        public Dictionary<RenderFont, (float Ascent, float Descent)> FontHeights { get; } = [];
    }

    private static Measurements Cache(RenderFont font) =>
        (t_measurements ??= new()).GetValue(font.Faces ?? FontFaceSet.Empty, static _ => new());

    /// <inheritdoc />
    public float MeasureWidth(string text, RenderFont font)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0f;
        }

        if (text.Length > MaxCachedTextLength)
            return SkiaTextShaping.MeasureTextWidth(GetPaint(font), text, font.LetterSpacing, font);

        var widths = Cache(font).Widths;

        if (widths.TryGetValue((text, font), out var width))
        {
            return width;
        }

        if (widths.Count >= MaxCachedWidths)
        {
            widths.Clear();
        }

        width = SkiaTextShaping.MeasureTextWidth(GetPaint(font), text, font.LetterSpacing, font);
        widths[(text, font)] = width;
        return width;
    }

    /// <inheritdoc />
    public float MeasureXHeight(RenderFont font)
    {
        var heights = Cache(font).XHeights;

        if (!heights.TryGetValue(font, out var height))
        {
            using var skFont = new SKFont(GetPaint(font).Typeface, font.FontSize);
            height = skFont.Metrics.XHeight;

            // not every font states its x-height
            if (!(height > 0f))
            {
                height = font.FontSize * 0.5f;
            }

            if (heights.Count >= MaxCachedPaints)
            {
                heights.Clear();
            }

            heights[font] = height;
        }

        return height;
    }

    (float Average, float Maximum) IFontMetricsMeasurer.MeasureCharacterWidths(RenderFont font)
    {
        var metrics = SkiaTextShaping.GetFontTableMetrics(GetPaint(font).Typeface);
        // As measured in Chrome (158, Linux): an average with a fraction of a half or more is
        // rounded up, a smaller one kept, and the widest glyph is the bounding box in whole
        // pixels. Not every font states its average.
        var average = metrics.AverageWidth * font.FontSize;
        var maximum = MathF.Round((metrics.MaximumX - metrics.MinimumX) * font.FontSize, MidpointRounding.AwayFromZero);
        return (average > 0f ? Math.Max(average, MathF.Round(average, MidpointRounding.AwayFromZero)) : MeasureWidth("0", font), Math.Max(0f, maximum));
    }

    float IFontMetricsMeasurer.MeasureContentHeight(RenderFont font)
    {
        var (ascent, descent) = ((IFontMetricsMeasurer)this).MeasureFontHeights(font);
        return ascent + descent;
    }

    (float Ascent, float Descent) IFontMetricsMeasurer.MeasureFontHeights(RenderFont font)
    {
        // asked for every line and inline box: reading the paint's typeface each time costs more
        // than the arithmetic, as SkiaSharp looks its managed wrapper up under a lock
        var heights = Cache(font).FontHeights;

        if (!heights.TryGetValue(font, out var measured))
        {
            if (heights.Count >= MaxCachedPaints)
            {
                heights.Clear();
            }

            measured = MeasureFontHeights(font);
            heights[font] = measured;
        }

        return measured;
    }

    private static (float Ascent, float Descent) MeasureFontHeights(RenderFont font)
    {
        var metrics = SkiaTextShaping.GetFontTableMetrics(GetPaint(font).Typeface);

        // not every font states them
        if (metrics.Ascent <= 0f && metrics.Descent <= 0f)
        {
            using var skFont = new SKFont(GetPaint(font).Typeface, font.FontSize);
            return (MathF.Round(-skFont.Metrics.Ascent, MidpointRounding.AwayFromZero), MathF.Round(skFont.Metrics.Descent, MidpointRounding.AwayFromZero));
        }

        // each one is rounded on its own, as in Blink
        var exactDescent = metrics.Descent * font.FontSize;
        var ascent = MathF.Round(metrics.Ascent * font.FontSize, MidpointRounding.AwayFromZero);
        var descent = MathF.Round(exactDescent, MidpointRounding.AwayFromZero);

        // Chrome on Linux positions glyphs at subpixels and, so that a descent rounded down does
        // not cut off the bottom of the glyphs, moves a pixel from the ascent to the descent.
        if (BorrowsAscentForDescent && descent < exactDescent && ascent >= 1f)
        {
            ascent--;
            descent++;
        }

        return (ascent, descent);
    }

    private static readonly bool BorrowsAscentForDescent = OperatingSystem.IsLinux() || OperatingSystem.IsAndroid();

    float IFontMetricsMeasurer.MeasureLineSpacing(RenderFont font)
    {
        var metrics = SkiaTextShaping.GetFontTableMetrics(GetPaint(font).Typeface);
        var content = ((IFontMetricsMeasurer)this).MeasureContentHeight(font);

        if (metrics.Ascent <= 0f && metrics.Descent <= 0f)
        {
            using var skFont = new SKFont(GetPaint(font).Typeface, font.FontSize);
            return content + skFont.Metrics.Leading;
        }

        return content + MathF.Round(metrics.LineGap * font.FontSize, MidpointRounding.AwayFromZero);
    }

    /// <inheritdoc />
    public IReadOnlyList<int> GetClusterBoundaries(string text, RenderFont font) =>
        string.IsNullOrEmpty(text) ? [0] : SkiaTextShaping.GetClusterBoundaries(GetPaint(font), text, font);

    private static SKPaint GetPaint(RenderFont font)
    {
        var paints = Cache(font).Paints;

        if (!paints.TryGetValue(font, out var paint))
        {
            if (paints.Count >= MaxCachedPaints)
            {
                foreach (var cached in paints.Values)
                {
                    cached.Dispose();
                }

                paints.Clear();
            }

            paint = SkiaTextShaping.CreateTextPaint(font);
            paints[font] = paint;
        }

        return paint;
    }
}

