namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class OverflowYDeclaration
    {
        public static String Name = PropertyNames.OverflowY;

        public static String[] Shorthands = new[]
        {
            PropertyNames.Overflow,
        };

        public static IValueConverter Converter = OverflowExtendedModeConverter;

        public static ICssValue InitialValue = InitialValues.OverflowDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
