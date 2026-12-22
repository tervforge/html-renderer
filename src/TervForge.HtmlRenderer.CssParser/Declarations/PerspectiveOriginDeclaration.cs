namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class PerspectiveOriginDeclaration
    {
        public static String Name = PropertyNames.PerspectiveOrigin;

        public static IValueConverter Converter = PointConverter;

        public static ICssValue InitialValue = InitialValues.PerspectiveOriginDecl;

        public static PropertyFlags Flags = PropertyFlags.Animatable;
    }
}
