using TervForge.HtmlRenderer.Avalonia;

namespace TervForge.HtmlRenderer.Avalonia.Tests;

public sealed class PrewarmTests
{
    [Fact]
    public async Task Prewarm_PaintsItsPageIntoAFrameOfTheViewportSize()
    {
        var pixels = await AvaloniaHtmlRenderer.PrewarmCoreAsync();

        Assert.Equal(800, pixels.Width);
        Assert.Contains(pixels.Data, value => value != 0 && value != 255);
    }

    [Fact]
    public async Task PrewarmAsync_Completes() => await AvaloniaHtmlRenderer.PrewarmAsync().WaitAsync(TimeSpan.FromSeconds(30));
}
