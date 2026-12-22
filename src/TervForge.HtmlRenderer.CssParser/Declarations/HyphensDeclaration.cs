namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class HyphensDeclaration
    {
        public static String Name = PropertyNames.Hyphens;

        public static IValueConverter Converter = HyphensConverter;

        public static ICssValue InitialValue = InitialValues.HyphensDecl;

        public static PropertyFlags Flags = PropertyFlags.Inherited;
    }
}
