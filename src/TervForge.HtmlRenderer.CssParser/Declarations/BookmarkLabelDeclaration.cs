namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class BookmarkLabelDeclaration
    {
        public static String Name = PropertyNames.BookmarkLabel;

        public static IValueConverter Converter = Or(ContentListConverter, None);

        public static ICssValue InitialValue = InitialValues.BookmarkLabelDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
