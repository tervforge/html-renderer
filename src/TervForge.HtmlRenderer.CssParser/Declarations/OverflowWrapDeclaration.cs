namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class OverflowWrapDeclaration
    {
        public static String Name = PropertyNames.OverflowWrap;

        public static IValueConverter Converter = OverflowWrapConverter;

        public static ICssValue InitialValue = InitialValues.OverflowWrapDecl;

        public static PropertyFlags Flags = PropertyFlags.Inherited;
    }
}
