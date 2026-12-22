namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class MinWidthDeclaration
    {
        public static String Name = PropertyNames.MinWidth;

        public static IValueConverter Converter = WidthConverter;

        public static ICssValue InitialValue = InitialValues.MinWidthDecl;

        public static PropertyFlags Flags = PropertyFlags.Animatable;
    }
}
