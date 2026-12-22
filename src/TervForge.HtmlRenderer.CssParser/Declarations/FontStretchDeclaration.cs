namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class FontStretchDeclaration
    {
        public static String Name = PropertyNames.FontStretch;

        public static IValueConverter Converter = FontStretchConverter;

        public static ICssValue InitialValue = InitialValues.FontStretchDecl;

        public static PropertyFlags Flags = PropertyFlags.Inherited | PropertyFlags.Animatable;
    }
}
