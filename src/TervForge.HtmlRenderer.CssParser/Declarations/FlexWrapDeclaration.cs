namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class FlexWrapDeclaration
    {
        public static String Name = PropertyNames.FlexWrap;

        public static String[] Shorthands = new[]
        {
            PropertyNames.FlexFlow,
        };

        public static IValueConverter Converter = FlexWrapConverter;

        public static ICssValue InitialValue = InitialValues.FlexWrapDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
