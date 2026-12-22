namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class PaddingLeftDeclaration
    {
        public static String Name = PropertyNames.PaddingLeft;

        public static String[] Shorthands = new[]
        {
            PropertyNames.Padding,
        };

        public static IValueConverter Converter = LengthOrPercentConverter;

        public static ICssValue InitialValue = InitialValues.PaddingLeftDecl;

        public static PropertyFlags Flags = PropertyFlags.Unitless | PropertyFlags.Animatable;
    }
}
