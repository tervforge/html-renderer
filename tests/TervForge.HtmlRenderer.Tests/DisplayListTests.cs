namespace TervForge.HtmlRenderer.Tests;

using TervForge.HtmlRenderer.Rendering;

public sealed class DisplayListTests
{
    [Fact]
    public void DrawImage_AddsImageCommandWithSuppliedGeometry()
    {
        // Arrange
        var fixture = new DisplayListFixture();
        var sut = fixture.CreateSut();
        var image = fixture.CreateImage();
        var rect = new RenderRect(2, 3, 10, 20);

        // Act
        sut.DrawImage(rect, image);

        // Assert
        var command = Assert.IsType<DrawImageCommand>(Assert.Single(sut.Commands));
        Assert.Same(image, command.Image);
        Assert.Equal(rect, command.Rect);
    }

    [Fact]
    public void FillRect_AddsSolidColorCommand()
    {
        // Arrange
        var fixture = new DisplayListFixture();
        var sut = fixture.CreateSut();
        var rect = new RenderRect(1, 2, 30, 40);
        var color = new RenderColor(10, 20, 30, 255);

        // Act
        sut.FillRect(rect, color);

        // Assert
        var command = Assert.IsType<FillRectCommand>(Assert.Single(sut.Commands));
        Assert.Equal(rect, command.Rect);
        var paint = Assert.IsType<RenderColorPaint>(command.Paint);
        Assert.Equal(color, paint.Color);
    }
}

