using System.Runtime.CompilerServices;
using TervForge.HtmlRenderer.Skia;
using TervForge.HtmlRenderer.Skia.Skia;

namespace TervForge.HtmlRenderer.Tests;

internal static class RendererTestModuleInitializer
{
    [ModuleInitializer]
    internal static void ConfigureRenderer()
    {
        RendererServices.Configure(new SkiaRenderBackend(), new SkiaTextMeasurer(), new SkiaRenderAssetLoader());
    }
}

