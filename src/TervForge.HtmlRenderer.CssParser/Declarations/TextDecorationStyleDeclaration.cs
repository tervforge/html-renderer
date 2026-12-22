namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class TextDecorationStyleDeclaration
    {
        public static String Name = PropertyNames.TextDecorationStyle;

        public static String[] Shorthands = new[]
        {
            PropertyNames.TextDecoration,
        };

        public static IValueConverter Converter = TextDecorationStyleConverter;

        public static ICssValue InitialValue = InitialValues.TextDecorationStyleDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
