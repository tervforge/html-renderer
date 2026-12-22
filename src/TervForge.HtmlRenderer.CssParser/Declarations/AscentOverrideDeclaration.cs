namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class AscentOverrideDeclaration
    {
        public static String Name = PropertyNames.AscentOverride;

        public static IValueConverter Converter = FontMetricOverrideConverter;

        public static ICssValue InitialValue = InitialValues.AscentOverrideDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
