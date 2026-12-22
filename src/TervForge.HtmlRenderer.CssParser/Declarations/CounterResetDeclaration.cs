namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Converters;
    using TervForge.HtmlRenderer.CssParser.Dom;
    using TervForge.HtmlRenderer.CssParser.Values;
    using System;

    static class CounterResetDeclaration
    {
        public static String Name = PropertyNames.CounterReset;

        public static IValueConverter Converter = new CounterValueConverter(CssIntegerValue.Zero);

        public static ICssValue InitialValue = InitialValues.CounterResetDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
