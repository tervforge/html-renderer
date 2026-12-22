using TervForge.HtmlRenderer.Skia.Skia;

namespace TervForge.HtmlRenderer.Skia;

using System.Linq;
using TervForge.HtmlRenderer.HtmlParser.Html.Dom;
using TervForge.HtmlRenderer.HtmlParser.Media.Dom;
using SkiaSharp;

/// <summary>
/// A minimal 2D canvas context backed by a Skia bitmap.
/// </summary>
#if !TERVFORGE_SKIA_INTERNAL
public
#endif
sealed class Canvas2DRenderingContext : ICanvasRenderingContext2D, IDisposable
{
    private SKBitmap _bitmap;
    private SKCanvas _canvas;
    private SKColor _fillColor = SKColors.Black;
    private SKColor _strokeColor = SKColors.Black;
    private float _lineWidth = 1f;
    private string _font = "10px sans-serif";
    private float _a = 1f;
    private float _b;
    private float _c;
    private float _d = 1f;
    private float _e;
    private float _f;
    private float _globalAlpha = 1f;
    private SKBlendMode _blendMode = SKBlendMode.SrcOver;
    private string _lineCap = "butt";
    private string _lineJoin = "miter";
    private float _miterLimit = 10f;
    private float[] _lineDash = [];
    private float _lineDashOffset;
    private SKShader? _fillShader;
    private SKShader? _strokeShader;
    private string _textAlign = "start";
    private string _textBaseline = "alphabetic";
    private string _direction = "inherit";
    private string _lang = "";
    private float _shadowOffsetX;
    private float _shadowOffsetY;
    private float _shadowBlur;
    private SKColor _shadowColor = SKColors.Transparent;
    private float _filterBlur;
    private bool _imageSmoothingEnabled = true;
    private string _imageSmoothingQuality = "low";
    private readonly List<SKShader> _ownedShaders = [];
    private readonly List<SKImage> _ownedImages = [];
    private readonly SKPath _path = new();
    private readonly Stack<CanvasState> _stateStack = new();

    private readonly record struct CanvasState(
        SKColor FillColor, SKColor StrokeColor, float LineWidth, string Font,
        float A, float B, float C, float D, float E, float F,
        float GlobalAlpha, SKBlendMode BlendMode,
        string LineCap, string LineJoin, float MiterLimit, float[] LineDash, float LineDashOffset,
        int Width, int Height,
        SKShader? FillShader, SKShader? StrokeShader,
        string TextAlign, string TextBaseline, string Direction, string Lang,
        float ShadowOffsetX, float ShadowOffsetY, float ShadowBlur, SKColor ShadowColor,
        float FilterBlur, bool ImageSmoothingEnabled, string ImageSmoothingQuality);

    /// <summary>
    /// Creates a new bitmap-backed 2D canvas rendering context.
    /// </summary>
    /// <param name="host">The canvas element hosting the context.</param>
    public Canvas2DRenderingContext(IHtmlCanvasElement host)
    {
        Host = host ?? throw new ArgumentNullException(nameof(host));
        var width = Math.Max(1, host.Width);
        var height = Math.Max(1, host.Height);
        _bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        _bitmap.Erase(SKColors.Transparent);
        _canvas = new SKCanvas(_bitmap);
    }

    /// <inheritdoc/>
    public string ContextId => "2d";

    /// <inheritdoc/>
    public bool IsFixed => false;

    /// <inheritdoc/>
    public IHtmlCanvasElement Host { get; }

    /// <inheritdoc/>
    public IHtmlCanvasElement Canvas => Host;

    /// <inheritdoc/>
    public int Width
    {
        get => Host.Width;
        set
        {
            Host.Width = value;
            ResizeBitmap();
        }
    }

    /// <inheritdoc/>
    public int Height
    {
        get => Host.Height;
        set
        {
            Host.Height = value;
            ResizeBitmap();
        }
    }

    private bool IsIdentity => _a == 1f && _b == 0f && _c == 0f && _d == 1f && _e == 0f && _f == 0f;

    private SKMatrix CurrentMatrix() => new(_a, _c, _e, _b, _d, _f, 0f, 0f, 1f);

    private void DrawTransformed(Action draw)
    {
        if (IsIdentity)
        {
            draw();
            return;
        }

        var matrix = CurrentMatrix();
        _canvas.Save();
        _canvas.Concat(in matrix);
        try
        {
            draw();
        }
        finally
        {
            _canvas.Restore();
        }
    }

    private SKPath CreateDevicePath()
    {
        var result = new SKPath();
        if (IsIdentity)
        {
            result.AddPath(_path, SKPathAddMode.Append);
            return result;
        }

        _path.Transform(CurrentMatrix(), result);
        return result;
    }

    private (float X, float Y) TransformPoint(float x, float y) =>
        (_a * x + _c * y + _e, _b * x + _d * y + _f);

    private SKColor ApplyAlpha(SKColor color)
    {
        var alpha = (byte)Math.Clamp((int)Math.Round(color.Alpha * _globalAlpha), 0, 255);
        return new SKColor(color.Red, color.Green, color.Blue, alpha);
    }

    private SKPaint CreatePaint(SKColor color, SKPaintStyle style)
    {
        var shader = style == SKPaintStyle.Stroke ? _strokeShader : _fillShader;
        var paint = new SKPaint
        {
            Color = shader is null ? ApplyAlpha(color) : new SKColor(255, 255, 255, (byte)Math.Clamp((int)Math.Round(255 * _globalAlpha), 0, 255)),
            Style = style,
            StrokeWidth = _lineWidth,
            BlendMode = _blendMode,
        };
        if (shader is not null)
        {
            paint.Shader = shader;
        }

        if (style == SKPaintStyle.Stroke)
        {
            paint.StrokeCap = _lineCap switch
            {
                "round" => SKStrokeCap.Round,
                "square" => SKStrokeCap.Square,
                _ => SKStrokeCap.Butt,
            };
            paint.StrokeJoin = _lineJoin switch
            {
                "round" => SKStrokeJoin.Round,
                "bevel" => SKStrokeJoin.Bevel,
                _ => SKStrokeJoin.Miter,
            };
            paint.StrokeMiter = _miterLimit;
            if (_lineDash.Length > 0)
            {
                paint.PathEffect = SKPathEffect.CreateDash(_lineDash, _lineDashOffset);
            }
        }

        var imageFilter = CreateShadowOrFilter();
        if (imageFilter is not null)
        {
            paint.ImageFilter = imageFilter;
        }

        return paint;
    }

    private SKImageFilter? CreateShadowOrFilter()
    {
        SKImageFilter? shadow = null;
        if (_shadowColor.Alpha > 0 && (_shadowOffsetX != 0 || _shadowOffsetY != 0 || _shadowBlur > 0))
        {
            // Canvas shadow blur is a Gaussian sigma of half the specified blur radius.
            var sigma = _shadowBlur / 2f;
            shadow = SKImageFilter.CreateDropShadow(
                _shadowOffsetX, _shadowOffsetY, sigma, sigma, ApplyAlpha(_shadowColor));
        }

        if (_filterBlur > 0)
        {
            var blur = SKImageFilter.CreateBlur(_filterBlur, _filterBlur);
            return shadow is null ? blur : SKImageFilter.CreateCompose(blur, shadow);
        }

        return shadow;
    }

    private static SKPathFillType ParseFillRule(string? fillRule) =>
        string.Equals(fillRule, "evenodd", StringComparison.Ordinal) ? SKPathFillType.EvenOdd : SKPathFillType.Winding;

    /// <summary>
    /// Fills a rectangle with the current fill style.
    /// </summary>
    public void FillRect(float x, float y, float width, float height)
    {
        using var paint = CreatePaint(_fillColor, SKPaintStyle.Fill);
        DrawTransformed(() => _canvas.DrawRect(new SKRect(x, y, x + width, y + height), paint));
    }

    /// <summary>
    /// Strokes the outline of a rectangle with the current stroke style.
    /// </summary>
    public void StrokeRect(float x, float y, float width, float height)
    {
        using var paint = CreatePaint(_strokeColor, SKPaintStyle.Stroke);
        DrawTransformed(() => _canvas.DrawRect(new SKRect(x, y, x + width, y + height), paint));
    }

    /// <summary>
    /// Clears a rectangular area of the backing bitmap.
    /// </summary>
    public void ClearRect(float x, float y, float width, float height)
    {
        using var paint = new SKPaint
        {
            Style = SKPaintStyle.Fill,
            BlendMode = SKBlendMode.Clear,
        };

        DrawTransformed(() => _canvas.DrawRect(new SKRect(x, y, x + width, y + height), paint));
    }

    /// <summary>
    /// Sets the current fill style.
    /// </summary>
    public void SetFillStyle(string? color)
    {
        _fillColor = ParseColor(color);
        _fillShader = null;
    }

    /// <summary>
    /// Sets the current stroke style.
    /// </summary>
    public void SetStrokeStyle(string? color)
    {
        _strokeColor = ParseColor(color);
        _strokeShader = null;
    }

    /// <summary>
    /// Sets the current fill style to a linear, radial or conic gradient shader.
    /// </summary>
    public void SetFillGradient(int kind, float[] coordinates, float[] offsets, string[] colors) =>
        _fillShader = CreateGradientShader(kind, coordinates, offsets, colors);

    /// <summary>
    /// Sets the current stroke style to a gradient shader.
    /// </summary>
    public void SetStrokeGradient(int kind, float[] coordinates, float[] offsets, string[] colors) =>
        _strokeShader = CreateGradientShader(kind, coordinates, offsets, colors);

    /// <summary>
    /// Sets the current fill style to a repeating bitmap pattern.
    /// </summary>
    public void SetFillPattern(byte[] pixels, int width, int height, string? repetition, float[] matrix) =>
        _fillShader = CreatePatternShader(pixels, width, height, repetition, matrix);

    /// <summary>
    /// Sets the current stroke style to a repeating bitmap pattern.
    /// </summary>
    public void SetStrokePattern(byte[] pixels, int width, int height, string? repetition, float[] matrix) =>
        _strokeShader = CreatePatternShader(pixels, width, height, repetition, matrix);

    private SKShader CreateGradientShader(int kind, float[] coordinates, float[] offsets, string[] colors)
    {
        if (colors.Length == 0 || offsets.Length != colors.Length)
        {
            return Own(SKShader.CreateColor(SKColors.Transparent));
        }

        var stops = new SKColor[colors.Length];
        for (var index = 0; index < colors.Length; index++)
        {
            stops[index] = ParseColor(colors[index]);
        }

        SKShader shader;
        if (kind == 1 && coordinates.Length >= 6)
        {
            // A radial gradient with either a zero radius difference or identical circles paints nothing.
            var start = new SKPoint(coordinates[0], coordinates[1]);
            var end = new SKPoint(coordinates[3], coordinates[4]);
            if (Math.Abs(coordinates[5] - coordinates[2]) < 1e-6f &&
                Math.Abs(start.X - end.X) < 1e-6f && Math.Abs(start.Y - end.Y) < 1e-6f)
            {
                shader = SKShader.CreateColor(SKColors.Transparent);
            }
            else
            {
                shader = SKShader.CreateTwoPointConicalGradient(
                    start, Math.Max(0f, coordinates[2]), end, Math.Max(0f, coordinates[5]),
                    stops, offsets, SKShaderTileMode.Clamp);
            }
        }
        else if (kind == 2 && coordinates.Length >= 3)
        {
            var center = new SKPoint(coordinates[1], coordinates[2]);
            shader = SKShader.CreateSweepGradient(center, stops, offsets);
        }
        else if (coordinates.Length >= 4)
        {
            var start = new SKPoint(coordinates[0], coordinates[1]);
            var end = new SKPoint(coordinates[2], coordinates[3]);
            if (Math.Abs(start.X - end.X) < 1e-6f && Math.Abs(start.Y - end.Y) < 1e-6f)
            {
                shader = SKShader.CreateColor(ParseColor(colors[^1]));
            }
            else
            {
                shader = SKShader.CreateLinearGradient(start, end, stops, offsets, SKShaderTileMode.Clamp);
            }
        }
        else
        {
            shader = SKShader.CreateColor(SKColors.Transparent);
        }

        return Own(shader);
    }

    private SKShader CreatePatternShader(byte[] pixels, int width, int height, string? repetition, float[] matrix)
    {
        var tileX = repetition is "repeat" or "repeat-x" ? SKShaderTileMode.Repeat : SKShaderTileMode.Clamp;
        var tileY = repetition is "repeat" or "repeat-y" ? SKShaderTileMode.Repeat : SKShaderTileMode.Clamp;
        if (width <= 0 || height <= 0 || pixels.Length < width * height * 4)
        {
            return Own(SKShader.CreateColor(SKColors.Transparent));
        }

        var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var offset = (y * width + x) * 4;
                bitmap.SetPixel(x, y, new SKColor(pixels[offset], pixels[offset + 1], pixels[offset + 2], pixels[offset + 3]));
            }
        }

        var image = SKImage.FromBitmap(bitmap);
        bitmap.Dispose();
        _ownedImages.Add(image);
        var localMatrix = matrix.Length >= 6
            ? new SKMatrix(matrix[0], matrix[2], matrix[4], matrix[1], matrix[3], matrix[5], 0f, 0f, 1f)
            : SKMatrix.Identity;
        return Own(image.ToShader(tileX, tileY, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None), localMatrix));
    }

    private SKShader Own(SKShader shader)
    {
        _ownedShaders.Add(shader);
        return shader;
    }

    /// <summary>Sets the text alignment applied by pending text operations.</summary>
    public void SetTextAlign(string? align) => _textAlign = align ?? "start";

    /// <summary>Sets the text baseline applied by pending text operations.</summary>
    public void SetTextBaseline(string? baseline) => _textBaseline = baseline ?? "alphabetic";

    /// <summary>Sets the paragraph direction used when painting text.</summary>
    public void SetDirection(string? direction) => _direction = direction ?? "inherit";

    /// <summary>Sets the language used to resolve language-specific glyph forms.</summary>
    public void SetLang(string? lang) => _lang = lang ?? "";

    /// <summary>Sets the shadow applied to drawing operations.</summary>
    public void SetShadow(float offsetX, float offsetY, float blur, string? color)
    {
        _shadowOffsetX = float.IsFinite(offsetX) ? offsetX : 0f;
        _shadowOffsetY = float.IsFinite(offsetY) ? offsetY : 0f;
        _shadowBlur = float.IsFinite(blur) && blur > 0f ? blur : 0f;
        _shadowColor = ParseColor(color);
    }

    /// <summary>Sets the image filter; a blur() function is applied by the Skia backend.</summary>
    public void SetFilter(string? filter)
    {
        _filterBlur = 0f;
        if (string.IsNullOrWhiteSpace(filter))
        {
            return;
        }

        var value = filter.Trim();
        if (value.StartsWith("blur(", StringComparison.OrdinalIgnoreCase) && value.EndsWith(")", StringComparison.Ordinal))
        {
            var argument = value[5..^1].Trim();
            if (argument.EndsWith("px", StringComparison.OrdinalIgnoreCase))
            {
                argument = argument[..^2];
            }

            if (float.TryParse(argument, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var radius) &&
                float.IsFinite(radius) && radius >= 0f)
            {
                _filterBlur = radius;
            }
        }
    }

    /// <summary>Controls bitmap interpolation for drawImage operations.</summary>
    public void SetImageSmoothing(bool enabled, string? quality)
    {
        _imageSmoothingEnabled = enabled;
        _imageSmoothingQuality = quality ?? "low";
    }

    /// <summary>
    /// Measures a text run with the current font and returns the TextMetrics values in IDL order.
    /// </summary>
    public double[] MeasureText(string? text)
    {
        var value = text ?? string.Empty;
        var font = ParseFont(_font) with { Language = ResolveTextLanguage() };
        using var paint = SkiaTextShaping.CreateTextPaint(font);
        var width = SkiaTextShaping.MeasureTextWidth(paint, value, font.LetterSpacing, font);
        using var skFont = new SKFont(paint.Typeface, font.FontSize);
        var metrics = skFont.Metrics;
        var ascent = -metrics.Ascent;
        var descent = metrics.Descent;
        return
        [
            width,
            0d,
            width,
            ascent,
            descent,
            ascent,
            descent,
            ascent,
            descent,
            -ascent * 0.8,
            0d,
            descent,
        ];
    }

    public byte[] GetImageDataBytes(int x, int y, int width, int height)
    {
        _canvas.Flush();
        var result = new byte[Math.Max(0, width) * Math.Max(0, height) * 4];
        if (width <= 0 || height <= 0)
        {
            return result;
        }

        for (var row = 0; row < height; row++)
        {
            for (var column = 0; column < width; column++)
            {
                var px = x + column;
                var py = y + row;
                if (px < 0 || py < 0 || px >= _bitmap.Width || py >= _bitmap.Height)
                {
                    continue;
                }

                var color = _bitmap.GetPixel(px, py);
                var offset = (row * width + column) * 4;
                result[offset] = color.Red;
                result[offset + 1] = color.Green;
                result[offset + 2] = color.Blue;
                result[offset + 3] = color.Alpha;
            }
        }

        return result;
    }

    public void PutImageData(int x, int y, int width, int height, byte[] pixels)
    {
        if (width <= 0 || height <= 0 || pixels.Length < width * height * 4)
        {
            return;
        }

        _canvas.Flush();
        for (var row = 0; row < height; row++)
        {
            for (var column = 0; column < width; column++)
            {
                var px = x + column;
                var py = y + row;
                if (px < 0 || py < 0 || px >= _bitmap.Width || py >= _bitmap.Height)
                {
                    continue;
                }

                var offset = (row * width + column) * 4;
                _bitmap.SetPixel(px, py, new SKColor(
                    pixels[offset], pixels[offset + 1], pixels[offset + 2], pixels[offset + 3]));
            }
        }

        _bitmap.NotifyPixelsChanged();
        _canvas.Flush();
    }

    /// <summary>
    /// Draws decoded RGBA pixels into the requested source and destination rectangles.
    /// </summary>
    public void DrawImageBytes(byte[] pixels, int width, int height,
        float sx, float sy, float sw, float sh, float dx, float dy, float dw, float dh)
    {
        if (width <= 0 || height <= 0 || pixels.Length < width * height * 4 || sw <= 0 || sh <= 0)
        {
            return;
        }

        using var source = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var offset = (y * width + x) * 4;
                source.SetPixel(x, y, new SKColor(
                    pixels[offset], pixels[offset + 1], pixels[offset + 2], pixels[offset + 3]));
            }
        }

        using var image = SKImage.FromBitmap(source);
        using var paint = new SKPaint
        {
            Color = new SKColor(255, 255, 255, (byte)Math.Clamp((int)Math.Round(255 * _globalAlpha), 0, 255)),
            BlendMode = _blendMode,
        };
        var imageFilter = CreateShadowOrFilter();
        if (imageFilter is not null)
        {
            paint.ImageFilter = imageFilter;
        }

        var sampling = new SKSamplingOptions(
            _imageSmoothingEnabled ? SKFilterMode.Linear : SKFilterMode.Nearest, SKMipmapMode.None);
        var sourceRect = new SKRect(sx, sy, sx + sw, sy + sh);
        var destinationRect = new SKRect(dx, dy, dx + dw, dy + dh);
        DrawTransformed(() => _canvas.DrawImage(image, sourceRect, destinationRect, sampling, paint));
    }

    /// <summary>Erases the bitmap without resetting the drawing state.</summary>
    public void ClearCanvas()
    {
        _canvas.Flush();
        _bitmap.Erase(SKColors.Transparent);
        _canvas.Clear(SKColors.Transparent);
    }

    /// <summary>Resizes the backing bitmap and host element to the requested dimensions.</summary>
    public void ResizeTo(int width, int height)
    {
        Host.Width = Math.Max(0, width);
        Host.Height = Math.Max(0, height);
        ResizeBitmap();
    }

    /// <summary>Draws a focus ring around a rectangle in canvas coordinates.</summary>
    public void DrawFocusRing(float x, float y, float width, float height)
    {
        using var paint = new SKPaint
        {
            Color = SKColors.Black,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = Math.Max(1f, _lineWidth),
            IsAntialias = true,
        };
        using var dash = SKPathEffect.CreateDash([2f, 1f], 0f);
        paint.PathEffect = dash;
        DrawTransformed(() => _canvas.DrawRect(new SKRect(x, y, x + width, y + height), paint));
    }

    /// <summary>Fills a Path2D command stream using the requested fill rule.</summary>
    public void FillPath(double[] commands, string? svgPath, string? fillRule)
    {
        using var path = BuildPath(commands, svgPath);
        if (path.IsEmpty)
        {
            return;
        }

        path.FillType = ParseFillRule(fillRule);
        using var paint = CreatePaint(_fillColor, SKPaintStyle.Fill);
        DrawTransformed(() => _canvas.DrawPath(path, paint));
    }

    /// <summary>Strokes a Path2D command stream.</summary>
    public void StrokePath(double[] commands, string? svgPath)
    {
        using var path = BuildPath(commands, svgPath);
        if (path.IsEmpty)
        {
            return;
        }

        using var paint = CreatePaint(_strokeColor, SKPaintStyle.Stroke);
        DrawTransformed(() => _canvas.DrawPath(path, paint));
    }

    /// <summary>Intersects the clip with a Path2D command stream.</summary>
    public void ClipPath(double[] commands, string? svgPath, string? fillRule)
    {
        using var path = BuildPath(commands, svgPath);
        if (path.IsEmpty)
        {
            return;
        }

        using var devicePath = new SKPath();
        if (IsIdentity)
        {
            devicePath.AddPath(path, SKPathAddMode.Append);
        }
        else
        {
            path.Transform(CurrentMatrix(), devicePath);
        }

        devicePath.FillType = ParseFillRule(fillRule);
        _canvas.ClipPath(devicePath, SKClipOperation.Intersect, antialias: true);
    }

    /// <summary>Tests whether a point is inside a Path2D command stream.</summary>
    public bool IsPointInPathPath(double[] commands, string? svgPath, float x, float y, string? fillRule)
    {
        using var path = BuildPath(commands, svgPath);
        if (path.IsEmpty)
        {
            return false;
        }

        using var devicePath = new SKPath();
        if (IsIdentity)
        {
            devicePath.AddPath(path, SKPathAddMode.Append);
        }
        else
        {
            path.Transform(CurrentMatrix(), devicePath);
        }

        devicePath.FillType = ParseFillRule(fillRule);
        var (px, py) = TransformPoint(x, y);
        return devicePath.Contains(px, py);
    }

    /// <summary>Tests whether a point is inside the stroked Path2D command stream.</summary>
    public bool IsPointInStrokePath(double[] commands, string? svgPath, float x, float y)
    {
        using var path = BuildPath(commands, svgPath);
        if (path.IsEmpty)
        {
            return false;
        }

        using var devicePath = new SKPath();
        if (IsIdentity)
        {
            devicePath.AddPath(path, SKPathAddMode.Append);
        }
        else
        {
            path.Transform(CurrentMatrix(), devicePath);
        }

        using var paint = CreatePaint(_strokeColor, SKPaintStyle.Stroke);
        using var outline = new SKPath();
        paint.GetFillPath(devicePath, outline);
        var (px, py) = TransformPoint(x, y);
        return outline.Contains(px, py);
    }

    private static SKPath BuildPath(double[] commands, string? svgPath)
    {
        if (!string.IsNullOrEmpty(svgPath))
        {
            var parsed = SKPath.ParseSvgPathData(svgPath);
            if (parsed is not null)
            {
                return parsed;
            }
        }

        var path = new SKPath();
        var index = 0;
        while (index < commands.Length)
        {
            var op = commands[index++];
            switch (op)
            {
                case 0 when index + 2 <= commands.Length:
                    path.MoveTo((float)commands[index], (float)commands[index + 1]);
                    index += 2;
                    break;
                case 1 when index + 2 <= commands.Length:
                    path.LineTo((float)commands[index], (float)commands[index + 1]);
                    index += 2;
                    break;
                case 2 when index + 4 <= commands.Length:
                    path.QuadTo((float)commands[index], (float)commands[index + 1],
                        (float)commands[index + 2], (float)commands[index + 3]);
                    index += 4;
                    break;
                case 3 when index + 6 <= commands.Length:
                    path.CubicTo((float)commands[index], (float)commands[index + 1],
                        (float)commands[index + 2], (float)commands[index + 3],
                        (float)commands[index + 4], (float)commands[index + 5]);
                    index += 6;
                    break;
                case 4 when index + 5 <= commands.Length:
                    path.ArcTo(new SKPoint((float)commands[index], (float)commands[index + 1]),
                        new SKPoint((float)commands[index + 2], (float)commands[index + 3]),
                        (float)commands[index + 4]);
                    index += 5;
                    break;
                case 5 when index + 4 <= commands.Length:
                    AddPathRect(path, (float)commands[index], (float)commands[index + 1],
                        (float)commands[index + 2], (float)commands[index + 3]);
                    index += 4;
                    break;
                case 6 when index + 12 <= commands.Length:
                    var corners = new SKPoint[4];
                    for (var corner = 0; corner < 4; corner++)
                    {
                        corners[corner] = new SKPoint(
                            (float)commands[index + 4 + corner * 2], (float)commands[index + 5 + corner * 2]);
                    }

                    using (var rounded = new SKRoundRect())
                    {
                        rounded.SetRectRadii(new SKRect(
                            (float)commands[index], (float)commands[index + 1],
                            (float)commands[index] + (float)commands[index + 2],
                            (float)commands[index + 1] + (float)commands[index + 3]), corners);
                        path.AddRoundRect(rounded, SKPathDirection.Clockwise);
                    }

                    index += 12;
                    break;
                case 7 when index + 6 <= commands.Length:
                    AddEllipticalArc(path, (float)commands[index], (float)commands[index + 1],
                        (float)commands[index + 2], (float)commands[index + 2], 0f,
                        (float)commands[index + 3], (float)commands[index + 4], commands[index + 5] != 0);
                    index += 6;
                    break;
                case 8 when index + 8 <= commands.Length:
                    AddEllipticalArc(path, (float)commands[index], (float)commands[index + 1],
                        (float)commands[index + 2], (float)commands[index + 3], (float)commands[index + 4],
                        (float)commands[index + 5], (float)commands[index + 6], commands[index + 7] != 0);
                    index += 8;
                    break;
                case 9:
                    path.Close();
                    break;
                default:
                    return path;
            }
        }

        return path;
    }

    private static void AddPathRect(SKPath path, float x, float y, float width, float height)
    {
        path.AddRect(new SKRect(x, y, x + width, y + height));
    }

    private static void AddEllipticalArc(SKPath path, float cx, float cy, float rx, float ry,
        float rotation, float startAngle, float endAngle, bool counterclockwise)
    {
        if (rx <= 0f || ry <= 0f)
        {
            return;
        }

        const double tau = Math.PI * 2;
        double delta = endAngle - startAngle;
        if (!counterclockwise)
        {
            if (delta >= tau) delta = tau;
            else { delta %= tau; if (delta < 0) delta += tau; }
        }
        else
        {
            if (delta <= -tau) delta = -tau;
            else { delta %= tau; if (delta > 0) delta -= tau; }
        }

        if (Math.Abs(delta) < 1e-9)
        {
            return;
        }

        var steps = Math.Max(2, (int)Math.Ceiling(Math.Abs(delta) / (Math.PI / 36)));
        for (var step = 0; step <= steps; step++)
        {
            var angle = startAngle + delta * step / steps;
            var point = EllipsePoint(cx, cy, rx, ry, rotation, angle);
            if (step == 0)
            {
                if (path.IsEmpty) path.MoveTo((float)point.X, (float)point.Y);
                else path.LineTo((float)point.X, (float)point.Y);
            }
            else
            {
                path.LineTo((float)point.X, (float)point.Y);
            }
        }
    }

    /// <summary>
    /// Sets the current line width.
    /// </summary>
    public void SetLineWidth(float width)
    {
        _lineWidth = Math.Max(0f, width);
    }

    /// <summary>
    /// Sets the current font string.
    /// </summary>
    public void SetFont(string? font)
    {
        _font = string.IsNullOrWhiteSpace(font) ? "10px sans-serif" : font;
    }

    /// <summary>
    /// Sets the current global alpha.
    /// </summary>
    public void SetGlobalAlpha(float alpha)
    {
        _globalAlpha = float.IsFinite(alpha) ? Math.Clamp(alpha, 0f, 1f) : _globalAlpha;
    }

    /// <summary>
    /// Sets the current global composite operation.
    /// </summary>
    public void SetGlobalCompositeOperation(string? operation)
    {
        _blendMode = operation switch
        {
            "source-over" => SKBlendMode.SrcOver,
            "source-in" => SKBlendMode.SrcIn,
            "source-out" => SKBlendMode.SrcOut,
            "source-atop" => SKBlendMode.SrcATop,
            "destination-over" => SKBlendMode.DstOver,
            "destination-in" => SKBlendMode.DstIn,
            "destination-out" => SKBlendMode.DstOut,
            "destination-atop" => SKBlendMode.DstATop,
            "lighter" => SKBlendMode.Plus,
            "copy" => SKBlendMode.Src,
            "xor" => SKBlendMode.Xor,
            "multiply" => SKBlendMode.Multiply,
            "screen" => SKBlendMode.Screen,
            "overlay" => SKBlendMode.Overlay,
            "darken" => SKBlendMode.Darken,
            "lighten" => SKBlendMode.Lighten,
            "color-dodge" => SKBlendMode.ColorDodge,
            "color-burn" => SKBlendMode.ColorBurn,
            "hard-light" => SKBlendMode.HardLight,
            "soft-light" => SKBlendMode.SoftLight,
            "difference" => SKBlendMode.Difference,
            "exclusion" => SKBlendMode.Exclusion,
            "hue" => SKBlendMode.Hue,
            "saturation" => SKBlendMode.Saturation,
            "color" => SKBlendMode.Color,
            "luminosity" => SKBlendMode.Luminosity,
            _ => _blendMode,
        };
    }

    /// <summary>
    /// Sets the line cap style.
    /// </summary>
    public void SetLineCap(string? cap)
    {
        _lineCap = cap is "butt" or "round" or "square" ? cap : _lineCap;
    }

    /// <summary>
    /// Sets the line join style.
    /// </summary>
    public void SetLineJoin(string? join)
    {
        _lineJoin = join is "round" or "bevel" or "miter" ? join : _lineJoin;
    }

    /// <summary>
    /// Sets the line miter limit.
    /// </summary>
    public void SetMiterLimit(float limit)
    {
        if (float.IsFinite(limit) && limit > 0f)
        {
            _miterLimit = limit;
        }
    }

    /// <summary>
    /// Sets the line dash pattern.
    /// </summary>
    public void SetLineDash(float[] segments)
    {
        _lineDash = segments?.ToArray() ?? [];
    }

    /// <summary>
    /// Sets the line dash offset.
    /// </summary>
    public void SetLineDashOffset(float offset)
    {
        if (float.IsFinite(offset))
        {
            _lineDashOffset = offset;
        }
    }

    /// <summary>
    /// Translates subsequent drawing operations by the specified amount.
    /// </summary>
    public void Translate(float x, float y)
    {
        _e += _a * x + _c * y;
        _f += _b * x + _d * y;
    }

    /// <summary>
    /// Scales subsequent drawing operations.
    /// </summary>
    public void Scale(float x, float y)
    {
        _a *= x;
        _b *= x;
        _c *= y;
        _d *= y;
    }

    /// <summary>
    /// Rotates subsequent drawing operations by the given angle in radians.
    /// </summary>
    public void Rotate(float angle)
    {
        var cos = (float)Math.Cos(angle);
        var sin = (float)Math.Sin(angle);
        var a = _a;
        var b = _b;
        var c = _c;
        var d = _d;
        _a = a * cos + c * sin;
        _b = b * cos + d * sin;
        _c = c * cos - a * sin;
        _d = d * cos - b * sin;
    }

    /// <summary>
    /// Multiplies the current transform by the given matrix.
    /// </summary>
    public void Transform(float a, float b, float c, float d, float e, float f)
    {
        var ma = _a * a + _c * b;
        var mb = _b * a + _d * b;
        var mc = _a * c + _c * d;
        var md = _b * c + _d * d;
        var me = _a * e + _c * f + _e;
        var mf = _b * e + _d * f + _f;
        _a = ma;
        _b = mb;
        _c = mc;
        _d = md;
        _e = me;
        _f = mf;
    }

    /// <summary>
    /// Replaces the current transform with the given matrix.
    /// </summary>
    public void SetTransform(float a, float b, float c, float d, float e, float f)
    {
        _a = a;
        _b = b;
        _c = c;
        _d = d;
        _e = e;
        _f = f;
    }

    /// <summary>
    /// Returns the current transform components.
    /// </summary>
    public float[] GetTransform() => [_a, _b, _c, _d, _e, _f];

    /// <summary>
    /// Resets the transform to the identity matrix.
    /// </summary>
    public void ResetTransform()
    {
        _a = 1f;
        _b = 0f;
        _c = 0f;
        _d = 1f;
        _e = 0f;
        _f = 0f;
    }

    /// <summary>
    /// Resets the context to its default state and clears the bitmap.
    /// </summary>
    public void Reset()
    {
        _canvas.Dispose();
        _canvas = new SKCanvas(_bitmap);
        _bitmap.Erase(SKColors.Transparent);
        _fillColor = SKColors.Black;
        _strokeColor = SKColors.Black;
        _lineWidth = 1f;
        _font = "10px sans-serif";
        ResetTransform();
        _globalAlpha = 1f;
        _blendMode = SKBlendMode.SrcOver;
        _lineCap = "butt";
        _lineJoin = "miter";
        _miterLimit = 10f;
        _lineDash = [];
        _lineDashOffset = 0f;
        _fillShader = null;
        _strokeShader = null;
        _textAlign = "start";
        _textBaseline = "alphabetic";
        _direction = "inherit";
        _lang = "";
        _shadowOffsetX = 0f;
        _shadowOffsetY = 0f;
        _shadowBlur = 0f;
        _shadowColor = SKColors.Transparent;
        _filterBlur = 0f;
        _imageSmoothingEnabled = true;
        _imageSmoothingQuality = "low";
        foreach (var shader in _ownedShaders) shader.Dispose();
        foreach (var image in _ownedImages) image.Dispose();
        _ownedShaders.Clear();
        _ownedImages.Clear();
        _path.Reset();
        _stateStack.Clear();
    }

    /// <summary>
    /// Begins a new path.
    /// </summary>
    public void BeginPath()
    {
        _path.Reset();
    }

    /// <summary>
    /// Adds a point to the current path.
    /// </summary>
    public void MoveTo(float x, float y)
    {
        _path.MoveTo(x, y);
    }

    /// <summary>
    /// Adds a line segment to the current path.
    /// </summary>
    public void LineTo(float x, float y)
    {
        _path.LineTo(x, y);
    }

    /// <summary>
    /// Closes the current path.
    /// </summary>
    public void ClosePath()
    {
        _path.Close();
    }

    /// <summary>
    /// Adds a quadratic curve to the current path.
    /// </summary>
    public void QuadraticCurveTo(float cpx, float cpy, float x, float y)
    {
        _path.QuadTo(cpx, cpy, x, y);
    }

    /// <summary>
    /// Adds a cubic bezier curve to the current path.
    /// </summary>
    public void BezierCurveTo(float cp1x, float cp1y, float cp2x, float cp2y, float x, float y)
    {
        _path.CubicTo(cp1x, cp1y, cp2x, cp2y, x, y);
    }

    /// <summary>
    /// Adds a tangent arc to the current path.
    /// </summary>
    public void ArcTo(float x1, float y1, float x2, float y2, float radius)
    {
        _path.ArcTo(new SKPoint(x1, y1), new SKPoint(x2, y2), radius);
    }

    /// <summary>
    /// Adds a rectangle subpath.
    /// </summary>
    public void Rect(float x, float y, float width, float height)
    {
        if (_path.IsEmpty)
        {
            _path.MoveTo(x, y);
        }
        else
        {
            _path.LineTo(x, y);
        }

        _path.LineTo(x + width, y);
        _path.LineTo(x + width, y + height);
        _path.LineTo(x, y + height);
        _path.Close();
    }

    /// <summary>
    /// Adds a rounded rectangle subpath with eight corner radii values.
    /// </summary>
    public void RoundRect(float x, float y, float width, float height, float[] radii)
    {
        var corners = new SKPoint[4];
        for (var index = 0; index < 4; index++)
        {
            var rx = index * 2 < radii.Length ? radii[index * 2] : 0f;
            var ry = index * 2 + 1 < radii.Length ? radii[index * 2 + 1] : rx;
            corners[index] = new SKPoint(rx, ry);
        }

        using var rounded = new SKRoundRect();
        rounded.SetRectRadii(new SKRect(x, y, x + width, y + height), corners);
        _path.AddRoundRect(rounded, SKPathDirection.Clockwise);
    }

    /// <summary>
    /// Adds a circular arc to the current path.
    /// </summary>
    public void Arc(float x, float y, float radius, float startAngle, float endAngle, bool counterclockwise)
    {
        AddEllipticalArc(x, y, radius, radius, 0f, startAngle, endAngle, counterclockwise);
    }

    /// <summary>
    /// Adds an elliptical arc to the current path.
    /// </summary>
    public void Ellipse(float x, float y, float radiusX, float radiusY, float rotation,
        float startAngle, float endAngle, bool counterclockwise)
    {
        AddEllipticalArc(x, y, radiusX, radiusY, rotation, startAngle, endAngle, counterclockwise);
    }

    private void AddEllipticalArc(float cx, float cy, float rx, float ry, float rotation,
        float startAngle, float endAngle, bool counterclockwise)
    {
        if (rx <= 0f || ry <= 0f)
        {
            return;
        }

        const double tau = Math.PI * 2;
        double delta;
        if (!counterclockwise)
        {
            delta = endAngle - startAngle;
            if (delta >= tau)
            {
                delta = tau;
            }
            else
            {
                delta %= tau;
                if (delta < 0)
                {
                    delta += tau;
                }
            }
        }
        else
        {
            delta = endAngle - startAngle;
            if (delta <= -tau)
            {
                delta = -tau;
            }
            else
            {
                delta %= tau;
                if (delta > 0)
                {
                    delta -= tau;
                }
            }
        }

        if (Math.Abs(delta) < 1e-9)
        {
            return;
        }

        // shortcut: arcs are flattened into line segments; swap in Skia arc/oval commands
        // when canvas arc precision becomes visible in rendering tests.
        var steps = Math.Max(2, (int)Math.Ceiling(Math.Abs(delta) / (Math.PI / 36)));
        var first = EllipsePoint(cx, cy, rx, ry, rotation, startAngle);
        if (_path.IsEmpty)
        {
            _path.MoveTo((float)first.X, (float)first.Y);
        }
        else
        {
            _path.LineTo((float)first.X, (float)first.Y);
        }

        for (var step = 1; step <= steps; step++)
        {
            var point = EllipsePoint(cx, cy, rx, ry, rotation, startAngle + delta * step / steps);
            _path.LineTo((float)point.X, (float)point.Y);
        }
    }

    private static (double X, double Y) EllipsePoint(float cx, float cy, float rx, float ry,
        float rotation, double angle)
    {
        var cosRotation = Math.Cos(rotation);
        var sinRotation = Math.Sin(rotation);
        var cosAngle = Math.Cos(angle);
        var sinAngle = Math.Sin(angle);
        return (cx + rx * cosAngle * cosRotation - ry * sinAngle * sinRotation,
            cy + rx * cosAngle * sinRotation + ry * sinAngle * cosRotation);
    }

    /// <summary>
    /// Fills the current path.
    /// </summary>
    public void Fill()
    {
        if (_path.IsEmpty)
        {
            return;
        }

        using var paint = CreatePaint(_fillColor, SKPaintStyle.Fill);
        DrawTransformed(() => _canvas.DrawPath(_path, paint));
    }

    /// <summary>
    /// Fills the current path using the requested fill rule.
    /// </summary>
    public void FillWithRule(string? fillRule)
    {
        _path.FillType = ParseFillRule(fillRule);
        Fill();
    }

    /// <summary>
    /// Strokes the current path.
    /// </summary>
    public void Stroke()
    {
        if (_path.IsEmpty)
        {
            return;
        }

        using var paint = CreatePaint(_strokeColor, SKPaintStyle.Stroke);
        DrawTransformed(() => _canvas.DrawPath(_path, paint));
    }

    /// <summary>
    /// Intersects the clip with the current path.
    /// </summary>
    public void Clip(string? fillRule)
    {
        if (_path.IsEmpty)
        {
            return;
        }

        using var devicePath = CreateDevicePath();
        devicePath.FillType = ParseFillRule(fillRule);
        _canvas.ClipPath(devicePath, SKClipOperation.Intersect, antialias: true);
    }

    /// <summary>
    /// Tests whether a point is inside the current path.
    /// </summary>
    public bool IsPointInPath(float x, float y, string? fillRule)
    {
        if (_path.IsEmpty)
        {
            return false;
        }

        using var devicePath = CreateDevicePath();
        devicePath.FillType = ParseFillRule(fillRule);
        var (px, py) = TransformPoint(x, y);
        return devicePath.Contains(px, py);
    }

    /// <summary>
    /// Tests whether a point is inside the stroked current path.
    /// </summary>
    public bool IsPointInStroke(float x, float y)
    {
        if (_path.IsEmpty)
        {
            return false;
        }

        using var devicePath = CreateDevicePath();
        using var paint = CreatePaint(_strokeColor, SKPaintStyle.Stroke);
        using var outline = new SKPath();
        paint.GetFillPath(devicePath, outline);
        var (px, py) = TransformPoint(x, y);
        return outline.Contains(px, py);
    }

    /// <summary>
    /// Draws filled text at the requested position.
    /// </summary>
    public void FillText(string? text, float x, float y)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        // Shaped and resolved like HTML text: the font list falls back per character, and
        // right-to-left runs are reordered within the paragraph.
        var font = ParseFont(_font) with { Language = ResolveTextLanguage() };
        using var paint = SkiaTextShaping.CreateTextPaint(font);
        paint.Color = ApplyAlpha(_fillColor);
        paint.BlendMode = _blendMode;

        var (adjustedX, adjustedY) = AdjustTextPosition(paint, font, text, x, y);
        var rtl = string.Equals(_direction, "rtl", StringComparison.Ordinal);
        DrawTransformed(() =>
            Skia.SkiaTextShaping.DrawParagraph(_canvas, paint, text, adjustedX, adjustedY, font, rtl));
    }

    /// <summary>
    /// Draws stroked text at the requested position.
    /// </summary>
    public void StrokeText(string? text, float x, float y)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var font = ParseFont(_font) with { Language = ResolveTextLanguage() };
        using var paint = SkiaTextShaping.CreateTextPaint(font);
        paint.Color = ApplyAlpha(_strokeColor);
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = _lineWidth;
        paint.StrokeCap = _lineCap switch
        {
            "round" => SKStrokeCap.Round,
            "square" => SKStrokeCap.Square,
            _ => SKStrokeCap.Butt,
        };
        paint.StrokeJoin = _lineJoin switch
        {
            "round" => SKStrokeJoin.Round,
            "bevel" => SKStrokeJoin.Bevel,
            _ => SKStrokeJoin.Miter,
        };
        paint.StrokeMiter = _miterLimit;
        paint.BlendMode = _blendMode;
        if (_lineDash.Length > 0)
        {
            paint.PathEffect = SKPathEffect.CreateDash(_lineDash, _lineDashOffset);
        }

        var (adjustedX, adjustedStrokeY) = AdjustTextPosition(paint, font, text, x, y);
        var rtl = string.Equals(_direction, "rtl", StringComparison.Ordinal);
        DrawTransformed(() =>
            Skia.SkiaTextShaping.DrawParagraph(_canvas, paint, text, adjustedX, adjustedStrokeY, font, rtl));
    }

    private (float X, float Y) AdjustTextPosition(SKPaint paint, Rendering.RenderFont font, string text, float x, float y)
    {
        var width = SkiaTextShaping.MeasureTextWidth(paint, text, font.LetterSpacing, font);
        var rtl = string.Equals(_direction, "rtl", StringComparison.Ordinal);
        x = _textAlign switch
        {
            "center" => x - width / 2f,
            "right" => x - width,
            "end" => rtl ? x : x - width,
            "start" => rtl ? x - width : x,
            _ => x,
        };

        using var skFont = new SKFont(paint.Typeface, font.FontSize);
        var metrics = skFont.Metrics;
        var ascent = -metrics.Ascent;
        var descent = metrics.Descent;
        y = _textBaseline switch
        {
            "top" => y + ascent,
            "hanging" => y + ascent * 0.8f,
            "middle" => y + (ascent - descent) / 2f,
            "bottom" => y - descent,
            "ideographic" => y - descent,
            _ => y,
        };
        return (x, y);
    }

    /// <summary>
    /// The CSS <c>font</c> shorthand of the context (<c>[italic] [bold|weight] size family</c>);
    /// the generic family when none is given.
    /// </summary>
    private static Rendering.RenderFont ParseFont(string font)
    {
        var tokens = font.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var isItalic = false;
        var weight = 400f;
        var size = 10f;
        var familyStart = tokens.Length;

        for (var index = 0; index < tokens.Length; index++)
        {
            var token = tokens[index].ToLowerInvariant();

            if (token is "italic" or "oblique")
            {
                isItalic = true;
            }
            else if (token is "bold" or "bolder")
            {
                weight = 700f;
            }
            else if (float.TryParse(token, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var numericWeight))
            {
                weight = numericWeight;
            }
            else if (token.EndsWith("px", StringComparison.Ordinal))
            {
                size = ParseFontSize(token);
                familyStart = index + 1;
                break;
            }
        }

        var family = familyStart < tokens.Length ? string.Join(' ', tokens[familyStart..]) : "sans-serif";
        return new Rendering.RenderFont(family, size, weight, isItalic, 0f);
    }

    private static string? ResolveLanguage(IHtmlCanvasElement host)
    {
        for (TervForge.HtmlRenderer.HtmlParser.Dom.IElement? element = host; element is not null; element = element.ParentElement)
        {
            if (element.GetAttribute("lang") is { } language && !string.IsNullOrWhiteSpace(language))
            {
                return language.Trim();
            }
        }

        return null;
    }

    private string? ResolveTextLanguage() =>
        string.IsNullOrWhiteSpace(_lang) ? ResolveLanguage(Host) : _lang.Trim();

    /// <summary>
    /// Saves the current canvas state.
    /// </summary>
    public void Save()
    {
        _stateStack.Push(new CanvasState(
            _fillColor, _strokeColor, _lineWidth, _font,
            _a, _b, _c, _d, _e, _f,
            _globalAlpha, _blendMode,
            _lineCap, _lineJoin, _miterLimit, _lineDash.ToArray(), _lineDashOffset,
            Host.Width, Host.Height,
            _fillShader, _strokeShader,
            _textAlign, _textBaseline, _direction, _lang,
            _shadowOffsetX, _shadowOffsetY, _shadowBlur, _shadowColor,
            _filterBlur, _imageSmoothingEnabled, _imageSmoothingQuality));
        _canvas.Save();
    }

    /// <summary>
    /// Restores the most recently saved canvas state.
    /// </summary>
    public void Restore()
    {
        if (_stateStack.Count == 0)
        {
            return;
        }

        var state = _stateStack.Pop();
        _fillColor = state.FillColor;
        _strokeColor = state.StrokeColor;
        _lineWidth = state.LineWidth;
        _font = state.Font;
        _a = state.A;
        _b = state.B;
        _c = state.C;
        _d = state.D;
        _e = state.E;
        _f = state.F;
        _globalAlpha = state.GlobalAlpha;
        _blendMode = state.BlendMode;
        _lineCap = state.LineCap;
        _lineJoin = state.LineJoin;
        _miterLimit = state.MiterLimit;
        _lineDash = state.LineDash;
        _lineDashOffset = state.LineDashOffset;
        _fillShader = state.FillShader;
        _strokeShader = state.StrokeShader;
        _textAlign = state.TextAlign;
        _textBaseline = state.TextBaseline;
        _direction = state.Direction;
        _lang = state.Lang;
        _shadowOffsetX = state.ShadowOffsetX;
        _shadowOffsetY = state.ShadowOffsetY;
        _shadowBlur = state.ShadowBlur;
        _shadowColor = state.ShadowColor;
        _filterBlur = state.FilterBlur;
        _imageSmoothingEnabled = state.ImageSmoothingEnabled;
        _imageSmoothingQuality = state.ImageSmoothingQuality;
        _canvas.Restore();
        Host.Width = state.Width;
        Host.Height = state.Height;
        // the bitmap has to follow the restored size like it follows the Width/Height setters
        ResizeBitmap();
    }

    /// <inheritdoc/>
    public void SaveState()
    {
        Save();
    }

    /// <inheritdoc/>
    public void RestoreState()
    {
        Restore();
    }

    /// <inheritdoc/>
    public byte[] ToImage(string type)
    {
        _canvas.Flush();

        using var image = SKImage.FromBitmap(_bitmap);
        // like toDataURL, an unsupported type falls back to PNG
        var format = type?.ToLowerInvariant() switch
        {
            "image/jpeg" => SKEncodedImageFormat.Jpeg,
            "image/webp" => SKEncodedImageFormat.Webp,
            _ => SKEncodedImageFormat.Png,
        };
        using var data = image.Encode(format, 92);

        return data is null ? Array.Empty<byte>() : data.ToArray();
    }

    /// <summary>Releases the native bitmap and canvas of the context.</summary>
    public void Dispose()
    {
        foreach (var shader in _ownedShaders) shader.Dispose();
        foreach (var image in _ownedImages) image.Dispose();
        _ownedShaders.Clear();
        _ownedImages.Clear();
        _path.Dispose();
        _canvas.Dispose();
        _bitmap.Dispose();
    }

    private void ResizeBitmap()
    {
        if (_bitmap.Width == Host.Width && _bitmap.Height == Host.Height)
        {
            return;
        }

        var previous = _bitmap;
        var resized = new SKBitmap(Math.Max(1, Host.Width), Math.Max(1, Host.Height), SKColorType.Rgba8888, SKAlphaType.Premul);
        resized.Erase(SKColors.Transparent);

        using var canvas = new SKCanvas(resized);
        canvas.DrawBitmap(previous, new SKRect(0, 0, previous.Width, previous.Height), new SKRect(0, 0, resized.Width, resized.Height));
        canvas.Flush();

        _bitmap.Dispose();
        _canvas.Dispose();
        _bitmap = resized;
        _canvas = new SKCanvas(_bitmap);
    }

    private static float ParseFontSize(string font)
    {
        if (string.IsNullOrWhiteSpace(font))
        {
            return 10f;
        }

        var token = font.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
        if (token is null)
        {
            return 10f;
        }

        if (token.EndsWith("px", StringComparison.OrdinalIgnoreCase) &&
            float.TryParse(token[..^2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var px))
        {
            return px;
        }

        return 10f;
    }

    private static SKColor ParseColor(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return SKColors.Black;
        }

        var color = value.Trim();

        if (color.StartsWith("#", StringComparison.Ordinal) && color.Length == 7)
        {
            if (byte.TryParse(color[1..3], System.Globalization.NumberStyles.HexNumber, null, out var r) &&
                byte.TryParse(color[3..5], System.Globalization.NumberStyles.HexNumber, null, out var g) &&
                byte.TryParse(color[5..7], System.Globalization.NumberStyles.HexNumber, null, out var b))
            {
                return new SKColor(r, g, b);
            }
        }

        if (color.StartsWith("rgb(", StringComparison.OrdinalIgnoreCase) && color.EndsWith(")", StringComparison.Ordinal))
        {
            var content = color[4..^1].Trim();
            var components = content.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

            if (components.Length >= 3 &&
                byte.TryParse(components[0], out var r) &&
                byte.TryParse(components[1], out var g) &&
                byte.TryParse(components[2], out var b))
            {
                return new SKColor(r, g, b);
            }
        }

        return color.ToLowerInvariant() switch
        {
            "transparent" => SKColors.Transparent,
            "black" => SKColors.Black,
            "white" => SKColors.White,
            "red" => SKColors.Red,
            "green" => SKColors.Green,
            "blue" => SKColors.Blue,
            _ => SKColors.Black,
        };
    }
}
