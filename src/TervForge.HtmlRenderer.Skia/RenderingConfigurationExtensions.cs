using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.CssParser.Dom;
using TervForge.HtmlRenderer.HtmlParser.Media.Dom;

namespace TervForge.HtmlRenderer.Skia;

/// <summary>
/// Configuration extensions for registering canvas rendering services.
/// </summary>
#if !TERVFORGE_SKIA_INTERNAL
public
#endif
static class RenderingConfigurationExtensions
{
    /// <summary>
    /// Registers a canvas rendering service with the configuration.
    /// </summary>
    public static IConfiguration WithRendering(this IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return configuration.WithRendering(context => new CanvasRenderingService());
    }

    /// <summary>
    /// Registers a custom rendering service with the configuration, plus the image service that
    /// keeps loaded <c>&lt;img&gt;</c> data available for painting.
    /// </summary>
    public static IConfiguration WithRendering(this IConfiguration configuration, Func<IBrowsingContext, IRenderingService> factory)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(factory);
        configuration = configuration.WithOnly(factory);

        return configuration.Services.OfType<ImageResourceService>().Any()
            ? configuration
            : configuration.With(ImageResourceService.Instance);
    }
}
