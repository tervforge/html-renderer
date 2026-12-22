namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class StrokeOpacityDeclaration
    {
        public static String Name = PropertyNames.StrokeOpacity;

        public static IValueConverter Converter = AlphaValueConverter;

        public static ICssValue InitialValue = InitialValues.StrokeOpacityDecl;

        public static PropertyFlags Flags = PropertyFlags.Animatable;
    }
}
