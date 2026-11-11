namespace TervForge.HtmlRenderer.Tests;

using TervForge.HtmlRenderer.Rendering;

public sealed class RenderDisplayListTests
{
    [Fact]
    public void Add_PreservesCommandOrder()
    {
        // Arrange
        var fixture = new RenderDisplayListFixture();
        var sut = fixture.CreateSut();
        var rect = new RenderRect(1, 2, 30, 40);

        // Act
        sut.FillRect(rect, new RenderColor(1, 2, 3));
        sut.DrawImage(rect, fixture.CreateImage());
        sut.DrawText("Kadoty", 4, 5, new RenderColor(255, 255, 255), 16, "Arial");

        // Assert
        Assert.Collection(
            sut.Commands,
            command => Assert.Equal(new FillRectCommand(rect, new RenderColorPaint(new RenderColor(1, 2, 3))), command),
            command => Assert.IsType<DrawImageCommand>(command),
            command => Assert.IsType<DrawTextCommand>(command));
    }

    [Fact]
    public void Add_NullCommand_ThrowsArgumentNullException()
    {
        // Arrange
        var fixture = new RenderDisplayListFixture();
        var sut = fixture.CreateSut();

        // Act
        var exception = Assert.Throws<ArgumentNullException>(() => sut.Add(null!));

        // Assert
        Assert.Equal("command", exception.ParamName);
    }

    [Fact]
    public void Commands_CannotBeMutatedThroughPublicCollection()
    {
        // Arrange
        var fixture = new RenderDisplayListFixture();
        var sut = fixture.CreateSut();
        sut.FillRect(new RenderRect(0, 0, 1, 1), new RenderColor(0, 0, 0));

        // Act
        var commands = sut.Commands;

        // Assert
        Assert.IsAssignableFrom<IReadOnlyList<RenderCommand>>(commands);
        Assert.Single(commands);
    }
}

