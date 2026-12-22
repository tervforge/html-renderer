namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class BookmarkLevelDeclaration
    {
        public static String Name = PropertyNames.BookmarkLevel;

        public static IValueConverter Converter = PositiveIntegerConverter;

        public static ICssValue InitialValue = InitialValues.BookmarkLevelDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
