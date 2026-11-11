namespace TervForge.HtmlRenderer.Tests;

using TervForge.HtmlRenderer.Rendering;

public sealed class DisplayListFixture
{
    public RenderedImage CreateImage() => new([1, 2, 3], 1, 1, "image/png");

    public DisplayList CreateSut() => new();
}

