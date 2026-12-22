namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Converters;
    using TervForge.HtmlRenderer.CssParser.Dom;
    using TervForge.HtmlRenderer.CssParser.Values;
    using System;

    static class CounterSetDeclaration
    {
        public static String Name = PropertyNames.CounterSet;

        public static IValueConverter Converter = new CounterValueConverter(CssIntegerValue.Zero);

        public static ICssValue InitialValue = InitialValues.CounterSetDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
