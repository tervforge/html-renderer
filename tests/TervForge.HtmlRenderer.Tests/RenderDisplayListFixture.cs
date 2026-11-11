namespace TervForge.HtmlRenderer.Tests;

using TervForge.HtmlRenderer.Rendering;

public sealed class RenderDisplayListFixture
{
    public RenderedImage CreateImage() => new(new byte[] { 1, 2, 3 }, 2, 2, "image/png");

    public DisplayList CreateSut() => new();
}

