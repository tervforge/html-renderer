namespace TervForge.HtmlRenderer.Avalonia.Tests;

public sealed class SkiaRenderAssetLoaderTests
{
    [Fact]
    public void TryDecode_RasterPng_ReturnsNeutralRenderedImage()
    {
        // Arrange
        var fixture = new SkiaRenderAssetLoaderFixture();
        var sut = fixture.CreateSut();

        // Act
        var decoded = sut.TryDecode(fixture.CreateOnePixelPng(), "image/png", out var image);

        // Assert
        Assert.True(decoded);
        Assert.Equal(1, image.Width);
        Assert.Equal(1, image.Height);
        Assert.Equal("image/png", image.MimeType);
        Assert.Null(image.VectorImage);
    }
}

