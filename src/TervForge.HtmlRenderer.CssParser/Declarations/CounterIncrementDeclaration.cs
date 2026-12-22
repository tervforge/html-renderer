namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Converters;
    using TervForge.HtmlRenderer.CssParser.Dom;
    using TervForge.HtmlRenderer.CssParser.Values;
    using System;

    static class CounterIncrementDeclaration
    {
        public static String Name = PropertyNames.CounterIncrement;

        public static IValueConverter Converter = new CounterValueConverter(CssIntegerValue.One);

        public static ICssValue InitialValue = InitialValues.CounterIncrementDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
