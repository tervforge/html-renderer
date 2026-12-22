namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class ContainIntrinsicInlineSizeDeclaration
    {
        public static String Name = PropertyNames.ContainIntrinsicInlineSize;

        public static IValueConverter Converter = ContainIntrinsicInlineSizeConverter;

        public static ICssValue InitialValue = InitialValues.ContainIntrinsicInlineSizeDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
