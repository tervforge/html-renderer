using AngleSharp;
using AngleSharp.Css;
using AngleSharp.Css.Dom;
using AngleSharp.Media.Dom;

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

        if (configuration.Services.OfType<ICssDefaultStyleSheetProvider>().FirstOrDefault() is { } defaults and not BrowserDefaultStyleSheetProvider)
        {
            configuration = configuration.WithOnly<ICssDefaultStyleSheetProvider>(new BrowserDefaultStyleSheetProvider(defaults));
        }

        return configuration.Services.OfType<ImageResourceService>().Any()
            ? configuration
            : configuration.With(ImageResourceService.Instance);
    }

    /// <summary>
    /// The rules where AngleSharp.Css's default style sheet differs from the one browsers use (the
    /// HTML standard's rendering section, as Chrome has it). Later rules of the same sheet win, so
    /// these only replace the values named here. `big`/`small` use percentages because
    /// AngleSharp.Css computes `smaller` as 80% where browsers divide by 1.2. Text fields and
    /// buttons get Chrome's 2px inset/outset borders, which the renderer paints as the thin frame
    /// of the theme while they keep these defaults (HtmlRenderer.HasNativeControlLook).
    /// </summary>
    internal const string BrowserDefaultOverrides = """
        h2 { margin-top: .83em; margin-bottom: .83em }
        h3 { margin-top: 1em; margin-bottom: 1em }
        h4 { margin-top: 1.33em; margin-bottom: 1.33em }
        h5 { font-size: .83em; margin-top: 1.67em; margin-bottom: 1.67em }
        h6 { font-size: .67em; margin-top: 2.33em; margin-bottom: 2.33em }
        big { font-size: 120% }
        small, sub, sup { font-size: 83.3333% }
        textarea { font-family: monospace }
        hr { color: gray }
        input { border-width: 2px; border-style: inset }
        input[type=checkbox], input[type=radio], input[type=color] { border-width: 1px; border-style: solid }
        button, input[type=button], input[type=submit], input[type=reset] { border-width: 2px; border-style: outset; background-color: rgb(239, 239, 239) }
        select { background-color: rgb(255, 255, 255) }
        """;

    /// <summary>
    /// AngleSharp.Css's default style sheet with <see cref="BrowserDefaultOverrides"/> appended,
    /// once, the first time a document asks for it.
    /// </summary>
    private sealed class BrowserDefaultStyleSheetProvider(ICssDefaultStyleSheetProvider inner) : ICssDefaultStyleSheetProvider
    {
        private readonly Lock _gate = new();
        private bool _appended;

        public ICssStyleSheet Default
        {
            get
            {
                lock (_gate)
                {
                    if (!_appended)
                    {
                        inner.AppendDefault(BrowserDefaultOverrides);
                        _appended = true;
                    }

                    return inner.Default;
                }
            }
        }

        public void SetDefault(ICssStyleSheet sheet)
        {
            lock (_gate)
            {
                inner.SetDefault(sheet);
                _appended = true;
            }
        }

        public void SetDefault(string sheet)
        {
            lock (_gate)
            {
                inner.SetDefault(sheet);
                _appended = true;
            }
        }

        public void AppendDefault(string sheet)
        {
            lock (_gate)
            {
                _ = Default;
                inner.AppendDefault(sheet);
            }
        }
    }
}
