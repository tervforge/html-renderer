using TervForge.HtmlRenderer.Rendering;
using SkiaSharp;
using TervForge.HtmlRenderer.Skia.Skia;

namespace TervForge.HtmlRenderer.Avalonia.Tests;

public sealed class AvaloniaSkiaEffectsTests
{
    [Fact]
    public void RenderToCanvas_ReplaysFilterBlendAndClipCommandsOnAvaloniaOwnedSurface()
    {
        // Arrange
        var displayList = new DisplayList();
        displayList.Add(new PushClipShapeCommand(new RenderClipCircle(32, 32, 28)));
        var maskArea = new RenderRect(4, 4, 56, 56);
        displayList.Add(new PushMaskCommand([
            new RenderMaskLayer(
                new RenderColorPaint(new RenderColor(255, 255, 255, 220)),
                maskArea,
                maskArea,
                false),
        ]));
        displayList.Add(new PushBlendModeCommand(RenderBlendMode.Screen));
        displayList.Add(new PushFilterCommand([RenderFilterFunction.Blur(2), RenderFilterFunction.Grayscale(0.4f)]));
        displayList.Add(new FillRectCommand(new RenderRect(8, 8, 48, 48), new RenderColorPaint(new RenderColor(30, 150, 240, 255))));
        displayList.Add(new PopFilterCommand());
        displayList.Add(new PopBlendModeCommand());
        displayList.Add(new DrawBackdropFilterCommand(maskArea, RenderCornerRadii.Zero, [RenderFilterFunction.Blur(1)]));
        displayList.Add(new PopMaskCommand());
        displayList.Add(new PopClipCommand());

        using var surface = SKSurface.Create(new SKImageInfo(64, 64, SKColorType.Rgba8888, SKAlphaType.Premul));
        Assert.NotNull(surface);
        var sut = new SkiaRenderBackend();

        // Act
        sut.RenderToCanvas(displayList, surface!.Canvas, surface);

        // Assert
        using var image = surface.Snapshot();
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        Assert.NotNull(encoded);
        Assert.True(encoded!.Size > 0);
    }
}

