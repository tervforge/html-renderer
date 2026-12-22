namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class FootnotePolicyDeclaration
    {
        public static String Name = PropertyNames.FootnotePolicy;

        public static IValueConverter Converter = FootnotePolicyConverter;

        public static ICssValue InitialValue = InitialValues.FootnotePolicyDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
