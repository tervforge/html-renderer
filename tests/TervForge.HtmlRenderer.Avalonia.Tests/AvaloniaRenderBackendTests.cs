using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer.Avalonia.Tests;

public sealed class AvaloniaRenderBackendTests
{
    [Fact]
    public void Render_ReplaysDisplayListIntoTheSuppliedCanvas()
    {
        // Arrange
        var fixture = new AvaloniaRenderBackendFixture();
        var sut = fixture.CreateSut();
        var canvas = new RecordingCanvas();

        // Act
        sut.Render(fixture.CreateDisplayList(), canvas);

        // Assert
        Assert.Equal(new[] { nameof(FillRectCommand), nameof(DrawTextCommand) }, canvas.Commands);
    }

    private sealed class RecordingCanvas : IRenderCanvas
    {
        public List<string> Commands { get; } = [];

        public void Draw(RenderCommand command, FontFaceSet fonts) => Commands.Add(command.GetType().Name);
    }
}

