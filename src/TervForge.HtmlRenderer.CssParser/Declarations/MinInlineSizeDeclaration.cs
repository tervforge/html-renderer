namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class MinInlineSizeDeclaration
    {
        public static String Name = PropertyNames.MinInlineSize;

        public static IValueConverter Converter = WidthConverter;

        public static ICssValue InitialValue = InitialValues.MinInlineSizeDecl;

        public static PropertyFlags Flags = PropertyFlags.Animatable;
    }
}
