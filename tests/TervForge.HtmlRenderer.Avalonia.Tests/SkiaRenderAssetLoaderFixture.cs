using TervForge.HtmlRenderer.Skia;

namespace TervForge.HtmlRenderer.Avalonia.Tests;

internal sealed class SkiaRenderAssetLoaderFixture
{
    public SkiaRenderAssetLoader CreateSut() => new();

    public ReadOnlyMemory<byte> CreateOnePixelPng() => Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
}

