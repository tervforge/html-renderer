namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class MinHeightDeclaration
    {
        public static String Name = PropertyNames.MinHeight;

        public static IValueConverter Converter = WidthConverter;

        public static ICssValue InitialValue = InitialValues.MinHeightDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
