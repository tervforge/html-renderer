namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class ScrollbarShadowColorDeclaration
    {
        public static String Name = PropertyNames.ScrollbarShadowColor;

        public static IValueConverter Converter = ColorConverter;

        public static ICssValue InitialValue = InitialValues.ScrollbarShadowColorDecl;

        public static PropertyFlags Flags = PropertyFlags.Inherited;
    }
}
