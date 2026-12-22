namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class OverflowClipMarginDeclaration
    {
        public static String Name = PropertyNames.OverflowClipMargin;

        public static IValueConverter Converter = OverflowClipMarginConverter;

        public static ICssValue InitialValue = InitialValues.OverflowClipMarginDecl;

        public static PropertyFlags Flags = PropertyFlags.Animatable;
    }
}
