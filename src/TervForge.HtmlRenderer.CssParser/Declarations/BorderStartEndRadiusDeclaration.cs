namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class BorderStartEndRadiusDeclaration
    {
        public static String Name = PropertyNames.BorderStartEndRadius;

        public static IValueConverter Converter = BorderRadiusLonghandConverter;

        public static ICssValue InitialValue = InitialValues.BorderStartEndRadiusDecl;

        public static PropertyFlags Flags = PropertyFlags.Animatable;
    }
}
