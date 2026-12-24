#nullable disable
namespace TervForge.HtmlRenderer.CssParser
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using TervForge.HtmlRenderer.CssParser.Parser;
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using TervForge.HtmlRenderer.HtmlParser.Io;
    using System;
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// CSS extensions for the browsing context.
    /// </summary>
    public static class BrowsingContextExtensions
    {
        // the services of a context are fixed; resolving them walks all services
        private static readonly ConditionalWeakTable<IBrowsingContext, IDeclarationFactory> DeclarationFactories = new();
        private static readonly ConditionalWeakTable<IBrowsingContext, IAnimatedValueProvider> AnimatedValueProviders = new();

        // most processes never have one, which spares every computed style the lookup
        private static volatile Boolean _anyAnimatedValueProvider;

        /// <summary>
        /// Sets what gives the animated values of the elements of the context's documents (see
        /// <see cref="IAnimatedValueProvider"/>), or removes it with null. The styles computed from
        /// then on include them; styles computed before stay as they are.
        /// </summary>
        /// <param name="context">The context to use.</param>
        /// <param name="provider">The provider, or null.</param>
        public static void SetAnimatedValueProvider(this IBrowsingContext context, IAnimatedValueProvider provider)
        {
            if (context is null)
                throw new ArgumentNullException(nameof(context));

            AnimatedValueProviders.Remove(context);

            if (provider is not null)
            {
                _anyAnimatedValueProvider = true;
                AnimatedValueProviders.Add(context, provider);
            }
        }

        internal static IAnimatedValueProvider GetAnimatedValueProvider(this IBrowsingContext context) =>
            _anyAnimatedValueProvider && context is not null && AnimatedValueProviders.TryGetValue(context, out var provider) ? provider : null;

        /// <summary>
        /// Loads a stylesheet resource via its URL.
        /// </summary>
        /// <param name="context">The context to use.</param>
        /// <param name="address">The address of the resource.</param>
        /// <param name="element">The hosting element.</param>
        /// <returns>The async task.</returns>
        public static Task<IStyleSheet> OpenStyleSheetAsync(this IBrowsingContext context, Url address, IElement element) =>
            context.OpenStyleSheetAsync(address, element, CancellationToken.None);

        /// <summary>
        /// Loads a stylesheet resource via its URL.
        /// </summary>
        /// <param name="context">The context to use.</param>
        /// <param name="address">The address of the resource.</param>
        /// <param name="element">The hosting element.</param>
        /// <param name="cancel">The cancellation token.</param>
        /// <returns>The async task.</returns>
        public static async Task<IStyleSheet> OpenStyleSheetAsync(this IBrowsingContext context, Url address, IElement element, CancellationToken cancel)
        {
            var loader = context.GetService<IResourceLoader>();
            var service = context.GetCssStyling();

            if (loader != null && service != null)
            {
                var request = element.CreateRequestFor(address);
                var download = loader.FetchAsync(request);

                using (var response = await download.Task.ConfigureAwait(false))
                {
                    var options = new StyleOptions(element?.Owner ?? context.Active) { Element = element };
                    return await service.ParseStylesheetAsync(response, options, cancel).ConfigureAwait(false);
                }
            }

            return null;
        }

        internal static IDeclarationFactory GetDeclarationFactory(this IBrowsingContext context) =>
            DeclarationFactories.GetValue(context, ctx => ctx.GetFactory<IDeclarationFactory>());

        internal static DeclarationInfo GetDeclarationInfo(this IBrowsingContext context, String propertyName)
        {
            var factory = context.GetDeclarationFactory();
            return factory.Create(propertyName);
        }

        internal static ICssProperty CreateShorthand(this IBrowsingContext context, String name, ICssValue[] longhands, Boolean important)
        {
            var factory = context.GetDeclarationFactory();
            var info = factory.Create(name);
            var value = info.Collapse(factory, longhands);

            if (context.AllowsDeclaration(info))
            {
                return new CssProperty(name, info.Converter, info.Flags, value, important);
            }

            return null;
        }

        internal static ICssProperty[] CreateLonghands(this IBrowsingContext context, ICssProperty shorthand)
        {
            var factory = context.GetDeclarationFactory();
            var info = factory.Create(shorthand.Name);
            var values = info.Expand(factory, shorthand.RawValue);
            return factory.CreateProperties(info.Longhands, values, shorthand.IsImportant);
        }

        // The prefixed names Chrome still takes as plain aliases of the standard properties.
        private static readonly HashSet<String> s_webkitAliases = new(StringComparer.OrdinalIgnoreCase)
        {
            "align-content", "align-items", "align-self", "animation", "animation-delay", "animation-direction", "animation-duration",
            "animation-fill-mode", "animation-iteration-count", "animation-name", "animation-play-state", "animation-timing-function",
            "appearance", "backface-visibility", "background-clip", "background-origin", "background-size", "border-bottom-left-radius",
            "border-bottom-right-radius", "border-radius", "border-top-left-radius", "border-top-right-radius", "box-shadow", "box-sizing",
            "clip-path", "column-count", "column-gap", "column-rule", "column-rule-color", "column-rule-style", "column-rule-width",
            "column-span", "column-width", "columns", "filter", "flex", "flex-basis", "flex-direction", "flex-flow", "flex-grow",
            "flex-shrink", "flex-wrap", "font-feature-settings", "hyphens", "justify-content", "mask", "mask-clip", "mask-image",
            "mask-origin", "mask-position", "mask-repeat", "mask-size", "opacity", "order", "perspective", "perspective-origin",
            "transform", "transform-origin", "transform-style", "transition", "transition-delay", "transition-duration",
            "transition-property", "transition-timing-function", "user-select", "writing-mode",
        };

        internal static CssProperty CreateProperty(this IBrowsingContext context, String propertyName)
        {
            var info = context.GetDeclarationInfo(propertyName);

            if (info.Flags == PropertyFlags.Unknown && propertyName.StartsWith("-webkit-", StringComparison.OrdinalIgnoreCase) &&
                s_webkitAliases.Contains(propertyName.Substring(8)) && context.GetDeclarationInfo(propertyName.Substring(8)) is { Flags: not PropertyFlags.Unknown } standard)
            {
                propertyName = propertyName.Substring(8).ToLowerInvariant();
                info = standard;
            }

            if (context.AllowsDeclaration(info))
            {
                return new CssProperty(propertyName, info.Converter, info.Flags);
            }

            return null;
        }

        private static Boolean AllowsDeclaration(this IBrowsingContext context, DeclarationInfo info) =>
            info.Flags != PropertyFlags.Unknown || context.IsAllowingUnknownDeclarations();

        internal static Boolean IsAllowingUnknownDeclarations(this IBrowsingContext context)
        {
            var parser = context.GetProvider<CssParser>();
            return parser?.Options.IsIncludingUnknownDeclarations ?? true;
        }

        private static ICssProperty[] CreateProperties(this IDeclarationFactory factory, String[] names, ICssValue[] values, Boolean important)
        {
            if (values != null && values.Length == names.Length)
            {
                var properties = new ICssProperty[names.Length];

                for (var i = 0; i < names.Length; i++)
                {
                    var info = factory.Create(names[i]);
                    properties[i] = new CssProperty(names[i], info.Converter, info.Flags, values[i], important);
                }

                return properties;
            }

            return null;
        }
    }
}
