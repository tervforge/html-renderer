namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class ContainIntrinsicBlockSizeDeclaration
    {
        public static String Name = PropertyNames.ContainIntrinsicBlockSize;

        public static IValueConverter Converter = ContainIntrinsicBlockSizeConverter;

        public static ICssValue InitialValue = InitialValues.ContainIntrinsicBlockSizeDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
