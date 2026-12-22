namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Converters;
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class StringSetDeclaration
    {
        public static String Name = PropertyNames.StringSet;

        public static IValueConverter Converter = Or(
            WithOrder(IdentifierConverter, ContentListConverter).FromList(),
            None);

        public static ICssValue InitialValue = InitialValues.StringSetDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
