#nullable disable
namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Converters;
    using TervForge.HtmlRenderer.CssParser.Dom;
    using TervForge.HtmlRenderer.CssParser.Values;
    using TervForge.HtmlRenderer.HtmlParser.Text;
    using System;
    using static ValueConverters;

    static class PlaceContentDeclaration
    {
        public static String Name = PropertyNames.PlaceContent;

        public static String[] Longhands = new[]
        {
            PropertyNames.AlignContent,
            PropertyNames.JustifyContent,
        };

        public static IValueConverter Converter = new PlaceContentAggregator();

        public static ICssValue InitialValue = null;

        public static PropertyFlags Flags = PropertyFlags.Shorthand;

        sealed class PlaceContentAggregator : IValueAggregator, IValueConverter
        {
            private static readonly PlaceShorthandConverter converter = new PlaceShorthandConverter(
                AlignContentConverter,
                JustifyContentConverter,
                CssKeywords.Start);

            public ICssValue Convert(StringSource source)
            {
                return converter.Convert(source);
            }

            public ICssValue Merge(ICssValue[] values) => converter.Merge(values[0], values[1]);

            public ICssValue[] Split(ICssValue value) => converter.Split(value);
        }
    }
}
