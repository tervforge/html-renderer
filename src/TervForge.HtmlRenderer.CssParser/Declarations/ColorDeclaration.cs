namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using TervForge.HtmlRenderer.CssParser.Parser;
    using TervForge.HtmlRenderer.CssParser.Values;
    using TervForge.HtmlRenderer.HtmlParser.Text;
    using System;
    using static ValueConverters;

    static class ColorDeclaration
    {
        public static String Name = PropertyNames.Color;

        public static IValueConverter Converter = new ColorValueConverter();

        public static ICssValue InitialValue = InitialValues.ColorDecl;

        public static PropertyFlags Flags = PropertyFlags.Inherited | PropertyFlags.Hashless | PropertyFlags.Animatable;

        sealed class ColorValueConverter : IValueConverter
        {
            public ICssValue? Convert(StringSource source) =>
                source.IsIdentifier(CssKeywords.CurrentColor) ? CurrentColorValue.Instance : ColorConverter.Convert(source);
        }

        /// <summary>
        /// The currentcolor keyword on the color property itself, which computes like inherit.
        /// </summary>
        sealed class CurrentColorValue : ICssValue
        {
            public static readonly CurrentColorValue Instance = new();

            public String CssText => CssKeywords.CurrentColor;

            public ICssValue Compute(ICssComputeContext context) => CssInheritValue.Instance;

            public Boolean Equals(ICssValue? other) => other is CurrentColorValue;
        }
    }
}
