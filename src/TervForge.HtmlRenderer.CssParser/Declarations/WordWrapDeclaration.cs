namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class WordWrapDeclaration
    {
        public static String Name = PropertyNames.WordWrap;

        public static IValueConverter Converter = OverflowWrapConverter;

        public static ICssValue InitialValue = InitialValues.WordWrapDecl;

        public static PropertyFlags Flags = PropertyFlags.Inherited;
    }
}
