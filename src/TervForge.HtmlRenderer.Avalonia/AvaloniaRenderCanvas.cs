using System.Globalization;
using TervForge.HtmlRenderer.Rendering;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace TervForge.HtmlRenderer.Avalonia;

/// <summary>Maps the common display-list primitives to an Avalonia DrawingContext.</summary>
public sealed class AvaloniaRenderCanvas : IRenderCanvas, IDisposable
{
    private readonly DrawingContext _context;
    private readonly Stack<IDisposable> _scopes = new();
    private readonly List<Bitmap> _images = [];

    public AvaloniaRenderCanvas(DrawingContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public void Draw(RenderCommand command, FontFaceSet fonts)
    {
        ArgumentNullException.ThrowIfNull(command);

        switch (command)
        {
            case FillRectCommand fill:
                DrawFill(fill);
                break;
            case StrokeRoundedRectCommand stroke:
                _context.DrawRectangle(null, new Pen(ToBrush(stroke.Color), stroke.StrokeWidth), ToRect(stroke.Rect), Math.Max(stroke.Radii.TopLeftX, stroke.Radii.TopRightX), Math.Max(stroke.Radii.TopLeftY, stroke.Radii.TopRightY));
                break;
            case DrawImageCommand image:
                DrawImage(image);
                break;
            case DrawTextCommand text:
                DrawText(text);
                break;
            case DrawTextShadowCommand textShadow:
                DrawTextShadow(textShadow);
                break;
            case PushClipCommand clip:
                _scopes.Push(_context.PushClip(ToRect(clip.Rect)));
                break;
            case PopClipCommand:
                PopScope();
                break;
            case PushTransformCommand transform:
                _scopes.Push(_context.PushTransform(new Matrix(transform.Transform.A, transform.Transform.B, transform.Transform.C, transform.Transform.D, transform.Transform.E, transform.Transform.F)));
                break;
            case PopTransformCommand:
                PopScope();
                break;
            case PushOpacityCommand opacity:
                _scopes.Push(_context.PushOpacity(opacity.Alpha));
                break;
            case PopOpacityCommand:
                PopScope();
                break;
            case PushViewportAnchorCommand:
            case PopViewportAnchorCommand:
            case PushFilterCommand:
            case PopFilterCommand:
            case PushBlendModeCommand:
            case PopBlendModeCommand:
            case PushMaskCommand:
            case PopMaskCommand:
                break;
            case DrawBorderImageCommand borderImage:
            {
                DrawBorderImage(borderImage);
                break;
            }
            case DrawBackdropFilterCommand:
                break;
            case FillRingCommand ring:
                _context.DrawGeometry(ToBrush(ring.Color), null, CreateRingGeometry(ring));
                break;
            case DrawBoxShadowCommand boxShadowCommand:
                DrawBoxShadow(boxShadowCommand);
                break;
            case PushClipShapeCommand clipShape:
                _scopes.Push(_context.PushGeometryClip(CreateClipGeometry(clipShape.Shape)));
                break;
        }
    }

    public void Dispose()
    {
        while (_scopes.Count > 0)
        {
            _scopes.Pop().Dispose();
        }

        foreach (var image in _images)
        {
            image.Dispose();
        }
    }

    private void DrawFill(FillRectCommand command)
    {
        var rect = ToRect(command.Rect);

        if (command.Paint is RenderImagePaint imagePaint)
        {
            DrawImage(imagePaint.Image, rect);
            return;
        }

        var brush = ToBrush(command.Paint, command.Color);
        var radius = Math.Max(command.Radii.TopLeftX, command.Radii.TopRightX);
        _context.DrawRectangle(brush, null, rect, radius, radius);
    }

    private void DrawImage(DrawImageCommand command)
    {
        DrawImage(command.Image, ToRect(command.Rect));
    }

    private void DrawImage(RenderedImage image, Rect destination)
    {
        using var stream = new MemoryStream(image.Data, writable: false);
        var bitmap = new Bitmap(stream);
        _images.Add(bitmap);
        _context.DrawImage(bitmap, new Rect(new Point(), new Size(bitmap.PixelSize.Width, bitmap.PixelSize.Height)), destination);
    }

    private void DrawImage(RenderedImage image, Rect source, Rect destination)
    {
        using var stream = new MemoryStream(image.Data, writable: false);
        var bitmap = new Bitmap(stream);
        _images.Add(bitmap);
        _context.DrawImage(bitmap, source, destination);
    }

    private void DrawBorderImage(DrawBorderImageCommand command)
    {
        if (command.Image.Source is not RenderImagePaint imagePaint)
        {
            return;
        }

        var image = imagePaint.Image;
        var area = ToRect(command.Area);
        var sourceWidth = Math.Max(1f, image.Width);
        var sourceHeight = Math.Max(1f, image.Height);
        var left = ResolveSlice(command.Image.SliceLeft, sourceWidth);
        var right = ResolveSlice(command.Image.SliceRight, sourceWidth);
        var top = ResolveSlice(command.Image.SliceTop, sourceHeight);
        var bottom = ResolveSlice(command.Image.SliceBottom, sourceHeight);
        ClampOpposingSlices(ref left, ref right, sourceWidth);
        ClampOpposingSlices(ref top, ref bottom, sourceHeight);

        var destLeft = Math.Max(0f, command.Image.WidthLeft);
        var destRight = Math.Max(0f, command.Image.WidthRight);
        var destTop = Math.Max(0f, command.Image.WidthTop);
        var destBottom = Math.Max(0f, command.Image.WidthBottom);
        ClampOpposingSlices(ref destLeft, ref destRight, (float)area.Width);
        ClampOpposingSlices(ref destTop, ref destBottom, (float)area.Height);

        var sx = new[] { 0f, left, sourceWidth - right, sourceWidth };
        var sy = new[] { 0f, top, sourceHeight - bottom, sourceHeight };
        var dx = new[] { area.X, area.X + destLeft, area.Right - destRight, area.Right };
        var dy = new[] { area.Y, area.Y + destTop, area.Bottom - destBottom, area.Bottom };

        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                if (row == 1 && column == 1 && !command.Image.Fill)
                {
                    continue;
                }

                var source = new Rect(sx[column], sy[row], sx[column + 1] - sx[column], sy[row + 1] - sy[row]);
                var destination = new Rect(dx[column], dy[row], dx[column + 1] - dx[column], dy[row + 1] - dy[row]);
                if (source.Width > 0 && source.Height > 0 && destination.Width > 0 && destination.Height > 0)
                {
                    DrawImage(image, source, destination);
                }
            }
        }
    }

    private static float ResolveSlice(RenderBorderImageSlice slice, float sourceSize) =>
        Math.Max(0f, slice.IsPercentage ? slice.Value * sourceSize : slice.Value);

    private static void ClampOpposingSlices(ref float first, ref float second, float total)
    {
        var sum = first + second;
        if (sum <= total || sum <= 0f)
        {
            return;
        }

        var factor = total / sum;
        first *= factor;
        second *= factor;
    }

    private static Geometry CreateClipGeometry(RenderClipShape shape) => shape switch
    {
        RenderClipCircle circle => new EllipseGeometry(new Rect(circle.CenterX - circle.Radius, circle.CenterY - circle.Radius, circle.Radius * 2, circle.Radius * 2)),
        RenderClipEllipse ellipse => new EllipseGeometry(new Rect(ellipse.CenterX - ellipse.RadiusX, ellipse.CenterY - ellipse.RadiusY, ellipse.RadiusX * 2, ellipse.RadiusY * 2)),
        RenderClipInset inset => CreateRoundedRectGeometry(inset.Rect, inset.Radii),
        RenderClipPolygon polygon => CreatePolygonGeometry(polygon.Points),
        _ => throw new NotSupportedException($"Unsupported clip shape: {shape.GetType().Name}"),
    };

    private static Geometry CreatePolygonGeometry(IReadOnlyList<(float X, float Y)> points)
    {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            if (points.Count > 0)
            {
                context.BeginFigure(new Point(points[0].X, points[0].Y), isFilled: true);
                for (var index = 1; index < points.Count; index++)
                {
                    context.LineTo(new Point(points[index].X, points[index].Y));
                }

                context.EndFigure(isClosed: true);
            }
        }

        return geometry;
    }

    private static Geometry CreateRoundedRectGeometry(RenderRect rect, RenderCornerRadii radii)
    {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            var bounds = ToRect(rect);
            var radius = Math.Min(Math.Min(bounds.Width, bounds.Height) / 2,
                Math.Max(Math.Max(radii.TopLeftX, radii.TopRightX), Math.Max(radii.BottomLeftX, radii.BottomRightX)));
            if (radius <= 0)
            {
                context.BeginFigure(bounds.TopLeft, isFilled: true);
                context.LineTo(bounds.TopRight);
                context.LineTo(bounds.BottomRight);
                context.LineTo(bounds.BottomLeft);
                context.EndFigure(isClosed: true);
                return geometry;
            }

            var size = new Size(radius, radius);
            context.BeginFigure(new Point(bounds.Left + radius, bounds.Top), isFilled: true);
            context.LineTo(new Point(bounds.Right - radius, bounds.Top));
            context.ArcTo(new Point(bounds.Right, bounds.Top + radius), size, 0, false, SweepDirection.Clockwise);
            context.LineTo(new Point(bounds.Right, bounds.Bottom - radius));
            context.ArcTo(new Point(bounds.Right - radius, bounds.Bottom), size, 0, false, SweepDirection.Clockwise);
            context.LineTo(new Point(bounds.Left + radius, bounds.Bottom));
            context.ArcTo(new Point(bounds.Left, bounds.Bottom - radius), size, 0, false, SweepDirection.Clockwise);
            context.LineTo(new Point(bounds.Left, bounds.Top + radius));
            context.ArcTo(new Point(bounds.Left + radius, bounds.Top), size, 0, false, SweepDirection.Clockwise);
            context.EndFigure(isClosed: true);
        }

        return geometry;
    }

    private static Geometry CreateRingGeometry(FillRingCommand command)
    {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.SetFillRule(FillRule.EvenOdd);
            AppendRoundedRect(context, ToRect(command.Outer), command.OuterRadii);
            AppendRoundedRect(context, ToRect(command.Inner), command.InnerRadii);
        }

        return geometry;
    }

    private static void AppendRoundedRect(StreamGeometryContext context, Rect bounds, RenderCornerRadii radii)
    {
        var radius = Math.Min(Math.Min(bounds.Width, bounds.Height) / 2,
            Math.Max(Math.Max(radii.TopLeftX, radii.TopRightX), Math.Max(radii.BottomLeftX, radii.BottomRightX)));
        if (radius <= 0)
        {
            context.BeginFigure(bounds.TopLeft, isFilled: true);
            context.LineTo(bounds.TopRight);
            context.LineTo(bounds.BottomRight);
            context.LineTo(bounds.BottomLeft);
            context.EndFigure(isClosed: true);
            return;
        }

        var size = new Size(radius, radius);
        context.BeginFigure(new Point(bounds.Left + radius, bounds.Top), isFilled: true);
        context.LineTo(new Point(bounds.Right - radius, bounds.Top));
        context.ArcTo(new Point(bounds.Right, bounds.Top + radius), size, 0, false, SweepDirection.Clockwise);
        context.LineTo(new Point(bounds.Right, bounds.Bottom - radius));
        context.ArcTo(new Point(bounds.Right - radius, bounds.Bottom), size, 0, false, SweepDirection.Clockwise);
        context.LineTo(new Point(bounds.Left + radius, bounds.Bottom));
        context.ArcTo(new Point(bounds.Left, bounds.Bottom - radius), size, 0, false, SweepDirection.Clockwise);
        context.LineTo(new Point(bounds.Left, bounds.Top + radius));
        context.ArcTo(new Point(bounds.Left + radius, bounds.Top), size, 0, false, SweepDirection.Clockwise);
        context.EndFigure(isClosed: true);
    }

    private void DrawBoxShadow(DrawBoxShadowCommand command)
    {
        var shadow = command.Shadow;
        var original = ToRect(command.BorderBoxRect);
        var rect = new Rect(original.X + shadow.OffsetX, original.Y + shadow.OffsetY, original.Width, original.Height);
        rect = rect.Inflate(shadow.SpreadRadius + (shadow.BlurRadius * 0.5f));
        _context.DrawRectangle(ToBrush(shadow.Color), null, rect, 0, 0);
    }

    private void DrawText(DrawTextCommand command)
    {
        var style = command.IsItalic ? FontStyle.Italic : FontStyle.Normal;
        var weight = command.IsBold ? FontWeight.Bold : FontWeight.Normal;
        var typeface = new Typeface(command.FontFamily, style, weight);
        var formatted = new FormattedText(
            command.Text,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            typeface,
            command.FontSize,
            ToBrush(command.Color));
        _context.DrawText(formatted, new Point(command.X, command.Y - command.FontSize));

        var decorationBrush = ToBrush(command.DecorationColor);
        var width = formatted.Width;
        var thickness = float.IsNaN(command.DecorationThickness) ? Math.Max(1f, command.FontSize / 14f) : command.DecorationThickness;
        var baseline = command.Y;

        if (command.Underline)
        {
            _context.DrawLine(new Pen(decorationBrush, thickness), new Point(command.X, baseline + thickness), new Point(command.X + width, baseline + thickness));
        }

        if (command.StrikeThrough)
        {
            _context.DrawLine(new Pen(decorationBrush, thickness), new Point(command.X, baseline - (command.FontSize * 0.35)), new Point(command.X + width, baseline - (command.FontSize * 0.35)));
        }

        if (command.Overline)
        {
            _context.DrawLine(new Pen(decorationBrush, thickness), new Point(command.X, baseline - command.FontSize), new Point(command.X + width, baseline - command.FontSize));
        }
    }

    private void DrawTextShadow(DrawTextShadowCommand command)
    {
        DrawText(new DrawTextCommand(
            command.Text,
            command.X,
            command.Y,
            command.Color,
            command.FontSize,
            command.FontFamily,
            command.FontWeight,
            command.IsItalic,
            false,
            false,
            command.Color,
            RenderTextDecorationStyle.Solid,
            command.LetterSpacing,
            command.FontStretch,
            command.IsRightToLeft,
            command.FontFeatures,
            command.Language,
            command.ContextBefore,
            command.ContextAfter));
    }

    private void PopScope()
    {
        if (_scopes.Count > 0)
        {
            _scopes.Pop().Dispose();
        }
    }

    private static Rect ToRect(RenderRect rect) => new(rect.X, rect.Y, rect.Width, rect.Height);

    private static IBrush ToBrush(RenderPaint paint, RenderColor fallback) => paint switch
    {
        RenderColorPaint color => ToBrush(color.Color),
        RenderGradientPaint gradient when gradient.Gradient.Kind == RenderGradientKind.Linear => CreateLinearGradient(gradient.Gradient),
        _ => ToBrush(fallback),
    };

    private static LinearGradientBrush CreateLinearGradient(RenderGradient gradient)
    {
        var stops = new GradientStops();

        foreach (var stop in gradient.Stops)
        {
            stops.Add(new GradientStop(ToAvaloniaColor(stop.Color), Math.Clamp(stop.Position, 0f, 1f)));
        }

        var angle = gradient.AngleDegrees * Math.PI / 180d;
        var x = Math.Cos(angle) * 0.5;
        var y = Math.Sin(angle) * 0.5;
        return new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0.5 - x, 0.5 - y, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0.5 + x, 0.5 + y, RelativeUnit.Relative),
            GradientStops = stops,
        };
    }

    private static Color ToAvaloniaColor(RenderColor color) => Color.FromArgb(color.A, color.R, color.G, color.B);

    private static SolidColorBrush ToBrush(RenderColor color) => new(ToAvaloniaColor(color));
}

