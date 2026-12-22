namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class FontStyleDeclaration
    {
        public static String Name = PropertyNames.FontStyle;

        public static String[] Shorthands = new[]
        {
            PropertyNames.Font,
        };

        public static IValueConverter Converter = FontStyleConverter;

        public static ICssValue InitialValue = InitialValues.FontStyleDecl;

        public static PropertyFlags Flags = PropertyFlags.Inherited;
    }
}
