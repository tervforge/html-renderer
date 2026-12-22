namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class TextOverflowDeclaration
    {
        public static String Name = PropertyNames.TextOverflow;

        public static IValueConverter Converter = TextOverflowConverter;

        public static ICssValue InitialValue = InitialValues.TextOverflowDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
