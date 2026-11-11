using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer;

/// <summary>
/// Composition-root registrations used by the renderer's compatibility constructors.
/// Applications should configure these services once during startup.
/// </summary>
public static class RendererServices
{
    private static readonly object Sync = new();
    private static IRasterRenderBackend? s_backend;
    private static ITextMeasurer? s_textMeasurer;
    private static IRenderAssetLoader? s_assetLoader;

    /// <summary>Registers the renderer services supplied by the application composition root.</summary>
    public static void Configure(IRasterRenderBackend backend, ITextMeasurer textMeasurer, IRenderAssetLoader assetLoader)
    {
        ArgumentNullException.ThrowIfNull(backend);
        ArgumentNullException.ThrowIfNull(textMeasurer);
        ArgumentNullException.ThrowIfNull(assetLoader);

        lock (Sync)
        {
            s_backend = backend;
            s_textMeasurer = textMeasurer;
            s_assetLoader = assetLoader;
        }
    }

    internal static IRasterRenderBackend Backend => s_backend ?? throw new InvalidOperationException(
        "No rendering backend is configured. Configure RendererServices from the application composition root.");

    internal static ITextMeasurer TextMeasurer => s_textMeasurer ?? throw new InvalidOperationException(
        "No text measurer is configured. Configure RendererServices from the application composition root.");

    internal static IRenderAssetLoader AssetLoader => s_assetLoader ?? throw new InvalidOperationException(
        "No render asset loader is configured. Configure RendererServices from the application composition root.");
}

