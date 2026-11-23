namespace TervForge.HtmlRenderer.Tests;

using TervForge.HtmlRenderer.Skia;
using TervForge.HtmlRenderer.Skia.Skia;

public sealed class RendererServicesTests
{
    [Fact]
    public void TryConfigure_KeepsTheServicesConfiguredBefore()
    {
        // RendererTestModuleInitializer has configured the services
        Assert.False(RendererServices.TryConfigure(new SkiaRenderBackend(), new SkiaTextMeasurer(), new SkiaRenderAssetLoader()));
    }
}
