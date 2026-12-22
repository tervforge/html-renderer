namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class MaxHeightDeclaration
    {
        public static String Name = PropertyNames.MaxHeight;

        public static IValueConverter Converter = MaxWidthConverter;

        public static ICssValue InitialValue = InitialValues.MaxHeightDecl;

        public static PropertyFlags Flags = PropertyFlags.Animatable;
    }
}
