namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class MaxWidthDeclaration
    {
        public static String Name = PropertyNames.MaxWidth;

        public static IValueConverter Converter = MaxWidthConverter;

        public static ICssValue InitialValue = InitialValues.MaxWidthDecl;

        public static PropertyFlags Flags = PropertyFlags.Animatable;
    }
}
