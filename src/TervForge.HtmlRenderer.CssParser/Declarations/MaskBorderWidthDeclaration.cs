namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class MaskBorderWidthDeclaration
    {
        public static String Name = PropertyNames.MaskBorderWidth;

        public static String[] Shorthands = new[]
        {
            PropertyNames.MaskBorder,
        };

        public static IValueConverter Converter = MaskBorderWidthConverter;

        public static ICssValue InitialValue = InitialValues.MaskBorderWidthDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
