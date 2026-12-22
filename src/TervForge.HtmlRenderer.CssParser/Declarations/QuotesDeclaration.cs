namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class QuotesDeclaration
    {
        public static String Name = PropertyNames.Quotes;

        public static IValueConverter Converter = Or(QuotesConverter, None);

        public static ICssValue InitialValue = InitialValues.QuotesDecl;

        public static PropertyFlags Flags = PropertyFlags.Inherited;
    }
}
