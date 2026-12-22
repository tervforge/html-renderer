namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class MaskBorderSliceDeclaration
    {
        public static String Name = PropertyNames.MaskBorderSlice;

        public static String[] Shorthands = new[]
        {
            PropertyNames.MaskBorder,
        };

        public static IValueConverter Converter = MaskBorderSliceConverter;

        public static ICssValue InitialValue = InitialValues.MaskBorderSliceDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
