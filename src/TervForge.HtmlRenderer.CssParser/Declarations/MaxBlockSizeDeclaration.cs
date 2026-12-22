namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class MaxBlockSizeDeclaration
    {
        public static String Name = PropertyNames.MaxBlockSize;

        public static IValueConverter Converter = MaxWidthConverter;

        public static ICssValue InitialValue = InitialValues.MaxBlockSizeDecl;

        public static PropertyFlags Flags = PropertyFlags.Animatable;
    }
}
