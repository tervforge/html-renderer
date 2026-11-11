namespace TervForge.HtmlRenderer.Tests;

public sealed class RenderedImageTests
{
    [Fact]
    public void Constructor_PreservesImageMetadataAndPayload()
    {
        // Arrange
        var fixture = new RenderedImageFixture();

        // Act
        var sut = fixture.CreateSut();

        // Assert
        Assert.Same(fixture.Bytes, sut.Data);
        Assert.Equal(320, sut.Width);
        Assert.Equal(180, sut.Height);
        Assert.Equal("image/png", sut.MimeType);
    }
}

