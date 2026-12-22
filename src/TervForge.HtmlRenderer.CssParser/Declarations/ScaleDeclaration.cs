namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class ScaleDeclaration
    {
        public static String Name = PropertyNames.Scale;

        public static IValueConverter Converter = ScaleConverter;

        public static ICssValue InitialValue = InitialValues.ScaleDecl;

        public static PropertyFlags Flags = PropertyFlags.Animatable;
    }
}
