using TervForge.HtmlRenderer.Skia;
using TervForge.HtmlRenderer.Skia.Skia;

namespace TervForge.HtmlRenderer.Avalonia;

/// <summary>Registers the Avalonia renderer implementation at the application composition root.</summary>
public static class AvaloniaRendererComposition
{
    public static AvaloniaRenderBackend DirectBackend { get; } = new();
    internal static SkiaRenderBackend SkiaBackend => Backend;

    private static readonly SkiaRenderBackend Backend = new();
    private static readonly SkiaTextMeasurer TextMeasurer = new();
    private static readonly SkiaRenderAssetLoader AssetLoader = new();

    public static void Configure()
    {
        RendererServices.Configure(Backend, TextMeasurer, AssetLoader);
    }
}

