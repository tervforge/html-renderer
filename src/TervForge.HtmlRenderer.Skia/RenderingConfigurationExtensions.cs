using AngleSharp;
using AngleSharp.Css;
using AngleSharp.Css.Dom;
using AngleSharp.Css.Values;
using AngleSharp.Media.Dom;
using AngleSharp.Text;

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

        if (configuration.Services.OfType<DefaultDeclarationFactory>().Any())
        {
            configuration = configuration.WithOnly<IDeclarationFactory>(CreateDeclarationFactory());
        }

        return configuration.Services.OfType<ImageResourceService>().Any()
            ? configuration
            : configuration.With(ImageResourceService.Instance);
    }

    /// <summary>
    /// AngleSharp.Css (1.4.1 up to 1.6.0) keeps one angle of <c>skewX()</c>/<c>skewY()</c> null and then
    /// throws a <see cref="NullReferenceException"/> computing the style of any element it applies to.
    /// The missing angle is filled in while parsing: <c>skewY(a)</c> is <c>skew(0, a)</c>.
    /// </summary>
    private static DefaultDeclarationFactory CreateDeclarationFactory()
    {
        var declarations = new DefaultDeclarationFactory();
        var transform = declarations.Unregister("transform");
        declarations.Register(transform.Name, new DeclarationInfo(transform.Name, new SkewCompletingConverter(transform.Converter),
            transform.Flags, transform.InitialValue, transform.Shorthands, transform.Longhands));
        return declarations;
    }

    private sealed class SkewCompletingConverter(IValueConverter inner) : IValueConverter
    {
        public ICssValue Convert(StringSource source)
        {
            var value = inner.Convert(source);

            if (value is CssTupleValue<ICssValue> functions)
            {
                for (var i = 0; i < functions.Items.Length; i++)
                {
                    if (functions.Items[i] is CssSkewValue skew && (skew.Alpha is null || skew.Beta is null))
                    {
                        functions.Items[i] = new CssSkewValue(skew.Alpha ?? CssAngleValue.Zero, skew.Beta ?? CssAngleValue.Zero);
                    }
                }
            }

            return value;
        }
    }
}

