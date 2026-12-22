namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Converters;
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class BorderImageOutsetDeclaration
    {
        public static String Name = PropertyNames.BorderImageOutset;

        public static String[] Shorthands = new[]
        {
            PropertyNames.BorderImage,
        };

        public static IValueConverter Converter = Or(LengthOrPercentConverter, NumberConverter).Periodic();

        public static ICssValue InitialValue = InitialValues.BorderImageOutsetDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
