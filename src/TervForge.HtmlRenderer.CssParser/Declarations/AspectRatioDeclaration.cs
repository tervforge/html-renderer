namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class AspectRatioDeclaration
    {
        public static String Name = PropertyNames.AspectRatio;

        public static IValueConverter Converter = AspectRatioConverter;

        public static ICssValue InitialValue = InitialValues.AspectRatioDecl;

        public static PropertyFlags Flags = PropertyFlags.Animatable;
    }
}
