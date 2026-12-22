namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class OverflowAnchorDeclaration
    {
        public static String Name = PropertyNames.OverflowAnchor;

        public static IValueConverter Converter = OverflowAnchorConverter;

        public static ICssValue InitialValue = InitialValues.OverflowAnchorDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
