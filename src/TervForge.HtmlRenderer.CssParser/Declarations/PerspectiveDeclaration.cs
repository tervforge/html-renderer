namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class PerspectiveDeclaration
    {
        public static String Name = PropertyNames.Perspective;

        public static IValueConverter Converter = Or(LengthConverter, None);

        public static ICssValue InitialValue = InitialValues.PerspectiveDecl;

        public static PropertyFlags Flags = PropertyFlags.Animatable;
    }
}
