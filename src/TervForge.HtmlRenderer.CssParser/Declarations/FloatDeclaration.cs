namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class FloatDeclaration
    {
        public static String Name = PropertyNames.Float;

        public static IValueConverter Converter = FloatingConverter;

        public static ICssValue InitialValue = InitialValues.FloatDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
