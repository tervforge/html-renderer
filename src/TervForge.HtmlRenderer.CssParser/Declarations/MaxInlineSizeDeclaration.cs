namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class MaxInlineSizeDeclaration
    {
        public static String Name = PropertyNames.MaxInlineSize;

        public static IValueConverter Converter = MaxWidthConverter;

        public static ICssValue InitialValue = InitialValues.MaxInlineSizeDecl;

        public static PropertyFlags Flags = PropertyFlags.Animatable;
    }
}
