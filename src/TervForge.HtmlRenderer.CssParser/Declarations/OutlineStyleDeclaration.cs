namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class OutlineStyleDeclaration
    {
        public static String Name = PropertyNames.OutlineStyle;

        public static String[] Shorthands = new[]
        {
            PropertyNames.Outline,
        };

        public static IValueConverter Converter = OutlineStyleConverter;

        public static ICssValue InitialValue = InitialValues.OutlineStyleDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
