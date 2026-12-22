namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class MinBlockSizeDeclaration
    {
        public static String Name = PropertyNames.MinBlockSize;

        public static IValueConverter Converter = WidthConverter;

        public static ICssValue InitialValue = InitialValues.MinBlockSizeDecl;

        public static PropertyFlags Flags = PropertyFlags.Animatable;
    }
}
