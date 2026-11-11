namespace TervForge.HtmlRenderer.Tests;

using TervForge.HtmlRenderer.Rendering;

public sealed class RenderedImageFixture
{
    public byte[] Bytes { get; } = [1, 2, 3, 4];

    public RenderedImage CreateSut() => new(Bytes, 320, 180, "image/png");
}

