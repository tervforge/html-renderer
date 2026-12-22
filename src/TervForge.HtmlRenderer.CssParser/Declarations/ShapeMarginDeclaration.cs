namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class ShapeMarginDeclaration
    {
        public static String Name = PropertyNames.ShapeMargin;

        public static IValueConverter Converter = ShapeMarginConverter;

        public static ICssValue InitialValue = InitialValues.ShapeMarginDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
