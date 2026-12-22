namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class FontDisplayDeclaration
    {
        public static String Name = PropertyNames.FontDisplay;

        public static IValueConverter Converter = FontDisplayConverter;

        public static ICssValue InitialValue = InitialValues.FontDisplayDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
