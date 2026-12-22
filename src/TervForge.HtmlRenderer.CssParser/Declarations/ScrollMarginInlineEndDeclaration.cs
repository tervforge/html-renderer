namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class ScrollMarginInlineEndDeclaration
    {
        public static String Name = PropertyNames.ScrollMarginInlineEnd;

        public static String[] Shorthands = new[]
        {
            PropertyNames.ScrollMarginInline,
        };

        public static IValueConverter Converter = LengthOrPercentConverter;

        public static ICssValue InitialValue = InitialValues.ScrollMarginInlineEndDecl;

        public static PropertyFlags Flags = PropertyFlags.Unitless | PropertyFlags.Animatable;
    }
}
