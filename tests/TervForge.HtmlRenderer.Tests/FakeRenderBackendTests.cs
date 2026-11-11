namespace TervForge.HtmlRenderer.Tests;

using TervForge.HtmlRenderer.Rendering;

public sealed class FakeRenderBackendTests
{
    [Fact]
    public void Render_ReplaysCommandsThroughBackendNeutralCanvas()
    {
        // Arrange
        var fixture = new RenderDisplayListFixture();
        var displayList = fixture.CreateSut();
        displayList.FillRect(new RenderRect(0, 0, 10, 20), new RenderColor(0, 0, 0));
        displayList.DrawImage(new RenderRect(2, 3, 4, 5), fixture.CreateImage());
        displayList.DrawText("Kadoty", 4, 5, new RenderColor(255, 255, 255), 16, "Arial");
        var canvas = new RecordingCanvas();
        var sut = new DirectBackend();

        // Act
        sut.Render(displayList, canvas);

        // Assert
        Assert.Equal(new[] { "fill", "image", "text" }, canvas.Operations);
    }

    [Fact]
    public void RenderToPng_ReceivesTheCompleteDisplayList()
    {
        // Arrange
        var fixture = new RenderDisplayListFixture();
        var displayList = fixture.CreateSut();
        displayList.FillRect(new RenderRect(0, 0, 10, 20), new RenderColor(0, 0, 0));
        displayList.DrawImage(new RenderRect(2, 3, 4, 5), fixture.CreateImage());
        displayList.DrawText("Kadoty", 4, 5, new RenderColor(255, 255, 255), 16, "Arial");
        var backend = new RecordingBackend();

        // Act
        backend.RenderToPng(displayList, new RenderViewport(100, 100));

        // Assert
        Assert.Equal(3, backend.CommandCount);
    }

    private sealed class RecordingBackend : IRasterRenderBackend
    {
        public int CommandCount { get; private set; }

        public RenderedImage RenderToPng(DisplayList displayList, RenderViewport viewport)
        {
            CommandCount = displayList.Commands.Count;
            return new RenderedImage(Array.Empty<byte>(), viewport.Width, viewport.Height, "image/png");
        }
    }

    private sealed class DirectBackend : IRenderBackend
    {
        public void Render(DisplayList displayList, IRenderCanvas canvas)
        {
            foreach (var command in displayList.Commands)
            {
                canvas.Draw(command, displayList.Fonts);
            }
        }
    }

    private sealed class RecordingCanvas : IRenderCanvas
    {
        public List<string> Operations { get; } = [];

        public void Draw(RenderCommand command, FontFaceSet fonts) => Operations.Add(command switch
        {
            FillRectCommand => "fill",
            DrawImageCommand => "image",
            DrawTextCommand => "text",
            _ => "other",
        });
    }
}

