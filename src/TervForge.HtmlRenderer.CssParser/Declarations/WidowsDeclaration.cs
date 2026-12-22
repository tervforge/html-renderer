namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class WidowsDeclaration
    {
        public static String Name = PropertyNames.Widows;

        public static IValueConverter Converter = IntegerConverter;

        public static ICssValue InitialValue = InitialValues.WidowsDecl;

        public static PropertyFlags Flags = PropertyFlags.Inherited;
    }
}
