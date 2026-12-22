namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class ColumnSpanDeclaration
    {
        public static String Name = PropertyNames.ColumnSpan;

        public static IValueConverter Converter = ColumnSpanConverter;

        public static ICssValue InitialValue = InitialValues.ColumnSpanDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
